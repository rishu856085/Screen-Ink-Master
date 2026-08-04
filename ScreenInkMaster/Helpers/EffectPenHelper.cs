using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Input.StylusPlugIns;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenInkMaster.Helpers
{
    /// <summary>Premium effect pens. 0 keeps the stock pen behaviour.</summary>
    public enum EffectPenType
    {
        None = 0,
        Rainbow = 1,
        Neon = 2,
        Glow = 3
    }

    /// <summary>Static description of an effect pen, used to build the settings gallery.</summary>
    public class EffectPenInfo
    {
        public EffectPenType Type { get; private set; }
        public string Name { get; private set; }
        public string Description { get; private set; }

        public EffectPenInfo(EffectPenType type, string name, string description)
        {
            Type = type;
            Name = name;
            Description = description;
        }
    }

    /// <summary>
    /// Rendering engine for the Rainbow / Neon / Glow pens.
    /// <para>
    /// Everything is drawn with plain <see cref="DrawingContext"/> passes so the same code
    /// paints wet ink (<see cref="EffectPenDynamicRenderer"/>), dry ink
    /// (<see cref="EffectPenStroke"/>), the settings previews and the mouse cursor.
    /// Strokes stay ordinary <see cref="Stroke"/> objects for the eraser, selection,
    /// undo/redo, saving and the PowerPoint snapshots.
    /// </para>
    /// </summary>
    public static class EffectPenHelper
    {
        #region Catalogue

        private static readonly List<EffectPenInfo> _pens = new List<EffectPenInfo>
        {
            new EffectPenInfo(EffectPenType.None, "Standard", "Normal ink, no effect"),
            new EffectPenInfo(EffectPenType.Rainbow, "Rainbow", "Multi colour gradient along the stroke"),
            new EffectPenInfo(EffectPenType.Neon, "Neon", "Bright inner stroke with a soft outer glow"),
            new EffectPenInfo(EffectPenType.Glow, "Glow", "Smooth, soft glow around the ink"),
        };

        public static IList<EffectPenInfo> Pens { get { return _pens; } }

        public static bool IsEffect(EffectPenType type)
        {
            return type != EffectPenType.None;
        }

        public static EffectPenType FromInt(int value)
        {
            switch (value)
            {
                case 1: return EffectPenType.Rainbow;
                case 2: return EffectPenType.Neon;
                case 3: return EffectPenType.Glow;
                default: return EffectPenType.None;
            }
        }

        #endregion

        #region Rendering core

        /// <summary>Paints an effect stroke through the given points.</summary>
        /// <param name="hueOffset">
        /// Distance already travelled by the stroke, so wet ink drawn in packets keeps a
        /// continuous rainbow instead of restarting the hue on every packet.
        /// </param>
        public static void DrawEffect(DrawingContext dc, IList<Point> points,
            EffectPenType type, Color color, double width, double glow, double hueOffset = 0)
        {
            if (dc == null || points == null || points.Count == 0 || !IsEffect(type)) return;

            width = Clamp(width, 0.6, 80);
            glow = Clamp(glow, 0, 1);

            if (points.Count == 1)
            {
                DrawDot(dc, points[0], type, color, width, glow);
                return;
            }

            switch (type)
            {
                case EffectPenType.Rainbow: DrawRainbow(dc, points, color.A, width, glow, hueOffset); break;
                case EffectPenType.Neon: DrawNeon(dc, BuildPath(points), color, width, glow); break;
                default: DrawGlow(dc, BuildPath(points), color, width, glow); break;
            }
        }

        private static Geometry BuildPath(IList<Point> points)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext ctx = geometry.Open())
            {
                ctx.BeginFigure(points[0], false, false);
                for (int i = 1; i < points.Count; i++) ctx.LineTo(points[i], true, true);
            }
            geometry.Freeze();
            return geometry;
        }

        private static Pen MakePen(Color color, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(color), Math.Max(thickness, 0.3))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            return pen;
        }

        /// <summary>Neon: soft coloured halo plus a hard, bright core.</summary>
        private static void DrawNeon(DrawingContext dc, Geometry path, Color color, double width, double glow)
        {
            const int passes = 4;
            for (int i = passes; i >= 1; i--)
            {
                double spread = width * (1.0 + 2.8 * glow * i / passes);
                byte alpha = (byte)Clamp(color.A * (0.20 * glow) * (1.0 - (i - 1) / (double)passes) + 5, 0, 255);
                dc.DrawGeometry(null, MakePen(Color.FromArgb(alpha, color.R, color.G, color.B), spread), path);
            }

            dc.DrawGeometry(null, MakePen(color, width), path);
            byte coreAlpha = (byte)Clamp(color.A * 0.92, 0, 255);
            dc.DrawGeometry(null, MakePen(Color.FromArgb(coreAlpha, 255, 255, 255), width * 0.34), path);
        }

        /// <summary>Glow: wider, softer halo with a gently lightened core.</summary>
        private static void DrawGlow(DrawingContext dc, Geometry path, Color color, double width, double glow)
        {
            const int passes = 6;
            for (int i = passes; i >= 1; i--)
            {
                double spread = width * (1.0 + 4.0 * glow * i / passes);
                byte alpha = (byte)Clamp(color.A * (0.13 * glow) * (1.0 - (i - 1) / (double)passes) + 4, 0, 255);
                dc.DrawGeometry(null, MakePen(Color.FromArgb(alpha, color.R, color.G, color.B), spread), path);
            }

            dc.DrawGeometry(null, MakePen(Lighten(color, 0.22), width), path);
            byte innerAlpha = (byte)Clamp(color.A * 0.55, 0, 255);
            dc.DrawGeometry(null, MakePen(Color.FromArgb(innerAlpha, 255, 255, 255), width * 0.28), path);
        }

        /// <summary>Rainbow: hue advances with the distance travelled, so the colour keeps changing.</summary>
        private static void DrawRainbow(DrawingContext dc, IList<Point> points, byte alpha,
            double width, double glow, double hueOffset)
        {
            const double cycle = 260.0;   // pixels travelled per full hue rotation

            // pass 0 = soft coloured underlay, pass 1 = crisp coloured segments on top
            for (int pass = 0; pass < 2; pass++)
            {
                bool halo = pass == 0;
                if (halo && glow <= 0.01) continue;

                double travelled = hueOffset;
                for (int i = 1; i < points.Count; i++)
                {
                    Point a = points[i - 1];
                    Point b = points[i];
                    Color hue = FromHue(travelled / cycle * 360.0);

                    if (halo)
                    {
                        byte haloAlpha = (byte)Clamp(alpha * 0.22 * glow, 0, 255);
                        dc.DrawLine(MakePen(Color.FromArgb(haloAlpha, hue.R, hue.G, hue.B),
                            width * (1.0 + 2.6 * glow)), a, b);
                    }
                    else
                    {
                        dc.DrawLine(MakePen(Color.FromArgb(alpha, hue.R, hue.G, hue.B), width), a, b);
                    }

                    travelled += (b - a).Length;
                }
            }
        }

        private static void DrawDot(DrawingContext dc, Point center, EffectPenType type,
            Color color, double width, double glow)
        {
            double radius = width / 2.0;

            if (glow > 0.01)
            {
                var halo = new RadialGradientBrush();
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(
                    (byte)Clamp(color.A * 0.5 * glow, 0, 255), color.R, color.G, color.B), 0));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
                halo.Freeze();
                double spread = radius * (type == EffectPenType.Glow ? 4.5 : 3.2);
                dc.DrawEllipse(halo, null, center, spread, spread);
            }

            Color core = type == EffectPenType.Rainbow ? FromHue(0) : color;
            dc.DrawEllipse(new SolidColorBrush(core), null, center, radius, radius);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(
                (byte)Clamp(color.A * 0.8, 0, 255), 255, 255, 255)), null, center, radius * 0.34, radius * 0.34);
        }

        #endregion

        #region Colour helpers

        /// <summary>Fully saturated colour for the given hue angle.</summary>
        internal static Color FromHue(double degrees)
        {
            double h = degrees % 360.0;
            if (h < 0) h += 360.0;

            double sector = h / 60.0;
            int index = (int)Math.Floor(sector) % 6;
            double f = sector - Math.Floor(sector);
            byte max = 255;
            byte min = 0;
            byte rise = (byte)(255 * f);
            byte fall = (byte)(255 * (1 - f));

            switch (index)
            {
                case 0: return Color.FromRgb(max, rise, min);
                case 1: return Color.FromRgb(fall, max, min);
                case 2: return Color.FromRgb(min, max, rise);
                case 3: return Color.FromRgb(min, fall, max);
                case 4: return Color.FromRgb(rise, min, max);
                default: return Color.FromRgb(max, min, fall);
            }
        }

        internal static Color Lighten(Color c, double amount)
        {
            return Color.FromArgb(c.A,
                (byte)Clamp(c.R + (255 - c.R) * amount, 0, 255),
                (byte)Clamp(c.G + (255 - c.G) * amount, 0, 255),
                (byte)Clamp(c.B + (255 - c.B) * amount, 0, 255));
        }

        internal static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        #endregion

        #region Previews

        /// <summary>
        /// Renders a sample squiggle. Used for the gallery icons and the live stroke preview,
        /// so what the user sees is produced by the very same drawing code as real ink.
        /// </summary>
        public static ImageSource RenderPreview(EffectPenType type, Color color, double width,
            double glow, int pixelWidth, int pixelHeight, bool darkBackground = true)
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                var bounds = new Rect(0, 0, pixelWidth, pixelHeight);
                dc.DrawRectangle(darkBackground
                    ? (Brush)new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x1B))
                    : Brushes.Transparent, null, bounds);

                if (type == EffectPenType.None)
                {
                    var pen = new Pen(new SolidColorBrush(color), Math.Max(width, 1))
                    {
                        StartLineCap = PenLineCap.Round,
                        EndLineCap = PenLineCap.Round,
                        LineJoin = PenLineJoin.Round
                    };
                    var flat = new StreamGeometry();
                    using (StreamGeometryContext ctx = flat.Open())
                    {
                        var pts = SamplePath(pixelWidth, pixelHeight);
                        ctx.BeginFigure(pts[0], false, false);
                        for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, true);
                    }
                    dc.DrawGeometry(null, pen, flat);
                }
                else
                {
                    DrawEffect(dc, SamplePath(pixelWidth, pixelHeight), type, color, width, glow);
                }
            }

            var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        /// <summary>A smooth wave that fills the preview box.</summary>
        private static IList<Point> SamplePath(int pixelWidth, int pixelHeight)
        {
            var points = new List<Point>();
            double left = pixelWidth * 0.12;
            double right = pixelWidth * 0.88;
            double middle = pixelHeight / 2.0;
            double amplitude = pixelHeight * 0.24;

            for (double x = left; x <= right; x += Math.Max((right - left) / 48.0, 0.5))
            {
                double t = (x - left) / Math.Max(right - left, 0.001);
                double y = middle - Math.Sin(t * Math.PI * 2.0) * amplitude;
                points.Add(new Point(x, y));
            }
            return points;
        }

        #endregion

        #region Cursor

        private static readonly Dictionary<string, Cursor> _cursorCache = new Dictionary<string, Cursor>();

        /// <summary>
        /// Cursor that mirrors the active effect pen: the dot grows with the pen width and
        /// picks up the ink colour (the rainbow pen shows a multi colour ring).
        /// </summary>
        public static Cursor GetCursor(EffectPenType type, Color inkColor, double inkWidth, int sizePx)
        {
            if (!IsEffect(type)) return null;
            if (sizePx < 16) sizePx = 16;

            string key = type + "|" + inkColor + "|" + Math.Round(inkWidth, 1) + "|" + sizePx;
            Cursor cached;
            if (_cursorCache.TryGetValue(key, out cached)) return cached;

            try
            {
                BitmapSource bitmap = RenderCursorBitmap(type, inkColor, inkWidth, sizePx);
                Cursor cursor = PenCursorHelper.CreateCursor(bitmap, sizePx, sizePx / 2, sizePx / 2);
                _cursorCache[key] = cursor;
                return cursor;
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("EffectPenHelper | " + ex.Message, LogHelper.LogType.Error);
                return null;
            }
        }

        private static BitmapSource RenderCursorBitmap(EffectPenType type, Color ink, double inkWidth, int px)
        {
            double center = px / 2.0;
            double radius = Clamp(inkWidth * 0.9 + 4.0, 4.0, center - 3.0);

            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, px, px));
                var origin = new Point(center, center);

                // soft halo so the cursor reads on both dark and light content
                var halo = new RadialGradientBrush();
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(150, ink.R, ink.G, ink.B), 0));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(0, ink.R, ink.G, ink.B), 1));
                halo.Freeze();
                dc.DrawEllipse(halo, null, origin, radius * 2.1, radius * 2.1);

                if (type == EffectPenType.Rainbow)
                {
                    for (int i = 0; i < 12; i++)
                    {
                        double from = i * 30.0;
                        var pen = new Pen(new SolidColorBrush(FromHue(from)), 2.6);
                        pen.Freeze();
                        var arc = new StreamGeometry();
                        using (StreamGeometryContext ctx = arc.Open())
                        {
                            Point a = OnCircle(origin, radius, from);
                            Point b = OnCircle(origin, radius, from + 31.0);
                            ctx.BeginFigure(a, false, false);
                            ctx.ArcTo(b, new Size(radius, radius), 0, false,
                                SweepDirection.Clockwise, true, true);
                        }
                        arc.Freeze();
                        dc.DrawGeometry(null, pen, arc);
                    }
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)), null,
                        origin, 1.6, 1.6);
                }
                else
                {
                    dc.DrawEllipse(new SolidColorBrush(ink),
                        new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), 1.4),
                        origin, radius, radius);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)), null,
                        origin, radius * 0.34, radius * 0.34);
                }
            }

            var bitmap = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        private static Point OnCircle(Point center, double radius, double degrees)
        {
            double rad = degrees * Math.PI / 180.0;
            return new Point(center.X + Math.Cos(rad) * radius, center.Y + Math.Sin(rad) * radius);
        }

        #endregion
    }
}

