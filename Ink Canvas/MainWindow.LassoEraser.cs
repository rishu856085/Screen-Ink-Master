using Ink_Canvas.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Ink_Canvas
{
    public partial class MainWindow
    {
        private enum EraserToolMode
        {
            Normal = 0,
            Lasso = 1
        }

        private enum LassoPointerSource
        {
            None = 0,
            Mouse = 1,
            Stylus = 2,
            Touch = 3
        }

        private const double LassoMinimumPointDistance = 2.0;
        private readonly List<Point> _eraserLassoPoints = new List<Point>();
        private bool _isLassoEraserToolActive;
        private bool _isDrawingEraserLasso;
        private LassoPointerSource _eraserLassoPointerSource = LassoPointerSource.None;
        private int _eraserLassoPointerId = -1;

        private EraserToolMode SelectedEraserToolMode
        {
            get
            {
                if (Settings?.Canvas == null) return EraserToolMode.Normal;
                return Settings.Canvas.EraserToolMode == (int)EraserToolMode.Lasso
                    ? EraserToolMode.Lasso
                    : EraserToolMode.Normal;
            }
        }

        private bool IsToolbarLassoEraserReady =>
            SelectedEraserToolMode == EraserToolMode.Lasso &&
            _isLassoEraserToolActive &&
            drawingShapeMode == 0 &&
            inkCanvas != null &&
            inkCanvas.Visibility == Visibility.Visible &&
            inkCanvas.IsHitTestVisible;

        private void InitializeLassoEraserFromSettings()
        {
            if (Settings.Canvas == null) Settings.Canvas = new Ink_Canvas.Canvas();
            Settings.Canvas.EraserToolMode = Settings.Canvas.EraserToolMode == 1 ? 1 : 0;
            _isLassoEraserToolActive = false;
            CancelEraserLassoGesture();
            SyncEraserModeChooserVisuals();
            ApplyInvertedStylusEraserMode();
        }

        private const double EraserChooserWidth = 220;
        private const double EraserChooserHeight = 132;

        private void PrepareCanvasForShapeDrawing()
        {
            CancelEraserLassoGesture();
            CloseEraserChooser();
            _isLassoEraserToolActive = false;

            forceEraser = true;

            if (inkCanvas != null)
            {
                inkCanvas.EndWetInkPreview();
                inkCanvas.EditingMode = InkCanvasEditingMode.None;
                inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
            }

            if (ImageEraser != null)
                ImageEraser.Visibility = Visibility.Visible;

            SyncEraserModeChooserVisuals();
            ApplyInvertedStylusEraserMode();
        }

        private void EnsureShapeDrawingEditingMode()
        {
            if (inkCanvas == null || drawingShapeMode == 0) return;
            if (inkCanvas.EditingMode == InkCanvasEditingMode.None ||
                inkCanvas.EditingMode == InkCanvasEditingMode.Select)
                return;

            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
        }

        private void ShowEraserChooser(FrameworkElement placementTarget)
        {
            CancelEraserLassoGesture();
            SyncEraserModeChooserVisuals();

            if (BorderEraserChooser != null &&
                BorderEraserChooser.Visibility == Visibility.Visible)
            {
                CloseEraserChooser();
                return;
            }

            CloseEraserChooser();
            HideSubPanelsExceptEraser();
            FrameworkElement anchor = placementTarget ?? EraserContainer;
            if (GridEraserChooserDismiss != null)
                GridEraserChooserDismiss.Visibility = Visibility.Visible;
            if (BorderEraserChooser != null)
                BorderEraserChooser.Visibility = Visibility.Visible;

            // Position after the chooser is visible so ActualWidth/Height are valid.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                PositionEraserChooser(anchor);
            }), DispatcherPriority.Loaded);
        }

        private void PositionEraserChooser(FrameworkElement anchor)
        {
            if (BorderEraserChooser == null || Main_Grid == null) return;
            if (anchor == null || anchor.ActualWidth <= 0 || anchor.ActualHeight <= 0)
                anchor = EraserContainer;
            if (anchor == null) return;

            try
            {
                GeneralTransform transform = anchor.TransformToAncestor(Main_Grid);
                Point anchorTopLeft = transform.Transform(new Point(0, 0));
                double anchorWidth = Math.Max(anchor.ActualWidth, 1);
                double anchorHeight = Math.Max(anchor.ActualHeight, 1);

                double left = anchorTopLeft.X + (anchorWidth - EraserChooserWidth) / 2;
                double top = anchorTopLeft.Y - EraserChooserHeight - 8;
                if (top < 8)
                    top = anchorTopLeft.Y + anchorHeight + 8;

                BorderEraserChooser.HorizontalAlignment = HorizontalAlignment.Left;
                BorderEraserChooser.VerticalAlignment = VerticalAlignment.Top;
                BorderEraserChooser.Margin = new Thickness(left, top, 0, 0);
            }
            catch
            {
                BorderEraserChooser.HorizontalAlignment = HorizontalAlignment.Center;
                BorderEraserChooser.VerticalAlignment = VerticalAlignment.Top;
                BorderEraserChooser.Margin = new Thickness(0, 60, 0, 0);
            }
        }

        private void CloseEraserChooser()
        {
            if (BorderEraserChooser != null)
                BorderEraserChooser.Visibility = Visibility.Collapsed;
            if (GridEraserChooserDismiss != null)
                GridEraserChooserDismiss.Visibility = Visibility.Collapsed;
        }

        private void EraserChooserDismiss_MouseDown(object sender, MouseButtonEventArgs e)
        {
            CloseEraserChooser();
            e.Handled = true;
        }

        private void HideSubPanelsExceptEraser()
        {
            if (BorderDrawShape != null) BorderDrawShape.Visibility = Visibility.Collapsed;
            if (BorderClearInDelete != null) BorderClearInDelete.Visibility = Visibility.Collapsed;
            if (BorderTools != null) BorderTools.Visibility = Visibility.Collapsed;
            if (BorderLaserPointerSettings != null) BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
        }

        private void ChooseNormalEraser_Click(object sender, RoutedEventArgs e)
        {
            SelectEraserToolMode(EraserToolMode.Normal, true);
        }

        private void ChooseLassoEraser_Click(object sender, RoutedEventArgs e)
        {
            SelectEraserToolMode(EraserToolMode.Lasso, true);
        }

        private void SelectEraserToolMode(EraserToolMode mode, bool activate)
        {
            CancelEraserLassoGesture();
            Settings.Canvas.EraserToolMode = (int)mode;
            CloseEraserChooser();
            SyncEraserModeChooserVisuals();
            ApplyInvertedStylusEraserMode();
            SaveSettingsToFile();

            if (!activate) return;
            if (mode == EraserToolMode.Lasso)
                ActivateLassoEraserTool();
            else
                ActivateNormalEraserTool();
        }

        private void ActivateSelectedEraserTool()
        {
            if (SelectedEraserToolMode == EraserToolMode.Lasso)
                ActivateLassoEraserTool();
            else
                ActivateNormalEraserTool();
        }

        private void ActivateNormalEraserTool()
        {
            CancelEraserLassoGesture();
            _isLassoEraserToolActive = false;
            forceEraser = true;
            forcePointEraser = !forcePointEraser;

            switch (Settings.Canvas.EraserType)
            {
                case 1:
                    forcePointEraser = true;
                    break;
                case 2:
                    forcePointEraser = false;
                    break;
            }

            inkCanvas.EraserShape = forcePointEraser
                ? new EllipseStylusShape(50, 50)
                : new EllipseStylusShape(5, 5);
            inkCanvas.EditingMode = forcePointEraser
                ? InkCanvasEditingMode.EraseByPoint
                : InkCanvasEditingMode.EraseByStroke;
            drawingShapeMode = 0;
            inkCanvas.IsManipulationEnabled = true;
            GeometryDrawingEraser.Brush = forcePointEraser
                ? new SolidColorBrush(Color.FromRgb(0x23, 0xA9, 0xF2))
                : new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66));
            ImageEraser.Visibility = Visibility.Collapsed;
            ApplyInvertedStylusEraserMode();
            inkCanvas_EditingModeChanged(inkCanvas, null);
            CancelSingleFingerDragMode();
            SyncEraserModeChooserVisuals();
        }

        private void ActivateLassoEraserTool()
        {
            CancelEraserLassoGesture();
            _isLassoEraserToolActive = true;
            forceEraser = true;
            drawingShapeMode = 0;
            inkCanvas.IsManipulationEnabled = true;
            inkCanvas.EditingMode = InkCanvasEditingMode.None;
            inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
            GeometryDrawingEraser.Brush = new SolidColorBrush(Color.FromRgb(0x23, 0xA9, 0xF2));
            ImageEraser.Visibility = Visibility.Collapsed;
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            if (inkCanvas.GetSelectedStrokes().Count != 0)
                inkCanvas.Select(new StrokeCollection());
            CancelSingleFingerDragMode();
            ApplyPenCursor();
            SyncEraserModeChooserVisuals();
        }

        private void DeactivateLassoEraserTool()
        {
            _isLassoEraserToolActive = false;
            CancelEraserLassoGesture();
            CloseEraserChooser();
            SyncEraserModeChooserVisuals();
            ApplyInvertedStylusEraserMode();
            ApplyPenCursor();
        }

        private void ApplyInvertedStylusEraserMode()
        {
            if (inkCanvas == null || Settings?.Canvas == null) return;

            if (SelectedEraserToolMode == EraserToolMode.Lasso)
            {
                // The inverted pen is handled by the lasso preview stylus events.
                inkCanvas.EditingModeInverted = InkCanvasEditingMode.None;
                return;
            }

            bool pointMode = forcePointEraser;
            if (Settings.Canvas.EraserType == 1) pointMode = true;
            if (Settings.Canvas.EraserType == 2) pointMode = false;
            inkCanvas.EditingModeInverted = pointMode
                ? InkCanvasEditingMode.EraseByPoint
                : InkCanvasEditingMode.EraseByStroke;
        }

        private void SyncEraserModeChooserVisuals()
        {
            bool lasso = SelectedEraserToolMode == EraserToolMode.Lasso;
            var normalVisibility = lasso ? Visibility.Hidden : Visibility.Visible;
            var lassoVisibility = lasso ? Visibility.Visible : Visibility.Hidden;

            if (TextNormalEraserCheck != null)
                TextNormalEraserCheck.Visibility = normalVisibility;
            if (TextLassoEraserCheck != null)
                TextLassoEraserCheck.Visibility = lassoVisibility;
            if (BorderEraserModeBadge != null)
                BorderEraserModeBadge.Visibility = lasso ? Visibility.Visible : Visibility.Collapsed;

            if (EraserContainer == null || BtnErase == null) return;

            string text = lasso ? "Lasso Eraser" : "Normal Eraser";
            EraserContainer.ToolTip = text + " - click to choose eraser mode";
            BtnErase.ToolTip = text + " - click to choose eraser mode";
            BtnErase.Content = text;
        }

        private bool BeginEraserLasso(Point point, LassoPointerSource source, int pointerId)
        {
            if (!IsFinite(point)) return false;

            CancelEraserLassoGesture();
            _eraserLassoPoints.Clear();
            _eraserLassoPoints.Add(point);
            LassoEraserPreview.Points.Clear();
            LassoEraserPreview.Points.Add(point);
            LassoEraserPreview.Visibility = Visibility.Visible;
            _eraserLassoPointerSource = source;
            _eraserLassoPointerId = pointerId;
            _isDrawingEraserLasso = true;

            if (inkCanvas.GetSelectedStrokes().Count != 0)
                inkCanvas.Select(new StrokeCollection());
            GridInkCanvasSelectionCover.Visibility = Visibility.Collapsed;
            ApplyPenCursor();
            return true;
        }

        private bool AppendEraserLassoPoint(Point point)
        {
            if (!_isDrawingEraserLasso || !IsFinite(point)) return false;
            Point last = _eraserLassoPoints[_eraserLassoPoints.Count - 1];
            double dx = point.X - last.X;
            double dy = point.Y - last.Y;
            if (dx * dx + dy * dy < LassoMinimumPointDistance * LassoMinimumPointDistance)
                return false;

            _eraserLassoPoints.Add(point);
            LassoEraserPreview.Points.Add(point);
            return true;
        }

        private void FinishEraserLasso(Point releasePoint)
        {
            if (!_isDrawingEraserLasso) return;
            AppendEraserLassoPoint(releasePoint);

            var polygon = _eraserLassoPoints.ToArray();
            bool canErase = polygon.Length >= 3 && LassoEraserGeometry.HasUsableArea(polygon);

            ResetEraserLassoInputState(releaseCapture: true);

            if (!canErase)
            {
                ApplyPenCursor();
                return;
            }

            Rect lassoBounds = LassoEraserGeometry.GetBounds(polygon);
            var removed = new List<IndexedStrokeSnapshot>();
            StrokeCollection strokes = inkCanvas.Strokes;

            // Stable snapshot: never remove from the live collection while scanning it.
            for (int i = 0; i < strokes.Count; i++)
            {
                Stroke stroke = strokes[i];
                if (LassoEraserGeometry.StrokeHasAnySampleInside(
                        EnumerateStrokePoints(stroke), stroke.GetBounds(), polygon, lassoBounds))
                {
                    removed.Add(new IndexedStrokeSnapshot(stroke, i));
                }
            }

            if (removed.Count == 0)
            {
                ApplyPenCursor();
                return;
            }

            CommitReason previousCommitType = _currentCommitType;
            _currentCommitType = CommitReason.CodeInput;
            try
            {
                var strokesToRemove = new StrokeCollection();
                foreach (IndexedStrokeSnapshot snapshot in removed.OrderBy(item => item.Index))
                {
                    if (inkCanvas.Strokes.Contains(snapshot.Stroke))
                        strokesToRemove.Add(snapshot.Stroke);
                }
                if (strokesToRemove.Count != 0)
                    inkCanvas.Strokes.Remove(strokesToRemove);
            }
            finally
            {
                _currentCommitType = previousCommitType;
            }

            timeMachine.CommitStrokeLassoEraseHistory(removed);
            ApplyPenCursor();
        }

        private static IEnumerable<Point> EnumerateStrokePoints(Stroke stroke)
        {
            foreach (StylusPoint point in stroke.StylusPoints)
                yield return point.ToPoint();
        }

        private void CancelEraserLassoGesture()
        {
            // Shape drawing and lasso share WPF's promoted stylus-to-mouse route.
            // Always clear the legacy shape pointer latch when lasso is cancelled,
            // otherwise pen hover can be mistaken for a still-pressed mouse button.
            ResetLegacyShapePointerState(removeTransientShapePreview: true);
            ResetEraserLassoInputState(releaseCapture: true);
            ApplyPenCursor();
        }

        private void ResetEraserLassoInputState(bool releaseCapture)
        {
            // A handled StylusUp does not guarantee that the promoted MouseUp reaches
            // inkCanvas_MouseUp, so clear this shared legacy latch here as well.
            isMouseDown = false;
            _isDrawingEraserLasso = false;
            _eraserLassoPointerSource = LassoPointerSource.None;
            _eraserLassoPointerId = -1;
            _eraserLassoPoints.Clear();

            if (LassoEraserPreview != null)
            {
                LassoEraserPreview.Points.Clear();
                LassoEraserPreview.Visibility = Visibility.Collapsed;
            }

            if (!releaseCapture || inkCanvas == null) return;
            try
            {
                if (inkCanvas.IsMouseCaptured) inkCanvas.ReleaseMouseCapture();
                if (inkCanvas.IsStylusCaptured) inkCanvas.ReleaseStylusCapture();
                if (inkCanvas.AreAnyTouchesCaptured) inkCanvas.ReleaseAllTouchCaptures();
            }
            catch { }
        }

        /// <summary>
        /// Clears the legacy shape mouse latch and, when requested, removes only an
        /// uncommitted shape preview. This is intentionally separate from normal shape
        /// completion so a committed/auto-selected shape is never deleted.
        /// </summary>
        private void ResetLegacyShapePointerState(bool removeTransientShapePreview)
        {
            isMouseDown = false;

            if (!removeTransientShapePreview ||
                _currentCommitType != CommitReason.ShapeDrawing ||
                inkCanvas == null)
            {
                return;
            }

            CommitReason previousCommitType = _currentCommitType;
            try
            {
                _currentCommitType = CommitReason.CodeInput;
                var transientStrokes = new StrokeCollection();

                if (lastTempStroke != null && inkCanvas.Strokes.Contains(lastTempStroke))
                    transientStrokes.Add(lastTempStroke);

                if (lastTempStrokeCollection != null)
                {
                    foreach (Stroke stroke in lastTempStrokeCollection)
                    {
                        if (stroke != null &&
                            inkCanvas.Strokes.Contains(stroke) &&
                            !transientStrokes.Contains(stroke))
                        {
                            transientStrokes.Add(stroke);
                        }
                    }
                }

                if (transientStrokes.Count != 0)
                    inkCanvas.Strokes.Remove(transientStrokes);
            }
            finally
            {
                lastTempStroke = null;
                lastTempStrokeCollection = null;
                _currentCommitType = previousCommitType == CommitReason.ShapeDrawing
                    ? CommitReason.UserInput
                    : previousCommitType;
            }
        }

        /// <summary>
        /// WPF promotes pen events to mouse events. While lasso owns a stylus sequence,
        /// those mouse echoes must never arm or complete the legacy shape state machine.
        /// The inverted-tip clause also covers the final promoted MouseUp after lasso
        /// state has already been cleared by StylusUp.
        /// </summary>
        private bool ShouldSuppressPromotedMouseForLasso(MouseEventArgs e)
        {
            StylusDevice stylus = e?.StylusDevice;
            if (stylus == null) return false;

            return _isDrawingEraserLasso ||
                   _eraserLassoPointerSource == LassoPointerSource.Stylus ||
                   IsToolbarLassoEraserReady ||
                   (SelectedEraserToolMode == EraserToolMode.Lasso && stylus.Inverted);
        }

        private static bool IsFinite(Point point)
        {
            return !double.IsNaN(point.X) && !double.IsNaN(point.Y) &&
                   !double.IsInfinity(point.X) && !double.IsInfinity(point.Y);
        }

        private bool TryHandleLassoMouseDown(MouseButtonEventArgs e)
        {
            if (e == null || e.ChangedButton != MouseButton.Left || e.StylusDevice != null)
                return false;
            if (!IsToolbarLassoEraserReady) return false;
            if (!BeginEraserLasso(e.GetPosition(inkCanvas), LassoPointerSource.Mouse, 0))
                return false;

            Mouse.Capture(inkCanvas, CaptureMode.Element);
            e.Handled = true;
            return true;
        }

        private bool TryHandleLassoMouseMove(MouseEventArgs e)
        {
            if (!_isDrawingEraserLasso || _eraserLassoPointerSource != LassoPointerSource.Mouse)
                return false;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                CancelEraserLassoGesture();
                return true;
            }

            AppendEraserLassoPoint(e.GetPosition(inkCanvas));
            e.Handled = true;
            return true;
        }

        private bool TryHandleLassoMouseUp(MouseButtonEventArgs e)
        {
            if (e == null || !_isDrawingEraserLasso ||
                _eraserLassoPointerSource != LassoPointerSource.Mouse ||
                e.ChangedButton != MouseButton.Left)
                return false;

            Point point = e.GetPosition(inkCanvas);
            e.Handled = true;
            FinishEraserLasso(point);
            return true;
        }

        private void inkCanvas_PreviewStylusDown_LassoEraser(object sender, StylusDownEventArgs e)
        {
            if (e.StylusDevice?.TabletDevice?.Type == TabletDeviceType.Touch) return;

            bool hardwareEraser = e.StylusDevice != null && e.StylusDevice.Inverted;
            bool allowed = SelectedEraserToolMode == EraserToolMode.Lasso &&
                           (hardwareEraser || IsToolbarLassoEraserReady);
            if (!allowed) return;

            int id = e.StylusDevice?.Id ?? -1;
            if (!BeginEraserLasso(e.GetPosition(inkCanvas), LassoPointerSource.Stylus, id))
                return;

            if (e.StylusDevice != null)
                e.StylusDevice.Capture(inkCanvas, CaptureMode.Element);
            else
                inkCanvas.CaptureStylus();
            e.Handled = true;
        }

        private void inkCanvas_PreviewStylusMove_LassoEraser(object sender, StylusEventArgs e)
        {
            if (!_isDrawingEraserLasso || _eraserLassoPointerSource != LassoPointerSource.Stylus)
                return;
            if ((e.StylusDevice?.Id ?? -1) != _eraserLassoPointerId) return;

            AppendEraserLassoPoint(e.GetPosition(inkCanvas));
            e.Handled = true;
        }

        private void inkCanvas_PreviewStylusUp_LassoEraser(object sender, StylusEventArgs e)
        {
            if (!_isDrawingEraserLasso || _eraserLassoPointerSource != LassoPointerSource.Stylus)
                return;
            if ((e.StylusDevice?.Id ?? -1) != _eraserLassoPointerId) return;

            Point point = e.GetPosition(inkCanvas);
            e.Handled = true;
            FinishEraserLasso(point);
        }

        private bool TryHandleLassoTouchDown(TouchEventArgs e)
        {
            if (e == null || !IsToolbarLassoEraserReady) return false;
            if (_isDrawingEraserLasso) return false;
            if (!BeginEraserLasso(e.GetTouchPoint(inkCanvas).Position,
                    LassoPointerSource.Touch, e.TouchDevice.Id))
                return false;

            e.TouchDevice.Capture(inkCanvas);
            e.Handled = true;
            return true;
        }

        private void inkCanvas_PreviewTouchMove_LassoEraser(object sender, TouchEventArgs e)
        {
            if (!_isDrawingEraserLasso || _eraserLassoPointerSource != LassoPointerSource.Touch)
                return;
            if (e.TouchDevice.Id != _eraserLassoPointerId) return;

            AppendEraserLassoPoint(e.GetTouchPoint(inkCanvas).Position);
            e.Handled = true;
        }

        private bool TryHandleLassoTouchUp(TouchEventArgs e)
        {
            if (e == null || !_isDrawingEraserLasso ||
                _eraserLassoPointerSource != LassoPointerSource.Touch ||
                e.TouchDevice.Id != _eraserLassoPointerId)
                return false;

            Point point = e.GetTouchPoint(inkCanvas).Position;
            e.Handled = true;
            FinishEraserLasso(point);
            return true;
        }

        private void inkCanvas_LostMouseCapture_LassoEraser(object sender, MouseEventArgs e)
        {
            if (_isDrawingEraserLasso && _eraserLassoPointerSource == LassoPointerSource.Mouse)
                CancelEraserLassoGesture();
            else
                ResetLegacyShapePointerState(removeTransientShapePreview: true);
        }

        private void inkCanvas_LostStylusCapture_LassoEraser(object sender, StylusEventArgs e)
        {
            if (_isDrawingEraserLasso && _eraserLassoPointerSource == LassoPointerSource.Stylus)
                CancelEraserLassoGesture();
        }

        private void inkCanvas_LostTouchCapture_LassoEraser(object sender, TouchEventArgs e)
        {
            if (_isDrawingEraserLasso && _eraserLassoPointerSource == LassoPointerSource.Touch)
                CancelEraserLassoGesture();
        }

        private void Window_Deactivated_LassoEraser(object sender, EventArgs e)
        {
            CancelEraserLassoGesture();
            CloseEraserChooser();
        }
    }
}
