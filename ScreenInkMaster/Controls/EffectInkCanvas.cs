using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using ScreenInkMaster.Helpers;

namespace ScreenInkMaster
{
    /// <summary>
    /// Plain <see cref="InkCanvas"/> with two additions:
    /// the protected <see cref="InkCanvas.DynamicRenderer"/> is exposed, and the premium pens
    /// get a wet ink preview that matches the finished stroke exactly.
    /// <para>
    /// Stroke collection is deliberately NOT overridden. Doing that would raise the canvas
    /// events twice and disturb ink-to-shape, the eraser and undo/redo.
    /// </para>
    /// </summary>
    public class EffectInkCanvas : InkCanvas
    {
        // A fresh visual is built per stroke: a DrawingVisual can only ever have one parent,
        // so reusing one instance across strokes throws when it is attached again.
        private EffectWetInkVisual _wetInk;
        private VisualCanvas _wetInkHost;
        private bool _isDrawing;

        public EffectInkCanvas()
        {
            // InkCanvas marks input events as handled while inking, so listen for handled events too.
            AddHandler(StylusDownEvent, new StylusDownEventHandler(OnWetStylusDown), true);
            AddHandler(StylusMoveEvent, new StylusEventHandler(OnWetStylusMove), true);
            AddHandler(StylusUpEvent, new StylusEventHandler(OnWetStylusUp), true);
            AddHandler(LostStylusCaptureEvent, new StylusEventHandler(OnWetStylusUp), true);
            AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(OnWetMouseDown), true);
            AddHandler(MouseMoveEvent, new MouseEventHandler(OnWetMouseMove), true);
            AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnWetMouseUp), true);
            AddHandler(LostMouseCaptureEvent, new MouseEventHandler(OnWetMouseUp), true);
        }

        /// <summary>Renderer used while a stroke is still being drawn.</summary>
        public DynamicRenderer ActiveDynamicRenderer
        {
            get { return DynamicRenderer; }
            set { DynamicRenderer = value; }
        }

        /// <summary>
        /// Effect used for the wet ink preview. <see cref="EffectPenType.None"/> leaves wet ink
        /// to the built in renderer.
        /// </summary>
        public EffectPenType WetInkPenType { get; set; }

        public double WetInkGlow { get; set; }

        /// <summary>
        /// Set by the main window to mirror its drawingShapeMode field (0 = freehand).
        /// Prevents wet-ink preview from starting during line/arrow/shape drawing.
        /// </summary>
        public int DrawingShapeMode { get; set; }

        /// <summary>Stops the preview and takes it off the canvas.</summary>
        public void EndWetInkPreview()
        {
            _isDrawing = false;

            try
            {
                if (_wetInkHost != null)
                {
                    try { Children.Remove(_wetInkHost); }
                    catch { /* already removed or not a child — safe to ignore */ }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("EndWetInkPreview | " + ex.Message, LogHelper.LogType.Error);
            }

            _wetInkHost = null;
            _wetInk = null;
        }

        private void BeginPreview(Point start)
        {
            // Only engage for freehand inking. Shape drawing, eraser, and selection modes
            // get their strokes through different paths that never call EndWetInkPreview.
            if (!EffectPenHelper.IsEffect(WetInkPenType) || EditingMode != InkCanvasEditingMode.Ink) return;

            // Do not start a wet preview while a shape is being drawn (line, arrow, etc.)
            // because those strokes are produced by inkCanvas_MouseUp, not StrokeCollected.
            if (DrawingShapeMode != 0) return;

            try
            {
                EndWetInkPreview();

                _wetInk = new EffectWetInkVisual
                {
                    PenType = WetInkPenType,
                    GlowIntensity = WetInkGlow,
                    InkColor = DefaultDrawingAttributes.Color,
                    InkWidth = Math.Max(DefaultDrawingAttributes.Width, DefaultDrawingAttributes.Height)
                };
                _wetInk.AddPoint(start);

                _wetInkHost = new VisualCanvas(_wetInk) { IsHitTestVisible = false };
                Children.Add(_wetInkHost);

                _isDrawing = true;
                _wetInk.Redraw();
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("BeginPreview | " + ex.Message, LogHelper.LogType.Error);
                EndWetInkPreview();
            }
        }

        private void ExtendPreview(Point point)
        {
            if (!_isDrawing || _wetInk == null || _wetInkHost == null) return;

            // Other features clear inkCanvas.Children (clear canvas, multi-touch switch,
            // finger drawing cleanup). If our host was taken away, drop the preview instead
            // of drawing into an orphaned visual.
            if (!Children.Contains(_wetInkHost))
            {
                _isDrawing = false;
                _wetInkHost = null;
                _wetInk = null;
                return;
            }

            try
            {
                if (_wetInk.AddPoint(point)) _wetInk.Redraw();
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("ExtendPreview | " + ex.Message, LogHelper.LogType.Error);
                EndWetInkPreview();
            }
        }

        private void OnWetStylusDown(object sender, StylusDownEventArgs e)
        {
            BeginPreview(e.GetPosition(this));
        }

        private void OnWetStylusMove(object sender, StylusEventArgs e)
        {
            if (!_isDrawing) return;

            try
            {
                StylusPointCollection points = e.GetStylusPoints(this);
                foreach (StylusPoint point in points) ExtendPreview(point.ToPoint());
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("OnWetStylusMove | " + ex.Message, LogHelper.LogType.Error);
                EndWetInkPreview();
            }
        }

        private void OnWetStylusUp(object sender, StylusEventArgs e)
        {
            EndWetInkPreview();
        }

        private void OnWetMouseDown(object sender, MouseButtonEventArgs e)
        {
            // Pen and touch arrive as stylus events; ignore their mouse echo.
            if (e.StylusDevice != null) return;
            BeginPreview(e.GetPosition(this));
        }

        private void OnWetMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDrawing || e.StylusDevice != null) return;

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                EndWetInkPreview();
                return;
            }
            ExtendPreview(e.GetPosition(this));
        }

        private void OnWetMouseUp(object sender, MouseEventArgs e)
        {
            EndWetInkPreview();
        }
    }
}
