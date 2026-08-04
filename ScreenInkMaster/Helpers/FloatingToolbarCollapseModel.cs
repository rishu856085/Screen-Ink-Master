using System;
using System.Collections.Generic;

namespace ScreenInkMaster.Helpers
{
    /// <summary>
    /// Visual state of the floating toolbar: either fully expanded (visible) or collapsed (hidden).
    /// </summary>
    internal enum ToolbarVisualState
    {
        Expanded,
        Collapsed
    }

    /// <summary>
    /// Side-effect commands emitted by pure transition functions.
    /// The WPF adapter translates these into actual UI/canvas operations.
    /// </summary>
    internal enum SideEffect
    {
        EnterCursorMode,
        RestoreCanvasMode,
        ForceUnfoldMainControls,
        ShowDragOverlay,
        HideDragOverlay,
        SuppressAutoClear,
        ReleaseAutoClear,
        HideInkStrokes,
        RestoreInkStrokes
    }

    /// <summary>
    /// Position of a floating bar element (Left/Top from Margin).
    /// Right and Bottom are fixed constants in the Margin-based layout scheme.
    /// </summary>
    internal struct BarPosition
    {
        public double Left;
        public double Top;

        /// <summary>Fixed Right margin value used by all floating bar elements.</summary>
        public const double Right = -2000;

        /// <summary>Fixed Bottom margin value used by all floating bar elements.</summary>
        public const double Bottom = -200;

        public BarPosition(double left, double top)
        {
            Left = left;
            Top = top;
        }
    }

    /// <summary>
    /// Pure representation of the canvas mode state — mirrors the WPF CanvasModeSnapshot
    /// but without any WPF dependencies.
    /// </summary>
    internal struct CanvasMode
    {
        /// <summary>True when Main_Grid.Background == Brushes.Transparent (click-through mode).</summary>
        public bool IsCursorMode;

        /// <summary>0 = desktop/screen, 1 = blackboard.</summary>
        public int BoardMode;

        /// <summary>InkCanvasEditingMode as int (pen, eraser, select, etc.).</summary>
        public int EditingMode;

        /// <summary>Whether the eraser tool is force-selected.</summary>
        public bool ForceEraser;

        /// <summary>Ink colour swatch index (0-5 standard, 6 = custom).</summary>
        public int InkColorIndex;

        /// <summary>Active drawing shape mode.</summary>
        public int DrawingShapeMode;
    }

    /// <summary>
    /// Mutable state container for the floating toolbar collapse/expand feature.
    /// Pure (no WPF dependencies) — designed to be driven by transition functions
    /// and tested via property-based tests.
    /// </summary>
    internal sealed class FloatingToolbarState
    {
        /// <summary>Current visual state of the toolbar.</summary>
        public ToolbarVisualState Visual;

        /// <summary>Current position of the main floating toolbar.</summary>
        public BarPosition ToolbarPosition;

        /// <summary>Current position of the restore button.</summary>
        public BarPosition RestoreButtonPosition;

        /// <summary>
        /// Canvas mode captured at collapse time. Null means no mode has been recorded
        /// (either never collapsed, or already restored).
        /// </summary>
        public CanvasMode? PreviousCanvasMode;

        /// <summary>Whether the main controls panel is currently unfolded.</summary>
        public bool MainControlsUnfolded;

        /// <summary>Whether a drag operation is currently in progress.</summary>
        public bool IsDragInEffect;

        /// <summary>True if the drag target is the restore button; false if it's the main toolbar.</summary>
        public bool DragTargetIsRestoreButton;

        /// <summary>The point where the current drag started (for click-vs-drag discrimination).</summary>
        public BarPosition DragDownPoint;

        /// <summary>The last known drag point, used for delta computation in MoveDrag.</summary>
        public BarPosition LastDragPoint;

