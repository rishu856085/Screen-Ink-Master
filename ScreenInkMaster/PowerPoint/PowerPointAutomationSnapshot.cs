using System.Collections.Generic;

namespace ScreenInkMaster.PowerPoint
{
    public sealed class PowerPointAutomationSnapshot
    {
        public static readonly PowerPointAutomationSnapshot Unattached =
            new PowerPointAutomationSnapshot();

        public bool IsAttached { get; set; }

        public bool IsSlideShowRunning { get; set; }

        public string PresentationName { get; set; } = string.Empty;

        public int SlideCount { get; set; }

        public int CurrentSlideNumber { get; set; }

        public double SlideWidth { get; set; }

        public double SlideHeight { get; set; }

        public IReadOnlyList<int> HiddenSlides { get; set; } = new List<int>();
    }
}
