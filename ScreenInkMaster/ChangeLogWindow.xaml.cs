using System;
using System.Reflection;
using System.Windows;

namespace ScreenInkMaster
{
    /// <summary>
    /// Interaction logic for ChangeLogWindow.xaml
    /// </summary>
    public partial class ChangeLogWindow : Window
    {
        public ChangeLogWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //Version 2.1.0-beta
            //TextBlockChangeLog.Text = "" +
            //    "1. Fixed page turner not working with canvas\n" +
            //    "2. Support pen width change, show pen cursor\n" +
            //    "3. Support two-finger zoom and drag\n" +
            //    "4. [translated comment removed]“[translated comment removed]”[translated comment removed]\n" +
            //    "5. Added drawing tools (line, arrow, rectangle, ellipse)";
            //TextBlockSuggestion.Text = "[translated comment removed]“[translated comment removed]”[translated comment removed]“[translated comment removed]”[translated comment removed]";

            //Version 2.1.1-release
            //TextBlockChangeLog.Text = "" +
            //    "1. [translated comment removed]\n" +
            //    "2. [translated comment removed]\n" +
            //    "3. [translated comment removed]\n" +
            //    "4. [translated comment removed]";
            //TextBlockSuggestion.Text = "[translated comment removed]“[translated comment removed]”[translated comment removed]“[translated comment removed]”[translated comment removed]";

            //Version 2.1.2-release
            //TextBlockChangeLog.Text = "" +
            //    "1. [translated comment removed]“[translated comment removed]”[translated comment removed]\n" +
            //    "2. [translated comment removed]“[translated comment removed]”[translated comment removed]“[translated comment removed]”[translated comment removed]\n";
            TextBlockSuggestionTitle.Visibility = Visibility.Collapsed;
            //TextBlockSuggestion.Text = "[translated comment removed]\n[translated comment removed]";

            Version version = Assembly.GetExecutingAssembly().GetName().Version;
            LabelVersion.Content = "Version: " + version.ToString();
        }

        private void Window_Closed(object sender, EventArgs e)
        {

        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