        /// <summary>
        /// Factory method that creates the initial state at application startup.
        /// Toolbar starts Expanded with no previously captured canvas mode (R6.1, R6.2).
        /// </summary>
        public static FloatingToolbarState CreateInitial()
        {
            return new FloatingToolbarState
            {
                Visual = ToolbarVisualState.Expanded,
                ToolbarPosition = new BarPosition(100, 10),
                RestoreButtonPosition = new BarPosition(100, 10),
                PreviousCanvasMode = null,
                MainControlsUnfolded = true,
                IsDragInEffect = false,
                DragTargetIsRestoreButton = false,
                DragDownPoint = new BarPosition(0, 0),
                LastDragPoint = new BarPosition(0, 0)
            };
        }
    }

    /// <summary>
    /// Sources that can trigger an external show request while the toolbar is collapsed.
    /// Each represents an existing code path that calls SetBorderFloatingBarMainControlsVisibility(true).
    /// </summary>
    internal enum ExternalShowSource
    {
        KeyHideHotkey,
        PptSlideshowStart,
        PptSlideshowEnd,
        BlackboardModeChange,
        AlwaysUnfoldToggle
    }

    /// <summary>
    /// Pure transition functions for the floating toolbar collapse/expand feature.
    /// Each method mutates state in-place and returns a list of side-effect commands
    /// for the WPF adapter to execute. No persistence effects are ever emitted (R6.3).
    /// </summary>
    internal static class FloatingToolbarTransitions
    {
        /// <summary>
        /// Transition: Expanded → Collapsed.
        /// If already Collapsed, this is a no-op (idempotent).
        /// Does NOT check any IsAlwaysUnfoldFloatingBar flag — explicit collapse always wins (R5.2).
        /// Requirements: 1.2, 1.3, 1.4, 4.1, 4.2, 4.3, 4.6, 5.2, 6.3
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="canvasMode">The current canvas mode at the moment of collapse.</param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> Collapse(FloatingToolbarState state, CanvasMode canvasMode)
        {
            var effects = new List<SideEffect>();

            // Already collapsed → idempotent no-op
            if (state.Visual == ToolbarVisualState.Collapsed)
                return effects;

            // Transition state
            state.Visual = ToolbarVisualState.Collapsed;                         // R1.3
            state.PreviousCanvasMode = canvasMode;                              // R4.1
            state.RestoreButtonPosition = state.ToolbarPosition;                // R3.1 position sync

            // Build side effects
            effects.Add(SideEffect.SuppressAutoClear);                          // R4.6

            // EnterCursorMode only if not already in cursor mode on desktop (R4.2, R4.3)
            if (!canvasMode.IsCursorMode || canvasMode.BoardMode != 0)
            {
                effects.Add(SideEffect.EnterCursorMode);                        // R4.2
            }

            effects.Add(SideEffect.ReleaseAutoClear);                           // R4.6

            // Hide ink strokes on collapse
            effects.Add(SideEffect.HideInkStrokes);

            return effects;
        }

        /// <summary>
        /// Transition: Collapsed → Expanded.
        /// If already Expanded, this is a no-op (idempotent).
        /// Position syncs from RestoreButtonPosition back to ToolbarPosition.
        /// Main controls are always fully unfolded on restore.
        /// Requirements: 2.1, 2.2, 2.3, 3.4, 4.4, 4.5, 5.3, 5.4
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> Restore(FloatingToolbarState state)
        {
            var effects = new List<SideEffect>();

            // Already expanded → idempotent no-op
            if (state.Visual == ToolbarVisualState.Expanded)
                return effects;

            // Transition state
            state.Visual = ToolbarVisualState.Expanded;                          // R2.1, R2.2
            state.ToolbarPosition = state.RestoreButtonPosition;                // R3.4 position sync
            state.MainControlsUnfolded = true;                                  // R2.3, R5.3, R5.4

            // Build side effects
            effects.Add(SideEffect.ForceUnfoldMainControls);                    // R5.3, R5.4 — always

            // Restore ink strokes visibility before restoring canvas mode
            effects.Add(SideEffect.RestoreInkStrokes);

            // RestoreCanvasMode only if a previous mode was captured (R4.4, R4.5)
            if (state.PreviousCanvasMode != null)
            {
                effects.Add(SideEffect.RestoreCanvasMode);                      // R4.4
            }

            // Clear the captured mode after emitting effects (R4.5 — next restore without collapse is no-op)
            state.PreviousCanvasMode = null;

            return effects;
        }

