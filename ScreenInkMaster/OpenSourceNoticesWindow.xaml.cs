using System.IO;
using System.Reflection;
using System.Windows;

namespace ScreenInkMaster
{
    public partial class OpenSourceNoticesWindow : Window
    {
        public OpenSourceNoticesWindow()
        {
            InitializeComponent();
            NoticesTextBox.Text = LoadNoticesText();
        }

        private static string LoadNoticesText()
        {
            var resourceUri = "ScreenInkMaster;component/Resources/OpenSourceNotices.txt";
            var streamInfo = Application.GetResourceStream(new System.Uri(resourceUri, System.UriKind.Relative));
            if (streamInfo?.Stream != null)
            {
                using (var reader = new StreamReader(streamInfo.Stream))
                {
                    return reader.ReadToEnd();
                }
            }

            string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".", "Resources", "OpenSourceNotices.txt");
            return File.Exists(path) ? File.ReadAllText(path) : "Open source notices are unavailable in this build.";
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
