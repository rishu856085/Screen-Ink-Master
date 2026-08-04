using System.Linq;
using ScreenInkMaster.Helpers;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public sealed class FloatingToolbarCollapseModelTests
    {
        [Fact]
        public void InitialState_IsExpandedAndUnfolded()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();

            Assert.Equal(ToolbarVisualState.Expanded, state.Visual);
            Assert.True(state.MainControlsUnfolded);
            Assert.Null(state.PreviousCanvasMode);
            Assert.False(state.IsDragInEffect);
        }

        [Fact]
        public void Collapse_CapturesModeAndHidesInk()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();
            state.ToolbarPosition = new BarPosition(320, 180);
            CanvasMode mode = new CanvasMode
            {
                IsCursorMode = false,
                BoardMode = 1,
                EditingMode = 2,
                ForceEraser = true,
                InkColorIndex = 4,
                DrawingShapeMode = 3
            };

            var effects = FloatingToolbarTransitions.Collapse(state, mode);

            Assert.Equal(ToolbarVisualState.Collapsed, state.Visual);
            Assert.True(state.PreviousCanvasMode.HasValue);
            Assert.Equal(320, state.RestoreButtonPosition.Left);
            Assert.Equal(180, state.RestoreButtonPosition.Top);
            Assert.Contains(SideEffect.EnterCursorMode, effects);
            Assert.Contains(SideEffect.HideInkStrokes, effects);
            Assert.Equal(SideEffect.SuppressAutoClear, effects.First());
        }

        [Fact]
        public void Collapse_WhenAlreadyCollapsed_IsIdempotent()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();
            FloatingToolbarTransitions.Collapse(state, new CanvasMode());

            var effects = FloatingToolbarTransitions.Collapse(state, new CanvasMode());

            Assert.Empty(effects);
            Assert.Equal(ToolbarVisualState.Collapsed, state.Visual);
        }

        [Fact]
        public void Restore_SynchronizesPositionAndClearsCapturedMode()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();
            FloatingToolbarTransitions.Collapse(state, new CanvasMode { IsCursorMode = false });
            state.RestoreButtonPosition = new BarPosition(640, 360);
            state.MainControlsUnfolded = false;

            var effects = FloatingToolbarTransitions.Restore(state);

            Assert.Equal(ToolbarVisualState.Expanded, state.Visual);
            Assert.Equal(640, state.ToolbarPosition.Left);
            Assert.Equal(360, state.ToolbarPosition.Top);
            Assert.True(state.MainControlsUnfolded);
            Assert.Null(state.PreviousCanvasMode);
            Assert.Contains(SideEffect.RestoreInkStrokes, effects);
            Assert.Contains(SideEffect.RestoreCanvasMode, effects);
        }

        [Fact]
        public void DraggingRestoreButton_UpdatesOnlyRestorePosition()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();
            state.RestoreButtonPosition = new BarPosition(100, 100);
            state.ToolbarPosition = new BarPosition(10, 20);

            FloatingToolbarTransitions.BeginDrag(state, true, new BarPosition(200, 200));
            FloatingToolbarTransitions.MoveDrag(state, new BarPosition(230, 240));

            Assert.Equal(130, state.RestoreButtonPosition.Left);
            Assert.Equal(140, state.RestoreButtonPosition.Top);
            Assert.Equal(10, state.ToolbarPosition.Left);
            Assert.Equal(20, state.ToolbarPosition.Top);
        }

        [Fact]
        public void RestoreButtonClick_RestoresCollapsedToolbar()
        {
            FloatingToolbarState state = FloatingToolbarState.CreateInitial();
            FloatingToolbarTransitions.Collapse(state, new CanvasMode { IsCursorMode = true, BoardMode = 0 });
            BarPosition clickPoint = new BarPosition(300, 400);
            FloatingToolbarTransitions.BeginDrag(state, true, clickPoint);

            var effects = FloatingToolbarTransitions.EndDrag(state, clickPoint);

            Assert.Equal(ToolbarVisualState.Expanded, state.Visual);
            Assert.Contains(SideEffect.HideDragOverlay, effects);
            Assert.Contains(SideEffect.ForceUnfoldMainControls, effects);
        }

        [Theory]
        [InlineData(-1.0, 0.0)]
        [InlineData(0.35, 0.35)]
        [InlineData(2.0, 1.0)]
        public void ResolveOpacityAlpha_ClampsValue(double input, double expected)
        {
            Assert.Equal(expected, FloatingToolbarTransitions.ResolveOpacityAlpha(input), 6);
        }
    }
}