        /// <summary>
        /// Handles an external show request (hotkey, PPT slideshow, blackboard, always-unfold toggle).
        /// If Collapsed → delegates to Restore (full expand with all its side effects).
        /// If Expanded → just ensures MainControlsUnfolded = true and emits ForceUnfoldMainControls.
        /// Requirements: 5.3, 5.4, 5.5
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="source">The source of the external show request.</param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> ExternalShowRequest(FloatingToolbarState state, ExternalShowSource source)
        {
            if (state.Visual == ToolbarVisualState.Collapsed)
            {
                // Collapsed → full restore (R5.5)
                return Restore(state);
            }

            // Expanded → just ensure main controls are unfolded (R5.3, R5.4)
            state.MainControlsUnfolded = true;
            var effects = new List<SideEffect>();
            effects.Add(SideEffect.ForceUnfoldMainControls);
            return effects;
        }

        /// <summary>
        /// Handles fold/unfold toggle of the main controls (Emoji_Fold_Button click behaviour).
        /// In Expanded state: toggles MainControlsUnfolded, but if isAlwaysUnfold is true then
        /// pins MainControlsUnfolded = true (never folds).
        /// In Collapsed state: hide-request (isAlwaysUnfold=false) just sets MainControlsUnfolded=false
        /// with no visual change; show-request (isAlwaysUnfold=true) delegates to Restore.
        /// Requirements: 5.1, 5.3, 5.4, 5.5
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="isAlwaysUnfold">Whether the Keep_Toolbar_Unfolded setting is enabled.</param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> FoldToggle(FloatingToolbarState state, bool isAlwaysUnfold)
        {
            var effects = new List<SideEffect>();

            if (state.Visual == ToolbarVisualState.Expanded)
            {
                // Expanded: toggle fold, but always-unfold pins it true (R5.1, R5.3)
                if (isAlwaysUnfold)
                {
                    state.MainControlsUnfolded = true;
                    effects.Add(SideEffect.ForceUnfoldMainControls);
                }
                else
                {
                    state.MainControlsUnfolded = !state.MainControlsUnfolded;
                }
                return effects;
            }

            // Collapsed state
            if (isAlwaysUnfold)
            {
                // Show-request (unfold=true) → delegate to Restore (R5.5)
                return Restore(state);
            }
            else
            {
                // Hide-request (unfold=false) → just set flag false, no visual change
                state.MainControlsUnfolded = false;
                return effects;  // empty — no side effects, Visual unchanged
            }
        }

        /// <summary>
        /// Begins a drag operation on either the main toolbar (Emoji_Fold_Button) or the Restore_Button.
        /// Sets drag state fields and emits ShowDragOverlay.
        /// Requirements: 2.1, 3.2, 3.5, 5.1, 5.5
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="targetIsRestoreButton">True if dragging the Restore_Button; false for the main toolbar handle.</param>
        /// <param name="point">The screen position where the drag started.</param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> BeginDrag(FloatingToolbarState state, bool targetIsRestoreButton, BarPosition point)
        {
            var effects = new List<SideEffect>();

            state.IsDragInEffect = true;
            state.DragTargetIsRestoreButton = targetIsRestoreButton;
            state.DragDownPoint = point;
            state.LastDragPoint = point;

            effects.Add(SideEffect.ShowDragOverlay);

            return effects;
        }

