# Requirements Document

## Introduction

Ink Canvas ka floating toolbar (`ViewboxFloatingBar`) screen par kaafi jagah leta hai. Jab user ko koi dusra kaam karna hota hai (dusri app use karni ho, screen ka content dekhna ho), tab yeh bada toolbar rukawat banta hai.

Yeh feature toolbar me ek naya dedicated Collapse_Button add karta hai. Collapse_Button dabane par pura toolbar hat jata hai aur uski jagah ek chhota Restore_Button dikhta hai. Restore_Button dabane par pura toolbar wapas aa jata hai — usi position par jahan Restore_Button ko drag karke chhoda gaya tha.

Collapse karne par canvas Cursor_Mode me switch ho jata hai, taaki user turant dusri apps ke saath interact kar sake. Restore karne par pehle wala mode wapas aa jata hai.

Existing Emoji_Fold_Button (`BorderFloatingBarFoldButton`) apne current drag + fold behaviour ke saath waise hi rahega — yeh feature usme koi change nahi karta.

Collapsed_State session-only hai: settings file me save nahi hota, aur app hamesha full toolbar ke saath start hota hai.

## Glossary

- **Floating_Toolbar**: `ViewboxFloatingBar` element, jo Emoji_Fold_Button aur Toolbar_Main_Controls ko host karta hai.
- **Toolbar_Main_Controls**: `BorderFloatingBarMainControls` border aur uske andar ke saare tool icons (pen, colors, cursor, settings, PPT controls, exit).
- **Emoji_Fold_Button**: existing `BorderFloatingBarFoldButton` (36x36, `SymbolIconEmoji`), jo drag handle hai aur click par Toolbar_Main_Controls ko fold/unfold karta hai.
- **Collapse_Button**: is feature me add hone wala naya button, jo Floating_Toolbar ke andar rahega aur Collapsed_State enter karata hai.
- **Restore_Button**: is feature me add hone wala naya chhota floating button, jo sirf Collapsed_State me visible rehta hai aur Expanded_State wapas laata hai.
- **Expanded_State**: wo state jisme Floating_Toolbar visible hai (Emoji_Fold_Button + Toolbar_Main_Controls) aur Restore_Button hidden hai.
- **Collapsed_State**: wo state jisme Floating_Toolbar hidden hai aur sirf Restore_Button visible hai.
- **Cursor_Mode**: wo canvas state jisme ink canvas input accept nahi karta aur mouse/touch input neeche wali apps tak pahunchta hai (`SymbolIconCursor_Click` / `BtnHideInkCanvas_Click` ke through set hone wala click-through mode).
- **Previous_Canvas_Mode**: Collapse_Button dabane se turant pehle ka canvas mode (drawing mode, selected pen/eraser tool, aur blackboard/desktop mode).
- **Toolbar_Position**: `ViewboxFloatingBar.Margin` ki Left aur Top values, jo toolbar ki on-screen position define karti hain.
- **Keep_Toolbar_Unfolded**: existing `Settings.Appearance.IsAlwaysUnfoldFloatingBar` setting, jo Toolbar_Main_Controls ko fold hone se rokti hai.
- **ScreenInkMaster_App**: pura Ink Canvas application.

## Requirements

### Requirement 1: Toolbar ko collapse karna

**User Story:** As an Ink Canvas user, I want ek dedicated collapse button, so that main ek click me pure bade toolbar ko hata kar dusra kaam kar sakoon.

#### Acceptance Criteria

1. WHILE ScreenInkMaster_App Expanded_State me hai, THE Floating_Toolbar SHALL Collapse_Button ko Toolbar_Main_Controls ke andar visible rakhna.
2. WHEN a user Collapse_Button par click karta hai, THE ScreenInkMaster_App SHALL Collapsed_State enter karna.
3. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE Floating_Toolbar SHALL apni visibility `Collapsed` par set karna.
4. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE ScreenInkMaster_App SHALL Restore_Button ko visible karna.
5. WHILE ScreenInkMaster_App Collapsed_State me hai, THE ScreenInkMaster_App SHALL Restore_Button ke alawa Floating_Toolbar ka koi bhi control display nahi karna (Emoji_Fold_Button aur Toolbar_Main_Controls dono hidden rahenge).
6. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE ScreenInkMaster_App SHALL Collapse transition ko 100 milliseconds ke andar complete karna.

