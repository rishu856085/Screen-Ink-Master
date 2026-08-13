namespace ScreenInkMaster.Configuration
{
    /// <summary>
    /// Current Microsoft Store free-release configuration.
    /// This is source-controlled and cannot be changed by a command-line,
    /// registry, environment-variable, settings-file, or remote switch.
    /// </summary>
    public static class StoreReleaseConfiguration
    {
        public const bool IsFree = true;
        public const bool RequiresPurchase = false;
        public const bool HasTrial = false;
        public const bool HasSubscription = false;
        public const bool HasAddOns = false;

        public const string DisplayName = "Free version";
        public const string Description =
            "All current features are available without purchase, trial, " +
            "subscription, or add-ons.";
    }
}
