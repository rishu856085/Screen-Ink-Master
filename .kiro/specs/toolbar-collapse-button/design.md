# Design Document

## Overview

Yeh design `ViewboxFloatingBar` ke saath ek **do-element system** banata hai:

1. **Floating_Toolbar** (`ViewboxFloatingBar`) — existing bada toolbar, jisme ab ek naya **Collapse_Button** add hota hai.
2. **Restore_Button** (`ViewboxFloatingBarRestore` → `BorderFloatingBarRestoreButton`) — naya 36x36 floating button, jo Floating_Toolbar ka sibling hai aur sirf Collapsed_State me visible rehta hai.

Dono elements ek hi `Margin`-based positioning scheme use karte hain (`Left, Top, -2000, -200`), isliye position hand-off dono directions me bas Left/Top copy karna hai.

State machine bahut chhota hai (2 states), lekin usme teen cross-cutting concerns hain jinko design me explicitly handle karna zaroori hai:

- **Canvas mode capture/restore** — collapse par Cursor_Mode, restore par purana mode wapas, aur strokes safe (auto-clear side effect ko suppress karna padta hai).
- **Interception** — existing callers (`KeyHide` hotkey, PPT slideshow start/end, blackboard toggle, `IsAlwaysUnfoldFloatingBar` toggle) jo `SetBorderFloatingBarMainControlsVisibility(true)` call karte hain, unhe Collapsed_State se automatically Expanded_State me le jaana hai.
- **Shared drag engine** — Emoji_Fold_Button ka existing drag code hi Restore_Button bhi use karega, ek drag-target indirection ke saath. Emoji_Fold_Button ka behaviour bilkul same rehta hai.

Existing `BorderFloatingBarMainControls` fold/unfold animation (ScaleX + Opacity) untouched rehti hai; Collapse feature uske **upar** ek extra layer hai (poora toolbar visible/hidden), fold ke andar nahi.

## Architecture

### State model

```mermaid
stateDiagram-v2
    [*] --> Expanded : app start (R6.1, R6.2)

    state Expanded {
        [*] --> Unfolded
        Unfolded --> Folded : Emoji_Fold_Button click
        Folded --> Unfolded : Emoji_Fold_Button click
    }

    Expanded --> Collapsed : Collapse_Button click (100ms)
    Collapsed --> Expanded : Restore_Button click (no pointer move, 160ms)
    Collapsed --> Expanded : external show request<br/>(KeyHide / PPT start-end / blackboard / init)

    Collapsed --> Collapsed : Restore_Button drag (position update only)
    Expanded --> Expanded : Emoji_Fold_Button drag (position update only)
```

Collapse/Expand ke saath jo bhi hota hai:

| Aspect | Expanded_State | Collapsed_State |
| --- | --- | --- |
| `ViewboxFloatingBar.Visibility` | `Visible` | `Collapsed` |
| `ViewboxFloatingBar.IsHitTestVisible` | `true` | `false` |
| `ViewboxFloatingBarRestore.Visibility` | `Collapsed` | `Visible` |
| `BorderFloatingBarMainControls` ScaleX / Opacity | 1 / 1 (restore ke baad force) | untouched (parent hidden hai) |
| Canvas mode | Previous_Canvas_Mode | Cursor_Mode |
| Position owner | `ViewboxFloatingBar.Margin` | `ViewboxFloatingBarRestore.Margin` |

### Layer split (testability ke liye)

WPF code-behind me pure logic aur visual effects mix ho jate hain, isliye transition ka **decision logic** ek chhote pure model me nikala jayega, aur `MainWindow` sirf uska output apply karega:

```mermaid
flowchart LR
    subgraph pure["Helpers/FloatingToolbarCollapseModel.cs (pure, no WPF deps)"]
        S[FloatingToolbarState<br/>IsCollapsed, ToolbarPos, RestorePos,<br/>PreviousCanvasMode, IsDragInEffect]
        F["Collapse / Restore / BeginDrag /<br/>MoveDrag / EndDrag / ExternalShowRequest"]
    end

    subgraph wpf["MainWindow.xaml.cs (thin adapter)"]
        H[Collapse_Button click<br/>Restore_Button mouse events<br/>SetBorderFloatingBarMainControlsVisibility]
        A["ApplyState(): Visibility, IsHitTestVisible,<br/>Margin, animations, canvas mode commands"]
    end

    H --> F --> S --> A
```

Model pure functions return karta hai: naya state + ek chhoti list of **side-effect commands** (`EnterCursorMode`, `RestoreCanvasMode`, `ForceUnfoldMainControls`, `ShowDragOverlay`, ...). `MainWindow` un commands ko WPF calls me translate karta hai. Iska fayda: saari transition rules 100+ generated inputs par test ho sakti hain bina UI thread ke (dekho Correctness Properties).

Agar implementation ke waqt pure model overkill lage, minimum requirement yeh hai: state fields aur transition methods (`CollapseFloatingToolbar` / `RestoreFloatingToolbar`) ek hi jagah rahen, aur koi bhi doosra code path directly `ViewboxFloatingBar.Visibility` na likhe.

### Collapse flow