        /// <summary>
        /// Processes a drag move event. Computes the delta from the last known drag point
        /// and updates the appropriate element's position.
        /// If no drag is in effect, this is a no-op.
        /// When dragging the main toolbar (not collapsed), RestoreButtonPosition is NOT updated
        /// (it syncs on collapse). When collapsed and dragging toolbar handle — also moves RestoreButton.
        /// Requirements: 3.2, 5.1
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="point">The current pointer position.</param>
        /// <returns>Empty list (no side effects for move).</returns>
        public static List<SideEffect> MoveDrag(FloatingToolbarState state, BarPosition point)
        {
            var effects = new List<SideEffect>();

            if (!state.IsDragInEffect)
                return effects;

            double dx = point.Left - state.LastDragPoint.Left;
            double dy = point.Top - state.LastDragPoint.Top;

            if (state.DragTargetIsRestoreButton)
            {
                // Dragging the Restore_Button: update only its position (R3.2)
                state.RestoreButtonPosition.Left += dx;
                state.RestoreButtonPosition.Top += dy;
            }
            else
            {
                // Dragging the main toolbar handle (Emoji_Fold_Button)
                state.ToolbarPosition.Left += dx;
                state.ToolbarPosition.Top += dy;

                // If collapsed, the Restore_Button position tracks the toolbar position (R3.2)
                if (state.Visual == ToolbarVisualState.Collapsed)
                {
                    state.RestoreButtonPosition.Left += dx;
                    state.RestoreButtonPosition.Top += dy;
                }
            }

            state.LastDragPoint = point;

            return effects;
        }

        /// <summary>
        /// Ends a drag operation. Determines whether this was a click (release at same point as down)
        /// or a genuine drag. Emits HideDragOverlay.
        /// Click behaviour:
        ///   - If DragTargetIsRestoreButton or Visual == Collapsed → delegates to Restore (R2.1, R5.5)
        ///   - Else (toolbar handle click in Expanded state) → toggles MainControlsUnfolded (R5.1)
        /// Non-click (drag release):
        ///   - Does nothing further — state stays as-is (R3.3: drag release does NOT trigger restore)
        /// Requirements: 2.1, 3.3, 3.5, 5.1, 5.5
        /// </summary>
        /// <param name="state">Current toolbar state (mutated in-place).</param>
        /// <param name="releasePoint">
        /// The point where the pointer was released, or null for the KeyHide hotkey case (e == null).
        /// Null is treated as a click.
        /// </param>
        /// <returns>List of side-effect commands for the WPF adapter to execute.</returns>
        public static List<SideEffect> EndDrag(FloatingToolbarState state, BarPosition? releasePoint)
        {
            var effects = new List<SideEffect>();

            state.IsDragInEffect = false;
            effects.Add(SideEffect.HideDragOverlay);

            // Determine if this is a click: releasePoint == null (KeyHide hotkey)
            // or release exactly at the same point as down.
            bool isClick = !releasePoint.HasValue
                || (releasePoint.Value.Left == state.DragDownPoint.Left
                    && releasePoint.Value.Top == state.DragDownPoint.Top);

            if (isClick)
            {
                if (state.DragTargetIsRestoreButton || state.Visual == ToolbarVisualState.Collapsed)
                {
                    // Restore_Button click or any click in Collapsed state → full restore (R2.1, R5.5)
                    var restoreEffects = Restore(state);
                    effects.AddRange(restoreEffects);
                }
                else
                {
                    // Toolbar handle click in Expanded state → toggle fold (R5.1)
                    state.MainControlsUnfolded = !state.MainControlsUnfolded;
                }
            }
            // Non-click (drag release): do nothing further — R3.3

            return effects;
        }

        /// <summary>
        /// Returns the scale values that the Restore_Button should use — identity copy of the toolbar's scale.
        /// Requirements: 7.4
        /// </summary>
        public static (double ScaleX, double ScaleY) MirrorScale(double toolbarScaleX, double toolbarScaleY)
            => (toolbarScaleX, toolbarScaleY);

        /// <summary>
        /// Resolves a floating bar opacity setting into a clamped alpha value [0, 1].
        /// Both the toolbar and restore button receive the same resolved alpha.
        /// Requirements: 7.5
        /// </summary>
        public static double ResolveOpacityAlpha(double floatingBarOpacity)
            => Math.Max(0.0, Math.Min(1.0, floatingBarOpacity));
    }
}
