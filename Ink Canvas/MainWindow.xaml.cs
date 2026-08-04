using Ink_Canvas.Helpers;
using iNKORE.UI.WPF.Modern;
using iNKORE.UI.WPF.Modern.Helpers;
using Microsoft.Office.Interop.PowerPoint;
using Microsoft.VisualBasic;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Application = System.Windows.Application;
using File = System.IO.File;
using MessageBox = System.Windows.MessageBox;
using Path = System.IO.Path;
using Point = System.Windows.Point;
using Timer = System.Timers.Timer;

namespace Ink_Canvas
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        #region Window Initialization

        public MainWindow()
        {
            InitializeComponent();

            BorderSettings.Opacity = 0;
            BorderSettings.Visibility = Visibility.Collapsed;
            StackPanelToolButtons.Visibility = Visibility.Collapsed;
            BorderDrawShape.Visibility = Visibility.Collapsed;
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;

            if (App.StartArgs.Contains("-b")) //-b border
            {
                AllowsTransparency = false;
                WindowStyle = WindowStyle.SingleBorderWindow;
                ResizeMode = ResizeMode.CanResize;
                Background = new SolidColorBrush(StringToColor("#FFF2F2F2"));
                Topmost = false;
            }

            if (!App.StartArgs.Contains("-o")) //-old ui
            {
                GroupBoxAppearance.Visibility = Visibility.Collapsed;
                ViewBoxStackPanelMain.Visibility = Visibility.Collapsed;
                ViewBoxStackPanelShapes.Visibility = Visibility.Collapsed;
                HideSubPanels();

                SetFloatingBarPosition((SystemParameters.WorkArea.Width - 284) / 2, SystemParameters.WorkArea.Height - 80);
            }
            else
            {
                GroupBoxAppearanceNewUI.Visibility = Visibility.Collapsed;
                ViewboxFloatingBar.Visibility = Visibility.Collapsed;
                GridForRecoverOldUI.Visibility = Visibility.Collapsed;
            }

            if (File.Exists("debug.ini")) Label.Visibility = Visibility.Visible;

            InitTimers();
            timeMachine.OnRedoStateChanged += TimeMachine_OnRedoStateChanged;
            timeMachine.OnUndoStateChanged += TimeMachine_OnUndoStateChanged;
            inkCanvas.Strokes.StrokesChanged += StrokesOnStrokesChanged;

            Microsoft.Win32.SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        }

        #endregion

        #region Timer

        Timer timerCheckPPT = new Timer();
        Timer timerKillProcess = new Timer();

        private void InitTimers()
        {
            timerCheckPPT.Elapsed += TimerCheckPPT_Elapsed;
            timerCheckPPT.Interval = 1000;

            timerKillProcess.Elapsed += TimerKillProcess_Elapsed;
            timerKillProcess.Interval = 5000;
        }

        private void TimerKillProcess_Elapsed(object sender, ElapsedEventArgs e)
        {
            try
            {
                // Seewo related processes
                string arg = "/F";
                if (Settings.Automation.IsAutoKillPptService)
                {
                    Process[] processes = Process.GetProcessesByName("PPTService");
                    if (processes.Length > 0)
                    {
                        arg += " /IM PPTService.exe";
                    }
                    processes = Process.GetProcessesByName("SeewoIwbAssistant");
                    if (processes.Length > 0)
                    {
                        arg += " /IM SeewoIwbAssistant.exe" +
                            " /IM Sia.Guard.exe";
                    }
                }
                if (Settings.Automation.IsAutoKillEasiNote)
                {
                    Process[] processes = Process.GetProcessesByName("EasiNote");
                    if (processes.Length > 0)
                    {
                        arg += " /IM EasiNote.exe";

                    }
                }
                if (arg != "/F")
                {
                    Process p = new Process();
                    p.StartInfo = new ProcessStartInfo("taskkill", arg);
                    p.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
                    p.Start();

                    if (arg.Contains("EasiNote"))
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            BtnSwitch_Click(BtnSwitch, null);
                            MessageBox.Show("Seewo Whiteboard 5 has been automatically closed");
                        });
                    }
                }
            }
            catch { }
        }

        #endregion Timer

        #region Laser Pointer Mode

        private bool isLaserPointerMode = false;
        private int laserFadeTimeMs = 3000; // default 3 seconds
        private readonly List<System.Timers.Timer> laserTimers = new List<System.Timers.Timer>();

        /// <summary>
        /// Suppresses undo/redo history tracking while laser strokes fade out.
        /// </summary>
        private bool isLaserFadingInProgress = false;

        /// <summary>How long the fade-out animation itself takes, in milliseconds.</summary>
        private const int LaserFadeAnimationMs = 700;

        /// <summary>Frame interval for the fade animation (~60 fps).</summary>
        private const int LaserFadeFrameMs = 16;

        private void BorderLaserPointer_MouseUp(object sender, MouseButtonEventArgs e)
        {
            // Toggle settings popup
            if (BorderLaserPointerSettings.Visibility == Visibility.Visible)
            {
                BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
            }
            else
            {
                BorderLaserPointerSettings.Visibility = Visibility.Visible;
                HideSubPanelsExceptLaser();
            }
        }

        private void HideSubPanelsExceptLaser()
        {
            BorderDrawShape.Visibility = Visibility.Collapsed;
            BorderClearInDelete.Visibility = Visibility.Collapsed;
        }

        private void ComboBoxLaserFadeTime_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ComboBoxLaserFadeTime == null) return;
            switch (ComboBoxLaserFadeTime.SelectedIndex)
            {
                case 0: laserFadeTimeMs = 3000; break;      // 3 seconds
                case 1: laserFadeTimeMs = 5000; break;      // 5 seconds
                case 2: laserFadeTimeMs = 10000; break;     // 10 seconds
                case 3: laserFadeTimeMs = 15000; break;     // 15 seconds
                case 4: laserFadeTimeMs = 30000; break;     // 30 seconds
                case 5: laserFadeTimeMs = 60000; break;     // 1 minute
                case 6: laserFadeTimeMs = 120000; break;    // 2 minutes
                case 7: laserFadeTimeMs = 180000; break;    // 3 minutes
                case 8: laserFadeTimeMs = 300000; break;    // 5 minutes
            }
        }

        private void BtnLaserPointerOn_Click(object sender, RoutedEventArgs e)
        {
            isLaserPointerMode = true;
            TextBlockLaserStatus.Text = "Status: ON (" + GetLaserTimeLabel() + ")";
            TextBlockLaserStatus.Foreground = new SolidColorBrush(Colors.LimeGreen);
            BorderLaserPointer.Background = new SolidColorBrush(Color.FromArgb(60, 255, 0, 0));
            BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
        }

        private void BtnLaserPointerOff_Click(object sender, RoutedEventArgs e)
        {
            isLaserPointerMode = false;
            TextBlockLaserStatus.Text = "Status: OFF";
            TextBlockLaserStatus.Foreground = new SolidColorBrush(Colors.Gray);
            BorderLaserPointer.Background = Brushes.Transparent;
            BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
        }

        private string GetLaserTimeLabel()
        {
            if (laserFadeTimeMs < 60000) return (laserFadeTimeMs / 1000) + "s";
            return (laserFadeTimeMs / 60000) + "min";
        }

        private void ScheduleLaserFade(StrokeCollection newStrokes)
        {
            if (!isLaserPointerMode || newStrokes == null || newStrokes.Count == 0) return;

            // Keep the real stroke references so they can be located in inkCanvas.Strokes later.
            // Also remember each stroke's starting alpha so the fade starts from the right place.
            var strokesToFade = new List<Stroke>();
            var originalAlphas = new List<byte>();
            foreach (Stroke s in newStrokes)
            {
                strokesToFade.Add(s);
                originalAlphas.Add(s.DrawingAttributes.Color.A);
            }

            var timer = new System.Timers.Timer(laserFadeTimeMs);
            timer.AutoReset = false;
            timer.Elapsed += (s, ev) =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    StartLaserFadeAnimation(strokesToFade, originalAlphas);
                });

                lock (laserTimers)
                {
                    laserTimers.Remove(timer);
                }
                timer.Dispose();
            };

            lock (laserTimers)
            {
                laserTimers.Add(timer);
            }
            timer.Start();
        }

        /// <summary>
        /// Fades the given strokes to fully transparent over <see cref="LaserFadeAnimationMs"/>
        /// milliseconds, then removes them from the canvas. All strokes in the batch fade
        /// together so the group disappears as one smooth motion rather than one at a time.
        /// </summary>
        private void StartLaserFadeAnimation(List<Stroke> strokes, List<byte> originalAlphas)
        {
            if (strokes == null || strokes.Count == 0) return;

            int totalFrames = Math.Max(1, LaserFadeAnimationMs / LaserFadeFrameMs);
            int frame = 0;

            var fadeTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(LaserFadeFrameMs)
            };

            fadeTimer.Tick += (s, e) =>
            {
                frame++;
                // Ease-out curve: fast at first, gentle at the end.
                double progress = (double)frame / totalFrames;
                if (progress > 1.0) progress = 1.0;
                double eased = 1.0 - Math.Pow(1.0 - progress, 2);

                isLaserFadingInProgress = true;
                try
                {
                    for (int i = 0; i < strokes.Count; i++)
                    {
                        var stroke = strokes[i];
                        if (!inkCanvas.Strokes.Contains(stroke)) continue;

                        byte startAlpha = i < originalAlphas.Count ? originalAlphas[i] : (byte)255;
                        byte newAlpha = (byte)Math.Round(startAlpha * (1.0 - eased));

                        var color = stroke.DrawingAttributes.Color;
                        stroke.DrawingAttributes.Color = Color.FromArgb(newAlpha, color.R, color.G, color.B);
                    }
                }
                catch { }
                finally
                {
                    isLaserFadingInProgress = false;
                }

                if (frame < totalFrames) return;

                fadeTimer.Stop();

                // Remove the strokes without polluting the undo history.
                var previousCommitType = _currentCommitType;
                _currentCommitType = CommitReason.CodeInput;
                try
                {
                    foreach (var stroke in strokes)
                    {
                        if (inkCanvas.Strokes.Contains(stroke))
                        {
                            inkCanvas.Strokes.Remove(stroke);
                        }
                    }
                }
                catch { }
                finally
                {
                    _currentCommitType = previousCommitType;
                }
            };

            fadeTimer.Start();
        }

        #endregion Laser Pointer Mode

        #region Ink Canvas Functions

        DrawingAttributes drawingAttributes;
        private void loadPenCanvas()
        {
            SetColors();
            try
            {
                //drawingAttributes = new DrawingAttributes();
                drawingAttributes = inkCanvas.DefaultDrawingAttributes;
                // Placeholder only; RestoreLastInkColor() applies the remembered colour
                // once the settings and toolbar swatches have been loaded.
                drawingAttributes.Color = InkColorForIndex(inkColor);

                drawingAttributes.Height = 2.5;
                drawingAttributes.Width = 2.5;

                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                inkCanvas.Gesture += InkCanvas_Gesture;
            }
            catch { }
        }
        //ApplicationGesture lastApplicationGesture = ApplicationGesture.AllGestures;
        DateTime lastGestureTime = DateTime.Now;
        private void InkCanvas_Gesture(object sender, InkCanvasGestureEventArgs e)
        {
            ReadOnlyCollection<GestureRecognitionResult> gestures = e.GetGestureRecognitionResults();
            try
            {
                foreach (GestureRecognitionResult gest in gestures)
                {
                    //Trace.WriteLine(string.Format("Gesture: {0}, Confidence: {1}", gest.ApplicationGesture, gest.RecognitionConfidence));
                    if (StackPanelPPTControls.Visibility == Visibility.Visible)
                    {
                        if (gest.ApplicationGesture == ApplicationGesture.Left)
                        {
                            BtnPPTSlidesDown_Click(BtnPPTSlidesDown, null);
                        }
                        if (gest.ApplicationGesture == ApplicationGesture.Right)
                        {
                            BtnPPTSlidesUp_Click(BtnPPTSlidesUp, null);
                        }
                    }
                }
            }
            catch { }
        }

        private void inkCanvas_EditingModeChanged(object sender, RoutedEventArgs e)
        {
            var inkCanvas1 = sender as InkCanvas;
            if (inkCanvas1 == null) return;

            if (drawingShapeMode != 0 &&
                inkCanvas1.EditingMode != InkCanvasEditingMode.None &&
                inkCanvas1.EditingMode != InkCanvasEditingMode.Select)
            {
                inkCanvas1.EditingMode = InkCanvasEditingMode.None;
                inkCanvas1.EditingModeInverted = InkCanvasEditingMode.None;
                return;
            }

            // A different tool has taken ownership of the canvas. The lasso mode remains
            // selected in settings, but its toolbar-active state and unfinished path must stop.
            if (_isLassoEraserToolActive &&
                (inkCanvas1.EditingMode != InkCanvasEditingMode.None || drawingShapeMode != 0))
            {
                _isLassoEraserToolActive = false;
                CancelEraserLassoGesture();
                SyncEraserModeChooserVisuals();
            }

            ApplyPenCursor();
            if (inkCanvas1.EditingMode == InkCanvasEditingMode.Ink) forcePointEraser = !forcePointEraser;
            ApplyInvertedStylusEraserMode();

            if (inkCanvas.EditingMode == InkCanvasEditingMode.Select)
            {
                SymbolIconSelect.Foreground = new SolidColorBrush(Color.FromRgb(0, 136, 255));
            }
            else
            {
                SymbolIconSelect.Foreground = new SolidColorBrush(FloatBarForegroundColor);
            }
        }

        #endregion Ink Canvas

        #region Hotkeys

        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (StackPanelPPTControls.Visibility != Visibility.Visible || currentMode != 0) return;
            if (e.Delta >= 120)
            {
                BtnPPTSlidesUp_Click(BtnPPTSlidesUp, null);
            }
            else if (e.Delta <= -120)
            {
                BtnPPTSlidesDown_Click(BtnPPTSlidesDown, null);
            }
        }

        private void Main_Grid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (StackPanelPPTControls.Visibility != Visibility.Visible || currentMode != 0) return;

            if (e.Key == Key.Down || e.Key == Key.PageDown || e.Key == Key.Right || e.Key == Key.N || e.Key == Key.Space)
            {
                BtnPPTSlidesDown_Click(BtnPPTSlidesDown, null);
            }
            if (e.Key == Key.Up || e.Key == Key.PageUp || e.Key == Key.Left || e.Key == Key.P)
            {
                BtnPPTSlidesUp_Click(BtnPPTSlidesUp, null);
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _isDrawingEraserLasso)
            {
                CancelEraserLassoGesture();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                KeyExit(null, null);
            }

            // Keyboard shortcuts for thickness increase/decrease
            if (e.Key == Key.OemPlus || e.Key == Key.Add) // + key increases thickness
            {
                double newWidth = Math.Min(drawingAttributes.Width + 1, 10);
                drawingAttributes.Height = newWidth;
                drawingAttributes.Width = newWidth;
                Settings.Canvas.InkWidth = newWidth;
                InkWidthSlider.Value = newWidth * 2;
                SaveSettingsToFile();
                e.Handled = true;
            }
            else if (e.Key == Key.OemMinus || e.Key == Key.Subtract) // - key decreases thickness
            {
                double newWidth = Math.Max(drawingAttributes.Width - 1, 0.5);
                drawingAttributes.Height = newWidth;
                drawingAttributes.Width = newWidth;
                Settings.Canvas.InkWidth = newWidth;
                InkWidthSlider.Value = newWidth * 2;
                SaveSettingsToFile();
                e.Handled = true;
            }
        }

        private void CommandBinding_CanExecute(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = true;
        }

        private void back_HotKey(object sender, ExecutedRoutedEventArgs e)
        {
            try
            {
                inkCanvas.Strokes.Remove(inkCanvas.Strokes[inkCanvas.Strokes.Count - 1]);
            }
            catch { }
        }

        private void KeyExit(object sender, ExecutedRoutedEventArgs e)
        {
            BtnPPTSlideShowEnd_Click(BtnPPTSlideShowEnd, null);
        }

        private void KeyChangeToDrawTool(object sender, ExecutedRoutedEventArgs e)
        {
            if (inkCanvas.Visibility == Visibility.Collapsed)
            {
                BtnHideInkCanvas_Click(sender, e);
            }
        }

        private void KeyChangeToSelect(object sender, ExecutedRoutedEventArgs e)
        {
            if (inkCanvas.Visibility == Visibility.Visible)
            {
                BtnHideInkCanvas_Click(sender, e);
            }
        }

        private void KeyChangeToEraser(object sender, ExecutedRoutedEventArgs e)
        {
            if (ImageEraserMask.Visibility == Visibility.Visible)
            {
                BorderPenColorRed_MouseUp(null, null);
            }
            else
            {
                // Keyboard/tablet-driver shortcut uses the persisted Normal/Lasso choice directly.
                ActivateSelectedEraserTool();
            }
        }

        private void KeyCapture(object sender, ExecutedRoutedEventArgs e)
        {
            BtnScreenshot_Click(sender, e);
        }

        private void KeyDrawLine(object sender, ExecutedRoutedEventArgs e)
        {
            SetColorByIndex();
            BtnDrawLine_Click(lastMouseDownSender, e);
        }

        private void KeyHide(object sender, ExecutedRoutedEventArgs e)
        {
            SymbolIconEmoji_MouseUp(sender, null);
        }

        #endregion Hotkeys

        #region TimeMachine

        private enum CommitReason
        {
            UserInput,
            CodeInput,
            ShapeDrawing,
            ShapeRecognition,
            ClearingCanvas,
            Manipulation
        }

        private CommitReason _currentCommitType = CommitReason.UserInput;
        private bool IsEraseByPoint => inkCanvas.EditingMode == InkCanvasEditingMode.EraseByPoint;
        private StrokeCollection ReplacedStroke;
        private StrokeCollection AddedStroke;
        private StrokeCollection CuboidStrokeCollection;
        private Dictionary<Stroke, Tuple<StylusPointCollection, StylusPointCollection>> StrokeManipulationHistory;
        private Dictionary<Stroke, StylusPointCollection> StrokeInitialHistory = new Dictionary<Stroke, StylusPointCollection>();
        private Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>> DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
        private Dictionary<Guid, List<Stroke>> DrawingAttributesHistoryFlag = new Dictionary<Guid, List<Stroke>>()
        {
            { DrawingAttributeIds.Color, new List<Stroke>() },
            { DrawingAttributeIds.DrawingFlags, new List<Stroke>() },
            { DrawingAttributeIds.IsHighlighter, new List<Stroke>() },
            { DrawingAttributeIds.StylusHeight, new List<Stroke>() },
            { DrawingAttributeIds.StylusTip, new List<Stroke>() },
            { DrawingAttributeIds.StylusTipTransform, new List<Stroke>() },
            { DrawingAttributeIds.StylusWidth, new List<Stroke>() }
        };
        private TimeMachine timeMachine = new TimeMachine();

        private void ApplyHistoryToCanvas(TimeMachineHistory item)
        {
            _currentCommitType = CommitReason.CodeInput;
            if (item.CommitType == TimeMachineHistoryType.UserInput)
            {
                if (!item.StrokeHasBeenCleared)
                {
                    foreach (var strokes in item.CurrentStroke)
                    {
                        if (!inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Add(strokes);
                    }
                }
                else
                {
                    foreach (var strokes in item.CurrentStroke)
                    {
                        if (inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Remove(strokes);
                    }
                }
            }
            else if (item.CommitType == TimeMachineHistoryType.ShapeRecognition)
            {
                if (item.StrokeHasBeenCleared)
                {

                    foreach (var strokes in item.CurrentStroke)
                    {
                        if (inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Remove(strokes);
                    }
                    foreach (var strokes in item.ReplacedStroke)
                    {
                        if (!inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Add(strokes);
                    }
                }
                else
                {
                    foreach (var strokes in item.CurrentStroke)
                    {
                        if (!inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Add(strokes);
                    }
                    foreach (var strokes in item.ReplacedStroke)
                    {
                        if (inkCanvas.Strokes.Contains(strokes))
                            inkCanvas.Strokes.Remove(strokes);
                    }
                }
            }
            else if (item.CommitType == TimeMachineHistoryType.Manipulation)
            {
                if (!item.StrokeHasBeenCleared)
                {
                    foreach (var currentStroke in item.StylusPointDictionary)
                    {
                        if (inkCanvas.Strokes.Contains(currentStroke.Key))
                        {
                            currentStroke.Key.StylusPoints = currentStroke.Value.Item2;
                        }
                    }
                }
                else
                {
                    foreach (var currentStroke in item.StylusPointDictionary)
                    {
                        if (inkCanvas.Strokes.Contains(currentStroke.Key))
                        {
                            currentStroke.Key.StylusPoints = currentStroke.Value.Item1;
                        }
                    }
                }
            }
            else if (item.CommitType == TimeMachineHistoryType.DrawingAttributes)
            {
                if (!item.StrokeHasBeenCleared)
                {
                    foreach (var currentStroke in item.DrawingAttributes)
                    {
                        if (inkCanvas.Strokes.Contains(currentStroke.Key))
                        {
                            currentStroke.Key.DrawingAttributes = currentStroke.Value.Item2;
                        }
                    }
                }
                else
                {
                    foreach (var currentStroke in item.DrawingAttributes)
                    {
                        if (inkCanvas.Strokes.Contains(currentStroke.Key))
                        {
                            currentStroke.Key.DrawingAttributes = currentStroke.Value.Item1;
                        }
                    }
                }
            }
            else if (item.CommitType == TimeMachineHistoryType.LassoErase)
            {
                var snapshots = item.IndexedStrokes ?? new List<IndexedStrokeSnapshot>();
                if (!item.StrokeHasBeenCleared)
                {
                    foreach (IndexedStrokeSnapshot snapshot in snapshots.OrderBy(value => value.Index))
                    {
                        if (inkCanvas.Strokes.Contains(snapshot.Stroke)) continue;
                        int index = Math.Max(0, Math.Min(snapshot.Index, inkCanvas.Strokes.Count));
                        inkCanvas.Strokes.Insert(index, snapshot.Stroke);
                    }
                }
                else
                {
                    var strokesToRemove = new StrokeCollection();
                    foreach (IndexedStrokeSnapshot snapshot in snapshots.OrderBy(value => value.Index))
                    {
                        if (inkCanvas.Strokes.Contains(snapshot.Stroke))
                            strokesToRemove.Add(snapshot.Stroke);
                    }
                    if (strokesToRemove.Count != 0)
                        inkCanvas.Strokes.Remove(strokesToRemove);
                }
            }
            else if (item.CommitType == TimeMachineHistoryType.Clear)
            {
                if (!item.StrokeHasBeenCleared)
                {
                    if (item.CurrentStroke != null)
                    {
                        foreach (var currentStroke in item.CurrentStroke)
                        {
                            if (!inkCanvas.Strokes.Contains(currentStroke)) inkCanvas.Strokes.Add(currentStroke);
                        }

                    }
                    if (item.ReplacedStroke != null)
                    {
                        foreach (var replacedStroke in item.ReplacedStroke)
                        {
                            if (inkCanvas.Strokes.Contains(replacedStroke)) inkCanvas.Strokes.Remove(replacedStroke);
                        }
                    }

                }
                else
                {
                    if (item.ReplacedStroke != null)
                    {
                        foreach (var replacedStroke in item.ReplacedStroke)
                        {
                            if (!inkCanvas.Strokes.Contains(replacedStroke)) inkCanvas.Strokes.Add(replacedStroke);
                        }
                    }
                    if (item.CurrentStroke != null)
                    {
                        foreach (var currentStroke in item.CurrentStroke)
                        {
                            if (inkCanvas.Strokes.Contains(currentStroke)) inkCanvas.Strokes.Remove(currentStroke);
                        }
                    }
                }
            }
            _currentCommitType = CommitReason.UserInput;
        }

        private void TimeMachine_OnUndoStateChanged(bool status)
        {
            var result = status ? Visibility.Visible : Visibility.Collapsed;
            BtnUndo.Visibility = result;
            BtnUndo.IsEnabled = status;
        }

        private void TimeMachine_OnRedoStateChanged(bool status)
        {
            var result = status ? Visibility.Visible : Visibility.Collapsed;
            BtnRedo.Visibility = result;
            BtnRedo.IsEnabled = status;
        }

        private void StrokesOnStrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
        {
            // "e?.Removed" would still throw inside foreach when e is null, so check once here.
            if (e == null) return;

            foreach (var stroke in e.Removed)
            {
                stroke.StylusPointsChanged -= Stroke_StylusPointsChanged;
                stroke.StylusPointsReplaced -= Stroke_StylusPointsReplaced;
                stroke.DrawingAttributesChanged -= Stroke_DrawingAttributesChanged;
                StrokeInitialHistory.Remove(stroke);
            }
            foreach (var stroke in e.Added)
            {
                stroke.StylusPointsChanged += Stroke_StylusPointsChanged;
                stroke.StylusPointsReplaced += Stroke_StylusPointsReplaced;
                stroke.DrawingAttributesChanged += Stroke_DrawingAttributesChanged;
                StrokeInitialHistory[stroke] = stroke.StylusPoints.Clone();
            }
            if (_currentCommitType == CommitReason.CodeInput || _currentCommitType == CommitReason.ShapeDrawing) return;
            if ((e.Added.Count != 0 || e.Removed.Count != 0) && IsEraseByPoint)
            {
                if (AddedStroke == null) AddedStroke = new StrokeCollection();
                if (ReplacedStroke == null) ReplacedStroke = new StrokeCollection();
                AddedStroke.Add(e.Added);
                ReplacedStroke.Add(e.Removed);
                return;
            }
            if (e.Added.Count != 0)
            {
                if (_currentCommitType == CommitReason.ShapeRecognition)
                {
                    timeMachine.CommitStrokeShapeHistory(ReplacedStroke, e.Added);
                    ReplacedStroke = null;
                    return;
                }
                else
                {
                    timeMachine.CommitStrokeUserInputHistory(e.Added);
                    // Laser Pointer Mode: schedule fade for newly added strokes
                    ScheduleLaserFade(e.Added);
                    return;
                }
            }

            if (e.Removed.Count != 0)
            {
                if (_currentCommitType == CommitReason.ShapeRecognition)
                {
                    ReplacedStroke = e.Removed;
                    return;
                }
                else if (!IsEraseByPoint || _currentCommitType == CommitReason.ClearingCanvas)
                {
                    timeMachine.CommitStrokeEraseHistory(e.Removed);
                    return;
                }
            }
        }

        private void Stroke_DrawingAttributesChanged(object sender, PropertyDataChangedEventArgs e)
        {
            // Skip history tracking while laser strokes are fading out programmatically.
            if (isLaserFadingInProgress) return;

            var key = sender as Stroke;
            if (key == null) return;

            // The flag table is seeded with the built in DrawingAttributeIds only. Any other
            // property guid (custom stroke property data) would throw a KeyNotFoundException,
            // so create the bucket on demand.
            List<Stroke> flaggedStrokes;
            if (!DrawingAttributesHistoryFlag.TryGetValue(e.PropertyGuid, out flaggedStrokes))
            {
                flaggedStrokes = new List<Stroke>();
                DrawingAttributesHistoryFlag[e.PropertyGuid] = flaggedStrokes;
            }

            var currentValue = key.DrawingAttributes.Clone();
            DrawingAttributesHistory.TryGetValue(key, out var previousTuple);
            var previousValue = previousTuple?.Item1 ?? currentValue.Clone();
            var needUpdateValue = !flaggedStrokes.Contains(key);
            if (needUpdateValue)
            {
                flaggedStrokes.Add(key);
                // Removed a Debug.Write(e.PreviousValue.ToString()) here: it forced a
                // string allocation twice per stroke per drag move event.
            }
            if (e.PropertyGuid == DrawingAttributeIds.Color && needUpdateValue)
            {
                previousValue.Color = (Color)e.PreviousValue;
            }
            if (e.PropertyGuid == DrawingAttributeIds.IsHighlighter && needUpdateValue)
            {
                previousValue.IsHighlighter = (bool)e.PreviousValue;

            }
            if (e.PropertyGuid == DrawingAttributeIds.StylusHeight && needUpdateValue)
            {
                previousValue.Height = (double)e.PreviousValue;
            }
            if (e.PropertyGuid == DrawingAttributeIds.StylusWidth && needUpdateValue)
            {
                previousValue.Width = (double)e.PreviousValue;
            }
            if (e.PropertyGuid == DrawingAttributeIds.StylusTip && needUpdateValue)
            {
                previousValue.StylusTip = (StylusTip)e.PreviousValue;
            }
            if (e.PropertyGuid == DrawingAttributeIds.StylusTipTransform && needUpdateValue)
            {
                previousValue.StylusTipTransform = (Matrix)e.PreviousValue;
            }
            if (e.PropertyGuid == DrawingAttributeIds.DrawingFlags && needUpdateValue)
            {
                previousValue.IgnorePressure = (bool)e.PreviousValue;
            }
            DrawingAttributesHistory[key] = new Tuple<DrawingAttributes, DrawingAttributes>(previousValue, currentValue);
        }

        private void Stroke_StylusPointsReplaced(object sender, StylusPointsReplacedEventArgs e)
        {
            StrokeInitialHistory[sender as Stroke] = e.NewStylusPoints.Clone();
        }

        /// <summary>
        /// Number of strokes being transformed in the current manipulation pass.
        /// Set by the drag handlers so this hook doesn't have to call
        /// GetSelectedStrokes() once per stroke per move event. 0 means "not set".
        /// </summary>
        private int _manipulationStrokeCountHint = 0;

        private void Stroke_StylusPointsChanged(object sender, EventArgs e)
        {
            var stroke = sender as Stroke;
            if (stroke == null) return;
            var count = _manipulationStrokeCountHint;
            if (count <= 0)
            {
                count = inkCanvas.GetSelectedStrokes().Count;
                if (count == 0) count = inkCanvas.Strokes.Count;
            }
            if (StrokeManipulationHistory == null)
            {
                StrokeManipulationHistory = new Dictionary<Stroke, Tuple<StylusPointCollection, StylusPointCollection>>();
            }
            if (!StrokeInitialHistory.ContainsKey(stroke))
            {
                StrokeInitialHistory[stroke] = stroke.StylusPoints.Clone();
            }
            StrokeManipulationHistory[stroke] =
                new Tuple<StylusPointCollection, StylusPointCollection>(StrokeInitialHistory[stroke], stroke.StylusPoints.Clone());
            if ((StrokeManipulationHistory.Count == count || stroke == null) && dec.Count == 0)
            {
                timeMachine.CommitStrokeManipulationHistory(StrokeManipulationHistory);
                foreach (var item in StrokeManipulationHistory)
                {
                    StrokeInitialHistory[item.Key] = item.Value.Item2;
                }
                StrokeManipulationHistory = null;
            }
        }
        #endregion

        #region Definations and Loading

        public static Settings Settings = new Settings();
        public static string settingsFileName = "Settings.json";
        bool isLoaded = false;
        //bool isAutoUpdateEnabled = false;

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //new CountdownTimerWindow().ShowDialog();
            //Check
            new Thread(new ThreadStart(() =>
            {
                try
                {
                    string VersionInfo = "";
                    if (File.Exists(System.AppDomain.CurrentDomain.SetupInformation.ApplicationBase + "VersionInfo.ini"))
                    {
                        VersionInfo = File.ReadAllText(System.AppDomain.CurrentDomain.SetupInformation.ApplicationBase + "VersionInfo.ini");
                    }
                    string Url = "http://ink.wxriw.cn:1957";
                    if (VersionInfo != "")
                    {
                        Url += "/?verinfo=" + VersionInfo;// + "&pc=" + Environment.MachineName;
                    }
                    string response = GetWebClient(Url);
                    if (response.Contains("Special Version"))
                    {
                        //isAutoUpdateEnabled = true;

                        if (response.Contains("<notice>"))
                        {
                            string str = Strings.Mid(response, response.IndexOf("<notice>") + 9);
                            if (str.Contains("<notice>"))
                            {
                                str = Strings.Left(str, str.IndexOf("<notice>")).Trim();
                                if (str.Length > 0)
                                {
                                    Application.Current.Dispatcher.Invoke(() =>
                                    {
                                        GroupBoxMASEZVersion.Visibility = Visibility.Visible;
                                        TextBlockMASEZNotice.Text = str;
                                    });
                                }
                            }
                        }
                    }

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Version version = Assembly.GetExecutingAssembly().GetName().Version;
                        TextBlockVersion.Text = version.ToString();

                        string lastVersion = "";
                        if (response.Contains("Special Version") && !File.Exists(App.RootPath + "Versions.ini"))
                        {
                            LogHelper.WriteLogToFile("Welcome Window Show Dialog", LogHelper.LogType.Event);

                            if (response.Contains("Special Version Alhua"))
                            {
                                WelcomeWindow.IsNewBuilding = true;
                            }
                            new WelcomeWindow().ShowDialog();
                        }
                        else
                        {
                            try
                            {
                                lastVersion = File.ReadAllText(App.RootPath + "Versions.ini");
                            }
                            catch { }
                            if (response.Contains("Special Version") && !lastVersion.Contains("NewWelcomeConfigured"))
                            {
                                LogHelper.WriteLogToFile("Welcome Window Show Dialog (Second time)", LogHelper.LogType.Event);

                                if (response.Contains("Special Version Alhua"))
                                {
                                    WelcomeWindow.IsNewBuilding = true;
                                }
                                new WelcomeWindow().ShowDialog();
                            }
                            try
                            {
                                lastVersion = File.ReadAllText(App.RootPath + "Versions.ini");
                            }
                            catch { }
                            if (!lastVersion.Contains(version.ToString()))
                            {
                                //LogHelper.WriteLogToFile("Change Log Window Show Dialog", LogHelper.LogType.Event);
                                //new ChangeLogWindow().ShowDialog();
                                lastVersion += "\n" + version.ToString();
                                File.WriteAllText(App.RootPath + "Versions.ini", lastVersion.Trim());
                            }
                        }
                    });
                }
                catch { }
            })).Start();

            loadPenCanvas();

            //Load settings
            LoadSettings();
            LoadCustomToolbarColors();
            LoadRemovedToolbarColors();
            // Must come after the swatches are loaded, so a removed colour can be skipped.
            RestoreLastInkColor();
            if (Environment.Is64BitProcess)
            {
                GroupBoxInkRecognition.Visibility = Visibility.Collapsed;
            }

            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
            SystemEvents_UserPreferenceChanged(null, null);

            TextBlockVersion.Text = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            LogHelper.WriteLogToFile("Ink Canvas Loaded", LogHelper.LogType.Event);

            PreloadIALibrary();

            isLoaded = true;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CancelEraserLassoGesture();
            LogHelper.WriteLogToFile("Ink Canvas closing", LogHelper.LogType.Event);
            if (!CloseIsFromButton)
            {
                e.Cancel = true;
                if (MessageBox.Show("Are you sure you want to close Ink Canvas? Unsaved work will be lost.", "Ink Canvas", MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK)
                {
                    if (MessageBox.Show("Are you really sure you want to close Ink Canvas?", "Ink Canvas", MessageBoxButton.OKCancel, MessageBoxImage.Error) == MessageBoxResult.OK)
                    {
                        if (MessageBox.Show("Do you want to cancel closing Ink Canvas?", "Ink Canvas", MessageBoxButton.OKCancel, MessageBoxImage.Error) != MessageBoxResult.OK)
                        {
                            e.Cancel = false;
                        }
                    }
                }
            }
            if (e.Cancel)
            {
                LogHelper.WriteLogToFile("Ink Canvas closing cancelled", LogHelper.LogType.Event);
            }
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            LogHelper.WriteLogToFile("Ink Canvas closed", LogHelper.LogType.Event);
        }

        private static void PreloadIALibrary()
        {
            GC.KeepAlive(typeof(InkAnalyzer));
            GC.KeepAlive(typeof(AnalysisAlternate));
            GC.KeepAlive(typeof(InkDrawingNode));
            var analyzer = new InkAnalyzer();
            analyzer.AddStrokes(new StrokeCollection() {
                new Stroke(new StylusPointCollection() {
                    new StylusPoint(114,514),
                    new StylusPoint(191,9810),
                    new StylusPoint(7,21),
                    new StylusPoint(123,789),
                })
            });
            analyzer.Analyze();
        }

        private void LoadSettings(bool isStartup = true)
        {
            if (File.Exists(App.RootPath + settingsFileName))
            {
                try
                {
                    string text = File.ReadAllText(App.RootPath + settingsFileName);
                    Settings = JsonConvert.DeserializeObject<Settings>(text);
                }
                catch { }
            // Ensure all sub-objects are initialized (handles old/corrupted config files)
            if (Settings == null) Settings = new Settings();
            if (Settings.Startup == null) Settings.Startup = new Startup();
            if (Settings.Appearance == null) Settings.Appearance = new Appearance();
            if (Settings.Automation == null) Settings.Automation = new Automation();
            if (Settings.PowerPointSettings == null) Settings.PowerPointSettings = new PowerPointSettings();
            if (Settings.Canvas == null) Settings.Canvas = new Canvas();
            if (Settings.Gesture == null) Settings.Gesture = new Gesture();
            if (Settings.InkToShape == null) Settings.InkToShape = new InkToShape();
            if (Settings.Advanced == null) Settings.Advanced = new Advanced();
            }

            if (Settings.Startup.IsAutoEnterModeFinger)
            {
                ToggleSwitchModeFinger.IsOn = true;
                ToggleSwitchAutoEnterModeFinger.IsOn = true;
            }
            else
            {
                ToggleSwitchAutoEnterModeFinger.IsOn = false;
            }
            if (Settings.Startup.IsAutoHideCanvas)
            {
                if (isStartup)
                {
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }
                ToggleSwitchAutoHideCanvas.IsOn = true;
            }
            else
            {
                if (isStartup)
                {
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }
                ToggleSwitchAutoHideCanvas.IsOn = false;
            }

            if (Settings.Appearance.IsShowEraserButton)
            {
                BtnErase.Visibility = Visibility.Visible;
                ToggleSwitchShowButtonEraser.IsOn = true;
            }
            else
            {
                BtnErase.Visibility = Visibility.Collapsed;
                ToggleSwitchShowButtonEraser.IsOn = false;
            }
            if (Settings.Appearance.IsShowExitButton)
            {
                BtnExit.Visibility = Visibility.Visible;
                ToggleSwitchShowButtonExit.IsOn = true;
            }
            else
            {
                BtnExit.Visibility = Visibility.Collapsed;
                ToggleSwitchShowButtonExit.IsOn = false;
            }

            PptNavigationBtn.Visibility =
                Settings.PowerPointSettings.IsShowPPTNavigation ? Visibility.Visible : Visibility.Collapsed;
            ToggleSwitchShowButtonPPTNavigation.IsOn = Settings.PowerPointSettings.IsShowPPTNavigation;

            ComboBoxTheme.SelectedIndex = Settings.Appearance.Theme;
            if (Settings.Appearance.IsShowHideControlButton)
            {
                BtnHideControl.Visibility = Visibility.Visible;
                ToggleSwitchShowButtonHideControl.IsOn = true;
            }
            else
            {
                BtnHideControl.Visibility = Visibility.Collapsed;
                ToggleSwitchShowButtonHideControl.IsOn = false;
            }
            if (Settings.Appearance.IsShowLRSwitchButton)
            {
                BtnSwitchSide.Visibility = Visibility.Visible;
                ToggleSwitchShowButtonLRSwitch.IsOn = true;
            }
            else
            {
                BtnSwitchSide.Visibility = Visibility.Collapsed;
                ToggleSwitchShowButtonLRSwitch.IsOn = false;
            }
            if (Settings.Appearance.IsShowModeFingerToggleSwitch)
            {
                StackPanelModeFinger.Visibility = Visibility.Visible;
                ToggleSwitchShowButtonModeFinger.IsOn = true;
            }
            else
            {
                StackPanelModeFinger.Visibility = Visibility.Collapsed;
                ToggleSwitchShowButtonModeFinger.IsOn = false;
            }
            ToggleSwitchAlwaysUnfoldFloatingBar.IsOn = Settings.Appearance.IsAlwaysUnfoldFloatingBar;

            FloatingBarOpacitySlider.Value = Settings.Appearance.FloatingBarOpacity * 100;
            ApplyFloatingBarOpacity();
            if (Settings.Appearance.IsAlwaysUnfoldFloatingBar)
            {
                SetBorderFloatingBarMainControlsVisibility(true, false);
            }

            // Collapse feature startup init (R6.1, R6.2, R6.3)
            isFloatingToolbarCollapsed = false;
            previousCanvasModeBeforeCollapse = null;
            ViewboxFloatingBarRestore.Visibility = Visibility.Collapsed;
            ViewboxFloatingBarRestore.IsHitTestVisible = false;
            ViewboxFloatingBar.IsHitTestVisible = true;
            SyncRestoreButtonPositionFromToolbar();
            SyncRestoreButtonScale();

            if (Settings.Appearance.IsTransparentButtonBackground)
            {
                BtnExit.Background = new SolidColorBrush(StringToColor("#7F909090"));
            }
            else
            {
                if (BtnSwitchTheme.Content.ToString() == "Dark")
                {
                    //Light
                    BtnExit.Background = new SolidColorBrush(StringToColor("#FFCCCCCC"));
                }
                else
                {
                    //Dark
                    BtnExit.Background = new SolidColorBrush(StringToColor("#FF555555"));
                }
            }

            if (Settings.PowerPointSettings.PowerPointSupport)
            {
                ToggleSwitchSupportPowerPoint.IsOn = true;
                timerCheckPPT.Start();
            }
            else
            {
                ToggleSwitchSupportPowerPoint.IsOn = false;
                timerCheckPPT.Stop();
            }
            if (Settings.PowerPointSettings.IsShowCanvasAtNewSlideShow)
            {
                ToggleSwitchShowCanvasAtNewSlideShow.IsOn = true;
            }
            else
            {
                ToggleSwitchShowCanvasAtNewSlideShow.IsOn = false;
            }

            // Gesture null check already handled in LoadSettings initialization above
            if (Settings.Gesture.IsDisableLockSmithByDefault)
            {
                ToggleSwitchDisableLockSmithByDefault.IsOn = true;
                _lockSmith = false;
                LockSmithSymbol.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Pin;
            }
            else
            {
                ToggleSwitchDisableLockSmithByDefault.IsOn = false;
                _lockSmith = true;
                LockSmithSymbol.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.UnPin;
            }
            if (Settings.Gesture.IsEnableTwoFingerZoom)
            {
                ToggleSwitchEnableTwoFingerZoom.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableTwoFingerZoom.IsOn = false;
            }
            if (Settings.Gesture.IsEnableTwoFingerTranslate)
            {
                ToggleSwitchEnableTwoFingerTranslate.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableTwoFingerTranslate.IsOn = false;
            }
            if (Settings.Gesture.IsEnableTwoFingerRotation)
            {
                ToggleSwitchEnableTwoFingerRotation.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableTwoFingerRotation.IsOn = false;
            }
            if (Settings.Gesture.IsEnableTwoFingerRotationOnSelection)
            {
                ToggleSwitchEnableTwoFingerRotationOnSelection.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableTwoFingerRotationOnSelection.IsOn = false;
            }
            if (Settings.PowerPointSettings.IsEnableTwoFingerGestureInPresentationMode)
            {
                ToggleSwitchEnableTwoFingerGestureInPresentationMode.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableTwoFingerGestureInPresentationMode.IsOn = false;
            }
            if (Settings.PowerPointSettings.IsEnableFingerGestureSlideShowControl)
            {
                ToggleSwitchEnableFingerGestureSlideShowControl.IsOn = true;
            }
            else
            {
                ToggleSwitchEnableFingerGestureSlideShowControl.IsOn = false;
            }

            if (File.Exists(Environment.GetFolderPath(Environment.SpecialFolder.Startup) + "\\InkCanvas" + ".lnk"))
            {
                ToggleSwitchRunAtStartup.IsOn = true;
            }

            if (Settings.Canvas != null)
            {
                drawingAttributes.Height = Settings.Canvas.InkWidth;
                drawingAttributes.Width = Settings.Canvas.InkWidth;

                InkWidthSlider.Value = Settings.Canvas.InkWidth * 2;
                SyncFloatBarThicknessSlider(Settings.Canvas.InkWidth);

                ToggleSwitchShowCursor.IsOn = Settings.Canvas.IsShowCursor;

                // Premium pen cursor designs
                if (Settings.Canvas.PenCursorStyle < 0 || Settings.Canvas.PenCursorStyle >= PenCursorHelper.Styles.Count)
                    Settings.Canvas.PenCursorStyle = 0;
                if (Settings.Canvas.PenCursorSize < 0 || Settings.Canvas.PenCursorSize > 3)
                    Settings.Canvas.PenCursorSize = 1;
                ComboBoxPenCursorSize.SelectedIndex = Settings.Canvas.PenCursorSize;
                ToggleSwitchPenCursorFollowsColor.IsOn = Settings.Canvas.PenCursorFollowsInkColor;
                BuildPenCursorGallery();
                ApplyPenCursor();

                ComboBoxPenStyle.SelectedIndex = Settings.Canvas.InkStyle;

                ComboBoxEraserSize.SelectedIndex = Settings.Canvas.EraserSize;

                ComboBoxHyperbolaAsymptoteOption.SelectedIndex = (int)Settings.Canvas.HyperbolaAsymptoteOption;

                // Load Opacity settings
                InkOpacitySlider.Value = Settings.Canvas.InkOpacity * 100;
                ApplyInkOpacity();

                // Load Highlighter mode
                ToggleSwitchHighlighterMode.IsOn = Settings.Canvas.IsHighlighterMode;
                if (Settings.Canvas.IsHighlighterMode)
                {
                    isHighlighterActive = true;
                }

                // Load Whiteboard Background
                ComboBoxWhiteboardBackground.SelectedIndex = Settings.Canvas.WhiteboardBackground;

                // Premium effect pens
                if (Settings.Canvas.EffectPenType < 0 || Settings.Canvas.EffectPenType >= EffectPenHelper.Pens.Count)
                    Settings.Canvas.EffectPenType = 0;
                Settings.Canvas.EffectPenGlow = Math.Max(0, Math.Min(1, Settings.Canvas.EffectPenGlow));
                SyncEffectPenUiFromSettings();
                BuildEffectPenGallery();
                ApplyEffectPen();
            }
            else
            {
                Settings.Canvas = new Canvas();
            }

            if (Settings.Automation != null)
            {
                if (Settings.Automation.IsAutoKillEasiNote || Settings.Automation.IsAutoKillPptService)
                {
                    timerKillProcess.Start();
                }
                else
                {
                    timerKillProcess.Stop();
                }

                if (Settings.Automation.IsAutoKillEasiNote)
                {
                    ToggleSwitchAutoKillEasiNote.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoKillEasiNote.IsOn = false;
                }

                if (Settings.Automation.IsAutoClearWhenExitingWritingMode)
                {
                    ToggleSwitchClearExitingWritingMode.IsOn = true;
                }
                else
                {
                    ToggleSwitchClearExitingWritingMode.IsOn = false;
                }


                if (Settings.Automation.IsAutoSaveStrokesAtClear)
                {
                    ToggleSwitchAutoSaveStrokesAtClear.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoSaveStrokesAtClear.IsOn = false;
                }



                if (Settings.Automation.IsAutoKillPptService)
                {
                    ToggleSwitchAutoKillPptService.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoKillPptService.IsOn = false;
                }

                if (Settings.Automation.IsSaveScreenshotsInDateFolders)
                {
                    ToggleSwitchSaveScreenshotsInDateFolders.IsOn = true;
                }
                else
                {
                    ToggleSwitchSaveScreenshotsInDateFolders.IsOn = false;
                }

                if (Settings.Automation.IsAutoSaveStrokesAtScreenshot)
                {
                    ToggleSwitchAutoSaveStrokesAtScreenshot.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoSaveStrokesAtScreenshot.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint)
                {
                    ToggleSwitchAutoSaveStrokesInPowerPoint.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoSaveStrokesInPowerPoint.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsNotifyPreviousPage)
                {
                    ToggleSwitchNotifyPreviousPage.IsOn = true;
                }
                else
                {
                    ToggleSwitchNotifyPreviousPage.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsNotifyHiddenPage)
                {
                    ToggleSwitchNotifyHiddenPage.IsOn = true;
                }
                else
                {
                    ToggleSwitchNotifyHiddenPage.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsNoClearStrokeOnSelectWhenInPowerPoint)
                {
                    ToggleSwitchNoStrokeClearInPowerPoint.IsOn = true;
                }
                else
                {
                    ToggleSwitchNoStrokeClearInPowerPoint.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsShowStrokeOnSelectInPowerPoint)
                {
                    ToggleSwitchShowStrokeOnSelectInPowerPoint.IsOn = true;
                }
                else
                {
                    ToggleSwitchShowStrokeOnSelectInPowerPoint.IsOn = false;
                }

                if (Settings.PowerPointSettings.IsSupportWPS)
                {
                    ToggleSwitchSupportWPS.IsOn = true;
                }
                else
                {
                    ToggleSwitchSupportWPS.IsOn = false;
                }

                SideControlMinimumAutomationSlider.Value = Settings.Automation.MinimumAutomationStrokeNumber;

                if (Settings.Canvas.HideStrokeWhenSelecting)
                {
                    ToggleSwitchHideStrokeWhenSelecting.IsOn = true;
                }
                else
                {
                    ToggleSwitchHideStrokeWhenSelecting.IsOn = false;
                }

                ToggleSwitchHideStrokeWhenToolbarCollapsed.IsOn = Settings.Canvas.HideStrokeWhenToolbarCollapsed;

                if (Settings.Canvas.UsingWhiteboard)
                {
                    ToggleSwitchUsingWhiteboard.IsOn = true;
                }
                else
                {
                    ToggleSwitchUsingWhiteboard.IsOn = false;
                }
                if (Settings.Canvas.UsingWhiteboard)
                {
                    BtnSwitchTheme.Content = "Dark";
                    BtnSwitchTheme_Click(null, null);
                }

                switch (Settings.Canvas.EraserType)
                {
                    case 1:
                        forcePointEraser = true;
                        break;
                    case 2:
                        forcePointEraser = false;
                        break;
                }

                ComboBoxEraserType.SelectedIndex = Settings.Canvas.EraserType;
                InitializeLassoEraserFromSettings();

                if (Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint)
                {
                    ToggleSwitchAutoSaveScreenShotInPowerPoint.IsOn = true;
                }
                else
                {
                    ToggleSwitchAutoSaveScreenShotInPowerPoint.IsOn = false;
                }
            }
            else
            {
                Settings.Automation = new Automation();
            }

            if (Settings.Advanced != null)
            {
                TouchMultiplierSlider.Value = Settings.Advanced.TouchMultiplier;
                if (Settings.Advanced.IsLogEnabled)
                {
                    ToggleSwitchIsLogEnabled.IsOn = true;
                }
                else
                {
                    ToggleSwitchIsLogEnabled.IsOn = false;
                }
                if (Settings.Advanced.EraserBindTouchMultiplier)
                {
                    ToggleSwitchEraserBindTouchMultiplier.IsOn = true;
                }
                else
                {
                    ToggleSwitchEraserBindTouchMultiplier.IsOn = false;
                }

                if (Settings.Advanced.IsSpecialScreen)
                {
                    ToggleSwitchIsSpecialScreen.IsOn = true;
                }
                else
                {
                    ToggleSwitchIsSpecialScreen.IsOn = false;
                }
                TouchMultiplierSlider.Visibility = ToggleSwitchIsSpecialScreen.IsOn ? Visibility.Visible : Visibility.Collapsed;

                ToggleSwitchIsQuadIR.IsOn = Settings.Advanced.IsQuadIR;
            }
            else
            {
                Settings.Advanced = new Advanced();
            }

            if (Settings.InkToShape == null) Settings.InkToShape = new InkToShape();
            ToggleSwitchEnableInkToShape.IsOn = Settings.InkToShape.IsInkToShapeEnabled;
            ToggleSwitchLineStraighten.IsOn = Settings.InkToShape.IsLineStraightenEnabled;
            ToggleSwitchAutoSelectRecognizedShape.IsOn = Settings.InkToShape.IsAutoSelectRecognizedShape;
            ToggleSwitchUprightRecognizedShape.IsOn = Settings.InkToShape.IsUprightRecognizedShape;
        }

        #endregion Definations and Loading

        #region Right Side Panel

        public static bool CloseIsFromButton = false;
        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            CloseIsFromButton = true;
            Close();
        }

        private void BtnRestart_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(System.Windows.Forms.Application.ExecutablePath, "-m");

            CloseIsFromButton = true;
            Application.Current.Shutdown();
        }

        private async void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            if (BorderSettings.Tag as Visibility? == Visibility.Visible)
            {
                BorderSettings.Tag = Visibility.Collapsed;
                BorderSettings.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(50)));
                await Task.Delay(60);
                BorderSettings.Visibility = Visibility.Collapsed;
            }
            else
            {
                BorderSettings.Tag = Visibility.Visible;
                BorderSettings.Visibility = Visibility.Visible;
                BorderSettings.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150)));

                // Don't ask why
                await Task.Delay(160);
                BorderSettings.Visibility = Visibility.Visible;
            }
        }

        private void BtnThickness_Click(object sender, RoutedEventArgs e)
        {

        }

        bool forceEraser = false;

        private void BtnErase_Click(object sender, RoutedEventArgs e)
        {
            ShowEraserChooser(sender as FrameworkElement ?? BtnErase);
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            forceEraser = false;
            BorderClearInDelete.Visibility = Visibility.Collapsed;

            // Restore ink mode without changing the user's selected pen colour
            inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            CancelSingleFingerDragMode();

            if (inkCanvas.Strokes.Count != 0)
            {
                int whiteboardIndex = CurrentWhiteboardIndex;
                if (currentMode == 0)
                {
                    whiteboardIndex = 0;
                }
                strokeCollections[whiteboardIndex] = inkCanvas.Strokes.Clone();

            }

            ClearStrokes(false);
            inkCanvas.Children.Clear();

            CancelSingleFingerDragMode();
        }

        private void BtnClear_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
        }

        private void CancelSingleFingerDragMode()
        {
            if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
            {
                BorderDrawShape.Visibility = Visibility.Collapsed;
            }
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            //Label.Content = "isSingleFingerDragMode=" + isSingleFingerDragMode.ToString();
            if (isSingleFingerDragMode)
            {
                BtnFingerDragMode_Click(BtnFingerDragMode, null);
            }
            isLongPressSelected = false;
        }

        private void BtnHideControl_Click(object sender, RoutedEventArgs e)
        {
            if (StackPanelControl.Visibility == Visibility.Visible)
            {
                StackPanelControl.Visibility = Visibility.Hidden;
            }
            else
            {
                StackPanelControl.Visibility = Visibility.Visible;
            }
        }

        int currentMode = 0;

        private void BtnSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (Main_Grid.Background == Brushes.Transparent)
            {
                if (currentMode == 0)
                {
                    currentMode++;
                    GridBackgroundCover.Visibility = Visibility.Collapsed;

                    // Keep ink as-is - just switch background (shared ink between screen & board)

                    if (BtnSwitchTheme.Content.ToString() == "Light")
                    {
                        BtnSwitch.Content = "Board";
                        BtnExit.Foreground = Brushes.White;
                    }
                    else
                    {
                        BtnSwitch.Content = "Board";
                        if (isPresentationHaveBlackSpace)
                        {
                            BtnExit.Foreground = Brushes.White;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                        }
                        else
                        {
                            BtnExit.Foreground = Brushes.Black;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
                        }
                    }
                    StackPanelPPTButtons.Visibility = Visibility.Visible;
                }
                Topmost = true;
                BtnHideInkCanvas_Click(BtnHideInkCanvas, e);
            }
            else
            {
                switch ((++currentMode) % 2)
                {
                    case 0: //Screen mode
                        currentMode = 0;
                        GridBackgroundCover.Visibility = Visibility.Collapsed;

                        // Keep ink as-is - just switch background (shared ink between screen & board)

                        if (BtnSwitchTheme.Content.ToString() == "Light")
                        {
                            BtnSwitch.Content = "Board";
                            BtnExit.Foreground = Brushes.White;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.Black;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                        }
                        else
                        {
                            BtnSwitch.Content = "Board";
                            if (isPresentationHaveBlackSpace)
                            {
                                BtnExit.Foreground = Brushes.White;
                                SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                                ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                            }
                            else
                            {
                                BtnExit.Foreground = Brushes.Black;
                                SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                                ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
                            }
                        }

                        StackPanelPPTButtons.Visibility = Visibility.Visible;
                        Topmost = true;
                        break;
                    case 1: //Board mode
                        currentMode = 1;
                        GridBackgroundCover.Visibility = Visibility.Visible;

                        // Keep ink as-is - just switch background (shared ink between screen & board)

                        BtnSwitch.Content = "Screen";
                        if (BtnSwitchTheme.Content.ToString() == "Light")
                        {
                            BtnExit.Foreground = Brushes.White;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.Black;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                        }
                        else
                        {
                            BtnExit.Foreground = Brushes.Black;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
                        }

                        StackPanelPPTButtons.Visibility = Visibility.Collapsed;
                        Topmost = false;
                        break;
                }
            }
        }

        private void BtnSwitchTheme_Click(object sender, RoutedEventArgs e)
        {
            if (BtnSwitchTheme.Content.ToString() == "Dark")
            {
                BtnSwitchTheme.Content = "Light";
                if (BtnSwitch.Content.ToString() != "Screen")
                {
                    BtnSwitch.Content = "Board";
                }
                BtnExit.Foreground = Brushes.White;
                // Apply custom whiteboard background if set
                if (Settings.Canvas.WhiteboardBackground != 0)
                {
                    ApplyWhiteboardBackground();
                }
                else
                {
                    GridBackgroundCover.Background = new SolidColorBrush(StringToColor("#FFF2F2F2"));
                }
                ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
            }
            else
            {
                BtnSwitchTheme.Content = "Dark";
                if (BtnSwitch.Content.ToString() != "Screen")
                {
                    BtnSwitch.Content = "Board";
                }
                BtnExit.Foreground = Brushes.Black;
                // Apply custom whiteboard background if set
                if (Settings.Canvas.WhiteboardBackground != 0)
                {
                    ApplyWhiteboardBackground();
                }
                else
                {
                    GridBackgroundCover.Background = new SolidColorBrush(StringToColor("#FF1A1A1A"));
                }
                ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
            }
            SetColorByIndex();
            if (!Settings.Appearance.IsTransparentButtonBackground)
            {
                ToggleSwitchTransparentButtonBackground_Toggled(ToggleSwitchTransparentButtonBackground, null);
            }
        }
        private void SetColorByIndex()
        {
            if (currentMode != 0 || GridInkCanvasSelectionCover.Visibility != Visibility.Collapsed)
                if (inkColor == 0)
                {
                    BtnColorBlack_Click(null, null);
                }
                else if (inkColor == 1)
                {
                    BtnColorRed_Click(null, null);
                }
                else if (inkColor == 2)
                {
                    BtnColorGreen_Click(null, null);
                }
                else if (inkColor == 3)
                {
                    BtnColorBlue_Click(null, null);
                }
                else if (inkColor == 4)
                {
                    BtnColorYellow_Click(null, null);
                }
                else if (inkColor == 5)
                {
                    BorderPenColorWhite_MouseUp(null, null);
                }
                else if (inkColor == 6)
                {
                    // Re-apply the custom colour, then refresh the indicator.
                    ApplyCustomColorToPen();
                    ColorSwitchCheck();
                }
        }

        int BoundsWidth = 5;
        private void ToggleSwitchModeFinger_Toggled(object sender, RoutedEventArgs e)
        {
            ToggleSwitchAutoEnterModeFinger.IsOn = ToggleSwitchModeFinger.IsOn;
            if (ToggleSwitchModeFinger.IsOn)
            {
                BoundsWidth = 15; //35
            }
            else
            {
                BoundsWidth = 5; //20
            }
        }

        private void BtnHideInkCanvas_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            if (Main_Grid.Background == Brushes.Transparent)
            {
                Main_Grid.Background = new SolidColorBrush(StringToColor("#01FFFFFF"));
                if (Settings.Canvas.HideStrokeWhenSelecting)
                {
                    inkCanvas.Visibility = Visibility.Visible;
                    inkCanvas.IsHitTestVisible = true;
                }
                else
                {
                    inkCanvas.IsHitTestVisible = true;
                    inkCanvas.Visibility = Visibility.Visible;
                }
                GridBackgroundCoverHolder.Visibility = Visibility.Visible;
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;

                if (ImageEraserMask.Visibility == Visibility.Visible)
                {
                    // Coming back from the eraser: restore the colour the user last
                    // selected instead of forcing red.
                    ReapplyActiveInkColor();
                }

                if (GridBackgroundCover.Visibility == Visibility.Collapsed)
                {
                    if (BtnSwitchTheme.Content.ToString() == "Light")
                    {
                        BtnSwitch.Content = "Board";
                    }
                    else
                    {
                        BtnSwitch.Content = "Board";
                    }
                    StackPanelPPTButtons.Visibility = Visibility.Visible;
                }
                else
                {
                    BtnSwitch.Content = "Screen";
                    StackPanelPPTButtons.Visibility = Visibility.Collapsed;
                }

                BtnHideInkCanvas.Content = "Hide\nCanvas";
            }
            else
            {


                // Auto-clear Strokes
                // Need to wait for screenshot to complete before clearing strokes
                if (BtnPPTSlideShowEnd.Visibility != Visibility.Visible)
                {
                    if (isLoaded && Settings.Automation.IsAutoClearWhenExitingWritingMode)
                    {
                        if (inkCanvas.Strokes.Count > 0)
                        {
                            if (Settings.Automation.IsAutoSaveStrokesAtClear && inkCanvas.Strokes.Count >
                                Settings.Automation.MinimumAutomationStrokeNumber)
                            {
                                SaveScreenShot(true);
                            }

                            BtnClear_Click(BtnClear, null);
                        }
                    }
                    if (Settings.Canvas.HideStrokeWhenSelecting)
                        inkCanvas.Visibility = Visibility.Collapsed;
                    else
                    {
                        inkCanvas.IsHitTestVisible = false;
                        inkCanvas.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    if (isLoaded && Settings.Automation.IsAutoClearWhenExitingWritingMode && !Settings.PowerPointSettings.IsNoClearStrokeOnSelectWhenInPowerPoint)
                    {
                        if (inkCanvas.Strokes.Count > 0)
                        {
                            if (Settings.Automation.IsAutoSaveStrokesAtClear && inkCanvas.Strokes.Count >
                                Settings.Automation.MinimumAutomationStrokeNumber)
                            {
                                SaveScreenShot(true);
                            }

                            BtnClear_Click(BtnClear, null);
                        }
                    }


                    if (Settings.PowerPointSettings.IsShowStrokeOnSelectInPowerPoint)
                    {
                        inkCanvas.Visibility = Visibility.Visible;
                        inkCanvas.IsHitTestVisible = true;
                    }
                    else
                    {
                        if (Settings.Canvas.HideStrokeWhenSelecting)
                            inkCanvas.Visibility = Visibility.Collapsed;
                        else
                        {
                            inkCanvas.IsHitTestVisible = false;
                            inkCanvas.Visibility = Visibility.Visible;
                        }
                    }
                }



                Main_Grid.Background = Brushes.Transparent;


                GridBackgroundCoverHolder.Visibility = Visibility.Collapsed;
                if (currentMode != 0)
                {
                    SaveStrokes();
                    RestoreStrokes(true);
                }

                if (BtnSwitchTheme.Content.ToString() == "Light")
                {
                    BtnSwitch.Content = "Board";
                }
                else
                {
                    BtnSwitch.Content = "Board";
                }

                StackPanelPPTButtons.Visibility = Visibility.Visible;
                BtnHideInkCanvas.Content = "Show\nCanvas";
            }

            if (Main_Grid.Background == Brushes.Transparent)
            {
                // Desktop / cursor mode. Normally the full tool controls are hidden and only
                // the minimal panel (pen + settings) is shown. When "Keep Toolbar Unfolded" is
                // enabled, keep the full tool controls visible so the toolbar stays expanded.
                if (Settings.Appearance != null && Settings.Appearance.IsAlwaysUnfoldFloatingBar)
                {
                    StackPanelCanvasControls.Visibility = Visibility.Visible;
                    StackPanelCanvacMain.Visibility = Visibility.Visible;
                }
                else
                {
                    StackPanelCanvasControls.Visibility = Visibility.Collapsed;
                    StackPanelCanvacMain.Visibility = Visibility.Visible;
                }
            }
            else
            {
                StackPanelCanvasControls.Visibility = Visibility.Visible;
                StackPanelCanvacMain.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnSwitchSide_Click(object sender, RoutedEventArgs e)
        {
            if (ViewBoxStackPanelMain.HorizontalAlignment == HorizontalAlignment.Right)
            {
                ViewBoxStackPanelMain.HorizontalAlignment = HorizontalAlignment.Left;
                ViewBoxStackPanelShapes.HorizontalAlignment = HorizontalAlignment.Right;
            }
            else
            {
                ViewBoxStackPanelMain.HorizontalAlignment = HorizontalAlignment.Right;
                ViewBoxStackPanelShapes.HorizontalAlignment = HorizontalAlignment.Left;
            }
        }


        private void StackPanel_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (((StackPanel)sender).Visibility == Visibility.Visible)
            {
                GridForLeftSideReservedSpace.Visibility = Visibility.Collapsed;
            }
            else
            {
                GridForLeftSideReservedSpace.Visibility = Visibility.Visible;
            }
        }

        #endregion

        #region Right Side Panel (Buttons - Color)

        /// <summary>
        /// Active pen colour: 0-5 = toolbar swatch index, 6 = custom colour.
        /// Overwritten by <see cref="RestoreLastInkColor"/> during startup.
        /// </summary>
        int inkColor = 0;

        /// <summary>Last colour chosen through the custom colour picker (inkColor == 6).</summary>
        private Color customInkColor = Colors.Red;
        /// <summary>True once the user has recoloured any toolbar swatch, so SetColors() stops overwriting them.</summary>
        private bool hasCustomToolbarColors = false;

        /// <summary>
        /// Writes the custom colour onto the pen without touching canvas visibility.
        /// Safe to call from inside BtnHideInkCanvas_Click / ColorSwitchCheck (no recursion).
        /// </summary>
        private void ApplyCustomColorToPen()
        {
            inkColor = 6;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = customInkColor;
            if (drawingAttributes != null) drawingAttributes.Color = customInkColor;
        }

        const int ColorSwiftOpacityDurationOn = 150;
        const int ColorSwiftOpacityDurationOff = 50;
        private void ColorSwitchCheck()
        {
            //EraserContainer.Background = null;
            ImageEraser.Visibility = Visibility.Visible;
            if (Main_Grid.Background == Brushes.Transparent)
            {
                if (currentMode == 1)
                {
                    currentMode = 0;
                    GridBackgroundCover.Visibility = Visibility.Collapsed;
                }
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
            }

            StrokeCollection strokes = inkCanvas.GetSelectedStrokes();
            if (strokes.Count != 0)
            {
                foreach (Stroke stroke in strokes)
                {
                    try
                    {
                        stroke.DrawingAttributes.Color = inkCanvas.DefaultDrawingAttributes.Color;
                    }
                    catch { }
                }
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
            else
            {
                inkCanvas.IsManipulationEnabled = true;
                drawingShapeMode = 0;
                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                CancelSingleFingerDragMode();
                forceEraser = false;

                UpdateColorSelectionIndicator();
            }

            isLongPressSelected = false;

            ApplyPenCursor();
            RefreshPenCursorPreviews();
            SaveLastInkColor();
        }

        /// <summary>
        /// Moves the tick mark onto the swatch that <see cref="inkColor"/> points at.
        /// </summary>
        private void UpdateColorSelectionIndicator()
        {
            ViewboxBtnColorBlackContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorBlueContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorGreenContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorRedContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorYellowContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorWhiteContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorCustomContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            switch (inkColor)
            {
                case 0:
                    ViewboxBtnColorBlackContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 1:
                    ViewboxBtnColorRedContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 2:
                    ViewboxBtnColorGreenContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 3:
                    ViewboxBtnColorBlueContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 4:
                    ViewboxBtnColorYellowContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 5:
                    ViewboxBtnColorWhiteContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
                case 6:
                    ViewboxBtnColorCustomContent.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOn)));
                    break;
            }
        }

        /// <summary>Colour that <paramref name="index"/> maps to: 0-5 = toolbar swatch, 6 = custom.</summary>
        private Color InkColorForIndex(int index)
        {
            switch (index)
            {
                case 0: return SwatchColor(BtnColorBlack.Background, Colors.Black);
                case 1: return SwatchColor(BtnColorRed.Background, Colors.Red);
                case 2: return SwatchColor(BtnColorGreen.Background, Colors.Green);
                case 3: return SwatchColor(BtnColorBlue.Background, Colors.Blue);
                case 4: return SwatchColor(BtnColorYellow.Background, Colors.Yellow);
                case 5: return SwatchColor(BorderPenColorWhite.Background, StringToColor("#FFFEFEFE"));
                default: return customInkColor;
            }
        }

        /// <summary>
        /// Re-writes the pen colour from the active <see cref="inkColor"/> selection.
        /// No canvas visibility or indicator side effects, so it is safe to call from
        /// inside ColorSwitchCheck / BtnHideInkCanvas_Click.
        /// </summary>
        private void ReapplyActiveInkColor()
        {
            forceEraser = false;
            Color c = InkColorForIndex(inkColor);
            inkCanvas.DefaultDrawingAttributes.Color = c;
            if (drawingAttributes != null) drawingAttributes.Color = c;
        }

        /// <summary>Remembers the active pen colour so the next launch starts with it.</summary>
        private void SaveLastInkColor()
        {
            if (!isLoaded || Settings?.Canvas == null) return;
            Settings.Canvas.LastInkColorIndex = inkColor;
            Settings.Canvas.LastCustomInkColor = customInkColor.ToString();
            SaveSettingsToFile();
        }

        /// <summary>
        /// Restores the pen colour from the previous session. Runs after the toolbar
        /// swatches are loaded, so a colour the user removed from the toolbar is skipped
        /// in favour of the first visible swatch.
        /// </summary>
        private void RestoreLastInkColor()
        {
            try
            {
                if (Settings?.Canvas == null) return;

                if (!string.IsNullOrWhiteSpace(Settings.Canvas.LastCustomInkColor))
                {
                    try
                    {
                        customInkColor = (Color)ColorConverter.ConvertFromString(Settings.Canvas.LastCustomInkColor);
                    }
                    catch { }
                }

                int index = Settings.Canvas.LastInkColorIndex;
                if (index < 0 || index > 6) index = 0;

                var borders = GetToolbarColorBorders();
                if (index < borders.Length && borders[index].Visibility != Visibility.Visible)
                {
                    int fallback = Array.FindIndex(borders, b => b.Visibility == Visibility.Visible);
                    index = fallback >= 0 ? fallback : 0;
                }

                inkColor = index;
                ReapplyActiveInkColor();
                UpdateColorSelectionIndicator();
            }
            catch { }
        }

        /// <summary>
        /// Reads the actual colour off a swatch brush so user-customised toolbar
        /// colours are honoured instead of a hardcoded value.
        /// </summary>
        private static Color SwatchColor(Brush brush, Color fallback)
        {
            return (brush is SolidColorBrush scb) ? scb.Color : fallback;
        }

        private void BtnColorBlack_Click(object sender, RoutedEventArgs e)
        {
            inkColor = 0;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = SwatchColor(BtnColorBlack.Background, Colors.Black);

            ColorSwitchCheck();
        }

        private void BtnColorRed_Click(object sender, RoutedEventArgs e)
        {
            inkColor = 1;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = SwatchColor(BtnColorRed.Background, Colors.Red);
            ColorSwitchCheck();
        }

        private void BtnColorGreen_Click(object sender, RoutedEventArgs e)
        {
            inkColor = 2;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = SwatchColor(BtnColorGreen.Background, Colors.Green);
            ColorSwitchCheck();
        }

        private void BtnColorBlue_Click(object sender, RoutedEventArgs e)
        {
            inkColor = 3;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = SwatchColor(BtnColorBlue.Background, Colors.Blue);
            ColorSwitchCheck();
        }

        private void BtnColorYellow_Click(object sender, RoutedEventArgs e)
        {
            inkColor = 4;
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = SwatchColor(BtnColorYellow.Background, Colors.Yellow);
            ColorSwitchCheck();
        }

        private Color StringToColor(string colorStr)
        {
            Byte[] argb = new Byte[4];
            for (int i = 0; i < 4; i++)
            {
                char[] charArray = colorStr.Substring(i * 2 + 1, 2).ToCharArray();
                //string str = "11";
                Byte b1 = toByte(charArray[0]);
                Byte b2 = toByte(charArray[1]);
                argb[i] = (Byte)(b2 | (b1 << 4));
            }
            return Color.FromArgb(argb[0], argb[1], argb[2], argb[3]);//#FFFFFFFF
        }

        private static byte toByte(char c)
        {
            byte b = (byte)"0123456789ABCDEF".IndexOf(c);
            return b;
        }

        #endregion

        #region Touch Events

        #region Multi-Touch

        bool isInMultiTouchMode = false;
        private void BorderMultiTouchMode_MouseUp(object sender, MouseButtonEventArgs e)
        {
            DeactivateLassoEraserTool();
            if (isInMultiTouchMode)
            {
                inkCanvas.StylusDown -= MainWindow_StylusDown;
                inkCanvas.StylusMove -= MainWindow_StylusMove;
                inkCanvas.StylusUp -= MainWindow_StylusUp;
                inkCanvas.TouchDown -= MainWindow_TouchDown;
                inkCanvas.TouchDown += Main_Grid_TouchDown;
                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                inkCanvas.Children.Clear();
                isInMultiTouchMode = false;
                SymbolIconMultiTouchMode.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.People;
            }
            else
            {
                inkCanvas.StylusDown += MainWindow_StylusDown;
                inkCanvas.StylusMove += MainWindow_StylusMove;
                inkCanvas.StylusUp += MainWindow_StylusUp;
                inkCanvas.TouchDown -= Main_Grid_TouchDown;
                inkCanvas.TouchDown += MainWindow_TouchDown;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.Children.Clear();
                isInMultiTouchMode = true;
                SymbolIconMultiTouchMode.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Contact;
            }
        }

        private void MainWindow_TouchDown(object sender, TouchEventArgs e)
        {
            double boundWidth = e.GetTouchPoint(null).Bounds.Width;
            if (boundWidth > 20)
            {
                inkCanvas.EraserShape = new EllipseStylusShape(boundWidth, boundWidth);
                TouchDownPointsList[e.TouchDevice.Id] = InkCanvasEditingMode.EraseByPoint;
                inkCanvas.EditingMode = InkCanvasEditingMode.EraseByPoint;
            }
            else
            {
                TouchDownPointsList[e.TouchDevice.Id] = InkCanvasEditingMode.None;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
            }
        }

        private void MainWindow_StylusDown(object sender, StylusDownEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            EnsureStuckTouchWatchdog();
            TouchDownPointsList[e.StylusDevice.Id] = InkCanvasEditingMode.None;
        }

        private void MainWindow_StylusUp(object sender, StylusEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            try
            {
                inkCanvas.Strokes.Add(GetStrokeVisual(e.StylusDevice.Id).Stroke);
                inkCanvas.Children.Remove(GetVisualCanvas(e.StylusDevice.Id));

                inkCanvas_StrokeCollected(inkCanvas, new InkCanvasStrokeCollectedEventArgs(GetStrokeVisual(e.StylusDevice.Id).Stroke));
            }
            catch (Exception ex)
            {
                Label.Content = ex.ToString();
            }
            try
            {
                StrokeVisualList.Remove(e.StylusDevice.Id);
                VisualCanvasList.Remove(e.StylusDevice.Id);
                TouchDownPointsList.Remove(e.StylusDevice.Id);
                if (StrokeVisualList.Count == 0 || VisualCanvasList.Count == 0 || TouchDownPointsList.Count == 0)
                {
                    inkCanvas.Children.Clear();
                    StrokeVisualList.Clear();
                    VisualCanvasList.Clear();
                    TouchDownPointsList.Clear();
                }
            }
            catch { }
        }

        private void MainWindow_StylusMove(object sender, StylusEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            try
            {
                if (GetTouchDownPointsList(e.StylusDevice.Id) != InkCanvasEditingMode.None) return;
                try
                {
                    if (e.StylusDevice.StylusButtons[1].StylusButtonState == StylusButtonState.Down) return;
                }
                catch { }
                var strokeVisual = GetStrokeVisual(e.StylusDevice.Id);
                var stylusPointCollection = e.GetStylusPoints(this);
                foreach (var stylusPoint in stylusPointCollection)
                {
                    strokeVisual.Add(new StylusPoint(stylusPoint.X, stylusPoint.Y, stylusPoint.PressureFactor));
                }

                strokeVisual.Redraw();
            }
            catch { }
        }

        private StrokeVisual GetStrokeVisual(int id)
        {
            if (StrokeVisualList.TryGetValue(id, out var visual))
            {
                return visual;
            }

            var strokeVisual = new StrokeVisual(inkCanvas.DefaultDrawingAttributes.Clone());
            StrokeVisualList[id] = strokeVisual;
            StrokeVisualList[id] = strokeVisual;
            var visualCanvas = new VisualCanvas(strokeVisual);
            VisualCanvasList[id] = visualCanvas;
            inkCanvas.Children.Add(visualCanvas);

            return strokeVisual;
        }

        private VisualCanvas GetVisualCanvas(int id)
        {
            if (VisualCanvasList.TryGetValue(id, out var visualCanvas))
            {
                return visualCanvas;
            }
            return null;
        }

        private InkCanvasEditingMode GetTouchDownPointsList(int id)
        {
            if (TouchDownPointsList.TryGetValue(id, out var inkCanvasEditingMode))
            {
                return inkCanvasEditingMode;
            }
            return inkCanvas.EditingMode;
        }

        private Dictionary<int, InkCanvasEditingMode> TouchDownPointsList { get; } = new Dictionary<int, InkCanvasEditingMode>();
        private Dictionary<int, StrokeVisual> StrokeVisualList { get; } = new Dictionary<int, StrokeVisual>();
        private Dictionary<int, VisualCanvas> VisualCanvasList { get; } = new Dictionary<int, VisualCanvas>();

        #endregion

        int lastTouchDownTime = 0, lastTouchUpTime = 0;

        Point iniP = new Point(0, 0);
        bool isLastTouchEraser = false;
        private bool forcePointEraser = true;
        private bool _lockSmith = false; //Temporarily disable two-finger gestures

        private void Main_Grid_TouchDown(object sender, TouchEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            EnsureStuckTouchWatchdog();
            BorderClearInDelete.Visibility = Visibility.Collapsed;
            if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
            {
                BorderDrawShape.Visibility = Visibility.Collapsed;
            }

            if (NeedUpdateIniP())
            {
                iniP = e.GetTouchPoint(inkCanvas).Position;
            }
            if (drawingShapeMode == 9 && isFirstTouchCuboid == false)
            {
                MouseTouchMove(iniP);
            }
            inkCanvas.Opacity = 1;
            double boundsWidth = GetTouchBoundWidth(e);
            var eraserMultiplier = 1d;
            if (!Settings.Advanced.EraserBindTouchMultiplier && Settings.Advanced.IsSpecialScreen) eraserMultiplier = 1 / Settings.Advanced.TouchMultiplier;
            if (boundsWidth > BoundsWidth)
            {
                isLastTouchEraser = true;
                if (drawingShapeMode == 0 && forceEraser) return;
                if (boundsWidth > BoundsWidth * 2.5)
                {
                    double k = 1;
                    switch (Settings.Canvas.EraserSize)
                    {
                        case 0:
                            k = 0.5;
                            break;
                        case 1:
                            k = 0.8;
                            break;
                        case 3:
                            k = 1.25;
                            break;
                        case 4:
                            k = 1.8;
                            break;
                    }
                    inkCanvas.EraserShape = new EllipseStylusShape(boundsWidth * 1.5 * k * eraserMultiplier, boundsWidth * 1.5 * k * eraserMultiplier);
                    inkCanvas.EditingMode = InkCanvasEditingMode.EraseByPoint;
                }
                else
                {
                    if (StackPanelPPTControls.Visibility == Visibility.Visible && inkCanvas.Strokes.Count == 0 && Settings.PowerPointSettings.IsEnableFingerGestureSlideShowControl)
                    {
                        isLastTouchEraser = false;
                        inkCanvas.EditingMode = InkCanvasEditingMode.GestureOnly;
                        inkCanvas.Opacity = 0.1;
                    }
                    else
                    {
                        //inkCanvas.EraserShape = new RectangleStylusShape(8, 8); //old old
                        //inkCanvas.EraserShape = forcePointEraser ? new EllipseStylusShape(50, 50) : new EllipseStylusShape(5, 5); //last
                        //inkCanvas.EraserShape = new EllipseStylusShape(boundsWidth * 1.5, boundsWidth * 1.5); //old old
                        //inkCanvas.EditingMode = forcePointEraser ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.EraseByStroke; //last
                        inkCanvas.EraserShape = new EllipseStylusShape(5, 5);
                        inkCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    }
                }
            }
            else
            {
                isLastTouchEraser = false;
                inkCanvas.EraserShape = forcePointEraser ? new EllipseStylusShape(50, 50) : new EllipseStylusShape(5, 5);
                if (forceEraser) return;
                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            }
        }

        public double GetTouchBoundWidth(TouchEventArgs e)
        {
            var args = e.GetTouchPoint(null).Bounds;
            double value;
            if (!Settings.Advanced.IsQuadIR) value = args.Width;
            else value = Math.Sqrt(args.Width * args.Height); //Quad IR
            if (Settings.Advanced.IsSpecialScreen) value *= Settings.Advanced.TouchMultiplier;
            return value;
        }

        //Record touch device ID
        private List<int> dec = new List<int>();
        //Center point
        System.Windows.Point centerPoint;
        InkCanvasEditingMode lastInkCanvasEditingMode = InkCanvasEditingMode.Ink;
        bool isSingleFingerDragMode = false;

        /// <summary>
        /// True only while a multi-contact gesture (or single finger drag) has parked the editing
        /// mode in None. Shape drawing also parks the mode in None, so the flag is what tells the
        /// two apart when the contact is lifted.
        /// </summary>
        private bool isEditingModeSuppressedByGesture = false;

        /// <summary>Timestamp of the last touch or stylus event, used by the stuck contact watchdog.</summary>
        private DateTime lastTouchActivityTime = DateTime.MinValue;

        private DispatcherTimer timerStuckTouchWatchdog;

        /// <summary>
        /// A contact has to look abandoned for this long before the watchdog drops it. Real
        /// contacts keep sending move events, so this only ever hits leftovers.
        /// </summary>
        private const int StuckTouchTimeoutMs = 1200;

        //Prevent accidental touch from clothing causing ink to disappear

        private void inkCanvas_PreviewTouchDown(object sender, TouchEventArgs e)
        {
            if (TryHandleLassoTouchDown(e)) return;
            RegisterTouchContact(e.TouchDevice.Id);
            //When only 1 device, record center point
            if (dec.Count == 1)
            {
                TouchPoint touchPoint = e.GetTouchPoint(inkCanvas);
                centerPoint = touchPoint.Position;

                //Record StrokeCollection when first finger touches
                lastTouchDownStrokeCollection = inkCanvas.Strokes.Clone();
            }
            //When 2 or more devices, disable pen function
            if (dec.Count > 1 || isSingleFingerDragMode || !Settings.Gesture.IsEnableTwoFingerGesture)
            {
                if (isInMultiTouchMode || !Settings.Gesture.IsEnableTwoFingerGesture) return;
                if (inkCanvas.EditingMode != InkCanvasEditingMode.None && inkCanvas.EditingMode != InkCanvasEditingMode.Select)
                {
                    lastInkCanvasEditingMode = inkCanvas.EditingMode;
                    inkCanvas.EditingMode = InkCanvasEditingMode.None;
                    isEditingModeSuppressedByGesture = true;
                }
            }
        }

        /// <summary>
        /// Books a contact into <see cref="dec"/>. Ids are never allowed in twice: a duplicate
        /// would survive the single Remove on touch up and permanently make the canvas think a
        /// finger is still down, which silently kills pen input.
        /// </summary>
        private void RegisterTouchContact(int touchDeviceId)
        {
            lastTouchActivityTime = DateTime.Now;
            EnsureStuckTouchWatchdog();
            if (!dec.Contains(touchDeviceId)) dec.Add(touchDeviceId);
        }

        /// <summary>
        /// Hands the editing mode back after a gesture. Only touches the mode that this class
        /// parked itself, so shape drawing and the select tool are left alone.
        /// </summary>
        private void RestoreEditingModeAfterGesture()
        {
            if (!isEditingModeSuppressedByGesture) return;
            isEditingModeSuppressedByGesture = false;
            if (isInMultiTouchMode) return;
            if (inkCanvas.EditingMode == InkCanvasEditingMode.None)
            {
                inkCanvas.EditingMode = lastInkCanvasEditingMode;
            }
        }

        /// <summary>
        /// Watchdog for contacts that never report a touch up. Pen tablets lose the up event when
        /// the stylus leaves the mapped area or drops out of range, and every lost up used to stay
        /// in <see cref="dec"/> forever. From then on the canvas believed a second finger was down
        /// and parked itself in None on every pen down, so the pen stopped drawing while the mouse
        /// carried on working. Only an app restart cleared it.
        /// </summary>
        private void EnsureStuckTouchWatchdog()
        {
            if (timerStuckTouchWatchdog != null) return;

            timerStuckTouchWatchdog = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            timerStuckTouchWatchdog.Tick += StuckTouchWatchdog_Tick;
            timerStuckTouchWatchdog.Start();
        }

        private void StuckTouchWatchdog_Tick(object sender, EventArgs e)
        {
            bool hasTouchState = dec.Count != 0 || isWaitUntilNextTouchDown || TouchDownPointsList.Count != 0;
            if (!hasTouchState) return;

            // A contact that is genuinely resting on the tablet keeps the timestamp fresh through
            // its move events, so only give up once nothing has been heard for a while.
            if ((DateTime.Now - lastTouchActivityTime).TotalMilliseconds < StuckTouchTimeoutMs) return;

            // Ask the framework which contacts it still knows about. Ids that are gone from that
            // set never delivered their touch up to us.
            var live = new HashSet<int>();
            AddLiveTouchIds(Main_Grid, live);
            AddLiveTouchIds(inkCanvas, live);
            AddLiveTouchIds(GridInkCanvasSelectionCover, live);

            int abandoned = dec.RemoveAll(id => !live.Contains(id));

            if (live.Count == 0)
            {
                ClearStuckTouchState(abandoned);
                return;
            }

            if (abandoned > 0)
            {
                RestoreEditingModeAfterGesture();
                LogHelper.WriteLogToFile(
                    "Touch watchdog | dropped " + abandoned + " abandoned contact(s)",
                    LogHelper.LogType.Event);
            }
        }

        private static void AddLiveTouchIds(UIElement element, HashSet<int> ids)
        {
            if (element == null) return;
            try
            {
                foreach (TouchDevice device in element.TouchesOver) ids.Add(device.Id);
                foreach (TouchDevice device in element.TouchesCapturedWithin) ids.Add(device.Id);
            }
            catch { }
        }

        private void ClearStuckTouchState(int abandoned)
        {
            abandoned += dec.Count;
            dec.Clear();
            isWaitUntilNextTouchDown = false;
            // Never cut a mouse drag short: the user may be drawing a shape right now.
            if (Mouse.LeftButton != MouseButtonState.Pressed) isMouseDown = false;
            inkCanvas.Opacity = 1;
            RestoreEditingModeAfterGesture();

            // Multi-touch mode keeps its own per-contact bookkeeping, and a lost stylus up leaves
            // ghost preview visuals behind on the canvas.
            if (TouchDownPointsList.Count != 0 || StrokeVisualList.Count != 0 || VisualCanvasList.Count != 0)
            {
                foreach (var visualCanvas in VisualCanvasList.Values)
                {
                    try { inkCanvas.Children.Remove(visualCanvas); }
                    catch { }
                }
                TouchDownPointsList.Clear();
                StrokeVisualList.Clear();
                VisualCanvasList.Clear();
            }

            if (abandoned > 0)
            {
                LogHelper.WriteLogToFile(
                    "Touch watchdog | dropped " + abandoned + " abandoned contact(s) and restored input",
                    LogHelper.LogType.Event);
            }
        }

        private void inkCanvas_PreviewTouchUp(object sender, TouchEventArgs e)
        {
            if (TryHandleLassoTouchUp(e)) return;
            lastTouchActivityTime = DateTime.Now;
            //Switch back to previous state after gesture completes
            if (dec.Count > 1)
            {
                RestoreEditingModeAfterGesture();
            }
            dec.Remove(e.TouchDevice.Id);
            inkCanvas.Opacity = 1;
            if (dec.Count == 0)
            {
                // The last contact is gone, so nothing may stay parked in None on our account.
                RestoreEditingModeAfterGesture();
                if (lastTouchDownStrokeCollection.Count() != inkCanvas.Strokes.Count() &&
                    !(drawingShapeMode == 9 && !isFirstTouchCuboid))
                {
                    int whiteboardIndex = CurrentWhiteboardIndex;
                    if (currentMode == 0)
                    {
                        whiteboardIndex = 0;
                    }
                    strokeCollections[whiteboardIndex] = lastTouchDownStrokeCollection;
                }
            }
        }
        private void inkCanvas_ManipulationStarting(object sender, ManipulationStartingEventArgs e)
        {
            e.Mode = ManipulationModes.All;
        }

        private void inkCanvas_ManipulationInertiaStarting(object sender, ManipulationInertiaStartingEventArgs e)
        {

        }

        private void Main_Grid_ManipulationCompleted(object sender, ManipulationCompletedEventArgs e)
        {
            if (e.Manipulators.Count() == 0)
            {
                if (forceEraser) return;
                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            }
        }

        private void Main_Grid_ManipulationDelta(object sender, ManipulationDeltaEventArgs e)
        {
            if (isInMultiTouchMode || !Settings.Gesture.IsEnableTwoFingerGesture || _lockSmith) return;
            if ((dec.Count >= 2 && (Settings.PowerPointSettings.IsEnableTwoFingerGestureInPresentationMode || StackPanelPPTControls.Visibility != Visibility.Visible || StackPanelPPTButtons.Visibility == Visibility.Collapsed)) || isSingleFingerDragMode)
            {
                ManipulationDelta md = e.DeltaManipulation;
                Vector trans = md.Translation;  // Get translation vector
                double rotate = md.Rotation;  // Get rotation angle
                Vector scale = md.Scale;  // Get scale factor

                Matrix m = new Matrix();

                // Find center of element and then transform to get current location of center
                FrameworkElement fe = e.Source as FrameworkElement;
                Point center = new Point(fe.ActualWidth / 2, fe.ActualHeight / 2);
                center = m.Transform(center);  // Transform to center point for matrix scale and rotation

                // Update matrix to reflect translation/rotation
                if (Settings.Gesture.IsEnableTwoFingerTranslate)
                    m.Translate(trans.X, trans.Y);  // Translate
                if (Settings.Gesture.IsEnableTwoFingerRotation)
                    m.RotateAt(rotate, center.X, center.Y);  // Rotate
                if (Settings.Gesture.IsEnableTwoFingerZoom)
                    m.ScaleAt(scale.X, scale.Y, center.X, center.Y);  // Scale

                // Only rewrite pen widths when actually zooming. On a pure drag the scale
                // is 1, and each write triggers attribute-clone bookkeeping per stroke.
                bool isScaling = Settings.Gesture.IsEnableTwoFingerZoom
                                 && (Math.Abs(md.Scale.X - 1.0) > 0.0001
                                  || Math.Abs(md.Scale.Y - 1.0) > 0.0001);

                StrokeCollection strokes = inkCanvas.GetSelectedStrokes();
                if (strokes.Count != 0)
                {
                    _manipulationStrokeCountHint = strokes.Count;
                    try
                    {
                        foreach (Stroke stroke in strokes)
                        {
                            stroke.Transform(m, false);

                            foreach (Circle circle in circles)
                            {
                                if (stroke == circle.Stroke)
                                {
                                    circle.R = GetDistance(circle.Stroke.StylusPoints[0].ToPoint(), circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].ToPoint()) / 2;
                                    circle.Centroid = new Point((circle.Stroke.StylusPoints[0].X + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].X) / 2,
                                                                (circle.Stroke.StylusPoints[0].Y + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].Y) / 2);
                                    break;
                                }
                            }

                            if (isScaling)
                            {
                                try
                                {
                                    stroke.DrawingAttributes.Width *= md.Scale.X;
                                    stroke.DrawingAttributes.Height *= md.Scale.Y;
                                }
                                catch { }
                            }
                        }
                    }
                    finally
                    {
                        _manipulationStrokeCountHint = 0;
                    }
                }
                else
                {
                    _manipulationStrokeCountHint = inkCanvas.Strokes.Count;
                    try
                    {
                        foreach (Stroke stroke in inkCanvas.Strokes)
                        {
                            stroke.Transform(m, false);

                            if (isScaling)
                            {
                                try
                                {
                                    stroke.DrawingAttributes.Width *= md.Scale.X;
                                    stroke.DrawingAttributes.Height *= md.Scale.Y;
                                }
                                catch { }
                            }
                        }
                    }
                    finally
                    {
                        _manipulationStrokeCountHint = 0;
                    }
                    foreach (Circle circle in circles)
                    {
                        circle.R = GetDistance(circle.Stroke.StylusPoints[0].ToPoint(), circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].ToPoint()) / 2;
                        circle.Centroid = new Point((circle.Stroke.StylusPoints[0].X + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].X) / 2,
                                                    (circle.Stroke.StylusPoints[0].Y + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].Y) / 2);
                    }
                }
            }
        }

        #endregion Touch Events

        #region PowerPoint

        public static Microsoft.Office.Interop.PowerPoint.Application pptApplication = null;
        public static Microsoft.Office.Interop.PowerPoint.Presentation presentation = null;
        public static Microsoft.Office.Interop.PowerPoint.Slides slides = null;
        public static Microsoft.Office.Interop.PowerPoint.Slide slide = null;
        public static int slidescount = 0;
        private void BtnCheckPPT_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                pptApplication = (Microsoft.Office.Interop.PowerPoint.Application)Marshal.GetActiveObject("PowerPoint.Application");
                //pptApplication.SlideShowWindows[1].View.Next();
                if (pptApplication != null)
                {
                    //Get presentation object
                    presentation = pptApplication.ActivePresentation;
                    pptApplication.SlideShowBegin += PptApplication_SlideShowBegin;
                    pptApplication.SlideShowNextSlide += PptApplication_SlideShowNextSlide;
                    pptApplication.SlideShowEnd += PptApplication_SlideShowEnd;
                    // Get slides collection
                    slides = presentation.Slides;
                    // Get slide count
                    slidescount = slides.Count;
                    memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];
                    // Get current selected slide
                    try
                    {
                        // In normal view, this gets the current selected slide object
                        // However, in reading mode this throws an exception
                        slide = slides[pptApplication.ActiveWindow.Selection.SlideRange.SlideNumber];
                    }
                    catch
                    {
                        // When exception in reading mode, use this method to get current slide
                        slide = pptApplication.SlideShowWindows[1].View.Slide;
                    }
                }

                if (pptApplication == null) throw new Exception();
                //BtnCheckPPT.Visibility = Visibility.Collapsed;
                StackPanelPPTControls.Visibility = Visibility.Visible;
            }
            catch
            {
                //BtnCheckPPT.Visibility = Visibility.Visible;
                StackPanelPPTControls.Visibility = Visibility.Collapsed;
                MessageBox.Show("Slide not found");
            }
        }
        private void ToggleSwitchSupportWPS_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.IsSupportWPS = ToggleSwitchSupportWPS.IsOn;
            SaveSettingsToFile();
        }

        public static bool isWPSSupportOn => Settings.PowerPointSettings.IsSupportWPS;

        public static bool IsShowingRestoreHiddenSlidesWindow = false;

        public static bool IsNotifyPreviousPageWindowShown = false;

        private void TimerCheckPPT_Elapsed(object sender, ElapsedEventArgs e)
        {
            if (IsShowingRestoreHiddenSlidesWindow) return;
            try
            {
                Process[] processes = Process.GetProcessesByName("wpp");
                if (processes.Length > 0 && !isWPSSupportOn)
                {
                    return;
                }

                //Pre-creating PowerPoint instance below will remove the PowerPoint splash screen
                //pptApplication = (Microsoft.Office.Interop.PowerPoint.Application)Activator.CreateInstance(Marshal.GetTypeFromCLSID(new Guid("91493441-5A91-11CF-8700-00AA0060263B")));
                //new ComAwareEventInfo(typeof(EApplication_Event), "SlideShowBegin").AddEventHandler(pptApplication, new EApplication_SlideShowBeginEventHandler(this.PptApplication_SlideShowBegin));
                //new ComAwareEventInfo(typeof(EApplication_Event), "SlideShowEnd").AddEventHandler(pptApplication, new EApplication_SlideShowEndEventHandler(this.PptApplication_SlideShowEnd));
                //new ComAwareEventInfo(typeof(EApplication_Event), "SlideShowNextSlide").AddEventHandler(pptApplication, new EApplication_SlideShowNextSlideEventHandler(this.PptApplication_SlideShowNextSlide));
                //ConfigHelper.Instance.IsInitApplicationSuccessful = true;

                pptApplication = (Microsoft.Office.Interop.PowerPoint.Application)Marshal.GetActiveObject("PowerPoint.Application");

                if (pptApplication != null)
                {
                    timerCheckPPT.Stop();
                    //Get presentation object
                    presentation = pptApplication.ActivePresentation;
                    pptApplication.PresentationClose += PptApplication_PresentationClose;
                    pptApplication.SlideShowBegin += PptApplication_SlideShowBegin;
                    pptApplication.SlideShowNextSlide += PptApplication_SlideShowNextSlide;
                    pptApplication.SlideShowEnd += PptApplication_SlideShowEnd;
                    // Get slides collection
                    slides = presentation.Slides;

                    // Get slide count
                    slidescount = slides.Count;
                    memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];
                    // Get current selected slide
                    try
                    {
                        // In normal view, this gets the current selected slide object
                        // However, in reading mode this throws an exception
                        slide = slides[pptApplication.ActiveWindow.Selection.SlideRange.SlideNumber];
                    }
                    catch
                    {
                        // When exception in reading mode, use this method to get current slide
                        slide = pptApplication.SlideShowWindows[1].View.Slide;
                    }
                }

                if (pptApplication == null) return;
                //BtnCheckPPT.Visibility = Visibility.Collapsed;

                // Jump to last played page
                if (Settings.PowerPointSettings.IsNotifyPreviousPage)
                    Application.Current.Dispatcher.BeginInvoke(() =>
                        {
                            string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                                                       @"\Ink Canvas Strokes\Auto Saved\Presentations\";
                            string folderPath = defaultFolderPath + presentation.Name + "_" + presentation.Slides.Count;
                            if (File.Exists(folderPath + "/Position") & !IsNotifyPreviousPageWindowShown) //Check if NotifyPreviousPage window already exists
                            {
                                if (int.TryParse(File.ReadAllText(folderPath + "/Position"), out var page))
                                {
                                    IsNotifyPreviousPageWindowShown= true;
                                    if (page <= 0) return;
                                    new YesOrNoNotificationWindow($"Last played at slide {page}, jump to it now?", () =>
                                    {
                                        if (pptApplication.SlideShowWindows.Count >= 1)
                                        {
                                            // If already playing, jump
                                            presentation.SlideShowWindow.View.GotoSlide(page);
                                        }
                                        else
                                        {
                                            presentation.Windows[1].View.GotoSlide(page);
                                        }
                                    }).ShowDialog();
                                }
                            }
                        }, DispatcherPriority.Normal);


                //Check for hidden slides
                if (Settings.PowerPointSettings.IsNotifyHiddenPage)
                {
                    bool isHaveHiddenSlide = false;
                    foreach (Slide slide in slides)
                    {
                        if (slide.SlideShowTransition.Hidden == Microsoft.Office.Core.MsoTriState.msoTrue)
                        {
                            isHaveHiddenSlide = true;
                            break;
                        }
                    }

                    Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        if (isHaveHiddenSlide && !IsShowingRestoreHiddenSlidesWindow)
                        {
                            IsShowingRestoreHiddenSlidesWindow = true;
                            new YesOrNoNotificationWindow("Hidden slides detected in this presentation. Unhide them?",
                                () =>
                                {
                                    foreach (Slide slide in slides)
                                    {
                                        if (slide.SlideShowTransition.Hidden ==
                                            Microsoft.Office.Core.MsoTriState.msoTrue)
                                        {
                                            slide.SlideShowTransition.Hidden =
                                                Microsoft.Office.Core.MsoTriState.msoFalse;
                                        }
                                    }
                                }).ShowDialog();
                        }



                        BtnPPTSlideShow.Visibility = Visibility.Visible;
                    }, DispatcherPriority.Normal);
                }

                //If slideshow already started, enter canvas mode immediately
                if (pptApplication.SlideShowWindows.Count >= 1)
                {
                    PptApplication_SlideShowBegin(pptApplication.SlideShowWindows[1]);
                }
            }
            catch
            {
                //StackPanelPPTControls.Visibility = Visibility.Collapsed;
                Application.Current.Dispatcher.Invoke(() =>
                {
                    BtnPPTSlideShow.Visibility = Visibility.Collapsed;
                });
                timerCheckPPT.Start();
            }
        }

        private void PptApplication_PresentationClose(Presentation Pres)
        {
            pptApplication.PresentationClose -= PptApplication_PresentationClose;
            pptApplication.SlideShowBegin -= PptApplication_SlideShowBegin;
            pptApplication.SlideShowNextSlide -= PptApplication_SlideShowNextSlide;
            pptApplication.SlideShowEnd -= PptApplication_SlideShowEnd;
            pptApplication = null;
            timerCheckPPT.Start();
            Application.Current.Dispatcher.Invoke(() =>
            {
                //BtnPPTSlideShow.Visibility = Visibility.Collapsed;
                BtnPPTSlideShowEnd.Visibility = Visibility.Collapsed;
            });
        }

        bool isPresentationHaveBlackSpace = false;


        private string pptName = null;
        int currentShowPosition = -1;
        //bool isButtonBackgroundTransparent = true; //This variable is only for slideshow optimization
        private void PptApplication_SlideShowBegin(SlideShowWindow Wn)
        {
            LogHelper.WriteLogToFile("PowerPoint Application Slide Show Begin", LogHelper.LogType.Event);
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (currentMode == 1)
                {
                    // Exit canvas mode
                    BtnSwitch_Click(null, null);
                }

                //Adjust colors
                double screenRatio = SystemParameters.PrimaryScreenWidth / SystemParameters.PrimaryScreenHeight;
                if (Math.Abs(screenRatio - 16.0 / 9) <= -0.01)
                {
                    if (Wn.Presentation.PageSetup.SlideWidth / Wn.Presentation.PageSetup.SlideHeight < 1.65)
                    {
                        isPresentationHaveBlackSpace = true;
                        //isButtonBackgroundTransparent = ToggleSwitchTransparentButtonBackground.IsOn;

                        if (BtnSwitchTheme.Content.ToString() == "Dark")
                        {
                            //Light
                            BtnExit.Foreground = Brushes.White;
                            SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                            //BtnExit.Background = new SolidColorBrush(StringToColor("#AACCCCCC"));
                        }
                        else
                        {
                            //Dark
                            //BtnExit.Background = new SolidColorBrush(StringToColor("#AA555555"));
                        }
                    }
                }
                else if (screenRatio == -256 / 135)
                {

                }

                slidescount = Wn.Presentation.Slides.Count;
                previousSlideID = 0;
                memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];

                pptName = Wn.Presentation.Name;
                LogHelper.NewLog("Name: " + Wn.Presentation.Name);
                LogHelper.NewLog("Slides Count: " + slidescount.ToString());

                //Check for existing ink and load
                if (Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint)
                {
                    string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\Ink Canvas Strokes\Auto Saved\Presentations\";
                    if (Directory.Exists(defaultFolderPath + Wn.Presentation.Name + "_" + Wn.Presentation.Slides.Count))
                    {
                        LogHelper.WriteLogToFile("Found saved strokes", LogHelper.LogType.Trace);
                        FileInfo[] files = new DirectoryInfo(defaultFolderPath + Wn.Presentation.Name + "_" + Wn.Presentation.Slides.Count).GetFiles();
                        int count = 0;
                        foreach (FileInfo file in files)
                        {
                            if (file.Name != "Position")
                            {
                                int i = -1;
                                try
                                {
                                    i = int.Parse(System.IO.Path.GetFileNameWithoutExtension(file.Name));
                                    //var fs = new FileStream(file.FullName, FileMode.Open, FileAccess.Read);
                                    //MemoryStream ms = new MemoryStream(File.ReadAllBytes(file.FullName));
                                    //new StrokeCollection(fs).Save(ms);
                                    //ms.Position = 0;
                                    memoryStreams[i] = new MemoryStream(File.ReadAllBytes(file.FullName));
                                    memoryStreams[i].Position = 0;
                                    count++;
                                }
                                catch (Exception ex)
                                {
                                    LogHelper.WriteLogToFile(string.Format("Failed to load strokes on Slide {0}\n{1}", i, ex.ToString()), LogHelper.LogType.Error);
                                }
                            }
                        }
                        LogHelper.WriteLogToFile(string.Format("Loaded {0} saved strokes", count.ToString()));
                    }
                }

                pointDesktop = new Point(ViewboxFloatingBar.Margin.Left, ViewboxFloatingBar.Margin.Top);
                pointPPT = new Point(-1, -1);

                StackPanelPPTControls.Visibility = Visibility.Visible;
                BtnPPTSlideShow.Visibility = Visibility.Collapsed;
                BtnPPTSlideShowEnd.Visibility = Visibility.Visible;
                ViewBoxStackPanelMain.Margin = new Thickness(10, 10, 10, 10);

                if (Settings.PowerPointSettings.IsShowCanvasAtNewSlideShow && Main_Grid.Background == Brushes.Transparent)
                {
                    if (currentMode != 0)
                    {
                        currentMode = 0;
                        GridBackgroundCover.Visibility = Visibility.Collapsed;

                        //SaveStrokes();
                        ClearStrokes(true);

                        if (BtnSwitchTheme.Content.ToString() == "Light")
                        {
                            BtnSwitch.Content = "Board";
                        }
                        else
                        {
                            BtnSwitch.Content = "Board";
                        }
                        StackPanelPPTButtons.Visibility = Visibility.Visible;
                    }
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }
                //if (GridBackgroundCover.Visibility == Visibility.Visible)
                //{
                //    SaveStrokes();
                //    currentMode = 0;
                //    GridBackgroundCover.Visibility = Visibility.Hidden;
                //}

                ClearStrokes(true);

                SetBorderFloatingBarMainControlsVisibility(true, false);
                BorderPenColorRed_MouseUp(BorderPenColorRed, null);

                if (Settings.PowerPointSettings.IsShowCanvasAtNewSlideShow == false)
                {
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }

                isEnteredSlideShowEndEvent = false;
                PptNavigationTextBlock.Text = $"{Wn.View.CurrentShowPosition}/{Wn.Presentation.Slides.Count}";
                LogHelper.NewLog("PowerPoint Slide Show Loading process complete");

                new Thread(new ThreadStart(() =>
                {
                    Thread.Sleep(100);
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                    });
                })).Start();
            });
            //previousSlideID = Wn.View.CurrentShowPosition;
            ////Check for existing ink and load current page
            //if (Settings.Automation.IsAutoSaveStrokesInPowerPoint)
            //{
            //    try
            //    {
            //        if (memoryStreams[Wn.View.CurrentShowPosition].Length > 0)
            //        {
            //            Application.Current.Dispatcher.Invoke(() =>
            //            {
            //                inkCanvas.Strokes = new System.Windows.Ink.StrokeCollection(memoryStreams[Wn.View.CurrentShowPosition]);
            //            });
            //        }
            //    }
            //    catch (Exception ex)
            //    {
            //        LogHelper.WriteLogToFile(string.Format("Failed to load strokes for current slide (Slide {0})\n{1}", Wn.View.CurrentShowPosition, ex.ToString()), LogHelper.LogType.Error);
            //    }
            //}
        }

        bool isEnteredSlideShowEndEvent = false; //Prevent duplicate calls causing ink save failure
        private void PptApplication_SlideShowEnd(Presentation Pres)
        {
            IsNotifyPreviousPageWindowShown = false;
            LogHelper.WriteLogToFile(string.Format("PowerPoint Slide Show End"), LogHelper.LogType.Event);
            if (isEnteredSlideShowEndEvent)
            {
                LogHelper.WriteLogToFile("Detected previous entrance, returning");
                return;
            }
            isEnteredSlideShowEndEvent = true;
            if (Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint)
            {
                string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\Ink Canvas Strokes\Auto Saved\Presentations\";
                string folderPath = defaultFolderPath + Pres.Name + "_" + Pres.Slides.Count;
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }
                try
                {
                    File.WriteAllText(folderPath + "/Position", previousSlideID.ToString());
                }
                catch { }
                Application.Current.Dispatcher.Invoke(() =>
                {
                    try
                    {
                        MemoryStream ms = new MemoryStream();
                        inkCanvas.Strokes.Save(ms);
                        ms.Position = 0;
                        memoryStreams[currentShowPosition] = ms;
                    }
                    catch { }
                });
                for (int i = 1; i <= Pres.Slides.Count; i++)
                {
                    if (memoryStreams[i] != null)
                    {
                        try
                        {
                            if (memoryStreams[i].Length > 8)
                            {
                                byte[] srcBuf = new Byte[memoryStreams[i].Length];
                                memoryStreams[i].Position = 0;
                                int byteLength = memoryStreams[i].Read(srcBuf, 0, srcBuf.Length);
                                File.WriteAllBytes(folderPath + @"\" + i.ToString("0000") + ".icstk", srcBuf);
                                LogHelper.WriteLogToFile(string.Format("Saved strokes for Slide {0}, size={1}, byteLength={2}", i.ToString(), memoryStreams[i].Length, byteLength));
                            }
                            else
                            {
                                File.Delete(folderPath + @"\" + i.ToString("0000") + ".icstk");
                            }
                        }
                        catch (Exception ex)
                        {
                            LogHelper.WriteLogToFile(string.Format("Failed to save strokes for Slide {0}\n{1}", i, ex.ToString()), LogHelper.LogType.Error);
                            File.Delete(folderPath + @"\" + i.ToString("0000") + ".icstk");
                        }
                    }
                }
            }

            Application.Current.Dispatcher.Invoke(() =>
            {
                isPresentationHaveBlackSpace = false;

                if (BtnSwitchTheme.Content.ToString() == "Dark")
                {
                    //Light
                    BtnExit.Foreground = Brushes.Black;
                    SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                    ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
                }
                else
                {
                    //Dark
                }

                BtnPPTSlideShow.Visibility = Visibility.Visible;
                BtnPPTSlideShowEnd.Visibility = Visibility.Collapsed;
                StackPanelPPTControls.Visibility = Visibility.Collapsed;
                ViewBoxStackPanelMain.Margin = new Thickness(10, 10, 10, 55);

                if (currentMode != 0)
                {
                    currentMode = 0;
                    GridBackgroundCover.Visibility = Visibility.Collapsed;

                    //SaveStrokes();
                    ClearStrokes(true);
                    //RestoreStrokes(true);

                    if (BtnSwitchTheme.Content.ToString() == "Light")
                    {
                        BtnSwitch.Content = "Board";
                    }
                    else
                    {
                        BtnSwitch.Content = "Board";
                    }
                    StackPanelPPTButtons.Visibility = Visibility.Visible;
                }
                //if (GridBackgroundCover.Visibility == Visibility.Visible)
                //{
                //    SaveStrokes();
                //}


                ClearStrokes(true);

                if (Main_Grid.Background != Brushes.Transparent)
                {
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }

                if (pointDesktop != new Point(-1, -1))
                {
                    SetFloatingBarPosition(pointDesktop.X, pointDesktop.Y);
                }
            });
        }

        int previousSlideID = 0;
        MemoryStream[] memoryStreams = new MemoryStream[200];

        private void PptApplication_SlideShowNextSlide(SlideShowWindow Wn)
        {
            LogHelper.WriteLogToFile(string.Format("PowerPoint Next Slide (Slide {0})", Wn.View.CurrentShowPosition), LogHelper.LogType.Event);
            if (Wn.View.CurrentShowPosition != previousSlideID)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    MemoryStream ms = new MemoryStream();
                    inkCanvas.Strokes.Save(ms);
                    ms.Position = 0;
                    if (previousSlideID >= 0 && previousSlideID < memoryStreams.Length)
                        memoryStreams[previousSlideID] = ms;

                    if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber && Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint && !_isPptClickingBtnTurned)
                        SaveScreenShot(true, Wn.Presentation.Name + "/" + Wn.View.CurrentShowPosition);
                    _isPptClickingBtnTurned = false;

                    ClearStrokes(true);
                    timeMachine.ClearStrokeHistory();

                    try
                    {
                        if (Wn.View.CurrentShowPosition >= 0 && Wn.View.CurrentShowPosition < memoryStreams.Length && memoryStreams[Wn.View.CurrentShowPosition] != null && memoryStreams[Wn.View.CurrentShowPosition].Length > 0)
                        {
                            inkCanvas.Strokes.Add(new StrokeCollection(memoryStreams[Wn.View.CurrentShowPosition]));
                        }
                        currentShowPosition = Wn.View.CurrentShowPosition;
                    }
                    catch
                    { }

                    PptNavigationTextBlock.Text = $"{Wn.View.CurrentShowPosition}/{Wn.Presentation.Slides.Count}";
                });
                previousSlideID = Wn.View.CurrentShowPosition;

            }
        }

        private bool _isPptClickingBtnTurned = false;

        private void BtnPPTSlidesUp_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            if (currentMode == 1)
            {
                GridBackgroundCover.Visibility = Visibility.Collapsed;
                currentMode = 0;
            }

            _isPptClickingBtnTurned = true;
            if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber &&
                Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint)
                SaveScreenShot(true, pptApplication.SlideShowWindows[1].Presentation.Name + "/" + pptApplication.SlideShowWindows[1].View.CurrentShowPosition);
            try
            {
                new Thread(new ThreadStart(() =>
                {
                    pptApplication.SlideShowWindows[1].Activate();
                    pptApplication.SlideShowWindows[1].View.Previous();
                })).Start();
            }
            catch
            {
                //BtnCheckPPT.Visibility = Visibility.Visible;
                StackPanelPPTControls.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnPPTSlidesDown_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            if (currentMode == 1)
            {
                GridBackgroundCover.Visibility = Visibility.Collapsed;
                currentMode = 0;
            }
            _isPptClickingBtnTurned = true;
            if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber &&
                Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint)
                SaveScreenShot(true, pptApplication.SlideShowWindows[1].Presentation.Name + "/" + pptApplication.SlideShowWindows[1].View.CurrentShowPosition);
            try
            {
                new Thread(new ThreadStart(() =>
                {
                    pptApplication.SlideShowWindows[1].Activate();
                    pptApplication.SlideShowWindows[1].View.Next();
                })).Start();
            }
            catch
            {
                StackPanelPPTControls.Visibility = Visibility.Collapsed;
            }
        }


        private async void PPTNavigationBtn_Click(object sender, MouseButtonEventArgs e)
        {
            Main_Grid.Background = new SolidColorBrush(StringToColor("#01FFFFFF"));
            BtnHideInkCanvas_Click(sender, e);
            pptApplication.SlideShowWindows[1].SlideNavigation.Visible = true;
            // Center control
            if (BtnPPTSlideShowEnd.Visibility == Visibility.Visible)
            {
                if (ViewboxFloatingBar.Margin == new Thickness((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60, -2000, -200))
                {
                    await Task.Delay(100);
                    SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                }
            }
        }

        private void BtnPPTSlideShow_Click(object sender, RoutedEventArgs e)
        {
            new Thread(new ThreadStart(() =>
            {
                try
                {
                    presentation.SlideShowSettings.Run();
                }
                catch { }
            })).Start();
        }

        private void BtnPPTSlideShowEnd_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            Application.Current.Dispatcher.Invoke(() =>
            {
                try
                {
                    MemoryStream ms = new MemoryStream();
                    inkCanvas.Strokes.Save(ms);
                    ms.Position = 0;
                    memoryStreams[pptApplication.SlideShowWindows[1].View.CurrentShowPosition] = ms;
                    timeMachine.ClearStrokeHistory();
                    IsNotifyPreviousPageWindowShown = false;
                }
                catch { }
            });
            new Thread(new ThreadStart(() =>
            {
                try
                {
                    pptApplication.SlideShowWindows[1].View.Exit();
                }
                catch { }
            })).Start();
        }

        #endregion

        #region Settings

        #region Behavior

        private void ToggleSwitchRunAtStartup_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            if (ToggleSwitchRunAtStartup.IsOn)
            {
                StartAutomaticallyCreate("InkCanvas");
            }
            else
            {
                StartAutomaticallyDel("InkCanvas");
            }
        }

        private void ToggleSwitchSupportPowerPoint_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.PowerPointSupport = ToggleSwitchSupportPowerPoint.IsOn;
            SaveSettingsToFile();

            if (Settings.PowerPointSettings.PowerPointSupport)
            {
                timerCheckPPT.Start();
            }
            else
            {
                timerCheckPPT.Stop();
            }
        }

        private void ToggleSwitchShowCanvasAtNewSlideShow_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.IsShowCanvasAtNewSlideShow = ToggleSwitchShowCanvasAtNewSlideShow.IsOn;
            SaveSettingsToFile();
        }

        #endregion

        #region Startup

        private void ToggleSwitchAutoHideCanvas_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Startup.IsAutoHideCanvas = ToggleSwitchAutoHideCanvas.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoEnterModeFinger_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Startup.IsAutoEnterModeFinger = ToggleSwitchAutoEnterModeFinger.IsOn;
            SaveSettingsToFile();
        }

        #endregion

        #region Appearance


        private void SideControlOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {

        }

        private void ToggleSwitchShowButtonExit_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsShowExitButton = ToggleSwitchShowButtonExit.IsOn;
            SaveSettingsToFile();

            if (ToggleSwitchShowButtonExit.IsOn)
            {
                BtnExit.Visibility = Visibility.Visible;
            }
            else
            {
                BtnExit.Visibility = Visibility.Collapsed;
            }
        }

        private void ToggleSwitchShowButtonEraser_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsShowEraserButton = ToggleSwitchShowButtonEraser.IsOn;
            SaveSettingsToFile();

            if (ToggleSwitchShowButtonEraser.IsOn)
            {
                BtnErase.Visibility = Visibility.Visible;
            }
            else
            {
                BtnErase.Visibility = Visibility.Collapsed;
            }
        }
        private void ToggleSwitchShowButtonPPTNavigation_OnToggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.IsShowPPTNavigation = ToggleSwitchShowButtonPPTNavigation.IsOn;
            SaveSettingsToFile();

            PptNavigationBtn.Visibility =
                Settings.PowerPointSettings.IsShowPPTNavigation ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ComboBoxTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Appearance.Theme = ComboBoxTheme.SelectedIndex;
            SystemEvents_UserPreferenceChanged(null, null);
            SaveSettingsToFile();
        }

        #region Floating Bar Opacity

        private void FloatingBarOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded) return;
            Settings.Appearance.FloatingBarOpacity = ((Slider)sender).Value / 100.0;
            ApplyFloatingBarOpacity();
            SaveSettingsToFile();
        }

        private void BtnFloatingBarOpacityGlassy_Click(object sender, RoutedEventArgs e)
        {
            FloatingBarOpacitySlider.Value = 62;
        }

        private void BtnFloatingBarOpacitySolid_Click(object sender, RoutedEventArgs e)
        {
            FloatingBarOpacitySlider.Value = 100;
        }

        /// <summary>
        /// Recolours the floating toolbar background using the current theme's colour
        /// but with the user's chosen alpha. Only the two bar borders are touched, so
        /// the icons stay fully opaque and readable even at low values.
        /// </summary>
        private void ApplyFloatingBarOpacity()
        {
            try
            {
                if (BorderFloatingBarMainControls == null) return;

                // The theme brush is never overwritten, so this always returns the
                // base Light/Dark colour regardless of how often this runs.
                Color baseColor = Colors.White;
                if (Application.Current.TryFindResource("FloatBarBackground") is SolidColorBrush themeBrush)
                    baseColor = themeBrush.Color;

                double opacity = Settings.Appearance != null ? Settings.Appearance.FloatingBarOpacity : 0.62;
                opacity = Math.Max(0.1, Math.Min(1.0, opacity));

                var brush = new SolidColorBrush(Color.FromArgb(
                    (byte)Math.Round(255 * opacity), baseColor.R, baseColor.G, baseColor.B));

                BorderFloatingBarMainControls.Background = brush;
                if (BorderFloatingBarFoldButton != null)
                    BorderFloatingBarFoldButton.Background = brush;
                if (BorderFloatingBarRestoreButton != null)
                    BorderFloatingBarRestoreButton.Background = brush;
            }
            catch { }
        }

        #endregion


        private void ToggleSwitchShowButtonHideControl_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsShowHideControlButton = ToggleSwitchShowButtonHideControl.IsOn;
            SaveSettingsToFile();

            if (ToggleSwitchShowButtonHideControl.IsOn)
            {
                BtnHideControl.Visibility = Visibility.Visible;
            }
            else
            {
                BtnHideControl.Visibility = Visibility.Collapsed;
            }
        }

        private void ToggleSwitchShowButtonLRSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsShowLRSwitchButton = ToggleSwitchShowButtonLRSwitch.IsOn;
            SaveSettingsToFile();

            if (ToggleSwitchShowButtonLRSwitch.IsOn)
            {
                BtnSwitchSide.Visibility = Visibility.Visible;
            }
            else
            {
                BtnSwitchSide.Visibility = Visibility.Collapsed;
            }
        }

        private void ToggleSwitchShowButtonModeFinger_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsShowModeFingerToggleSwitch = ToggleSwitchShowButtonModeFinger.IsOn;
            SaveSettingsToFile();

            if (ToggleSwitchShowButtonModeFinger.IsOn)
            {
                StackPanelModeFinger.Visibility = Visibility.Visible;
            }
            else
            {
                StackPanelModeFinger.Visibility = Visibility.Collapsed;
            }
        }

        private void ToggleSwitchAlwaysUnfoldFloatingBar_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsAlwaysUnfoldFloatingBar = ToggleSwitchAlwaysUnfoldFloatingBar.IsOn;
            SaveSettingsToFile();

            if (Settings.Appearance.IsAlwaysUnfoldFloatingBar)
            {
                // Force the toolbar to stay expanded
                SetBorderFloatingBarMainControlsVisibility(true);
            }

            // Refresh the tool panel visibility for the current mode
            if (Main_Grid.Background == Brushes.Transparent)
            {
                // Desktop / cursor mode
                if (Settings.Appearance.IsAlwaysUnfoldFloatingBar)
                {
                    StackPanelCanvasControls.Visibility = Visibility.Visible;
                    StackPanelCanvacMain.Visibility = Visibility.Visible;
                }
                else
                {
                    StackPanelCanvasControls.Visibility = Visibility.Collapsed;
                    StackPanelCanvacMain.Visibility = Visibility.Visible;
                }
            }
        }

        private void ToggleSwitchTransparentButtonBackground_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Appearance.IsTransparentButtonBackground = ToggleSwitchTransparentButtonBackground.IsOn;
            if (Settings.Appearance.IsTransparentButtonBackground)
            {
                BtnExit.Background = new SolidColorBrush(StringToColor("#7F909090"));
            }
            else
            {
                if (BtnSwitchTheme.Content.ToString() == "Dark")
                {
                    //Light
                    BtnExit.Background = new SolidColorBrush(StringToColor("#FFCCCCCC"));
                }
                else
                {
                    //Dark
                    BtnExit.Background = new SolidColorBrush(StringToColor("#FF555555"));
                }
            }

            SaveSettingsToFile();
        }

        private void ToggleSwitchShowCursor_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Canvas.IsShowCursor = ToggleSwitchShowCursor.IsOn;
            inkCanvas_EditingModeChanged(inkCanvas, null);

            SaveSettingsToFile();
        }

        #endregion

        #region Pen Cursor Designs

        private readonly List<Button> penCursorGalleryButtons = new List<Button>();

        private Color GetPenCursorInkColor()
        {
            if (Settings.Canvas != null && !Settings.Canvas.PenCursorFollowsInkColor)
                return Color.FromRgb(0x2B, 0x2B, 0x33);

            Color color = Colors.Black;
            try { color = inkCanvas.DefaultDrawingAttributes.Color; } catch { }
            return Color.FromRgb(color.R, color.G, color.B);
        }

        /// <summary>
        /// Applies (or clears) the selected pen cursor on the ink canvas.
        /// A non-null Cursor wins over the stylus cursor InkCanvas offers in OnQueryCursor,
        /// so clearing it restores the stock behaviour.
        /// </summary>
        private void ApplyPenCursor()
        {
            if (inkCanvas == null || Settings.Canvas == null) return;

            try
            {
                if (_isDrawingEraserLasso || IsToolbarLassoEraserReady)
                {
                    inkCanvas.Cursor = Cursors.Cross;
                    inkCanvas.ForceCursor = true;
                    return;
                }

                bool wantsPenCursor = Settings.Canvas.IsShowCursor &&
                    (inkCanvas.EditingMode == InkCanvasEditingMode.Ink || drawingShapeMode != 0);

                if (!wantsPenCursor)
                {
                    if (inkCanvas.Cursor != null) inkCanvas.Cursor = null;
                    inkCanvas.ForceCursor = false;
                    return;
                }

                // An active premium pen shows its own cursor, sized by the pen width
                // and tinted with the ink colour.
                Cursor cursor = EffectPenHelper.GetCursor(CurrentEffectPen, GetEffectPenInkColor(),
                    Settings.Canvas.InkWidth, PenCursorHelper.GetSizeInPixels(Settings.Canvas.PenCursorSize));

                if (cursor == null)
                    cursor = PenCursorHelper.GetCursor(Settings.Canvas.PenCursorStyle,
                        GetPenCursorInkColor(), Settings.Canvas.InkWidth, Settings.Canvas.PenCursorSize);

                // null = "System" design, let InkCanvas draw its own stylus cursor
                if (!ReferenceEquals(inkCanvas.Cursor, cursor)) inkCanvas.Cursor = cursor;
                inkCanvas.ForceCursor = true;
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("ApplyPenCursor | " + ex.Message, LogHelper.LogType.Error);
            }
        }

        private void BuildPenCursorGallery()
        {
            if (PenCursorGalleryPanel == null) return;

            PenCursorGalleryPanel.Children.Clear();
            penCursorGalleryButtons.Clear();

            Color ink = GetPenCursorInkColor();
            double inkWidth = Settings.Canvas != null ? Settings.Canvas.InkWidth : 2.5;

            foreach (PenCursorStyleInfo style in PenCursorHelper.Styles)
            {
                var preview = new Image
                {
                    Width = 42,
                    Height = 42,
                    Stretch = Stretch.Uniform,
                    Source = PenCursorHelper.GetPreview(style.Id, ink, inkWidth, 64)
                };
                var caption = new TextBlock
                {
                    Text = style.Name,
                    FontSize = 10,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 1, 0, 0),
                    Foreground = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x4C))
                };
                var content = new StackPanel();
                content.Children.Add(preview);
                content.Children.Add(caption);

                var button = new Button
                {
                    Content = content,
                    Tag = style.Id,
                    Width = 74,
                    Height = 72,
                    Margin = new Thickness(3),
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(2),
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    ToolTip = style.Name + " — " + style.Description
                };
                button.Click += PenCursorGalleryItem_Click;

                penCursorGalleryButtons.Add(button);
                PenCursorGalleryPanel.Children.Add(button);
            }

            UpdatePenCursorGallerySelection();
        }

        private void UpdatePenCursorGallerySelection()
        {
            foreach (Button button in penCursorGalleryButtons)
            {
                bool isSelected = (int)button.Tag == Settings.Canvas.PenCursorStyle;
                button.BorderBrush = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0x00, 0x88, 0xFF) : Color.FromRgb(0xDD, 0xDD, 0xE3));
                button.Background = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0xE6, 0xF2, 0xFF) : Colors.White);
            }
        }

        private void PenCursorGalleryItem_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || !(button.Tag is int)) return;

            Settings.Canvas.PenCursorStyle = (int)button.Tag;
            UpdatePenCursorGallerySelection();

            // A pen design is useless while the cursor is hidden, so switch it on.
            if (!Settings.Canvas.IsShowCursor)
            {
                Settings.Canvas.IsShowCursor = true;
                ToggleSwitchShowCursor.IsOn = true;
            }

            ApplyPenCursor();
            if (isLoaded)
            {
                ShowNotification("Pen cursor set to " + PenCursorHelper.Styles[Settings.Canvas.PenCursorStyle].Name);
                SaveSettingsToFile();
            }
        }

        /// <summary>Re-tints the gallery thumbnails (only while the settings page is open).</summary>
        private void RefreshPenCursorPreviews()
        {
            if (penCursorGalleryButtons.Count == 0) return;
            if (BorderSettings == null || BorderSettings.Visibility != Visibility.Visible) return;

            Color ink = GetPenCursorInkColor();
            double inkWidth = Settings.Canvas != null ? Settings.Canvas.InkWidth : 2.5;
            foreach (Button button in penCursorGalleryButtons)
            {
                var panel = button.Content as StackPanel;
                if (panel == null || panel.Children.Count == 0) continue;
                var image = panel.Children[0] as Image;
                if (image != null) image.Source = PenCursorHelper.GetPreview((int)button.Tag, ink, inkWidth, 64);
            }
        }

        private void ComboBoxPenCursorSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.PenCursorSize = ComboBoxPenCursorSize.SelectedIndex;
            ApplyPenCursor();
            SaveSettingsToFile();
        }

        private void ToggleSwitchPenCursorFollowsColor_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.PenCursorFollowsInkColor = ToggleSwitchPenCursorFollowsColor.IsOn;
            BuildPenCursorGallery();
            ApplyPenCursor();
            SaveSettingsToFile();
        }

        #endregion

        #region Premium Effect Pens (Rainbow / Neon / Glow)

        private readonly List<Button> effectPenGalleryButtons = new List<Button>();
        private SilentDynamicRenderer silentDynamicRenderer;
        private DynamicRenderer stockDynamicRenderer;
        private bool isSyncingEffectPenUi;

        private EffectPenType CurrentEffectPen
        {
            get
            {
                return Settings.Canvas == null
                    ? EffectPenType.None
                    : EffectPenHelper.FromInt(Settings.Canvas.EffectPenType);
            }
        }

        private double CurrentEffectGlow
        {
            get { return Settings.Canvas == null ? 0.6 : Settings.Canvas.EffectPenGlow; }
        }

        /// <summary>
        /// Points the ink canvas at the effect renderer for wet ink, or back at the stock
        /// renderer for the standard pen. Also refreshes the cursor and the preview.
        /// </summary>
        private void ApplyEffectPen()
        {
            if (inkCanvas == null || Settings.Canvas == null) return;

            try
            {
                EffectPenType type = CurrentEffectPen;

                // Remember the canvas' own renderer so it can be put back unchanged.
                if (stockDynamicRenderer == null &&
                    !(inkCanvas.ActiveDynamicRenderer is SilentDynamicRenderer))
                {
                    stockDynamicRenderer = inkCanvas.ActiveDynamicRenderer;
                }

                // Wet ink is drawn by the canvas itself: it repaints the whole path on every
                // move, so the line being drawn looks exactly like the finished stroke.
                // The built in renderer is muted meanwhile, otherwise a plain line would show
                // through underneath.
                inkCanvas.WetInkPenType = type;
                inkCanvas.WetInkGlow = CurrentEffectGlow;

                if (EffectPenHelper.IsEffect(type))
                {
                    if (silentDynamicRenderer == null) silentDynamicRenderer = new SilentDynamicRenderer();
                    if (!ReferenceEquals(inkCanvas.ActiveDynamicRenderer, silentDynamicRenderer))
                        inkCanvas.ActiveDynamicRenderer = silentDynamicRenderer;
                }
                else
                {
                    inkCanvas.EndWetInkPreview();
                    if (inkCanvas.ActiveDynamicRenderer is SilentDynamicRenderer)
                        inkCanvas.ActiveDynamicRenderer = stockDynamicRenderer ?? new DynamicRenderer();
                }

                ApplyPenCursor();
                RefreshEffectPenPreviews();
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("ApplyEffectPen | " + ex.Message, LogHelper.LogType.Error);
            }
        }

        /// <summary>
        /// Replaces a freshly collected stroke with an effect stroke.
        /// Returns true when the caller should skip the normal post processing.
        /// </summary>
        private bool TryApplyEffectPenToStroke(Stroke source)
        {
            if (source == null || source is EffectPenStroke) return false;
            if (isLaserPointerMode) return false;

            EffectPenType type = CurrentEffectPen;
            if (!EffectPenHelper.IsEffect(type)) return false;
            if (!inkCanvas.Strokes.Contains(source)) return false;

            // the wet preview has served its purpose, the real stroke takes over now
            inkCanvas.EndWetInkPreview();

            try
            {
                EffectPenStroke effect = EffectPenFactory.Create(source, type, CurrentEffectGlow);
                if (effect == null) return false;

                int index = inkCanvas.Strokes.IndexOf(source);

                // Multi finger drawing can clear the canvas between the check above and here,
                // in which case there is nothing to replace any more.
                if (index < 0) return false;

                // CodeInput keeps StrokesOnStrokesChanged from logging an extra erase + add pair.
                CommitReason previous = _currentCommitType;
                _currentCommitType = CommitReason.CodeInput;
                try
                {
                    inkCanvas.Strokes.Remove(source);
                    if (index <= inkCanvas.Strokes.Count) inkCanvas.Strokes.Insert(index, effect);
                    else inkCanvas.Strokes.Add(effect);
                }
                finally
                {
                    _currentCommitType = previous;
                }

                // The plain stroke was already committed when it landed on the canvas, so patch
                // that entry instead of adding a second undo step. A failure here must not undo
                // the swap above, the stroke is already on the canvas.
                try
                {
                    if (!timeMachine.ReplaceLatestUserInputStroke(source, effect))
                        timeMachine.CommitStrokeUserInputHistory(new StrokeCollection { effect });
                }
                catch (Exception historyEx)
                {
                    LogHelper.WriteLogToFile("TryApplyEffectPenToStroke history | " + historyEx.Message,
                        LogHelper.LogType.Error);
                }

                return true;
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("TryApplyEffectPenToStroke swap | " + ex.Message, LogHelper.LogType.Error);
                return false;
            }
        }

        private void BuildEffectPenGallery()
        {
            if (EffectPenGalleryPanel == null) return;

            EffectPenGalleryPanel.Children.Clear();
            effectPenGalleryButtons.Clear();

            foreach (EffectPenInfo pen in EffectPenHelper.Pens)
            {
                var preview = new Image
                {
                    Width = 92,
                    Height = 46,
                    Stretch = Stretch.Fill,
                    Source = EffectPenHelper.RenderPreview(pen.Type, GetEffectPenInkColor(),
                        GetEffectPenWidth(), CurrentEffectGlow, 184, 92)
                };
                var caption = new TextBlock
                {
                    Text = pen.Name,
                    FontSize = 11,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0),
                    Foreground = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x4C))
                };
                var content = new StackPanel();
                content.Children.Add(preview);
                content.Children.Add(caption);

                var button = new Button
                {
                    Content = content,
                    Tag = (int)pen.Type,
                    Width = 104,
                    Height = 78,
                    Margin = new Thickness(3),
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(2),
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                    ToolTip = pen.Name + " — " + pen.Description
                };
                button.Click += EffectPenGalleryItem_Click;

                effectPenGalleryButtons.Add(button);
                EffectPenGalleryPanel.Children.Add(button);
            }

            UpdateEffectPenGallerySelection();
        }

        private void UpdateEffectPenGallerySelection()
        {
            foreach (Button button in effectPenGalleryButtons)
            {
                bool isSelected = (int)button.Tag == Settings.Canvas.EffectPenType;
                button.BorderBrush = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0x00, 0x88, 0xFF) : Color.FromRgb(0xDD, 0xDD, 0xE3));
                button.Background = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0xE6, 0xF2, 0xFF) : Colors.White);
            }
        }

        private void EffectPenGalleryItem_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || !(button.Tag is int)) return;

            Settings.Canvas.EffectPenType = (int)button.Tag;
            UpdateEffectPenGallerySelection();
            ApplyEffectPen();

            if (isLoaded)
            {
                ShowNotification("Premium pen set to " +
                    EffectPenHelper.Pens[Settings.Canvas.EffectPenType].Name);
                SaveSettingsToFile();
            }
        }

        private Color GetEffectPenInkColor()
        {
            Color color = Colors.DeepSkyBlue;
            try { color = inkCanvas.DefaultDrawingAttributes.Color; } catch { }
            if (color.A == 0) color = Color.FromRgb(color.R, color.G, color.B);
            return color;
        }

        private double GetEffectPenWidth()
        {
            return Settings.Canvas != null ? Math.Max(Settings.Canvas.InkWidth, 1) : 2.5;
        }

        /// <summary>Repaints the gallery thumbnails and the big live preview.</summary>
        private void RefreshEffectPenPreviews()
        {
            if (EffectPenLivePreview == null) return;
            if (BorderSettings == null || BorderSettings.Visibility != Visibility.Visible) return;

            Color ink = GetEffectPenInkColor();
            double width = GetEffectPenWidth();
            double glow = CurrentEffectGlow;

            foreach (Button button in effectPenGalleryButtons)
            {
                var panel = button.Content as StackPanel;
                if (panel == null || panel.Children.Count == 0) continue;
                var image = panel.Children[0] as Image;
                if (image != null)
                    image.Source = EffectPenHelper.RenderPreview(EffectPenHelper.FromInt((int)button.Tag),
                        ink, width, glow, 184, 92);
            }

            EffectPenLivePreview.Source = EffectPenHelper.RenderPreview(CurrentEffectPen,
                ink, width, glow, 640, 140);
        }

        private void EffectPenThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded || isSyncingEffectPenUi) return;

            double thickness = ((Slider)sender).Value / 2;
            Settings.Canvas.InkWidth = thickness;
            if (drawingAttributes != null)
            {
                drawingAttributes.Height = thickness;
                drawingAttributes.Width = thickness;
            }

            isSyncingEffectPenUi = true;
            try
            {
                if (InkWidthSlider != null) InkWidthSlider.Value = ((Slider)sender).Value;
                if (FloatBarThicknessSlider != null)
                    FloatBarThicknessSlider.Value = ClampToSlider(FloatBarThicknessSlider, thickness);
            }
            finally { isSyncingEffectPenUi = false; }

            UpdateThicknessIndicator(thickness);
            ApplyPenCursor();
            RefreshEffectPenPreviews();
            RefreshPenCursorPreviews();
            SaveSettingsToFile();
        }

        private void EffectPenGlowSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded || isSyncingEffectPenUi) return;

            Settings.Canvas.EffectPenGlow = ((Slider)sender).Value / 100.0;
            ApplyEffectPen();
            SaveSettingsToFile();
        }

        private void EffectPenOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded || isSyncingEffectPenUi) return;

            Settings.Canvas.InkOpacity = ((Slider)sender).Value / 100.0;
            ApplyInkOpacity();

            isSyncingEffectPenUi = true;
            try { if (InkOpacitySlider != null) InkOpacitySlider.Value = ((Slider)sender).Value; }
            finally { isSyncingEffectPenUi = false; }

            RefreshEffectPenPreviews();
            SaveSettingsToFile();
        }

        private void BtnEffectPenSaveFavourite_Click(object sender, RoutedEventArgs e)
        {
            if (Settings.Canvas == null) return;

            Settings.Canvas.EffectPenFavourite = string.Join("|",
                Settings.Canvas.EffectPenType.ToString(),
                Settings.Canvas.InkWidth.ToString("0.##"),
                Settings.Canvas.EffectPenGlow.ToString("0.###"),
                Settings.Canvas.InkOpacity.ToString("0.###"));

            UpdateEffectPenFavouriteLabel();
            ShowNotification("Favourite premium pen saved");
            SaveSettingsToFile();
        }

        private void BtnEffectPenApplyFavourite_Click(object sender, RoutedEventArgs e)
        {
            if (Settings.Canvas == null || string.IsNullOrEmpty(Settings.Canvas.EffectPenFavourite))
            {
                ShowNotification("No favourite saved yet");
                return;
            }

            string[] parts = Settings.Canvas.EffectPenFavourite.Split('|');
            if (parts.Length < 4)
            {
                ShowNotification("Favourite preset is unreadable");
                return;
            }

            int type;
            double width, glow, opacity;
            if (!int.TryParse(parts[0], out type) ||
                !double.TryParse(parts[1], out width) ||
                !double.TryParse(parts[2], out glow) ||
                !double.TryParse(parts[3], out opacity))
            {
                ShowNotification("Favourite preset is unreadable");
                return;
            }

            Settings.Canvas.EffectPenType = type;
            Settings.Canvas.InkWidth = Math.Max(width, 0.5);
            Settings.Canvas.EffectPenGlow = glow;
            Settings.Canvas.InkOpacity = opacity;

            SyncEffectPenUiFromSettings();
            if (drawingAttributes != null)
            {
                drawingAttributes.Height = Settings.Canvas.InkWidth;
                drawingAttributes.Width = Settings.Canvas.InkWidth;
            }
            ApplyInkOpacity();
            UpdateEffectPenGallerySelection();
            ApplyEffectPen();

            ShowNotification("Favourite applied: " +
                EffectPenHelper.Pens[Settings.Canvas.EffectPenType].Name);
            SaveSettingsToFile();
        }

        /// <summary>Pushes the stored values into the sliders without re-triggering handlers.</summary>
        private void SyncEffectPenUiFromSettings()
        {
            if (Settings.Canvas == null) return;

            isSyncingEffectPenUi = true;
            try
            {
                if (EffectPenThicknessSlider != null)
                    EffectPenThicknessSlider.Value = ClampToSlider(EffectPenThicknessSlider, Settings.Canvas.InkWidth * 2);
                if (InkWidthSlider != null)
                    InkWidthSlider.Value = ClampToSlider(InkWidthSlider, Settings.Canvas.InkWidth * 2);
                if (EffectPenGlowSlider != null)
                    EffectPenGlowSlider.Value = ClampToSlider(EffectPenGlowSlider, Settings.Canvas.EffectPenGlow * 100);
                if (EffectPenOpacitySlider != null)
                    EffectPenOpacitySlider.Value = ClampToSlider(EffectPenOpacitySlider, Settings.Canvas.InkOpacity * 100);
                if (InkOpacitySlider != null)
                    InkOpacitySlider.Value = ClampToSlider(InkOpacitySlider, Settings.Canvas.InkOpacity * 100);
                if (FloatBarThicknessSlider != null)
                    FloatBarThicknessSlider.Value = ClampToSlider(FloatBarThicknessSlider, Settings.Canvas.InkWidth);
            }
            finally { isSyncingEffectPenUi = false; }

            UpdateThicknessIndicator(Settings.Canvas.InkWidth);
            UpdateEffectPenFavouriteLabel();
        }

        private static double ClampToSlider(Slider slider, double value)
        {
            return Math.Max(slider.Minimum, Math.Min(slider.Maximum, value));
        }

        private void UpdateEffectPenFavouriteLabel()
        {
            if (TextBlockEffectPenFavourite == null || Settings.Canvas == null) return;

            if (string.IsNullOrEmpty(Settings.Canvas.EffectPenFavourite))
            {
                TextBlockEffectPenFavourite.Text = "No favourite saved";
                return;
            }

            string[] parts = Settings.Canvas.EffectPenFavourite.Split('|');
            int type;
            if (parts.Length > 0 && int.TryParse(parts[0], out type) &&
                type >= 0 && type < EffectPenHelper.Pens.Count)
            {
                TextBlockEffectPenFavourite.Text = "Favourite: " + EffectPenHelper.Pens[type].Name;
            }
            else
            {
                TextBlockEffectPenFavourite.Text = "Favourite saved";
            }
        }

        #endregion

        #region Canvas

        private void ComboBoxPenStyle_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.InkStyle = ComboBoxPenStyle.SelectedIndex;
            SaveSettingsToFile();
        }

        private void ComboBoxEraserSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.EraserSize = ComboBoxEraserSize.SelectedIndex;
            SaveSettingsToFile();
        }


        private void ComboBoxEraserType_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.EraserType = ComboBoxEraserType.SelectedIndex;
            ApplyInvertedStylusEraserMode();
            SaveSettingsToFile();
        }

        private void InkWidthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded) return;

            drawingAttributes.Height = ((Slider)sender).Value / 2;
            drawingAttributes.Width = ((Slider)sender).Value / 2;

            Settings.Canvas.InkWidth = ((Slider)sender).Value / 2;

            SyncFloatBarThicknessSlider(Settings.Canvas.InkWidth);
            ApplyPenCursor();
            RefreshPenCursorPreviews();

            SaveSettingsToFile();
        }

        private void ComboBoxHyperbolaAsymptoteOption_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.HyperbolaAsymptoteOption = (OptionalOperation)ComboBoxHyperbolaAsymptoteOption.SelectedIndex;
            SaveSettingsToFile();
        }

        // --- Pen Opacity / Highlighter Mode ---
        private void InkOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded) return;
            double opacityPercent = ((Slider)sender).Value;
            Settings.Canvas.InkOpacity = opacityPercent / 100.0;
            ApplyInkOpacity();
            SaveSettingsToFile();
        }

        private void ApplyInkOpacity()
        {
            if (drawingAttributes == null) return;
            Color currentColor = drawingAttributes.Color;
            byte alpha = (byte)(255 * Settings.Canvas.InkOpacity);
            drawingAttributes.Color = Color.FromArgb(alpha, currentColor.R, currentColor.G, currentColor.B);
        }

        private void ToggleSwitchHighlighterMode_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.IsHighlighterMode = ToggleSwitchHighlighterMode.IsOn;
            if (ToggleSwitchHighlighterMode.IsOn)
            {
                InkOpacitySlider.Value = 50;
                Settings.Canvas.InkOpacity = 0.5;
            }
            else
            {
                InkOpacitySlider.Value = 100;
                Settings.Canvas.InkOpacity = 1.0;
            }
            ApplyInkOpacity();
            SaveSettingsToFile();
        }

        // --- Custom Color Picker ---
        private void BorderPenColorCustom_MouseUp(object sender, MouseButtonEventArgs e)
        {
            try
            {
                ColorPickerWindow colorPicker = new ColorPickerWindow(inkCanvas.DefaultDrawingAttributes.Color);
                // Live preview: pen updates as soon as a colour is picked.
                colorPicker.OnColorChanged += ApplyCustomInkColor;
                colorPicker.OnColorConfirmed += (selectedColor) =>
                {
                    ApplyCustomInkColor(selectedColor);
                    ShowNotification($"Pen colour set to #{selectedColor.A:X2}{selectedColor.R:X2}{selectedColor.G:X2}{selectedColor.B:X2}");
                };
                colorPicker.Show();
            }
            catch (Exception ex)
            {
                ShowNotification("Color Picker Error: " + ex.Message);
            }
            HideSubPanels();
        }

        /// <summary>
        /// Applies a custom colour to the pen.
        /// The canvas is shown first, because ColorSwitchCheck() -> BtnHideInkCanvas_Click()
        /// can reset the pen back to red. The colour is written last so nothing overwrites it.
        /// </summary>
        private void ApplyCustomInkColor(Color c)
        {
            try
            {
                // Record the choice first, so any reset logic in the calls below
                // (BtnHideInkCanvas_Click / SetColorByIndex) restores this colour
                // instead of falling back to red.
                customInkColor = c;
                inkColor = 6; // custom
                forceEraser = false;

                // Show the canvas if it is currently hidden.
                if (Main_Grid.Background == Brushes.Transparent)
                {
                    if (currentMode == 1)
                    {
                        currentMode = 0;
                        GridBackgroundCover.Visibility = Visibility.Collapsed;
                    }
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }

                // Keep the opacity slider in sync with the picked alpha.
                if (isLoaded && InkOpacitySlider != null)
                {
                    Settings.Canvas.InkOpacity = c.A / 255.0;
                    double pct = (c.A / 255.0) * 100;
                    pct = Math.Max(InkOpacitySlider.Minimum, Math.Min(InkOpacitySlider.Maximum, pct));
                    InkOpacitySlider.Value = pct;
                }

                // Set before, so ColorSwitchCheck can recolour any selected strokes.
                inkCanvas.DefaultDrawingAttributes.Color = c;

                ColorSwitchCheck();

                // Re-assert after, so nothing in the call chain above can override it.
                inkColor = 6;
                inkCanvas.DefaultDrawingAttributes.Color = c;
                if (drawingAttributes != null) drawingAttributes.Color = c;
            }
            catch (Exception ex)
            {
                ShowNotification("Failed to apply colour: " + ex.Message);
            }
        }

        // --- Highlighter Mode Toggle from Floating Bar ---
        private bool isHighlighterActive = false;
        private void BorderHighlighterMode_MouseUp(object sender, MouseButtonEventArgs e)
        {
            isHighlighterActive = !isHighlighterActive;
            if (isHighlighterActive)
            {
                ViewboxHighlighterContent.Opacity = 1;
                BorderHighlighterMode.Background = new SolidColorBrush(Color.FromArgb(128, 255, 255, 0));
                // Apply 50% opacity for highlighter
                Color currentColor = inkCanvas.DefaultDrawingAttributes.Color;
                inkCanvas.DefaultDrawingAttributes.Color = Color.FromArgb(128, currentColor.R, currentColor.G, currentColor.B);
                // Make it wider for highlighting
                drawingAttributes.Height = 15;
                drawingAttributes.Width = 15;
                drawingAttributes.StylusTip = StylusTip.Rectangle;
            }
            else
            {
                ViewboxHighlighterContent.Opacity = 0;
                BorderHighlighterMode.Background = new SolidColorBrush(Color.FromArgb(68, 255, 255, 0));
                // Restore full opacity
                Color currentColor = inkCanvas.DefaultDrawingAttributes.Color;
                inkCanvas.DefaultDrawingAttributes.Color = Color.FromArgb(255, currentColor.R, currentColor.G, currentColor.B);
                // Restore pen width
                drawingAttributes.Height = Settings.Canvas.InkWidth;
                drawingAttributes.Width = Settings.Canvas.InkWidth;
                drawingAttributes.StylusTip = StylusTip.Ellipse;
            }
            HideSubPanels();
        }

        // --- Stroke Thickness Slider (floating tool bar) ---

        /// <summary>
        /// Fired while the user drags the thickness slider on the floating tool bar.
        /// The slider works in real ink units (0.5 - 10), so no conversion is needed here.
        /// </summary>
        private void FloatBarThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded || isSyncingEffectPenUi) return;

            double thickness = ((Slider)sender).Value;
            if (Settings.Canvas != null) Settings.Canvas.InkWidth = thickness;
            if (drawingAttributes != null)
            {
                drawingAttributes.Height = thickness;
                drawingAttributes.Width = thickness;
            }

            // Keep the settings panel sliders in step without re-entering their handlers.
            isSyncingEffectPenUi = true;
            try
            {
                if (InkWidthSlider != null)
                    InkWidthSlider.Value = ClampToSlider(InkWidthSlider, thickness * 2);
                if (EffectPenThicknessSlider != null)
                    EffectPenThicknessSlider.Value = ClampToSlider(EffectPenThicknessSlider, thickness * 2);
            }
            finally { isSyncingEffectPenUi = false; }

            UpdateThicknessIndicator(thickness);
            ApplyPenCursor();
            RefreshEffectPenPreviews();
            RefreshPenCursorPreviews();
            SaveSettingsToFile();
        }

        /// <summary>
        /// Mirrors the given thickness onto the floating bar slider, the little preview dot
        /// and the numeric label. Never re-triggers the slider handler.
        /// </summary>
        private void SyncFloatBarThicknessSlider(double thickness)
        {
            if (FloatBarThicknessSlider == null) return;

            bool wasSyncing = isSyncingEffectPenUi;
            isSyncingEffectPenUi = true;
            try { FloatBarThicknessSlider.Value = ClampToSlider(FloatBarThicknessSlider, thickness); }
            finally { isSyncingEffectPenUi = wasSyncing; }

            UpdateThicknessIndicator(thickness);
        }

        private void UpdateThicknessIndicator(double thickness)
        {
            if (TextBlockThicknessValue != null)
                TextBlockThicknessValue.Text = thickness.ToString("0.#");

            if (EllipseThicknessPreview != null)
            {
                // Map 0.5 - 10 ink units onto a 3 - 16 px dot so the change stays visible.
                double size = 3 + (Math.Max(0.5, Math.Min(10, thickness)) - 0.5) / 9.5 * 13;
                EllipseThicknessPreview.Width = size;
                EllipseThicknessPreview.Height = size;
            }
        }

        // --- Whiteboard Background Selector ---
        private void ComboBoxWhiteboardBackground_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.WhiteboardBackground = ComboBoxWhiteboardBackground.SelectedIndex;
            ApplyWhiteboardBackground();
            SaveSettingsToFile();
        }

        private void ApplyWhiteboardBackground()
        {
            if (GridBackgroundCover == null) return;

            switch (Settings.Canvas.WhiteboardBackground)
            {
                case 0: // White
                    GridBackgroundCover.Background = new SolidColorBrush(Color.FromRgb(242, 242, 242));
                    break;
                case 1: // Black (Dark Mode)
                    GridBackgroundCover.Background = new SolidColorBrush(Color.FromRgb(26, 26, 26));
                    break;
                case 2: // Green Chalkboard
                    GridBackgroundCover.Background = new SolidColorBrush(Color.FromRgb(34, 85, 52));
                    break;
                case 3: // Grid Paper
                    DrawingBrush gridBrush = new DrawingBrush();
                    GeometryDrawing gridDrawing = new GeometryDrawing();
                    gridDrawing.Pen = new Pen(new SolidColorBrush(Color.FromArgb(50, 100, 100, 100)), 0.5);
                    GeometryGroup geometryGroup = new GeometryGroup();
                    geometryGroup.Children.Add(new LineGeometry(new Point(0, 0), new Point(40, 0)));
                    geometryGroup.Children.Add(new LineGeometry(new Point(0, 0), new Point(0, 40)));
                    gridDrawing.Geometry = geometryGroup;

                    // White background fill
                    GeometryDrawing bgDrawing = new GeometryDrawing();
                    bgDrawing.Brush = new SolidColorBrush(Color.FromRgb(252, 252, 252));
                    bgDrawing.Geometry = new RectangleGeometry(new Rect(0, 0, 40, 40));

                    DrawingGroup drawingGroup = new DrawingGroup();
                    drawingGroup.Children.Add(bgDrawing);
                    drawingGroup.Children.Add(gridDrawing);

                    gridBrush.Drawing = drawingGroup;
                    gridBrush.TileMode = TileMode.Tile;
                    gridBrush.Viewport = new Rect(0, 0, 40, 40);
                    gridBrush.ViewportUnits = BrushMappingMode.Absolute;
                    GridBackgroundCover.Background = gridBrush;
                    break;
            }
        }

        #endregion

        #region Automation

        private void ToggleSwitchAutoKillPptService_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsAutoKillPptService = ToggleSwitchAutoKillPptService.IsOn;
            SaveSettingsToFile();

            if (Settings.Automation.IsAutoKillEasiNote || Settings.Automation.IsAutoKillPptService)
            {
                timerKillProcess.Start();
            }
            else
            {
                timerKillProcess.Stop();
            }
        }

        private void ToggleSwitchAutoKillEasiNote_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsAutoKillEasiNote = ToggleSwitchAutoKillEasiNote.IsOn;
            SaveSettingsToFile();

            if (Settings.Automation.IsAutoKillEasiNote || Settings.Automation.IsAutoKillPptService)
            {
                timerKillProcess.Start();
            }
            else
            {
                timerKillProcess.Stop();
            }
        }

        private void ToggleSwitchSaveScreenshotsInDateFolders_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsSaveScreenshotsInDateFolders = ToggleSwitchSaveScreenshotsInDateFolders.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoSaveStrokesAtScreenshot_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsAutoSaveStrokesAtScreenshot = ToggleSwitchAutoSaveStrokesAtScreenshot.IsOn;
            ToggleSwitchAutoSaveStrokesAtClear.Header =
                ToggleSwitchAutoSaveStrokesAtScreenshot.IsOn ? "Auto screenshot and save ink on clear" : "Auto screenshot on clear";
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoSaveStrokesAtClear_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsAutoSaveStrokesAtClear = ToggleSwitchAutoSaveStrokesAtClear.IsOn;
            SaveSettingsToFile();
        }


        private void ToggleSwitchExitingWritingMode_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.IsAutoClearWhenExitingWritingMode = ToggleSwitchClearExitingWritingMode.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchHideStrokeWhenSelecting_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.HideStrokeWhenSelecting = ToggleSwitchHideStrokeWhenSelecting.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchHideStrokeWhenToolbarCollapsed_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.HideStrokeWhenToolbarCollapsed = ToggleSwitchHideStrokeWhenToolbarCollapsed.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchUsingWhiteboard_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Canvas.UsingWhiteboard = ToggleSwitchUsingWhiteboard.IsOn;
            if (!Settings.Canvas.UsingWhiteboard)
            {
                BtnSwitchTheme.Content = "Light";
            }
            else
            {
                BtnSwitchTheme.Content = "Dark";
            }
            BtnSwitchTheme_Click(sender, e);
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoSaveStrokesInPowerPoint_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint = ToggleSwitchAutoSaveStrokesInPowerPoint.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchNotifyPreviousPage_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsNotifyPreviousPage = ToggleSwitchNotifyPreviousPage.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchNotifyHiddenPage_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsNotifyHiddenPage = ToggleSwitchNotifyHiddenPage.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchNoStrokeClearInPowerPoint_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsNoClearStrokeOnSelectWhenInPowerPoint = ToggleSwitchNoStrokeClearInPowerPoint.IsOn;
            SaveSettingsToFile();
        }


        private void ToggleSwitchShowStrokeOnSelectInPowerPoint_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsShowStrokeOnSelectInPowerPoint = ToggleSwitchShowStrokeOnSelectInPowerPoint.IsOn;
            SaveSettingsToFile();
        }

        private void SideControlMinimumAutomationSlider_ValueChanged(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Automation.MinimumAutomationStrokeNumber = (int)SideControlMinimumAutomationSlider.Value;
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoSaveScreenShotInPowerPoint_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint = ToggleSwitchAutoSaveScreenShotInPowerPoint.IsOn;
            SaveSettingsToFile();
        }

        #endregion

        #region Gesture


        private void ToggleSwitchEnableFingerGestureSlideShowControl_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.IsEnableFingerGestureSlideShowControl = ToggleSwitchEnableFingerGestureSlideShowControl.IsOn;

            SaveSettingsToFile();
        }

        private void ToggleSwitchDisableLockSmithByDefault_Toggled(object sender, RoutedEventArgs e) {
            if (!isLoaded) return;

            Settings.Gesture.IsDisableLockSmithByDefault = ToggleSwitchDisableLockSmithByDefault.IsOn;

            SaveSettingsToFile();
        }

        private void ToggleSwitchEnableTwoFingerZoom_Toggled(object sender, RoutedEventArgs e) {
            if (!isLoaded) return;

            Settings.Gesture.IsEnableTwoFingerZoom = ToggleSwitchEnableTwoFingerZoom.IsOn;

            SaveSettingsToFile();
        }

        private void ToggleSwitchEnableTwoFingerTranslate_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Gesture.IsEnableTwoFingerTranslate = ToggleSwitchEnableTwoFingerTranslate.IsOn;

            SaveSettingsToFile();
        }

        private void ToggleSwitchEnableTwoFingerRotation_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.Gesture.IsEnableTwoFingerRotation = ToggleSwitchEnableTwoFingerRotation.IsOn;
            Settings.Gesture.IsEnableTwoFingerRotationOnSelection = ToggleSwitchEnableTwoFingerRotationOnSelection.IsOn;

            SaveSettingsToFile();
        }

        private void ToggleSwitchEnableTwoFingerGestureInPresentationMode_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;

            Settings.PowerPointSettings.IsEnableTwoFingerGestureInPresentationMode = ToggleSwitchEnableTwoFingerGestureInPresentationMode.IsOn;

            SaveSettingsToFile();
        }

        #endregion

        #region Reset

        public static void SetSettingsToRecommendation()
        {
            bool IsAutoKillPptService = Settings.Automation.IsAutoKillPptService;
            bool IsAutoKillEasiNote = Settings.Automation.IsAutoKillEasiNote;
            Settings = new Settings();
            Settings.Appearance.IsShowEraserButton = false;
            Settings.Appearance.IsShowExitButton = false;
            Settings.Startup.IsAutoHideCanvas = true;
            Settings.Automation.IsAutoKillEasiNote = IsAutoKillEasiNote;
            Settings.Automation.IsAutoKillPptService = IsAutoKillPptService;
            Settings.Canvas.InkWidth = 2.5;
        }

        private void BtnResetToSuggestion_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                isLoaded = false;
                SetSettingsToRecommendation();
                SaveSettingsToFile();
                LoadSettings(false);
                isLoaded = true;

                if (ToggleSwitchRunAtStartup.IsOn == false)
                {
                    ToggleSwitchRunAtStartup.IsOn = true;
                }
            }
            catch { }
            SymbolIconResetSuggestionComplete.Visibility = Visibility.Visible;
            new Thread(new ThreadStart(() =>
            {
                Thread.Sleep(5000);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    SymbolIconResetSuggestionComplete.Visibility = Visibility.Collapsed;
                });
            })).Start();
        }

        private void BtnResetToDefault_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                isLoaded = false;
                File.Delete("settings.json");
                Settings = new Settings();
                LoadSettings(false);
                isLoaded = true;
            }
            catch { }
            SymbolIconResetDefaultComplete.Visibility = Visibility.Visible;
            new Thread(new ThreadStart(() =>
            {
                Thread.Sleep(5000);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    SymbolIconResetDefaultComplete.Visibility = Visibility.Collapsed;
                });
            })).Start();
        }
        #endregion

        #region Ink To Shape

        private void ToggleSwitchLineStraighten_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.InkToShape.IsLineStraightenEnabled = ToggleSwitchLineStraighten.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchAutoSelectRecognizedShape_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.InkToShape.IsAutoSelectRecognizedShape = ToggleSwitchAutoSelectRecognizedShape.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchUprightRecognizedShape_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.InkToShape.IsUprightRecognizedShape = ToggleSwitchUprightRecognizedShape.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchEnableInkToShape_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.InkToShape.IsInkToShapeEnabled = ToggleSwitchEnableInkToShape.IsOn;
            SaveSettingsToFile();
        }

        #endregion

        #region Advanced

        private void ToggleSwitchIsSpecialScreen_OnToggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Advanced.IsSpecialScreen = ToggleSwitchIsSpecialScreen.IsOn;
            TouchMultiplierSlider.Visibility = ToggleSwitchIsSpecialScreen.IsOn ? Visibility.Visible : Visibility.Collapsed;
            SaveSettingsToFile();
        }

        private void TouchMultiplierSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!isLoaded) return;
            Settings.Advanced.TouchMultiplier = e.NewValue;
            SaveSettingsToFile();
        }

        private void BorderCalculateMultiplier_TouchDown(object sender, TouchEventArgs e)
        {
            var args = e.GetTouchPoint(null).Bounds;
            double value;
            if (!Settings.Advanced.IsQuadIR) value = args.Width;
            else value = Math.Sqrt(args.Width * args.Height); //Quad IR

            TextBlockShowCalculatedMultiplier.Text = (5 / (value * 1.1)).ToString();
        }

        private void ToggleSwitchEraserBindTouchMultiplier_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Advanced.EraserBindTouchMultiplier = ToggleSwitchEraserBindTouchMultiplier.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchIsQuadIR_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Advanced.IsQuadIR = ToggleSwitchIsQuadIR.IsOn;
            SaveSettingsToFile();
        }

        private void ToggleSwitchIsLogEnabled_Toggled(object sender, RoutedEventArgs e)
        {
            if (!isLoaded) return;
            Settings.Advanced.IsLogEnabled = ToggleSwitchIsLogEnabled.IsOn;
            SaveSettingsToFile();
        }

        #endregion

        public static void SaveSettingsToFile()
        {
            string text = JsonConvert.SerializeObject(Settings, Formatting.Indented);
            try
            {
                File.WriteAllText(App.RootPath + settingsFileName, text);
            }
            catch { }
        }

        private void SCManipulationBoundaryFeedback(object sender, ManipulationBoundaryFeedbackEventArgs e)
        {
            e.Handled = true;
        }

        private void HyperlinkSource_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("https://github.com/WXRIW/Ink-Canvas");
        }

        #endregion

        #region Left Side Panel

        #region Other Controls

        private void BtnPenWidthDecrease_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                InkWidthSlider.Value -= 1;
            }
            catch { }
        }

        private void BtnPenWidthIncrease_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                InkWidthSlider.Value += 1;
            }
            catch { }
        }


        private void BtnFingerDragMode_Click(object sender, RoutedEventArgs e)
        {
            if (isSingleFingerDragMode)
            {
                isSingleFingerDragMode = false;
                BtnFingerDragMode.Content = "Single\nDrag";
            }
            else
            {
                isSingleFingerDragMode = true;
                BtnFingerDragMode.Content = "Multi\nDrag";
            }
        }

        private void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            if (inkCanvas.GetSelectedStrokes().Count != 0)
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                inkCanvas.Select(new StrokeCollection());
            }
            var item = timeMachine.Undo();
            if (item != null) ApplyHistoryToCanvas(item);
        }
        private void BtnRedo_Click(object sender, RoutedEventArgs e)
        {
            CancelEraserLassoGesture();
            if (inkCanvas.GetSelectedStrokes().Count != 0)
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                inkCanvas.Select(new StrokeCollection());
            }
            var item = timeMachine.Redo();
            if (item != null) ApplyHistoryToCanvas(item);
        }
        private void Btn_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!isLoaded) return;
            try
            {
                if (((Button)sender).IsEnabled)
                {
                    ((UIElement)((Button)sender).Content).Opacity = 1;
                }
                else
                {
                    ((UIElement)((Button)sender).Content).Opacity = 0.25;
                }
            }
            catch { }
        }
        #endregion Other Controls

        #endregion Left Side Panel

        #region Selection Gestures

        #region Floating Control

        object lastBorderMouseDownObject;

        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            lastBorderMouseDownObject = sender;
        }

        bool isStrokeSelectionCloneOn = false;
        private void BorderStrokeSelectionClone_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            if (isStrokeSelectionCloneOn)
            {
                BorderStrokeSelectionClone.Background = Brushes.Transparent;

                isStrokeSelectionCloneOn = false;
            }
            else
            {
                BorderStrokeSelectionClone.Background = new SolidColorBrush(StringToColor("#FF1ED760"));

                isStrokeSelectionCloneOn = true;
            }
        }

        private void BorderStrokeSelectionCloneToNewBoard_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            var strokes = inkCanvas.GetSelectedStrokes();
            inkCanvas.Select(new StrokeCollection());
            strokes = strokes.Clone();
            BtnWhiteBoardAdd_Click(null, null);
            inkCanvas.Strokes.Add(strokes);
        }

        private void BorderStrokeSelectionDelete_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject == sender)
            {
                SymbolIconDelete_MouseUp(sender, e);
            }
        }

        private void GridPenWidthDecrease_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            ChangeStrokeThickness(0.8);
        }

        private void GridPenWidthIncrease_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            ChangeStrokeThickness(1.25);
        }

        private void ChangeStrokeThickness(double multipler)
        {
            foreach (Stroke stroke in inkCanvas.GetSelectedStrokes())
            {
                //stroke.DrawingAttributes.Width *= 1.25;
                //stroke.DrawingAttributes.Height *= 1.25;

                var newWidth = stroke.DrawingAttributes.Width * multipler;
                var newHeight = stroke.DrawingAttributes.Height * multipler;

                if (newWidth >= DrawingAttributes.MinWidth && newWidth <= DrawingAttributes.MaxWidth
                    && newHeight >= DrawingAttributes.MinHeight && newHeight <= DrawingAttributes.MaxHeight)
                {
                    stroke.DrawingAttributes.Width = newWidth;
                    stroke.DrawingAttributes.Height = newHeight;
                }
            }
            if (DrawingAttributesHistory.Count > 0)
            {

                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private void GridPenWidthRestore_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            foreach (Stroke stroke in inkCanvas.GetSelectedStrokes())
            {
                stroke.DrawingAttributes.Width = inkCanvas.DefaultDrawingAttributes.Width;
                stroke.DrawingAttributes.Height = inkCanvas.DefaultDrawingAttributes.Height;
            }
        }

        private void ImageFlipHorizontal_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            Matrix m = new Matrix();

            // Find center of element and then transform to get current location of center
            FrameworkElement fe = e.Source as FrameworkElement;
            Point center = new Point(fe.ActualWidth / 2, fe.ActualHeight / 2);
            center = new Point(inkCanvas.GetSelectionBounds().Left + inkCanvas.GetSelectionBounds().Width / 2,
                inkCanvas.GetSelectionBounds().Top + inkCanvas.GetSelectionBounds().Height / 2);
            center = m.Transform(center);  // Transform to center point for matrix scale and rotation

            // Update matrix to reflect translation/rotation
            m.ScaleAt(-1, 1, center.X, center.Y);  // Scale

            StrokeCollection targetStrokes = inkCanvas.GetSelectedStrokes();
            foreach (Stroke stroke in targetStrokes)
            {
                stroke.Transform(m, false);
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                var collecion = new StrokeCollection();
                foreach (var item in DrawingAttributesHistory)
                {
                    collecion.Add(item.Key);
                }
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
            //updateBorderStrokeSelectionControlLocation();
        }

        private void ImageFlipVertical_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            Matrix m = new Matrix();

            // Find center of element and then transform to get current location of center
            FrameworkElement fe = e.Source as FrameworkElement;
            Point center = new Point(fe.ActualWidth / 2, fe.ActualHeight / 2);
            center = new Point(inkCanvas.GetSelectionBounds().Left + inkCanvas.GetSelectionBounds().Width / 2,
                inkCanvas.GetSelectionBounds().Top + inkCanvas.GetSelectionBounds().Height / 2);
            center = m.Transform(center);  // Transform to center point for matrix scale and rotation

            // Update matrix to reflect translation/rotation
            m.ScaleAt(1, -1, center.X, center.Y);  // Scale

            StrokeCollection targetStrokes = inkCanvas.GetSelectedStrokes();
            foreach (Stroke stroke in targetStrokes)
            {
                stroke.Transform(m, false);
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private void ImageRotate45_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            Matrix m = new Matrix();

            // Find center of element and then transform to get current location of center
            FrameworkElement fe = e.Source as FrameworkElement;
            Point center = new Point(fe.ActualWidth / 2, fe.ActualHeight / 2);
            center = new Point(inkCanvas.GetSelectionBounds().Left + inkCanvas.GetSelectionBounds().Width / 2,
                inkCanvas.GetSelectionBounds().Top + inkCanvas.GetSelectionBounds().Height / 2);
            center = m.Transform(center);  // Transform to center point for matrix scale and rotation

            // Update matrix to reflect translation/rotation
            m.RotateAt(45, center.X, center.Y);  // Rotate

            StrokeCollection targetStrokes = inkCanvas.GetSelectedStrokes();
            foreach (Stroke stroke in targetStrokes)
            {
                stroke.Transform(m, false);
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private void ImageRotate90_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            Matrix m = new Matrix();

            // Find center of element and then transform to get current location of center
            FrameworkElement fe = e.Source as FrameworkElement;
            Point center = new Point(fe.ActualWidth / 2, fe.ActualHeight / 2);
            center = new Point(inkCanvas.GetSelectionBounds().Left + inkCanvas.GetSelectionBounds().Width / 2,
                inkCanvas.GetSelectionBounds().Top + inkCanvas.GetSelectionBounds().Height / 2);
            center = m.Transform(center);  // Transform to center point for matrix scale and rotation

            // Update matrix to reflect translation/rotation
            m.RotateAt(90, center.X, center.Y);  // Rotate

            StrokeCollection targetStrokes = inkCanvas.GetSelectedStrokes();
            foreach (Stroke stroke in targetStrokes)
            {
                stroke.Transform(m, false);
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                var collecion = new StrokeCollection();
                foreach (var item in DrawingAttributesHistory)
                {
                    collecion.Add(item.Key);
                }
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        #endregion


        bool isGridInkCanvasSelectionCoverMouseDown = false;
        StrokeCollection StrokesSelectionClone = new StrokeCollection();

        private bool isSelectionCoverDragging = false;
        private Point selectionCoverLastPoint;

        /// <summary>
        /// Selection bounds grown a little, so thin shapes such as a line are still easy to grab.
        /// </summary>
        private Rect GetSelectionHitBounds()
        {
            Rect bounds = inkCanvas.GetSelectionBounds();
            if (bounds.IsEmpty) return bounds;
            bounds.Inflate(20, 20);
            return bounds;
        }

        private void GridInkCanvasSelectionCover_MouseDown(object sender, MouseButtonEventArgs e)
        {
            isGridInkCanvasSelectionCoverMouseDown = true;
            isSelectionCoverDragging = false;

            Point position = e.GetPosition(inkCanvas);
            selectionCoverLastPoint = position;

            Rect bounds = GetSelectionHitBounds();
            if (bounds.IsEmpty || !bounds.Contains(position)) return;

            // Pressing on the shape starts the drag right away, no extra click needed.
            if (isStrokeSelectionCloneOn)
            {
                StrokeCollection strokes = inkCanvas.GetSelectedStrokes();
                isProgramChangeStrokeSelection = true;
                inkCanvas.Select(new StrokeCollection());
                StrokesSelectionClone = strokes.Clone();
                inkCanvas.Select(strokes);
                isProgramChangeStrokeSelection = false;
                inkCanvas.Strokes.Add(StrokesSelectionClone);
            }

            isSelectionCoverDragging = true;
            // Park the hint out of reach so the per-stroke hook does not commit an undo
            // step on every single move event, the whole drag is committed on mouse up.
            _manipulationStrokeCountHint = int.MaxValue;
            GridInkCanvasSelectionCover.CaptureMouse();
        }

        private void GridInkCanvasSelectionCover_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isSelectionCoverDragging) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndSelectionCoverDrag();
                return;
            }

            Point position = e.GetPosition(inkCanvas);
            Vector delta = position - selectionCoverLastPoint;
            if (Math.Abs(delta.X) < 0.01 && Math.Abs(delta.Y) < 0.01) return;
            selectionCoverLastPoint = position;

            var matrix = new Matrix();
            matrix.Translate(delta.X, delta.Y);
            foreach (Stroke stroke in inkCanvas.GetSelectedStrokes()) stroke.Transform(matrix, false);
            updateBorderStrokeSelectionControlLocation();
        }

        private void EndSelectionCoverDrag()
        {
            isSelectionCoverDragging = false;
            _manipulationStrokeCountHint = 0;
            if (GridInkCanvasSelectionCover.IsMouseCaptured) GridInkCanvasSelectionCover.ReleaseMouseCapture();
            CommitSelectionManipulationHistory();
            updateBorderStrokeSelectionControlLocation();
        }

        /// <summary>Writes a finished move / rotation of the selection into the undo history.</summary>
        private void CommitSelectionManipulationHistory()
        {
            if (StrokeManipulationHistory?.Count > 0)
            {
                timeMachine.CommitStrokeManipulationHistory(StrokeManipulationHistory);
                foreach (var item in StrokeManipulationHistory)
                {
                    StrokeInitialHistory[item.Key] = item.Value.Item2;
                }
                StrokeManipulationHistory = null;
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private void GridInkCanvasSelectionCover_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!isGridInkCanvasSelectionCoverMouseDown) return;
            isGridInkCanvasSelectionCoverMouseDown = false;

            if (isSelectionCoverDragging)
            {
                // The shape was dragged. It stays selected, so it can be moved again.
                EndSelectionCoverDrag();
                return;
            }

            // Pressed away from the shape: an automatic selection is finished here and the
            // pen comes back. A selection made with the select tool is left alone.
            if (isAutoShapeSelection)
            {
                RestorePenAfterAutoSelect();
                return;
            }
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
        }

        #region Free rotation of the selection

        private bool isRotatingSelection = false;
        private int rotateTouchDeviceId = -1;
        private Point selectionRotateCenter;
        private double selectionRotateStartAngle;
        private double selectionRotateApplied;
        private StrokeCollection selectionRotateTargets;

        /// <summary>Rotation snaps to this grid, but only while Shift is held.</summary>
        private const double RotationSnapStep = 15.0;

        private static double AngleOf(Point center, Point position)
        {
            return Math.Atan2(position.Y - center.Y, position.X - center.X) * 180 / Math.PI;
        }

        private void BeginSelectionRotation(Point position)
        {
            StrokeCollection selected = inkCanvas.GetSelectedStrokes();
            if (selected.Count == 0) return;

            Rect bounds = inkCanvas.GetSelectionBounds();
            if (bounds.IsEmpty) return;

            selectionRotateCenter = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            selectionRotateStartAngle = AngleOf(selectionRotateCenter, position);
            selectionRotateApplied = 0;
            selectionRotateTargets = selected;
            isRotatingSelection = true;
            // Keep the whole rotation in one undo step.
            _manipulationStrokeCountHint = int.MaxValue;
        }

        private void UpdateSelectionRotation(Point position)
        {
            if (!isRotatingSelection || selectionRotateTargets == null) return;

            // Absolute angle against the point the gesture started from. Deriving the total
            // this way instead of summing per-move deltas keeps the shape glued to the pointer.
            double total = AngleOf(selectionRotateCenter, position) - selectionRotateStartAngle;
            while (total > 180) total -= 360;
            while (total < -180) total += 360;
            total += Math.Round((selectionRotateApplied - total) / 360) * 360;

            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                total = Math.Round(total / RotationSnapStep) * RotationSnapStep;
            }

            double step = total - selectionRotateApplied;
            if (Math.Abs(step) < 0.05) return;
            selectionRotateApplied = total;

            var matrix = new Matrix();
            matrix.RotateAt(step, selectionRotateCenter.X, selectionRotateCenter.Y);
            foreach (Stroke stroke in selectionRotateTargets) stroke.Transform(matrix, false);

            // The handles and the toolbar are deliberately left where they are: the bounding
            // box of a rotating shape keeps changing shape, and following it makes them jump
            // around under the pointer. They are put back in place when the gesture ends.
        }

        private void EndSelectionRotation()
        {
            if (!isRotatingSelection) return;
            isRotatingSelection = false;
            rotateTouchDeviceId = -1;
            selectionRotateTargets = null;
            _manipulationStrokeCountHint = 0;
            if (BorderSelectionRotateHandle.IsMouseCaptured) BorderSelectionRotateHandle.ReleaseMouseCapture();
            CommitSelectionManipulationHistory();
            updateBorderStrokeSelectionControlLocation();
        }

        private void BorderSelectionRotateHandle_MouseDown(object sender, MouseButtonEventArgs e)
        {
            BeginSelectionRotation(e.GetPosition(inkCanvas));
            if (isRotatingSelection) BorderSelectionRotateHandle.CaptureMouse();
            e.Handled = true;
        }

        private void BorderSelectionRotateHandle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isRotatingSelection || rotateTouchDeviceId != -1) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndSelectionRotation();
                return;
            }
            UpdateSelectionRotation(e.GetPosition(inkCanvas));
            e.Handled = true;
        }

        private void BorderSelectionRotateHandle_MouseUp(object sender, MouseButtonEventArgs e)
        {
            EndSelectionRotation();
            e.Handled = true;
        }

        private void BorderSelectionRotateHandle_PreviewTouchDown(object sender, TouchEventArgs e)
        {
            BeginSelectionRotation(e.GetTouchPoint(inkCanvas).Position);
            if (isRotatingSelection)
            {
                rotateTouchDeviceId = e.TouchDevice.Id;
                BorderSelectionRotateHandle.CaptureTouch(e.TouchDevice);
            }
            e.Handled = true;
        }

        private void BorderSelectionRotateHandle_PreviewTouchMove(object sender, TouchEventArgs e)
        {
            if (!isRotatingSelection || e.TouchDevice.Id != rotateTouchDeviceId) return;
            UpdateSelectionRotation(e.GetTouchPoint(inkCanvas).Position);
            e.Handled = true;
        }

        private void BorderSelectionRotateHandle_PreviewTouchUp(object sender, TouchEventArgs e)
        {
            if (e.TouchDevice.Id == rotateTouchDeviceId)
            {
                BorderSelectionRotateHandle.ReleaseTouchCapture(e.TouchDevice);
                EndSelectionRotation();
            }
            e.Handled = true;
        }

        #endregion

        #region Free resizing of the selection

        private bool isResizingSelection = false;
        private int resizeTouchDeviceId = -1;
        private Point selectionResizeCenter;
        private double selectionResizeStartDistance;
        private double selectionResizeApplied = 1;

        private void BeginSelectionResize(Point position)
        {
            if (inkCanvas.GetSelectedStrokes().Count == 0) return;

            Rect bounds = inkCanvas.GetSelectionBounds();
            if (bounds.IsEmpty) return;

            selectionResizeCenter = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            selectionResizeStartDistance = (position - selectionResizeCenter).Length;
            if (selectionResizeStartDistance < 1) return;

            selectionResizeApplied = 1;
            isResizingSelection = true;
            _manipulationStrokeCountHint = int.MaxValue;
        }

        private void UpdateSelectionResize(Point position)
        {
            if (!isResizingSelection) return;

            double distance = (position - selectionResizeCenter).Length;
            double factor = distance / selectionResizeStartDistance;
            factor = Math.Max(0.15, Math.Min(8.0, factor));

            double step = factor / selectionResizeApplied;
            if (Math.Abs(step - 1) < 0.001) return;
            selectionResizeApplied = factor;

            var matrix = new Matrix();
            matrix.ScaleAt(step, step, selectionResizeCenter.X, selectionResizeCenter.Y);
            foreach (Stroke stroke in inkCanvas.GetSelectedStrokes()) stroke.Transform(matrix, false);
            updateBorderStrokeSelectionControlLocation();
        }

        private void EndSelectionResize()
        {
            if (!isResizingSelection) return;
            isResizingSelection = false;
            resizeTouchDeviceId = -1;
            _manipulationStrokeCountHint = 0;
            if (BorderSelectionResizeHandle.IsMouseCaptured) BorderSelectionResizeHandle.ReleaseMouseCapture();
            CommitSelectionManipulationHistory();
            updateBorderStrokeSelectionControlLocation();
        }

        private void BorderSelectionResizeHandle_MouseDown(object sender, MouseButtonEventArgs e)
        {
            BeginSelectionResize(e.GetPosition(inkCanvas));
            if (isResizingSelection) BorderSelectionResizeHandle.CaptureMouse();
            e.Handled = true;
        }

        private void BorderSelectionResizeHandle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isResizingSelection || resizeTouchDeviceId != -1) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndSelectionResize();
                return;
            }
            UpdateSelectionResize(e.GetPosition(inkCanvas));
            e.Handled = true;
        }

        private void BorderSelectionResizeHandle_MouseUp(object sender, MouseButtonEventArgs e)
        {
            EndSelectionResize();
            e.Handled = true;
        }

        private void BorderSelectionResizeHandle_PreviewTouchDown(object sender, TouchEventArgs e)
        {
            BeginSelectionResize(e.GetTouchPoint(inkCanvas).Position);
            if (isResizingSelection)
            {
                resizeTouchDeviceId = e.TouchDevice.Id;
                BorderSelectionResizeHandle.CaptureTouch(e.TouchDevice);
            }
            e.Handled = true;
        }

        private void BorderSelectionResizeHandle_PreviewTouchMove(object sender, TouchEventArgs e)
        {
            if (!isResizingSelection || e.TouchDevice.Id != resizeTouchDeviceId) return;
            UpdateSelectionResize(e.GetTouchPoint(inkCanvas).Position);
            e.Handled = true;
        }

        private void BorderSelectionResizeHandle_PreviewTouchUp(object sender, TouchEventArgs e)
        {
            if (e.TouchDevice.Id == resizeTouchDeviceId)
            {
                BorderSelectionResizeHandle.ReleaseTouchCapture(e.TouchDevice);
                EndSelectionResize();
            }
            e.Handled = true;
        }

        #endregion

        private void BtnSelect_Click(object sender, RoutedEventArgs e)
        {
            isAutoShapeSelection = false;
            forceEraser = true;
            drawingShapeMode = 0;
            inkCanvas.IsManipulationEnabled = false;
            if (inkCanvas.EditingMode == InkCanvasEditingMode.Select)
            {
                if (inkCanvas.GetSelectedStrokes().Count == inkCanvas.Strokes.Count)
                {
                    inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    inkCanvas.IsManipulationEnabled = true;
                }
                else
                {
                    //inkCanvas.Select(inkCanvas.Strokes);
                    // Fixed bug: When strokes with zero height/width are created (e.g. mouse click), select-all could not use clone/rotate/flip/resize/delete
                    StrokeCollection selectedStrokes = new StrokeCollection();
                    foreach (Stroke stroke in inkCanvas.Strokes)
                    {
                        if (stroke.GetBounds().Width > 0 && stroke.GetBounds().Height > 0)
                        {
                            selectedStrokes.Add(stroke);
                        }
                    }
                    inkCanvas.Select(selectedStrokes);
                }
            }
            else
            {
                inkCanvas.EditingMode = InkCanvasEditingMode.Select;

            }
        }

        double BorderStrokeSelectionControlWidth = 490.0;
        double BorderStrokeSelectionControlHeight = 80.0;
        bool isProgramChangeStrokeSelection = false;

        private void inkCanvas_SelectionChanged(object sender, EventArgs e)
        {
            if (isProgramChangeStrokeSelection) return;
            if (inkCanvas.GetSelectedStrokes().Count == 0)
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;

                // Clicking away from an automatically selected shape empties the selection.
                // That is the moment the shape is final, so hand the pen back.
                if (isAutoShapeSelection)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (isAutoShapeSelection && inkCanvas.GetSelectedStrokes().Count == 0)
                        {
                            RestorePenAfterAutoSelect();
                        }
                    }), DispatcherPriority.Background);
                }
            }
            else
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Visible;
                BorderStrokeSelectionClone.Background = Brushes.Transparent;
                isStrokeSelectionCloneOn = false;
                updateBorderStrokeSelectionControlLocation();
            }
        }

        /// <summary>
        /// Leaves the given strokes selected right after they were created, so the shape can
        /// be dragged, resized, cloned or deleted without picking the select tool first.
        /// </summary>
        private void SelectShapeStrokes(StrokeCollection strokes)
        {
            if (strokes == null || strokes.Count == 0) return;

            // Exactly the state the select tool sets up. forceEraser is what stops the touch
            // and manipulation handlers from flipping the canvas back to Ink mode, which would
            // silently drop the selection again.
            forceEraser = true;
            drawingShapeMode = 0;
            inkCanvas.IsManipulationEnabled = false;
            inkCanvas.EditingMode = InkCanvasEditingMode.Select;
            isAutoShapeSelection = true;

            // Let inkCanvas_SelectionChanged bring up the cover and the selection toolbar,
            // so an auto-selected shape behaves like a hand-selected one.
            inkCanvas.Select(strokes);
        }

        /// <summary>True while a freshly created shape is selected without the user asking for the select tool.</summary>
        private bool isAutoShapeSelection = false;



        /// <summary>
        /// Drops an automatic selection and hands the pen back. Without this the next stroke
        /// would silently start a lasso instead of drawing.
        /// </summary>
        private void RestorePenAfterAutoSelect()
        {
            isAutoShapeSelection = false;
            isProgramChangeStrokeSelection = true;
            inkCanvas.Select(new StrokeCollection());
            isProgramChangeStrokeSelection = false;
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            BtnPen_Click(null, null);
        }

        /// <summary>
        /// Same as <see cref="SelectShapeStrokes"/>, but waits until the current pen or touch
        /// gesture is fully processed. Recognition happens while the stroke is still being
        /// committed, and switching the editing mode in the middle of that leaves the canvas
        /// in a half-selected state.
        /// </summary>
        private void SelectShapeStrokesWhenInputIdle(StrokeCollection strokes)
        {
            if (strokes == null || strokes.Count == 0) return;

            var target = new StrokeCollection();
            foreach (Stroke stroke in strokes) target.Add(stroke);

            Dispatcher.BeginInvoke(new Action(() =>
            {
                var alive = new StrokeCollection();
                foreach (Stroke stroke in target)
                {
                    if (inkCanvas.Strokes.Contains(stroke)) alive.Add(stroke);
                }
                if (alive.Count != target.Count) return; // the shape was already changed again
                if (isMouseDown || dec.Count > 0) return; // the user is already drawing again
                SelectShapeStrokes(alive);
            }), DispatcherPriority.Background);
        }

        private void updateBorderStrokeSelectionControlLocation()
        {
            // GetSelectionBounds() walks every selected stroke's geometry, so take it
            // once per call instead of four times (this runs on every drag move event).
            Rect bounds = inkCanvas.GetSelectionBounds();
            double borderLeft = (bounds.Left + bounds.Right - BorderStrokeSelectionControlWidth) / 2;
            double borderTop = bounds.Bottom + 15;
            if (borderLeft < 0) borderLeft = 0;
            if (borderTop < 0) borderTop = 0;
            if (Width - borderLeft < BorderStrokeSelectionControlWidth || double.IsNaN(borderLeft)) borderLeft = Width - BorderStrokeSelectionControlWidth;
            if (Height - borderTop < BorderStrokeSelectionControlHeight || double.IsNaN(borderTop)) borderTop = Height - BorderStrokeSelectionControlHeight;
            BorderStrokeSelectionControl.Margin = new Thickness(borderLeft, borderTop, 0, 0);

            // The rotation handle floats above the middle of the selection.
            double handleSize = BorderSelectionRotateHandle.Width;
            double handleLeft = (bounds.Left + bounds.Right - handleSize) / 2;
            double handleTop = bounds.Top - handleSize - 16;
            if (double.IsNaN(handleLeft) || double.IsInfinity(handleLeft)) handleLeft = 0;
            if (double.IsNaN(handleTop) || double.IsInfinity(handleTop)) handleTop = 0;
            if (handleLeft < 0) handleLeft = 0;
            if (handleTop < 0) handleTop = bounds.Bottom + 16; // no room above, put it below
            if (handleLeft > Width - handleSize) handleLeft = Width - handleSize;
            if (handleTop > Height - handleSize) handleTop = Height - handleSize;
            BorderSelectionRotateHandle.Margin = new Thickness(handleLeft, handleTop, 0, 0);

            // The resize handle sits on the bottom right corner of the selection.
            double resizeSize = BorderSelectionResizeHandle.Width;
            double resizeLeft = bounds.Right - resizeSize / 2;
            double resizeTop = bounds.Bottom - resizeSize / 2;
            if (double.IsNaN(resizeLeft) || double.IsInfinity(resizeLeft)) resizeLeft = 0;
            if (double.IsNaN(resizeTop) || double.IsInfinity(resizeTop)) resizeTop = 0;
            resizeLeft = Math.Max(0, Math.Min(resizeLeft, Width - resizeSize));
            resizeTop = Math.Max(0, Math.Min(resizeTop, Height - resizeSize));
            BorderSelectionResizeHandle.Margin = new Thickness(resizeLeft, resizeTop, 0, 0);
        }

        private void GridInkCanvasSelectionCover_ManipulationStarting(object sender, ManipulationStartingEventArgs e)
        {
            e.Mode = ManipulationModes.All;
        }

        private void GridInkCanvasSelectionCover_ManipulationCompleted(object sender, ManipulationCompletedEventArgs e)
        {
            if (StrokeManipulationHistory?.Count > 0)
            {
                timeMachine.CommitStrokeManipulationHistory(StrokeManipulationHistory);
                foreach (var item in StrokeManipulationHistory)
                {
                    StrokeInitialHistory[item.Key] = item.Value.Item2;
                }
                StrokeManipulationHistory = null;
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private void GridInkCanvasSelectionCover_ManipulationDelta(object sender, ManipulationDeltaEventArgs e)
        {
            try
            {
                if (dec.Count >= 1)
                {
                    ManipulationDelta md = e.DeltaManipulation;
                    Vector trans = md.Translation;  // Get translation vector
                    double rotate = md.Rotation;  // Get rotation angle
                    Vector scale = md.Scale;  // Get scale factor

                    Matrix m = new Matrix();

                    // Find center of element and then transform to get current location of center
                    // One bounds lookup instead of four - this runs on every move event.
                    Rect selBounds = inkCanvas.GetSelectionBounds();
                    Point center = new Point(selBounds.Left + selBounds.Width / 2,
                                             selBounds.Top + selBounds.Height / 2);
                    center = m.Transform(center);  // Transform to center point for matrix scale and rotation

                    // Update matrix to reflect translation/rotation
                    m.Translate(trans.X, trans.Y);  // Translate
                    m.ScaleAt(scale.X, scale.Y, center.X, center.Y);  // Scale

                    StrokeCollection strokes = inkCanvas.GetSelectedStrokes();
                    if (StrokesSelectionClone.Count != 0)
                    {
                        strokes = StrokesSelectionClone;
                    }
                    else if (Settings.Gesture.IsEnableTwoFingerRotationOnSelection)
                    {
                        m.RotateAt(rotate, center.X, center.Y);  // Rotate
                    }

                    // Writing DrawingAttributes fires the undo-history hooks, which clone
                    // the attributes for every stroke. During a plain drag the scale is 1,
                    // so that work is pure overhead - only rescale when actually scaling.
                    bool isScaling = Math.Abs(md.Scale.X - 1.0) > 0.0001
                                  || Math.Abs(md.Scale.Y - 1.0) > 0.0001;

                    // Let the per-stroke history hook reuse this count instead of
                    // calling GetSelectedStrokes() once per stroke per move event.
                    _manipulationStrokeCountHint = strokes.Count;
                    try
                    {
                        foreach (Stroke stroke in strokes)
                        {
                            stroke.Transform(m, false);

                            if (isScaling)
                            {
                                try
                                {
                                    stroke.DrawingAttributes.Width *= md.Scale.X;
                                    stroke.DrawingAttributes.Height *= md.Scale.Y;
                                }
                                catch { }
                            }
                        }
                    }
                    finally
                    {
                        _manipulationStrokeCountHint = 0;
                    }
                    updateBorderStrokeSelectionControlLocation();
                }
            }
            catch { }
        }

        private void GridInkCanvasSelectionCover_TouchDown(object sender, TouchEventArgs e)
        {
        }

        private void GridInkCanvasSelectionCover_TouchUp(object sender, TouchEventArgs e)
        {
        }

        Point lastTouchPointOnGridInkCanvasCover = new Point(0, 0);
        private void GridInkCanvasSelectionCover_PreviewTouchDown(object sender, TouchEventArgs e)
        {
            RegisterTouchContact(e.TouchDevice.Id);
            //When only 1 device, record center point
            if (dec.Count == 1)
            {
                TouchPoint touchPoint = e.GetTouchPoint(null);
                centerPoint = touchPoint.Position;
                lastTouchPointOnGridInkCanvasCover = touchPoint.Position;

                if (isStrokeSelectionCloneOn)
                {
                    StrokeCollection strokes = inkCanvas.GetSelectedStrokes();
                    isProgramChangeStrokeSelection = true;
                    inkCanvas.Select(new StrokeCollection());
                    StrokesSelectionClone = strokes.Clone();
                    inkCanvas.Select(strokes);
                    isProgramChangeStrokeSelection = false;
                    inkCanvas.Strokes.Add(StrokesSelectionClone);
                }
            }
        }

        private void GridInkCanvasSelectionCover_PreviewTouchUp(object sender, TouchEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            dec.Remove(e.TouchDevice.Id);
            if (dec.Count >= 1) return;
            RestoreEditingModeAfterGesture();
            isProgramChangeStrokeSelection = false;
            if (lastTouchPointOnGridInkCanvasCover == e.GetTouchPoint(null).Position)
            {
                if (lastTouchPointOnGridInkCanvasCover.X < inkCanvas.GetSelectionBounds().Left ||
                    lastTouchPointOnGridInkCanvasCover.Y < inkCanvas.GetSelectionBounds().Top ||
                    lastTouchPointOnGridInkCanvasCover.X > inkCanvas.GetSelectionBounds().Right ||
                    lastTouchPointOnGridInkCanvasCover.Y > inkCanvas.GetSelectionBounds().Bottom)
                {
                    StrokesSelectionClone = new StrokeCollection();
                    if (isAutoShapeSelection)
                    {
                        // Tapping away from an automatic selection returns to the pen.
                        RestorePenAfterAutoSelect();
                        return;
                    }
                    inkCanvas.Select(new StrokeCollection());
                }
            }
            else if (inkCanvas.GetSelectedStrokes().Count == 0)
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                StrokesSelectionClone = new StrokeCollection();
            }
            else
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Visible;
                StrokesSelectionClone = new StrokeCollection();
            }
        }

        #endregion Selection Gestures

        #region Shape Drawing

        #region Floating Bar Control

        private void ImageDrawShape_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (BorderDrawShape.Visibility == Visibility.Visible)
            {
                BorderDrawShape.Visibility = Visibility.Collapsed;
            }
            else
            {
                BorderDrawShape.Visibility = Visibility.Visible;
            }
        }

        #endregion Floating Bar Control

        private int _drawingShapeMode;
        int drawingShapeMode
        {
            get { return _drawingShapeMode; }
            set
            {
                // Every tool transition starts with no active pointer gesture. Remove a
                // transient preview only when the old mouse latch was actually stuck; during
                // normal shape completion SelectShapeStrokes sets this property after MouseUp.
                bool hadStalePointerLatch = isMouseDown;
                ResetLegacyShapePointerState(removeTransientShapePreview: hadStalePointerLatch);

                if (value != 0 && value != _drawingShapeMode)
                    PrepareCanvasForShapeDrawing();

                _drawingShapeMode = value;
                if (inkCanvas != null) inkCanvas.DrawingShapeMode = value;
            }
        }
        bool isLongPressSelected = false; // Stores whether in "selected" state, to avoid switching to pen after lifting

        #region Buttons

        private void SymbolIconPinBorderDrawShape_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            ToggleSwitchDrawShapeBorderAutoHide.IsOn = !ToggleSwitchDrawShapeBorderAutoHide.IsOn;

            if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
            {
                ((iNKORE.UI.WPF.Modern.Controls.SymbolIcon)sender).Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Pin;
            }
            else
            {
                ((iNKORE.UI.WPF.Modern.Controls.SymbolIcon)sender).Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.UnPin;
            }
        }

        object lastMouseDownSender = null;
        DateTime lastMouseDownTime = DateTime.MinValue;

        private async void Image_MouseDown(object sender, MouseButtonEventArgs e)
        {
            lastMouseDownSender = sender;
            lastMouseDownTime = DateTime.Now;

            await Task.Delay(500);

            if (lastMouseDownSender == sender)
            {
                lastMouseDownSender = null;
                var dA = new DoubleAnimation(1, 0.3, new Duration(TimeSpan.FromMilliseconds(100)));
                ((UIElement)sender).BeginAnimation(OpacityProperty, dA);

                forceEraser = true;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                if (sender == ImageDrawLine)
                {
                    drawingShapeMode = 1;
                }
                else if (sender == ImageDrawDashedLine)
                {
                    drawingShapeMode = 8;
                }
                else if (sender == ImageDrawDotLine)
                {
                    drawingShapeMode = 18;
                }
                else if (sender == ImageDrawArrow)
                {
                    drawingShapeMode = 2;
                }
                else if (sender == ImageDrawParallelLine)
                {
                    drawingShapeMode = 15;
                }
                isLongPressSelected = true;
                if (isSingleFingerDragMode)
                {
                    BtnFingerDragMode_Click(BtnFingerDragMode, null);
                }
            }
        }

        private void BtnPen_Click(object sender, RoutedEventArgs e)
        {
            isAutoShapeSelection = false;
            forceEraser = false;
            drawingShapeMode = 0;
            inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
            isLongPressSelected = false;
        }

        private void BtnDrawLine_Click(object sender, EventArgs e)
        {
            if (lastMouseDownSender == sender)
            {
                forceEraser = true;
                drawingShapeMode = 1;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                CancelSingleFingerDragMode();
            }
            lastMouseDownSender = null;
            if (isLongPressSelected)
            {
                if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
                {
                    BorderDrawShape.Visibility = Visibility.Collapsed;
                }
                var dA = new DoubleAnimation(1, 1, new Duration(TimeSpan.FromMilliseconds(0)));
                ImageDrawLine.BeginAnimation(OpacityProperty, dA);
            }
        }

        private void BtnDrawDashedLine_Click(object sender, EventArgs e)
        {
            if (lastMouseDownSender == sender)
            {
                forceEraser = true;
                drawingShapeMode = 8;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                CancelSingleFingerDragMode();
            }
            lastMouseDownSender = null;
            if (isLongPressSelected)
            {
                if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
                {
                    BorderDrawShape.Visibility = Visibility.Collapsed;
                }
                var dA = new DoubleAnimation(1, 1, new Duration(TimeSpan.FromMilliseconds(0)));
                ImageDrawDashedLine.BeginAnimation(OpacityProperty, dA);
            }
        }

        private void BtnDrawDotLine_Click(object sender, EventArgs e)
        {
            if (lastMouseDownSender == sender)
            {
                forceEraser = true;
                drawingShapeMode = 18;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                CancelSingleFingerDragMode();
            }
            lastMouseDownSender = null;
            if (isLongPressSelected)
            {
                if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
                {
                    BorderDrawShape.Visibility = Visibility.Collapsed;
                }
                var dA = new DoubleAnimation(1, 1, new Duration(TimeSpan.FromMilliseconds(0)));
                ImageDrawDotLine.BeginAnimation(OpacityProperty, dA);
            }
        }

        private void BtnDrawArrow_Click(object sender, EventArgs e)
        {
            if (lastMouseDownSender == sender)
            {
                forceEraser = true;
                drawingShapeMode = 2;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                CancelSingleFingerDragMode();
            }
            lastMouseDownSender = null;
            if (isLongPressSelected)
            {
                if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
                {
                    BorderDrawShape.Visibility = Visibility.Collapsed;
                }
                var dA = new DoubleAnimation(1, 1, new Duration(TimeSpan.FromMilliseconds(0)));
                ImageDrawArrow.BeginAnimation(OpacityProperty, dA);
            }
        }

        private void BtnDrawParallelLine_Click(object sender, EventArgs e)
        {
            if (lastMouseDownSender == sender)
            {
                forceEraser = true;
                drawingShapeMode = 15;
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.IsManipulationEnabled = true;
                CancelSingleFingerDragMode();
            }
            lastMouseDownSender = null;
            if (isLongPressSelected)
            {
                if (ToggleSwitchDrawShapeBorderAutoHide.IsOn)
                {
                    BorderDrawShape.Visibility = Visibility.Collapsed;
                }
                var dA = new DoubleAnimation(1, 1, new Duration(TimeSpan.FromMilliseconds(0)));
                ImageDrawParallelLine.BeginAnimation(OpacityProperty, dA);
            }
        }

        private void BtnDrawCoordinate1_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 11;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCoordinate2_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 12;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCoordinate3_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 13;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCoordinate4_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 14;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCoordinate5_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 17;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRectangle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 3;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRectangleCenter_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 19;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawEllipse_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 4;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCircle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 5;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCenterEllipse_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 16;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCenterEllipseWithFocalPoint_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 23;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawDashedCircle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 10;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawHyperbola_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 24;
            drawMultiStepShapeCurrentStep = 0;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawHyperbolaWithFocalPoint_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 25;
            drawMultiStepShapeCurrentStep = 0;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawParabola1_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 20;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawParabolaWithFocalPoint_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 22;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawParabola2_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 21;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCylinder_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 6;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCone_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 7;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawCuboid_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 9;
            isFirstTouchCuboid = true;
            CuboidFrontRectIniP = new Point();
            CuboidFrontRectEndP = new Point();
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawTriangle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 26;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRightTriangle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 27;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawEquilateralTriangle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 28;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRhombus_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 29;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawTrapezoid_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 30;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRegularPentagon_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 31;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawRegularHexagon_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 32;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        private void BtnDrawAngle_Click(object sender, EventArgs e)
        {
            forceEraser = true;
            drawingShapeMode = 33;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.IsManipulationEnabled = true;
            CancelSingleFingerDragMode();
        }

        #endregion

        private void inkCanvas_TouchMove(object sender, TouchEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            if (isSingleFingerDragMode) return;
            if (drawingShapeMode != 0)
            {
                if (isLastTouchEraser)
                {
                    return;
                }
                //EraserContainer.Background = null;
                ImageEraser.Visibility = Visibility.Visible;
                if (isWaitUntilNextTouchDown) return;
                if (dec.Count > 1)
                {
                    isWaitUntilNextTouchDown = true;
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    return;
                }
                if (inkCanvas.EditingMode != InkCanvasEditingMode.None)
                {
                    inkCanvas.EditingMode = InkCanvasEditingMode.None;
                }
            }
            MouseTouchMove(e.GetTouchPoint(inkCanvas).Position);
        }

        int drawMultiStepShapeCurrentStep = 0; //Multi-step shape, current step
        StrokeCollection drawMultiStepShapeSpecialStrokeCollection = new StrokeCollection(); //Multi-step shape, current step
        //double drawMultiStepShapeSpecialParameter1 = 0.0; //Multi-step shape special param, usually represents a
        //double drawMultiStepShapeSpecialParameter2 = 0.0; //Multi-step shape special param, usually represents b
        double drawMultiStepShapeSpecialParameter3 = 0.0; //Multi-step shape special param, usually represents k

        private void MouseTouchMove(Point endP)
        {
            List<System.Windows.Point> pointList;
            StylusPointCollection point;
            Stroke stroke;
            StrokeCollection strokes = new StrokeCollection();
            Point newIniP = iniP;
            switch (drawingShapeMode)
            {
                case 1:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(iniP.X, iniP.Y),
                        new System.Windows.Point(endP.X, endP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 8:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    strokes.Add(GenerateDashedLineStrokeCollection(iniP, endP));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 18:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    strokes.Add(GenerateDotLineStrokeCollection(iniP, endP));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 2:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double w = 30, h = 10;
                    double theta = Math.Atan2(iniP.Y - endP.Y, iniP.X - endP.X);
                    double sint = Math.Sin(theta);
                    double cost = Math.Cos(theta);

                    pointList = new List<Point>
                    {
                        new Point(iniP.X, iniP.Y),
                        new Point(endP.X , endP.Y),
                        new Point(endP.X + (w * cost - h * sint), endP.Y + (w * sint + h * cost)),
                        new Point(endP.X,endP.Y),
                        new Point(endP.X + (w * cost + h * sint), endP.Y - (h * cost - w * sint))
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 15:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double d = GetDistance(iniP, endP);
                    if (d == 0) return;
                    double sinTheta = (iniP.Y - endP.Y) / d;
                    double cosTheta = (endP.X - iniP.X) / d;
                    double tanTheta = Math.Abs(sinTheta / cosTheta);
                    double x = 25;
                    if (Math.Abs(tanTheta) < 1.0 / 12)
                    {
                        sinTheta = 0;
                        cosTheta = 1;
                        endP.Y = iniP.Y;
                    }
                    if (tanTheta < 0.63 && tanTheta > 0.52) //30
                    {
                        sinTheta = sinTheta / Math.Abs(sinTheta) * 0.5;
                        cosTheta = cosTheta / Math.Abs(cosTheta) * 0.866;
                        endP.Y = iniP.Y - d * sinTheta;
                        endP.X = iniP.X + d * cosTheta;
                    }
                    if (tanTheta < 1.08 && tanTheta > 0.92) //45
                    {
                        sinTheta = sinTheta / Math.Abs(sinTheta) * 0.707;
                        cosTheta = cosTheta / Math.Abs(cosTheta) * 0.707;
                        endP.Y = iniP.Y - d * sinTheta;
                        endP.X = iniP.X + d * cosTheta;
                    }
                    if (tanTheta < 1.95 && tanTheta > 1.63) //60
                    {
                        sinTheta = sinTheta / Math.Abs(sinTheta) * 0.866;
                        cosTheta = cosTheta / Math.Abs(cosTheta) * 0.5;
                        endP.Y = iniP.Y - d * sinTheta;
                        endP.X = iniP.X + d * cosTheta;
                    }
                    if (Math.Abs(cosTheta / sinTheta) < 1.0 / 12)
                    {
                        endP.X = iniP.X;
                        sinTheta = 1;
                        cosTheta = 0;
                    }
                    strokes.Add(GenerateLineStroke(new Point(iniP.X - 3 * x * sinTheta, iniP.Y - 3 * x * cosTheta), new Point(endP.X - 3 * x * sinTheta, endP.Y - 3 * x * cosTheta)));
                    strokes.Add(GenerateLineStroke(new Point(iniP.X - x * sinTheta, iniP.Y - x * cosTheta), new Point(endP.X - x * sinTheta, endP.Y - x * cosTheta)));
                    strokes.Add(GenerateLineStroke(new Point(iniP.X + x * sinTheta, iniP.Y + x * cosTheta), new Point(endP.X + x * sinTheta, endP.Y + x * cosTheta)));
                    strokes.Add(GenerateLineStroke(new Point(iniP.X + 3 * x * sinTheta, iniP.Y + 3 * x * cosTheta), new Point(endP.X + 3 * x * sinTheta, endP.Y + 3 * x * cosTheta)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 11:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    strokes.Add(GenerateArrowLineStroke(new Point(2 * iniP.X - (endP.X - 20), iniP.Y), new Point(endP.X, iniP.Y)));
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, 2 * iniP.Y - (endP.Y + 20)), new Point(iniP.X, endP.Y)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 12:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    if (Math.Abs(iniP.X - endP.X) < 0.01) return;
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X + (iniP.X - endP.X) / Math.Abs(iniP.X - endP.X) * 25, iniP.Y), new Point(endP.X, iniP.Y)));
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, 2 * iniP.Y - (endP.Y + 20)), new Point(iniP.X, endP.Y)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 13:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    if (Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    strokes.Add(GenerateArrowLineStroke(new Point(2 * iniP.X - (endP.X - 20), iniP.Y), new Point(endP.X, iniP.Y)));
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, iniP.Y + (iniP.Y - endP.Y) / Math.Abs(iniP.Y - endP.Y) * 25), new Point(iniP.X, endP.Y)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 14:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    if (Math.Abs(iniP.X - endP.X) < 0.01 || Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X + (iniP.X - endP.X) / Math.Abs(iniP.X - endP.X) * 25, iniP.Y), new Point(endP.X, iniP.Y)));
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, iniP.Y + (iniP.Y - endP.Y) / Math.Abs(iniP.Y - endP.Y) * 25), new Point(iniP.X, endP.Y)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 17:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, iniP.Y), new Point(iniP.X + Math.Abs(endP.X - iniP.X), iniP.Y)));
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, iniP.Y), new Point(iniP.X, iniP.Y - Math.Abs(endP.Y - iniP.Y))));
                    d = (Math.Abs(iniP.X - endP.X) + Math.Abs(iniP.Y - endP.Y)) / 2;
                    strokes.Add(GenerateArrowLineStroke(new Point(iniP.X, iniP.Y), new Point(iniP.X - d / 1.76, iniP.Y + d / 1.76)));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 3:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(iniP.X, iniP.Y),
                        new System.Windows.Point(iniP.X, endP.Y),
                        new System.Windows.Point(endP.X, endP.Y),
                        new System.Windows.Point(endP.X, iniP.Y),
                        new System.Windows.Point(iniP.X, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 19:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double a = iniP.X - endP.X;
                    double b = iniP.Y - endP.Y;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(iniP.X - a, iniP.Y - b),
                        new System.Windows.Point(iniP.X - a, iniP.Y + b),
                        new System.Windows.Point(iniP.X + a, iniP.Y + b),
                        new System.Windows.Point(iniP.X + a, iniP.Y - b),
                        new System.Windows.Point(iniP.X - a, iniP.Y - b)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 4:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    pointList = GenerateEllipseGeometry(iniP, endP);
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 5:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double R = GetDistance(iniP, endP);
                    pointList = GenerateEllipseGeometry(new Point(iniP.X - R, iniP.Y - R), new Point(iniP.X + R, iniP.Y + R));
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 16:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double halfA = endP.X - iniP.X;
                    double halfB = endP.Y - iniP.Y;
                    pointList = GenerateEllipseGeometry(new Point(iniP.X - halfA, iniP.Y - halfB), new Point(iniP.X + halfA, iniP.Y + halfB));
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 23:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    a = Math.Abs(endP.X - iniP.X);
                    b = Math.Abs(endP.Y - iniP.Y);
                    pointList = GenerateEllipseGeometry(new Point(iniP.X - a, iniP.Y - b), new Point(iniP.X + a, iniP.Y + b));
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke);
                    double c = Math.Sqrt(Math.Abs(a * a - b * b));
                    StylusPoint stylusPoint;
                    if (a > b)
                    {
                        stylusPoint = new StylusPoint(iniP.X + c, iniP.Y, (float)1.0);
                        point = new StylusPointCollection();
                        point.Add(stylusPoint);
                        stroke = new Stroke(point)
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        };
                        strokes.Add(stroke.Clone());
                        stylusPoint = new StylusPoint(iniP.X - c, iniP.Y, (float)1.0);
                        point = new StylusPointCollection();
                        point.Add(stylusPoint);
                        stroke = new Stroke(point)
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        };
                        strokes.Add(stroke.Clone());
                    }
                    else if (a < b)
                    {
                        stylusPoint = new StylusPoint(iniP.X, iniP.Y - c, (float)1.0);
                        point = new StylusPointCollection();
                        point.Add(stylusPoint);
                        stroke = new Stroke(point)
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        };
                        strokes.Add(stroke.Clone());
                        stylusPoint = new StylusPoint(iniP.X, iniP.Y + c, (float)1.0);
                        point = new StylusPointCollection();
                        point.Add(stylusPoint);
                        stroke = new Stroke(point)
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        };
                        strokes.Add(stroke.Clone());
                    }
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 10:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    R = GetDistance(iniP, endP);
                    strokes = GenerateDashedLineEllipseStrokeCollection(new Point(iniP.X - R, iniP.Y - R), new Point(iniP.X + R, iniP.Y + R));
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 24:
                case 25:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    //Hyperbola x^2/a^2 - y^2/b^2 = 1
                    if (Math.Abs(iniP.X - endP.X) < 0.01 || Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    var pointList2 = new List<Point>();
                    var pointList3 = new List<Point>();
                    var pointList4 = new List<Point>();
                    if (drawMultiStepShapeCurrentStep == 0)
                    {
                        //First stroke: draw asymptotes
                        double k = Math.Abs((endP.Y - iniP.Y) / (endP.X - iniP.X));
                        strokes.Add(GenerateDashedLineStrokeCollection(new Point(2 * iniP.X - endP.X, 2 * iniP.Y - endP.Y), endP));
                        strokes.Add(GenerateDashedLineStrokeCollection(new Point(2 * iniP.X - endP.X, endP.Y), new Point(endP.X, 2 * iniP.Y - endP.Y)));
                        drawMultiStepShapeSpecialParameter3 = k;
                        drawMultiStepShapeSpecialStrokeCollection = strokes;
                    }
                    else
                    {
                        //Second stroke: draw hyperbola
                        double k = drawMultiStepShapeSpecialParameter3;
                        bool isHyperbolaFocalPointOnXAxis = Math.Abs((endP.Y - iniP.Y) / (endP.X - iniP.X)) < k;
                        if (isHyperbolaFocalPointOnXAxis)
                        { // Focus on x-axis
                            a = Math.Sqrt(Math.Abs((endP.X - iniP.X) * (endP.X - iniP.X) - (endP.Y - iniP.Y) * (endP.Y - iniP.Y) / (k * k)));
                            b = a * k;
                            pointList = new List<Point>();
                            for (double i = a; i <= Math.Abs(endP.X - iniP.X); i += 0.5)
                            {
                                double rY = Math.Sqrt(Math.Abs(k * k * i * i - b * b));
                                pointList.Add(new Point(iniP.X + i, iniP.Y - rY));
                                pointList2.Add(new Point(iniP.X + i, iniP.Y + rY));
                                pointList3.Add(new Point(iniP.X - i, iniP.Y - rY));
                                pointList4.Add(new Point(iniP.X - i, iniP.Y + rY));
                            }
                        }
                        else
                        { // Focus on y-axis
                            a = Math.Sqrt(Math.Abs((endP.Y - iniP.Y) * (endP.Y - iniP.Y) - (endP.X - iniP.X) * (endP.X - iniP.X) * (k * k)));
                            b = a / k;
                            pointList = new List<Point>();
                            for (double i = a; i <= Math.Abs(endP.Y - iniP.Y); i += 0.5)
                            {
                                double rX = Math.Sqrt(Math.Abs(i * i / k / k - b * b));
                                pointList.Add(new Point(iniP.X - rX, iniP.Y + i));
                                pointList2.Add(new Point(iniP.X + rX, iniP.Y + i));
                                pointList3.Add(new Point(iniP.X - rX, iniP.Y - i));
                                pointList4.Add(new Point(iniP.X + rX, iniP.Y - i));
                            }
                        }
                        try
                        {
                            point = new StylusPointCollection(pointList);
                            stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                            strokes.Add(stroke.Clone());
                            point = new StylusPointCollection(pointList2);
                            stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                            strokes.Add(stroke.Clone());
                            point = new StylusPointCollection(pointList3);
                            stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                            strokes.Add(stroke.Clone());
                            point = new StylusPointCollection(pointList4);
                            stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                            strokes.Add(stroke.Clone());
                            if (drawingShapeMode == 25)
                            {
                                //Draw focal points
                                c = Math.Sqrt(a * a + b * b);
                                stylusPoint = isHyperbolaFocalPointOnXAxis ? new StylusPoint(iniP.X + c, iniP.Y, (float)1.0) : new StylusPoint(iniP.X, iniP.Y + c, (float)1.0);
                                point = new StylusPointCollection();
                                point.Add(stylusPoint);
                                stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                                strokes.Add(stroke.Clone());
                                stylusPoint = isHyperbolaFocalPointOnXAxis ? new StylusPoint(iniP.X - c, iniP.Y, (float)1.0) : new StylusPoint(iniP.X, iniP.Y - c, (float)1.0);
                                point = new StylusPointCollection();
                                point.Add(stylusPoint);
                                stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                                strokes.Add(stroke.Clone());
                            }
                        }
                        catch
                        {
                            return;
                        }
                    }
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 20:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    //Parabola y=ax^2
                    if (Math.Abs(iniP.X - endP.X) < 0.01 || Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    a = (iniP.Y - endP.Y) / ((iniP.X - endP.X) * (iniP.X - endP.X));
                    pointList = new List<Point>();
                    pointList2 = new List<Point>();
                    for (double i = 0.0; i <= Math.Abs(endP.X - iniP.X); i += 0.5)
                    {
                        pointList.Add(new Point(iniP.X + i, iniP.Y - a * i * i));
                        pointList2.Add(new Point(iniP.X - i, iniP.Y - a * i * i));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    point = new StylusPointCollection(pointList2);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 21:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    //Parabola y^2=ax
                    if (Math.Abs(iniP.X - endP.X) < 0.01 || Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    a = (iniP.X - endP.X) / ((iniP.Y - endP.Y) * (iniP.Y - endP.Y));
                    pointList = new List<Point>();
                    pointList2 = new List<Point>();
                    for (double i = 0.0; i <= Math.Abs(endP.Y - iniP.Y); i += 0.5)
                    {
                        pointList.Add(new Point(iniP.X - a * i * i, iniP.Y + i));
                        pointList2.Add(new Point(iniP.X - a * i * i, iniP.Y - i));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    point = new StylusPointCollection(pointList2);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 22:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    //Parabola y^2=ax, with focus point
                    if (Math.Abs(iniP.X - endP.X) < 0.01 || Math.Abs(iniP.Y - endP.Y) < 0.01) return;
                    double p = (iniP.Y - endP.Y) * (iniP.Y - endP.Y) / (2 * (iniP.X - endP.X));
                    a = 0.5 / p;
                    pointList = new List<Point>();
                    pointList2 = new List<Point>();
                    for (double i = 0.0; i <= Math.Abs(endP.Y - iniP.Y); i += 0.5)
                    {
                        pointList.Add(new Point(iniP.X - a * i * i, iniP.Y + i));
                        pointList2.Add(new Point(iniP.X - a * i * i, iniP.Y - i));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    point = new StylusPointCollection(pointList2);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    stylusPoint = new StylusPoint(iniP.X - p / 2, iniP.Y, (float)1.0);
                    point = new StylusPointCollection();
                    point.Add(stylusPoint);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 6:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    newIniP = iniP;
                    if (iniP.Y > endP.Y)
                    {
                        newIniP = new Point(iniP.X, endP.Y);
                        endP = new Point(endP.X, iniP.Y);
                    }
                    double topA = Math.Abs(newIniP.X - endP.X);
                    double topB = topA / 2.646;
                    //Top ellipse
                    pointList = GenerateEllipseGeometry(new Point(newIniP.X, newIniP.Y - topB / 2), new Point(endP.X, newIniP.Y + topB / 2));
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    //Bottom ellipse
                    pointList = GenerateEllipseGeometry(new Point(newIniP.X, endP.Y - topB / 2), new Point(endP.X, endP.Y + topB / 2), false, true);
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    strokes.Add(GenerateDashedLineEllipseStrokeCollection(new Point(newIniP.X, endP.Y - topB / 2), new Point(endP.X, endP.Y + topB / 2), true, false));
                    //Left side
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(newIniP.X, newIniP.Y),
                        new System.Windows.Point(newIniP.X, endP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    //Right side
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(endP.X, newIniP.Y),
                        new System.Windows.Point(endP.X, endP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 7:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    if (iniP.Y > endP.Y)
                    {
                        newIniP = new Point(iniP.X, endP.Y);
                        endP = new Point(endP.X, iniP.Y);
                    }
                    double bottomA = Math.Abs(newIniP.X - endP.X);
                    double bottomB = bottomA / 2.646;
                    //Bottom ellipse
                    pointList = GenerateEllipseGeometry(new Point(newIniP.X, endP.Y - bottomB / 2), new Point(endP.X, endP.Y + bottomB / 2), false, true);
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    strokes.Add(GenerateDashedLineEllipseStrokeCollection(new Point(newIniP.X, endP.Y - bottomB / 2), new Point(endP.X, endP.Y + bottomB / 2), true, false));
                    //Left side
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point((newIniP.X + endP.X) / 2, newIniP.Y),
                        new System.Windows.Point(newIniP.X, endP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    //Right side
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point((newIniP.X + endP.X) / 2, newIniP.Y),
                        new System.Windows.Point(endP.X, endP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
                case 9:
                    _currentCommitType = CommitReason.ShapeDrawing;
                    if (isFirstTouchCuboid)
                    {
                        //Draw lines separately to allow erasing individual edges later
                        strokes.Add(GenerateLineStroke(new Point(iniP.X, iniP.Y), new Point(iniP.X, endP.Y)));
                        strokes.Add(GenerateLineStroke(new Point(iniP.X, endP.Y), new Point(endP.X, endP.Y)));
                        strokes.Add(GenerateLineStroke(new Point(endP.X, endP.Y), new Point(endP.X, iniP.Y)));
                        strokes.Add(GenerateLineStroke(new Point(iniP.X, iniP.Y), new Point(endP.X, iniP.Y)));
                        try
                        {
                            inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                        }
                        catch { }
                        lastTempStrokeCollection = strokes;
                        inkCanvas.Strokes.Add(strokes);
                        CuboidFrontRectIniP = iniP;
                        CuboidFrontRectEndP = endP;
                    }
                    else
                    {
                        d = CuboidFrontRectIniP.Y - endP.Y;
                        if (d < 0) d = -d; //Not implementing reverse direction - submit a Pull Request if you want it
                        a = CuboidFrontRectEndP.X - CuboidFrontRectIniP.X; //Front rect width
                        b = CuboidFrontRectEndP.Y - CuboidFrontRectIniP.Y; //Front rect height

                        //Top horizontal
                        Point newLineIniP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectIniP.Y - d);
                        Point newLineEndP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectIniP.Y - d);
                        pointList = new List<System.Windows.Point> { newLineIniP, newLineEndP };
                        point = new StylusPointCollection(pointList);
                        stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                        strokes.Add(stroke.Clone());
                        //Bottom horizontal (dashed)
                        newLineIniP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectEndP.Y - d);
                        newLineEndP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectEndP.Y - d);
                        strokes.Add(GenerateDashedLineStrokeCollection(newLineIniP, newLineEndP));
                        //Diagonal top-left
                        newLineIniP = new Point(CuboidFrontRectIniP.X, CuboidFrontRectIniP.Y);
                        newLineEndP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectIniP.Y - d);
                        pointList = new List<System.Windows.Point> { newLineIniP, newLineEndP };
                        point = new StylusPointCollection(pointList);
                        stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                        strokes.Add(stroke.Clone());
                        //Diagonal top-right
                        newLineIniP = new Point(CuboidFrontRectEndP.X, CuboidFrontRectIniP.Y);
                        newLineEndP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectIniP.Y - d);
                        pointList = new List<System.Windows.Point> { newLineIniP, newLineEndP };
                        point = new StylusPointCollection(pointList);
                        stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                        strokes.Add(stroke.Clone());
                        //Diagonal bottom-left (dashed)
                        newLineIniP = new Point(CuboidFrontRectIniP.X, CuboidFrontRectEndP.Y);
                        newLineEndP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectEndP.Y - d);
                        strokes.Add(GenerateDashedLineStrokeCollection(newLineIniP, newLineEndP));
                        //Diagonal bottom-right
                        newLineIniP = new Point(CuboidFrontRectEndP.X, CuboidFrontRectEndP.Y);
                        newLineEndP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectEndP.Y - d);
                        pointList = new List<System.Windows.Point> { newLineIniP, newLineEndP };
                        point = new StylusPointCollection(pointList);
                        stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                        strokes.Add(stroke.Clone());
                        //Vertical left (dashed)
                        newLineIniP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectIniP.Y - d);
                        newLineEndP = new Point(CuboidFrontRectIniP.X + d, CuboidFrontRectEndP.Y - d);
                        strokes.Add(GenerateDashedLineStrokeCollection(newLineIniP, newLineEndP));
                        //Vertical right
                        newLineIniP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectIniP.Y - d);
                        newLineEndP = new Point(CuboidFrontRectEndP.X + d, CuboidFrontRectEndP.Y - d);
                        pointList = new List<System.Windows.Point> { newLineIniP, newLineEndP };
                        point = new StylusPointCollection(pointList);
                        stroke = new Stroke(point) { DrawingAttributes = GetShapeDrawingAttributes() };
                        strokes.Add(stroke.Clone());

                        try
                        {
                            inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                        }
                        catch { }
                        lastTempStrokeCollection = strokes;
                        inkCanvas.Strokes.Add(strokes);
                    }
                    break;
                case 26: // Triangle (isosceles) — top-center to bottom-left to bottom-right
                    _currentCommitType = CommitReason.ShapeDrawing;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point((iniP.X + endP.X) / 2, iniP.Y),
                        new System.Windows.Point(iniP.X, endP.Y),
                        new System.Windows.Point(endP.X, endP.Y),
                        new System.Windows.Point((iniP.X + endP.X) / 2, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 27: // Right Triangle — right angle at bottom-left
                    _currentCommitType = CommitReason.ShapeDrawing;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(iniP.X, iniP.Y),
                        new System.Windows.Point(iniP.X, endP.Y),
                        new System.Windows.Point(endP.X, endP.Y),
                        new System.Windows.Point(iniP.X, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 28: // Equilateral Triangle
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double sideLen = Math.Abs(endP.X - iniP.X);
                    double eqHeight = sideLen * Math.Sqrt(3) / 2;
                    double centerX28 = (iniP.X + endP.X) / 2;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(centerX28, iniP.Y),
                        new System.Windows.Point(centerX28 - sideLen / 2, iniP.Y + eqHeight),
                        new System.Windows.Point(centerX28 + sideLen / 2, iniP.Y + eqHeight),
                        new System.Windows.Point(centerX28, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 29: // Rhombus (Diamond)
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double midX29 = (iniP.X + endP.X) / 2;
                    double midY29 = (iniP.Y + endP.Y) / 2;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(midX29, iniP.Y),
                        new System.Windows.Point(endP.X, midY29),
                        new System.Windows.Point(midX29, endP.Y),
                        new System.Windows.Point(iniP.X, midY29),
                        new System.Windows.Point(midX29, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 30: // Trapezoid
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double topWidth30 = Math.Abs(endP.X - iniP.X) * 0.6;
                    double centerX30 = (iniP.X + endP.X) / 2;
                    pointList = new List<System.Windows.Point>{
                        new System.Windows.Point(centerX30 - topWidth30 / 2, iniP.Y),
                        new System.Windows.Point(centerX30 + topWidth30 / 2, iniP.Y),
                        new System.Windows.Point(endP.X, endP.Y),
                        new System.Windows.Point(iniP.X, endP.Y),
                        new System.Windows.Point(centerX30 - topWidth30 / 2, iniP.Y)
                    };
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 31: // Regular Pentagon
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double cx31 = (iniP.X + endP.X) / 2;
                    double cy31 = (iniP.Y + endP.Y) / 2;
                    double radius31 = Math.Min(Math.Abs(endP.X - iniP.X), Math.Abs(endP.Y - iniP.Y)) / 2;
                    pointList = new List<System.Windows.Point>();
                    for (int i = 0; i <= 5; i++)
                    {
                        double angle31 = (i % 5) * 2 * Math.PI / 5 - Math.PI / 2;
                        pointList.Add(new System.Windows.Point(cx31 + radius31 * Math.Cos(angle31), cy31 + radius31 * Math.Sin(angle31)));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 32: // Regular Hexagon
                    _currentCommitType = CommitReason.ShapeDrawing;
                    double cx32 = (iniP.X + endP.X) / 2;
                    double cy32 = (iniP.Y + endP.Y) / 2;
                    double radius32 = Math.Min(Math.Abs(endP.X - iniP.X), Math.Abs(endP.Y - iniP.Y)) / 2;
                    pointList = new List<System.Windows.Point>();
                    for (int i = 0; i <= 6; i++)
                    {
                        double angle32 = (i % 6) * 2 * Math.PI / 6 - Math.PI / 6;
                        pointList.Add(new System.Windows.Point(cx32 + radius32 * Math.Cos(angle32), cy32 + radius32 * Math.Sin(angle32)));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStroke);
                    }
                    catch { }
                    lastTempStroke = stroke;
                    inkCanvas.Strokes.Add(stroke);
                    break;
                case 33: // Angle (two rays from a common vertex with arc)
                    _currentCommitType = CommitReason.ShapeDrawing;
                    // Draw two rays from iniP
                    double angleArmLen = GetDistance(iniP, endP);
                    double angleBetween = Math.PI / 4; // 45 degree angle
                    double baseAngle33 = Math.Atan2(endP.Y - iniP.Y, endP.X - iniP.X);
                    Point arm1End = new Point(iniP.X + angleArmLen * Math.Cos(baseAngle33), iniP.Y + angleArmLen * Math.Sin(baseAngle33));
                    Point arm2End = new Point(iniP.X + angleArmLen * Math.Cos(baseAngle33 - angleBetween), iniP.Y + angleArmLen * Math.Sin(baseAngle33 - angleBetween));
                    // First ray
                    strokes.Add(GenerateLineStroke(iniP, arm1End));
                    // Second ray
                    strokes.Add(GenerateLineStroke(iniP, arm2End));
                    // Draw arc to indicate the angle
                    double arcRadius = angleArmLen * 0.25;
                    List<System.Windows.Point> arcPoints = new List<System.Windows.Point>();
                    int arcSegments = 20;
                    for (int i = 0; i <= arcSegments; i++)
                    {
                        double t = (double)i / arcSegments;
                        double currentAngle = baseAngle33 - angleBetween + t * angleBetween;
                        arcPoints.Add(new System.Windows.Point(iniP.X + arcRadius * Math.Cos(currentAngle), iniP.Y + arcRadius * Math.Sin(currentAngle)));
                    }
                    point = new StylusPointCollection(arcPoints);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                    try
                    {
                        inkCanvas.Strokes.Remove(lastTempStrokeCollection);
                    }
                    catch { }
                    lastTempStrokeCollection = strokes;
                    inkCanvas.Strokes.Add(strokes);
                    break;
            }
        }

        bool isFirstTouchCuboid = true;
        Point CuboidFrontRectIniP = new Point();
        Point CuboidFrontRectEndP = new Point();

        private void Main_Grid_TouchUp(object sender, TouchEventArgs e)
        {
            lastTouchActivityTime = DateTime.Now;
            inkCanvas_MouseUp(sender, null);
            if (dec.Count == 0)
            {
                isWaitUntilNextTouchDown = false;
            }
        }
        Stroke lastTempStroke = null;
        StrokeCollection lastTempStrokeCollection = new StrokeCollection();
        bool isWaitUntilNextTouchDown = false;
        private List<System.Windows.Point> GenerateEllipseGeometry(System.Windows.Point st, System.Windows.Point ed, bool isDrawTop = true, bool isDrawBottom = true)
        {
            double a = 0.5 * (ed.X - st.X);
            double b = 0.5 * (ed.Y - st.Y);
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            if (isDrawTop && isDrawBottom)
            {
                for (double r = 0; r <= 2 * Math.PI; r = r + 0.01)
                {
                    pointList.Add(new System.Windows.Point(0.5 * (st.X + ed.X) + a * Math.Cos(r), 0.5 * (st.Y + ed.Y) + b * Math.Sin(r)));
                }
            }
            else
            {
                if (isDrawBottom)
                {
                    for (double r = 0; r <= Math.PI; r = r + 0.01)
                    {
                        pointList.Add(new System.Windows.Point(0.5 * (st.X + ed.X) + a * Math.Cos(r), 0.5 * (st.Y + ed.Y) + b * Math.Sin(r)));
                    }
                }
                if (isDrawTop)
                {
                    for (double r = Math.PI; r <= 2 * Math.PI; r = r + 0.01)
                    {
                        pointList.Add(new System.Windows.Point(0.5 * (st.X + ed.X) + a * Math.Cos(r), 0.5 * (st.Y + ed.Y) + b * Math.Sin(r)));
                    }
                }
            }
            return pointList;
        }

        private StrokeCollection GenerateDashedLineEllipseStrokeCollection(System.Windows.Point st, System.Windows.Point ed, bool isDrawTop = true, bool isDrawBottom = true)
        {
            double a = 0.5 * (ed.X - st.X);
            double b = 0.5 * (ed.Y - st.Y);
            double step = 0.05;
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            StylusPointCollection point;
            Stroke stroke;
            StrokeCollection strokes = new StrokeCollection();
            if (isDrawBottom)
            {
                for (double i = 0.0; i < 1.0; i += step * 1.66)
                {
                    pointList = new List<Point>();
                    for (double r = Math.PI * i; r <= Math.PI * (i + step); r = r + 0.01)
                    {
                        pointList.Add(new System.Windows.Point(0.5 * (st.X + ed.X) + a * Math.Cos(r), 0.5 * (st.Y + ed.Y) + b * Math.Sin(r)));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                }
            }
            if (isDrawTop)
            {
                for (double i = 1.0; i < 2.0; i += step * 1.66)
                {
                    pointList = new List<Point>();
                    for (double r = Math.PI * i; r <= Math.PI * (i + step); r = r + 0.01)
                    {
                        pointList.Add(new System.Windows.Point(0.5 * (st.X + ed.X) + a * Math.Cos(r), 0.5 * (st.Y + ed.Y) + b * Math.Sin(r)));
                    }
                    point = new StylusPointCollection(pointList);
                    stroke = new Stroke(point)
                    {
                        DrawingAttributes = GetShapeDrawingAttributes()
                    };
                    strokes.Add(stroke.Clone());
                }
            }
            return strokes;
        }

        private Stroke GenerateLineStroke(System.Windows.Point st, System.Windows.Point ed)
        {
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            StylusPointCollection point;
            Stroke stroke;
            pointList = new List<System.Windows.Point>{
                new System.Windows.Point(st.X, st.Y),
                new System.Windows.Point(ed.X, ed.Y)
            };
            point = new StylusPointCollection(pointList);
            stroke = new Stroke(point)
            {
                DrawingAttributes = GetShapeDrawingAttributes()
            };
            return stroke;
        }

        private Stroke GenerateArrowLineStroke(System.Windows.Point st, System.Windows.Point ed)
        {
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            StylusPointCollection point;
            Stroke stroke;

            double w = 20, h = 7;
            double theta = Math.Atan2(st.Y - ed.Y, st.X - ed.X);
            double sint = Math.Sin(theta);
            double cost = Math.Cos(theta);

            pointList = new List<Point>
            {
                new Point(st.X, st.Y),
                new Point(ed.X , ed.Y),
                new Point(ed.X + (w * cost - h * sint), ed.Y + (w * sint + h * cost)),
                new Point(ed.X,ed.Y),
                new Point(ed.X + (w * cost + h * sint), ed.Y - (h * cost - w * sint))
            };
            point = new StylusPointCollection(pointList);
            stroke = new Stroke(point)
            {
                DrawingAttributes = GetShapeDrawingAttributes()
            };
            return stroke;
        }

        private StrokeCollection GenerateDashedLineStrokeCollection(System.Windows.Point st, System.Windows.Point ed)
        {
            double step = 5;
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            StylusPointCollection point;
            Stroke stroke;
            StrokeCollection strokes = new StrokeCollection();
            double d = GetDistance(st, ed);
            double sinTheta = (ed.Y - st.Y) / d;
            double cosTheta = (ed.X - st.X) / d;
            for (double i = 0.0; i < d; i += step * 2.76)
            {
                pointList = new List<System.Windows.Point>{
                    new System.Windows.Point(st.X + i * cosTheta, st.Y + i * sinTheta),
                    new System.Windows.Point(st.X + Math.Min(i + step, d) * cosTheta, st.Y + Math.Min(i + step, d) * sinTheta)
                };
                point = new StylusPointCollection(pointList);
                stroke = new Stroke(point)
                {
                    DrawingAttributes = GetShapeDrawingAttributes()
                };
                strokes.Add(stroke.Clone());
            }
            return strokes;
        }

        private StrokeCollection GenerateDotLineStrokeCollection(System.Windows.Point st, System.Windows.Point ed)
        {
            double step = 3;
            List<System.Windows.Point> pointList = new List<System.Windows.Point>();
            StylusPointCollection point;
            Stroke stroke;
            StrokeCollection strokes = new StrokeCollection();
            double d = GetDistance(st, ed);
            double sinTheta = (ed.Y - st.Y) / d;
            double cosTheta = (ed.X - st.X) / d;
            for (double i = 0.0; i < d; i += step * 2.76)
            {
                var stylusPoint = new StylusPoint(st.X + i * cosTheta, st.Y + i * sinTheta, (float)0.8);
                point = new StylusPointCollection();
                point.Add(stylusPoint);
                stroke = new Stroke(point)
                {
                    DrawingAttributes = GetShapeDrawingAttributes()
                };
                strokes.Add(stroke.Clone());
            }
            return strokes;
        }

        bool isMouseDown = false;
        private void inkCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (TryHandleLassoMouseDown(e))
            {
                isMouseDown = false;
                return;
            }

            if (e == null || e.ChangedButton != MouseButton.Left)
            {
                isMouseDown = false;
                return;
            }

            // PreviewStylusDown owns lasso pen input. Ignore its promoted MouseDown
            // instead of accidentally arming shape drawing.
            if (ShouldSuppressPromotedMouseForLasso(e))
            {
                isMouseDown = false;
                e.Handled = true;
                return;
            }

            // This latch is used only by the custom shape engine. Freehand ink, eraser
            // and selection modes must never leave it armed.
            if (drawingShapeMode == 0)
            {
                isMouseDown = false;
                return;
            }

            isMouseDown = e.LeftButton == MouseButtonState.Pressed;
            if (!isMouseDown) return;

            EnsureShapeDrawingEditingMode();
            if (NeedUpdateIniP())
            {
                iniP = e.GetPosition(inkCanvas);
            }
        }

        private void inkCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (TryHandleLassoMouseMove(e))
            {
                isMouseDown = false;
                return;
            }

            if (ShouldSuppressPromotedMouseForLasso(e))
            {
                isMouseDown = false;
                e.Handled = true;
                return;
            }

            if (drawingShapeMode == 0)
            {
                isMouseDown = false;
                return;
            }

            if (!isMouseDown) return;

            // Never draw a shape from pen hover or ordinary cursor movement. The old
            // implementation trusted only isMouseDown; a swallowed StylusUp could leave
            // that flag true forever. Requiring the real left-button/contact state makes
            // the gesture self-healing even if an up/capture event is lost.
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                ResetLegacyShapePointerState(removeTransientShapePreview: true);
                return;
            }

            EnsureShapeDrawingEditingMode();
            MouseTouchMove(e.GetPosition(inkCanvas));
        }

        private void inkCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e != null && TryHandleLassoMouseUp(e))
            {
                isMouseDown = false;
                return;
            }

            if (e != null && ShouldSuppressPromotedMouseForLasso(e))
            {
                isMouseDown = false;
                e.Handled = true;
                return;
            }

            // Main_Grid_TouchUp intentionally calls this method with null. A non-null
            // mouse/stylus MouseUp may finalize a shape only if this handler saw its Down.
            bool hadActiveShapeGesture = e == null || isMouseDown;
            isMouseDown = false;
            if (drawingShapeMode != 0 && !hadActiveShapeGesture)
            {
                ResetLegacyShapePointerState(removeTransientShapePreview: true);
                return;
            }
            if (drawingShapeMode == 5 && lastTempStroke != null && lastTempStroke.StylusPoints != null && lastTempStroke.StylusPoints.Count > 0)
            {
                Circle circle = new Circle(new Point(), 0, lastTempStroke);
                circle.R = GetDistance(circle.Stroke.StylusPoints[0].ToPoint(), circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].ToPoint()) / 2;
                circle.Centroid = new Point((circle.Stroke.StylusPoints[0].X + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].X) / 2,
                                            (circle.Stroke.StylusPoints[0].Y + circle.Stroke.StylusPoints[circle.Stroke.StylusPoints.Count / 2].Y) / 2);
                circles.Add(circle);
            }
            if (drawingShapeMode != 9 && drawingShapeMode != 0 && drawingShapeMode != 24 && drawingShapeMode != 25)
            {
                // After shape is drawn, auto-select it so user can drag/move/resize
                StrokeCollection drawnStrokes = null;
                if (lastTempStrokeCollection != null && lastTempStrokeCollection.Count > 0)
                {
                    drawnStrokes = lastTempStrokeCollection;
                }
                else if (lastTempStroke != null)
                {
                    drawnStrokes = new StrokeCollection() { lastTempStroke };
                }
                if (drawnStrokes != null)
                {
                    // Commit the shape to history first
                    _currentCommitType = CommitReason.UserInput;
                    timeMachine.CommitStrokeUserInputHistory(drawnStrokes);

                    SelectShapeStrokes(drawnStrokes);
                }
                else
                {
                    if (isLongPressSelected) { }
                    else { BtnPen_Click(null, null); }
                }
            }
            if (drawingShapeMode == 9)
            {
                if (isFirstTouchCuboid)
                {
                    if (CuboidStrokeCollection == null) CuboidStrokeCollection = new StrokeCollection();
                    isFirstTouchCuboid = false;
                    Point newIniP = new Point(Math.Min(CuboidFrontRectIniP.X, CuboidFrontRectEndP.X), Math.Min(CuboidFrontRectIniP.Y, CuboidFrontRectEndP.Y));
                    Point newEndP = new Point(Math.Max(CuboidFrontRectIniP.X, CuboidFrontRectEndP.X), Math.Max(CuboidFrontRectIniP.Y, CuboidFrontRectEndP.Y));
                    CuboidFrontRectIniP = newIniP;
                    CuboidFrontRectEndP = newEndP;
                    if (lastTempStrokeCollection != null) CuboidStrokeCollection.Add(lastTempStrokeCollection);
                }
                else
                {
                    // Cuboid complete — auto-select it for drag/move/resize
                    if (_currentCommitType == CommitReason.ShapeDrawing)
                    {
                        if (CuboidStrokeCollection == null) CuboidStrokeCollection = new StrokeCollection();
                        if (lastTempStrokeCollection != null) CuboidStrokeCollection.Add(lastTempStrokeCollection);
                        _currentCommitType = CommitReason.UserInput;
                        timeMachine.CommitStrokeUserInputHistory(CuboidStrokeCollection);

                        SelectShapeStrokes(CuboidStrokeCollection);
                        CuboidStrokeCollection = null;
                    }
                }
            }
            if (drawingShapeMode == 24 || drawingShapeMode == 25)
            {
                if (drawMultiStepShapeCurrentStep == 0)
                {
                    drawMultiStepShapeCurrentStep = 1;
                }
                else
                {
                    drawMultiStepShapeCurrentStep = 0;
                    if (drawMultiStepShapeSpecialStrokeCollection != null)
                    {
                        bool opFlag = false;
                        switch (Settings.Canvas.HyperbolaAsymptoteOption)
                        {
                            case OptionalOperation.Yes:
                                opFlag = true;
                                break;
                            case OptionalOperation.No:
                                opFlag = false;
                                break;
                            case OptionalOperation.Ask:
                                opFlag = MessageBox.Show("Remove asymptotes?", "Ink Canvas", MessageBoxButton.YesNo) != MessageBoxResult.Yes;
                                break;
                        };
                        if (!opFlag)
                        {
                            inkCanvas.Strokes.Remove(drawMultiStepShapeSpecialStrokeCollection);
                        }
                    }
                    // Hyperbola complete — auto-select it for drag/move/resize
                    drawMultiStepShapeCurrentStep = 0;
                    SelectShapeStrokes(lastTempStrokeCollection);
                }
            }
            isMouseDown = false;
            if (ReplacedStroke != null || AddedStroke != null)
            {
                timeMachine.CommitStrokeEraseHistory(ReplacedStroke, AddedStroke);
                AddedStroke = null;
                ReplacedStroke = null;
            }
            if (_currentCommitType == CommitReason.ShapeDrawing && drawingShapeMode != 9)
            {
                _currentCommitType = CommitReason.UserInput;
                StrokeCollection collection = null;
                if (lastTempStrokeCollection != null && lastTempStrokeCollection.Count > 0)
                {
                    collection = lastTempStrokeCollection;
                }
                else if (lastTempStroke != null)
                {
                    collection = new StrokeCollection() { lastTempStroke };
                }
                if (collection != null)
                {
                    timeMachine.CommitStrokeUserInputHistory(collection);
                }
            }
            lastTempStroke = null;
            lastTempStrokeCollection = null;
            if (StrokeManipulationHistory?.Count > 0)
            {
                timeMachine.CommitStrokeManipulationHistory(StrokeManipulationHistory);
                foreach (var item in StrokeManipulationHistory)
                {
                    StrokeInitialHistory[item.Key] = item.Value.Item2;
                }
                StrokeManipulationHistory = null;
            }
            if (DrawingAttributesHistory.Count > 0)
            {
                timeMachine.CommitStrokeDrawingAttributesHistory(DrawingAttributesHistory);
                DrawingAttributesHistory = new Dictionary<Stroke, Tuple<DrawingAttributes, DrawingAttributes>>();
                foreach (var item in DrawingAttributesHistoryFlag)
                {
                    item.Value.Clear();
                }
            }
        }

        private bool NeedUpdateIniP()
        {
            if (drawingShapeMode == 24 || drawingShapeMode == 25)
            {
                if (drawMultiStepShapeCurrentStep == 1) return false;
            }
            return true;
        }

        #endregion Shape Drawing

        #region Whiteboard Controls

        StrokeCollection[] strokeCollections = new StrokeCollection[101];
        bool[] whiteboadLastModeIsRedo = new bool[101];
        StrokeCollection lastTouchDownStrokeCollection = new StrokeCollection();

        int CurrentWhiteboardIndex = 1;
        int WhiteboardTotalCount = 1;
        TimeMachineHistory[][] TimeMachineHistories = new TimeMachineHistory[101][]; //Max 99 pages, 0 stores non-whiteboard ink for restoration

        private void SaveStrokes(bool isBackupMain = false)
        {
            CancelEraserLassoGesture();
            if (isBackupMain)
            {
                var timeMachineHistory = timeMachine.ExportTimeMachineHistory();
                TimeMachineHistories[0] = timeMachineHistory;
                timeMachine.ClearStrokeHistory();

            }
            else
            {
                var timeMachineHistory = timeMachine.ExportTimeMachineHistory();
                TimeMachineHistories[CurrentWhiteboardIndex] = timeMachineHistory;
                timeMachine.ClearStrokeHistory();
            }
        }

        private void ClearStrokes(bool isErasedByCode)
        {

            _currentCommitType = CommitReason.ClearingCanvas;
            if (isErasedByCode) _currentCommitType = CommitReason.CodeInput;
            inkCanvas.Strokes.Clear();
            _currentCommitType = CommitReason.UserInput;
        }

        private void RestoreStrokes(bool isBackupMain = false)
        {
            try
            {
                if (TimeMachineHistories[CurrentWhiteboardIndex] == null) return; //Prevent not being centered after whiteboard opens
                if (isBackupMain)
                {
                    timeMachine.ImportTimeMachineHistory(TimeMachineHistories[0]);
                    foreach (var item in TimeMachineHistories[0])
                    {
                        ApplyHistoryToCanvas(item);
                    }
                }
                else
                {
                    timeMachine.ImportTimeMachineHistory(TimeMachineHistories[CurrentWhiteboardIndex]);
                    foreach (var item in TimeMachineHistories[CurrentWhiteboardIndex])
                    {
                        ApplyHistoryToCanvas(item);
                    }
                }
            }
            catch { }
        }

        private void BtnWhiteBoardSwitchPrevious_Click(object sender, EventArgs e)
        {
            if (CurrentWhiteboardIndex <= 1) return;

            SaveStrokes();

            ClearStrokes(true);
            CurrentWhiteboardIndex--;

            RestoreStrokes();

            UpdateIndexInfoDisplay();
        }

        private void BtnWhiteBoardSwitchNext_Click(object sender, EventArgs e)
        {
            if (Settings.Automation.IsAutoSaveStrokesAtClear && inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber)
            {
                SaveScreenShot(true);
                if (Settings.Automation.IsAutoSaveStrokesAtScreenshot) SaveInkCanvasStrokes(false);
            }
            if (CurrentWhiteboardIndex >= WhiteboardTotalCount)
            {
                BtnWhiteBoardAdd_Click(sender, e);
                return;
            }
            SaveStrokes();


            ClearStrokes(true);
            CurrentWhiteboardIndex++;

            RestoreStrokes();

            UpdateIndexInfoDisplay();
        }

        private void BtnWhiteBoardAdd_Click(object sender, EventArgs e)
        {
            if (WhiteboardTotalCount >= 99) return;
            if (Settings.Automation.IsAutoSaveStrokesAtClear && inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber)
            {
                SaveScreenShot(true);
                if (Settings.Automation.IsAutoSaveStrokesAtScreenshot) SaveInkCanvasStrokes(false);
            }
            SaveStrokes();
            ClearStrokes(true);

            WhiteboardTotalCount++;
            CurrentWhiteboardIndex++;

            if (CurrentWhiteboardIndex != WhiteboardTotalCount)
            {
                for (int i = WhiteboardTotalCount; i > CurrentWhiteboardIndex; i--)
                {
                    TimeMachineHistories[i] = TimeMachineHistories[i - 1];
                }
            }

            UpdateIndexInfoDisplay();

            if (WhiteboardTotalCount >= 99) BtnWhiteBoardAdd.IsEnabled = false;
        }

        private void BtnWhiteBoardDelete_Click(object sender, RoutedEventArgs e)
        {
            ClearStrokes(true);

            if (CurrentWhiteboardIndex != WhiteboardTotalCount)
            {
                for (int i = CurrentWhiteboardIndex; i <= WhiteboardTotalCount; i++)
                {
                    TimeMachineHistories[i] = TimeMachineHistories[i + 1];
                }
            }
            else
            {
                CurrentWhiteboardIndex--;
            }

            WhiteboardTotalCount--;

            RestoreStrokes();

            UpdateIndexInfoDisplay();

            if (WhiteboardTotalCount < 99) BtnWhiteBoardAdd.IsEnabled = true;
        }

        private void UpdateIndexInfoDisplay()
        {
            TextBlockWhiteBoardIndexInfo.Text = string.Format("{0} / {1}", CurrentWhiteboardIndex, WhiteboardTotalCount);

            if (CurrentWhiteboardIndex == 1)
            {
                BtnWhiteBoardSwitchPrevious.IsEnabled = false;
            }
            else
            {
                BtnWhiteBoardSwitchPrevious.IsEnabled = true;
            }

            if (CurrentWhiteboardIndex == WhiteboardTotalCount)
            {
                BtnWhiteBoardSwitchNext.IsEnabled = false;
            }
            else
            {
                BtnWhiteBoardSwitchNext.IsEnabled = true;
            }

            if (WhiteboardTotalCount == 1)
            {
                BtnWhiteBoardDelete.IsEnabled = false;
            }
            else
            {
                BtnWhiteBoardDelete.IsEnabled = true;
            }
        }

        private void SetColors()
        {
            // Once the user has recoloured toolbar swatches, keep their choices
            // instead of resetting to the built-in light/dark palette.
            if (hasCustomToolbarColors) return;

            if (currentMode != 0 && !Settings.Canvas.UsingWhiteboard)
            {
                if (File.Exists(App.RootPath + "Colors\\Light.ini"))
                {
                    try
                    {
                        string[] lightColors = File.ReadAllLines(App.RootPath + "Colors\\Light.ini");
                        BtnColorRed.Background = new SolidColorBrush(StringToColor(lightColors[0]));
                        BtnColorGreen.Background = new SolidColorBrush(StringToColor(lightColors[1]));
                        BtnColorBlue.Background = new SolidColorBrush(StringToColor(lightColors[2]));
                        BtnColorYellow.Background = new SolidColorBrush(StringToColor(lightColors[3]));
                    }
                    catch (Exception) { ShowNotification("Error reading light pen color configuration"); }
                }
                else
                {
                    BtnColorRed.Background = new SolidColorBrush(StringToColor("#FFFF3333"));
                    BtnColorGreen.Background = new SolidColorBrush(StringToColor("#FF1ED760"));
                    BtnColorBlue.Background = new SolidColorBrush(StringToColor("#FF239AD6"));
                    BtnColorYellow.Background = new SolidColorBrush(StringToColor("#FFFFC000"));
                }
            }
            else
            {
                if (File.Exists(App.RootPath + "Colors\\Dark.ini"))
                {
                    try
                    {
                        string[] darkColors = File.ReadAllLines(App.RootPath + "Colors\\Dark.ini");
                        BtnColorRed.Background = new SolidColorBrush(StringToColor(darkColors[0]));
                        BtnColorGreen.Background = new SolidColorBrush(StringToColor(darkColors[1]));
                        BtnColorBlue.Background = new SolidColorBrush(StringToColor(darkColors[2]));
                        BtnColorYellow.Background = new SolidColorBrush(StringToColor(darkColors[3]));
                    }
                    catch (Exception) { ShowNotification("Error reading dark pen color configuration"); }
                }
                else
                {
                    BtnColorRed.Background = new SolidColorBrush(Colors.Red);
                    BtnColorGreen.Background = new SolidColorBrush(StringToColor("#FF169141"));
                    BtnColorBlue.Background = new SolidColorBrush(StringToColor("#FF239AD6"));
                    BtnColorYellow.Background = new SolidColorBrush(StringToColor("#FFF38B00"));
                }
            }
        }

        #endregion Whiteboard Controls

        #region Simulate Pen Pressure & Ink To Shape

        StrokeCollection newStrokes = new StrokeCollection();
        List<Circle> circles = new List<Circle>();

        //All code in this function is copyrighted by WXRIW. Contact wxriw@outlook.com before using in other projects.
        private void inkCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            try
            {
                inkCanvas.Opacity = 1;

                // Shape tools draw through MouseTouchMove; reject any stray freehand ink.
                if (drawingShapeMode != 0)
                {
                    try { inkCanvas.Strokes.Remove(e.Stroke); } catch { }
                    return;
                }

                // Premium pens paint themselves, so the stroke is swapped for an effect stroke
                // and shape recognition / pressure simulation are skipped for it.
                if (TryApplyEffectPenToStroke(e.Stroke)) return;

                if (Settings.InkToShape.IsInkToShapeEnabled && InkRecognizeHelper.IsAvailable)
                {
                    void InkToShapeProcess()
                    {
                        try
                        {
                            newStrokes.Add(e.Stroke);
                            if (newStrokes.Count > 4) newStrokes.RemoveAt(0);
                            for (int i = 0; i < newStrokes.Count; i++)
                            {
                                if (!inkCanvas.Strokes.Contains(newStrokes[i])) newStrokes.RemoveAt(i--);
                            }
                            for (int i = 0; i < circles.Count; i++)
                            {
                                if (!inkCanvas.Strokes.Contains(circles[i].Stroke)) circles.RemoveAt(i);
                            }
                            var strokeReco = new StrokeCollection();
                            var result = InkRecognizeHelper.RecognizeShape(newStrokes);
                            for (int i = newStrokes.Count - 1; i >= 0; i--)
                            {
                                strokeReco.Add(newStrokes[i]);
                                var newResult = InkRecognizeHelper.RecognizeShape(strokeReco);
                                if (newResult.InkDrawingNode.GetShapeName() == "Circle" || newResult.InkDrawingNode.GetShapeName() == "Ellipse")
                                {
                                    result = newResult;
                                    break;
                                }
                                //Label.Visibility = Visibility.Visible;
                                Label.Content = circles.Count.ToString() + "\n" + newResult.InkDrawingNode.GetShapeName();
                            }
                            if (result.InkDrawingNode.GetShapeName() == "Circle")
                            {
                                var shape = result.InkDrawingNode.GetShape();
                                if (shape.Width > 75)
                                {
                                    foreach (Circle circle in circles)
                                    {
                                        //Check if drawing concentric circles
                                        if (Math.Abs(result.Centroid.X - circle.Centroid.X) / shape.Width < 0.12 &&
                                            Math.Abs(result.Centroid.Y - circle.Centroid.Y) / shape.Width < 0.12)
                                        {
                                            result.Centroid = circle.Centroid;
                                            break;
                                        }
                                        else
                                        {
                                            double d = (result.Centroid.X - circle.Centroid.X) * (result.Centroid.X - circle.Centroid.X) +
                                               (result.Centroid.Y - circle.Centroid.Y) * (result.Centroid.Y - circle.Centroid.Y);
                                            d = Math.Sqrt(d);
                                            //Check if drawing externally tangent circle
                                            double x = shape.Width / 2.0 + circle.R - d;
                                            if (Math.Abs(x) / shape.Width < 0.1)
                                            {
                                                double sinTheta = (result.Centroid.Y - circle.Centroid.Y) / d;
                                                double cosTheta = (result.Centroid.X - circle.Centroid.X) / d;
                                                double newX = result.Centroid.X + x * cosTheta;
                                                double newY = result.Centroid.Y + x * sinTheta;
                                                result.Centroid = new Point(newX, newY);
                                            }
                                            //Check if drawing externally tangent circle
                                            x = Math.Abs(circle.R - shape.Width / 2.0) - d;
                                            if (Math.Abs(x) / shape.Width < 0.1)
                                            {
                                                double sinTheta = (result.Centroid.Y - circle.Centroid.Y) / d;
                                                double cosTheta = (result.Centroid.X - circle.Centroid.X) / d;
                                                double newX = result.Centroid.X + x * cosTheta;
                                                double newY = result.Centroid.Y + x * sinTheta;
                                                result.Centroid = new Point(newX, newY);
                                            }
                                        }
                                    }

                                    Point iniP = new Point(result.Centroid.X - shape.Width / 2, result.Centroid.Y - shape.Height / 2);
                                    Point endP = new Point(result.Centroid.X + shape.Width / 2, result.Centroid.Y + shape.Height / 2);
                                    var pointList = GenerateEllipseGeometry(iniP, endP);
                                    var point = new StylusPointCollection(pointList);
                                    var stroke = new Stroke(point)
                                    {
                                        DrawingAttributes = GetShapeDrawingAttributes()
                                    };
                                    circles.Add(new Circle(result.Centroid, shape.Width / 2.0, stroke));
                                    SetNewBackupOfStroke();
                                    _currentCommitType = CommitReason.ShapeRecognition;
                                    inkCanvas.Strokes.Remove(result.InkDrawingNode.Strokes);
                                    inkCanvas.Strokes.Add(stroke);
                                    _currentCommitType = CommitReason.UserInput;
                                    newStrokes = new StrokeCollection();
                                }
                            }
                            else if (result.InkDrawingNode.GetShapeName().Contains("Ellipse"))
                            {
                                var shape = result.InkDrawingNode.GetShape();
                                //var shape1 = result.InkDrawingNode.GetShape();
                                //shape1.Fill = Brushes.Gray;
                                //Canvas.Children.Add(shape1);
                                var p = result.InkDrawingNode.HotPoints;
                                double a = GetDistance(p[0], p[2]) / 2; //Semi-major axis
                                double b = GetDistance(p[1], p[3]) / 2; //Semi-minor axis
                                if (a < b)
                                {
                                    double t = a;
                                    a = b;
                                    b = t;
                                }

                                result.Centroid = new Point((p[0].X + p[2].X) / 2, (p[0].Y + p[2].Y) / 2);
                                bool needRotation = true;

                                if (shape.Width > 75 || shape.Height > 75 && p.Count == 4)
                                {
                                    Point iniP = new Point(result.Centroid.X - shape.Width / 2, result.Centroid.Y - shape.Height / 2);
                                    Point endP = new Point(result.Centroid.X + shape.Width / 2, result.Centroid.Y + shape.Height / 2);

                                    foreach (Circle circle in circles)
                                    {
                                        //Check if drawing concentric ellipses
                                        if (Math.Abs(result.Centroid.X - circle.Centroid.X) / a < 0.2 &&
                                            Math.Abs(result.Centroid.Y - circle.Centroid.Y) / a < 0.2)
                                        {
                                            result.Centroid = circle.Centroid;
                                            iniP = new Point(result.Centroid.X - shape.Width / 2, result.Centroid.Y - shape.Height / 2);
                                            endP = new Point(result.Centroid.X + shape.Width / 2, result.Centroid.Y + shape.Height / 2);

                                            //Then check if tangent to circle
                                            if (Math.Abs(a - circle.R) / a < 0.2)
                                            {
                                                if (shape.Width >= shape.Height)
                                                {
                                                    iniP.X = result.Centroid.X - circle.R;
                                                    endP.X = result.Centroid.X + circle.R;
                                                    iniP.Y = result.Centroid.Y - b;
                                                    endP.Y = result.Centroid.Y + b;
                                                }
                                                else
                                                {
                                                    iniP.Y = result.Centroid.Y - circle.R;
                                                    endP.Y = result.Centroid.Y + circle.R;
                                                    iniP.X = result.Centroid.X - a;
                                                    endP.X = result.Centroid.X + a;
                                                }
                                            }
                                            break;
                                        }
                                        else if (Math.Abs(result.Centroid.X - circle.Centroid.X) / a < 0.2)
                                        {
                                            double sinTheta = Math.Abs(circle.Centroid.Y - result.Centroid.Y) / circle.R;
                                            double cosTheta = Math.Sqrt(1 - sinTheta * sinTheta);
                                            double newA = circle.R * cosTheta;
                                            if (circle.R * sinTheta / circle.R < 0.9 && a / b > 2 && Math.Abs(newA - a) / newA < 0.3)
                                            {
                                                iniP.X = circle.Centroid.X - newA;
                                                endP.X = circle.Centroid.X + newA;
                                                iniP.Y = result.Centroid.Y - newA / 5;
                                                endP.Y = result.Centroid.Y + newA / 5;

                                                double topB = endP.Y - iniP.Y;

                                                SetNewBackupOfStroke();
                                                _currentCommitType = CommitReason.ShapeRecognition;
                                                inkCanvas.Strokes.Remove(result.InkDrawingNode.Strokes);
                                                newStrokes = new StrokeCollection();

                                                var _pointList = GenerateEllipseGeometry(iniP, endP, false, true);
                                                var _point = new StylusPointCollection(_pointList);
                                                var _stroke = new Stroke(_point)
                                                {
                                                    DrawingAttributes = GetShapeDrawingAttributes()
                                                };
                                                var _dashedLineStroke = GenerateDashedLineEllipseStrokeCollection(iniP, endP, true, false);
                                                StrokeCollection strokes = new StrokeCollection()
                                                {
                                                    _stroke,
                                                    _dashedLineStroke
                                                };
                                                inkCanvas.Strokes.Add(strokes);
                                                _currentCommitType = CommitReason.UserInput;
                                                return;
                                            }
                                        }
                                        else if (Math.Abs(result.Centroid.Y - circle.Centroid.Y) / a < 0.2)
                                        {
                                            double cosTheta = Math.Abs(circle.Centroid.X - result.Centroid.X) / circle.R;
                                            double sinTheta = Math.Sqrt(1 - cosTheta * cosTheta);
                                            double newA = circle.R * sinTheta;
                                            if (circle.R * sinTheta / circle.R < 0.9 && a / b > 2 && Math.Abs(newA - a) / newA < 0.3)
                                            {
                                                iniP.X = result.Centroid.X - newA / 5;
                                                endP.X = result.Centroid.X + newA / 5;
                                                iniP.Y = circle.Centroid.Y - newA;
                                                endP.Y = circle.Centroid.Y + newA;
                                                needRotation = false;
                                            }
                                        }
                                    }

                                    //Correct vertical and horizontal alignment
                                    var newPoints = FixPointsDirection(p[0], p[2]);
                                    p[0] = newPoints[0];
                                    p[2] = newPoints[1];
                                    newPoints = FixPointsDirection(p[1], p[3]);
                                    p[1] = newPoints[0];
                                    p[3] = newPoints[1];

                                    var pointList = GenerateEllipseGeometry(iniP, endP);
                                    var point = new StylusPointCollection(pointList);
                                    var stroke = new Stroke(point)
                                    {
                                        DrawingAttributes = GetShapeDrawingAttributes()
                                    };

                                    // "Straighten to 0" keeps the ellipse axis aligned.
                                    if (Settings.InkToShape.IsUprightRecognizedShape) needRotation = false;

                                    if (needRotation)
                                    {
                                        Matrix m = new Matrix();
                                        FrameworkElement fe = e.Source as FrameworkElement;
                                        double tanTheta = (p[2].Y - p[0].Y) / (p[2].X - p[0].X);
                                        double theta = Math.Atan(tanTheta);
                                        m.RotateAt(theta * 180.0 / Math.PI, result.Centroid.X, result.Centroid.Y);
                                        stroke.Transform(m, false);
                                    }

                                    SetNewBackupOfStroke();
                                    _currentCommitType = CommitReason.ShapeRecognition;
                                    inkCanvas.Strokes.Remove(result.InkDrawingNode.Strokes);
                                    inkCanvas.Strokes.Add(stroke);
                                    _currentCommitType = CommitReason.UserInput;
                                    GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                                    newStrokes = new StrokeCollection();
                                }
                            }
                            else if (result.InkDrawingNode.GetShapeName().Contains("Triangle"))
                            {
                                var shape = result.InkDrawingNode.GetShape();
                                var p = result.InkDrawingNode.HotPoints;
                                if ((Math.Max(Math.Max(p[0].X, p[1].X), p[2].X) - Math.Min(Math.Min(p[0].X, p[1].X), p[2].X) >= 100 ||
                                    Math.Max(Math.Max(p[0].Y, p[1].Y), p[2].Y) - Math.Min(Math.Min(p[0].Y, p[1].Y), p[2].Y) >= 100) && result.InkDrawingNode.HotPoints.Count == 3)
                                {
                                    //Correct vertical and horizontal alignment
                                    var newPoints = FixPointsDirection(p[0], p[1]);
                                    p[0] = newPoints[0];
                                    p[1] = newPoints[1];
                                    newPoints = FixPointsDirection(p[0], p[2]);
                                    p[0] = newPoints[0];
                                    p[2] = newPoints[1];
                                    newPoints = FixPointsDirection(p[1], p[2]);
                                    p[1] = newPoints[0];
                                    p[2] = newPoints[1];

                                    var pointList = p.ToList();
                                    //pointList.Add(p[0]);
                                    if (Settings.InkToShape.IsUprightRecognizedShape)
                                    {
                                        pointList = GeometricInkRecognizer.AlignFlattestEdgeToHorizontal(pointList);
                                    }
                                    var point = new StylusPointCollection(pointList);
                                    var stroke = new Stroke(GenerateFakePressureTriangle(point))
                                    {
                                        DrawingAttributes = GetShapeDrawingAttributes()
                                    };
                                    SetNewBackupOfStroke();
                                    _currentCommitType = CommitReason.ShapeRecognition;
                                    inkCanvas.Strokes.Remove(result.InkDrawingNode.Strokes);
                                    inkCanvas.Strokes.Add(stroke);
                                    _currentCommitType = CommitReason.UserInput;
                                    GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                                    newStrokes = new StrokeCollection();
                                }
                            }
                            else if (result.InkDrawingNode.GetShapeName().Contains("Rectangle") ||
                                     result.InkDrawingNode.GetShapeName().Contains("Diamond") ||
                                     result.InkDrawingNode.GetShapeName().Contains("Parallelogram") ||
                                     result.InkDrawingNode.GetShapeName().Contains("Square"))
                            {
                                var shape = result.InkDrawingNode.GetShape();
                                var p = result.InkDrawingNode.HotPoints;
                                if ((Math.Max(Math.Max(Math.Max(p[0].X, p[1].X), p[2].X), p[3].X) - Math.Min(Math.Min(Math.Min(p[0].X, p[1].X), p[2].X), p[3].X) >= 100 ||
                                    Math.Max(Math.Max(Math.Max(p[0].Y, p[1].Y), p[2].Y), p[3].Y) - Math.Min(Math.Min(Math.Min(p[0].Y, p[1].Y), p[2].Y), p[3].Y) >= 100) && result.InkDrawingNode.HotPoints.Count == 4)
                                {
                                    //Correct vertical and horizontal alignment
                                    var newPoints = FixPointsDirection(p[0], p[1]);
                                    p[0] = newPoints[0];
                                    p[1] = newPoints[1];
                                    newPoints = FixPointsDirection(p[1], p[2]);
                                    p[1] = newPoints[0];
                                    p[2] = newPoints[1];
                                    newPoints = FixPointsDirection(p[2], p[3]);
                                    p[2] = newPoints[0];
                                    p[3] = newPoints[1];
                                    newPoints = FixPointsDirection(p[3], p[0]);
                                    p[3] = newPoints[0];
                                    p[0] = newPoints[1];

                                    var pointList = p.ToList();
                                    if (Settings.InkToShape.IsUprightRecognizedShape)
                                    {
                                        string shapeName = result.InkDrawingNode.GetShapeName();
                                        if (shapeName.Contains("Rectangle") || shapeName.Contains("Square"))
                                        {
                                            // A real rectangle: rebuild it perfectly axis aligned.
                                            pointList = GeometricInkRecognizer.MakeAxisAlignedRectangle(
                                                pointList, shapeName.Contains("Square"));
                                        }
                                        else
                                        {
                                            // Diamond or parallelogram: only take the tilt out.
                                            pointList = GeometricInkRecognizer.MakeUpright(pointList);
                                        }
                                    }
                                    pointList.Add(pointList[0]);
                                    var point = new StylusPointCollection(pointList);
                                    var stroke = new Stroke(GenerateFakePressureRectangle(point))
                                    {
                                        DrawingAttributes = GetShapeDrawingAttributes()
                                    };
                                    SetNewBackupOfStroke();
                                    _currentCommitType = CommitReason.ShapeRecognition;
                                    inkCanvas.Strokes.Remove(result.InkDrawingNode.Strokes);
                                    inkCanvas.Strokes.Add(stroke);
                                    _currentCommitType = CommitReason.UserInput;
                                    GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
                                    newStrokes = new StrokeCollection();
                                }
                            }
                        }
                        catch { }
                    }

                    var strokesBeforeRecognition = new HashSet<Stroke>(inkCanvas.Strokes);
                    InkToShapeProcess();

                    if (!inkCanvas.Strokes.Contains(e.Stroke))
                    {
                        // The analyzer replaced the freehand stroke with a clean shape.
                        var recognized = new StrokeCollection();
                        foreach (Stroke s in inkCanvas.Strokes)
                        {
                            if (!strokesBeforeRecognition.Contains(s)) recognized.Add(s);
                        }
                        if (recognized.Count > 0 && Settings.InkToShape.IsAutoSelectRecognizedShape)
                        {
                            SelectShapeStrokesWhenInputIdle(recognized);
                        }
                        return;
                    }
                }

                if (Settings.InkToShape.IsInkToShapeEnabled && TryGeometricInkToShape(e.Stroke)) return;

                // Check if writing with pressure-sensitive pen
                foreach (StylusPoint stylusPoint in e.Stroke.StylusPoints)
                {
                    if (stylusPoint.PressureFactor != 0.5 && stylusPoint.PressureFactor != 0)
                    {
                        return;
                    }
                }


                try
                {
                    if (e.Stroke.StylusPoints.Count > 3)
                    {
                        Random random = new Random();
                        double _speed = GetPointSpeed(e.Stroke.StylusPoints[random.Next(0, e.Stroke.StylusPoints.Count - 1)].ToPoint(), e.Stroke.StylusPoints[random.Next(0, e.Stroke.StylusPoints.Count - 1)].ToPoint(), e.Stroke.StylusPoints[random.Next(0, e.Stroke.StylusPoints.Count - 1)].ToPoint());

                        RandWindow.randSeed = (int)(_speed * 100000 * 1000);
                    }
                }
                catch { }

                switch (Settings.Canvas.InkStyle)
                {
                    case 1:
                        try
                        {
                            StylusPointCollection stylusPoints = new StylusPointCollection();
                            int n = e.Stroke.StylusPoints.Count - 1;
                            string s = "";

                            for (int i = 0; i <= n; i++)
                            {
                                double speed = GetPointSpeed(e.Stroke.StylusPoints[Math.Max(i - 1, 0)].ToPoint(), e.Stroke.StylusPoints[i].ToPoint(), e.Stroke.StylusPoints[Math.Min(i + 1, n)].ToPoint());
                                s += speed.ToString() + "\t";
                                StylusPoint point = new StylusPoint();
                                if (speed >= 0.25)
                                {
                                    point.PressureFactor = (float)(0.5 - 0.3 * (Math.Min(speed, 1.5) - 0.3) / 1.2);
                                }
                                else if (speed >= 0.05)
                                {
                                    point.PressureFactor = (float)0.5;
                                }
                                else
                                {
                                    point.PressureFactor = (float)(0.5 + 0.4 * (0.05 - speed) / 0.05);
                                }
                                point.X = e.Stroke.StylusPoints[i].X;
                                point.Y = e.Stroke.StylusPoints[i].Y;
                                stylusPoints.Add(point);
                            }
                            //Label.Visibility = Visibility.Visible;
                            //Label.Content = s;
                            e.Stroke.StylusPoints = stylusPoints;
                        }
                        catch
                        {

                        }
                        break;
                    case 0:
                        try
                        {
                            StylusPointCollection stylusPoints = new StylusPointCollection();
                            int n = e.Stroke.StylusPoints.Count - 1;
                            double pressure = 0.1;
                            int x = 10;
                            if (n == 1) return;
                            if (n >= x)
                            {
                                for (int i = 0; i < n - x; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)0.5;
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                                for (int i = n - x; i <= n; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)((0.5 - pressure) * (n - i) / x + pressure);
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                            }
                            else
                            {
                                for (int i = 0; i <= n; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)(0.4 * (n - i) / n + pressure);
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                            }
                            e.Stroke.StylusPoints = stylusPoints;
                        }
                        catch
                        {

                        }
                        break;
                    case 3: //Rewritten based on mode == 0, not yet complete
                        try
                        {
                            StylusPointCollection stylusPoints = new StylusPointCollection();
                            int n = e.Stroke.StylusPoints.Count - 1;
                            double pressure = 0.1;
                            int x = 8;
                            if (lastTouchDownTime < lastTouchUpTime)
                            {
                                double k = (lastTouchUpTime - lastTouchDownTime) / (n + 1); // k milliseconds between each point
                                x = (int)(1000 / k); // Get points within 1000 ms
                            }

                            if (n >= x)
                            {
                                for (int i = 0; i < n - x; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)0.5;
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                                for (int i = n - x; i <= n; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)((0.5 - pressure) * (n - i) / x + pressure);
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                            }
                            else
                            {
                                for (int i = 0; i <= n; i++)
                                {
                                    StylusPoint point = new StylusPoint();

                                    point.PressureFactor = (float)(0.4 * (n - i) / n + pressure);
                                    point.X = e.Stroke.StylusPoints[i].X;
                                    point.Y = e.Stroke.StylusPoints[i].Y;
                                    stylusPoints.Add(point);
                                }
                            }
                            e.Stroke.StylusPoints = stylusPoints;
                        }
                        catch
                        {

                        }
                        break;
                }
            }
            catch { }
        }

        private void SetNewBackupOfStroke()
        {
            lastTouchDownStrokeCollection = inkCanvas.Strokes.Clone();
            int whiteboardIndex = CurrentWhiteboardIndex;
            if (currentMode == 0)
            {
                whiteboardIndex = 0;
            }
            strokeCollections[whiteboardIndex] = lastTouchDownStrokeCollection;
        }

        public double GetDistance(Point point1, Point point2)
        {
            return Math.Sqrt((point1.X - point2.X) * (point1.X - point2.X) + (point1.Y - point2.Y) * (point1.Y - point2.Y));
        }

        public double GetPointSpeed(Point point1, Point point2, Point point3)
        {
            return (Math.Sqrt((point1.X - point2.X) * (point1.X - point2.X) + (point1.Y - point2.Y) * (point1.Y - point2.Y))
                + Math.Sqrt((point3.X - point2.X) * (point3.X - point2.X) + (point3.Y - point2.Y) * (point3.Y - point2.Y)))
                / 20;
        }

        public Point[] FixPointsDirection(Point p1, Point p2)
        {
            if (Math.Abs(p1.X - p2.X) / Math.Abs(p1.Y - p2.Y) > 8)
            {
                //Horizontal
                double x = Math.Abs(p1.Y - p2.Y) / 2;
                if (p1.Y > p2.Y)
                {
                    p1.Y -= x;
                    p2.Y += x;
                }
                else
                {
                    p1.Y += x;
                    p2.Y -= x;
                }
            }
            else if (Math.Abs(p1.Y - p2.Y) / Math.Abs(p1.X - p2.X) > 8)
            {
                //Vertical
                double x = Math.Abs(p1.X - p2.X) / 2;
                if (p1.X > p2.X)
                {
                    p1.X -= x;
                    p2.X += x;
                }
                else
                {
                    p1.X += x;
                    p2.X -= x;
                }
            }

            return new Point[2] { p1, p2 };
        }

        /// <summary>
        /// Managed recognition pass. It straightens long freehand lines (something the
        /// InkAnalyzer never reports) and, when the native analyzer is not usable, also
        /// converts closed strokes into clean ellipses, triangles and quadrilaterals.
        /// </summary>
        private bool TryGeometricInkToShape(Stroke stroke)
        {
            if (stroke == null || !inkCanvas.Strokes.Contains(stroke)) return false;

            try
            {
                bool includeClosedShapes = !InkRecognizeHelper.IsAvailable;
                GeometricShapeResult result = GeometricInkRecognizer.Recognize(
                    stroke, includeClosedShapes, Settings.InkToShape.IsUprightRecognizedShape);

                if (result.Kind == GeometricShapeKind.None) return false;
                if (result.Kind == GeometricShapeKind.Line && !Settings.InkToShape.IsLineStraightenEnabled) return false;

                var replacement = new StrokeCollection();
                switch (result.Kind)
                {
                    case GeometricShapeKind.Line:
                        replacement.Add(new Stroke(new StylusPointCollection(result.Points))
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        });
                        break;

                    case GeometricShapeKind.Triangle:
                    case GeometricShapeKind.Quadrilateral:
                        replacement.Add(new Stroke(GenerateShapeOutline(new StylusPointCollection(result.Points)))
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        });
                        break;

                    case GeometricShapeKind.Ellipse:
                        var iniP = new Point(result.Center.X - result.RadiusX, result.Center.Y - result.RadiusY);
                        var endP = new Point(result.Center.X + result.RadiusX, result.Center.Y + result.RadiusY);
                        replacement.Add(new Stroke(new StylusPointCollection(GenerateEllipseGeometry(iniP, endP)))
                        {
                            DrawingAttributes = GetShapeDrawingAttributes()
                        });
                        if (result.IsCircle)
                        {
                            circles.Add(new Circle(result.Center, result.RadiusX, replacement[0]));
                        }
                        break;

                    default:
                        return false;
                }

                SetNewBackupOfStroke();
                _currentCommitType = CommitReason.ShapeRecognition;
                inkCanvas.Strokes.Remove(stroke);
                inkCanvas.Strokes.Add(replacement);
                _currentCommitType = CommitReason.UserInput;
                newStrokes = new StrokeCollection();

                if (Settings.InkToShape.IsAutoSelectRecognizedShape) SelectShapeStrokesWhenInputIdle(replacement);
                return true;
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile(ex.ToString(), LogHelper.LogType.Error);
                return false;
            }
        }

        /// <summary>
        /// Drawing attributes for every generated or recognized shape.
        /// Pressure is ignored on purpose: a shape outline has to keep one constant
        /// width instead of looking thick in the middle and thin at the corners.
        /// </summary>
        private DrawingAttributes GetShapeDrawingAttributes()
        {
            var attributes = inkCanvas.DefaultDrawingAttributes.Clone();
            attributes.IgnorePressure = true;
            attributes.FitToCurve = false;
            attributes.StylusTip = StylusTip.Ellipse;
            attributes.StylusTipTransform = Matrix.Identity;
            // A round tip of equal width and height keeps corners clean.
            double size = Math.Max(Math.Max(attributes.Width, attributes.Height), 1);
            attributes.Width = size;
            attributes.Height = size;
            return attributes;
        }

        /// <summary>
        /// Builds a closed outline through the given corner points. Corners are duplicated
        /// so the renderer keeps them sharp, and the width stays constant along the path.
        /// </summary>
        private static StylusPointCollection GenerateShapeOutline(StylusPointCollection points, bool closed = true)
        {
            var outline = new StylusPointCollection();
            int count = points.Count;
            if (count == 0) return outline;

            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                StylusPoint start = points[i];
                StylusPoint end = points[(i + 1) % count];
                outline.Add(new StylusPoint(start.X, start.Y, ShapePressure));
                outline.Add(new StylusPoint((start.X + end.X) / 2, (start.Y + end.Y) / 2, ShapePressure));
                outline.Add(new StylusPoint(end.X, end.Y, ShapePressure));
            }
            return outline;
        }

        private const float ShapePressure = 0.5f;

        public StylusPointCollection GenerateFakePressureTriangle(StylusPointCollection points)
        {
            return GenerateShapeOutline(points);
        }

        public StylusPointCollection GenerateFakePressureRectangle(StylusPointCollection points)
        {
            // The caller appends the first point again to close the path, drop it here
            // because GenerateShapeOutline closes the outline itself.
            var corners = new StylusPointCollection();
            int count = points.Count;
            if (count > 1 &&
                Math.Abs(points[0].X - points[count - 1].X) < 0.01 &&
                Math.Abs(points[0].Y - points[count - 1].Y) < 0.01)
            {
                count--;
            }
            for (int i = 0; i < count; i++) corners.Add(points[i]);
            return GenerateShapeOutline(corners);
        }

        public Point GetCenterPoint(Point point1, Point point2)
        {
            return new Point((point1.X + point2.X) / 2, (point1.Y + point2.Y) / 2);
        }

        public StylusPoint GetCenterPoint(StylusPoint point1, StylusPoint point2)
        {
            return new StylusPoint((point1.X + point2.X) / 2, (point1.Y + point2.Y) / 2);
        }

        #endregion

        #region Functions

        /// <summary>
        /// Returns IP for given domain name 
        /// </summary>
        /// <param name="domainName">Domain name</param>
        /// <returns></returns>
        public static string GetIp(string domainName)
        {
            domainName = domainName.Replace("http://", "").Replace("https://", "");
            IPHostEntry hostEntry = Dns.GetHostEntry(domainName);
            IPEndPoint ipEndPoint = new IPEndPoint(hostEntry.AddressList[0], 0);
            return ipEndPoint.Address.ToString();
        }

        public static string GetWebClient(string url)
        {
            HttpWebRequest myrq = (HttpWebRequest)WebRequest.Create(url);

            myrq.Proxy = null;
            myrq.KeepAlive = false;
            myrq.Timeout = 30 * 1000;
            myrq.Method = "Get";
            myrq.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            myrq.UserAgent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/55.0.2883.87 UBrowser/6.2.4098.3 Safari/537.36";

            HttpWebResponse myrp;
            try
            {
                myrp = (HttpWebResponse)myrq.GetResponse();
            }
            catch (WebException ex)
            {
                myrp = (HttpWebResponse)ex.Response;
            }

            if (myrp?.StatusCode != HttpStatusCode.OK)
            {
                return "null";
            }

            using (StreamReader sr = new StreamReader(myrp.GetResponseStream()))
            {
                return sr.ReadToEnd();
            }
        }

        #region Auto-start
        /// <summary>
        /// Create auto-start shortcut
        /// </summary>
        /// <param name="exeName">Program name</param>
        /// <returns></returns>
        public static bool StartAutomaticallyCreate(string exeName)
        {
            try
            {
                // Use late-bound COM (Windows Script Host) to avoid a compile-time COM reference
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.Startup) + "\\" + exeName + ".lnk");
                //Set shortcut target path (full source path)
                shortcut.TargetPath = System.Windows.Forms.Application.ExecutablePath;
                //Application working directory
                //When user doesn't specify a directory, the shortcut target uses this directory to load or save files.
                shortcut.WorkingDirectory = System.Environment.CurrentDirectory;
                //Target window style (1=Normal, 3=Maximized, 7=Minimized)
                shortcut.WindowStyle = 1;
                //Shortcut description
                shortcut.Description = exeName + "_Ink";
                //Set hotkey (if necessary)
                //shortcut.Hotkey = "CTRL+ALT+D";
                shortcut.Save();
                return true;
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>
        /// Delete auto-start shortcut
        /// </summary>
        /// <param name="exeName">Program name</param>
        /// <returns></returns>
        public static bool StartAutomaticallyDel(string exeName)
        {
            try
            {
                System.IO.File.Delete(Environment.GetFolderPath(Environment.SpecialFolder.Startup) + "\\" + exeName + ".lnk");
                return true;
            }
            catch (Exception) { }
            return false;
        }
        #endregion

        #region Auto Theme

        Color FloatBarForegroundColor = Color.FromRgb(102, 102, 102);
        private void SetTheme(string theme)
        {
            if (theme == "Light")
            {
                ResourceDictionary rd1 = new ResourceDictionary() { Source = new Uri("Resources/Styles/Light.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd1);

                ResourceDictionary rd2 = new ResourceDictionary() { Source = new Uri("Resources/DrawShapeImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd2);

                ResourceDictionary rd3 = new ResourceDictionary() { Source = new Uri("Resources/SeewoImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd3);

                ResourceDictionary rd4 = new ResourceDictionary() { Source = new Uri("Resources/IconImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd4);

                ThemeManager.SetRequestedTheme(window, ElementTheme.Light);

                FloatBarForegroundColor = (Color)Application.Current.FindResource("FloatBarForegroundColor");
            }
            else if (theme == "Dark")
            {
                ResourceDictionary rd1 = new ResourceDictionary() { Source = new Uri("Resources/Styles/Dark.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd1);

                ResourceDictionary rd2 = new ResourceDictionary() { Source = new Uri("Resources/DrawShapeImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd2);

                ResourceDictionary rd3 = new ResourceDictionary() { Source = new Uri("Resources/SeewoImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd3);

                ResourceDictionary rd4 = new ResourceDictionary() { Source = new Uri("Resources/IconImageDictionary.xaml", UriKind.Relative) };
                Application.Current.Resources.MergedDictionaries.Add(rd4);

                ThemeManager.SetRequestedTheme(window, ElementTheme.Dark);

                FloatBarForegroundColor = (Color)Application.Current.FindResource("FloatBarForegroundColor");
            }

            SymbolIconSelect.Foreground = new SolidColorBrush(FloatBarForegroundColor);
            SymbolIconDelete.Foreground = new SolidColorBrush(FloatBarForegroundColor);

            // The bar background is set explicitly, so it must be recomputed
            // from the new theme colour after a theme switch.
            ApplyFloatingBarOpacity();
        }

        private void SystemEvents_UserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            switch (Settings.Appearance.Theme)
            {
                case 0:
                    SetTheme("Light");
                    break;
                case 1:
                    SetTheme("Dark");
                    break;
                case 2:
                    if (IsSystemThemeLight()) SetTheme("Light");
                    else SetTheme("Dark");
                    break;
            }
        }

        private bool IsSystemThemeLight()
        {
            bool light = false;
            try
            {
                RegistryKey registryKey = Registry.CurrentUser;
                RegistryKey themeKey = registryKey.OpenSubKey("software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
                int keyValue = 0;
                if (themeKey != null)
                {
                    keyValue = (int)themeKey.GetValue("SystemUsesLightTheme");
                }
                if (keyValue == 1) light = true;
            }
            catch { }
            return light;
        }
        #endregion

        #endregion Functions

        #region Screenshot

        private void BtnScreenshot_Click(object sender, RoutedEventArgs e)
        {
            bool isHideNotification = false;
            if (sender is bool) isHideNotification = (bool)sender;

            GridNotifications.Visibility = Visibility.Collapsed;

            new Thread(new ThreadStart(() =>
            {
                Thread.Sleep(20);
                try
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (BtnPPTSlideShowEnd.Visibility == Visibility.Visible)
                            SaveScreenShot(isHideNotification, $"{pptName}/{previousSlideID}_{DateTime.Now:HH-mm-ss}");
                        else
                            SaveScreenShot(isHideNotification);
                    });
                }
                catch
                {
                    if (!isHideNotification)
                    {
                        ShowNotification("Failed to save screenshot");
                    }
                }

                try
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (inkCanvas.Visibility != Visibility.Visible || inkCanvas.Strokes.Count == 0 || !Settings.Automation.IsAutoSaveStrokesAtScreenshot) return;
                        SaveInkCanvasStrokes(false);
                    });
                }
                catch { }

                if (isHideNotification)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        BtnClear_Click(BtnClear, null);
                    });
                }
            })).Start();
        }

        private void SaveScreenShot(bool isHideNotification, string fileName = null)
        {
            var size = System.Windows.Forms.SystemInformation.PrimaryMonitorSize;
            var rc = new System.Drawing.Rectangle(new System.Drawing.Point(0, 0), new System.Drawing.Size(size.Width, size.Height));
            var bitmap = new System.Drawing.Bitmap(rc.Width, rc.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (System.Drawing.Graphics memoryGrahics = System.Drawing.Graphics.FromImage(bitmap))
            {
                memoryGrahics.CopyFromScreen(rc.X, rc.Y, 0, 0, rc.Size, System.Drawing.CopyPixelOperation.SourceCopy);
            }

            if (Settings.Automation.IsSaveScreenshotsInDateFolders)
            {
                if (string.IsNullOrWhiteSpace(fileName))
                    fileName = DateTime.Now.ToString("HH-mm-ss");
                var savePath =
                    $@"{Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}\Ink Canvas Screenshots\{DateTime.Now.Date:yyyyMMdd}\{fileName}.png";


                if (!Directory.Exists(Path.GetDirectoryName(savePath)))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                }

                bitmap.Save(savePath, ImageFormat.Png);

                if (!isHideNotification)
                {
                    ShowNotification("Screenshot saved to " + savePath);
                }
            }
            else
            {
                if (!Directory.Exists(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) + @"\Ink Canvas Screenshots"))
                {
                    Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) +
                                              @"\Ink Canvas Screenshots");
                }

                bitmap.Save(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) +
                            @"\Ink Canvas Screenshots\" + DateTime.Now.ToString("u").Replace(':', '-') + ".png", ImageFormat.Png);

                if (!isHideNotification)
                {
                    ShowNotification("Screenshot saved to " + Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) +
                                     @"\Ink Canvas Screenshots\" + DateTime.Now.ToString("u").Replace(':', '-') + ".png");
                }
            }
        }

        #endregion

        #region Notification

        int lastNotificationShowTime = 0;
        int notificationShowTime = 2500;

        public static void ShowNewMessage(string notice, bool isShowImmediately = true)
        {
            (Application.Current?.Windows.Cast<Window>().FirstOrDefault(window => window is MainWindow) as MainWindow)?.ShowNotification(notice, isShowImmediately);
        }

        public void ShowNotification(string notice, bool isShowImmediately = true)
        {
            lastNotificationShowTime = Environment.TickCount;

            GridNotifications.Visibility = Visibility.Visible;
            //GridNotifications.Opacity = 1;
            TextBlockNotice.Text = notice;

            new Thread(new ThreadStart(() =>
            {
                Thread.Sleep(notificationShowTime + 200);
                if (Environment.TickCount - lastNotificationShowTime >= notificationShowTime)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        GridNotifications.Visibility = Visibility.Collapsed;
                        //DoubleAnimation daV = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(0.15)));
                        //GridNotifications.BeginAnimation(UIElement.OpacityProperty, daV);

                        //new Thread(new ThreadStart(() => {
                        //    Thread.Sleep(200);
                        //    Application.Current.Dispatcher.Invoke(() =>
                        //    {
                        //        if (GridNotifications.Opacity == 0)
                        //        {
                        //            GridNotifications.Visibility = Visibility.Collapsed;
                        //            GridNotifications.Opacity = 1;
                        //        }
                        //    });
                        //})).Start();
                    });
                }
            })).Start();
        }

        private void AppendNotification(string notice)
        {
            TextBlockNotice.Text = TextBlockNotice.Text + Environment.NewLine + notice;
        }

        #endregion

        #region Tools

        private void BtnTools_Click(object sender, RoutedEventArgs e)
        {
            if (StackPanelToolButtons.Visibility == Visibility.Visible)
            {
                StackPanelToolButtons.Visibility = Visibility.Collapsed;
            }
            else
            {
                StackPanelToolButtons.Visibility = Visibility.Visible;
            }
        }

        private void BtnCountdownTimer_Click(object sender, RoutedEventArgs e)
        {
            StackPanelToolButtons.Visibility = Visibility.Collapsed;
            new CountdownTimerWindow().Show();
        }

        private void BtnRand_Click(object sender, RoutedEventArgs e)
        {
            StackPanelToolButtons.Visibility = Visibility.Collapsed;
            new RandWindow().Show();
        }

        #endregion Tools

        #region Float Bar

        private void HideSubPanels()
        {
            CloseEraserChooser();
            BorderClearInDelete.Visibility = Visibility.Collapsed;
            BorderTools.Visibility = Visibility.Collapsed;
        }

        // --- Long-press on color buttons to customize/change color ---
        private DispatcherTimer _colorLongPressTimer;
        private System.Windows.Controls.Border _longPressedColorBorder;
        private bool _isColorLongPressed = false;

        private void BorderPenColor_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _longPressedColorBorder = sender as System.Windows.Controls.Border;
            _isColorLongPressed = false;

            if (_colorLongPressTimer == null)
            {
                _colorLongPressTimer = new DispatcherTimer();
                _colorLongPressTimer.Interval = TimeSpan.FromMilliseconds(600);
                _colorLongPressTimer.Tick += ColorLongPressTimer_Tick;
            }
            _colorLongPressTimer.Start();
        }

        private void ColorLongPressTimer_Tick(object sender, EventArgs e)
        {
            _colorLongPressTimer.Stop();
            _isColorLongPressed = true;

            // Show context menu: Change Color / Remove from Toolbar
            if (_longPressedColorBorder == null) return;

            ContextMenu menu = new ContextMenu();

            MenuItem changeItem = new MenuItem { Header = "Change This Color..." };
            changeItem.Click += (s, ev) =>
            {
                try
                {
                    Color currentColor = Colors.Black;
                    if (_longPressedColorBorder.Background is SolidColorBrush scb)
                        currentColor = scb.Color;

                    var border = _longPressedColorBorder;
                    ColorPickerWindow picker = new ColorPickerWindow(currentColor);
                    picker.OnColorChanged += (selectedColor) =>
                    {
                        ApplyColorToToolbarButton(border, selectedColor, save: false);
                    };
                    picker.OnColorConfirmed += (selectedColor) =>
                    {
                        ApplyColorToToolbarButton(border, selectedColor);
                        ShowNotification("Toolbar colour updated");
                    };
                    picker.Show();
                }
                catch (Exception ex)
                {
                    ShowNotification("Color Picker Error: " + ex.Message);
                }
            };
            menu.Items.Add(changeItem);

            var target = _longPressedColorBorder;

            MenuItem removeItem = new MenuItem { Header = "Remove This Colour from Toolbar" };
            removeItem.Click += (s, ev) => RemoveColorFromToolbar(target);
            menu.Items.Add(removeItem);

            menu.Items.Add(new Separator());

            MenuItem restoreAllItem = new MenuItem { Header = "Restore All Colours" };
            restoreAllItem.Click += (s, ev) =>
            {
                foreach (var b in GetToolbarColorBorders())
                    b.Visibility = Visibility.Visible;
                SaveRemovedToolbarColors();
                ShowNotification("All colour buttons restored");
            };
            // Only offer the restore action when something is actually removed.
            restoreAllItem.IsEnabled = GetToolbarColorBorders()
                .Any(b => b.Visibility != Visibility.Visible);
            menu.Items.Add(restoreAllItem);

            menu.IsOpen = true;
        }

        private void ApplyColorToToolbarButton(System.Windows.Controls.Border border, Color newColor, bool save = true)
        {
            // Stop SetColors() from resetting the palette back to the built-in defaults.
            hasCustomToolbarColors = true;

            // Update the toolbar button's color
            border.Background = new SolidColorBrush(newColor);

            // Also update the corresponding BtnColor button so bindings stay working
            if (border == BorderPenColorBlack)
                BtnColorBlack.Background = new SolidColorBrush(newColor);
            else if (border == BorderPenColorRed)
                BtnColorRed.Background = new SolidColorBrush(newColor);
            else if (border == BorderPenColorGreen)
                BtnColorGreen.Background = new SolidColorBrush(newColor);
            else if (border == BorderPenColorBlue)
                BtnColorBlue.Background = new SolidColorBrush(newColor);
            else if (border == BorderPenColorYellow)
                BtnColorYellow.Background = new SolidColorBrush(newColor);

            // Make the edited swatch the active one, so inkColor matches the pen and
            // later resets (SetColorByIndex / BtnHideInkCanvas_Click) restore this colour
            // rather than the swatch's previous one.
            int swatchIndex = Array.IndexOf(GetToolbarColorBorders(), border);
            if (swatchIndex >= 0) inkColor = swatchIndex;

            // Apply to ink immediately
            forceEraser = false;
            inkCanvas.DefaultDrawingAttributes.Color = newColor;
            if (drawingAttributes != null) drawingAttributes.Color = newColor;

            // Only persist on confirm, not on every live drag update.
            if (save)
            {
                SaveCustomToolbarColors();
                SaveLastInkColor();
            }
        }

        /// <summary>The six preset colour swatches, in Tag order 0..5.</summary>
        private System.Windows.Controls.Border[] GetToolbarColorBorders()
        {
            return new[]
            {
                BorderPenColorBlack, BorderPenColorRed, BorderPenColorGreen,
                BorderPenColorBlue, BorderPenColorYellow, BorderPenColorWhite
            };
        }

        /// <summary>
        /// Permanently removes a colour swatch from the toolbar and persists the choice.
        /// </summary>
        private void RemoveColorFromToolbar(System.Windows.Controls.Border border)
        {
            if (border == null) return;

            var borders = GetToolbarColorBorders();
            int index = Array.IndexOf(borders, border);
            if (index < 0) return;

            // Never let the user remove the last remaining colour.
            int visibleCount = borders.Count(b => b.Visibility == Visibility.Visible);
            if (visibleCount <= 1)
            {
                ShowNotification("At least one colour must stay on the toolbar");
                return;
            }

            border.Visibility = Visibility.Collapsed;

            // If the removed swatch was the active pen colour, move to a visible one.
            if (inkColor == index)
            {
                var fallback = borders.FirstOrDefault(b => b.Visibility == Visibility.Visible);
                if (fallback != null)
                {
                    switch (Array.IndexOf(borders, fallback))
                    {
                        case 0: BtnColorBlack_Click(BtnColorBlack, null); break;
                        case 1: BtnColorRed_Click(BtnColorRed, null); break;
                        case 2: BtnColorGreen_Click(BtnColorGreen, null); break;
                        case 3: BtnColorBlue_Click(BtnColorBlue, null); break;
                        case 4: BtnColorYellow_Click(BtnColorYellow, null); break;
                        case 5: BorderPenColorWhite_MouseUp(BorderPenColorWhite, null); break;
                    }
                }
            }

            SaveRemovedToolbarColors();
            ShowNotification("Colour removed from toolbar");
        }

        private void SaveRemovedToolbarColors()
        {
            try
            {
                var borders = GetToolbarColorBorders();
                var removed = new List<string>();
                for (int i = 0; i < borders.Length; i++)
                {
                    if (borders[i].Visibility != Visibility.Visible)
                        removed.Add(i.ToString());
                }
                File.WriteAllLines(App.RootPath + "RemovedColors.ini", removed);
            }
            catch { }
        }

        private void LoadRemovedToolbarColors()
        {
            try
            {
                string path = App.RootPath + "RemovedColors.ini";
                if (!File.Exists(path)) return;

                var borders = GetToolbarColorBorders();
                foreach (string line in File.ReadAllLines(path))
                {
                    if (int.TryParse(line.Trim(), out int i) && i >= 0 && i < borders.Length)
                        borders[i].Visibility = Visibility.Collapsed;
                }

                // Safety net: never end up with an empty palette.
                if (borders.All(b => b.Visibility != Visibility.Visible))
                {
                    foreach (var b in borders) b.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private void SaveCustomToolbarColors()
        {
            try
            {
                string[] colors = new string[6];
                colors[0] = (BorderPenColorBlack.Background as SolidColorBrush)?.Color.ToString() ?? "#FF000000";
                colors[1] = (BtnColorRed.Background as SolidColorBrush)?.Color.ToString() ?? "#FFFF0000";
                colors[2] = (BtnColorGreen.Background as SolidColorBrush)?.Color.ToString() ?? "#FF00FF00";
                colors[3] = (BtnColorBlue.Background as SolidColorBrush)?.Color.ToString() ?? "#FF0000FF";
                colors[4] = (BtnColorYellow.Background as SolidColorBrush)?.Color.ToString() ?? "#FFFFFF00";
                colors[5] = (BorderPenColorWhite.Background as SolidColorBrush)?.Color.ToString() ?? "#FFFFFFFF";
                File.WriteAllLines(App.RootPath + "ToolbarColors.ini", colors);
            }
            catch { }
        }

        private void LoadCustomToolbarColors()
        {
            try
            {
                string path = App.RootPath + "ToolbarColors.ini";
                if (File.Exists(path))
                {
                    string[] colors = File.ReadAllLines(path);
                    if (colors.Length >= 6)
                    {
                        BtnColorBlack.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[0]));
                        BtnColorRed.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[1]));
                        BtnColorGreen.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[2]));
                        BtnColorBlue.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[3]));
                        BtnColorYellow.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[4]));
                        BorderPenColorWhite.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[5]));
                        hasCustomToolbarColors = true;
                    }
                }
            }
            catch { }
        }

        private void BorderPenColorBlack_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            BtnColorBlack_Click(BtnColorBlack, null);
            HideSubPanels();
        }

        private void BorderPenColorRed_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            BtnColorRed_Click(BtnColorRed, null);
            HideSubPanels();
        }

        private void BorderPenColorGreen_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            BtnColorGreen_Click(BtnColorGreen, null);
            HideSubPanels();
        }

        private void BorderPenColorBlue_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            BtnColorBlue_Click(BtnColorBlue, null);
            HideSubPanels();
        }

        private void BorderPenColorYellow_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            BtnColorYellow_Click(BtnColorYellow, null);
            HideSubPanels();
        }

        private void BorderPenColorWhite_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _colorLongPressTimer?.Stop();
            if (_isColorLongPressed) { _isColorLongPressed = false; return; }
            // Read the swatch, so a recoloured "white" button draws in its actual colour.
            inkCanvas.DefaultDrawingAttributes.Color =
                SwatchColor(BorderPenColorWhite.Background, StringToColor("#FFFEFEFE"));
            inkColor = 5;
            ColorSwitchCheck();
            HideSubPanels();
        }

        private void SymbolIconExit_MouseUp(object sender, MouseButtonEventArgs e)
        {
            // Only act when the press and release happened on this icon.
            if (sender != lastBorderMouseDownObject) return;
            HideSubPanels();

            // BtnExit_Click skips the normal closing confirmation, so ask here.
            // A stray tap on the floating bar should not silently discard ink.
            string message = inkCanvas.Strokes.Count > 0
                ? $"Exit Ink Canvas?\n\n{inkCanvas.Strokes.Count} unsaved stroke(s) will be lost."
                : "Exit Ink Canvas?";

            if (MessageBox.Show(message, "Ink Canvas", MessageBoxButton.OKCancel,
                    MessageBoxImage.Warning) == MessageBoxResult.OK)
            {
                BtnExit_Click(BtnExit, null);
            }
        }

        private void SymbolIconUndo_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnUndo_Click(BtnUndo, null);
            HideSubPanels();
        }

        private void SymbolIconRedo_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnRedo_Click(BtnRedo, null);
            HideSubPanels();
        }

        private async void SymbolIconCursor_Click(object sender, RoutedEventArgs e)
        {
            if (currentMode != 0)
            {
                ImageBlackboard_MouseUp(null, null);
            }
            else
            {
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);

                if (BtnPPTSlideShowEnd.Visibility == Visibility.Visible)
                {
                    if (ViewboxFloatingBar.Margin == new Thickness((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60, -2000, -200))
                    {
                        await Task.Delay(100);
                        SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                    }
                }
            }

            SetColors();
        }

        private void SymbolIconDelete_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (sender != lastBorderMouseDownObject) return;
            if (inkCanvas.GetSelectedStrokes().Count > 0)
            {
                inkCanvas.Strokes.Remove(inkCanvas.GetSelectedStrokes());
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            }
            else if (inkCanvas.Strokes.Count > 0)
            {
                if (Settings.Automation.IsAutoSaveStrokesAtClear && inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber)
                {
                    if (BtnPPTSlideShowEnd.Visibility == Visibility.Visible)
                        SaveScreenShot(true, $"{pptName}/{previousSlideID}_{DateTime.Now:HH-mm-ss}");
                    else
                        SaveScreenShot(true);
                }
                BtnClear_Click(BtnClear, null);
            }
            else
            {
                if (currentMode == 0 && BtnPPTSlideShowEnd.Visibility != Visibility.Visible)
                {
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
                }
            }
        }

        private void SymbolIconSettings_Click(object sender, RoutedEventArgs e)
        {
            BtnSettings_Click(BtnSettings, null);
            HideSubPanels();
        }

        private void SymbolIconSelect_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnSelect_Click(BtnSelect, null);

            ImageEraser.Visibility = Visibility.Visible;
            ViewboxBtnColorBlackContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorBlueContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorGreenContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorRedContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorYellowContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorWhiteContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));

            HideSubPanels();
        }

        private void SymbolIconScreenshot_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnScreenshot_Click(BtnScreenshot, null);
        }

        Point pointDesktop = new Point(-1, -1); //Records position when entering PPT or whiteboard
        Point pointPPT = new Point(-1, -1); //Records position when opening whiteboard in PPT

        private void ImageBlackboard_MouseUp(object sender, MouseButtonEventArgs e)
        {
            CancelEraserLassoGesture();
            if (currentMode == 0)
            {
                //Enter board mode
                if (BtnPPTSlideShowEnd.Visibility == Visibility.Collapsed)
                {
                    pointDesktop = new Point(ViewboxFloatingBar.Margin.Left, ViewboxFloatingBar.Margin.Top);
                }
                else
                {
                    pointPPT = new Point(ViewboxFloatingBar.Margin.Left, ViewboxFloatingBar.Margin.Top);
                }
                //ViewboxFloatingBar.Margin = new Thickness(10, SystemParameters.PrimaryScreenHeight - 60, -2000, -200);

                new Thread(new ThreadStart(() =>
                {
                    Thread.Sleep(100);
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                    });
                })).Start();
                // Keep whatever colour the user is currently drawing with.
                // (Previously this forced black on a white board / white on a dark board.)
            }
            else
            {
                //Close board mode
                if (isInMultiTouchMode) BorderMultiTouchMode_MouseUp(null, null);

                if (BtnPPTSlideShowEnd.Visibility == Visibility.Collapsed)
                {
                    if (pointDesktop != new Point(-1, -1))
                    {
                        SetFloatingBarPosition(pointDesktop.X, pointDesktop.Y);
                        pointDesktop = new Point(-1, -1);
                    }
                }
                else
                {
                    new Thread(new ThreadStart(() =>
                    {
                        Thread.Sleep(100);
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                        });
                    })).Start();
                }
                // Keep the current colour when leaving board mode too
                // (previously this forced red).
            }
            BtnSwitch_Click(BtnSwitch, null);

            BtnExit.Foreground = Brushes.White;
            ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
            SetColors();
            SetColorByIndex();
            if (currentMode == 0 && inkCanvas.Strokes.Count == 0 && BtnPPTSlideShowEnd.Visibility != Visibility.Visible)
            {
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
            }
        }

        private void ImageEraser_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.Handled) return;
            e.Handled = true;
            ShowEraserChooser(EraserContainer);

            ViewboxBtnColorBlackContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorBlueContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorGreenContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorRedContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorYellowContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
            ViewboxBtnColorWhiteContent.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ColorSwiftOpacityDurationOff)));
        }

        private void ImageCountdownTimer_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            BorderTools.Visibility = Visibility.Collapsed;
            BtnCountdownTimer_Click(BtnCountdownTimer, null);
        }

        private void SymbolIconRand_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            BorderTools.Visibility = Visibility.Collapsed;
            BtnRand_Click(BtnRand, null);
        }

        private void SymbolIconRandOne_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            BorderTools.Visibility = Visibility.Collapsed;
            new RandWindow(true).ShowDialog();
        }

        private void GridInkReplayButton_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;

            BorderTools.Visibility = Visibility.Collapsed;
            BorderDrawShape.Visibility = Visibility.Collapsed;

            InkCanvasForInkReplay.Visibility = Visibility.Visible;
            inkCanvas.Visibility = Visibility.Collapsed;
            isStopInkReplay = false;
            InkCanvasForInkReplay.Strokes.Clear();
            StrokeCollection strokes = inkCanvas.Strokes.Clone();
            if (inkCanvas.GetSelectedStrokes().Count != 0)
            {
                strokes = inkCanvas.GetSelectedStrokes().Clone();
            }
            int k = 1, i = 0;
            new Thread(new ThreadStart(() =>
            {
                foreach (Stroke stroke in strokes)
                {
                    //Thread.Sleep(100);
                    //Application.Current.Dispatcher.Invoke(() =>
                    //{
                    //    InkCanvasForInkReplay.Strokes.Add(stroke);
                    //});
                    StylusPointCollection stylusPoints = new StylusPointCollection();
                    if (stroke.StylusPoints.Count == 629) //Circle or ellipse
                    {
                        Stroke s = null;
                        foreach (StylusPoint stylusPoint in stroke.StylusPoints)
                        {
                            if (i++ >= 50)
                            {
                                i = 0;
                                Thread.Sleep(10);
                                if (isStopInkReplay) return;
                            }
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    InkCanvasForInkReplay.Strokes.Remove(s);
                                }
                                catch { }
                                stylusPoints.Add(stylusPoint);
                                s = new Stroke(stylusPoints.Clone());
                                s.DrawingAttributes = stroke.DrawingAttributes;
                                InkCanvasForInkReplay.Strokes.Add(s);
                            });
                        }
                    }
                    else
                    {
                        Stroke s = null;
                        foreach (StylusPoint stylusPoint in stroke.StylusPoints)
                        {
                            if (i++ >= k)
                            {
                                i = 0;
                                Thread.Sleep(10);
                                if (isStopInkReplay) return;
                            }
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    InkCanvasForInkReplay.Strokes.Remove(s);
                                }
                                catch { }
                                stylusPoints.Add(stylusPoint);
                                s = new Stroke(stylusPoints.Clone());
                                s.DrawingAttributes = stroke.DrawingAttributes;
                                InkCanvasForInkReplay.Strokes.Add(s);
                            });
                        }
                    }
                }
                Thread.Sleep(100);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    InkCanvasForInkReplay.Visibility = Visibility.Collapsed;
                    inkCanvas.Visibility = Visibility.Visible;
                });
            })).Start();
        }
        bool isStopInkReplay = false;
        private void InkCanvasForInkReplay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                InkCanvasForInkReplay.Visibility = Visibility.Collapsed;
                inkCanvas.Visibility = Visibility.Visible;
                isStopInkReplay = true;
            }
        }

        private void SymbolIconTools_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (BorderTools.Visibility == Visibility.Visible)
            {
                BorderTools.Visibility = Visibility.Collapsed;
            }
            else
            {
                BorderTools.Visibility = Visibility.Visible;
            }
        }


        #region Drag

        bool isDragDropInEffect = false;
        Point pos = new Point();
        Point downPos = new Point();

        // --- Collapse feature state (session-only, kabhi settings me save nahi hota: R6.3) ---
        private bool isFloatingToolbarCollapsed = false;
        private CanvasModeSnapshot previousCanvasModeBeforeCollapse = null;

        /// <summary>Re-entrancy guard: RestoreFloatingToolbar ke andar se aayi
        /// SetBorderFloatingBarMainControlsVisibility(true) call ko intercept nahi karna.</summary>
        private bool isRestoringFloatingToolbar = false;

        /// <summary>Kaunsa element drag ho raha hai: ViewboxFloatingBar ya ViewboxFloatingBarRestore.</summary>
        private FrameworkElement floatingBarDragTarget = null;

        private const int FloatingToolbarCollapseDurationMs = 100;  // R1.6
        private const int FloatingToolbarExpandDurationMs = 160;    // R2.4

        /// <summary>Collapse se pehle ka canvas mode. Sirf memory me rehta hai (R4.1, R6.3).</summary>
        private sealed class CanvasModeSnapshot
        {
            public bool WasCursorMode;
            public int WasCurrentMode;
            public InkCanvasEditingMode WasEditingMode;
            public bool WasForceEraser;
            public bool WasLassoEraserToolActive;
            public int WasInkColorIndex;
            public int WasDrawingShapeMode;
            public Visibility WasInkCanvasVisibility;
            public bool WasInkCanvasHitTestVisible;
        }

        private CanvasModeSnapshot CaptureCanvasMode() => new CanvasModeSnapshot
        {
            WasCursorMode = Main_Grid.Background == System.Windows.Media.Brushes.Transparent,
            WasCurrentMode = currentMode,
            WasInkCanvasVisibility = inkCanvas.Visibility,
            WasInkCanvasHitTestVisible = inkCanvas.IsHitTestVisible,
            WasEditingMode = inkCanvas.EditingMode,
            WasForceEraser = forceEraser,
            WasLassoEraserToolActive = _isLassoEraserToolActive,
            WasInkColorIndex = inkColor,
            WasDrawingShapeMode = drawingShapeMode,
        };

        /// <summary>Canvas ko Cursor_Mode me le jata hai (R4.2). Already Cursor_Mode ho to no-op (R4.3).</summary>
        private void EnterCursorModeForCollapse()
        {
            bool previousAutoClear = Settings.Automation != null
                                     && Settings.Automation.IsAutoClearWhenExitingWritingMode;
            try
            {
                if (Settings.Automation != null)
                    Settings.Automation.IsAutoClearWhenExitingWritingMode = false;   // R4.6

                if (currentMode != 0) ImageBlackboard_MouseUp(null, null);           // board -> desktop
                if (Main_Grid.Background != System.Windows.Media.Brushes.Transparent)
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);                  // writing -> cursor
            }
            finally
            {
                if (Settings.Automation != null)
                    Settings.Automation.IsAutoClearWhenExitingWritingMode = previousAutoClear;
            }
        }

        /// <summary>Recorded mode wapas laata hai (R4.4). Record na ho to kuch nahi karta (R4.5).</summary>
        private void RestoreCanvasMode(CanvasModeSnapshot snapshot)
        {
            if (snapshot == null) return;                                            // R4.5

            bool previousAutoClear = Settings.Automation != null
                                     && Settings.Automation.IsAutoClearWhenExitingWritingMode;
            try
            {
                if (Settings.Automation != null)
                    Settings.Automation.IsAutoClearWhenExitingWritingMode = false;

                if (snapshot.WasCurrentMode != 0 && currentMode == 0)
                    ImageBlackboard_MouseUp(null, null);                             // desktop -> board

                if (!snapshot.WasCursorMode && Main_Grid.Background == System.Windows.Media.Brushes.Transparent)
                    BtnHideInkCanvas_Click(BtnHideInkCanvas, null);                   // cursor -> writing

                if (!snapshot.WasCursorMode)
                {
                    inkColor = snapshot.WasInkColorIndex;
                    drawingShapeMode = snapshot.WasDrawingShapeMode;
                    ReapplyActiveInkColor();
                    forceEraser = snapshot.WasForceEraser;
                    _isLassoEraserToolActive = snapshot.WasLassoEraserToolActive;
                    inkCanvas.EditingMode = snapshot.WasEditingMode;
                    SyncEraserModeChooserVisuals();
                    ApplyInvertedStylusEraserMode();
                    ApplyPenCursor();
                }
            }
            finally
            {
                if (Settings.Automation != null)
                    Settings.Automation.IsAutoClearWhenExitingWritingMode = previousAutoClear;
            }
        }

        /// <summary>Toolbar position ka single writer. Collapsed hone par restore button bhi sync rehta hai.</summary>
        private void SetFloatingBarPosition(double left, double top)
        {
            ViewboxFloatingBar.Margin = new Thickness(left, top, -2000, -200);
            if (isFloatingToolbarCollapsed)
                ViewboxFloatingBarRestore.Margin = new Thickness(left, top, -2000, -200);
        }

        private void SetRestoreButtonPosition(double left, double top)
            => ViewboxFloatingBarRestore.Margin = new Thickness(left, top, -2000, -200);

        private void SyncRestoreButtonPositionFromToolbar()
            => SetRestoreButtonPosition(ViewboxFloatingBar.Margin.Left, ViewboxFloatingBar.Margin.Top);

        private void SyncToolbarPositionFromRestoreButton()
            => ViewboxFloatingBar.Margin = new Thickness(
                   ViewboxFloatingBarRestore.Margin.Left, ViewboxFloatingBarRestore.Margin.Top,
                   -2000, -200);

        private void SyncRestoreButtonScale()
        {
            ViewboxFloatingBarRestoreScaleTransform.ScaleX = ViewboxFloatingBarScaleTransform.ScaleX;
            ViewboxFloatingBarRestoreScaleTransform.ScaleY = ViewboxFloatingBarScaleTransform.ScaleY;
        }

        /// <summary>Expanded -> Collapsed. Repeat call par no-op (idempotent).</summary>
        private void CollapseFloatingToolbar(bool isAnimated = true)
        {
            if (isFloatingToolbarCollapsed) return;

            CancelEraserLassoGesture();
            previousCanvasModeBeforeCollapse = CaptureCanvasMode();                   // R4.1

            SyncRestoreButtonPositionFromToolbar();                                   // R3.1
            SyncRestoreButtonScale();                                                 // R7.4

            EnterCursorModeForCollapse();                                             // R4.2, R4.3, R4.6

            // Hide ink strokes so written content disappears on collapse (only if setting enabled)
            if (Settings.Canvas.HideStrokeWhenToolbarCollapsed)
            {
                inkCanvas.Visibility = Visibility.Collapsed;
                inkCanvas.IsHitTestVisible = false;
            }

            isFloatingToolbarCollapsed = true;
            ViewboxFloatingBar.IsHitTestVisible = false;                              // R5.6

            var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(
                isAnimated ? FloatingToolbarCollapseDurationMs : 0))
            {
                EasingFunction = new PowerEase { Power = 4, EasingMode = EasingMode.EaseOut },
            };
            fadeOut.Completed += (s, e) =>
            {
                if (!isFloatingToolbarCollapsed) return;   // beech me restore ho gaya
                ViewboxFloatingBar.Visibility = Visibility.Collapsed;                 // R1.3
            };
            ViewboxFloatingBar.BeginAnimation(OpacityProperty, fadeOut);

            ViewboxFloatingBarRestore.Visibility = Visibility.Visible;                // R1.4
            ViewboxFloatingBarRestore.IsHitTestVisible = true;
            ViewboxFloatingBarRestore.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, TimeSpan.FromMilliseconds(
                    isAnimated ? FloatingToolbarCollapseDurationMs : 0)));
        }

        /// <summary>Collapsed -> Expanded. Repeat call par no-op (idempotent).</summary>
        private void RestoreFloatingToolbar(bool isAnimated = true)
        {
            if (!isFloatingToolbarCollapsed) return;

            isFloatingToolbarCollapsed = false;

            SyncToolbarPositionFromRestoreButton();                                   // R3.4

            ViewboxFloatingBarRestore.IsHitTestVisible = false;
            ViewboxFloatingBarRestore.Visibility = Visibility.Collapsed;              // R2.2

            ViewboxFloatingBar.Visibility = Visibility.Visible;
            ViewboxFloatingBar.IsHitTestVisible = true;
            ViewboxFloatingBar.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, TimeSpan.FromMilliseconds(
                    isAnimated ? FloatingToolbarExpandDurationMs : 0))
                {
                    EasingFunction = new PowerEase { Power = 4, EasingMode = EasingMode.EaseOut },
                });

            // Main controls hamesha fully unfolded (R2.3, R5.3, R5.4)
            isRestoringFloatingToolbar = true;
            try { SetBorderFloatingBarMainControlsVisibility(true, isAnimated); }
            finally { isRestoringFloatingToolbar = false; }

            // Restore ink strokes visibility to what it was before collapse
            if (Settings.Canvas.HideStrokeWhenToolbarCollapsed && previousCanvasModeBeforeCollapse != null)
            {
                inkCanvas.Visibility = previousCanvasModeBeforeCollapse.WasInkCanvasVisibility;
                inkCanvas.IsHitTestVisible = previousCanvasModeBeforeCollapse.WasInkCanvasHitTestVisible;
            }

            RestoreCanvasMode(previousCanvasModeBeforeCollapse);                      // R4.4, R4.5
            previousCanvasModeBeforeCollapse = null;
        }

        private void CollapseFloatingBar_Click(object sender, RoutedEventArgs e)
        {
            HideSubPanels();          // koi khula sub-panel band karo
            CollapseFloatingToolbar();                                                // R1.2, R5.2
        }

        void Element_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDragDropInEffect)
            {
                FrameworkElement currEle = sender as FrameworkElement;
                double xPos = e.GetPosition(null).X - pos.X + currEle.Margin.Left;
                double yPos = e.GetPosition(null).Y - pos.Y + currEle.Margin.Top;
                currEle.Margin = new Thickness(xPos, yPos, 0, 0);
                pos = e.GetPosition(null);
            }
        }

        void Element_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {

            FrameworkElement fEle = sender as FrameworkElement;
            isDragDropInEffect = true;
            pos = e.GetPosition(null);
            fEle.CaptureMouse();
            fEle.Cursor = Cursors.Hand;
        }

        void Element_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isDragDropInEffect)
            {
                FrameworkElement ele = sender as FrameworkElement;
                isDragDropInEffect = false;
                ele.ReleaseMouseCapture();
            }
        }


        void SymbolIconEmoji_MouseDown(object sender, MouseButtonEventArgs e)
        {
            BeginFloatingBarDrag(ViewboxFloatingBar, e);
            SymbolIconEmoji.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Emoji;
        }

        void RestoreFloatingBarButton_MouseDown(object sender, MouseButtonEventArgs e)
            => BeginFloatingBarDrag(ViewboxFloatingBarRestore, e);

        private void BeginFloatingBarDrag(FrameworkElement target, MouseButtonEventArgs e)
        {
            floatingBarDragTarget = target;
            isDragDropInEffect = true;
            pos = e.GetPosition(null);
            downPos = e.GetPosition(null);
            GridForFloatingBarDraging.Visibility = Visibility.Visible;                // R3.5
        }

        void SymbolIconEmoji_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isDragDropInEffect) return;

            FrameworkElement target = floatingBarDragTarget ?? ViewboxFloatingBar;
            double xPos = e.GetPosition(null).X - pos.X + target.Margin.Left;
            double yPos = e.GetPosition(null).Y - pos.Y + target.Margin.Top;

            if (ReferenceEquals(target, ViewboxFloatingBarRestore))
                SetRestoreButtonPosition(xPos, yPos);
            else
                SetFloatingBarPosition(xPos, yPos);                                   // R3.2

            pos = e.GetPosition(null);
        }

        void SymbolIconEmoji_MouseUp(object sender, MouseButtonEventArgs e)
        {
            isDragDropInEffect = false;

            FrameworkElement target = floatingBarDragTarget;
            floatingBarDragTarget = null;

            GridForFloatingBarDraging.Visibility = Visibility.Collapsed;              // R3.5
            SymbolIconEmoji.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Emoji2;

            // Click == press aur release exactly same point par (existing rule).
            bool isClick = e is null
                           || (downPos.X == e.GetPosition(null).X && downPos.Y == e.GetPosition(null).Y);
            if (!isClick) return;                                                     // R3.3

            if (ReferenceEquals(target, ViewboxFloatingBarRestore) || isFloatingToolbarCollapsed)
            {
                RestoreFloatingToolbar();                                             // R2.1, R5.5
                return;
            }

            SetBorderFloatingBarMainControlsVisibility(!borderFloatingBarMainControlsVisibility);  // R5.1
        }

        bool borderFloatingBarMainControlsVisibility = true;
        void SetBorderFloatingBarMainControlsVisibility(bool isVisible, bool isAnimated = true)
        {
            // Collapsed_State me koi bhi "toolbar dikhao" request full restore ban jati hai (R5.5).
            if (isFloatingToolbarCollapsed && isVisible && !isRestoringFloatingToolbar)
            {
                RestoreFloatingToolbar(isAnimated);
                return;
            }

            // Collapsed_State me "toolbar chhupao" request sirf fold flag update karti hai;
            // koi animation nahi, kyunki parent already hidden hai. Restore hamesha unfold karta hai (R5.4).
            if (isFloatingToolbarCollapsed && !isVisible)
            {
                borderFloatingBarMainControlsVisibility = false;
                return;
            }

            // When "Keep Toolbar Unfolded" is enabled, never allow the toolbar to fold
            if (!isVisible && Settings.Appearance != null && Settings.Appearance.IsAlwaysUnfoldFloatingBar)
            {
                isVisible = true;
            }
            borderFloatingBarMainControlsVisibility = isVisible;
            if (!isVisible)
            {
                BorderFloatingBarMainControls.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(isAnimated ? 100 : 0))
                {
                    EasingFunction = new PowerEase() { Power = 4, EasingMode = EasingMode.EaseOut },
                });
                BorderFloatingBarMainControls.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(isAnimated ? 100 : 0)));
            }
            else
            {
                BorderFloatingBarMainControls.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(isAnimated ? 160 : 0))
                {
                    EasingFunction = new PowerEase() { Power = 4, EasingMode = EasingMode.EaseOut },
                });
                BorderFloatingBarMainControls.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(isAnimated ? 160 : 0)));
            }
        }

        #endregion


        private void GridPPTControlPrevious_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnPPTSlidesUp_Click(BtnPPTSlidesUp, null);
        }

        private void GridPPTControlNext_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnPPTSlidesDown_Click(BtnPPTSlidesDown, null);
        }

        private void ImagePPTControlEnd_MouseUp(object sender, MouseButtonEventArgs e)
        {
            BtnPPTSlideShowEnd_Click(BtnPPTSlideShowEnd, null);
        }

        #endregion

        #region Save & Open

        private void SymbolIconSaveStrokes_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender || inkCanvas.Visibility != Visibility.Visible) return;

            BorderTools.Visibility = Visibility.Collapsed;

            GridNotifications.Visibility = Visibility.Collapsed;

            SaveInkCanvasStrokes();
        }

        private void SaveInkCanvasStrokes(bool newNotice = true)
        {
            try
            {
                if (!Directory.Exists(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\Ink Canvas Strokes\User Saved"))
                {
                    Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\Ink Canvas Strokes\User Saved");
                }

                FileStream fs = new FileStream(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                    @"\Ink Canvas Strokes\User Saved\" + DateTime.Now.ToString("u").Replace(':', '-') + ".icstk", FileMode.Create); //Ink Canvas STroKes
                inkCanvas.Strokes.Save(fs);

                if (newNotice)
                {
                    ShowNotification("Ink saved to " + Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                        @"\Ink Canvas Strokes\User Saved\" + DateTime.Now.ToString("u").Replace(':', '-') + ".icstk");
                }
                else
                {
                    AppendNotification("Ink saved to " + Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                        @"\Ink Canvas Strokes\User Saved\" + DateTime.Now.ToString("u").Replace(':', '-') + ".icstk");
                }
            }
            catch
            {
                ShowNotification("Failed to save ink");
            }
        }

        private void SymbolIconPin_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _lockSmith = !_lockSmith;
            if (_lockSmith) LockSmithSymbol.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.UnPin;
            else LockSmithSymbol.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Pin;
        }

        private void SymbolIconOpenStrokes_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (lastBorderMouseDownObject != sender) return;
            BorderTools.Visibility = Visibility.Collapsed;

            OpenFileDialog openFileDialog = new OpenFileDialog();
            string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\Ink Canvas Strokes\User Saved";
            if (Directory.Exists(defaultFolderPath))
            {
                openFileDialog.InitialDirectory = defaultFolderPath;
            }
            openFileDialog.Title = "Open Ink File";
            openFileDialog.Filter = "Ink Canvas Strokes File (*.icstk)|*.icstk";
            if (openFileDialog.ShowDialog() == true)
            {
                LogHelper.WriteLogToFile(string.Format("Strokes Insert: Name: {0}", openFileDialog.FileName), LogHelper.LogType.Event);
                try
                {
                    var fileStreamHasNoStroke = false;
                    using (var fs = new FileStream(openFileDialog.FileName, FileMode.Open, FileAccess.Read))
                    {
                        var strokes = EffectPenFactory.Rehydrate(new StrokeCollection(fs));
                        fileStreamHasNoStroke = strokes.Count == 0;
                        if (!fileStreamHasNoStroke)
                        {
                            ClearStrokes(true);
                            timeMachine.ClearStrokeHistory();
                            inkCanvas.Strokes.Add(strokes);
                            LogHelper.NewLog(string.Format("Strokes Insert: Strokes Count: {0}", inkCanvas.Strokes.Count.ToString()));
                        }
                    }
                    if (fileStreamHasNoStroke)
                    {
                        using (var ms = new MemoryStream(File.ReadAllBytes(openFileDialog.FileName)))
                        {
                            ms.Seek(0, SeekOrigin.Begin);
                            var strokes = EffectPenFactory.Rehydrate(new StrokeCollection(ms));
                            ClearStrokes(true);
                            timeMachine.ClearStrokeHistory();
                            inkCanvas.Strokes.Add(strokes);
                            LogHelper.NewLog(string.Format("Strokes Insert (2): Strokes Count: {0}", strokes.Count.ToString()));
                        }
                    }

                    if (inkCanvas.Visibility != Visibility.Visible)
                    {
                        SymbolIconCursor_Click(sender, null);
                    }
                }
                catch
                {
                    ShowNotification("Failed to open ink");
                }
            }
        }



        #endregion

        #region Multi-finger Inking


        #endregion

    }

    #region Test for pen
    // A StylusPlugin that renders ink with a linear gradient brush effect.
    class CustomDynamicRenderer : DynamicRenderer
    {
        [ThreadStatic]
        static private Brush brush = null;

        [ThreadStatic]
        static private Pen pen = null;

        private Point prevPoint;

        protected override void OnStylusDown(RawStylusInput rawStylusInput)
        {
            // Allocate memory to store the previous point to draw from.
            prevPoint = new Point(double.NegativeInfinity, double.NegativeInfinity);
            base.OnStylusDown(rawStylusInput);
        }
        //protected override void OnDraw(System.Windows.Media.DrawingContext drawingContext, System.Windows.Input.StylusPointCollection stylusPoints, System.Windows.Media.Geometry geometry, System.Windows.Media.Brush fillBrush)
        //{


        //    ImageSource img = new BitmapImage(new Uri("pack://application:,,,/Resources/maobi.png"));

        //    //Previous point drawing.
        //    Point prevPoint = new Point(double.NegativeInfinity,
        //                                double.NegativeInfinity);


        //    var w = Global.StrokeWidth + 15;    //Actual brush size during output


        //    Point pt = new Point(0, 0);
        //    Vector v = new Vector();            //Distance from previous point to current point
        //    var subtractY = 0d;                 //Y offset from previous point at current point
        //    var subtractX = 0d;                 //X offset from previous point at current point
        //    var pointWidth = Global.StrokeWidth;
        //    double x = 0, y = 0;
        //    for (int i = 0; i < stylusPoints.Count; i++)
        //    {
        //        pt = (Point)stylusPoints[i];
        //        v = Point.Subtract(prevPoint, pt);

        //        Debug.WriteLine("X " + pt.X + "\t" + pt.Y);

        //        subtractY = (pt.Y - prevPoint.Y) / v.Length;    //Set XY offset to fill between two stylusPoints
        //        subtractX = (pt.X - prevPoint.X) / v.Length;

        //        if (w - v.Length < Global.StrokeWidth)          //Control brush size
        //        {
        //            pointWidth = Global.StrokeWidth;
        //        }
        //        else
        //        {
        //            pointWidth = w - v.Length;                  //The greater the distance between two points, the smaller the brush appears
        //        }


        //        for (double j = 0; j < v.Length; j = j + 1d)    //Fill between two stylusPoints
        //        {
        //            x = 0; y = 0;

        //            if (prevPoint.X == double.NegativeInfinity || prevPoint.Y == double.NegativeInfinity || double.PositiveInfinity == prevPoint.X || double.PositiveInfinity == prevPoint.Y)
        //            {
        //                y = pt.Y;
        //                x = pt.X;
        //            }
        //            else
        //            {
        //                y = prevPoint.Y + subtractY;
        //                x = prevPoint.X + subtractX;
        //            }

        //            drawingContext.DrawImage(img, new Rect(x - pointWidth / 2, y - pointWidth / 2, pointWidth, pointWidth));    //Draw brush image at current point
        //            prevPoint = new Point(x, y);


        //            if (double.IsNegativeInfinity(v.Length) || double.IsPositiveInfinity(v.Length))
        //            { break; }
        //        }
        //    }
        //    stylusPoints = null;
        //}
        protected override void OnDraw(DrawingContext drawingContext,
                                       StylusPointCollection stylusPoints,
                                       Geometry geometry, Brush fillBrush)
        {
            // Create a new Brush, if necessary.
            //brush ??= new LinearGradientBrush(Colors.Red, Colors.Blue, 20d);

            // Create a new Pen, if necessary.
            //pen ??= new Pen(brush, 2d);

            // Draw linear gradient ellipses between 
            // all the StylusPoints that have come in.
            for (int i = 0; i < stylusPoints.Count; i++)
            {
                Point pt = (Point)stylusPoints[i];
                Vector v = Point.Subtract(prevPoint, pt);

                // Only draw if we are at least 4 units away 
                // from the end of the last ellipse. Otherwise, 
                // we're just redrawing and wasting cycles.
                if (v.Length > 4)
                {
                    // Set the thickness of the stroke based 
                    // on how hard the user pressed.
                    double radius = stylusPoints[i].PressureFactor * 10d;
                    drawingContext.DrawEllipse(brush, pen, pt, radius, radius);
                    prevPoint = pt;
                }
            }
        }
    }
    public class Global
    {
        public static double StrokeWidth = 2.5;
    }
    public class CustomRenderingInkCanvas : InkCanvas
    {
        CustomDynamicRenderer customRenderer = new CustomDynamicRenderer();

        public CustomRenderingInkCanvas() : base()
        {
            // Use the custom dynamic renderer on the
            // custom InkCanvas.
            this.DynamicRenderer = customRenderer;
        }

        protected override void OnStrokeCollected(InkCanvasStrokeCollectedEventArgs e)
        {
            // Remove the original stroke and add a custom stroke.
            this.Strokes.Remove(e.Stroke);
            CustomStroke customStroke = new CustomStroke(e.Stroke.StylusPoints);
            this.Strokes.Add(customStroke);

            // Pass the custom stroke to base class' OnStrokeCollected method.
            InkCanvasStrokeCollectedEventArgs args =
                new InkCanvasStrokeCollectedEventArgs(customStroke);
            base.OnStrokeCollected(args);
        }
    }// A class for rendering custom strokes
    class CustomStroke : Stroke
    {
        Brush brush;
        Pen pen;

        public CustomStroke(StylusPointCollection stylusPoints)
            : base(stylusPoints)
        {
            // Create the Brush and Pen used for drawing.
            brush = new LinearGradientBrush(Colors.Red, Colors.Blue, 20d);
            pen = new Pen(brush, 2d);
        }
        //protected override void DrawCore(DrawingContext drawingContext, DrawingAttributes drawingAttributes)
        //{


        //            ImageSource img = new BitmapImage(new Uri("pack://application:,,,/Resources/maobi.png"));

        //    //Previous point drawing.
        //    Point prevPoint = new Point(double.NegativeInfinity,
        //                                double.NegativeInfinity);


        //    var w = Global.StrokeWidth + 15;    //Actual brush size during output


        //    Point pt = new Point(0, 0);
        //    Vector v = new Vector();            //Distance from previous point to current point
        //    var subtractY = 0d;                 //Y offset from previous point at current point
        //    var subtractX = 0d;                 //X offset from previous point at current point
        //    var pointWidth = Global.StrokeWidth;
        //    double x = 0, y = 0;
        //    for (int i = 0; i < stylusPoints.Count; i++)
        //    {
        //        pt = (Point)stylusPoints[i];
        //        v = Point.Subtract(prevPoint, pt);

        //        Debug.WriteLine("X " + pt.X + "\t" + pt.Y);

        //        subtractY = (pt.Y - prevPoint.Y) / v.Length;    //Set XY offset to fill between two stylusPoints
        //        subtractX = (pt.X - prevPoint.X) / v.Length;

        //        if (w - v.Length < Global.StrokeWidth)          //Control brush size
        //        {
        //            pointWidth = Global.StrokeWidth;
        //        }
        //        else
        //        {
        //            pointWidth = w - v.Length;                  //The greater the distance between two points, the smaller the brush appears
        //        }


        //        for (double j = 0; j < v.Length; j = j + 1d)    //Fill between two stylusPoints
        //        {
        //            x = 0; y = 0;

        //            if (prevPoint.X == double.NegativeInfinity || prevPoint.Y == double.NegativeInfinity || double.PositiveInfinity == prevPoint.X || double.PositiveInfinity == prevPoint.Y)
        //            {
        //                y = pt.Y;
        //                x = pt.X;
        //            }
        //            else
        //            {
        //                y = prevPoint.Y + subtractY;
        //                x = prevPoint.X + subtractX;
        //            }

        //            drawingContext.DrawImage(img, new Rect(x - pointWidth / 2, y - pointWidth / 2, pointWidth, pointWidth));    //Draw brush image at current point
        //            prevPoint = new Point(x, y);


        //            if (double.IsNegativeInfinity(v.Length) || double.IsPositiveInfinity(v.Length))
        //            { break; }
        //        }
        //    }
        //    stylusPoints = null;
        //}
        protected override void DrawCore(DrawingContext drawingContext,
                                         DrawingAttributes drawingAttributes)
        {
            // Allocate memory to store the previous point to draw from.
            Point prevPoint = new Point(double.NegativeInfinity,
                                        double.NegativeInfinity);

            // Draw linear gradient ellipses between
            // all the StylusPoints in the Stroke.
            for (int i = 0; i < this.StylusPoints.Count; i++)
            {
                Point pt = (Point)this.StylusPoints[i];
                Vector v = Point.Subtract(prevPoint, pt);

                // Only draw if we are at least 4 units away
                // from the end of the last ellipse. Otherwise,
                // we're just redrawing and wasting cycles.
                if (v.Length > 4)
                {
                    // Set the thickness of the stroke
                    // based on how hard the user pressed.
                    double radius = this.StylusPoints[i].PressureFactor * 10d;
                    drawingContext.DrawEllipse(brush, pen, pt, radius, radius);
                    prevPoint = pt;
                }
            }
        }
    }
    #endregion
}
