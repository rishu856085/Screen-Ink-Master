# Implementation Plan: toolbar-collapse-button

## Overview

Implementation do layers me hoti hai, aur order deliberately "pure model pehle, WPF baad me" hai:

1. **Pure model** (`ScreenInkMaster/Helpers/FloatingToolbarCollapseModel.cs`) — saari transition decision logic (collapse, restore, drag, external show request, visual mirroring math) WPF types ke bina. Yahi layer 13 correctness properties ke against FsCheck se test hoti hai, bina UI thread ke.
2. **WPF adapter** — `MainWindow.xaml` me naya Collapse_Button + `ViewboxFloatingBarRestore`, aur `MainWindow.xaml.cs` me state fields, `CanvasModeSnapshot`, transition methods, position/scale/opacity sync, shared drag engine, interception guard, aur startup init.

Test project (`ScreenInkMaster.Tests`, xUnit + FsCheck, net472) repo me pehli baar add ho raha hai, aur wo **sirf** pure model ko drive karta hai. WPF-level cheezein (styling, hit-testing, PPT flows) design ki manual checklist par chhodi gayi hain — unke liye koi automated task nahi hai.

Language: C# 8.0, .NET Framework 4.7.2 (classic `.csproj`), build MSBuild se.

## Tasks

- [x] 1. Pure model ka skeleton aur test harness khada karo
  - [x] 1.1 `ScreenInkMaster/Helpers/FloatingToolbarCollapseModel.cs` banao — sirf types aur state
    - `ToolbarVisualState` enum (`Expanded`, `Collapsed`), `SideEffect` enum (`EnterCursorMode`, `RestoreCanvasMode`, `ForceUnfoldMainControls`, `ShowDragOverlay`, `HideDragOverlay`, `SuppressAutoClear`, `ReleaseAutoClear`)
    - `BarPosition` struct with `Left`/`Top` fields aur `Right = -2000`, `Bottom = -200` constants
    - `CanvasMode` struct (`IsCursorMode`, `BoardMode`, `EditingMode` as int, `ForceEraser`, `InkColorIndex`, `DrawingShapeMode`)
    - `FloatingToolbarState` class with `Visual`, `ToolbarPosition`, `RestoreButtonPosition`, `PreviousCanvasMode` (nullable), `MainControlsUnfolded`, `IsDragInEffect`, `DragTargetIsRestoreButton`, `DragDownPoint`, plus `CreateInitial()` factory jo Expanded + `PreviousCanvasMode = null` deta hai
    - Koi `System.Windows` reference nahi — file `Ink Canvas.csproj` ke `<Compile>` list me add karo
    - _Requirements: 3.2, 4.1, 6.1, 6.3_

  - [x] 1.2 `ScreenInkMaster.Tests` project setup karo
    - `ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj` banao: `net472`, xUnit + `xunit.runner.visualstudio` + `Microsoft.NET.Test.Sdk` + `FsCheck.Xunit`, saare package versions pinned
    - `ScreenInkMaster.sln` me project add karo (`dotnet sln "ScreenInkMaster.sln" add`), aur `ScreenInkMaster/ScreenInkMaster.csproj` ka `ProjectReference` daalo
    - Agar main project ka reference Office interop / WPF ke wajah se test run todta hai, fallback: `FloatingToolbarCollapseModel.cs` ko `<Compile Include="..\ScreenInkMaster\Helpers\FloatingToolbarCollapseModel.cs" Link="FloatingToolbarCollapseModel.cs" />` se link karo aur reason ko csproj comment me note karo
    - Pure model `internal` hai, isliye main project me `[assembly: InternalsVisibleTo("ScreenInkMaster.Tests")]` add karo (`Properties/AssemblyInfo.cs`)
    - _Requirements: 6.3_

  - [ ]* 1.3 Harness smoke test likho
    - Ek xUnit fact + ek trivial FsCheck property jo `FloatingToolbarState.CreateInitial()` par chalti hai: `Visual == Expanded`, `PreviousCanvasMode == null`
    - Confirm karo FsCheck default 100 iterations chal rahi hain
    - _Requirements: 6.1, 6.2_

