using System;
using System.Threading;
using System.Windows;

namespace ScreenInkMaster.Licensing
{
    /// <summary>
    /// A modal gate window that blocks workspace use when a valid license is not available.
    /// Closing the gate without gaining access exits the application.
    /// </summary>
    public partial class LicenseGateWindow : Window
    {
        private readonly IStoreLicenseService _licenseService;
        private readonly LicenseStatusViewModel _viewModel;
        private bool _accessGranted;

        public bool AccessGranted => _accessGranted;

        public LicenseGateWindow(IStoreLicenseService licenseService, LicenseSnapshot snapshot)
        {
            InitializeComponent();

            _licenseService = licenseService ?? throw new ArgumentNullException(nameof(licenseService));
            _viewModel = new LicenseStatusViewModel();
            DataContext = _viewModel;

            if (snapshot != null)
            {
                _viewModel.Apply(snapshot);
                UpdateButtonVisibility(snapshot);
            }
        }

        private async void BtnPurchase_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                var snapshot = await _licenseService.PurchaseAsync(CancellationToken.None);
                _viewModel.Apply(snapshot);
                UpdateButtonVisibility(snapshot);

                if (snapshot.HasFeatureAccess)
                {
                    _accessGranted = true;
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                Helpers.LogHelper.NewLog("LicenseGateWindow purchase error: " + ex.GetType().Name);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                var snapshot = await _licenseService.RefreshAsync(CancellationToken.None);
                _viewModel.Apply(snapshot);
                UpdateButtonVisibility(snapshot);

                if (snapshot.HasFeatureAccess)
                {
                    _accessGranted = true;
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                Helpers.LogHelper.NewLog("LicenseGateWindow refresh error: " + ex.GetType().Name);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            _accessGranted = false;
            DialogResult = false;
            Close();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // If access was not granted and the window is being closed (e.g., via Alt+F4/Escape),
            // the application must exit — Escape must not bypass a packaged inactive license.
            if (!_accessGranted)
            {
                // Allow the window to close, then exit application in the caller.
            }
        }

        private void SetBusy(bool busy)
        {
            _viewModel.IsBusy = busy;
            ProgressBusy.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            BtnPurchase.IsEnabled = !busy;
            BtnRefresh.IsEnabled = !busy;
            BtnExit.IsEnabled = !busy;
        }

        private void UpdateButtonVisibility(LicenseSnapshot snapshot)
        {
            BtnPurchase.Visibility = snapshot.CanPurchase ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
