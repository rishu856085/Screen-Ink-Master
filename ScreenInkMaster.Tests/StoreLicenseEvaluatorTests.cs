using System;
using ScreenInkMaster.Licensing;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public class StoreLicenseEvaluatorTests
    {
        private static readonly DateTimeOffset TestNow =
            new DateTimeOffset(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);

        // 1. null input throws
        [Fact]
        public void Evaluate_NullInput_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => StoreLicenseEvaluator.Evaluate(null));
        }

        // 2. unpackaged => DevelopmentUnpackaged, access true
        [Fact]
        public void Evaluate_Unpackaged_ReturnsDevelopmentUnpackaged_WithAccess()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = false,
                StoreQuerySucceeded = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.DevelopmentUnpackaged, result.State);
            Assert.True(result.HasFeatureAccess);
            Assert.False(result.IsPackaged);
            Assert.Equal("UNPACKAGED", result.DiagnosticCode);
        }

        // 3. packaged query failure => VerificationUnavailable, access false
        [Fact]
        public void Evaluate_PackagedQueryFailed_ReturnsVerificationUnavailable_NoAccess()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.VerificationUnavailable, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.True(result.IsPackaged);
        }

        // 4. active nontrial => Purchased, access true
        [Fact]
        public void Evaluate_ActiveNonTrial_ReturnsPurchased_WithAccess()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.Purchased, result.State);
            Assert.True(result.HasFeatureAccess);
            Assert.True(result.IsActive);
            Assert.False(result.IsTrial);
            Assert.Equal("PURCHASED", result.DiagnosticCode);
        }

        // 5. inactive nontrial => LicenseRequired
        [Fact]
        public void Evaluate_InactiveNonTrial_ReturnsLicenseRequired()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = false,
                IsTrial = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.LicenseRequired, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.Equal("LICENSE_INACTIVE", result.DiagnosticCode);
        }

        // 6. active trial/future expiration => TrialActive
        [Fact]
        public void Evaluate_ActiveTrialFutureExpiration_ReturnsTrialActive()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = TestNow.AddDays(10),
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.TrialActive, result.State);
            Assert.True(result.HasFeatureAccess);
            Assert.True(result.IsTrial);
            Assert.Equal("TRIAL_ACTIVE", result.DiagnosticCode);
        }

        // 7. active trial/expiration exactly now => LicenseRequired
        [Fact]
        public void Evaluate_ActiveTrialExpirationExactlyNow_ReturnsLicenseRequired()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = TestNow,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.LicenseRequired, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.Equal("TRIAL_EXPIRED", result.DiagnosticCode);
        }

        // 8. active trial/past expiration => LicenseRequired
        [Fact]
        public void Evaluate_ActiveTrialPastExpiration_ReturnsLicenseRequired()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = TestNow.AddDays(-2),
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.LicenseRequired, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.Equal("TRIAL_EXPIRED", result.DiagnosticCode);
        }

        // 9. inactive trial/future expiration => LicenseRequired
        [Fact]
        public void Evaluate_InactiveTrialFutureExpiration_ReturnsLicenseRequired()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = false,
                IsTrial = true,
                ExpirationDate = TestNow.AddDays(10),
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.LicenseRequired, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.Equal("LICENSE_INACTIVE", result.DiagnosticCode);
        }

        // 10. year 9999 expiration normalizes to null
        [Fact]
        public void Evaluate_Year9999Expiration_NormalizesToNull()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = new DateTimeOffset(9999, 12, 31, 23, 59, 59, TimeSpan.Zero),
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            // With null expiration (normalized from 9999), trial is still active
            Assert.Equal(LicenseAccessState.TrialActive, result.State);
            Assert.Null(result.ExpirationDate);
        }

        // 11. Purchased CanPurchase=false
        [Fact]
        public void Evaluate_Purchased_CanPurchaseIsFalse()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.Purchased, result.State);
            Assert.False(result.CanPurchase);
        }

        // 12. Trial CanPurchase=true
        [Fact]
        public void Evaluate_TrialActive_CanPurchaseIsTrue()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = TestNow.AddDays(10),
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.TrialActive, result.State);
            Assert.True(result.CanPurchase);
        }

        // 13. LicenseRequired CanPurchase=true
        [Fact]
        public void Evaluate_LicenseRequired_CanPurchaseIsTrue()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = false,
                IsTrial = false,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.LicenseRequired, result.State);
            Assert.True(result.CanPurchase);
        }

        // 14. VerificationUnavailable never creates trial access
        [Fact]
        public void Evaluate_VerificationUnavailable_NoTrialAccess()
        {
            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = false,
                IsActive = true, // Even if these are set, query failure dominates
                IsTrial = true,
                NowUtc = TestNow,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.VerificationUnavailable, result.State);
            Assert.False(result.HasFeatureAccess);
            Assert.False(result.CanPurchase);
        }

        // 15. UTC offset normalization
        [Fact]
        public void Evaluate_UtcOffsetNormalization_CorrectlyNormalizesExpiration()
        {
            // Expiration in IST (UTC+5:30)
            var expirationIst = new DateTimeOffset(2026, 8, 15, 17, 30, 0, TimeSpan.FromHours(5.5));
            // Same moment in UTC: 2026-08-15 12:00:00 UTC
            var nowUtc = new DateTimeOffset(2026, 8, 15, 11, 0, 0, TimeSpan.Zero);

            var input = new LicenseEvaluationInput
            {
                IsPackaged = true,
                StoreQuerySucceeded = true,
                IsActive = true,
                IsTrial = true,
                ExpirationDate = expirationIst,
                NowUtc = nowUtc,
            };

            var result = StoreLicenseEvaluator.Evaluate(input);

            Assert.Equal(LicenseAccessState.TrialActive, result.State);
            Assert.True(result.HasFeatureAccess);
            // Expiration should be stored as UTC
            Assert.NotNull(result.ExpirationDate);
            Assert.Equal(TimeSpan.Zero, result.ExpirationDate.Value.Offset);
        }

        // View model formatting tests

        [Fact]
        public void FormatExpiration_NullExpiration_ReturnsEmpty()
        {
            string result = LicenseStatusViewModel.FormatExpiration(null, TestNow);
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void FormatExpiration_Expired_ReturnsTrialExpired()
        {
            var expired = TestNow.AddHours(-1);
            string result = LicenseStatusViewModel.FormatExpiration(expired, TestNow);
            Assert.Equal("Trial expired", result);
        }

        [Fact]
        public void FormatExpiration_MoreThan2Days_ShowsDays()
        {
            var future = TestNow.AddDays(5);
            string result = LicenseStatusViewModel.FormatExpiration(future, TestNow);
            Assert.Contains("5 days", result);
            Assert.Contains("Trial ends", result);
        }

        [Fact]
        public void FormatExpiration_LessThan2Days_ShowsHours()
        {
            var future = TestNow.AddHours(36);
            string result = LicenseStatusViewModel.FormatExpiration(future, TestNow);
            Assert.Contains("hours", result);
            Assert.Contains("Trial ends", result);
        }

        [Fact]
        public void FormatExpiration_Exactly48Hours_ShowsHours()
        {
            var future = TestNow.AddHours(48);
            string result = LicenseStatusViewModel.FormatExpiration(future, TestNow);
            Assert.Contains("hours", result);
        }

        [Fact]
        public void FormatExpiration_MoreThan48Hours_ShowsDays()
        {
            var future = TestNow.AddHours(49);
            string result = LicenseStatusViewModel.FormatExpiration(future, TestNow);
            Assert.Contains("days", result);
        }
    }
}
