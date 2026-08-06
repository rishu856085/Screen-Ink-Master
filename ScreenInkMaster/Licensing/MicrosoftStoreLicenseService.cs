using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ScreenInkMaster.Helpers;
using Windows.Services.Store;

namespace ScreenInkMaster.Licensing
{
    /// <summary>
    /// Production implementation of <see cref="IStoreLicenseService"/> backed by
    /// <see cref="Windows.Services.Store.StoreContext"/>.
    /// </summary>
    internal sealed class MicrosoftStoreLicenseService : IStoreLicenseService
    {
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly SynchronizationContext _uiContext;
        private StoreContext _storeContext;
        private IntPtr _ownerHwnd;
        private bool _disposed;

        private LicenseSnapshot _current;

        public LicenseSnapshot Current => _current;

        public event EventHandler<LicenseStatusChangedEventArgs> StatusChanged;

        public MicrosoftStoreLicenseService()
        {
            _uiContext = SynchronizationContext.Current;
            _current = StoreLicenseEvaluator.Evaluate(new LicenseEvaluationInput
            {
                IsPackaged = false,
                StoreQuerySucceeded = false,
                NowUtc = DateTimeOffset.UtcNow,
                DiagnosticCode = "UNPACKAGED"
            });
        }

        public async Task<LicenseSnapshot> InitializeAsync(
            IntPtr ownerWindowHandle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            bool isPackaged = IsRunningAsPackagedApp();

            if (!isPackaged)
            {
                var snapshot = StoreLicenseEvaluator.Evaluate(new LicenseEvaluationInput
                {
                    IsPackaged = false,
                    StoreQuerySucceeded = false,
                    NowUtc = DateTimeOffset.UtcNow,
                    DiagnosticCode = "UNPACKAGED"
                });
                UpdateCurrent(snapshot);
                return snapshot;
            }

            _ownerHwnd = ownerWindowHandle;

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                _storeContext = StoreContext.GetDefault();
                StoreContextWindowInterop.Initialize(_storeContext, _ownerHwnd);
                _storeContext.OfflineLicensesChanged += OnOfflineLicensesChanged;

                return await QueryLicenseAsync("STORE_QUERY_FAILED", cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.NewLog("Store license initialization failed: " + ex.GetType().Name);
                var snapshot = StoreLicenseEvaluator.Evaluate(new LicenseEvaluationInput
                {
                    IsPackaged = true,
                    StoreQuerySucceeded = false,
                    NowUtc = DateTimeOffset.UtcNow,
                    DiagnosticCode = "STORE_INITIALIZATION_FAILED"
                });
                UpdateCurrent(snapshot);
                return snapshot;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<LicenseSnapshot> RefreshAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_storeContext == null)
            {
                return _current;
            }

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                return await QueryLicenseAsync("STORE_QUERY_FAILED", cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.NewLog("Store license refresh failed: " + ex.GetType().Name);
                var snapshot = StoreLicenseEvaluator.Evaluate(new LicenseEvaluationInput
                {
                    IsPackaged = true,
                    StoreQuerySucceeded = false,
                    NowUtc = DateTimeOffset.UtcNow,
                    DiagnosticCode = "STORE_QUERY_FAILED"
                });
                UpdateCurrent(snapshot);
                return snapshot;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<LicenseSnapshot> PurchaseAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_storeContext == null)
            {
                return _current;
            }

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                StoreProductResult productResult =
                    await _storeContext.GetStoreProductForCurrentAppAsync();

                if (productResult.ExtendedError != null)
                {
                    LogHelper.NewLog("Store product query error: " + productResult.ExtendedError.GetType().Name);
                }

                if (productResult.Product != null)
                {
                    StorePurchaseResult purchaseResult =
                        await productResult.Product.RequestPurchaseAsync();

                    LogPurchaseStatus(purchaseResult.Status);
                }

                // Always re-query the license after a purchase attempt.
                // Purchase status alone does not grant entitlement.
                return await QueryLicenseAsync("PURCHASE_FLOW_FAILED", cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogHelper.NewLog("Store purchase flow failed: " + ex.GetType().Name);
                var snapshot = StoreLicenseEvaluator.Evaluate(new LicenseEvaluationInput
                {
                    IsPackaged = true,
                    StoreQuerySucceeded = false,
                    NowUtc = DateTimeOffset.UtcNow,
                    DiagnosticCode = "PURCHASE_FLOW_FAILED"
                });
                UpdateCurrent(snapshot);
                return snapshot;
            }
            finally
            {
                _gate.Release();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_storeContext != null)
            {
                _storeContext.OfflineLicensesChanged -= OnOfflineLicensesChanged;
            }

            _gate.Dispose();
        }

        private async Task<LicenseSnapshot> QueryLicenseAsync(
            string fallbackDiagnosticCode,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            StoreAppLicense license = await _storeContext.GetAppLicenseAsync();

            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = license.IsActive,
                IsTrial = license.IsTrial,
                ExpirationDate = license.ExpirationDate,
                NowUtc = DateTimeOffset.UtcNow,
                DiagnosticCode = null
            };

            var snapshot = StoreLicenseEvaluator.Evaluate(input);
            UpdateCurrent(snapshot);
            return snapshot;
        }

        private void UpdateCurrent(LicenseSnapshot snapshot)
        {
            _current = snapshot;
            RaiseStatusChanged(snapshot);
        }

        private void RaiseStatusChanged(LicenseSnapshot snapshot)
        {
            var handler = StatusChanged;
            if (handler == null) return;

            var args = new LicenseStatusChangedEventArgs(snapshot);

            if (_uiContext != null)
            {
                _uiContext.Post(_ => handler(this, args), null);
            }
            else
            {
                handler(this, args);
            }
        }

        private async void OnOfflineLicensesChanged(StoreContext sender, object args)
        {
            try
            {
                await RefreshAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogHelper.NewLog("OfflineLicensesChanged refresh failed: " + ex.GetType().Name);
            }
        }

        private static bool IsRunningAsPackagedApp()
        {
            try
            {
                // This will throw if the app has no package identity.
                var package = Windows.ApplicationModel.Package.Current;
                return package != null;
            }
            catch
            {
                return false;
            }
        }

        private static void LogPurchaseStatus(StorePurchaseStatus status)
        {
            // Log only the category, never account/payment/receipt data.
            switch (status)
            {
                case StorePurchaseStatus.Succeeded:
                    LogHelper.NewLog("Store purchase status: Succeeded");
                    break;
                case StorePurchaseStatus.AlreadyPurchased:
                    LogHelper.NewLog("Store purchase status: AlreadyPurchased");
                    break;
                case StorePurchaseStatus.NotPurchased:
                    LogHelper.NewLog("Store purchase status: NotPurchased");
                    break;
                case StorePurchaseStatus.NetworkError:
                    LogHelper.NewLog("Store purchase status: NetworkError");
                    break;
                case StorePurchaseStatus.ServerError:
                    LogHelper.NewLog("Store purchase status: ServerError");
                    break;
                default:
                    LogHelper.NewLog("Store purchase status: " + status.ToString());
                    break;
            }
        }
    }
}