- [x] 2. Collapse / Restore / external-show transitions pure model me
  - [x] 2.1 `Collapse(state, canvasMode)` implement karo
    - Already Collapsed ho to no-op (idempotent), warna: `Visual = Collapsed`, `PreviousCanvasMode = canvasMode`, `RestoreButtonPosition = ToolbarPosition`
    - Side effects: `SuppressAutoClear`, `EnterCursorMode` (sirf jab `canvasMode.IsCursorMode == false` ya `BoardMode != 0`), `ReleaseAutoClear` — koi persistence effect kabhi nahi
    - `IsAlwaysUnfoldFloatingBar`-type flag ko yeh function dekhta hi nahi (explicit collapse hamesha jeetta hai)
    - _Requirements: 1.2, 1.3, 1.4, 4.1, 4.2, 4.3, 4.6, 5.2, 6.3_

  - [x] 2.2 `Restore(state)` implement karo
    - Already Expanded ho to no-op, warna: `Visual = Expanded`, `ToolbarPosition = RestoreButtonPosition`, `MainControlsUnfolded = true`, `PreviousCanvasMode = null`
    - Side effects: `ForceUnfoldMainControls` hamesha; `RestoreCanvasMode` sirf jab `PreviousCanvasMode != null`
    - _Requirements: 2.1, 2.2, 2.3, 3.4, 4.4, 4.5, 5.3, 5.4_

  - [x] 2.3 `ExternalShowRequest(state, source)` aur `FoldToggle(state, isAlwaysUnfold)` implement karo
    - `ExternalShowRequest`: Collapsed me ho to `Restore` par delegate karo, Expanded me ho to sirf `MainControlsUnfolded = true`. Source enum: `KeyHideHotkey`, `PptSlideshowStart`, `PptSlideshowEnd`, `BlackboardModeChange`, `AlwaysUnfoldToggle`
    - `FoldToggle`: Expanded me fold flag toggle, lekin `isAlwaysUnfold == true` par `MainControlsUnfolded` `true` par pinned; Collapsed me hide-request sirf flag `false` karta hai aur `Visual` nahi badalta
    - _Requirements: 5.1, 5.3, 5.4, 5.5_

  - [ ]* 2.4 Property test: Collapse always yields Collapsed_State
    - **Property 1: Collapse always yields Collapsed_State**
    - Tag: `// Feature: toolbar-collapse-button, Property 1: Collapse always yields Collapsed_State`
    - Generators: random `BarPosition` (negative aur large values included), random `CanvasMode`, random fold flag, random always-unfold flag
    - **Validates: Requirements 1.2, 1.3, 1.4, 5.2**

  - [ ]* 2.5 Property test: Restore always yields a fully unfolded Expanded_State
    - **Property 2: Restore always yields a fully unfolded Expanded_State**
    - Tag: `// Feature: toolbar-collapse-button, Property 2: Restore always yields a fully unfolded Expanded_State`
    - Assert karo `MainControlsUnfolded == true` aur `ForceUnfoldMainControls` effect emit hua, chahe collapse se pehle folded tha ya unfolded
    - **Validates: Requirements 2.2, 2.3, 5.3, 5.4**

  - [ ]* 2.6 Property test: Collapse ends in Cursor_Mode with no redundant mode commands
    - **Property 8: Collapse ends in Cursor_Mode with no redundant mode commands**
    - Tag: `// Feature: toolbar-collapse-button, Property 8: Collapse ends in Cursor_Mode with no redundant mode commands`
    - Already-cursor-and-desktop case me `EnterCursorMode` effect list me nahi hona chahiye
    - **Validates: Requirements 4.2, 4.3**

  - [ ]* 2.7 Property test: Canvas mode capture/restore round trip
    - **Property 9: Canvas mode capture/restore round trip**
    - Tag: `// Feature: toolbar-collapse-button, Property 9: Canvas mode capture/restore round trip`
    - Collapse → Restore ke baad restored `CanvasMode` original ke saare fields ke barabar (board mode, cursor flag, editing mode, eraser, colour index, shape mode)
    - **Validates: Requirements 4.1, 4.4**

  - [ ]* 2.8 Property test: External show requests escape Collapsed_State
    - **Property 11: External show requests escape Collapsed_State**
    - Tag: `// Feature: toolbar-collapse-button, Property 11: External show requests escape Collapsed_State`
    - Har source value ke liye Collapsed → Expanded aur Restore_Button hidden
    - **Validates: Requirements 5.5**

  - [ ]* 2.9 Example-based unit tests likho collapse/restore edge cases ke liye
    - Initial state Expanded hai aur Restore_Button hidden hai (R6.1, R6.2)
    - `PreviousCanvasMode == null` par `Restore` koi `RestoreCanvasMode` effect emit nahi karta (R4.5)
    - Kisi bhi sequence me `Collapse`/`Restore` persistence-type effect emit nahi karte (R6.3)
    - _Requirements: 4.5, 6.1, 6.2, 6.3_

