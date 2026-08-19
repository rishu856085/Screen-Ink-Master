using Newtonsoft.Json;

namespace ScreenInkMaster
{
    public class Settings
    {
        [JsonProperty("advanced")]
        public Advanced Advanced { get; set; } = new Advanced();
        [JsonProperty("appearance")]
        public Appearance Appearance { get; set; } = new Appearance();
        [JsonProperty("automation")]
        public Automation Automation { get; set; } = new Automation();
        [JsonProperty("behavior")]
        public PowerPointSettings PowerPointSettings { get; set; } = new PowerPointSettings();
        [JsonProperty("canvas")]
        public Canvas Canvas { get; set; } = new Canvas();
        [JsonProperty("gesture")]
        public Gesture Gesture { get; set; } = new Gesture();
        [JsonProperty("inkToShape")]
        public InkToShape InkToShape { get; set; } = new InkToShape();
        [JsonProperty("shortcuts")]
        public Shortcuts Shortcuts { get; set; } = new Shortcuts();
        [JsonProperty("startup")]
        public Startup Startup { get; set; } = new Startup();
        [JsonProperty("toolbarButtons")]
        public ToolbarButtons ToolbarButtons { get; set; } = new ToolbarButtons();
    }

    /// <summary>
    /// Per-button visibility for the floating toolbar. The mode switch (pen / mouse)
    /// and the collapse button are deliberately not configurable, otherwise the user
    /// could hide the only way back out of a mode.
    /// </summary>
    public class ToolbarButtons
    {
        [JsonProperty("isShowSettings")]
        public bool IsShowSettings { get; set; } = true;
        [JsonProperty("isShowPenColors")]
        public bool IsShowPenColors { get; set; } = true;
        [JsonProperty("isShowCustomColor")]
        public bool IsShowCustomColor { get; set; } = true;
        [JsonProperty("isShowHighlighter")]
        public bool IsShowHighlighter { get; set; } = true;
        [JsonProperty("isShowThicknessSlider")]
        public bool IsShowThicknessSlider { get; set; } = true;
        [JsonProperty("isShowEraser")]
        public bool IsShowEraser { get; set; } = true;
        [JsonProperty("isShowClear")]
        public bool IsShowClear { get; set; } = true;
        [JsonProperty("isShowSelect")]
        public bool IsShowSelect { get; set; } = true;
        [JsonProperty("isShowLaserPointer")]
        public bool IsShowLaserPointer { get; set; } = true;
        [JsonProperty("isShowShapes")]
        public bool IsShowShapes { get; set; } = true;
        [JsonProperty("isShowUndoRedo")]
        public bool IsShowUndoRedo { get; set; } = true;
        [JsonProperty("isShowGestureLock")]
        public bool IsShowGestureLock { get; set; } = true;
        [JsonProperty("isShowWhiteboard")]
        public bool IsShowWhiteboard { get; set; } = true;
        [JsonProperty("isShowScreenshot")]
        public bool IsShowScreenshot { get; set; } = true;
        [JsonProperty("isShowQuickTools")]
        public bool IsShowQuickTools { get; set; } = true;
        [JsonProperty("isShowExit")]
        public bool IsShowExit { get; set; } = true;
    }

    public class Canvas
    {
        [JsonProperty("inkWidth")]
        public double InkWidth { get; set; } = 2.5;
        [JsonProperty("isShowCursor")]
        public bool IsShowCursor { get; set; } = false;
        /// <summary>
        /// Which pen artwork is used for the cursor while inking.
        /// 0 = system default, see <see cref="Helpers.PenCursorHelper"/> for the catalogue.
        /// </summary>
        [JsonProperty("penCursorStyle")]
        public int PenCursorStyle { get; set; } = 1;
        /// <summary>0 = small (32px), 1 = medium (48px), 2 = large (64px), 3 = extra large (96px)</summary>
        [JsonProperty("penCursorSize")]
        public int PenCursorSize { get; set; } = 1;
        /// <summary>Tint the pen cursor with the active ink colour.</summary>
        [JsonProperty("penCursorFollowsInkColor")]
        public bool PenCursorFollowsInkColor { get; set; } = true;
        /// <summary>
        /// Pen colour the user last selected, so the next launch starts with it.
        /// 0-5 = toolbar swatch index (black, red, green, blue, yellow, white), 6 = custom colour.
        /// </summary>
        [JsonProperty("lastInkColorIndex")]
        public int LastInkColorIndex { get; set; } = 0;

        /// <summary>Last colour picked in the custom colour picker, as "#AARRGGBB".</summary>
        [JsonProperty("lastCustomInkColor")]
        public string LastCustomInkColor { get; set; } = "#FFFF0000";