```mermaid
sequenceDiagram
    participant U as User
    participant CB as Collapse_Button
    participant MW as MainWindow
    participant CV as Canvas (Main_Grid / inkCanvas)
    participant RB as Restore_Button

    U->>CB: click
    CB->>MW: CollapseFloatingToolbar()
    MW->>MW: previousCanvasModeBeforeCollapse = CaptureCanvasMode()
    MW->>RB: Margin = ViewboxFloatingBar.Margin (Left/Top)
    MW->>RB: scale + opacity sync
    MW->>CV: suppress auto-clear -> leave board mode -> enter Cursor_Mode -> restore auto-clear flag
    MW->>MW: isFloatingToolbarCollapsed = true<br/>ViewboxFloatingBar.IsHitTestVisible = false
    MW->>MW: fade ViewboxFloatingBar Opacity 1->0 (100ms, PowerEase 4 EaseOut)
    MW-->>MW: animation Completed -> Visibility = Collapsed
    MW->>RB: Visibility = Visible, Opacity 0->1 (100ms)
```

### Restore flow

```mermaid
sequenceDiagram
    participant U as User
    participant RB as Restore_Button
    participant MW as MainWindow
    participant TB as ViewboxFloatingBar
    participant CV as Canvas

    U->>RB: MouseDown (downPos recorded, overlay shown)
    U->>RB: MouseUp at same point
    RB->>MW: RestoreFloatingToolbar()
    MW->>TB: Margin = RestoreButton.Margin (Left/Top, Right -2000, Bottom -200)
    MW->>RB: Visibility = Collapsed, IsHitTestVisible = false
    MW->>TB: Visibility = Visible, IsHitTestVisible = true, Opacity 0->1 (160ms)
    MW->>MW: isRestoringFloatingToolbar = true<br/>SetBorderFloatingBarMainControlsVisibility(true)<br/>isRestoringFloatingToolbar = false
    MW->>CV: RestoreCanvasMode(previousCanvasModeBeforeCollapse)
    MW->>MW: previousCanvasModeBeforeCollapse = null
```

## Components and Interfaces

### 1. XAML — Collapse_Button (MainWindow.xaml, inside `BorderFloatingBarMainControls`)

Collapse_Button `BorderFloatingBarMainControls` ke andar rehta hai (R1.1). Placement ka ek trap hai jise explicitly avoid karna hai: `BtnHideInkCanvas_Click` mode ke hisaab se **dono** inner panels ko toggle karta hai —

| Canvas mode | `StackPanelCanvacMain` | `StackPanelCanvasControls` (aur uske andar ke exit/camera icons) |
| --- | --- | --- |
| Cursor / desktop mode | `Visible` | `Collapsed` (jab `IsAlwaysUnfoldFloatingBar` off hai) |
| Writing / board mode | `Collapsed` | `Visible` |

Yani in dono panels me se koi bhi *hamesha* visible nahi hai. R1.1 kehta hai ki Expanded_State me Collapse_Button visible rehna chahiye, isliye button `StackPanelFloatingBar` ka **direct child** banega (dono mode panels ka sibling, `BorderFloatingBarMainControls` ke andar hi). Isse na duplicate karna padta hai, na mode-based visibility usko chhupati hai.

```xml
<ui:SimpleStackPanel Name="StackPanelFloatingBar" Spacing="10" Orientation="Horizontal">
    <ui:SimpleStackPanel Name="StackPanelCanvacMain" ...>...</ui:SimpleStackPanel>
    <ui:SimpleStackPanel Name="StackPanelCanvasControls" ...>...</ui:SimpleStackPanel>

    <!-- naya: dono mode panels ke baad, isliye hamesha visible (R1.1) -->
    <ui:SimpleStackPanel Margin="0,5,10,5" Spacing="10"
                         Orientation="{Binding ElementName=StackPanelFloatingBar, Path=Orientation}">
        <local:ClickSensitiveGrid x:Name="GridCollapseFloatingBar" Click="CollapseFloatingBar_Click"
                                  Cursor="Hand" ToolTip="Collapse toolbar">
            <ui:SymbolIcon x:Name="SymbolIconCollapseFloatingBar" Symbol="Remove"
                           Foreground="{DynamicResource FloatBarForeground}"/>
        </local:ClickSensitiveGrid>
    </ui:SimpleStackPanel>
</ui:SimpleStackPanel>
```

Note: agar implementation ke waqt visually zaroori lage ki button exit icon ke bilkul saath baithe, to `StackPanelCanvasControls` ke andar wale exit group (`SymbolIconExitCanvas`, Camera, Repair) me daalna **mat** — wo group desktop mode me collapse ho jata hai aur R1.1 toot jayega.

- `local:ClickSensitiveGrid` use kiya gaya hai kyunki wo already press-then-release-on-same-element semantics deta hai (R1.2 ke stray-drag false positives se bachata hai).
- `Foreground="{DynamicResource FloatBarForeground}"` → R7.1.
- Icon `Symbol="Remove"` (minus) — Emoji_Fold_Button (`Emoji2`) aur Restore_Button se distinct (R2.5). Implementation ke waqt confirm karo ki enum member `iNKORE.UI.WPF.Modern.Controls.Symbol` me exist karta hai; nahi to `Symbol.Cancel` ke bajaye `Symbol.ChevronLeft`-type value ya `Symbol.Back` fallback use karo (Cancel already exit ke liye use ho raha hai, isliye use avoid karo).

