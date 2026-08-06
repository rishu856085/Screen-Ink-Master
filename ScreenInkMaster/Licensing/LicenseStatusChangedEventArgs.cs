using System;

namespace ScreenInkMaster.Licensing
{
    public sealed class LicenseStatusChangedEventArgs : EventArgs
    {
        public LicenseSnapshot Snapshot { get; }

        public LicenseStatusChangedEventArgs(LicenseSnapshot snapshot)
        {
            Snapshot = snapshot ??
                throw new ArgumentNullException(nameof(snapshot));
        }
    }
}
