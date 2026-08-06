using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ScreenInkMaster.Licensing
{
    /// <summary>
    /// A modal gate window that blocks workspace use when a valid license is not available.
    /// Closing the gate without gaining access leaves <see cref="AccessGranted"/> false so
    /// the caller exits the application instead of exposing the workspace.
    /// </summary>
    public partial class LicenseGateWindow : Window
    {
        private readonly IStoreLicenseService _licenseService;
        private readonly LicenseStatusViewModel _viewModel;
        private readonly CancellationTokenSource _operationCts;
        private bool _accessGranted;
        private bool _isBusy;

        public bool AccessGranted => _accessGranted;

        public LicenseGateWindow(
            IStoreLicenseService licenseService,
            LicenseSnapshot snapshot,
            CancellationToken applicationCancellationToken)
        {
            InitializeComponent();

            _licenseService = licenseService ??
                throw new ArgumentNullException(
                    nameof(licenseService));

            _viewModel = new LicenseStatusViewModel();
            DataContext = _viewModel;

            _operationCts =
                CancellationTokenSource.CreateLinkedTokenSource(
                    applicationCancellationToken);

            ApplySnapshot(snapshot);
        }

        private async void BtnPurchase_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_isBusy)
            {
                return;
            }

            SetBusy(true);

            try
            {
                LicenseSnapshot snapshot =
                    await _licenseService.PurchaseAsync(
                        _operationCts.Token);

                ApplySnapshot(snapshot);
                CloseWhenAccessGranted(snapshot);
            }
            catch (OperationCanceledException)
                when (_operationCts.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Helpers.LogHelper.NewLog(
                    "LicenseGateWindow purchase error: " +
                    ex.GetType().Name);
            }
            finally
            {
                if (!_operationCts.IsCancellationRequested)
                {
                    SetBusy(false);
                }
            }
        }

        private async void BtnRefresh_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_isBusy)
            {
                return;
            }

            SetBusy(true);

            try
            {
                LicenseSnapshot snapshot =
                    await _licenseService.RefreshAsync(
                        _operationCts.Token);

                ApplySnapshot(snapshot);
                CloseWhenAccessGranted(snapshot);
            }
            catch (OperationCanceledException)
                when (_operationCts.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Helpers.LogHelper.NewLog(
                    "LicenseGateWindow refresh error: " +
                    ex.GetType().Name);
            }
            finally
            {
                if (!_operationCts.IsCancellationRequested)
                {
                    SetBusy(false);
                }
            }
        }

        private void BtnExit_Click(
            object sender,
            RoutedEventArgs e)
        {
            _accessGranted = false;
            DialogResult = false;
            Close();
        }

        private void Window_PreviewKeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (_isBusy)
            {
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Enter)
            {
                e.Handled = true;

                if (BtnPurchase.Visibility == Visibility.Visible &&
                    BtnPurchase.IsEnabled)
                {
                    BtnPurchase.RaiseEvent(
                        new RoutedEventArgs(
                            Button.ClickEvent));
                }
                else if (BtnRefresh.IsEnabled)
                {
                    BtnRefresh.RaiseEvent(
                        new RoutedEventArgs(
                            Button.ClickEvent));
                }
            }
        }

        private void Window_Closing(
            object sender,
            System.ComponentModel.CancelEventArgs e)
        {
            if (!_operationCts.IsCancellationRequested)
            {
                _operationCts.Cancel();
            }
        }

        private void Window_Closed(
            object sender,
            EventArgs e)
        {
            _operationCts.Dispose();
        }

        private void ApplySnapshot(
            LicenseSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            _viewModel.Apply(snapshot);
            UpdateButtonVisibility(snapshot);
        }

        private void CloseWhenAccessGranted(
            LicenseSnapshot snapshot)
        {
            if (snapshot == null ||
                !snapshot.HasFeatureAccess)
            {
                return;
            }

            _accessGranted = true;
            DialogResult = true;
            Close();
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            _viewModel.IsBusy = busy;
            ProgressBusy.Visibility =
                busy
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            BtnPurchase.IsEnabled = !busy;
            BtnRefresh.IsEnabled = !busy;
            BtnExit.IsEnabled = !busy;
        }

        private void UpdateButtonVisibility(
            LicenseSnapshot snapshot)
        {
            bool canPurchase =
                snapshot != null &&
                snapshot.CanPurchase;

            BtnPurchase.Visibility =
                canPurchase
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            BtnPurchase.IsDefault = canPurchase;
            BtnRefresh.IsDefault = !canPurchase;
        }
    }
}