### 2. XAML — Restore_Button (MainWindow.xaml, `ViewboxFloatingBar` ka sibling)

`ViewboxFloatingBar` ke **immediately baad**, `GridForFloatingBarDraging` se **pehle** insert hoga, taaki drag overlay z-order me upar rahe (existing behaviour ki tarah).

```xml
<Viewbox Name="ViewboxFloatingBarRestore" Margin="100,10,-2000,-200"
         HorizontalAlignment="Left" Height="50" VerticalAlignment="Top"
         Visibility="Collapsed" IsHitTestVisible="False">
    <Viewbox.LayoutTransform>
        <ScaleTransform x:Name="ViewboxFloatingBarRestoreScaleTransform" ScaleX="1" ScaleY="1"/>
    </Viewbox.LayoutTransform>
    <Border x:Name="BorderFloatingBarRestoreButton" Width="36" Height="36" CornerRadius="5"
            Background="{DynamicResource FloatBarBackground}"
            BorderThickness="1" BorderBrush="{DynamicResource FloatBarBorderBrush}"
            MouseDown="RestoreFloatingBarButton_MouseDown" MouseUp="SymbolIconEmoji_MouseUp">
        <ui:SimpleStackPanel Margin="0,5,0,5" Spacing="10" Orientation="Horizontal"
                             HorizontalAlignment="Center">
            <ui:SymbolIcon x:Name="SymbolIconRestoreFloatingBar" Symbol="OpenPane"
                           Foreground="{DynamicResource FloatBarForeground}"/>
        </ui:SimpleStackPanel>
    </Border>
</Viewbox>
```

- Structure Emoji_Fold_Button ka mirror hai: 36x36, CornerRadius 5, BorderThickness 1, same brushes → R7.2, R7.3.
- `Margin` scheme identical (`Left, Top, -2000, -200`) → R3.2 aur position sync trivially correct.
- Apna `ScaleTransform` hai jo code se `ViewboxFloatingBarScaleTransform` se copy hoga (R7.4). `ElementName` binding transforms par unreliable hoti hai (transform visual tree me nahi hota), isliye deliberately code-based sync.
- `MouseUp` seedha `SymbolIconEmoji_MouseUp` par jata hai — wahi shared drag/click terminator hai (neeche dekho).
- `Symbol="OpenPane"` — Collapse_Button (`Remove`) aur fold button (`Emoji2`) se distinct (R2.5). Agar enum member available na ho to `Symbol.Forward` fallback.

`GridForFloatingBarDraging` unchanged rehta hai (`MouseMove="SymbolIconEmoji_MouseMove" MouseUp="SymbolIconEmoji_MouseUp"`) — dono elements ka drag ek hi overlay ke through chalta hai (R3.5).

### 3. State fields (MainWindow.xaml.cs, `#region Drag` ke paas)

```csharp
// --- Collapse feature state (session-only, kabhi settings me save nahi hota: R6.3) ---
private bool isFloatingToolbarCollapsed = false;
private CanvasModeSnapshot previousCanvasModeBeforeCollapse = null;

/// <summary>Re-entrancy guard: RestoreFloatingToolbar ke andar se aayi
/// SetBorderFloatingBarMainControlsVisibility(true) call ko intercept nahi karna.</summary>
private bool isRestoringFloatingToolbar = false;

/// <summary>Kaunsa element drag ho raha hai: ViewboxFloatingBar ya ViewboxFloatingBarRestore.</summary>
private FrameworkElement floatingBarDragTarget = null;

private const int FloatingToolbarCollapseDurationMs = 100;  // R1.6
private const int FloatingToolbarExpandDurationMs = 160;    // R2.4
```

### 4. Previous_Canvas_Mode snapshot

Codebase me "canvas mode" ek single enum nahi hai; wo in fields ka combination hai:

| Concept | Existing state |
| --- | --- |
| Cursor_Mode (click-through) on/off | `Main_Grid.Background == Brushes.Transparent` → Cursor_Mode ON |
| Desktop vs blackboard | `currentMode` (`0` = screen/desktop, `1` = board) |
| Pen vs eraser vs select | `inkCanvas.EditingMode`, `forceEraser` |
| Selected colour | `inkColor` (0-5 swatch, 6 = custom) |
| Shape tool | `drawingShapeMode` |

```csharp
/// <summary>Collapse se pehle ka canvas mode. Sirf memory me rehta hai (R4.1, R6.3).</summary>
private sealed class CanvasModeSnapshot
{
    public bool WasCursorMode;                    // Main_Grid.Background == Brushes.Transparent
    public int WasCurrentMode;                    // 0 = desktop/screen, 1 = blackboard
    public InkCanvasEditingMode WasEditingMode;
    public bool WasForceEraser;
    public int WasInkColorIndex;
    public int WasDrawingShapeMode;
}

private CanvasModeSnapshot CaptureCanvasMode() => new CanvasModeSnapshot
{
    WasCursorMode = Main_Grid.Background == Brushes.Transparent,
    WasCurrentMode = currentMode,
    WasEditingMode = inkCanvas.EditingMode,
    WasForceEraser = forceEraser,
    WasInkColorIndex = inkColor,
    WasDrawingShapeMode = drawingShapeMode,
};
```