- [x] 3. Shared drag engine pure model me
  - [x] 3.1 `BeginDrag(state, targetIsRestoreButton, point)`, `MoveDrag(state, point)`, `EndDrag(state, point)` implement karo
    - `BeginDrag`: `IsDragInEffect = true`, `DragTargetIsRestoreButton` set, `DragDownPoint = point`, effect `ShowDragOverlay`
    - `MoveDrag`: `IsDragInEffect == false` par no-op; warna target position += (point - lastPoint), `Right`/`Bottom` constants untouched
    - `EndDrag`: `IsDragInEffect = false`, effect `HideDragOverlay`; click = release point exactly `DragDownPoint` ke barabar (ya `point == null`, jaisa `KeyHide` hotkey ka `e == null` case). Restore-button click ya collapsed state par `Restore` chalao, warna fold toggle; non-click release par state Collapsed hi rakho
    - _Requirements: 2.1, 3.2, 3.3, 3.4, 3.5, 5.1, 5.5_

  - [ ]* 3.2 Property test: Click-vs-drag discrimination on Restore_Button
    - **Property 4: Click-vs-drag discrimination on Restore_Button**
    - Tag: `// Feature: toolbar-collapse-button, Property 4: Click-vs-drag discrimination on Restore_Button`
    - Random down/up coordinate pairs (equal aur unequal dono generate karo): Expanded hota hai **iff** coordinates exactly equal
    - **Validates: Requirements 2.1, 3.3**

  - [ ]* 3.3 Property test: Drag translation arithmetic aur margin invariant
    - **Property 5: Drag translation arithmetic aur margin invariant**
    - Tag: `// Feature: toolbar-collapse-button, Property 5: Drag translation arithmetic aur margin invariant`
    - Random starting position + random delta list: final position == start + sum(deltas), aur har step par `Right == -2000`, `Bottom == -200`
    - **Validates: Requirements 3.2**

  - [ ]* 3.4 Property test: Position round trip through collapse → drag → restore
    - **Property 6: Position round trip through collapse → drag → restore**
    - Tag: `// Feature: toolbar-collapse-button, Property 6: Position round trip through collapse → drag → restore`
    - Drag path ke saath: toolbar position == Restore_Button ki last position; empty drag path ke saath: collapse se pehle wali position
    - **Validates: Requirements 3.1, 3.4**

  - [ ]* 3.5 Property test: Drag overlay lifecycle
    - **Property 7: Drag overlay lifecycle**
    - Tag: `// Feature: toolbar-collapse-button, Property 7: Drag overlay lifecycle`
    - Random down/move/up sequences (dono handles par): overlay-visible flag aur `IsDragInEffect` kabhi diverge nahi karte
    - **Validates: Requirements 3.5**

  - [ ]* 3.6 Property test: Emoji_Fold_Button behaviour preserved
    - **Property 12: Emoji_Fold_Button behaviour preserved**
    - Tag: `// Feature: toolbar-collapse-button, Property 12: Emoji_Fold_Button behaviour preserved`
    - Fold-handle drag → position move + fold flag unchanged; fold-handle click → fold toggle (always-unfold on hone par unfolded pinned); kisi bhi case me `Visual != Collapsed`
    - **Validates: Requirements 5.1**

- [x] 4. Checkpoint — pure model complete
  - Ensure all tests pass, ask the user if questions arise.