### Requirement 2: Toolbar ko restore karna

**User Story:** As an Ink Canvas user, I want chhote restore button par click karke pura toolbar wapas laana, so that main dobara drawing tools use kar sakoon.

#### Acceptance Criteria

1. WHEN a user Restore_Button par click karta hai without pointer ko move kiye, THE ScreenInkMaster_App SHALL Expanded_State enter karna.
2. WHEN ScreenInkMaster_App Expanded_State enter karta hai, THE ScreenInkMaster_App SHALL Restore_Button ki visibility `Collapsed` par set karna.
3. WHEN ScreenInkMaster_App Expanded_State enter karta hai, THE Floating_Toolbar SHALL Emoji_Fold_Button aur Toolbar_Main_Controls dono ko fully visible karna, with Toolbar_Main_Controls ki `ScaleTransform.ScaleX` value 1 aur `Opacity` value 1.
4. WHEN ScreenInkMaster_App Expanded_State enter karta hai, THE ScreenInkMaster_App SHALL Expand transition ko 160 milliseconds ke andar complete karna.
5. THE Restore_Button SHALL Collapse_Button aur Emoji_Fold_Button se visually distinct icon dikhana, taaki user restore action ko pehchaan sake.

### Requirement 3: Restore_Button ki position aur drag

**User Story:** As an Ink Canvas user, I want chhote restore button ko screen par kahin bhi drag karna, so that toolbar wapas aane par wo mere pasand ki jagah par khule.

#### Acceptance Criteria

1. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE ScreenInkMaster_App SHALL Restore_Button ko us Toolbar_Position par display karna jo collapse se pehle Floating_Toolbar ki thi.
2. WHEN a user Restore_Button ko press karke pointer move karta hai, THE ScreenInkMaster_App SHALL Restore_Button ki position ko pointer ke movement ke saath update karna, using the same `Margin`-based drag mechanism as Emoji_Fold_Button (Left aur Top values update, Right value -2000 aur Bottom value -200 fixed).
3. WHEN a drag operation ke baad user Restore_Button release karta hai, THE ScreenInkMaster_App SHALL Collapsed_State me hi rehna aur Expanded_State me switch nahi karna.
4. WHEN a user drag ke baad Restore_Button par click karta hai, THE Floating_Toolbar SHALL Restore_Button ki last dragged Toolbar_Position par appear hona.
5. WHILE a user Restore_Button ko drag kar raha hai, THE ScreenInkMaster_App SHALL drag capture overlay (`GridForFloatingBarDraging`) ko visible rakhna, aur release par usse `Collapsed` karna.

### Requirement 4: Canvas mode switching

**User Story:** As an Ink Canvas user, I want collapse karte hi canvas click-through ho jaye, so that mujhe alag se cursor button dabane ki zarurat na pade.

#### Acceptance Criteria

1. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE ScreenInkMaster_App SHALL Previous_Canvas_Mode ko memory me record karna.
2. WHEN ScreenInkMaster_App Collapsed_State enter karta hai AND canvas already Cursor_Mode me nahi hai, THE ScreenInkMaster_App SHALL canvas ko Cursor_Mode me switch karna, taaki pointer input neeche wali applications ko mile.
3. WHEN ScreenInkMaster_App Collapsed_State enter karta hai AND canvas already Cursor_Mode me hai, THE ScreenInkMaster_App SHALL canvas mode ko unchanged rakhna.
4. WHEN ScreenInkMaster_App Expanded_State enter karta hai, THE ScreenInkMaster_App SHALL recorded Previous_Canvas_Mode ko restore karna.
5. IF Previous_Canvas_Mode record available nahi hai jab Expanded_State enter hota hai, THEN THE ScreenInkMaster_App SHALL canvas ko Cursor_Mode me hi rakhna aur koi mode change nahi karna.
6. WHEN ScreenInkMaster_App Collapsed_State enter karta hai, THE ScreenInkMaster_App SHALL user ke banaye hue strokes ko canvas se delete nahi karna (strokes preserve rahenge).