### 5. Canvas mode switching (strokes-safe)

`BtnHideInkCanvas_Click` writing mode se nikalte waqt `Settings.Automation.IsAutoClearWhenExitingWritingMode` dekhkar `BtnClear_Click` chala deta hai. Collapse ko strokes delete nahi karne chahiye (R4.6), isliye mode switch ke around wo flag temporarily suppress hoti hai — **in-memory only, `SaveSettingsToFile()` nahi** (R6.3).

```csharp
/// <summary>Canvas ko Cursor_Mode me le jata hai (R4.2). Already Cursor_Mode ho to no-op (R4.3).</summary>
private void EnterCursorModeForCollapse()
{
    bool previousAutoClear = Settings.Automation != null
                             && Settings.Automation.IsAutoClearWhenExitingWritingMode;
    try
    {
        if (Settings.Automation != null)
            Settings.Automation.IsAutoClearWhenExitingWritingMode = false;   // R4.6

        if (currentMode != 0) ImageBlackboard_MouseUp(null, null);           // board -> desktop
        if (Main_Grid.Background != Brushes.Transparent)
            BtnHideInkCanvas_Click(BtnHideInkCanvas, null);                  // writing -> cursor
    }
    finally
    {
        if (Settings.Automation != null)
            Settings.Automation.IsAutoClearWhenExitingWritingMode = previousAutoClear;
    }
}

/// <summary>Recorded mode wapas laata hai (R4.4). Record na ho to kuch nahi karta (R4.5).</summary>
private void RestoreCanvasMode(CanvasModeSnapshot snapshot)
{
    if (snapshot == null) return;                                            // R4.5

    bool previousAutoClear = Settings.Automation != null
                             && Settings.Automation.IsAutoClearWhenExitingWritingMode;
    try
    {
        if (Settings.Automation != null)
            Settings.Automation.IsAutoClearWhenExitingWritingMode = false;

        if (snapshot.WasCurrentMode != 0 && currentMode == 0)
            ImageBlackboard_MouseUp(null, null);                             // desktop -> board

        if (!snapshot.WasCursorMode && Main_Grid.Background == Brushes.Transparent)
            BtnHideInkCanvas_Click(BtnHideInkCanvas, null);                   // cursor -> writing

        if (!snapshot.WasCursorMode)
        {
            inkColor = snapshot.WasInkColorIndex;
            forceEraser = snapshot.WasForceEraser;
            drawingShapeMode = snapshot.WasDrawingShapeMode;
            ReapplyActiveInkColor();
            inkCanvas.EditingMode = snapshot.WasEditingMode;
        }
    }
    finally
    {
        if (Settings.Automation != null)
            Settings.Automation.IsAutoClearWhenExitingWritingMode = previousAutoClear;
    }
}
```

Order important hai: pehle board mode (kyunki `ImageBlackboard_MouseUp` khud `BtnSwitch_Click` aur strokes save/restore chalata hai, aur screen mode + 0 strokes par `BtnHideInkCanvas_Click` bhi trigger kar sakta hai), phir cursor/writing toggle, aur sabse last me tool/colour/shape fields — taaki koi baad wala flow unhe overwrite na kare.

### 6. Transition methods

```csharp
/// <summary>Expanded -> Collapsed. Repeat call par no-op (idempotent).</summary>
private void CollapseFloatingToolbar(bool isAnimated = true)
{
    if (isFloatingToolbarCollapsed) return;

    previousCanvasModeBeforeCollapse = CaptureCanvasMode();                   // R4.1

    SyncRestoreButtonPositionFromToolbar();                                   // R3.1
    SyncRestoreButtonScale();                                                 // R7.4
    ApplyFloatingBarOpacity();                                                // R7.5

    EnterCursorModeForCollapse();                                             // R4.2, R4.3, R4.6

    isFloatingToolbarCollapsed = true;
    ViewboxFloatingBar.IsHitTestVisible = false;                              // R5.6

    var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(
        isAnimated ? FloatingToolbarCollapseDurationMs : 0))
    {
        EasingFunction = new PowerEase { Power = 4, EasingMode = EasingMode.EaseOut },
    };
    fadeOut.Completed += (s, e) =>
    {
        if (!isFloatingToolbarCollapsed) return;   // beech me restore ho gaya
        ViewboxFloatingBar.Visibility = Visibility.Collapsed;                 // R1.3
    };
    ViewboxFloatingBar.BeginAnimation(OpacityProperty, fadeOut);

    ViewboxFloatingBarRestore.Visibility = Visibility.Visible;                // R1.4
    ViewboxFloatingBarRestore.IsHitTestVisible = true;
    ViewboxFloatingBarRestore.BeginAnimation(OpacityProperty,
        new DoubleAnimation(1, TimeSpan.FromMilliseconds(
            isAnimated ? FloatingToolbarCollapseDurationMs : 0)));
}

/// <summary>Collapsed -> Expanded. Repeat call par no-op (idempotent).</summary>
private void RestoreFloatingToolbar(bool isAnimated = true)
{
    if (!isFloatingToolbarCollapsed) return;

    isFloatingToolbarCollapsed = false;

    SyncToolbarPositionFromRestoreButton();                                   // R3.4

    ViewboxFloatingBarRestore.IsHitTestVisible = false;
    ViewboxFloatingBarRestore.Visibility = Visibility.Collapsed;              // R2.2

    ViewboxFloatingBar.Visibility = Visibility.Visible;
    ViewboxFloatingBar.IsHitTestVisible = true;
    ViewboxFloatingBar.BeginAnimation(OpacityProperty,
        new DoubleAnimation(1, TimeSpan.FromMilliseconds(
            isAnimated ? FloatingToolbarExpandDurationMs : 0))
        {
            EasingFunction = new PowerEase { Power = 4, EasingMode = EasingMode.EaseOut },
        });

    // Main controls hamesha fully unfolded (R2.3, R5.3, R5.4) — koi half-folded state nahi.
    isRestoringFloatingToolbar = true;
    try { SetBorderFloatingBarMainControlsVisibility(true, isAnimated); }
    finally { isRestoringFloatingToolbar = false; }

    RestoreCanvasMode(previousCanvasModeBeforeCollapse);                      // R4.4, R4.5
    previousCanvasModeBeforeCollapse = null;
}

private void CollapseFloatingBar_Click(object sender, RoutedEventArgs e)
{
    HideSubPanels();          // koi khula sub-panel (tools/shapes) band karo
    CollapseFloatingToolbar();                                                // R1.2, R5.2
}
```

