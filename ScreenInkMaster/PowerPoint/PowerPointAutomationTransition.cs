namespace ScreenInkMaster.PowerPoint
{
    public enum PowerPointAutomationTransitionKind
    {
        None,
        Attached,
        SlideShowStarted,
        SlideChanged,
        SlideShowEnded,
        PresentationClosed,
        Detached
    }

    public sealed class PowerPointAutomationTransition
    {
        public PowerPointAutomationTransitionKind Kind { get; set; } = PowerPointAutomationTransitionKind.None;

        public PowerPointAutomationSnapshot Previous { get; set; } = PowerPointAutomationSnapshot.Unattached;

        public PowerPointAutomationSnapshot Current { get; set; } = PowerPointAutomationSnapshot.Unattached;
    }
}
