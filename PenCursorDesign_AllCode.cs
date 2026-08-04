// ╔══════════════════════════════════════════════════════════════════════════════╗
// ║  PEN CURSOR DESIGN - COMPLETE REUSABLE CODE                                ║
// ║  Copy this file to any WPF (.NET Framework 4.7+) project.                  ║
// ║  Dependencies: System.Windows.Media, System.Windows.Input (WPF built-in)   ║
// ╚══════════════════════════════════════════════════════════════════════════════╝
//
// STRUCTURE:
//   PART 1 — Settings Model (save/load cursor preferences)
//   PART 2 — PenCursorHelper (cursor generation engine - the core)
//   PART 3 — UI Integration Code (for MainWindow.xaml.cs)
//   PART 4 — XAML Snippet (for MainWindow.xaml)
//   PART 5 — Usage Example
//
// ════════════════════════════════════════════════════════════════════════════════

using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// If using Newtonsoft.Json for settings, add: using Newtonsoft.Json;

namespace YourProject.Helpers
{
// ════════════════════════════════════════════════════════════════════════════════
// PART 1: SETTINGS MODEL
// ════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Settings class for pen cursor preferences. Add these properties to your
    /// existing settings/config class.
    /// </summary>
    public class PenCursorSettings
    {
        /// <summary>Show/hide the custom pen cursor</summary>
        public bool IsShowCursor { get; set; } = false;

        /// <summary>
        /// Which pen artwork to use. 0=System, 1=Signature, 2=Fountain, 3=Marker,
        /// 4=Highlighter, 5=Pencil, 6=Brush, 7=Chalk, 8=Stylus, 9=InkDot,
        /// 10=Ring, 11=Crosshair, 12=Neon
        /// </summary>
        public int PenCursorStyle { get; set; } = 1;

        /// <summary>0=Small(32px), 1=Medium(48px), 2=Large(64px), 3=ExtraLarge(96px)</summary>
        public int PenCursorSize { get; set; } = 1;

        /// <summary>If true, cursor color matches the ink color. If false, uses dark grey.</summary>
        public bool PenCursorFollowsInkColor { get; set; } = true;

        /// <summary>Current ink pen width</summary>
        public double InkWidth { get; set; } = 2.5;
    }

// ════════════════════════════════════════════════════════════════════════════════
// PART 2: PEN CURSOR HELPER (CORE ENGINE)
// ════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Describes a selectable pen cursor design.
    /// </summary>
    public class PenCursorStyleInfo
    {
        public int Id { get; private set; }
        public string Name { get; private set; }
        public string Description { get; private set; }

        public PenCursorStyleInfo(int id, string name, string description)
        {
            Id = id;
            Name = name;
            Description = description;
        }
    }

    /// <summary>
    /// Draws high quality (vector based) pen cursors at runtime and converts them into
    /// real Win32 cursors, so the cursor shown while inking matches the selected pen
    /// design and the current ink colour.
    /// </summary>
    public static class PenCursorHelper
    {
        #region Style catalogue

        public const int StyleSystem = 0;
        public const int StyleSignaturePen = 1;
        public const int StyleFountainPen = 2;
        public const int StyleMarker = 3;
        public const int StyleHighlighter = 4;
        public const int StylePencil = 5;
        public const int StyleBrush = 6;
        public const int StyleChalk = 7;
        public const int StyleStylus = 8;
        public const int StyleInkDot = 9;
        public const int StylePrecisionRing = 10;
        public const int StyleCrosshair = 11;
        public const int StyleNeonGlow = 12;

        private static readonly List<PenCursorStyleInfo> _styles = new List<PenCursorStyleInfo>
        {
            new PenCursorStyleInfo(StyleSystem, "System", "Default Windows pen cursor"),
            new PenCursorStyleInfo(StyleSignaturePen, "Signature", "Glossy metal ballpoint"),
            new PenCursorStyleInfo(StyleFountainPen, "Fountain", "Gold nib fountain pen"),
            new PenCursorStyleInfo(StyleMarker, "Marker", "Chisel tip marker"),
            new PenCursorStyleInfo(StyleHighlighter, "Highlighter", "Translucent wide tip"),
            new PenCursorStyleInfo(StylePencil, "Pencil", "Classic wooden pencil"),
            new PenCursorStyleInfo(StyleBrush, "Brush", "Soft tapered paint brush"),
            new PenCursorStyleInfo(StyleChalk, "Chalk", "Matte chalk stick"),
            new PenCursorStyleInfo(StyleStylus, "Stylus", "Slim minimal stylus"),
            new PenCursorStyleInfo(StyleInkDot, "Ink Dot", "Dot sized like your pen"),
            new PenCursorStyleInfo(StylePrecisionRing, "Ring", "Hollow precision ring"),
            new PenCursorStyleInfo(StyleCrosshair, "Crosshair", "Fine crosshair with dot"),
            new PenCursorStyleInfo(StyleNeonGlow, "Neon", "Glowing neon orb"),
        };