### Requirement 5: Existing fold behaviour ke saath coexistence

**User Story:** As an Ink Canvas user, I want existing emoji fold button aur "Keep Toolbar Unfolded" setting ka behaviour waise hi rahe, so that mere purane workflows na toote.

#### Acceptance Criteria

1. THE Emoji_Fold_Button SHALL apna existing behaviour retain karna: press-and-move par Floating_Toolbar drag, aur press-without-move par Toolbar_Main_Controls ka fold/unfold toggle.
2. WHERE Keep_Toolbar_Unfolded setting enabled hai, WHEN a user Collapse_Button par click karta hai, THE ScreenInkMaster_App SHALL Collapsed_State enter karna (yeh setting Collapse_Button ko block nahi karegi).
3. WHERE Keep_Toolbar_Unfolded setting enabled hai, WHEN ScreenInkMaster_App Expanded_State enter karta hai, THE Floating_Toolbar SHALL Toolbar_Main_Controls ko fully unfolded dikhana.
4. WHEN ScreenInkMaster_App Expanded_State enter karta hai from Collapsed_State jisme collapse se pehle Toolbar_Main_Controls folded thi, THE Floating_Toolbar SHALL Toolbar_Main_Controls ko fully unfolded dikhana, taaki koi half-folded state visible na ho.
5. WHILE ScreenInkMaster_App Collapsed_State me hai, IF ScreenInkMaster_App ka koi dusra flow (hotkey, PPT slideshow start/end, ya blackboard mode change) Toolbar_Main_Controls dikhane ki request karta hai, THEN THE ScreenInkMaster_App SHALL Expanded_State enter karna aur Restore_Button ko hide karna.
6. WHILE ScreenInkMaster_App Collapsed_State me hai, THE ScreenInkMaster_App SHALL Floating_Toolbar ke child controls par pointer input accept nahi karna (Floating_Toolbar hit-test se bahar rahega).

### Requirement 6: State persistence aur startup

**User Story:** As an Ink Canvas user, I want app hamesha full toolbar ke saath start ho, so that naye session me mujhe toolbar dhoondhna na pade.

#### Acceptance Criteria

1. WHEN ScreenInkMaster_App start hota hai, THE ScreenInkMaster_App SHALL Expanded_State me initialize hona.
2. WHEN ScreenInkMaster_App start hota hai, THE ScreenInkMaster_App SHALL Restore_Button ki visibility `Collapsed` par set karna.
3. WHEN a user Collapse_Button ya Restore_Button par click karta hai, THE ScreenInkMaster_App SHALL settings file me koi value write nahi karna (Collapsed_State session-only hai).

### Requirement 7: Visual consistency

**User Story:** As an Ink Canvas user, I want naye buttons baaki toolbar jaise dikhein, so that UI consistent lage.

#### Acceptance Criteria

1. THE Collapse_Button SHALL apna icon `FloatBarForeground` resource se color lena, existing toolbar icons ki tarah.
2. THE Restore_Button SHALL `FloatBarBackground` background, `FloatBarBorderBrush` border brush, 1 device-independent pixel border thickness, aur 5 device-independent pixel corner radius use karna, Emoji_Fold_Button ki tarah.
3. THE Restore_Button SHALL 36 x 36 device-independent pixels ka size rakhna, Emoji_Fold_Button ke size ke barabar.
4. THE Restore_Button SHALL `ViewboxFloatingBarScaleTransform` jaisa hi scale factor apply karna, taaki toolbar scaling setting Restore_Button par bhi lagu ho.
5. THE Restore_Button SHALL `Settings.Appearance.FloatingBarOpacity` value ko apni opacity ke liye use karna, Floating_Toolbar ki tarah.