namespace ScreenInkMaster.Helpers
{
    /// <summary>
    /// A normal ink stroke that paints itself with an effect. Because it derives from
    /// <see cref="Stroke"/> the eraser, selection, manipulation, undo/redo and the
    /// whiteboard / PowerPoint snapshots keep working unchanged.
    /// </summary>
    public class EffectPenStroke : Stroke
    {
        /// <summary>ISF property slots, so the effect survives .icstk save / open.</summary>
        public static readonly Guid PenTypeProperty = new Guid("6E3D1C41-6B1F-4E52-9C1F-1A2B7E5D4A01");
        public static readonly Guid GlowProperty = new Guid("6E3D1C41-6B1F-4E52-9C1F-1A2B7E5D4A02");

        public EffectPenType PenType { get; private set; }

        /// <summary>0 = no halo, 1 = maximum halo.</summary>
        public double GlowIntensity { get; private set; }

        public EffectPenStroke(StylusPointCollection points, DrawingAttributes attributes,
            EffectPenType penType, double glowIntensity)
            : base(points, attributes)
        {
            PenType = penType;
            GlowIntensity = EffectPenHelper.Clamp(glowIntensity, 0, 1);
        }

        /// <summary>Writes the effect into ISF property data. Call before adding to the canvas.</summary>
        public void StampPropertyData()
        {
            try
            {
                AddPropertyData(PenTypeProperty, (int)PenType);
                AddPropertyData(GlowProperty, (int)Math.Round(GlowIntensity * 100));
            }
            catch { }
        }