Dhyan do: `CollapseFloatingToolbar` `IsAlwaysUnfoldFloatingBar` ko **dekhta hi nahi**. Wo setting sirf fold/unfold layer ko control karti hai, isliye explicit collapse bypass ho jata hai (R5.2). Aur `RestoreFloatingToolbar` ka `SetBorderFloatingBarMainControlsVisibility(true, ...)` call us setting ke saath conflict nahi karta kyunki wo `true` hi bhej raha hai (R5.3).

### 7. Position sync (dono directions)

```csharp
/// <summary>Toolbar position ka single writer. Collapsed hone par restore button bhi sync rehta hai.</summary>
private void SetFloatingBarPosition(double left, double top)
{
    ViewboxFloatingBar.Margin = new Thickness(left, top, -2000, -200);
    if (isFloatingToolbarCollapsed)
        ViewboxFloatingBarRestore.Margin = new Thickness(left, top, -2000, -200);
}

private void SetRestoreButtonPosition(double left, double top)
    => ViewboxFloatingBarRestore.Margin = new Thickness(left, top, -2000, -200);

private void SyncRestoreButtonPositionFromToolbar()
    => SetRestoreButtonPosition(ViewboxFloatingBar.Margin.Left, ViewboxFloatingBar.Margin.Top);

private void SyncToolbarPositionFromRestoreButton()
    => ViewboxFloatingBar.Margin = new Thickness(
           ViewboxFloatingBarRestore.Margin.Left, ViewboxFloatingBarRestore.Margin.Top,
           -2000, -200);

private void SyncRestoreButtonScale()
{
    ViewboxFloatingBarRestoreScaleTransform.ScaleX = ViewboxFloatingBarScaleTransform.ScaleX;
    ViewboxFloatingBarRestoreScaleTransform.ScaleY = ViewboxFloatingBarScaleTransform.ScaleY;
}
```

Existing code me `ViewboxFloatingBar.Margin` kaafi jagah directly assign hota hai (PPT slideshow start ka delayed `Dispatcher.Invoke`, `ImageBlackboard_MouseUp`, `SymbolIconCursor_Click`, `pointDesktop` restore). Recommendation: un assignment sites ko `SetFloatingBarPosition(left, top)` par migrate kar do, taaki collapsed state me aane wali koi bhi programmatic reposition Restore_Button par bhi lag jaye. Yeh mechanical refactor hai aur behaviour Expanded_State me bilkul same rehta hai.

`ApplyFloatingBarOpacity()` me ek line add hoti hai (R7.5):

```csharp
BorderFloatingBarMainControls.Background = brush;
if (BorderFloatingBarFoldButton != null) BorderFloatingBarFoldButton.Background = brush;
if (BorderFloatingBarRestoreButton != null) BorderFloatingBarRestoreButton.Background = brush;   // R7.5
```

### 8. Shared drag engine

Existing three handlers generalise hote hain; Emoji_Fold_Button ka behaviour identical rehta hai (R5.1).

