using ScreenInkMaster.Helpers;
using iNKORE.UI.WPF.Modern.Controls;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace ScreenInkMaster
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        System.Threading.Mutex mutex;

        public static string[] StartArgs = null;
        public static string RootPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Screen Ink Master") + Path.DirectorySeparatorChar;

        public App()
        {
            this.Startup += new StartupEventHandler(App_Startup);
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            ScreenInkMaster.MainWindow.ShowNewMessage("Sorry, an unexpected error occurred. Screen Ink Master may be unstable.\nPlease save your ink and restart the application.", true);
            LogHelper.NewLog(e.Exception.ToString());
            e.Handled = true;
        }

        void App_Startup(object sender, StartupEventArgs e)
        {
            LogHelper.NewLog(string.Format("Screen Ink Master Starting (Version: {0})", Assembly.GetExecutingAssembly().GetName().Version.ToString()));

            bool ret;
            mutex = new System.Threading.Mutex(true, "Screen_Ink_Master", out ret);

            if (!ret && !e.Args.Contains("-m")) //-m multiple
            {
                LogHelper.NewLog("Detected existing instance");
                MessageBox.Show("Another instance is already running");
                LogHelper.NewLog("Screen Ink Master automatically closed");
                Environment.Exit(0);
            }

            StartArgs = e.Args;

            Directory.CreateDirectory(RootPath);
            // Microsoft Store builds are updated by Microsoft Store.
            // No third-party update or notice server is contacted at startup.
        }

        #region Stylus (pen) drag-to-scroll support

        // Pen input in WPF arrives as stylus events and is not turned into manipulations,
        // so ScrollViewer.PanningMode never kicks in for a digitizer pen. These handlers
        // implement drag-to-scroll manually while still letting a simple tap click controls.

        private const double StylusPanThreshold = 8.0; // px before a tap becomes a pan
        private int _panStylusId = -1;
        private ScrollViewerEx _panScrollViewer;
        private Point _panStartPoint;
        private double _panStartVerticalOffset;
        private double _panStartHorizontalOffset;
        private bool _isStylusPanning;

        private void ScrollViewer_PreviewStylusDown(object sender, System.Windows.Input.StylusDownEventArgs e)
        {
            var scrollViewer = sender as ScrollViewerEx;
            if (scrollViewer == null) return;

            _panScrollViewer = scrollViewer;
            _panStylusId = e.StylusDevice.Id;
            _panStartPoint = e.GetPosition(scrollViewer);
            _panStartVerticalOffset = scrollViewer.VerticalOffset;
            _panStartHorizontalOffset = scrollViewer.HorizontalOffset;
            _isStylusPanning = false;
            // Not handled: a tap should still reach buttons, sliders, combo boxes, ...
        }

        private void ScrollViewer_PreviewStylusMove(object sender, System.Windows.Input.StylusEventArgs e)
        {
            if (_panScrollViewer == null || !ReferenceEquals(sender, _panScrollViewer)) return;
            if (e.StylusDevice == null || e.StylusDevice.Id != _panStylusId) return;

            Point current = e.GetPosition(_panScrollViewer);
            double deltaY = _panStartPoint.Y - current.Y;
            double deltaX = _panStartPoint.X - current.X;

            if (!_isStylusPanning)
            {
                if (Math.Abs(deltaY) < StylusPanThreshold && Math.Abs(deltaX) < StylusPanThreshold) return;

                _isStylusPanning = true;
                // Capturing cancels any pending press on the control under the pen,
                // so dragging over a button does not activate it.
                _panScrollViewer.CaptureStylus();
            }

            if (_panScrollViewer.ScrollableHeight > 0)
                _panScrollViewer.ScrollToVerticalOffset(_panStartVerticalOffset + deltaY);
            if (_panScrollViewer.ScrollableWidth > 0)
                _panScrollViewer.ScrollToHorizontalOffset(_panStartHorizontalOffset + deltaX);

            e.Handled = true;
        }

        private void ScrollViewer_PreviewStylusUp(object sender, System.Windows.Input.StylusEventArgs e)
        {
            if (_panScrollViewer == null || !ReferenceEquals(sender, _panScrollViewer)) return;

            bool wasPanning = _isStylusPanning;
            if (wasPanning)
            {
                _panScrollViewer.ReleaseStylusCapture();
                e.Handled = true;
            }

            ResetStylusPan();
        }

        private void ScrollViewer_PreviewStylusSystemGesture(object sender, System.Windows.Input.StylusSystemGestureEventArgs e)
        {
            // Suppress flick / hold / drag gestures once we are panning ourselves.
            if (_isStylusPanning && ReferenceEquals(sender, _panScrollViewer)) e.Handled = true;
        }

        private void ResetStylusPan()
        {
            _isStylusPanning = false;
            _panStylusId = -1;
            _panScrollViewer = null;
        }

        #endregion

        private void ScrollViewer_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            try
            {
                if (System.Windows.Forms.SystemInformation.MouseWheelScrollLines == -1)
                    e.Handled = false;
                else
                    try
                    {
                        ScrollViewerEx SenderScrollViewer = (ScrollViewerEx)sender;
                        SenderScrollViewer.ScrollToVerticalOffset(SenderScrollViewer.VerticalOffset - e.Delta * 10 * System.Windows.Forms.SystemInformation.MouseWheelScrollLines / (double)120);
                        e.Handled = true;
                    }
                    catch
                    {
                    }
            }
            catch
            {
            }
        }
    }
}
