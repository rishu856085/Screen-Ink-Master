using System;

namespace ScreenInkMaster.Licensing
{
    public sealed class LicenseSnapshot
    {
        public LicenseAccessState State { get; }
        public bool IsPackaged { get; }
        public bool IsActive { get; }
        public bool IsTrial { get; }
        public DateTimeOffset? ExpirationDate { get; }
        public DateTimeOffset CheckedAtUtc { get; }
        public string StatusMessage { get; }
        public string DiagnosticCode { get; }

        public bool HasFeatureAccess =>
            State == LicenseAccessState.Purchased ||
            State == LicenseAccessState.TrialActive ||
            State == LicenseAccessState.DevelopmentUnpackaged;

        public bool CanPurchase =>
            IsPackaged &&
            (State == LicenseAccessState.TrialActive ||
             State == LicenseAccessState.LicenseRequired);

        public LicenseSnapshot(
            LicenseAccessState state,
            bool isPackaged,
            bool isActive,
            bool isTrial,
            DateTimeOffset? expirationDate,
            DateTimeOffset checkedAtUtc,
            string statusMessage,
            string diagnosticCode)
        {
            State = state;
            IsPackaged = isPackaged;
            IsActive = isActive;
            IsTrial = isTrial;
            ExpirationDate = expirationDate;
            CheckedAtUtc = checkedAtUtc;
            StatusMessage = statusMessage ?? string.Empty;
            DiagnosticCode = diagnosticCode ?? string.Empty;
        }
    }
}