```csharp
void SymbolIconEmoji_MouseDown(object sender, MouseButtonEventArgs e)
{
    BeginFloatingBarDrag(ViewboxFloatingBar, e);
    SymbolIconEmoji.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Emoji;
}

void RestoreFloatingBarButton_MouseDown(object sender, MouseButtonEventArgs e)
    => BeginFloatingBarDrag(ViewboxFloatingBarRestore, e);

private void BeginFloatingBarDrag(FrameworkElement target, MouseButtonEventArgs e)
{
    floatingBarDragTarget = target;
    isDragDropInEffect = true;
    pos = e.GetPosition(null);
    downPos = e.GetPosition(null);
    GridForFloatingBarDraging.Visibility = Visibility.Visible;                // R3.5
}

void SymbolIconEmoji_MouseMove(object sender, MouseEventArgs e)
{
    if (!isDragDropInEffect) return;

    FrameworkElement target = floatingBarDragTarget ?? ViewboxFloatingBar;
    double xPos = e.GetPosition(null).X - pos.X + target.Margin.Left;
    double yPos = e.GetPosition(null).Y - pos.Y + target.Margin.Top;

    if (ReferenceEquals(target, ViewboxFloatingBarRestore)) SetRestoreButtonPosition(xPos, yPos);
    else SetFloatingBarPosition(xPos, yPos);                                  // R3.2

    pos = e.GetPosition(null);
}

void SymbolIconEmoji_MouseUp(object sender, MouseButtonEventArgs e)
{
    isDragDropInEffect = false;

    FrameworkElement target = floatingBarDragTarget;
    floatingBarDragTarget = null;

    GridForFloatingBarDraging.Visibility = Visibility.Collapsed;              // R3.5
    SymbolIconEmoji.Symbol = iNKORE.UI.WPF.Modern.Controls.Symbol.Emoji2;

    // Click == press aur release exactly same point par (existing rule).
    bool isClick = e is null
                   || (downPos.X == e.GetPosition(null).X && downPos.Y == e.GetPosition(null).Y);
    if (!isClick) return;                                                     // R3.3

    if (ReferenceEquals(target, ViewboxFloatingBarRestore) || isFloatingToolbarCollapsed)
    {
        RestoreFloatingToolbar();                                             // R2.1, R5.5 (KeyHide)
        return;
    }

    SetBorderFloatingBarMainControlsVisibility(!borderFloatingBarMainControlsVisibility);  // R5.1
}
```

`KeyHide` hotkey `SymbolIconEmoji_MouseUp(sender, null)` call karta hai (`e == null` → click). Collapsed_State me `isFloatingToolbarCollapsed` branch use restore me convert kar deta hai (R5.5), warna wo Collapsed_State me phasa reh jaata.

### 9. Interception of external show requests

```csharp
void SetBorderFloatingBarMainControlsVisibility(bool isVisible, bool isAnimated = true)
{
    // Collapsed_State me koi bhi "toolbar dikhao" request full restore ban jati hai (R5.5).
    if (isFloatingToolbarCollapsed && isVisible && !isRestoringFloatingToolbar)
    {
        RestoreFloatingToolbar(isAnimated);
        return;
    }

    // Collapsed_State me "toolbar chhupao" request sirf fold flag update karti hai;
    // koi animation nahi, kyunki parent already hidden hai. Restore hamesha unfold karta hai (R5.4).
    if (isFloatingToolbarCollapsed && !isVisible)
    {
        borderFloatingBarMainControlsVisibility = false;
        return;
    }

    // ... existing body unchanged (IsAlwaysUnfoldFloatingBar override + ScaleX/Opacity animations)
}
```

Isse ye callers automatically theek ho jate hain:

| Caller | Line (approx) | Behaviour in Collapsed_State |
| --- | --- | --- |
| Startup init (`IsAlwaysUnfoldFloatingBar`) | ~1167 | N/A (startup Expanded hi hai, R6.1) |
| PPT slideshow start | ~3230 | `true` → full restore |
| `ToggleSwitchAlwaysUnfoldFloatingBar_Toggled` | ~3784 | `true` → full restore |
| `KeyHide` hotkey | ~533 | `SymbolIconEmoji_MouseUp` ka collapsed branch → restore |
| Blackboard / PPT end flows jo `SetBorderFloatingBarMainControlsVisibility(true, ...)` bhejte hain | — | `true` → full restore |

### 10. Startup initialization

`MainWindow` load path me (jahan `ApplyFloatingBarOpacity()` aur `IsAlwaysUnfoldFloatingBar` handle hote hain, ~1163-1170):

```csharp
isFloatingToolbarCollapsed = false;                                 // R6.1
previousCanvasModeBeforeCollapse = null;
ViewboxFloatingBarRestore.Visibility = Visibility.Collapsed;        // R6.2
ViewboxFloatingBarRestore.IsHitTestVisible = false;
ViewboxFloatingBar.IsHitTestVisible = true;
SyncRestoreButtonPositionFromToolbar();
SyncRestoreButtonScale();
```

Settings me koi naya property add **nahi** hoti; `Settings.cs` untouched rehti hai (R6.3).

## Data Models

```csharp
// Pure model (Helpers/FloatingToolbarCollapseModel.cs) — WPF types se independent,
// isliye property-based tests ise directly drive kar sakte hain.

internal enum ToolbarVisualState { Expanded, Collapsed }

internal struct BarPosition          // Margin ke Left/Top; Right/Bottom constants hain
{
    public double Left;
    public double Top;
    public const double Right = -2000;
    public const double Bottom = -200;
}

internal struct CanvasMode           // CanvasModeSnapshot ka pure mirror
{
    public bool IsCursorMode;
    public int BoardMode;            // 0 = desktop, 1 = blackboard
    public int EditingMode;          // InkCanvasEditingMode ka int cast
    public bool ForceEraser;
    public int InkColorIndex;
    public int DrawingShapeMode;
}

internal sealed class FloatingToolbarState
{
    public ToolbarVisualState Visual;
    public BarPosition ToolbarPosition;
    public BarPosition RestoreButtonPosition;
    public CanvasMode? PreviousCanvasMode;      // null == koi record nahi (R4.5)
    public bool MainControlsUnfolded;
    public bool IsDragInEffect;
    public bool DragTargetIsRestoreButton;
    public BarPosition DragDownPoint;
}

internal enum SideEffect
{
    EnterCursorMode, RestoreCanvasMode, ForceUnfoldMainControls,
    ShowDragOverlay, HideDragOverlay, SuppressAutoClear, ReleaseAutoClear
}
```

