using System;
using System.Collections.Generic;

namespace ScreenInkMaster.PowerPoint
{
    /// <summary>
    /// Compares successive PowerPoint snapshots and emits deterministic UI transitions.
    /// </summary>
    public sealed class PowerPointStateTracker
    {
        private PowerPointAutomationSnapshot _previous = PowerPointAutomationSnapshot.Unattached;

        public IReadOnlyList<PowerPointAutomationTransition> Process(PowerPointAutomationSnapshot current)
        {
            current ??= PowerPointAutomationSnapshot.Unattached;

            var transitions = new List<PowerPointAutomationTransition>();
            var previous = _previous ?? PowerPointAutomationSnapshot.Unattached;

            if (!previous.IsAttached && current.IsAttached)
            {
                transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.Attached, previous, current));
            }

            if (previous.IsAttached && !current.IsAttached)
            {
                transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.Detached, previous, current));
            }

            if (previous.IsAttached && current.IsAttached)
            {
                if (!string.Equals(previous.PresentationName, current.PresentationName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(previous.PresentationName))
                    {
                        transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.PresentationClosed, previous, current));
                    }

                    if (!string.IsNullOrWhiteSpace(current.PresentationName))
                    {
                        transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.Attached, previous, current));
                    }
                }
                else if (string.IsNullOrWhiteSpace(current.PresentationName) && !string.IsNullOrWhiteSpace(previous.PresentationName))
                {
                    transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.PresentationClosed, previous, current));
                }
            }

            if (current.IsAttached && !string.IsNullOrWhiteSpace(current.PresentationName))
            {
                if (!previous.IsSlideShowRunning && current.IsSlideShowRunning)
                {
                    transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.SlideShowStarted, previous, current));
                }
                else if (previous.IsSlideShowRunning && !current.IsSlideShowRunning)
                {
                    transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.SlideShowEnded, previous, current));
                }
                else if (previous.IsSlideShowRunning && current.IsSlideShowRunning &&
                         previous.CurrentSlideNumber > 0 && current.CurrentSlideNumber > 0 &&
                         previous.CurrentSlideNumber != current.CurrentSlideNumber)
                {
                    transitions.Add(CreateTransition(PowerPointAutomationTransitionKind.SlideChanged, previous, current));
                }
            }

            _previous = CloneSnapshot(current);
            return transitions;
        }

        public void Reset()
        {
            _previous = PowerPointAutomationSnapshot.Unattached;
        }

        private static PowerPointAutomationTransition CreateTransition(
            PowerPointAutomationTransitionKind kind,
            PowerPointAutomationSnapshot previous,
            PowerPointAutomationSnapshot current)
        {
            return new PowerPointAutomationTransition
            {
                Kind = kind,
                Previous = CloneSnapshot(previous),
                Current = CloneSnapshot(current)
            };
        }

        private static PowerPointAutomationSnapshot CloneSnapshot(PowerPointAutomationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return PowerPointAutomationSnapshot.Unattached;
            }

            return new PowerPointAutomationSnapshot
            {
                IsAttached = snapshot.IsAttached,
                IsSlideShowRunning = snapshot.IsSlideShowRunning,
                PresentationName = snapshot.PresentationName ?? string.Empty,
                SlideCount = snapshot.SlideCount,
                CurrentSlideNumber = snapshot.CurrentSlideNumber,
                SlideWidth = snapshot.SlideWidth,
                SlideHeight = snapshot.SlideHeight,
                HiddenSlides = snapshot.HiddenSlides == null
                    ? new List<int>()
                    : new List<int>(snapshot.HiddenSlides)
            };
        }
    }
}
