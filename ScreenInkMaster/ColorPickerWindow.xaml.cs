using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfCanvas = System.Windows.Controls.Canvas;

namespace ScreenInkMaster
{
    public partial class ColorPickerWindow : Window
    {
        public Color SelectedColor { get; private set; }
        public bool ColorSelected { get; private set; } = false;

        private static List<string> _recentColors = new List<string>();
        private static readonly string RecentColorsFile = App.RootPath + "RecentColors.json";
        private bool _isUpdating = false;
        private bool _isLoaded = false;
        private bool _isDraggingSpectrum = false;
        private bool _isDraggingHue = false;
        private double _currentHue = 0;
        private double _currentSat = 1;
        private double _currentVal = 1;

        private static readonly string[] CommonColors = new string[]
        {
            "#FF000000", "#FF333333", "#FF555555", "#FF777777", "#FF999999", "#FFBBBBBB", "#FFDDDDDD", "#FFFFFFFF",
            "#FFFF0000", "#FFFF4400", "#FFFF8800", "#FFFFCC00", "#FFFFFF00", "#FFCCFF00", "#FF88FF00", "#FF00FF00",
            "#FF00FF88", "#FF00FFCC", "#FF00FFFF", "#FF00CCFF", "#FF0088FF", "#FF0044FF", "#FF0000FF", "#FF4400FF",
            "#FF8800FF", "#FFCC00FF", "#FFFF00FF", "#FFFF00CC", "#FFFF0088", "#FFFF0044",
            "#FF800000", "#FF804000", "#FF808000", "#FF008000", "#FF008080", "#FF000080", "#FF800080", "#FF804040",
            "#FFFF6666", "#FFFFAA66", "#FFFFFFAA", "#FFAAFFAA", "#FFAAFFFF", "#FFAAAAFF", "#FFFFAAFF", "#FFFFD4AA"
        };

        public ColorPickerWindow()
        {
            InitializeComponent();
            LoadRecentColors();
        }

        public ColorPickerWindow(Color initialColor) : this()
        {
            SelectedColor = initialColor;
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);

            try
            {
                PopulateCommonColors();
                DisplayRecentColors();

                _isUpdating = true;
                byte r = SelectedColor.R;
                byte g = SelectedColor.G;
                byte b = SelectedColor.B;
                byte a = SelectedColor.A;

                // If color is fully transparent black (default), use red
                if (r == 0 && g == 0 && b == 0 && a == 0)
                {
                    r = 255; a = 255;
                }

                SliderRed.Value = r;
                SliderGreen.Value = g;
                SliderBlue.Value = b;
                SliderAlpha.Value = a;
                _isUpdating = false;

                RgbToHsv(r, g, b, out _currentHue, out _currentSat, out _currentVal);
                RefreshSpectrumVisuals();
                RefreshPreview();

                _isLoaded = true;
            }
            catch { _isLoaded = true; }
        }

        #region Color Spectrum