- [x] 5. Visual mirroring math aur full-sequence invariant
  - [x] 5.1 Pure mirroring helpers add karo model me
    - `MirrorScale(double toolbarScaleX, double toolbarScaleY)` → Restore_Button ke scale values (identity copy)
    - `ResolveOpacityAlpha(double floatingBarOpacity)` → clamped alpha (out-of-range values clamp hoti hain, jaise existing `ApplyFloatingBarOpacity` karta hai) — dono elements ke liye same value return kare
    - _Requirements: 7.4, 7.5_

  - [ ]* 5.2 Property test: Restore_Button visual mirroring
    - **Property 13: Restore_Button visual mirroring**
    - Tag: `// Feature: toolbar-collapse-button, Property 13: Restore_Button visual mirroring`
    - Random scale factors aur random opacity values (out-of-range included): scale equal, aur resolved alpha dono ke liye equal
    - **Validates: Requirements 7.4, 7.5**

  - [ ]* 5.3 Property test: Collapsed_State invariant across arbitrary command sequences
    - **Property 3: Collapsed_State invariant**
    - Tag: `// Feature: toolbar-collapse-button, Property 3: Collapsed_State invariant`
    - Random command sequences (length 0-20) of collapse / restore / begin-move-end drag / fold toggle / external show request; har step ke baad assert: Collapsed → toolbar hidden + non-hit-testable + Restore_Button visible, Expanded → toolbar visible + hit-testable + Restore_Button hidden
    - Isi test me Property 10 ka persistence check bhi assert karo: poori sequence me koi persistence effect emit nahi hui
    - **Validates: Requirements 1.5, 5.6, 6.3, 4.6**

- [x] 6. XAML — naye controls add karo
  - [x] 6.1 `MainWindow.xaml` me Collapse_Button daalo
    - `StackPanelFloatingBar` ka **direct child** (`StackPanelCanvacMain` aur `StackPanelCanvasControls` ke baad), `BorderFloatingBarMainControls` ke andar — mode-based panel toggling se hide na ho
    - `local:ClickSensitiveGrid x:Name="GridCollapseFloatingBar" Click="CollapseFloatingBar_Click"`, `Cursor="Hand"`, tooltip
    - `ui:SymbolIcon x:Name="SymbolIconCollapseFloatingBar" Symbol="Remove" Foreground="{DynamicResource FloatBarForeground}"` — enum member exist karta hai confirm karo, warna `Symbol.Back` fallback (`Cancel` avoid karo, wo exit ke liye use ho raha hai)
    - _Requirements: 1.1, 2.5, 7.1_

  - [x] 6.2 `MainWindow.xaml` me `ViewboxFloatingBarRestore` add karo
    - `ViewboxFloatingBar` ke immediately baad aur `GridForFloatingBarDraging` se pehle (z-order overlay ke liye)
    - `Margin="100,10,-2000,-200"`, `Height="50"`, `HorizontalAlignment=Left`, `VerticalAlignment=Top`, `Visibility="Collapsed"`, `IsHitTestVisible="False"`, `LayoutTransform` me `ScaleTransform x:Name="ViewboxFloatingBarRestoreScaleTransform"`
    - Andar `Border x:Name="BorderFloatingBarRestoreButton"`: 36x36, `CornerRadius=5`, `BorderThickness=1`, `FloatBarBackground` / `FloatBarBorderBrush`, `MouseDown="RestoreFloatingBarButton_MouseDown"`, `MouseUp="SymbolIconEmoji_MouseUp"`
    - Icon `SymbolIconRestoreFloatingBar` with `Symbol="OpenPane"` (fallback `Symbol.Forward`), `Foreground="{DynamicResource FloatBarForeground}"`
    - _Requirements: 2.5, 3.2, 7.1, 7.2, 7.3, 7.4_

