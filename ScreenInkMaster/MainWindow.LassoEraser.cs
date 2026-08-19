using ScreenInkMaster.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace ScreenInkMaster
{
    /// <summary>
    /// Lasso eraser: the user draws a loop and every stroke touching it is removed.
    /// This is the alternative to the Normal (point / stroke) eraser and is selected
    /// through <see cref="Canvas.EraserToolMode" />.
    ///
    /// The gesture is handled here rather than by InkCanvas because InkCanvas has no
    /// lasso-erase editing mode. While lasso is armed the canvas sits in
    /// <see cref="InkCanvasEditingMode.None" /> and this class owns the pointer.
    /// </summary>
    public partial class MainWindow
    {
        #region Eraser tool mode

        /// <summary>Eraser tool modes, matching <see cref="Canvas.EraserToolMode" />.</summary>
        private const int EraserToolModeNormal = 0;
        private const int EraserToolModeLasso = 1;

        /// <summary>True while the lasso eraser is the armed tool.</summary>
        private bool isLassoEraserArmed;

        private bool IsLassoEraserSelected =>
            Settings.Canvas != null && Settings.Canvas.EraserToolMode == EraserToolModeLasso;

        /// <summary>
        /// Arms the lasso eraser. The canvas stops collecting ink so a drag becomes a
        /// lasso instead of a stroke; the inverted stylus end is neutralised too, since
        /// its built-in erase would bypass the lasso entirely.
        /// </summary>
        private void ActivateLassoEraser()
        {
            CancelLasso();

            isLassoEraserArmed = true;
            forceEraser = true;
            drawingShapeMode = 0;

            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
            inkCanvas.UseCustomCursor = true;
            inkCanvas.Cursor = Cursors.Cross;

            // Selection and lasso erase would fight over the same drag.
            if (inkCanvas.GetSelectedStrokes().Count != 0)
            {
                inkCanvas.Select(new StrokeCollection());
            }

            SetEraserButtonTint(isLasso: true);
            CancelSingleFingerDragMode();
        }

        /// <summary>
        /// Disarms the lasso eraser. Called whenever another tool takes over, so a
        /// stale lasso can never swallow the next drag.
        /// </summary>
        private void DeactivateLassoEraser()
        {
            if (!isLassoEraserArmed) return;

            CancelLasso();
            isLassoEraserArmed = false;
            inkCanvas.UseCustomCursor = false;
            ApplyInvertedStylusEraserMode();
            ApplyPenCursor();
        }

        /// <summary>
        /// Leaves the lasso eraser because the user picked a drawing tool. Unlike
        /// <see cref="DeactivateLassoEraser" /> this also hands the canvas back to Ink,
        /// because lasso parks it at <see cref="InkCanvasEditingMode.None" /> and some
        /// colour paths never set an editing mode of their own. Without that the canvas
        /// would look like a pen but still refuse to draw.
        /// </summary>
        private void ExitLassoEraserForDrawing()
        {
            if (!isLassoEraserArmed) return;

            DeactivateLassoEraser();

            // Only claim the canvas when nothing else has, so this never overrides a
            // deliberate Select or a shape tool.
            if (inkCanvas != null && inkCanvas.EditingMode == InkCanvasEditingMode.None)
            {
                inkCanvas.EditingMode = InkCanvasEditingMode.Ink;
            }
        }

        /// <summary>
        /// Restores what the inverted (flipped) end of a pen does. WPF defaults
        /// <see cref="InkCanvas.EditingModeInverted" /> to EraseByStroke, which is what
        /// makes a tablet pen's eraser end and its mode button work. Lasso has to park
        /// it at None while armed, so it must be put back here or the pen's eraser end
        /// stays dead for the rest of the session.
        /// </summary>
        private void ApplyInvertedStylusEraserMode()
        {
            if (inkCanvas == null || Settings?.Canvas == null) return;

            if (IsLassoEraserSelected)
            {
                // The inverted tip is routed through the lasso stylus handlers instead.
                inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
                return;
            }

            var pointMode = forcePointEraser;
            if (Settings.Canvas.EraserType == 1) pointMode = true;
            if (Settings.Canvas.EraserType == 2) pointMode = false;

            inkCanvas.EditingModeInverted = pointMode
                ? InkCanvasEditingMode.EraseByPoint
                : InkCanvasEditingMode.EraseByStroke;
        }

        /// <summary>
        /// Colours the eraser icon so the armed tool is visible at a glance: blue for
        /// lasso, and the existing point/stroke tints for the normal eraser.
        /// </summary>
        private void SetEraserButtonTint(bool isLasso)
        {
            if (GeometryDrawingEraser == null) return;

            if (isLasso)
            {
                GeometryDrawingEraser.Brush = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7));
                return;
            }

            GeometryDrawingEraser.Brush = forcePointEraser
                ? new SolidColorBrush(Color.FromRgb(0x23, 0xA9, 0xF2))
                : new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66));
        }

        #endregion

        #region Eraser long press

        /// <summary>
        /// Matches the long-press delay already used by the pen colour buttons, so the
        /// toolbar behaves consistently.
        /// </summary>
        private const int EraserLongPressMs = 600;

        private System.Windows.Threading.DispatcherTimer eraserLongPressTimer;
        private bool isEraserLongPressed;

        /// <summary>
        /// Starts the long-press countdown while still forwarding the press to the
        /// shared press-feedback handler, so the button keeps its normal animation.
        /// </summary>
        private void EraserContainer_MouseDown(object sender, MouseButtonEventArgs e)
        {
            Border_MouseDown(sender, e);

            isEraserLongPressed = false;

            if (eraserLongPressTimer == null)
            {
                eraserLongPressTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(EraserLongPressMs)
                };
                eraserLongPressTimer.Tick += EraserLongPressTimer_Tick;
            }
            eraserLongPressTimer.Start();
        }

        private void EraserLongPressTimer_Tick(object sender, EventArgs e)
        {
            eraserLongPressTimer.Stop();
            isEraserLongPressed = true;

            HideSubPanels();
            SyncEraserModeUi();
            BorderEraserSettings.Visibility = Visibility.Visible;
            KeepPopOutInsideWindow(BorderEraserSettings);
        }

        /// <summary>
        /// Reports whether the press just ended was a long press, and clears the flag.
        /// Lets the release handler skip its normal action exactly once.
        /// </summary>
        private bool ConsumeEraserLongPress()
        {
            eraserLongPressTimer?.Stop();
            if (!isEraserLongPressed) return false;

            isEraserLongPressed = false;
            return true;
        }

        #endregion

        #region Eraser mode picker panel

        private void BorderEraserModeNormal_Click(object sender, RoutedEventArgs e)
        {
            Settings.Canvas.EraserToolMode = EraserToolModeNormal;
            SaveSettingsToFile();
            SyncEraserModeUi();

            BorderEraserSettings.Visibility = Visibility.Collapsed;
            DeactivateLassoEraser();
            ApplyInvertedStylusEraserMode();
            BtnErase_Click(BtnErase, null);
        }

        private void BorderEraserModeLasso_Click(object sender, RoutedEventArgs e)
        {
            Settings.Canvas.EraserToolMode = EraserToolModeLasso;
            SaveSettingsToFile();
            SyncEraserModeUi();

            BorderEraserSettings.Visibility = Visibility.Collapsed;
            ActivateLassoEraser();
        }

        /// <summary>
        /// Mirrors the saved eraser tool mode onto the picker panel and the settings
        /// combo box without re-entering their change handlers.
        /// </summary>
        private void SyncEraserModeUi()
        {
            var isLasso = IsLassoEraserSelected;

            // The highlight borders are the first child of each ClickSensitiveGrid.
            // They can't carry x:Name because ClickSensitiveGrid creates its own
            // namescope, so we access them by index.
            if (GridEraserModeNormal != null && GridEraserModeNormal.Children.Count > 0)
            {
                var highlight = GridEraserModeNormal.Children[0] as System.Windows.Controls.Border;
                if (highlight != null)
                    highlight.Visibility = isLasso ? Visibility.Collapsed : Visibility.Visible;
            }

            if (GridEraserModeLasso != null && GridEraserModeLasso.Children.Count > 0)
            {
                var highlight = GridEraserModeLasso.Children[0] as System.Windows.Controls.Border;
                if (highlight != null)
                    highlight.Visibility = isLasso ? Visibility.Visible : Visibility.Collapsed;
            }

            if (ComboBoxEraserToolMode != null
                && ComboBoxEraserToolMode.SelectedIndex != Settings.Canvas.EraserToolMode)
            {
                isSyncingEraserToolModeUi = true;
                try { ComboBoxEraserToolMode.SelectedIndex = Settings.Canvas.EraserToolMode; }
                finally { isSyncingEraserToolModeUi = false; }
            }
        }

        private bool isSyncingEraserToolModeUi;

        private void ComboBoxEraserToolMode_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!isLoaded || isSyncingEraserToolModeUi) return;

            Settings.Canvas.EraserToolMode = ComboBoxEraserToolMode.SelectedIndex;
            SaveSettingsToFile();
            SyncEraserModeUi();

            // The pen's inverted tip has to follow the chosen tool immediately, whether
            // or not the eraser is the tool currently in hand.
            ApplyInvertedStylusEraserMode();

            // Only retarget the live tool when the eraser is the current tool, so
            // changing this in Settings does not yank the user out of drawing.
            if (!forceEraser) return;

            if (IsLassoEraserSelected) ActivateLassoEraser();
            else
            {
                DeactivateLassoEraser();
                BtnErase_Click(BtnErase, null);
            }
        }

        #endregion

        #region Input hook-up

        /// <summary>
        /// Subscribes the pointer events the lasso needs that the XAML does not already
        /// route. Preview events are used so the lasso can claim a drag before InkCanvas
        /// or the gesture code interprets it. Mouse down/move/up, PreviewTouchDown and
        /// PreviewTouchUp are wired in XAML and call into this class directly.
        /// </summary>
        private void HookLassoEraserInput()
        {
            inkCanvas.PreviewStylusDown += (s, e) => TryLassoStylusDown(e);
            inkCanvas.PreviewStylusMove += (s, e) => TryLassoStylusMove(e);
            inkCanvas.PreviewStylusUp += (s, e) => TryLassoStylusUp(e);
            inkCanvas.PreviewTouchMove += (s, e) => TryLassoTouchMove(e);

            // Windows can revoke a capture (task switch, screen lock, palm rejection).
            // Dropping the loop is the safe response: erasing from a partial polygon
            // would delete strokes the user never enclosed.
            inkCanvas.LostMouseCapture += (s, e) =>
            {
                if (isDrawingLasso && lassoPointerSource == LassoPointerSource.Mouse) CancelLasso();
            };
            inkCanvas.LostStylusCapture += (s, e) =>
            {
                if (isDrawingLasso && lassoPointerSource == LassoPointerSource.Stylus) CancelLasso();
            };
            inkCanvas.LostTouchCapture += (s, e) =>
            {
                if (isDrawingLasso && lassoPointerSource == LassoPointerSource.Touch) CancelLasso();
            };
        }

        #endregion

        #region Lasso gesture state

        /// <summary>Which pointer kind owns the in-progress lasso.</summary>
        private enum LassoPointerSource
        {
            None = 0,
            Mouse = 1,
            Stylus = 2,
            Touch = 3
        }

        /// <summary>
        /// Minimum travel before a new lasso vertex is stored. Raw pointer streams
        /// deliver far more samples than the hit test needs, and thinning them keeps
        /// the point-in-polygon cost proportional to the loop, not the sample rate.
        /// </summary>
        private const double LassoMinimumPointDistance = 2.0;

        private readonly List<Point> lassoPoints = new List<Point>();
        private bool isDrawingLasso;
        private LassoPointerSource lassoPointerSource = LassoPointerSource.None;
        private int lassoPointerId = -1;

        #endregion

        #region Lasso lifecycle

        /// <summary>
        /// Starts a loop for a pointer whose eligibility the caller has already decided.
        /// The toolbar paths require the tool to be armed; the pen's inverted tip does
        /// not, so the arm check lives in the callers rather than here.
        /// </summary>
        private bool BeginLassoForPointer(Point point, LassoPointerSource source, int pointerId)
        {
            if (!IsFinitePoint(point)) return false;

            CancelLasso();

            lassoPoints.Clear();
            lassoPoints.Add(point);

            if (LassoEraserPreview != null)
            {
                LassoEraserPreview.Points.Clear();
                LassoEraserPreview.Points.Add(point);
                LassoEraserPreview.Visibility = Visibility.Visible;
            }

            lassoPointerSource = source;
            lassoPointerId = pointerId;
            isDrawingLasso = true;

            // A live selection would otherwise keep its cover grid over the canvas and
            // eat the drag we just claimed.
            if (inkCanvas.GetSelectedStrokes().Count != 0)
            {
                inkCanvas.Select(new StrokeCollection());
            }
            if (GridInkCanvasSelectionCover != null)
            {
                GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            }

            return true;
        }

        /// <summary>Toolbar-driven lasso start; requires the tool to be armed.</summary>
        private bool BeginLasso(Point point, LassoPointerSource source, int pointerId)
        {
            if (!isLassoEraserArmed) return false;
            return BeginLassoForPointer(point, source, pointerId);
        }

        private void AppendLassoPoint(Point point)
        {
            if (!isDrawingLasso || !IsFinitePoint(point)) return;

            var last = lassoPoints[lassoPoints.Count - 1];
            var dx = point.X - last.X;
            var dy = point.Y - last.Y;
            if (dx * dx + dy * dy < LassoMinimumPointDistance * LassoMinimumPointDistance) return;

            lassoPoints.Add(point);
            LassoEraserPreview?.Points.Add(point);
        }

        /// <summary>
        /// Closes the loop and erases every stroke it caught. A loop with no area
        /// (a tap or a straight drag) is discarded rather than erasing nothing
        /// noisily or, worse, erasing along a line.
        /// </summary>
        private void FinishLasso(Point releasePoint)
        {
            if (!isDrawingLasso) return;

            AppendLassoPoint(releasePoint);

            var polygon = lassoPoints.ToArray();
            var canErase = polygon.Length >= 3 && LassoEraserGeometry.HasUsableArea(polygon);

            ResetLassoInputState();

            if (!canErase) return;

            var lassoBounds = LassoEraserGeometry.GetBounds(polygon);
            var caught = new StrokeCollection();
            var indexMap = new Dictionary<Stroke, int>();

            var strokes = inkCanvas.Strokes;
            for (var i = 0; i < strokes.Count; i++)
            {
                var stroke = strokes[i];
                if (!LassoEraserGeometry.StrokeHasAnySampleInside(
                        EnumerateStrokePoints(stroke), stroke.GetBounds(), polygon, lassoBounds))
                {
                    continue;
                }

                caught.Add(stroke);
                indexMap[stroke] = i;
            }

            if (caught.Count == 0) return;

            // Remove without the generic stroke-change bookkeeping, then record one
            // lasso entry, so undo restores the whole loop as a single step.
            var previousCommitType = _currentCommitType;
            _currentCommitType = CommitReason.CodeInput;
            try
            {
                inkCanvas.Strokes.Remove(caught);
            }
            finally
            {
                _currentCommitType = previousCommitType;
            }

            timeMachine.CommitLassoEraseHistory(caught, indexMap);
        }

        private void CancelLasso()
        {
            if (!isDrawingLasso && lassoPoints.Count == 0) return;
            ResetLassoInputState();
        }

        private void ResetLassoInputState()
        {
            isDrawingLasso = false;
            lassoPointerSource = LassoPointerSource.None;
            lassoPointerId = -1;
            lassoPoints.Clear();

            if (LassoEraserPreview != null)
            {
                LassoEraserPreview.Points.Clear();
                LassoEraserPreview.Visibility = Visibility.Collapsed;
            }

            try
            {
                if (inkCanvas.IsMouseCaptured) inkCanvas.ReleaseMouseCapture();
                if (inkCanvas.IsStylusCaptured) inkCanvas.ReleaseStylusCapture();
                if (inkCanvas.AreAnyTouchesCaptured) inkCanvas.ReleaseAllTouchCaptures();
            }
            catch
            {
                // Releasing a capture that Windows already took back is harmless.
            }
        }

        #endregion

        #region Pointer entry points

        /// <summary>
        /// Handles a press for the lasso. Returns true when the lasso consumed the
        /// event, which tells the existing canvas handlers to stand down.
        /// </summary>
        private bool TryLassoMouseDown(MouseButtonEventArgs e)
        {
            if (!isLassoEraserArmed) return false;
            if (e.ChangedButton != MouseButton.Left) return false;
            // A stylus reports through the mouse channel too; let the stylus path own it.
            if (e.StylusDevice != null) return false;

            if (!BeginLasso(e.GetPosition(inkCanvas), LassoPointerSource.Mouse, 0)) return false;

            Mouse.Capture(inkCanvas, CaptureMode.Element);
            e.Handled = true;
            return true;
        }

        private bool TryLassoMouseMove(MouseEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Mouse) return false;

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                // Button released outside our capture; drop the loop rather than erase
                // from a half-recorded polygon.
                CancelLasso();
                return true;
            }

            AppendLassoPoint(e.GetPosition(inkCanvas));
            e.Handled = true;
            return true;
        }

        private bool TryLassoMouseUp(MouseButtonEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Mouse) return false;
            if (e.ChangedButton != MouseButton.Left) return false;

            var point = e.GetPosition(inkCanvas);
            e.Handled = true;
            FinishLasso(point);
            return true;
        }

        private bool TryLassoStylusDown(StylusDownEventArgs e)
        {
            // Touch also arrives as a stylus device; the touch path handles it.
            if (e.StylusDevice?.TabletDevice?.Type == TabletDeviceType.Touch) return false;

            // Flipping the pen over is the hardware way of asking for the eraser, so it
            // starts a lasso when lasso is the chosen eraser, even if the toolbar button
            // was never tapped. Without this the pen's eraser end would do nothing at
            // all in lasso mode, since EditingModeInverted is parked at None.
            var isHardwareEraser = e.StylusDevice != null && e.StylusDevice.Inverted;
            var allowed = IsLassoEraserSelected && (isHardwareEraser || isLassoEraserArmed);
            if (!allowed) return false;

            var id = e.StylusDevice?.Id ?? -1;
            if (!BeginLassoForPointer(e.GetPosition(inkCanvas), LassoPointerSource.Stylus, id)) return false;

            if (e.StylusDevice != null) e.StylusDevice.Capture(inkCanvas, CaptureMode.Element);
            else inkCanvas.CaptureStylus();

            e.Handled = true;
            return true;
        }

        private bool TryLassoStylusMove(StylusEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Stylus) return false;
            if ((e.StylusDevice?.Id ?? -1) != lassoPointerId) return false;

            AppendLassoPoint(e.GetPosition(inkCanvas));
            e.Handled = true;
            return true;
        }

        private bool TryLassoStylusUp(StylusEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Stylus) return false;
            if ((e.StylusDevice?.Id ?? -1) != lassoPointerId) return false;

            var point = e.GetPosition(inkCanvas);
            e.Handled = true;
            FinishLasso(point);
            return true;
        }

        private bool TryLassoTouchDown(TouchEventArgs e)
        {
            if (!isLassoEraserArmed || isDrawingLasso) return false;

            if (!BeginLasso(e.GetTouchPoint(inkCanvas).Position,
                    LassoPointerSource.Touch, e.TouchDevice.Id))
            {
                return false;
            }

            e.TouchDevice.Capture(inkCanvas);
            e.Handled = true;
            return true;
        }

        private bool TryLassoTouchMove(TouchEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Touch) return false;
            if (e.TouchDevice.Id != lassoPointerId) return false;

            AppendLassoPoint(e.GetTouchPoint(inkCanvas).Position);
            e.Handled = true;
            return true;
        }

        private bool TryLassoTouchUp(TouchEventArgs e)
        {
            if (!isDrawingLasso || lassoPointerSource != LassoPointerSource.Touch) return false;
            if (e.TouchDevice.Id != lassoPointerId) return false;

            var point = e.GetTouchPoint(inkCanvas).Position;
            e.Handled = true;
            FinishLasso(point);
            return true;
        }

        #endregion

        #region Helpers

        private static IEnumerable<Point> EnumerateStrokePoints(Stroke stroke)
        {
            foreach (var point in stroke.StylusPoints)
            {
                yield return point.ToPoint();
            }
        }

        /// <summary>
        /// Guards against NaN/Infinity coordinates, which some drivers emit on the
        /// first sample and which would poison the polygon maths.
        /// </summary>
        private static bool IsFinitePoint(Point point)
        {
            return !double.IsNaN(point.X) && !double.IsNaN(point.Y)
                   && !double.IsInfinity(point.X) && !double.IsInfinity(point.Y);
        }

        #endregion
    }
}