        public override Stroke Clone()
        {
            var clone = new EffectPenStroke(StylusPoints.Clone(), DrawingAttributes.Clone(),
                PenType, GlowIntensity);
            clone.StampPropertyData();
            return clone;
        }

        protected override void DrawCore(DrawingContext drawingContext, DrawingAttributes drawingAttributes)
        {
            if (drawingContext == null) return;

            DrawingAttributes attributes = drawingAttributes ?? DrawingAttributes;
            if (!EffectPenHelper.IsEffect(PenType))
            {
                base.DrawCore(drawingContext, attributes);
                return;
            }

            try
            {
                var points = new List<Point>(StylusPoints.Count);
                foreach (StylusPoint point in StylusPoints) points.Add(point.ToPoint());

                double width = Math.Max(attributes.Width, attributes.Height);
                EffectPenHelper.DrawEffect(drawingContext, points, PenType, attributes.Color, width, GlowIntensity);
            }
            catch
            {
                // never let a rendering problem break the canvas
                base.DrawCore(drawingContext, attributes);
            }
        }
    }

}

namespace ScreenInkMaster.Helpers
{
    /// <summary>Creates effect strokes and restores them after a save / open round trip.</summary>
    public static class EffectPenFactory
    {
        /// <summary>Builds an effect stroke from a freshly collected plain stroke.</summary>
        public static EffectPenStroke Create(Stroke source, EffectPenType type, double glow)
        {
            if (source == null) return null;

            var stroke = new EffectPenStroke(source.StylusPoints.Clone(),
                source.DrawingAttributes.Clone(), type, glow);
            stroke.StampPropertyData();
            return stroke;
        }

