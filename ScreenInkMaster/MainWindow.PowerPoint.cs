using ScreenInkMaster.Helpers;
using ScreenInkMaster.PowerPoint;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern;
using Application = System.Windows.Application;
using Path = System.IO.Path;

namespace ScreenInkMaster
{
    public partial class MainWindow
    {
        private readonly LateBoundPowerPointAutomation _powerPointAutomation = new LateBoundPowerPointAutomation();
        private readonly PowerPointStateTracker _powerPointStateTracker = new PowerPointStateTracker();

        public static bool IsShowingRestoreHiddenSlidesWindow = false;
        public static bool IsNotifyPreviousPageWindowShown = false;

        public static bool isWPSSupportOn => Settings.PowerPointSettings.IsSupportWPS;

        public static int slidescount = 0;

        private bool isPresentationHaveBlackSpace = false;
        private string pptName = null;
        private int currentShowPosition = -1;
        private int previousSlideID = 0;
        private MemoryStream[] memoryStreams = new MemoryStream[200];
        private bool isEnteredSlideShowEndEvent = false;
        private bool _isPptClickingBtnTurned = false;
        private bool _powerPointAttachUiInitialized;

        private void TimerCheckPPT_Elapsed(object sender, ElapsedEventArgs e)
        {
            if (IsShowingRestoreHiddenSlidesWindow)
            {
                return;
            }

            try
            {
                Process[] processes = Process.GetProcessesByName("wpp");
                if (processes.Length > 0 && !isWPSSupportOn)
                {
                    return;
                }

                PowerPointAutomationSnapshot snapshot = _powerPointAutomation.CaptureSnapshot();
                IReadOnlyList<PowerPointAutomationTransition> transitions = _powerPointStateTracker.Process(snapshot);

                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    foreach (PowerPointAutomationTransition transition in transitions)
                    {
                        switch (transition.Kind)
                        {
                            case PowerPointAutomationTransitionKind.Attached:
                                HandlePowerPointAttached(transition.Current);
                                break;
                            case PowerPointAutomationTransitionKind.SlideShowStarted:
                                HandlePowerPointSlideShowStarted(transition.Current);
                                break;
                            case PowerPointAutomationTransitionKind.SlideChanged:
                                HandlePowerPointSlideChanged(transition.Current);
                                break;
                            case PowerPointAutomationTransitionKind.SlideShowEnded:
                                HandlePowerPointSlideShowEnded(transition.Current);
                                break;
                            case PowerPointAutomationTransitionKind.PresentationClosed:
                                HandlePowerPointPresentationClosed(transition.Current);
                                break;
                            case PowerPointAutomationTransitionKind.Detached:
                                HandlePowerPointDetached();
                                break;
                        }
                    }

                    if (snapshot.IsAttached)
                    {
                        BtnPPTSlideShow.Visibility = Visibility.Visible;
                        if (snapshot.IsSlideShowRunning && snapshot.SlideCount > 0)
                        {
                            PptNavigationTextBlock.Text = $"{snapshot.CurrentSlideNumber}/{snapshot.SlideCount}";
                        }
                    }
                    else
                    {
                        BtnPPTSlideShow.Visibility = Visibility.Collapsed;
                    }
                }), DispatcherPriority.Normal);
            }
            catch
            {
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    BtnPPTSlideShow.Visibility = Visibility.Collapsed;
                }));
            }
        }

        private void BtnCheckPPT_Click(object sender, RoutedEventArgs e)
        {
            if (_powerPointAutomation.TryAttach())
            {
                PowerPointAutomationSnapshot snapshot = _powerPointAutomation.CaptureSnapshot();
                slidescount = snapshot.SlideCount;
                memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];
                StackPanelPPTControls.Visibility = Visibility.Visible;
            }
            else
            {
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

        private void HandlePowerPointAttached(PowerPointAutomationSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.IsAttached)
            {
                return;
            }

            slidescount = snapshot.SlideCount;
            memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];
            StackPanelPPTControls.Visibility = Visibility.Visible;

            if (_powerPointAttachUiInitialized)
            {
                return;
            }

            _powerPointAttachUiInitialized = true;

            if (Settings.PowerPointSettings.IsNotifyPreviousPage)
            {
                string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                                           @"\Screen Ink Master Strokes\Auto Saved\Presentations\";
                string folderPath = defaultFolderPath + snapshot.PresentationName + "_" + snapshot.SlideCount;
                if (File.Exists(folderPath + "/Position") && !IsNotifyPreviousPageWindowShown)
                {
                    if (int.TryParse(File.ReadAllText(folderPath + "/Position"), out var page))
                    {
                        IsNotifyPreviousPageWindowShown = true;
                        if (page > 0)
                        {
                            new YesOrNoNotificationWindow($"Last played at slide {page}, jump to it now?", () =>
                            {
                                _powerPointAutomation.TryGotoSlide(page);
                            }).ShowDialog();
                        }
                    }
                }
            }

            if (Settings.PowerPointSettings.IsNotifyHiddenPage && snapshot.HiddenSlides.Count > 0)
            {
                if (!IsShowingRestoreHiddenSlidesWindow)
                {
                    IsShowingRestoreHiddenSlidesWindow = true;
                    new YesOrNoNotificationWindow("Hidden slides detected in this presentation. Unhide them?",
                        () =>
                        {
                            foreach (int slideNumber in snapshot.HiddenSlides)
                            {
                                _powerPointAutomation.TryUnhideSlide(slideNumber);
                            }
                        }).ShowDialog();
                }
            }

            if (snapshot.IsSlideShowRunning)
            {
                HandlePowerPointSlideShowStarted(snapshot);
            }
        }

        private void HandlePowerPointSlideShowStarted(PowerPointAutomationSnapshot snapshot)
        {
            LogHelper.WriteLogToFile("PowerPoint Application Slide Show Begin", LogHelper.LogType.Event);
            if (currentMode == 1)
            {
                BtnSwitch_Click(null, null);
            }

            double screenRatio = SystemParameters.PrimaryScreenWidth / SystemParameters.PrimaryScreenHeight;
            if (Math.Abs(screenRatio - 16.0 / 9) <= -0.01 &&
                snapshot.SlideWidth > 0 &&
                snapshot.SlideHeight > 0 &&
                snapshot.SlideWidth / snapshot.SlideHeight < 1.65)
            {
                isPresentationHaveBlackSpace = true;
                if (BtnSwitchTheme.Content.ToString() == "Dark")
                {
                    BtnExit.Foreground = Brushes.White;
                    SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                    ThemeManager.Current.ApplicationTheme = ApplicationTheme.Dark;
                }
            }

            slidescount = snapshot.SlideCount;
            previousSlideID = 0;
            memoryStreams = new MemoryStream[Math.Max(200, slidescount + 2)];
            pptName = snapshot.PresentationName;
            LogHelper.NewLog("Name: " + snapshot.PresentationName);
            LogHelper.NewLog("Slides Count: " + slidescount.ToString());

            if (Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint)
            {
                string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                                             @"\Screen Ink Master Strokes\Auto Saved\Presentations\";
                string folder = defaultFolderPath + snapshot.PresentationName + "_" + snapshot.SlideCount;
                if (Directory.Exists(folder))
                {
                    LogHelper.WriteLogToFile("Found saved strokes", LogHelper.LogType.Trace);
                    FileInfo[] files = new DirectoryInfo(folder).GetFiles();
                    int count = 0;
                    foreach (FileInfo file in files)
                    {
                        if (file.Name != "Position")
                        {
                            int i = -1;
                            try
                            {
                                i = int.Parse(Path.GetFileNameWithoutExtension(file.Name));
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
                    ClearStrokes(true);
                    BtnSwitch.Content = "Board";
                    StackPanelPPTButtons.Visibility = Visibility.Visible;
                }
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
            }

            ClearStrokes(true);
            SetBorderFloatingBarMainControlsVisibility(true, false);
            BorderPenColorRed_MouseUp(BorderPenColorRed, null);

            if (!Settings.PowerPointSettings.IsShowCanvasAtNewSlideShow)
            {
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
            }

            isEnteredSlideShowEndEvent = false;
            PptNavigationTextBlock.Text = $"{snapshot.CurrentSlideNumber}/{snapshot.SlideCount}";
            LogHelper.NewLog("PowerPoint Slide Show Loading process complete");

            new Thread(new ThreadStart(() =>
            {
                Thread.Sleep(100);
                Application.Current.Dispatcher.Invoke(() =>
                {
                    SetFloatingBarPosition((SystemParameters.PrimaryScreenWidth - ViewboxFloatingBar.ActualWidth) / 2, SystemParameters.PrimaryScreenHeight - 60);
                });
            })).Start();
        }

        private void HandlePowerPointSlideShowEnded(PowerPointAutomationSnapshot snapshot)
        {
            IsNotifyPreviousPageWindowShown = false;
            LogHelper.WriteLogToFile("PowerPoint Slide Show End", LogHelper.LogType.Event);
            if (isEnteredSlideShowEndEvent)
            {
                LogHelper.WriteLogToFile("Detected previous entrance, returning");
                return;
            }

            isEnteredSlideShowEndEvent = true;
            if (Settings.PowerPointSettings.IsAutoSaveStrokesInPowerPoint && snapshot != null)
            {
                string defaultFolderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) +
                                           @"\Screen Ink Master Strokes\Auto Saved\Presentations\";
                string folderPath = defaultFolderPath + snapshot.PresentationName + "_" + snapshot.SlideCount;
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                try
                {
                    File.WriteAllText(folderPath + "/Position", previousSlideID.ToString());
                }
                catch
                {
                }

                try
                {
                    MemoryStream ms = new MemoryStream();
                    inkCanvas.Strokes.Save(ms);
                    ms.Position = 0;
                    memoryStreams[currentShowPosition] = ms;
                }
                catch
                {
                }

                for (int i = 1; i <= snapshot.SlideCount; i++)
                {
                    if (memoryStreams[i] != null)
                    {
                        try
                        {
                            if (memoryStreams[i].Length > 8)
                            {
                                byte[] srcBuf = new byte[memoryStreams[i].Length];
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

            isPresentationHaveBlackSpace = false;

            if (BtnSwitchTheme.Content.ToString() == "Dark")
            {
                BtnExit.Foreground = Brushes.Black;
                SymbolIconBtnColorBlackContent.Foreground = Brushes.White;
                ThemeManager.Current.ApplicationTheme = ApplicationTheme.Light;
            }

            BtnPPTSlideShow.Visibility = Visibility.Visible;
            BtnPPTSlideShowEnd.Visibility = Visibility.Collapsed;
            StackPanelPPTControls.Visibility = Visibility.Collapsed;
            ViewBoxStackPanelMain.Margin = new Thickness(10, 10, 10, 55);

            if (currentMode != 0)
            {
                currentMode = 0;
                GridBackgroundCover.Visibility = Visibility.Collapsed;
                ClearStrokes(true);
                BtnSwitch.Content = "Board";
                StackPanelPPTButtons.Visibility = Visibility.Visible;
            }

            ClearStrokes(true);

            if (Main_Grid.Background != Brushes.Transparent)
            {
                BtnHideInkCanvas_Click(BtnHideInkCanvas, null);
            }

            if (pointDesktop != new Point(-1, -1))
            {
                SetFloatingBarPosition(pointDesktop.X, pointDesktop.Y);
            }
        }

        private void HandlePowerPointSlideChanged(PowerPointAutomationSnapshot snapshot)
        {
            LogHelper.WriteLogToFile(string.Format("PowerPoint Next Slide (Slide {0})", snapshot.CurrentSlideNumber), LogHelper.LogType.Event);
            if (snapshot.CurrentSlideNumber == previousSlideID)
            {
                return;
            }

            MemoryStream ms = new MemoryStream();
            inkCanvas.Strokes.Save(ms);
            ms.Position = 0;
            if (previousSlideID >= 0 && previousSlideID < memoryStreams.Length)
            {
                memoryStreams[previousSlideID] = ms;
            }

            if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber &&
                Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint &&
                !_isPptClickingBtnTurned)
            {
                SaveScreenShot(true, snapshot.PresentationName + "/" + snapshot.CurrentSlideNumber);
            }

            _isPptClickingBtnTurned = false;
            ClearStrokes(true);
            timeMachine.ClearStrokeHistory();

            try
            {
                if (snapshot.CurrentSlideNumber >= 0 &&
                    snapshot.CurrentSlideNumber < memoryStreams.Length &&
                    memoryStreams[snapshot.CurrentSlideNumber] != null &&
                    memoryStreams[snapshot.CurrentSlideNumber].Length > 0)
                {
                    inkCanvas.Strokes.Add(new StrokeCollection(memoryStreams[snapshot.CurrentSlideNumber]));
                }

                currentShowPosition = snapshot.CurrentSlideNumber;
            }
            catch
            {
            }

            PptNavigationTextBlock.Text = $"{snapshot.CurrentSlideNumber}/{snapshot.SlideCount}";
            previousSlideID = snapshot.CurrentSlideNumber;
        }

        private void HandlePowerPointPresentationClosed(PowerPointAutomationSnapshot snapshot)
        {
            _powerPointAttachUiInitialized = false;
            _powerPointAutomation.Detach();
            _powerPointStateTracker.Reset();
            BtnPPTSlideShowEnd.Visibility = Visibility.Collapsed;
        }

        private void HandlePowerPointDetached()
        {
            _powerPointAttachUiInitialized = false;
            BtnPPTSlideShowEnd.Visibility = Visibility.Collapsed;
        }

        private void BtnPPTSlidesUp_Click(object sender, RoutedEventArgs e)
        {
            if (currentMode == 1)
            {
                GridBackgroundCover.Visibility = Visibility.Collapsed;
                currentMode = 0;
            }

            _isPptClickingBtnTurned = true;
            PowerPointAutomationSnapshot snapshot = _powerPointAutomation.CaptureSnapshot();
            if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber &&
                Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint)
            {
                SaveScreenShot(true, snapshot.PresentationName + "/" + snapshot.CurrentSlideNumber);
            }

            new Thread(new ThreadStart(() =>
            {
                if (!_powerPointAutomation.TryPreviousSlide())
                {
                    Application.Current.Dispatcher.Invoke(() => StackPanelPPTControls.Visibility = Visibility.Collapsed);
                }
            })).Start();
        }

        private void BtnPPTSlidesDown_Click(object sender, RoutedEventArgs e)
        {
            if (currentMode == 1)
            {
                GridBackgroundCover.Visibility = Visibility.Collapsed;
                currentMode = 0;
            }

            _isPptClickingBtnTurned = true;
            PowerPointAutomationSnapshot snapshot = _powerPointAutomation.CaptureSnapshot();
            if (inkCanvas.Strokes.Count > Settings.Automation.MinimumAutomationStrokeNumber &&
                Settings.PowerPointSettings.IsAutoSaveScreenShotInPowerPoint)
            {
                SaveScreenShot(true, snapshot.PresentationName + "/" + snapshot.CurrentSlideNumber);
            }

            new Thread(new ThreadStart(() =>
            {
                if (!_powerPointAutomation.TryNextSlide())
                {
                    Application.Current.Dispatcher.Invoke(() => StackPanelPPTControls.Visibility = Visibility.Collapsed);
                }
            })).Start();
        }

        private async void PPTNavigationBtn_Click(object sender, MouseButtonEventArgs e)
        {
            Main_Grid.Background = new SolidColorBrush(StringToColor("#01FFFFFF"));
            BtnHideInkCanvas_Click(sender, e);
            _powerPointAutomation.TryShowSlideNavigation();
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
            new Thread(new ThreadStart(() => _powerPointAutomation.TryStartSlideShow())).Start();
        }

        private void BtnPPTSlideShowEnd_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                try
                {
                    PowerPointAutomationSnapshot snapshot = _powerPointAutomation.CaptureSnapshot();
                    MemoryStream ms = new MemoryStream();
                    inkCanvas.Strokes.Save(ms);
                    ms.Position = 0;
                    if (snapshot.CurrentSlideNumber >= 0 && snapshot.CurrentSlideNumber < memoryStreams.Length)
                    {
                        memoryStreams[snapshot.CurrentSlideNumber] = ms;
                    }

                    timeMachine.ClearStrokeHistory();
                    IsNotifyPreviousPageWindowShown = false;
                }
                catch
                {
                }
            });

            new Thread(new ThreadStart(() => _powerPointAutomation.TryExitSlideShow())).Start();
        }
    }
}
