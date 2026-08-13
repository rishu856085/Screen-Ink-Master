using System;
using System.IO;
using System.Windows;

namespace ScreenInkMaster
{
    /// <summary>
    /// Interaction logic for NamesInputWindow.xaml
    /// </summary>
    public partial class NamesInputWindow : Window
    {
        public NamesInputWindow()
        {
            InitializeComponent();
        }

        string originText = "";

        /// <summary>
        /// Set when Save or Cancel already decided what happens to the text, so the
        /// closing handler does not ask a second time.
        /// </summary>
        private bool isOutcomeAlreadyChosen;

        private string NamesFilePath => App.RootPath + "Names.txt";

        private bool HasUnsavedChanges => originText != TextBoxNames.Text;

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (File.Exists(NamesFilePath))
            {
                TextBoxNames.Text = File.ReadAllText(NamesFilePath);
                originText = TextBoxNames.Text;
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Only reached when the window is closed from the title bar.
            if (isOutcomeAlreadyChosen || !HasUnsavedChanges) return;

            var result = MessageBox.Show("Save your changes to the name list?",
                "Name List Import", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

            if (result == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }

            if (result == MessageBoxResult.Yes) SaveNames();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!SaveNames()) return;

            isOutcomeAlreadyChosen = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (HasUnsavedChanges)
            {
                var result = MessageBox.Show("Discard your changes to the name list?",
                    "Name List Import", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes) return;
            }

            isOutcomeAlreadyChosen = true;
            Close();
        }

        /// <summary>Writes the list to disk. Returns false when the write failed.</summary>
        private bool SaveNames()
        {
            try
            {
                File.WriteAllText(NamesFilePath, TextBoxNames.Text);
                originText = TextBoxNames.Text;
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("The name list could not be saved.\n\n" + ex.Message,
                    "Name List Import", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }
    }
}