        /// <summary>
        /// ISF only round trips plain <see cref="Stroke"/> objects, so opened files come back
        /// without the subclass. This rebuilds effect strokes from the stored property data;
        /// strokes drawn with the standard pen are returned untouched.
        /// </summary>
        public static StrokeCollection Rehydrate(StrokeCollection strokes)
        {
            if (strokes == null || strokes.Count == 0) return strokes;

            var result = new StrokeCollection();
            foreach (Stroke stroke in strokes)
            {
                result.Add(Rehydrate(stroke));
            }
            return result;
        }

        private static Stroke Rehydrate(Stroke stroke)
        {
            if (stroke == null || stroke is EffectPenStroke) return stroke;

            try
            {
                if (!stroke.ContainsPropertyData(EffectPenStroke.PenTypeProperty)) return stroke;

                var type = EffectPenHelper.FromInt(Convert.ToInt32(
                    stroke.GetPropertyData(EffectPenStroke.PenTypeProperty)));
                if (!EffectPenHelper.IsEffect(type)) return stroke;

                double glow = 0.6;
                if (stroke.ContainsPropertyData(EffectPenStroke.GlowProperty))
                    glow = Convert.ToInt32(stroke.GetPropertyData(EffectPenStroke.GlowProperty)) / 100.0;

                var effect = new EffectPenStroke(stroke.StylusPoints.Clone(),
                    stroke.DrawingAttributes.Clone(), type, glow);
                effect.StampPropertyData();
                return effect;
            }
            catch
            {
                return stroke;
            }
        }
    }
}

