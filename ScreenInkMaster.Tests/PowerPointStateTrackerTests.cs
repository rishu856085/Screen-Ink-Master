using ScreenInkMaster.PowerPoint;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public class PowerPointStateTrackerTests
    {
        private static PowerPointAutomationSnapshot Attached(string name, int slideCount, bool slideshow, int slide)
        {
            return new PowerPointAutomationSnapshot
            {
                IsAttached = true,
                PresentationName = name,
                SlideCount = slideCount,
                IsSlideShowRunning = slideshow,
                CurrentSlideNumber = slide
            };
        }

        [Fact]
        public void NoPriorAndNoCurrent_ReturnsNone()
        {
            var tracker = new PowerPointStateTracker();
            var transitions = tracker.Process(PowerPointAutomationSnapshot.Unattached);
            Assert.Empty(transitions);
        }

        [Fact]
        public void UnattachedToAttachedNormalPresentation_ReturnsAttached()
        {
            var tracker = new PowerPointStateTracker();
            var transitions = tracker.Process(Attached("Demo.pptx", 10, false, 1));
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.Attached);
        }

        [Fact]
        public void AttachedNormalToSlideShow_ReturnsSlideShowStarted()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, false, 1));
            var transitions = tracker.Process(Attached("Demo.pptx", 10, true, 1));
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.SlideShowStarted);
        }

        [Fact]
        public void SameSlideShowSameSlide_ReturnsNone()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, true, 2));
            var transitions = tracker.Process(Attached("Demo.pptx", 10, true, 2));
            Assert.DoesNotContain(transitions, t => t.Kind == PowerPointAutomationTransitionKind.SlideChanged);
        }

        [Fact]
        public void SlideShowSlide1To2_ReturnsSlideChanged()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, true, 1));
            var transitions = tracker.Process(Attached("Demo.pptx", 10, true, 2));
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.SlideChanged);
        }

        [Fact]
        public void SlideShowToNormalPresentation_ReturnsSlideShowEnded()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, true, 2));
            var transitions = tracker.Process(Attached("Demo.pptx", 10, false, 2));
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.SlideShowEnded);
        }

        [Fact]
        public void AttachedToNoPresentation_ReturnsPresentationClosed()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, false, 1));
            var transitions = tracker.Process(new PowerPointAutomationSnapshot
            {
                IsAttached = true,
                PresentationName = string.Empty,
                SlideCount = 0
            });
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.PresentationClosed);
        }

        [Fact]
        public void AttachedToUnavailable_ReturnsDetached()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, false, 1));
            var transitions = tracker.Process(PowerPointAutomationSnapshot.Unattached);
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.Detached);
        }

        [Fact]
        public void PresentationReplacementResetsStateSafely()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("A.pptx", 5, true, 1));
            var transitions = tracker.Process(Attached("B.pptx", 8, false, 1));
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.PresentationClosed);
            Assert.Contains(transitions, t => t.Kind == PowerPointAutomationTransitionKind.Attached);
        }

        [Fact]
        public void InvalidZeroOrNegativeSlideValuesDoNotThrow()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, true, 1));
            var ex = Record.Exception(() => tracker.Process(Attached("Demo.pptx", 10, true, 0)));
            Assert.Null(ex);
            ex = Record.Exception(() => tracker.Process(Attached("Demo.pptx", 10, true, -3)));
            Assert.Null(ex);
        }

        [Fact]
        public void SlideCountChangeProducesSafeTransition()
        {
            var tracker = new PowerPointStateTracker();
            tracker.Process(Attached("Demo.pptx", 10, true, 2));
            var ex = Record.Exception(() => tracker.Process(Attached("Demo.pptx", 12, true, 2)));
            Assert.Null(ex);
        }

        [Fact]
        public void NullSnapshotHandledDeterministically()
        {
            var tracker = new PowerPointStateTracker();
            var ex = Record.Exception(() => tracker.Process(null));
            Assert.Null(ex);
        }
    }
}
