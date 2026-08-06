namespace ScreenInkMaster.Licensing
{
    /// <summary>
    /// Pure decision helpers for workspace access and license-gate presentation.
    /// Deliberately free of WPF, Store, environment, clock, registry, and file
    /// dependencies so the startup/gate policy can be unit tested in isolation.
    /// </summary>
    public static class LicenseWorkspacePolicy
    {
        public static bool ShouldEnableWorkspace(LicenseSnapshot snapshot)
        {
            return snapshot != null && snapshot.HasFeatureAccess;
        }

        public static bool ShouldOpenGate(
            LicenseSnapshot snapshot,
            bool isGateAlreadyOpen,
            bool isApplicationShuttingDown)
        {
            return snapshot != null &&
                   !snapshot.HasFeatureAccess &&
                   !isGateAlreadyOpen &&
                   !isApplicationShuttingDown;
        }
    }
}