        public static IList<PenCursorStyleInfo> Styles { get { return _styles; } }

        /// <summary>Cursor edge length in pixels for the four selectable sizes.</summary>
        public static int GetSizeInPixels(int sizeIndex)
        {
            switch (sizeIndex)
            {
                case 0: return 32;
                case 2: return 64;
                case 3: return 96;
                default: return 48;
            }
        }

        public static bool IsCenterHotspotStyle(int style)
        {
            return style == StyleInkDot || style == StylePrecisionRing
                || style == StyleCrosshair || style == StyleNeonGlow;
        }

        #endregion

        #region Public API

        private const double DesignSize = 64.0;   // all artwork is authored in a 64 x 64 box
        private const double TipX = 5.5;          // where the pen tip sits inside that box
        private const double TipY = 58.5;

        private static readonly Dictionary<string, Cursor> _cursorCache = new Dictionary<string, Cursor>();

        /// <summary>
        /// Returns a cursor for the given style, tinted with the ink colour.
        /// Returns null for StyleSystem (caller should keep the built-in cursor).
        /// </summary>
        public static Cursor GetCursor(int style, Color inkColor, double inkWidth, int sizeIndex)
        {
            if (style <= StyleSystem) return null;

            int px = GetSizeInPixels(sizeIndex);
            inkColor = Opaque(inkColor);
            string key = style + "|" + inkColor + "|" + Math.Round(inkWidth, 1) + "|" + px;

            Cursor cached;
            if (_cursorCache.TryGetValue(key, out cached)) return cached;

            try
            {
                int hotX, hotY;
                BitmapSource bitmap = Render(style, inkColor, inkWidth, px, out hotX, out hotY);
                Cursor cursor = BuildCursor(bitmap, px, hotX, hotY);
                _cursorCache[key] = cursor;
                return cursor;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Packs any bitmap into a real Win32 cursor.
        /// </summary>
        public static Cursor CreateCursor(BitmapSource bitmap, int px, int hotX, int hotY)
        {
            return BuildCursor(bitmap, px, hotX, hotY);
        }

        /// <summary>Bitmap used by the settings gallery for preview thumbnails.</summary>
        public static ImageSource GetPreview(int style, Color inkColor, double inkWidth, int px)
        {
            int hotX, hotY;
            if (style <= StyleSystem) return RenderSystemPreview(px);
            return Render(style, Opaque(inkColor), inkWidth, px, out hotX, out hotY);
        }

        #endregion

        #region Rendering

        private static BitmapSource Render(int style, Color ink, double inkWidth, int px, out int hotX, out int hotY)
        {
            double scale = px / DesignSize;
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, px, px));
                dc.PushTransform(new ScaleTransform(scale, scale));

                if (IsCenterHotspotStyle(style))
                {
                    dc.PushTransform(new TranslateTransform(DesignSize / 2, DesignSize / 2));
                    DrawCentered(dc, style, ink, inkWidth);
                    dc.Pop();
                }
                else
                {
                    var tg = new TransformGroup();
                    tg.Children.Add(new RotateTransform(45));
                    tg.Children.Add(new TranslateTransform(TipX, TipY));
                    dc.PushTransform(tg);
                    DrawPen(dc, style, ink);
                    dc.Pop();
                }

                dc.Pop();
            }

            if (IsCenterHotspotStyle(style))
            {
                hotX = px / 2;
                hotY = px / 2;
            }
            else
            {
                hotX = (int)Math.Round(TipX * scale);
                hotY = (int)Math.Round(TipY * scale);
            }
            if (hotX >= px) hotX = px - 1;
            if (hotY >= px) hotY = px - 1;

            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }

