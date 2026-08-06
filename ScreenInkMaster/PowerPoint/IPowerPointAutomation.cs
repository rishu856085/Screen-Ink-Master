using System.Collections.Generic;

namespace ScreenInkMaster.PowerPoint
{
    /// <summary>
    /// Optional PowerPoint integration through the user's locally installed Office COM automation interface.
    /// No Office assemblies are distributed with Screen Ink Master.
    /// </summary>
    public interface IPowerPointAutomation
    {
        bool TryAttach();

        bool IsAttached { get; }

        bool IsSlideShowRunning { get; }

        string PresentationName { get; }

        int SlideCount { get; }

        int CurrentSlideNumber { get; }

        bool TryNextSlide();

        bool TryPreviousSlide();

        bool TryGotoSlide(int slideNumber);

        IReadOnlyList<int> GetHiddenSlides();

        bool TryUnhideSlide(int slideNumber);

        void Detach();

        PowerPointAutomationSnapshot CaptureSnapshot();
    }
}
