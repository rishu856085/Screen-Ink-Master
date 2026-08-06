using System;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenInkMaster.Licensing
{
    public interface IStoreLicenseService : IDisposable
    {
        LicenseSnapshot Current { get; }
        event EventHandler<LicenseStatusChangedEventArgs> StatusChanged;

        Task<LicenseSnapshot> InitializeAsync(
            IntPtr ownerWindowHandle,
            CancellationToken cancellationToken);

        Task<LicenseSnapshot> RefreshAsync(
            CancellationToken cancellationToken);

        Task<LicenseSnapshot> PurchaseAsync(
            CancellationToken cancellationToken);
    }
}