Pure transitions: `Collapse(state, canvasMode)`, `Restore(state)`, `BeginDrag(state, target, point)`, `MoveDrag(state, point)`, `EndDrag(state, point)`, `ExternalShowRequest(state, source)` — har ek `(newState, IReadOnlyList<SideEffect>)` return karta hai aur kabhi persistence effect emit nahi karta (R6.3).

## Error Handling

- **Settings null safety** — `Settings.Automation` / `Settings.Appearance` ke null hone par existing code defensive hai; naye helpers bhi wahi pattern follow karte hain (null check, default value).
- **Animation race** — Collapse ke 100ms fade ke beech me agar restore ho jaye (hotkey/PPT), `Completed` handler `isFloatingToolbarCollapsed` recheck karta hai aur `Visibility = Collapsed` skip kar deta hai; warna toolbar restore ke turant baad gayab ho jata.
- **Opacity animation lock** — `BeginAnimation(OpacityProperty, ...)` ke baad direct `Opacity` assignment effect nahi karta, isliye dono directions me animation hi use hoti hai (target 0 ya 1). `isAnimated: false` path 0ms duration animation bhejta hai.
- **Drag interrupt** — agar `MouseUp` overlay ke bahar miss ho jaye, `floatingBarDragTarget` stale reh sakta hai; `BeginFloatingBarDrag` har naye press par use overwrite kar deta hai, aur `SymbolIconEmoji_MouseMove` `isDragDropInEffect` false hone par kuch nahi karta.
- **Board mode collapse** — blackboard mode me click-through possible nahi hai (background cover visible hota hai), isliye collapse pehle board mode exit karta hai. Board strokes existing `SaveStrokes`/`RestoreStrokes` whiteboard machinery ke through preserve hote hain; restore par board mode wapas enter hota hai.
- **Auto-clear suppression** — `try/finally` ensure karta hai ki exception ke baad bhi `IsAutoClearWhenExitingWritingMode` original value par wapas aaye, aur `SaveSettingsToFile()` kabhi call na ho.
- **`HideSubPanels()` on collapse** — khule sub-panels (Tools, Shapes, Laser settings) collapse se pehle band ho jate hain, warna wo hidden toolbar ke saath screen par orphan reh jate.

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system — essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*

### Property 1: Collapse always yields Collapsed_State

*For any* Expanded_State (koi bhi fold state, koi bhi canvas mode, koi bhi toolbar position, aur `IsAlwaysUnfoldFloatingBar` ki koi bhi value), Collapse_Button click ke baad state Collapsed hona chahiye: toolbar hidden aur non-hit-testable, aur Restore_Button visible.

**Validates: Requirements 1.2, 1.3, 1.4, 5.2**

### Property 2: Restore always yields a fully unfolded Expanded_State

*For any* Collapsed_State (collapse se pehle main controls folded ya unfolded, `IsAlwaysUnfoldFloatingBar` on ya off), restore ke baad toolbar visible hona chahiye, Restore_Button hidden hona chahiye, aur main controls fully unfolded (target ScaleX = 1, Opacity = 1) — koi half-folded intermediate state final state nahi ban sakta.

**Validates: Requirements 2.2, 2.3, 5.3, 5.4**

### Property 3: Collapsed_State invariant

*For all* command sequences (collapse, restore, drag, fold toggle, external show request — kisi bhi order me, kitni bhi baar), har step ke baad yeh hold karna chahiye: agar state Collapsed hai to toolbar hidden aur non-hit-testable hai aur Restore_Button visible hai; agar state Expanded hai to toolbar visible aur hit-testable hai aur Restore_Button hidden hai.

**Validates: Requirements 1.5, 5.6**

### Property 4: Click-vs-drag discrimination on Restore_Button

*For any* pair of pointer-down aur pointer-up coordinates, Restore_Button ka release Expanded_State me le jayega **agar aur sirf agar** dono coordinates exactly equal hain; warna state Collapsed hi rehta hai.

**Validates: Requirements 2.1, 3.3**

### Property 5: Drag translation arithmetic aur margin invariant

*For any* starting position aur *for any* sequence of pointer deltas, drag ke baad element ki position = starting position + sum of deltas, aur har intermediate step par `Margin.Right == -2000` aur `Margin.Bottom == -200` hold karta hai.

**Validates: Requirements 3.2**

### Property 6: Position round trip through collapse → drag → restore

*For any* toolbar position aur *for any* drag path applied to the Restore_Button, collapse-then-drag-then-restore ke baad toolbar ki position Restore_Button ki last position ke exactly barabar honi chahiye (aur bina drag ke case me collapse se pehle wali position ke barabar).