        private static BitmapSource RenderSystemPreview(int px)
        {
            double scale = px / DesignSize;
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, px, px));
                dc.PushTransform(new ScaleTransform(scale, scale));
                var body = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33));
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)), 1.2);
                dc.DrawGeometry(body, pen, Poly(6, 56, 12, 40, 20, 48));
                dc.DrawGeometry(body, pen, Poly(12, 40, 42, 12, 50, 20, 20, 48));
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }

        #endregion

        #region Pen artwork (vertical design space: tip at 0,0 and body along -Y)

        private static void DrawPen(DrawingContext dc, int style, Color ink)
        {
            switch (style)
            {
                case StyleFountainPen: DrawFountainPen(dc, ink); break;
                case StyleMarker: DrawMarker(dc, ink, false); break;
                case StyleHighlighter: DrawMarker(dc, ink, true); break;
                case StylePencil: DrawPencil(dc, ink); break;
                case StyleBrush: DrawBrush(dc, ink); break;
                case StyleChalk: DrawChalk(dc, ink); break;
                case StyleStylus: DrawStylus(dc, ink); break;
                default: DrawSignaturePen(dc, ink); break;
            }
        }

        private static void DrawSignaturePen(DrawingContext dc, Color ink)
        {
            // barrel
            dc.DrawGeometry(Cylinder(ink, 5.8), null, Rounded(-5.8, -50, 11.6, 36, 3.2));
            // glossy highlight
            dc.DrawGeometry(Gloss(0.5), null, Rounded(-2.9, -48.5, 2.1, 32, 1.0));
            // metal collar
            dc.DrawGeometry(Metal(4.9), null, Rounded(-4.9, -17.5, 9.8, 4.5, 1.2));
            // cone
            dc.DrawGeometry(Cylinder(Darken(ink, 0.55), 4.6), null,
                Poly(-3.0, -9.5, 3.0, -9.5, 4.6, -17.5, -4.6, -17.5));
            // writing tip
            dc.DrawGeometry(Metal(3.0), null, Poly(0, 0, -3.0, -9.5, 3.0, -9.5));
            dc.DrawGeometry(new SolidColorBrush(ink), null, Poly(0, 0, -1.1, -3.2, 1.1, -3.2));
            // cap end + clip
            dc.DrawGeometry(Metal(5.8), null, Rounded(-5.8, -56, 11.6, 6.6, 2.6));
            dc.DrawGeometry(Metal(2.0), null, Rounded(3.2, -54, 2.4, 13, 1.2));
            Outline(dc, Rounded(-5.8, -50, 11.6, 36, 3.2), 0.7);
        }

        private static void DrawFountainPen(DrawingContext dc, Color ink)
        {
            Color gold = Color.FromRgb(0xE8, 0xB4, 0x4A);
            // barrel (lacquer with ink tint)
            dc.DrawGeometry(Cylinder(Darken(ink, 0.5), 6.0), null, Rounded(-6.0, -54, 12, 34, 3.4));
            dc.DrawGeometry(Gloss(0.45), null, Rounded(-3.0, -52, 2.0, 30, 1.0));
            // gold rings
            dc.DrawGeometry(Cylinder(gold, 6.0), null, Rounded(-6.0, -24, 12, 4.5, 1.4));
            dc.DrawGeometry(Cylinder(gold, 6.0), null, Rounded(-6.0, -56.5, 12, 3.2, 1.4));
            // grip
            dc.DrawGeometry(Cylinder(Color.FromRgb(0x2A, 0x2A, 0x30), 5.2), null,
                Poly(-4.4, -14, 4.4, -14, 5.4, -22, -5.4, -22));
            // nib
            dc.DrawGeometry(Cylinder(gold, 4.4), null,
                Poly(0, 0, -2.6, -6.5, -4.2, -13.5, 4.2, -13.5, 2.6, -6.5));
            // slit + breather hole
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(190, 60, 40, 10)), 0.9),
                new Point(0, -1.5), new Point(0, -9.5));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(210, 70, 48, 12)), null,
                new Point(0, -10.2), 1.3, 1.3);
            // fresh ink at the very tip
            dc.DrawGeometry(new SolidColorBrush(ink), null, Poly(0, 0, -1.4, -3.6, 1.4, -3.6));
            Outline(dc, Poly(0, 0, -2.6, -6.5, -4.2, -13.5, 4.2, -13.5, 2.6, -6.5), 0.6);
        }

        private static void DrawMarker(DrawingContext dc, Color ink, bool translucent)
        {
            Color bodyColor = translucent ? Lighten(ink, 0.35) : ink;
            byte bodyAlpha = translucent ? (byte)225 : (byte)255;

            // barrel
            Brush barrel = Cylinder(bodyColor, 7.4, bodyAlpha);
            dc.DrawGeometry(barrel, null, Rounded(-7.4, -46, 14.8, 32, 3.6));
            // white label band
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(235, 250, 250, 252)), null,
                Rounded(-7.4, -34, 14.8, 8, 1.2));
            dc.DrawGeometry(new SolidColorBrush(ink), null, Rounded(-7.4, -31.5, 14.8, 3, 0.6));
            // cap end
            dc.DrawGeometry(Cylinder(Darken(bodyColor, 0.7), 7.4, bodyAlpha), null,
                Rounded(-7.4, -50.5, 14.8, 5.4, 2.4));
            // shoulder
            dc.DrawGeometry(Cylinder(Darken(bodyColor, 0.85), 6.4, bodyAlpha), null,
                Poly(-5.6, -11, 5.6, -11, 7.4, -16, -7.4, -16));
            // chisel tip
            Color tipColor = translucent ? Color.FromArgb(200, ink.R, ink.G, ink.B) : ink;
            dc.DrawGeometry(new SolidColorBrush(tipColor), null,
                Poly(0, 0, -5.2, -8.4, 5.6, -11.2, 7.2, -3.6));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null,
                Poly(0, 0, -5.2, -8.4, -1.6, -8.9, 2.4, -1.4));
            dc.DrawGeometry(Gloss(0.4), null, Rounded(-4.0, -44, 2.2, 28, 1.0));
            Outline(dc, Rounded(-7.4, -46, 14.8, 32, 3.6), 0.7);
        }

        private static void DrawPencil(DrawingContext dc, Color ink)
        {
            Color wood = Color.FromRgb(0xE3, 0xB9, 0x77);
            // barrel painted in the ink colour
            dc.DrawGeometry(Cylinder(ink, 5.6), null, Rounded(-5.6, -48, 11.2, 32, 1.4));
            // hex facet lines
            var facet = new Pen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), 0.6);
            dc.DrawLine(facet, new Point(-1.9, -47.5), new Point(-1.9, -16.5));
            dc.DrawLine(facet, new Point(1.9, -47.5), new Point(1.9, -16.5));
            // ferrule
            dc.DrawGeometry(Metal(5.6), null, Rounded(-5.6, -53.5, 11.2, 6, 0.8));
            var ridge = new Pen(new SolidColorBrush(Color.FromArgb(90, 60, 60, 60)), 0.6);
            dc.DrawLine(ridge, new Point(-5.6, -51.4), new Point(5.6, -51.4));
            dc.DrawLine(ridge, new Point(-5.6, -49.4), new Point(5.6, -49.4));
            // eraser
            dc.DrawGeometry(Cylinder(Color.FromRgb(0xF2, 0x92, 0x9A), 5.2), null,
                Rounded(-5.2, -58.5, 10.4, 5.4, 2.2));
            // sharpened wood
            dc.DrawGeometry(Cylinder(wood, 5.6), null,
                Poly(-2.2, -6.4, 2.2, -6.4, 5.6, -16.5, -5.6, -16.5));
            // graphite
            dc.DrawGeometry(Cylinder(Color.FromRgb(0x3A, 0x3A, 0x40), 2.2), null,
                Poly(0, 0, -2.2, -6.4, 2.2, -6.4));
            dc.DrawGeometry(Gloss(0.35), null, Rounded(-3.4, -46.5, 1.8, 29, 0.8));
            Outline(dc, Rounded(-5.6, -48, 11.2, 32, 1.4), 0.6);
        }

        private static void DrawBrush(DrawingContext dc, Color ink)
        {
            // handle (tapered, dark wood)
            dc.DrawGeometry(Cylinder(Color.FromRgb(0x33, 0x2A, 0x26), 5.0), null,
                Poly(-5.0, -22, 5.0, -22, 3.4, -54, -3.4, -54));
            dc.DrawGeometry(Gloss(0.4), null, Poly(-2.4, -23, -0.9, -23, -0.6, -52, -1.8, -52));
            // ferrule
            dc.DrawGeometry(Metal(5.4), null, Rounded(-5.4, -23.5, 10.8, 9.5, 1.4));
            var ridge = new Pen(new SolidColorBrush(Color.FromArgb(110, 70, 70, 70)), 0.7);
            dc.DrawLine(ridge, new Point(-5.4, -20.5), new Point(5.4, -20.5));
            dc.DrawLine(ridge, new Point(-5.4, -17.5), new Point(5.4, -17.5));

            // bristles loaded with ink
            var bristles = new StreamGeometry();
            using (StreamGeometryContext ctx = bristles.Open())
            {
                ctx.BeginFigure(new Point(0, 0), true, true);
                ctx.BezierTo(new Point(-2.4, -4.4), new Point(-4.4, -9.0),
                    new Point(-4.6, -14.2), true, false);
                ctx.LineTo(new Point(4.6, -14.2), true, false);
                ctx.BezierTo(new Point(4.2, -9.0), new Point(2.4, -4.4),
                    new Point(0, 0), true, false);
            }
            bristles.Freeze();
            var bristleBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, -14.2),
                MappingMode = BrushMappingMode.Absolute
            };
            bristleBrush.GradientStops.Add(new GradientStop(Darken(ink, 0.55), 0));
            bristleBrush.GradientStops.Add(new GradientStop(ink, 0.45));
            bristleBrush.GradientStops.Add(new GradientStop(Lighten(ink, 0.3), 1));
            bristleBrush.Freeze();
            dc.DrawGeometry(bristleBrush, null, bristles);

            var hair = new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 0.5);
            dc.DrawLine(hair, new Point(-1.4, -2.4), new Point(-2.6, -13.4));
            dc.DrawLine(hair, new Point(1.2, -2.4), new Point(2.4, -13.4));
            Outline(dc, bristles, 0.5);
        }

        private static void DrawChalk(DrawingContext dc, Color ink)
        {
            Color chalk = Lighten(ink, 0.25);
            var body = new LinearGradientBrush
            {
                StartPoint = new Point(-6.2, 0),
                EndPoint = new Point(6.2, 0),
                MappingMode = BrushMappingMode.Absolute
            };
            body.GradientStops.Add(new GradientStop(Darken(chalk, 0.7), 0));
            body.GradientStops.Add(new GradientStop(chalk, 0.4));
            body.GradientStops.Add(new GradientStop(Lighten(chalk, 0.45), 0.58));
            body.GradientStops.Add(new GradientStop(Darken(chalk, 0.78), 1));
            body.Freeze();

            dc.DrawGeometry(body, null, Rounded(-6.2, -42, 12.4, 42, 1.6));
            // worn writing end
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(255, ink.R, ink.G, ink.B)), null,
                Poly(-6.2, 0, -5.4, -3.2, -1.2, -1.4, 3.0, -3.6, 6.2, -1.0, 6.2, 0));
            // dust
            var dust = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255));
            dc.DrawEllipse(dust, null, new Point(-3.2, -12), 0.9, 0.9);
            dc.DrawEllipse(dust, null, new Point(2.6, -22), 0.7, 0.7);
            dc.DrawEllipse(dust, null, new Point(-1.6, -32), 0.8, 0.8);
            Outline(dc, Rounded(-6.2, -42, 12.4, 42, 1.6), 0.6);
        }

        private static void DrawStylus(DrawingContext dc, Color ink)
        {
            // matte aluminium body
            var body = new LinearGradientBrush
            {
                StartPoint = new Point(-4.2, 0),
                EndPoint = new Point(4.2, 0),
                MappingMode = BrushMappingMode.Absolute
            };
            body.GradientStops.Add(new GradientStop(Color.FromRgb(0xB8, 0xBC, 0xC2), 0));
            body.GradientStops.Add(new GradientStop(Color.FromRgb(0xF4, 0xF6, 0xF8), 0.42));
            body.GradientStops.Add(new GradientStop(Color.FromRgb(0xD2, 0xD6, 0xDB), 0.68));
            body.GradientStops.Add(new GradientStop(Color.FromRgb(0x8E, 0x93, 0x99), 1));
            body.Freeze();

            dc.DrawGeometry(body, null, Rounded(-4.2, -56, 8.4, 44, 2.0));
            // flat side
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null,
                Rounded(2.2, -56, 2.0, 44, 0.6));
            // colour band shows the ink colour
            dc.DrawGeometry(Cylinder(ink, 4.2), null, Rounded(-4.2, -20, 8.4, 4.0, 1.0));
            // cone + tip
            dc.DrawGeometry(body, null, Poly(-1.5, -5.5, 1.5, -5.5, 4.2, -12.5, -4.2, -12.5));
            dc.DrawGeometry(Cylinder(Color.FromRgb(0x2C, 0x2C, 0x30), 1.6), null,
                Poly(0, 0, -1.5, -5.5, 1.5, -5.5));
            dc.DrawGeometry(new SolidColorBrush(ink), null, Poly(0, 0, -0.85, -2.4, 0.85, -2.4));
            Outline(dc, Rounded(-4.2, -56, 8.4, 44, 2.0), 0.6);
        }

        #endregion

        #region Centered artwork (origin is the hotspot)

        private static void DrawCentered(DrawingContext dc, int style, Color ink, double inkWidth)
        {
            // pen width maps to a comfortable on screen radius
            double r = Clamp(inkWidth * 1.6 + 4.0, 5.0, 24.0);

            switch (style)
            {
                case StylePrecisionRing:
                {
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 3.4),
                        new Point(0, 0), r, r);
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), 2.6),
                        new Point(0, 0), r, r);
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(ink), 1.6), new Point(0, 0), r, r);
                    dc.DrawEllipse(new SolidColorBrush(ink), null, new Point(0, 0), 1.3, 1.3);
                    break;
                }
                case StyleCrosshair:
                {
                    double arm = r + 6;
                    var shadow = new Pen(new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)), 3.0);
                    var line = new Pen(new SolidColorBrush(ink), 1.5);
                    var halo = new Pen(new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), 2.4);
                    for (int pass = 0; pass < 3; pass++)
                    {
                        Pen p = pass == 0 ? shadow : (pass == 1 ? halo : line);
                        dc.DrawLine(p, new Point(-arm, 0), new Point(-4, 0));
                        dc.DrawLine(p, new Point(4, 0), new Point(arm, 0));
                        dc.DrawLine(p, new Point(0, -arm), new Point(0, -4));
                        dc.DrawLine(p, new Point(0, 4), new Point(0, arm));
                    }
                    dc.DrawEllipse(new SolidColorBrush(ink),
                        new Pen(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), 1.0),
                        new Point(0, 0), 1.8, 1.8);
                    break;
                }
                case StyleNeonGlow:
                {
                    var halo = new RadialGradientBrush();
                    halo.GradientStops.Add(new GradientStop(
                        Color.FromArgb(210, ink.R, ink.G, ink.B), 0));
                    halo.GradientStops.Add(new GradientStop(
                        Color.FromArgb(120, ink.R, ink.G, ink.B), 0.45));
                    halo.GradientStops.Add(new GradientStop(
                        Color.FromArgb(0, ink.R, ink.G, ink.B), 1));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, new Point(0, 0), r + 8, r + 8);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(235, ink.R, ink.G, ink.B)),
                        new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), 1.2),
                        new Point(0, 0), r * 0.55, r * 0.55);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), null,
                        new Point(-r * 0.18, -r * 0.18), r * 0.16, r * 0.16);
                    break;
                }
                default: // ink dot
                {
                    var fill = new RadialGradientBrush
                    {
                        GradientOrigin = new Point(0.35, 0.3),
                        Center = new Point(0.5, 0.5),
                        RadiusX = 0.6,
                        RadiusY = 0.6
                    };
                    fill.GradientStops.Add(new GradientStop(Lighten(ink, 0.5), 0));
                    fill.GradientStops.Add(new GradientStop(ink, 0.55));
                    fill.GradientStops.Add(new GradientStop(Darken(ink, 0.72), 1));
                    fill.Freeze();

                    dc.DrawEllipse(fill,
                        new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), 1.6),
                        new Point(0, 0), r, r);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), null,
                        new Point(-r * 0.3, -r * 0.32), r * 0.22, r * 0.22);
                    break;
                }
            }
        }

        #endregion

        #region Drawing helpers

        private static void Outline(DrawingContext dc, Geometry geometry, double thickness)
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), thickness);
            pen.Freeze();
            dc.DrawGeometry(null, pen, geometry);
        }

        private static Geometry Rounded(double x, double y, double w, double h, double r)
        {
            var g = new RectangleGeometry(new Rect(x, y, w, h), r, r);
            g.Freeze();
            return g;
        }

        private static Geometry Poly(params double[] pts)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(new Point(pts[0], pts[1]), true, true);
                for (int i = 2; i + 1 < pts.Length; i += 2)
                    ctx.LineTo(new Point(pts[i], pts[i + 1]), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Brush Cylinder(Color c, double halfWidth, byte alpha = 255)
        {
            var b = new LinearGradientBrush
            {
                StartPoint = new Point(-halfWidth, 0),
                EndPoint = new Point(halfWidth, 0),
                MappingMode = BrushMappingMode.Absolute
            };
            b.GradientStops.Add(new GradientStop(WithAlpha(Darken(c, 0.5), alpha), 0));
            b.GradientStops.Add(new GradientStop(WithAlpha(Darken(c, 0.8), alpha), 0.16));
            b.GradientStops.Add(new GradientStop(WithAlpha(Lighten(c, 0.5), alpha), 0.42));
            b.GradientStops.Add(new GradientStop(WithAlpha(c, alpha), 0.64));
            b.GradientStops.Add(new GradientStop(WithAlpha(Darken(c, 0.58), alpha), 1));
            b.Freeze();
            return b;
        }

        private static Brush Metal(double halfWidth)
        {
            var b = new LinearGradientBrush
            {
                StartPoint = new Point(-halfWidth, 0),
                EndPoint = new Point(halfWidth, 0),
                MappingMode = BrushMappingMode.Absolute
            };
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x6E, 0x74, 0x7C), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0xD8, 0xDD, 0xE3), 0.34));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0xFA, 0xFB, 0xFC), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0xA7, 0xAE, 0xB6), 0.72));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x5B, 0x61, 0x69), 1));
            b.Freeze();
            return b;
        }

        private static Brush Gloss(double strength)
        {
            var b = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            byte a = (byte)Clamp(255 * strength, 0, 255);
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(a, 255, 255, 255), 0.35));
            b.GradientStops.Add(new GradientStop(
                Color.FromArgb((byte)(a * 0.6), 255, 255, 255), 0.75));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
            b.Freeze();
            return b;
        }

        private static Color Opaque(Color c)
        {
            return Color.FromRgb(c.R, c.G, c.B);
        }

        private static Color WithAlpha(Color c, byte a)
        {
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        private static Color Lighten(Color c, double amount)
        {
            return Color.FromArgb(c.A,
                (byte)Clamp(c.R + (255 - c.R) * amount, 0, 255),
                (byte)Clamp(c.G + (255 - c.G) * amount, 0, 255),
                (byte)Clamp(c.B + (255 - c.B) * amount, 0, 255));
        }

        private static Color Darken(Color c, double factor)
        {
            return Color.FromArgb(c.A,
                (byte)Clamp(c.R * factor, 0, 255),
                (byte)Clamp(c.G * factor, 0, 255),
                (byte)Clamp(c.B * factor, 0, 255));
        }

        private static double Clamp(double v, double min, double max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        #endregion

        #region Bitmap -> Win32 cursor

        /// <summary>
        /// Packs the rendered bitmap into an in-memory .cur (32bpp BGRA) and hands it to WPF.
        /// </summary>
        private static Cursor BuildCursor(BitmapSource bitmap, int px, int hotX, int hotY)
        {
            // cursors expect straight (non premultiplied) alpha
            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            converted.Freeze();

            int stride = px * 4;
            byte[] pixels = new byte[stride * px];
            converted.CopyPixels(pixels, stride, 0);

            int maskStride = ((px + 31) / 32) * 4;
            int imageBytes = 40 + stride * px + maskStride * px;

            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);

            // ICONDIR
            w.Write((short)0);
            w.Write((short)2);            // 2 = cursor
            w.Write((short)1);            // one image
            // ICONDIRENTRY
            w.Write((byte)(px >= 256 ? 0 : px));
            w.Write((byte)(px >= 256 ? 0 : px));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((short)hotX);
            w.Write((short)hotY);
            w.Write(imageBytes);
            w.Write(22);                  // offset of the image data
            // BITMAPINFOHEADER
            w.Write(40);
            w.Write(px);
            w.Write(px * 2);              // XOR + AND stacked
            w.Write((short)1);
            w.Write((short)32);
            w.Write(0);
            w.Write(stride * px + maskStride * px);
            w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            // colour data, bottom-up
            for (int y = px - 1; y >= 0; y--) w.Write(pixels, y * stride, stride);
            // AND mask (unused for 32bpp, must still be present)
            w.Write(new byte[maskStride * px]);

            w.Flush();
            ms.Position = 0;
            return new Cursor(ms);
        }

        #endregion
    }

