using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace ScreenInkMaster.Licensing
{
    /// <summary>
    /// Presentation logic for license state display. Implements INotifyPropertyChanged
    /// for WPF data binding.
    /// </summary>
    public sealed class LicenseStatusViewModel : INotifyPropertyChanged
    {
        private LicenseAccessState _state;
        private string _primaryText = string.Empty;
        private string _secondaryText = string.Empty;
        private string _expirationText = string.Empty;
        private string _diagnosticText = string.Empty;
        private bool _hasFeatureAccess;
        private bool _isTrial;
        private bool _isPurchased;
        private bool _isDevelopmentBuild;
        private bool _isLicenseRequired;
        private bool _isVerificationUnavailable;
        private bool _canPurchase;
        private bool _isBusy;
        private Visibility _purchaseVisibility = Visibility.Collapsed;
        private Visibility _trialVisibility = Visibility.Collapsed;
        private Visibility _developmentVisibility = Visibility.Collapsed;
        private Visibility _blockingVisibility = Visibility.Collapsed;

        public event PropertyChangedEventHandler PropertyChanged;

        public LicenseAccessState State
        {
            get => _state;
            private set { _state = value; OnPropertyChanged(); }
        }

        public string PrimaryText
        {
            get => _primaryText;
            private set { _primaryText = value; OnPropertyChanged(); }
        }

        public string SecondaryText
        {
            get => _secondaryText;
            private set { _secondaryText = value; OnPropertyChanged(); }
        }

        public string ExpirationText
        {
            get => _expirationText;
            private set { _expirationText = value; OnPropertyChanged(); }
        }

        public string DiagnosticText
        {
            get => _diagnosticText;
            private set { _diagnosticText = value; OnPropertyChanged(); }
        }

        public bool HasFeatureAccess
        {
            get => _hasFeatureAccess;
            private set { _hasFeatureAccess = value; OnPropertyChanged(); }
        }

        public bool IsTrial
        {
            get => _isTrial;
            private set { _isTrial = value; OnPropertyChanged(); }
        }

        public bool IsPurchased
        {
            get => _isPurchased;
            private set { _isPurchased = value; OnPropertyChanged(); }
        }

        public bool IsDevelopmentBuild
        {
            get => _isDevelopmentBuild;
            private set { _isDevelopmentBuild = value; OnPropertyChanged(); }
        }

        public bool IsLicenseRequired
        {
            get => _isLicenseRequired;
            private set { _isLicenseRequired = value; OnPropertyChanged(); }
        }

        public bool IsVerificationUnavailable
        {
            get => _isVerificationUnavailable;
            private set { _isVerificationUnavailable = value; OnPropertyChanged(); }
        }

        public bool CanPurchase
        {
            get => _canPurchase;
            private set { _canPurchase = value; OnPropertyChanged(); }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set { _isBusy = value; OnPropertyChanged(); }
        }

        public Visibility PurchaseVisibility
        {
            get => _purchaseVisibility;
            private set { _purchaseVisibility = value; OnPropertyChanged(); }
        }

        public Visibility TrialVisibility
        {
            get => _trialVisibility;
            private set { _trialVisibility = value; OnPropertyChanged(); }
        }

        public Visibility DevelopmentVisibility
        {
            get => _developmentVisibility;
            private set { _developmentVisibility = value; OnPropertyChanged(); }
        }

        public Visibility BlockingVisibility
        {
            get => _blockingVisibility;
            private set { _blockingVisibility = value; OnPropertyChanged(); }
        }

        public void Apply(LicenseSnapshot snapshot)
        {
            if (snapshot == null) return;

            State = snapshot.State;
            HasFeatureAccess = snapshot.HasFeatureAccess;
            IsTrial = snapshot.State == LicenseAccessState.TrialActive;
            IsPurchased = snapshot.State == LicenseAccessState.Purchased;
            IsDevelopmentBuild = snapshot.State == LicenseAccessState.DevelopmentUnpackaged;
            IsLicenseRequired = snapshot.State == LicenseAccessState.LicenseRequired;
            IsVerificationUnavailable = snapshot.State == LicenseAccessState.VerificationUnavailable;
            CanPurchase = snapshot.CanPurchase;
            DiagnosticText = snapshot.DiagnosticCode;

            switch (snapshot.State)
            {
                case LicenseAccessState.Purchased:
                    PrimaryText = "Licensed";
                    SecondaryText = "Thank you for supporting Screen Ink Master.";
                    ExpirationText = string.Empty;
                    PurchaseVisibility = Visibility.Collapsed;
                    TrialVisibility = Visibility.Collapsed;
                    DevelopmentVisibility = Visibility.Collapsed;
                    BlockingVisibility = Visibility.Collapsed;
                    break;

                case LicenseAccessState.TrialActive:
                    PrimaryText = "Full-feature trial";
                    SecondaryText = "All features are available during your trial.";
                    ExpirationText = FormatExpiration(snapshot.ExpirationDate, snapshot.CheckedAtUtc);
                    PurchaseVisibility = Visibility.Visible;
                    TrialVisibility = Visibility.Visible;
                    DevelopmentVisibility = Visibility.Collapsed;
                    BlockingVisibility = Visibility.Collapsed;
                    break;

                case LicenseAccessState.DevelopmentUnpackaged:
                    PrimaryText = "Development build";
                    SecondaryText = "Microsoft Store licensing is unavailable outside the packaged app.";
                    ExpirationText = string.Empty;
                    PurchaseVisibility = Visibility.Collapsed;
                    TrialVisibility = Visibility.Collapsed;
                    DevelopmentVisibility = Visibility.Visible;
                    BlockingVisibility = Visibility.Collapsed;
                    break;

                case LicenseAccessState.LicenseRequired:
                    PrimaryText = "License required";
                    SecondaryText = "Buy Screen Ink Master from Microsoft Store to continue.";
                    ExpirationText = string.Empty;
                    PurchaseVisibility = Visibility.Visible;
                    TrialVisibility = Visibility.Collapsed;
                    DevelopmentVisibility = Visibility.Collapsed;
                    BlockingVisibility = Visibility.Visible;
                    break;

                case LicenseAccessState.VerificationUnavailable:
                    PrimaryText = "License verification unavailable";
                    SecondaryText = "Check Microsoft Store sign-in or connectivity, then retry.";
                    ExpirationText = string.Empty;
                    PurchaseVisibility = Visibility.Collapsed;
                    TrialVisibility = Visibility.Collapsed;
                    DevelopmentVisibility = Visibility.Collapsed;
                    BlockingVisibility = Visibility.Visible;
                    break;

                default:
                    PrimaryText = "Unknown";
                    SecondaryText = string.Empty;
                    ExpirationText = string.Empty;
                    PurchaseVisibility = Visibility.Collapsed;
                    TrialVisibility = Visibility.Collapsed;
                    DevelopmentVisibility = Visibility.Collapsed;
                    BlockingVisibility = Visibility.Collapsed;
                    break;
            }
        }

        /// <summary>
        /// Formats the remaining trial time for display.
        /// Uses pure inputs for testability.
        /// </summary>
        public static string FormatExpiration(DateTimeOffset? expiration, DateTimeOffset now)
        {
            if (!expiration.HasValue)
                return string.Empty;

            DateTimeOffset exp = expiration.Value;
            TimeSpan remaining = exp - now;

            if (remaining <= TimeSpan.Zero)
                return "Trial expired";

            string localDate = exp.ToLocalTime().ToString("g");

            if (remaining.TotalHours > 48)
            {
                int days = (int)Math.Ceiling(remaining.TotalDays);
                return $"Trial ends {localDate} ({days} days)";
            }
            else
            {
                int hours = (int)Math.Ceiling(remaining.TotalHours);
                return $"Trial ends {localDate} ({hours} hours)";
            }
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