- [x] 7. `MainWindow.xaml.cs` wiring
  - [x] 7.1 State fields aur `CanvasModeSnapshot` add karo
    - `#region Drag` ke paas: `isFloatingToolbarCollapsed`, `previousCanvasModeBeforeCollapse`, `isRestoringFloatingToolbar`, `floatingBarDragTarget`, plus `FloatingToolbarCollapseDurationMs = 100` aur `FloatingToolbarExpandDurationMs = 160`
    - Private sealed `CanvasModeSnapshot` class + `CaptureCanvasMode()` (`Main_Grid.Background == Brushes.Transparent`, `currentMode`, `inkCanvas.EditingMode`, `forceEraser`, `inkColor`, `drawingShapeMode`)
    - `Settings.cs` ko touch nahi karna — koi nayi persisted property nahi
    - _Requirements: 1.6, 2.4, 4.1, 6.3_

  - [x] 7.2 Canvas mode switching helpers likho (strokes-safe)
    - `EnterCursorModeForCollapse()`: `IsAutoClearWhenExitingWritingMode` ko in-memory suppress karo (`try/finally`, `SaveSettingsToFile()` nahi), board mode ho to `ImageBlackboard_MouseUp(null, null)`, phir `BtnHideInkCanvas_Click(BtnHideInkCanvas, null)` sirf jab already cursor mode nahi hai
    - `RestoreCanvasMode(snapshot)`: `null` par turant return; order — board mode, phir cursor/writing toggle, phir `inkColor`/`forceEraser`/`drawingShapeMode` + `ReapplyActiveInkColor()` + `EditingMode`
    - `Settings.Automation` / `Settings.Appearance` null-safe rakho
    - _Requirements: 4.2, 4.3, 4.4, 4.5, 4.6, 6.3_

  - [x] 7.3 Position / scale / opacity sync helpers add karo
    - `SetFloatingBarPosition(left, top)` (collapsed hone par Restore_Button bhi sync), `SetRestoreButtonPosition`, `SyncRestoreButtonPositionFromToolbar`, `SyncToolbarPositionFromRestoreButton`, `SyncRestoreButtonScale`
    - Existing direct `ViewboxFloatingBar.Margin = ...` assignment sites (PPT slideshow start ka delayed `Dispatcher.Invoke`, `ImageBlackboard_MouseUp`, `SymbolIconCursor_Click`, `pointDesktop` restore) ko `SetFloatingBarPosition(...)` par migrate karo — Expanded_State behaviour identical rehna chahiye
    - `ApplyFloatingBarOpacity()` me `BorderFloatingBarRestoreButton.Background = brush;` (null-guarded) add karo
    - _Requirements: 3.1, 3.2, 3.4, 7.4, 7.5_

  - [x] 7.4 `CollapseFloatingToolbar` / `RestoreFloatingToolbar` / `CollapseFloatingBar_Click` implement karo
    - Dono methods idempotent (repeat call par no-op)
    - Collapse: capture mode → position/scale/opacity sync → `EnterCursorModeForCollapse()` → flag set → `IsHitTestVisible = false` → 100 ms `PowerEase(Power = 4, EaseOut)` fade-out jiska `Completed` handler flag recheck karke `Visibility = Collapsed` karta hai → Restore_Button visible + fade-in
    - Restore: flag clear → position sync → Restore_Button hide → toolbar visible + 160 ms fade-in → `isRestoringFloatingToolbar` guard ke andar `SetBorderFloatingBarMainControlsVisibility(true, isAnimated)` → `RestoreCanvasMode(...)` → snapshot `null`
    - `CollapseFloatingBar_Click`: `HideSubPanels()` phir `CollapseFloatingToolbar()`
    - _Requirements: 1.2, 1.3, 1.4, 1.5, 1.6, 2.2, 2.3, 2.4, 5.2, 5.3, 5.4, 5.6_

  - [x] 7.5 Drag handlers ko shared engine me generalise karo
    - `BeginFloatingBarDrag(FrameworkElement target, MouseButtonEventArgs e)` extract karo; `SymbolIconEmoji_MouseDown` usko `ViewboxFloatingBar` ke saath call kare, naya `RestoreFloatingBarButton_MouseDown` `ViewboxFloatingBarRestore` ke saath
    - `SymbolIconEmoji_MouseMove`: `floatingBarDragTarget ?? ViewboxFloatingBar` par delta apply, restore target ke liye `SetRestoreButtonPosition`, warna `SetFloatingBarPosition`
    - `SymbolIconEmoji_MouseUp`: overlay hide, target clear, `e == null` ya same-point release par click; restore-target ya collapsed state par `RestoreFloatingToolbar()`, warna existing fold toggle — Emoji_Fold_Button ka behaviour bit-for-bit same
    - _Requirements: 2.1, 3.2, 3.3, 3.4, 3.5, 5.1, 5.5_

  - [x] 7.6 `SetBorderFloatingBarMainControlsVisibility` me interception guard add karo
    - Collapsed + `isVisible == true` + `!isRestoringFloatingToolbar` → `RestoreFloatingToolbar(isAnimated)` aur return
    - Collapsed + `isVisible == false` → sirf `borderFloatingBarMainControlsVisibility = false`, koi animation nahi
    - Baaki body untouched, taaki `KeyHide`, PPT slideshow start/end, blackboard toggle aur `ToggleSwitchAlwaysUnfoldFloatingBar_Toggled` automatically restore trigger karein
    - _Requirements: 5.4, 5.5_

  - [x] 7.7 Startup initialization add karo
    - Load path me (jahan `ApplyFloatingBarOpacity()` aur `IsAlwaysUnfoldFloatingBar` handle hote hain): flag `false`, snapshot `null`, `ViewboxFloatingBarRestore.Visibility = Collapsed` + `IsHitTestVisible = false`, `ViewboxFloatingBar.IsHitTestVisible = true`, `SyncRestoreButtonPositionFromToolbar()`, `SyncRestoreButtonScale()`
    - _Requirements: 6.1, 6.2, 6.3_