// ════════════════════════════════════════════════════════════════════════════════
// PART 3: UI INTEGRATION CODE (paste into your MainWindow.xaml.cs)
// ════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Add these fields and methods to your MainWindow or settings window class.
    /// Replace 'inkCanvas' with your InkCanvas control name.
    /// Replace 'Settings.Canvas' with your settings object.
    /// </summary>
    public partial class PenCursorUILogic
    {
        // === FIELDS ===
        // private readonly List<Button> penCursorGalleryButtons = new List<Button>();
        // private InkCanvas inkCanvas;              // your InkCanvas control
        // private PenCursorSettings Settings;       // your settings object

        /// <summary>
        /// Gets the ink color to tint the cursor with.
        /// If PenCursorFollowsInkColor is off, uses dark grey.
        /// </summary>
        private Color GetPenCursorInkColor(InkCanvas inkCanvas, PenCursorSettings settings)
        {
            if (settings != null && !settings.PenCursorFollowsInkColor)
                return Color.FromRgb(0x2B, 0x2B, 0x33);

            Color color = Colors.Black;
            try { color = inkCanvas.DefaultDrawingAttributes.Color; } catch { }
            return Color.FromRgb(color.R, color.G, color.B);
        }

        /// <summary>
        /// Applies (or clears) the selected pen cursor on the ink canvas.
        /// Call this after changing pen color, cursor style, or editing mode.
        /// </summary>
        private void ApplyPenCursor(InkCanvas inkCanvas, PenCursorSettings settings)
        {
            if (inkCanvas == null || settings == null) return;

            try
            {
                bool wantsPenCursor = settings.IsShowCursor &&
                    inkCanvas.EditingMode == InkCanvasEditingMode.Ink;

                if (!wantsPenCursor)
                {
                    if (inkCanvas.Cursor != null) inkCanvas.Cursor = null;
                    inkCanvas.ForceCursor = false;
                    return;
                }

                Cursor cursor = PenCursorHelper.GetCursor(
                    settings.PenCursorStyle,
                    GetPenCursorInkColor(inkCanvas, settings),
                    settings.InkWidth,
                    settings.PenCursorSize);

                // null = "System" design, let InkCanvas draw its own stylus cursor
                if (!ReferenceEquals(inkCanvas.Cursor, cursor)) inkCanvas.Cursor = cursor;
                inkCanvas.ForceCursor = (cursor != null);
            }
            catch (Exception) { }
        }

        /// <summary>
        /// Builds the pen cursor gallery (grid of buttons) in a WrapPanel.
        /// Call once on settings page load.
        /// </summary>
        private void BuildPenCursorGallery(
            WrapPanel galleryPanel,
            List<Button> buttonList,
            InkCanvas inkCanvas,
            PenCursorSettings settings)
        {
            if (galleryPanel == null) return;

            galleryPanel.Children.Clear();
            buttonList.Clear();

            Color ink = GetPenCursorInkColor(inkCanvas, settings);
            double inkWidth = settings != null ? settings.InkWidth : 2.5;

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
                    ToolTip = style.Name + " — " + style.Description
                };
                // Wire up button.Click += YourClickHandler;

                buttonList.Add(button);
                galleryPanel.Children.Add(button);
            }

            UpdatePenCursorGallerySelection(buttonList, settings);
        }

        /// <summary>Highlights the selected cursor style button.</summary>
        private void UpdatePenCursorGallerySelection(List<Button> buttonList, PenCursorSettings settings)
        {
            foreach (Button button in buttonList)
            {
                bool isSelected = (int)button.Tag == settings.PenCursorStyle;
                button.BorderBrush = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0x00, 0x88, 0xFF) : Color.FromRgb(0xDD, 0xDD, 0xE3));
                button.Background = new SolidColorBrush(isSelected
                    ? Color.FromRgb(0xE6, 0xF2, 0xFF) : Colors.White);
            }
        }

        /// <summary>Handle gallery button click — set the new style.</summary>
        private void OnPenCursorGalleryItemClick(
            Button button, List<Button> buttonList,
            InkCanvas inkCanvas, PenCursorSettings settings)
        {
            if (button == null || !(button.Tag is int)) return;
            settings.PenCursorStyle = (int)button.Tag;
            UpdatePenCursorGallerySelection(buttonList, settings);

            // Auto-enable cursor if it was off
            if (!settings.IsShowCursor) settings.IsShowCursor = true;

            ApplyPenCursor(inkCanvas, settings);
        }
    }