namespace ScreenInkMaster.Helpers
{
    /// <summary>
    /// Swallows the built in wet ink. While an effect pen is active the canvas' own
    /// renderer must not paint anything, otherwise a plain line shows underneath the
    /// effect preview.
    /// </summary>
    public class SilentDynamicRenderer : DynamicRenderer
    {
        protected override void OnDraw(DrawingContext drawingContext, StylusPointCollection stylusPoints,
            Geometry geometry, Brush fillBrush)
        {
            // intentionally empty
        }
    }

    /// <summary>
    /// Wet ink preview for the effect pens.
    /// <para>
    /// The whole path is repainted on every update through <see cref="DrawingVisual.RenderOpen"/>,
    /// which replaces the previous content. That is what makes the line being drawn look
    /// exactly like the finished stroke: the translucent glow passes are never layered on
    /// top of earlier packets.
    /// </para>
    /// </summary>
    public class EffectWetInkVisual : DrawingVisual
    {
        private readonly List<Point> _points = new List<Point>();

        public EffectPenType PenType { get; set; }
        public double GlowIntensity { get; set; }
        public Color InkColor { get; set; }
        public double InkWidth { get; set; }

        public int PointCount { get { return _points.Count; } }

        public void Clear()
        {
            _points.Clear();
            using (RenderOpen()) { }
        }

        /// <summary>Adds a point, ignoring ones too close to matter.</summary>
        public bool AddPoint(Point point)
        {
            if (_points.Count > 0)
            {
                Vector delta = point - _points[_points.Count - 1];
                if (delta.LengthSquared < 0.25) return false;
            }
            _points.Add(point);
            return true;
        }

        public void Redraw()
        {
            try
            {
                using (DrawingContext dc = RenderOpen())
                {
                    EffectPenHelper.DrawEffect(dc, _points, PenType, InkColor, InkWidth, GlowIntensity);
                }
            }
            catch { }
        }
    }
}