        [JsonProperty("inkStyle")]
        public int InkStyle { get; set; } = 0;
        [JsonProperty("eraserSize")]
        public int EraserSize { get; set; } = 2;
        [JsonProperty("eraserType")]
        public int EraserType { get; set; } = 0; // 0 - Toggle mode     1 - Area eraser    2 - Stroke eraser
        /// <summary>
        /// Which eraser tool the eraser button activates.
        /// 0 = Normal (the point/stroke eraser controlled by <see cref="EraserType"/>),
        /// 1 = Lasso (draw a loop; every stroke touching it is removed).
        /// </summary>
        [JsonProperty("eraserToolMode")]
        public int EraserToolMode { get; set; } = 0;
        [JsonProperty("hideStrokeWhenSelecting")]
        public bool HideStrokeWhenSelecting { get; set; } = true;

        [JsonProperty("hideStrokeWhenToolbarCollapsed")]
        public bool HideStrokeWhenToolbarCollapsed { get; set; } = true;

        [JsonProperty("usingWhiteboard")]
        public bool UsingWhiteboard { get; set; }

        [JsonProperty("hyperbolaAsymptoteOption")]
        public OptionalOperation HyperbolaAsymptoteOption { get; set; } = OptionalOperation.Ask;

        [JsonProperty("inkOpacity")]
        public double InkOpacity { get; set; } = 1.0;

        [JsonProperty("isHighlighterMode")]
        public bool IsHighlighterMode { get; set; } = false;

        [JsonProperty("whiteboardBackground")]
        public int WhiteboardBackground { get; set; } = 0; // 0=White, 1=Black, 2=Green Chalkboard, 3=Grid Paper

        /// <summary>
        /// Active premium effect pen. 0 = standard ink,
        /// see <see cref="Helpers.EffectPenType"/> (1 = Rainbow, 2 = Neon, 3 = Glow).
        /// </summary>
        [JsonProperty("effectPenType")]
        public int EffectPenType { get; set; } = 0;

        /// <summary>Strength of the outer glow for the Neon / Glow / Rainbow pens (0 - 1).</summary>
        [JsonProperty("effectPenGlow")]
        public double EffectPenGlow { get; set; } = 0.6;

        /// <summary>Favourite effect pen preset stored as "type|width|glow|opacity". Empty = unset.</summary>
        [JsonProperty("effectPenFavourite")]
        public string EffectPenFavourite { get; set; } = "";
    }

    public enum OptionalOperation
    {
        Yes,
        No,
        Ask
    }

    public class Gesture
    {
        [JsonIgnore]
        public bool IsEnableTwoFingerGesture => IsEnableTwoFingerZoom || IsEnableTwoFingerTranslate || IsEnableTwoFingerRotation;
        [JsonProperty("isDisableLockSmithByDefault")]
        public bool IsDisableLockSmithByDefault { get; set; } = true;
        [JsonProperty("isEnableTwoFingerZoom")]
        public bool IsEnableTwoFingerZoom { get; set; } = true;
        [JsonProperty("isEnableTwoFingerTranslate")]
        public bool IsEnableTwoFingerTranslate { get; set; } = true;
        [JsonProperty("isEnableTwoFingerRotation")]
        public bool IsEnableTwoFingerRotation { get; set; } = false;
        [JsonProperty("isEnableTwoFingerRotationOnSelection")]
        public bool IsEnableTwoFingerRotationOnSelection { get; set; } = false;

    }

    public class Startup
    {
        [JsonProperty("isAutoHideCanvas")]
        public bool IsAutoHideCanvas { get; set; } = true;
        [JsonProperty("isAutoEnterModeFinger")]
        public bool IsAutoEnterModeFinger { get; set; } = false;
    }

    public class Appearance
    {
        [JsonProperty("isTransparentButtonBackground")]
        public bool IsTransparentButtonBackground { get; set; } = true;
        [JsonProperty("isShowExitButton")]
        public bool IsShowExitButton { get; set; } = true;
        [JsonProperty("isShowEraserButton")]
        public bool IsShowEraserButton { get; set; } = true;
        [JsonProperty("isShowHideControlButton")]
        public bool IsShowHideControlButton { get; set; } = false;
        [JsonProperty("isShowLRSwitchButton")]
        public bool IsShowLRSwitchButton { get; set; } = false;
        [JsonProperty("isShowModeFingerToggleSwitch")]
        public bool IsShowModeFingerToggleSwitch { get; set; } = true;
        [JsonProperty("isAlwaysUnfoldFloatingBar")]
        public bool IsAlwaysUnfoldFloatingBar { get; set; } = false;
        /// <summary>
        /// How pen thickness is adjusted on the floating toolbar. When true the bar
        /// shows a compact -/+ stepper, which is roughly 70px narrower than the slider.
        /// When false the draggable slider is shown instead.
        /// </summary>
        [JsonProperty("isUseCompactThicknessButtons")]
        public bool IsUseCompactThicknessButtons { get; set; } = true;
        /// <summary>
        /// Toolbar background opacity, 0.1 - 1.0. Default matches the theme's
        /// translucent look (#9F alpha ~ 62%). 1.0 gives a fully solid bar.
        /// </summary>
        [JsonProperty("floatingBarOpacity")]
        public double FloatingBarOpacity { get; set; } = 0.62;
        [JsonProperty("theme")]
        public int Theme { get; set; } = 0;
    }