// ════════════════════════════════════════════════════════════════════════════════
// PART 4: XAML SNIPPET (paste into your settings panel in MainWindow.xaml)
// ════════════════════════════════════════════════════════════════════════════════

/*
<!-- Pen Cursor Settings UI -->
<StackPanel Margin="10">
    <!-- Toggle to show/hide cursor -->
    <CheckBox Name="CheckBoxShowCursor" Content="Show Pen Cursor" IsChecked="False"/>

    <!-- Cursor Design Label -->
    <TextBlock Text="Pen Cursor Design" FontSize="14" Margin="0,8,0,4"/>
    <TextBlock Text="Pick the pen you want to see while drawing." 
               TextWrapping="Wrap" Foreground="#666666" Margin="0,0,0,4"/>

    <!-- Gallery of cursor designs (populated programmatically) -->
    <Border Background="#FFF7F7FA" BorderBrush="#FFE2E2E8" BorderThickness="1" 
            CornerRadius="8" Padding="4">
        <WrapPanel Name="PenCursorGalleryPanel" Orientation="Horizontal"/>
    </Border>

    <!-- Cursor Size -->
    <TextBlock Text="Pen Cursor Size" FontSize="14" Margin="0,8,0,4"/>
    <ComboBox Name="ComboBoxPenCursorSize" SelectedIndex="1" 
              SelectionChanged="ComboBoxPenCursorSize_SelectionChanged">
        <ComboBoxItem Content="Small"/>
        <ComboBoxItem Content="Medium (Default)"/>
        <ComboBoxItem Content="Large"/>
        <ComboBoxItem Content="Extra Large"/>
    </ComboBox>

    <!-- Match ink color toggle -->
    <CheckBox Name="CheckBoxPenCursorFollowsColor" 
              Content="Match Cursor to Pen Colour" IsChecked="True" Margin="0,8,0,0"/>
</StackPanel>
*/