- [x] 8. Build aur verify
  - [x] 8.1 MSBuild se dono projects build karo
    - `msbuild "ScreenInkMaster.sln" /p:Configuration=Debug /p:Platform="Any CPU" /restore` chalao aur XAML markup-compile + C# errors zero karo
    - _Requirements: 1.1, 6.1_

  - [ ]* 8.2 Pura test suite run karo
    - `dotnet test "ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj"` (ya `vstest.console` net472 ke liye), saari 13 properties + unit tests green
    - _Requirements: 1.2, 2.1, 3.2, 4.4, 5.5, 6.3, 7.4_

- [x] 9. Final checkpoint
  - Ensure all tests pass, ask the user if questions arise.

## Notes

- `*` wale sub-tasks optional hain — MVP jaldi chahiye to skip kar sakte ho, par 13 properties ka coverage inhi me hai.
- Property tests **sirf** pure model ko drive karte hain; WPF-level cheezein (styling numbers, hit-test pass-through, PPT/blackboard flows, stroke preservation with auto-clear ON) design ki manual checklist se hand-verify karni hain.
- Har property test method par design ka exact tag comment chipkao: `// Feature: toolbar-collapse-button, Property {number}: {property text}`.
- FsCheck ka minimum 100 iterations per property rakho.
- Collapsed_State session-only hai — kisi bhi task me `Settings.cs` change ya `SaveSettingsToFile()` call nahi hona chahiye.
- Task 7.3 ka `Margin` migration mechanical refactor hai; agar wo bada lage to pehle sirf naye code paths ko `SetFloatingBarPosition` par le jao, aur existing sites ko usi task me alag commit me.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2"] },
    { "id": 1, "tasks": ["2.1", "1.3", "6.1"] },
    { "id": 2, "tasks": ["2.2", "2.4", "6.2"] },
    { "id": 3, "tasks": ["2.3", "2.5", "7.1"] },
    { "id": 4, "tasks": ["3.1", "2.6", "7.2"] },
    { "id": 5, "tasks": ["5.1", "2.7", "7.3"] },
    { "id": 6, "tasks": ["2.8", "2.9", "7.4"] },
    { "id": 7, "tasks": ["3.2", "3.3", "7.5"] },
    { "id": 8, "tasks": ["3.4", "3.5", "7.6"] },
    { "id": 9, "tasks": ["3.6", "5.2", "7.7"] },
    { "id": 10, "tasks": ["5.3", "8.1"] },
    { "id": 11, "tasks": ["8.2"] }
  ]
}
```