**Validates: Requirements 3.1, 3.4**

### Property 7: Drag overlay lifecycle

*For any* sequence of pointer down/move/up events on either drag handle, drag overlay (`GridForFloatingBarDraging`) exactly tab visible hai jab ek drag in effect hai — yani overlay visibility aur drag-in-effect flag kabhi diverge nahi karte.

**Validates: Requirements 3.5**

### Property 8: Collapse ends in Cursor_Mode with no redundant mode commands

*For any* canvas mode (desktop ya blackboard, writing ya cursor, koi bhi tool/colour), collapse ke baad canvas Cursor_Mode me hona chahiye; aur agar canvas pehle se Cursor_Mode me tha to koi mode-change command emit nahi honi chahiye (mode unchanged).

**Validates: Requirements 4.2, 4.3**

### Property 9: Canvas mode capture/restore round trip

*For any* canvas mode, collapse-then-restore ke baad canvas mode capture se pehle wale mode ke barabar hona chahiye (board/desktop, cursor/writing, editing mode, eraser flag, colour index, shape mode — sab).

**Validates: Requirements 4.1, 4.4**

### Property 10: Collapse/Restore never persist anything

*For all* sequences of collapse, restore aur drag operations, koi settings-persistence side effect emit nahi honi chahiye aur saari `Settings` values (including `IsAutoClearWhenExitingWritingMode` jo temporarily suppress hoti hai) sequence ke baad apni original value par honi chahiye.

**Validates: Requirements 6.3, 4.6**

### Property 11: External show requests escape Collapsed_State

*For any* external "toolbar dikhao" request source (KeyHide hotkey, PPT slideshow start, PPT slideshow end, blackboard mode change, `IsAlwaysUnfoldFloatingBar` toggle) aur *for any* Collapsed_State, request ke baad state Expanded hona chahiye aur Restore_Button hidden hona chahiye — koi bhi source Collapsed_State me phansa nahi rehta.

**Validates: Requirements 5.5**

### Property 12: Emoji_Fold_Button behaviour preserved

*For any* Expanded_State aur *for any* pointer down/up coordinate pair on Emoji_Fold_Button: agar coordinates different hain to toolbar position deltas ke hisaab se move hoti hai aur fold flag unchanged rehta hai; agar coordinates same hain to fold flag toggle hota hai (`IsAlwaysUnfoldFloatingBar` on hone par unfolded par hi rehta hai) — aur kisi bhi case me state Collapsed nahi banti.

**Validates: Requirements 5.1**

### Property 13: Restore_Button visual mirroring

*For any* scale factor set on `ViewboxFloatingBarScaleTransform` aur *for any* `FloatingBarOpacity` value (including out-of-range values jo clamp hoti hain), sync ke baad Restore_Button ka scale toolbar ke scale ke barabar hona chahiye aur uske background brush ka alpha toolbar ke background brush ke alpha ke barabar hona chahiye.

**Validates: Requirements 7.4, 7.5**

## Testing Strategy

Repo me abhi koi test project nahi hai. Property-based coverage ke liye ek chhota project add hoga — `ScreenInkMaster.Tests` (xUnit + FsCheck), jo sirf `Helpers/FloatingToolbarCollapseModel.cs` (pure logic) ko reference karta hai. UI-level cheezein us project me nahi jaati.

**Property tests (FsCheck, minimum 100 iterations per property):**
- Properties 1-13 above, sab pure model ke against.
- Har test method par tag: `// Feature: toolbar-collapse-button, Property {number}: {property text}`.
- Generators: random `BarPosition` (including negative aur large values), random `CanvasMode` combinations, random command sequences (length 0-20), random pointer delta lists, random scale/opacity doubles.

**Example-based unit tests:**
- Initial state Expanded + Restore_Button hidden (R6.1, R6.2).
- Animation constants: collapse 100 ms, expand 160 ms, `PowerEase(Power = 4, EaseOut)` (R1.6, R2.4).
- `PreviousCanvasMode == null` par restore koi mode command emit nahi karta (R4.5, edge case).
- Icon symbols teen alag values hain (R2.5).

**Manual / integration checks (WPF, hand-verified checklist):**
- Collapse_Button main controls me visible hai cursor/desktop mode, writing mode aur board mode — teeno me (R1.1), kyunki wo `StackPanelFloatingBar` ka direct child hai.
- Restore_Button ki styling: 36x36, CornerRadius 5, BorderThickness 1, `FloatBarBackground` / `FloatBarBorderBrush`, icon `FloatBarForeground` (R7.1, R7.2, R7.3).
- Strokes draw karke, auto-clear-on-exit ON rakhte hue collapse → strokes intact rehte hain, aur setting value unchanged (R4.6).
- Collapsed_State me toolbar area par click underlying app tak pahunchta hai (R5.6).
- PPT slideshow start, blackboard toggle, aur `KeyHide` hotkey Collapsed_State se full toolbar wapas laate hain (R5.5 — WPF-level confirmation of Property 11).
- Emoji_Fold_Button ka drag + fold toggle pehle jaisa hi kaam karta hai (R5.1 regression — WPF-level confirmation of Property 12).