// ════════════════════════════════════════════════════════════════════════════════
// PART 5: QUICK USAGE EXAMPLE
// ════════════════════════════════════════════════════════════════════════════════

/*
MINIMUM CODE TO GET A PEN CURSOR WORKING:
==========================================

// 1. Add PenCursorHelper class to your project (PART 2 above)
// 2. In your window where you have an InkCanvas:

using YourProject.Helpers;

// When user starts inking or changes pen color:
private void SetPenCursor()
{
    // Parameters:
    //   style: 0-12 (see StyleSystem through StyleNeonGlow)
    //   inkColor: the current drawing color
    //   inkWidth: current pen width (e.g. 2.5)
    //   sizeIndex: 0=Small, 1=Medium, 2=Large, 3=ExtraLarge
    
    Cursor cursor = PenCursorHelper.GetCursor(
        PenCursorHelper.StyleSignaturePen,   // or any style 0-12
        inkCanvas.DefaultDrawingAttributes.Color,
        inkCanvas.DefaultDrawingAttributes.Width,
        1  // medium size
    );
    
    if (cursor != null)
    {
        inkCanvas.Cursor = cursor;
        inkCanvas.ForceCursor = true;
    }
    else
    {
        // StyleSystem returns null — use default cursor
        inkCanvas.Cursor = null;
        inkCanvas.ForceCursor = false;
    }
}

// Call SetPenCursor() when:
//   - User selects a pen design from gallery
//   - User changes ink color
//   - User switches to Ink editing mode
//   - App starts (to restore saved preference)

// For settings preview thumbnails:
ImageSource preview = PenCursorHelper.GetPreview(
    PenCursorHelper.StyleFountainPen, Colors.Blue, 2.5, 64);
myImage.Source = preview;
*/

} // end namespace
