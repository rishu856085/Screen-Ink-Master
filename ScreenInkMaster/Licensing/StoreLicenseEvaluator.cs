using System;

namespace ScreenInkMaster.Licensing
{
    public static class StoreLicenseEvaluator
    {
        public static LicenseSnapshot Evaluate(LicenseEvaluationInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            DateTimeOffset nowUtc =
                input.NowUtc == default(DateTimeOffset)
                    ? DateTimeOffset.UtcNow
                    : input.NowUtc.ToUniversalTime();

            if (!input.IsPackaged)
            {
                return new LicenseSnapshot(
                    LicenseAccessState.DevelopmentUnpackaged,
                    false, false, false, null, nowUtc,
                    "Development build \u2014 Microsoft Store license is unavailable.",
                    input.DiagnosticCode ?? "UNPACKAGED");
            }

            if (!input.StoreQuerySucceeded)
            {
                return new LicenseSnapshot(
                    LicenseAccessState.VerificationUnavailable,
                    true, false, false, null, nowUtc,
                    "Microsoft Store license could not be verified.",
                    input.DiagnosticCode ?? "STORE_QUERY_FAILED");
            }

            if (!input.IsActive)
            {
                return new LicenseSnapshot(
                    LicenseAccessState.LicenseRequired,
                    true, false, input.IsTrial,
                    NormalizeExpiration(input.ExpirationDate), nowUtc,
                    "A Microsoft Store license is required.",
                    input.DiagnosticCode ?? "LICENSE_INACTIVE");
            }

            if (!input.IsTrial)
            {
                return new LicenseSnapshot(
                    LicenseAccessState.Purchased,
                    true, true, false,
                    NormalizeExpiration(input.ExpirationDate), nowUtc,
                    "Licensed",
                    input.DiagnosticCode ?? "PURCHASED");
            }

            DateTimeOffset? expiration =
                NormalizeExpiration(input.ExpirationDate);

            if (expiration.HasValue && expiration.Value <= nowUtc)
            {
                return new LicenseSnapshot(
                    LicenseAccessState.LicenseRequired,
                    true, false, true, expiration, nowUtc,
                    "The Microsoft Store trial has expired.",
                    input.DiagnosticCode ?? "TRIAL_EXPIRED");
            }

            return new LicenseSnapshot(
                LicenseAccessState.TrialActive,
                true, true, true, expiration, nowUtc,
                "Full-feature trial",
                input.DiagnosticCode ?? "TRIAL_ACTIVE");
        }

        private static DateTimeOffset? NormalizeExpiration(
            DateTimeOffset? value)
        {
            if (!value.HasValue)
                return null;

            DateTimeOffset normalized = value.Value.ToUniversalTime();
            if (normalized.Year >= 9999)
                return null;

            return normalized;
        }
    }
}