    public class PowerPointSettings
    {
        [JsonProperty("isShowPPTNavigation")]
        public bool IsShowPPTNavigation { get; set; } = true;
        [JsonProperty("powerPointSupport")]
        public bool PowerPointSupport { get; set; } = true;
        [JsonProperty("isShowCanvasAtNewSlideShow")]
        public bool IsShowCanvasAtNewSlideShow { get; set; } = true;
        [JsonProperty("isNoClearStrokeOnSelectWhenInPowerPoint")]
        public bool IsNoClearStrokeOnSelectWhenInPowerPoint { get; set; } = true;
        [JsonProperty("isShowStrokeOnSelectInPowerPoint")]
        public bool IsShowStrokeOnSelectInPowerPoint { get; set; } = false;
        [JsonProperty("isAutoSaveStrokesInPowerPoint")]
        public bool IsAutoSaveStrokesInPowerPoint { get; set; } = true;
        [JsonProperty("isAutoSaveScreenShotInPowerPoint")]
        public bool IsAutoSaveScreenShotInPowerPoint { get; set; } = false;
        [JsonProperty("isNotifyPreviousPage")]
        public bool IsNotifyPreviousPage { get; set; } = false;
        [JsonProperty("isNotifyHiddenPage")]
        public bool IsNotifyHiddenPage { get; set; } = true;
        [JsonProperty("isEnableTwoFingerGestureInPresentationMode")]
        public bool IsEnableTwoFingerGestureInPresentationMode { get; set; } = false;
        [JsonProperty("isEnableFingerGestureSlideShowControl")]
        public bool IsEnableFingerGestureSlideShowControl { get; set; } = true;
        [JsonProperty("isSupportWPS")]
        public bool IsSupportWPS { get; set; } = true;
    }

    public class Automation
    {
        [JsonProperty("isAutoKillPptService")]
        public bool IsAutoKillPptService { get; set; } = false;

        [JsonProperty("isAutoKillEasiNote")]
        public bool IsAutoKillEasiNote { get; set; } = false;

        [JsonProperty("isSaveScreenshotsInDateFolders")]
        public bool IsSaveScreenshotsInDateFolders { get; set; } = false;

        [JsonProperty("isAutoSaveStrokesAtScreenshot")]
        public bool IsAutoSaveStrokesAtScreenshot { get; set; } = false;

        [JsonProperty("isAutoSaveStrokesAtClear")]
        public bool IsAutoSaveStrokesAtClear { get; set; } = false;

        [JsonProperty("isAutoClearWhenExitingWritingMode")]
        public bool IsAutoClearWhenExitingWritingMode { get; set; } = false;

        [JsonProperty("minimumAutomationStrokeNumber")]
        public int MinimumAutomationStrokeNumber { get; set; } = 0;

    }

    public class Advanced
    {
        [JsonProperty("isSpecialScreen")]
        public bool IsSpecialScreen { get; set; } = false;
        [JsonProperty("isQuadIR")]
        public bool IsQuadIR { get; set; } = false;
        [JsonProperty("touchMultiplier")]
        public double TouchMultiplier { get; set; } = 0.25;
        [JsonProperty("eraserBindTouchMultiplier")]
        public bool EraserBindTouchMultiplier { get; set; } = false;
        [JsonProperty("isLogEnabled")]
        public bool IsLogEnabled { get; set; } = true;
    }

    public class InkToShape
    {
        [JsonProperty("isInkToShapeEnabled")]
        public bool IsInkToShapeEnabled { get; set; } = true;

        /// <summary>Straighten a long, nearly straight freehand stroke into a clean line.</summary>
        [JsonProperty("isLineStraightenEnabled")]
        public bool IsLineStraightenEnabled { get; set; } = true;

        /// <summary>Keep a recognized shape selected so it can be moved or resized right away.</summary>
        [JsonProperty("isAutoSelectRecognizedShape")]
        public bool IsAutoSelectRecognizedShape { get; set; } = true;

        /// <summary>Straighten a recognized shape to 0 degrees instead of keeping the drawn tilt.</summary>
        [JsonProperty("isUprightRecognizedShape")]
        public bool IsUprightRecognizedShape { get; set; } = true;
    }
}
