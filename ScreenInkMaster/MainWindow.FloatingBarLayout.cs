using ScreenInkMaster.Helpers;
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace ScreenInkMaster
{
    /// <summary>
    /// Layout safety for the floating toolbar: tap tolerance, on-screen clamping
    /// and keeping the toolbar pop-outs inside the visible work area.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// How much of the toolbar must stay inside the window. Dragging it further
        /// leaves this many pixels reachable so the user can always drag it back.
        /// </summary>
        private const double MinVisibleFloatingBarPx = 48d;

        /// <summary>Breathing room between a pop-out panel and the window edge.</summary>
        private const double PopOutEdgePaddingPx = 8d;

        #region Tap tolerance

        /// <summary>
        /// Treats a press/release pair as a click when the pointer barely moved.
        /// Finger and stylus taps always drift a pixel or two, so comparing the
        /// two points for exact equality would swallow most touch taps.
        /// </summary>
        private static bool IsTapWithinClickTolerance(Point pressedAt, Point releasedAt)
        {
            // SystemParameters values honour the user's drag sensitivity; the floor
            // keeps the tolerance usable on devices that report a 1px threshold.
            var toleranceX = Math.Max(SystemParameters.MinimumHorizontalDragDistance, 6d);
            var toleranceY = Math.Max(SystemParameters.MinimumVerticalDragDistance, 6d);

            return Math.Abs(releasedAt.X - pressedAt.X) <= toleranceX
                   && Math.Abs(releasedAt.Y - pressedAt.Y) <= toleranceY;
        }

        #endregion

        #region On-screen clamping

        /// <summary>
        /// Width and height the element actually occupies on screen, including the
        /// scale applied through <see cref="FrameworkElement.LayoutTransform" />.
        /// </summary>
        private static Size GetRenderedSize(FrameworkElement element)
        {
            if (element == null) return Size.Empty;

            var scaleX = 1d;
            var scaleY = 1d;
            if (element.LayoutTransform is ScaleTransform scale)
            {
                if (scale.ScaleX > 0) scaleX = scale.ScaleX;
                if (scale.ScaleY > 0) scaleY = scale.ScaleY;
            }

            return new Size(element.ActualWidth * scaleX, element.ActualHeight * scaleY);
        }

        /// <summary>
        /// Size of the area the floating toolbar is positioned inside. The window
        /// covers the screen, so this is effectively the screen bounds.
        /// </summary>
        private Size GetFloatingBarHostSize()
        {
            var width = Main_Grid?.ActualWidth ?? 0d;
            var height = Main_Grid?.ActualHeight ?? 0d;

            if (width <= 0) width = ActualWidth;
            if (height <= 0) height = ActualHeight;

            // Before the first layout pass nothing has a size yet.
            if (width <= 0) width = SystemParameters.WorkArea.Width;
            if (height <= 0) height = SystemParameters.WorkArea.Height;

            return new Size(width, height);
        }

        /// <summary>
        /// Constrains a toolbar position so part of it always stays reachable.
        /// Without this the toolbar can be dragged off screen with no way back.
        /// </summary>
        private Point ClampFloatingBarPosition(FrameworkElement target, double left, double top)
        {
            var host = GetFloatingBarHostSize();
            var size = GetRenderedSize(target);

            var width = size.Width > 0 ? size.Width : MinVisibleFloatingBarPx;
            var height = size.Height > 0 ? size.Height : MinVisibleFloatingBarPx;

            // Never demand more visible pixels than the element actually has.
            var keepX = Math.Min(MinVisibleFloatingBarPx, width);
            var keepY = Math.Min(MinVisibleFloatingBarPx, height);

            var minLeft = keepX - width;
            var maxLeft = Math.Max(minLeft, host.Width - keepX);
            var minTop = keepY - height;
            var maxTop = Math.Max(minTop, host.Height - keepY);

            return new Point(
                Math.Min(Math.Max(left, minLeft), maxLeft),
                Math.Min(Math.Max(top, minTop), maxTop));
        }

        #endregion

        #region Work area helpers

        /// <summary>
        /// Horizontally centred toolbar position just above the bottom of the work
        /// area. Uses the work area rather than the raw screen size so the toolbar
        /// is not hidden behind the taskbar.
        /// </summary>
        private Point GetDefaultFloatingBarPosition()
        {
            var workArea = SystemParameters.WorkArea;
            var barWidth = GetRenderedSize(ViewboxFloatingBar).Width;
            if (barWidth <= 0) barWidth = 284d; // matches the collapsed default width

            return new Point(
                workArea.Left + Math.Max(0, (workArea.Width - barWidth) / 2),
                workArea.Top + Math.Max(0, workArea.Height - 80));
        }

        /// <summary>Moves the toolbar to its default docked position.</summary>
        private void MoveFloatingBarToDefaultPosition()
        {
            var position = GetDefaultFloatingBarPosition();
            SetFloatingBarPosition(position.X, position.Y);
        }

        /// <summary>True when the toolbar already sits at its default position.</summary>
        private bool IsFloatingBarAtDefaultPosition()
        {
            var expected = GetDefaultFloatingBarPosition();
            var current = ViewboxFloatingBar.Margin;

            return Math.Abs(current.Left - expected.X) < 1d
                   && Math.Abs(current.Top - expected.Y) < 1d;
        }

        #endregion

        #region Pop-out panels

        /// <summary>
        /// Toolbar pop-outs (shape picker, quick settings, clear confirmation) are
        /// placed with fixed negative margins, which assumes the toolbar sits near
        /// the bottom of the screen. Once the panel is laid out this nudges it back
        /// inside the window so it cannot open off screen.
        /// </summary>
        private void KeepPopOutInsideWindow(FrameworkElement panel)
        {
            if (panel == null) return;

            // Measure after the layout pass, otherwise the panel has no size yet.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                try
                {
                    ApplyPopOutOffset(panel);
                }
                catch (Exception ex)
                {
                    // A pop-out that cannot be measured is a cosmetic problem, never
                    // a reason to interrupt the user.
                    LogHelper.WriteLogToFile(
                        $"KeepPopOutInsideWindow failed for {panel.Name}: {ex.Message}",
                        LogHelper.LogType.Error);
                }
            }));
        }

        private void ApplyPopOutOffset(FrameworkElement panel)
        {
            if (panel.Visibility != Visibility.Visible) return;
            if (Main_Grid == null || !panel.IsDescendantOf(Main_Grid)) return;

            var offset = panel.RenderTransform as TranslateTransform;
            if (offset == null)
            {
                offset = new TranslateTransform();
                panel.RenderTransform = offset;
            }

            // Measure the untranslated position so repeated calls do not accumulate.
            offset.X = 0;
            offset.Y = 0;
            panel.UpdateLayout();

            if (panel.ActualWidth <= 0 || panel.ActualHeight <= 0) return;

            var toRoot = panel.TransformToAncestor(Main_Grid);
            var topLeft = toRoot.Transform(new Point(0, 0));
            var bottomRight = toRoot.Transform(new Point(panel.ActualWidth, panel.ActualHeight));

            // The pop-out sits inside a scaled Viewbox, so a correction expressed in
            // window pixels has to be divided by that scale to become a local offset.
            var scaleX = (bottomRight.X - topLeft.X) / panel.ActualWidth;
            var scaleY = (bottomRight.Y - topLeft.Y) / panel.ActualHeight;
            if (scaleX <= 0 || scaleY <= 0) return;

            var host = GetFloatingBarHostSize();
            var minX = PopOutEdgePaddingPx;
            var minY = PopOutEdgePaddingPx;
            var maxX = host.Width - PopOutEdgePaddingPx;
            var maxY = host.Height - PopOutEdgePaddingPx;

            var correctionX = 0d;
            var correctionY = 0d;

            // Push in from the far edge first, then from the near edge, so a panel
            // taller or wider than the window stays anchored to the top left.
            if (bottomRight.X > maxX) correctionX = maxX - bottomRight.X;
            if (topLeft.X + correctionX < minX) correctionX = minX - topLeft.X;

            if (bottomRight.Y > maxY) correctionY = maxY - bottomRight.Y;
            if (topLeft.Y + correctionY < minY) correctionY = minY - topLeft.Y;

            offset.X = correctionX / scaleX;
            offset.Y = correctionY / scaleY;
        }

        #endregion
    }
}