        private void CanvasColorSpectrum_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSpectrum = true;
            GridColorSpectrum.CaptureMouse();
            PickSpectrumColor(e.GetPosition(GridColorSpectrum));
        }

        private void CanvasColorSpectrum_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingSpectrum)
                PickSpectrumColor(e.GetPosition(GridColorSpectrum));
        }

        private void CanvasColorSpectrum_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSpectrum = false;
            GridColorSpectrum.ReleaseMouseCapture();
        }

        private void Spectrum_TouchDown(object sender, TouchEventArgs e)
        {
            e.Handled = true;
            _isDraggingSpectrum = true;
            PickSpectrumColor(e.GetTouchPoint(GridColorSpectrum).Position);
        }

        private void Spectrum_TouchMove(object sender, TouchEventArgs e)
        {
            if (!_isDraggingSpectrum) return;
            e.Handled = true;
            PickSpectrumColor(e.GetTouchPoint(GridColorSpectrum).Position);
        }

        private void Spectrum_TouchUp(object sender, TouchEventArgs e)
        {
            e.Handled = true;
            _isDraggingSpectrum = false;
        }

        private void PickSpectrumColor(Point pos)
        {
            double w = GridColorSpectrum.ActualWidth;
            double h = GridColorSpectrum.ActualHeight;
            if (w <= 0 || h <= 0) return;

            double x = Math.Max(0, Math.Min(pos.X, w));
            double y = Math.Max(0, Math.Min(pos.Y, h));

            _currentSat = x / w;
            _currentVal = 1.0 - (y / h);

            WpfCanvas.SetLeft(SpectrumSelector, x - 7);
            WpfCanvas.SetTop(SpectrumSelector, y - 7);

            Color rgb = HsvToRgb(_currentHue, _currentSat, _currentVal);
            _isUpdating = true;
            SliderRed.Value = rgb.R;
            SliderGreen.Value = rgb.G;
            SliderBlue.Value = rgb.B;
            _isUpdating = false;
            RefreshPreview();
        }

        #endregion

        #region Hue Bar

        private void CanvasHueBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingHue = true;
            CanvasHueBar.CaptureMouse();
            PickHue(e.GetPosition(CanvasHueBar));
        }

        private void CanvasHueBar_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingHue)
                PickHue(e.GetPosition(CanvasHueBar));
        }

        private void CanvasHueBar_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDraggingHue = false;
            CanvasHueBar.ReleaseMouseCapture();
        }

        private void HueBar_TouchDown(object sender, TouchEventArgs e)
        {
            e.Handled = true;
            _isDraggingHue = true;
            PickHue(e.GetTouchPoint(CanvasHueBar).Position);
        }

        private void HueBar_TouchMove(object sender, TouchEventArgs e)
        {
            if (!_isDraggingHue) return;
            e.Handled = true;
            PickHue(e.GetTouchPoint(CanvasHueBar).Position);
        }

        private void HueBar_TouchUp(object sender, TouchEventArgs e)
        {
            e.Handled = true;
            _isDraggingHue = false;
        }

        private void PickHue(Point pos)
        {
            double h = CanvasHueBar.ActualHeight;
            if (h <= 0) return;

            double y = Math.Max(0, Math.Min(pos.Y, h));
            _currentHue = (y / h) * 360.0;

            WpfCanvas.SetTop(HueIndicator, y - 2);
            HueIndicator.Width = CanvasHueBar.ActualWidth;

            RectHueBase.Fill = new SolidColorBrush(HsvToRgb(_currentHue, 1, 1));

            Color rgb = HsvToRgb(_currentHue, _currentSat, _currentVal);
            _isUpdating = true;
            SliderRed.Value = rgb.R;
            SliderGreen.Value = rgb.G;
            SliderBlue.Value = rgb.B;
            _isUpdating = false;
            RefreshPreview();
        }

        #endregion

        #region Sliders

        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdating || !_isLoaded) return;

            byte r = (byte)SliderRed.Value;
            byte g = (byte)SliderGreen.Value;
            byte b = (byte)SliderBlue.Value;

            RgbToHsv(r, g, b, out _currentHue, out _currentSat, out _currentVal);
            RefreshSpectrumVisuals();
            RefreshPreview();
        }

        #endregion

        #region Visual Updates

        private void RefreshSpectrumVisuals()
        {
            if (GridColorSpectrum == null || CanvasHueBar == null || RectHueBase == null) return;

            double w = GridColorSpectrum.ActualWidth;
            double h = GridColorSpectrum.ActualHeight;
            if (w <= 0) w = 440;
            if (h <= 0) h = 200;

            // Hue bar indicator
            double hueBarH = CanvasHueBar.ActualHeight;
            if (hueBarH <= 0) hueBarH = 200;
            double hueY = (_currentHue / 360.0) * hueBarH;
            WpfCanvas.SetTop(HueIndicator, Math.Max(0, hueY - 2));
            HueIndicator.Width = CanvasHueBar.ActualWidth > 0 ? CanvasHueBar.ActualWidth : 20;

            // Spectrum hue background
            RectHueBase.Fill = new SolidColorBrush(HsvToRgb(_currentHue, 1, 1));

            // Selector position
            double selX = _currentSat * w;
            double selY = (1.0 - _currentVal) * h;
            WpfCanvas.SetLeft(SpectrumSelector, Math.Max(-7, selX - 7));
            WpfCanvas.SetTop(SpectrumSelector, Math.Max(-7, selY - 7));
        }

        private void RefreshPreview()
        {
            if (SliderRed == null || SliderGreen == null || SliderBlue == null || SliderAlpha == null) return;
            if (ColorPreviewBrush == null || TextBlockHexValue == null) return;

            byte r = (byte)SliderRed.Value;
            byte g = (byte)SliderGreen.Value;
            byte b = (byte)SliderBlue.Value;
            byte a = (byte)SliderAlpha.Value;

            Color color = Color.FromArgb(a, r, g, b);
            ColorPreviewBrush.Color = color;

            string hexStr = $"#{a:X2}{r:X2}{g:X2}{b:X2}";
            TextBlockHexValue.Text = hexStr;
            if (TextBoxHexInput != null)
                TextBoxHexInput.Text = hexStr;

            double brightness = (0.299 * r + 0.587 * g + 0.114 * b) * (a / 255.0);
            TextBlockHexValue.Foreground = brightness > 128 ? Brushes.Black : Brushes.White;

            // Live-apply to the pen so the colour takes effect immediately,
            // without waiting for the OK button.
            if (_isLoaded)
            {
                SelectedColor = color;
                OnColorChanged?.Invoke(color);
            }
        }

        #endregion

        #region Hex Input

        private void TextBoxHexInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                SetHexAndClose();
            }
        }

        private void BtnApplyHex_Mouse(object sender, MouseButtonEventArgs e) => SetHexAndClose();
        private void BtnApplyHex_Touch(object sender, TouchEventArgs e) { e.Handled = true; SetHexAndClose(); }
        private void BtnApplyHex_Stylus(object sender, StylusEventArgs e) { e.Handled = true; SetHexAndClose(); }

        /// <summary>
        /// Applies the typed hex value and closes the picker.
        /// Stays open if the hex is invalid so the user can correct it.
        /// </summary>
        private void SetHexAndClose()
        {
            if (ApplyHexColor())
                ConfirmColor();
        }

        /// <summary>Returns true when the hex was valid and applied.</summary>
        private bool ApplyHexColor()
        {
            try
            {
                string hex = TextBoxHexInput.Text.Trim();
                if (!hex.StartsWith("#")) hex = "#" + hex;
                if (hex.Length == 7) hex = "#FF" + hex.Substring(1);

                Color c = (Color)ColorConverter.ConvertFromString(hex);
                _isUpdating = true;
                SliderRed.Value = c.R;
                SliderGreen.Value = c.G;
                SliderBlue.Value = c.B;
                SliderAlpha.Value = c.A;
                _isUpdating = false;

                RgbToHsv(c.R, c.G, c.B, out _currentHue, out _currentSat, out _currentVal);
                RefreshSpectrumVisuals();
                RefreshPreview();
                return true;
            }
            catch
            {
                _isUpdating = false;
                MessageBox.Show("Invalid hex color.\nUse format: #RRGGBB or #AARRGGBB", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        #endregion

        #region HSV Math

        private static Color HsvToRgb(double hue, double sat, double val)
        {
            hue = ((hue % 360) + 360) % 360;
            double c = val * sat;
            double x = c * (1 - Math.Abs((hue / 60.0) % 2 - 1));
            double m = val - c;

            double r, g, b;
            if (hue < 60) { r = c; g = x; b = 0; }
            else if (hue < 120) { r = x; g = c; b = 0; }
            else if (hue < 180) { r = 0; g = c; b = x; }
            else if (hue < 240) { r = 0; g = x; b = c; }
            else if (hue < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            return Color.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }

        private static void RgbToHsv(byte r, byte g, byte b, out double hue, out double sat, out double val)
        {
            double rd = r / 255.0, gd = g / 255.0, bd = b / 255.0;
            double max = Math.Max(rd, Math.Max(gd, bd));
            double min = Math.Min(rd, Math.Min(gd, bd));
            double delta = max - min;

            val = max;
            sat = (max == 0) ? 0 : delta / max;

            if (delta == 0)
                hue = 0;
            else if (max == rd)
                hue = 60 * (((gd - bd) / delta) % 6);
            else if (max == gd)
                hue = 60 * (((bd - rd) / delta) + 2);
            else
                hue = 60 * (((rd - gd) / delta) + 4);

            if (hue < 0) hue += 360;
        }

        #endregion

        #region Common Colors

        private void PopulateCommonColors()
        {
            WrapPanelCommonColors.Children.Clear();
            foreach (string colorStr in CommonColors)
            {
                try
                {
                    Color c = (Color)ColorConverter.ConvertFromString(colorStr);
                    Border border = new Border
                    {
                        Width = 20, Height = 20,
                        CornerRadius = new CornerRadius(3),
                        Background = new SolidColorBrush(c),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(80, 80, 80)),
                        BorderThickness = new Thickness(1),
                        Margin = new Thickness(1.5),
                        Cursor = Cursors.Hand,
                        ToolTip = colorStr
                    };
                    border.MouseLeftButtonUp += (s, ev) => SetColorFromPalette(c);
                    border.TouchUp += (s, ev) => { ev.Handled = true; SetColorFromPalette(c); };
                    border.StylusUp += (s, ev) => { ev.Handled = true; SetColorFromPalette(c); };
                    WrapPanelCommonColors.Children.Add(border);
                }
                catch { }
            }
        }

        private void SetColorFromPalette(Color c)
        {
            _isUpdating = true;
            SliderRed.Value = c.R;
            SliderGreen.Value = c.G;
            SliderBlue.Value = c.B;
            SliderAlpha.Value = c.A;
            _isUpdating = false;
            RgbToHsv(c.R, c.G, c.B, out _currentHue, out _currentSat, out _currentVal);
            RefreshSpectrumVisuals();
            RefreshPreview();
        }

        #endregion

        #region Recent Colors

        private void LoadRecentColors()
        {
            try
            {
                if (File.Exists(RecentColorsFile))
                {
                    string json = File.ReadAllText(RecentColorsFile);
                    _recentColors = JsonConvert.DeserializeObject<List<string>>(json) ?? new List<string>();
                }
            }
            catch { _recentColors = new List<string>(); }
        }

        private void SaveRecentColors()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(RecentColorsFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(RecentColorsFile, JsonConvert.SerializeObject(_recentColors));
            }
            catch { }
        }

        private void AddToRecentColors(string colorStr)
        {
            _recentColors.Remove(colorStr);
            _recentColors.Insert(0, colorStr);
            if (_recentColors.Count > 16)
                _recentColors.RemoveAt(_recentColors.Count - 1);
            SaveRecentColors();
        }

        private void DisplayRecentColors()
        {
            WrapPanelRecentColors.Children.Clear();
            foreach (string colorStr in _recentColors)
            {
                try
                {
                    Color c = (Color)ColorConverter.ConvertFromString(colorStr);
                    Border border = new Border
                    {
                        Width = 22, Height = 22,
                        CornerRadius = new CornerRadius(3),
                        Background = new SolidColorBrush(c),
                        BorderBrush = new SolidColorBrush(Colors.Gray),
                        BorderThickness = new Thickness(1),
                        Margin = new Thickness(2),
                        Cursor = Cursors.Hand,
                        ToolTip = colorStr
                    };
                    border.MouseLeftButtonUp += (s, ev) => SetColorFromPalette(c);
                    border.TouchUp += (s, ev) => { ev.Handled = true; SetColorFromPalette(c); };
                    border.StylusUp += (s, ev) => { ev.Handled = true; SetColorFromPalette(c); };
                    WrapPanelRecentColors.Children.Add(border);
                }
                catch { }
            }

            if (_recentColors.Count == 0)
            {
                WrapPanelRecentColors.Children.Add(new TextBlock
                {
                    Text = "No recent colors",
                    Foreground = new SolidColorBrush(Colors.Gray),
                    FontSize = 11
                });
            }
        }

        #endregion

        #region OK / Cancel

        private void BtnOK_Mouse(object sender, MouseButtonEventArgs e) => ConfirmColor();
        private void BtnOK_Touch(object sender, TouchEventArgs e) { e.Handled = true; ConfirmColor(); }
        private void BtnOK_Stylus(object sender, StylusEventArgs e) { e.Handled = true; ConfirmColor(); }

        private void BtnCancel_Mouse(object sender, MouseButtonEventArgs e) => Close();
        private void BtnCancel_Touch(object sender, TouchEventArgs e) { e.Handled = true; Close(); }
        private void BtnCancel_Stylus(object sender, StylusEventArgs e) { e.Handled = true; Close(); }

        private bool _confirmed = false;
        private void ConfirmColor()
        {
            if (_confirmed) return; // guard against mouse+touch double fire
            _confirmed = true;

            byte r = (byte)SliderRed.Value;
            byte g = (byte)SliderGreen.Value;
            byte b = (byte)SliderBlue.Value;
            byte a = (byte)SliderAlpha.Value;

            SelectedColor = Color.FromArgb(a, r, g, b);
            ColorSelected = true;

            AddToRecentColors($"#{a:X2}{r:X2}{g:X2}{b:X2}");

            OnColorConfirmed?.Invoke(SelectedColor);
            Close();
        }

        /// <summary>
        /// Event fired when user clicks OK with the selected color
        /// </summary>
        public event Action<Color> OnColorConfirmed;

        /// <summary>
        /// Fired every time the selection changes, so the pen updates live.
        /// </summary>
        public event Action<Color> OnColorChanged;

        #endregion
    }
}
