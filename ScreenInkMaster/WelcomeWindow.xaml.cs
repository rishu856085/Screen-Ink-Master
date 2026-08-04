using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;

namespace ScreenInkMaster
{
    /// <summary>
    /// Interaction logic for WelcomeWindow.xaml
    /// </summary>
    public partial class WelcomeWindow : Window
    {
        public WelcomeWindow()
        {
            InitializeComponent();
        }

        public static bool IsNewBuilding = false;

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (CheckBoxSetAsRecommendation.IsChecked == true)
            {
                // After wizard completion, save version to versions.ini and force restart to load settings
                MainWindow.SetSettingsToRecommendation();
            }

            if (CheckBoxRunAtStartup.IsChecked == true)
            {
                MainWindow.StartAutomaticallyCreate("ScreenInkMaster");
            }

            if (CheckBoxAutoKillPptService.IsChecked == true)
            {
                MainWindow.Settings.Automation.IsAutoKillPptService = true;
            }

            if (CheckBoxAutoKillEasiNote.IsChecked == true)
            {
                MainWindow.Settings.Automation.IsAutoKillEasiNote = true;
            }

            if (CheckBoxNewBuildingOptimization.IsChecked == true)
            {
                MainWindow.Settings.Appearance.IsShowEraserButton = true;
                MainWindow.Settings.Startup.IsAutoEnterModeFinger = true;
            }

            MainWindow.SaveSettingsToFile();

            string str = string.Empty;

            try
            {
                str = File.ReadAllText(System.AppDomain.CurrentDomain.SetupInformation.ApplicationBase + "Versions.ini");
            }
            catch { }

            str = (str + "\n" + Assembly.GetExecutingAssembly().GetName().Version.ToString() + "\n" + "NewWelcomeConfigured").Trim();
            try
            {
                File.WriteAllText("versions.ini", str);
            }
            catch { }
            Process.Start(System.Windows.Forms.Application.ExecutablePath);

            MainWindow.CloseIsFromButton = true;
            Application.Current.Shutdown();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (IsNewBuilding)
            {
                CheckBoxNewBuildingOptimization.IsChecked = true;
            }
        }
    }
}
