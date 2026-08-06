using System;

namespace ScreenInkMaster.Licensing
{
    public sealed class LicenseEvaluationInput
    {
        public bool IsPackaged { get; set; }
        public bool StoreQuerySucceeded { get; set; }
        public bool IsActive { get; set; }
        public bool IsTrial { get; set; }
        public DateTimeOffset? ExpirationDate { get; set; }
        public DateTimeOffset NowUtc { get; set; }
        public string DiagnosticCode { get; set; }
    }
}
