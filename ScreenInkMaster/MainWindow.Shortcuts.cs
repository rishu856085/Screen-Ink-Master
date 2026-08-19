// =====================================================================================
//  Configurable keyboard shortcuts.
//
//  Everything the feature needs lives here:
//    * Shortcuts            - the settings section persisted into Settings.json
//    * ShortcutDefinition   - one rebindable action
//    * ShortcutCommand      - ICommand adapter for KeyBinding
//    * ShortcutGesture      - gesture string <-> key/modifier <-> display label
//    * MainWindow (partial) - the action list, InputBinding rebuilding, the system-wide
//                             hotkey registration, and the Settings UI, which is built in
//                             code and injected into the settings page.
//
//  The only glue outside this file is:
//    1. Settings.cs               -> the "shortcuts" property on the Settings model
//    2. MainWindow.LoadSettings() -> calls InitializeShortcuts()
//    3. Main_Grid_PreviewKeyDown  -> bails out while IsCapturingShortcut is true
// =====================================================================================

using ScreenInkMaster.Helpers;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ModernControls = iNKORE.UI.WPF.Modern.Controls;

namespace ScreenInkMaster
{
    #region Settings model

    /// <summary>The "shortcuts" section of Settings.json.</summary>
    public class Shortcuts
    {
        [JsonProperty("isEnabled")]
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Registers the mode-switch shortcuts as system-wide hotkeys, so they still work
        /// while the annotation layer is passing clicks through to the desktop.
        /// </summary>
        [JsonProperty("areModeShortcutsGlobal")]
        public bool AreModeShortcutsGlobal { get; set; } = true;

        /// <summary>
        /// Action id -> gesture string, e.g. "Alt+W" or "Ctrl+Shift+Z".
        /// Only customised entries are stored; a missing id falls back to its built-in
        /// default and an empty value means the user unassigned that shortcut.
        /// </summary>
        [JsonProperty("bindings")]
        public Dictionary<string, string> Bindings { get; set; } = new Dictionary<string, string>();
    }

    #endregion Settings model

    #region Definition, command and gesture parsing

    /// <summary>One user-rebindable command listed under Settings -> Keyboard Shortcuts.</summary>
    internal class ShortcutDefinition
    {
        public ShortcutDefinition(string id, string category, string displayName, string defaultGesture,
            Action execute, bool isGlobalCapable = false)
        {
            Id = id;
            Category = category;
            DisplayName = displayName;
            DefaultGesture = defaultGesture ?? string.Empty;
            Execute = execute;
            IsGlobalCapable = isGlobalCapable;
        }

        /// <summary>Stable key used inside Settings.json. Never localise or rename this.</summary>
        public string Id { get; }
        public string Category { get; }
        public string DisplayName { get; }
        public string DefaultGesture { get; }
        public Action Execute { get; }

        /// <summary>
        /// Whether this action may be registered as a system-wide hotkey. Only worth it for
        /// actions the user needs while another app has focus - a global hotkey is taken away
        /// from every other application, so the set is kept deliberately small.
        /// </summary>
        public bool IsGlobalCapable { get; }
    }

    /// <summary>
    /// Thin ICommand wrapper so a shortcut definition can be attached to a KeyBinding.
    /// A failing action must never take the whole window down, so it is logged instead.
    /// </summary>
    internal class ShortcutCommand : ICommand
    {
        private readonly ShortcutDefinition _definition;

        public ShortcutCommand(ShortcutDefinition definition)
        {
            _definition = definition;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter) => true;

        public void Execute(object parameter)
        {
            try
            {
                _definition.Execute?.Invoke();
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("Shortcut '" + _definition.Id + "' failed | " + ex.Message,
                    LogHelper.LogType.Error);
            }
        }
    }

    /// <summary>
    /// Converts between the stored gesture string ("Alt+OemPlus"), the WPF
    /// modifier/key pair, and the label shown to the user ("Alt + +").
    /// KeyGesture is deliberately avoided because it rejects unmodified keys.
    /// </summary>
    internal static class ShortcutGesture
    {
        private static readonly KeyConverter Converter = new KeyConverter();

        // Only canonical Key members here - the enum has aliases (Oem5/OemPipe,
        // Prior/PageUp, Return/Enter ...) which would collide in a dictionary.
        private static readonly Dictionary<Key, string> DisplayNames = new Dictionary<Key, string>
        {
            { Key.D0, "0" }, { Key.D1, "1" }, { Key.D2, "2" }, { Key.D3, "3" }, { Key.D4, "4" },
            { Key.D5, "5" }, { Key.D6, "6" }, { Key.D7, "7" }, { Key.D8, "8" }, { Key.D9, "9" },
            { Key.NumPad0, "Num 0" }, { Key.NumPad1, "Num 1" }, { Key.NumPad2, "Num 2" },
            { Key.NumPad3, "Num 3" }, { Key.NumPad4, "Num 4" }, { Key.NumPad5, "Num 5" },
            { Key.NumPad6, "Num 6" }, { Key.NumPad7, "Num 7" }, { Key.NumPad8, "Num 8" },
            { Key.NumPad9, "Num 9" },
            { Key.Add, "Num +" }, { Key.Subtract, "Num -" }, { Key.Multiply, "Num *" },
            { Key.Divide, "Num /" }, { Key.Decimal, "Num ." },
            { Key.OemPlus, "+" }, { Key.OemMinus, "-" }, { Key.OemComma, "," }, { Key.OemPeriod, "." },
            { Key.OemQuestion, "/" }, { Key.OemTilde, "`" }, { Key.OemSemicolon, ";" },
            { Key.OemQuotes, "'" }, { Key.OemOpenBrackets, "[" }, { Key.OemCloseBrackets, "]" },
            { Key.OemPipe, "\\" }, { Key.OemBackslash, "\\" },
            { Key.Escape, "Esc" }, { Key.Return, "Enter" }, { Key.Back, "Backspace" },
            { Key.Capital, "CapsLock" }, { Key.Snapshot, "PrintScreen" },
            { Key.Prior, "PageUp" }, { Key.Next, "PageDown" }, { Key.Space, "Space" },
        };

        /// <summary>Reads a stored gesture string. Returns false for empty or unparsable input.</summary>
        public static bool TryParse(string gesture, out ModifierKeys modifiers, out Key key)
        {
            modifiers = ModifierKeys.None;
            key = Key.None;
            if (string.IsNullOrWhiteSpace(gesture)) return false;

            foreach (string rawToken in gesture.Split('+'))
            {
                string token = rawToken.Trim();
                if (token.Length == 0) continue;

                switch (token.ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModifierKeys.Control;
                        continue;
                    case "alt":
                        modifiers |= ModifierKeys.Alt;
                        continue;
                    case "shift":
                        modifiers |= ModifierKeys.Shift;
                        continue;
                    case "win":
                    case "windows":
                        modifiers |= ModifierKeys.Windows;
                        continue;
                }

                if (key != Key.None) return false; // two non-modifier keys is not a valid gesture

                try
                {
                    if (!(Converter.ConvertFromInvariantString(token) is Key parsed)) return false;
                    key = parsed;
                }
                catch
                {
                    return false;
                }
            }

            return key != Key.None;
        }

        /// <summary>Canonical form written to Settings.json.</summary>
        public static string ToStorageString(ModifierKeys modifiers, Key key)
        {
            if (key == Key.None) return string.Empty;

            var builder = new StringBuilder();
            if ((modifiers & ModifierKeys.Control) != 0) builder.Append("Ctrl+");
            if ((modifiers & ModifierKeys.Alt) != 0) builder.Append("Alt+");
            if ((modifiers & ModifierKeys.Shift) != 0) builder.Append("Shift+");
            if ((modifiers & ModifierKeys.Windows) != 0) builder.Append("Win+");
            builder.Append(key.ToString());
            return builder.ToString();
        }

        public static string ToDisplayString(ModifierKeys modifiers, Key key)
        {
            var parts = new List<string>();
            if ((modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
            if ((modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
            if ((modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
            if ((modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");
            if (key != Key.None) parts.Add(KeyToDisplayString(key));
            return string.Join(" + ", parts);
        }

        public static string ToDisplayString(string gesture)
        {
            if (string.IsNullOrWhiteSpace(gesture)) return string.Empty;
            return TryParse(gesture, out var modifiers, out var key)
                ? ToDisplayString(modifiers, key)
                : gesture;
        }

        public static string KeyToDisplayString(Key key)
        {
            return DisplayNames.TryGetValue(key, out string name) ? name : key.ToString();
        }

        public static bool IsModifierKey(Key key)
        {
            switch (key)
            {
                case Key.LeftCtrl:
                case Key.RightCtrl:
                case Key.LeftAlt:
                case Key.RightAlt:
                case Key.LeftShift:
                case Key.RightShift:
                case Key.LWin:
                case Key.RWin:
                case Key.System:
                case Key.None:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// A bare letter or digit would swallow typing in every text box, so an
        /// unmodified gesture is only accepted for the function keys.
        /// </summary>
        public static bool IsAllowedWithoutModifier(Key key)
        {
            return key >= Key.F1 && key <= Key.F24;
        }
    }

    #endregion Definition, command and gesture parsing
}

namespace ScreenInkMaster
{
    public partial class MainWindow
    {
        #region Fields

        private const string ShortcutUnassignedText = "Not set";
        private const string ShortcutCaptureHintText = "Press keys...";

        private List<ShortcutDefinition> _shortcutDefinitions;
        private readonly Dictionary<string, TextBox> _shortcutInputs = new Dictionary<string, TextBox>();
        private string _capturingShortcutId;
        private bool _isShortcutUiReady;

        // Settings UI, created in code by EnsureShortcutSettingsSection().
        private bool _isShortcutSectionBuilt;
        private StackPanel _shortcutsListPanel;
        private ModernControls.ToggleSwitch _toggleEnableShortcuts;
        private ModernControls.ToggleSwitch _toggleGlobalShortcuts;

        /// <summary>True while a shortcut box has focus, so other key handlers stay out of the way.</summary>
        internal bool IsCapturingShortcut => _capturingShortcutId != null;

        #endregion Fields

        #region Setup

        /// <summary>
        /// Single entry point, called from LoadSettings(). Safe to call more than once -
        /// LoadSettings runs again after "reset to default settings".
        /// </summary>
        private void InitializeShortcuts()
        {
            if (Settings.Shortcuts == null) Settings.Shortcuts = new Shortcuts();
            if (Settings.Shortcuts.Bindings == null) Settings.Shortcuts.Bindings = new Dictionary<string, string>();
            if (_shortcutDefinitions == null) _shortcutDefinitions = BuildShortcutDefinitions();

            EnsureShortcutSettingsSection();

            _isShortcutUiReady = false;
            if (_toggleEnableShortcuts != null) _toggleEnableShortcuts.IsOn = Settings.Shortcuts.IsEnabled;
            if (_toggleGlobalShortcuts != null) _toggleGlobalShortcuts.IsOn = Settings.Shortcuts.AreModeShortcutsGlobal;
            RefreshShortcutInputs();
            _isShortcutUiReady = true;

            ApplyShortcutBindings();
        }

        private List<ShortcutDefinition> BuildShortcutDefinitions()
        {
            const string modes = "Modes";
            const string tools = "Tools";
            const string canvas = "Canvas";
            const string colours = "Pen colours";
            const string board = "Whiteboard pages";
            const string powerPoint = "PowerPoint";
            const string app = "Application";

            return new List<ShortcutDefinition>
            {
                // Only these two are global-capable. In desktop mode clicks pass through, so
                // another app owns the keyboard focus and a plain InputBinding can never fire -
                // without a system-wide hotkey there is no way back to drawing. The set is kept
                // to two Ctrl+Alt combos because a global hotkey is taken away from every other
                // application, and plain Alt+letter combos are widely used (Alt+D = address bar).
                new ShortcutDefinition("mode.toggleInk", modes, "Drawing <-> Desktop (use mouse)", "Ctrl+Alt+D",
                    ToggleDesktopPassThroughMode, true),
                new ShortcutDefinition("mode.pen", modes, "Go back to drawing", "Ctrl+Alt+W",
                    () => SetDesktopPassThroughMode(false), true),

                // Window-scoped: these are only ever used while the overlay already has focus
                // (drawing mode, or the opaque whiteboard), so they need no global registration.
                new ShortcutDefinition("mode.cursor", modes, "Go to desktop (use mouse)", "Alt+S",
                    () => SetDesktopPassThroughMode(true)),
                new ShortcutDefinition("mode.board", modes, "Switch whiteboard / screen", "Alt+W",
                    () => ImageBlackboard_MouseUp(null, null)),

                // Tools
                new ShortcutDefinition("tool.eraser", tools, "Eraser", "Alt+E",
                    () => KeyChangeToEraser(null, null)),
                new ShortcutDefinition("tool.normalEraser", tools, "Normal eraser", "Alt+Q",
                    () => SelectEraserToolModeFromShortcut(EraserToolModeNormal)),
                new ShortcutDefinition("tool.lassoEraser", tools, "Lasso eraser", "Alt+R",
                    () => SelectEraserToolModeFromShortcut(EraserToolModeLasso)),
                new ShortcutDefinition("tool.select", tools, "Select strokes", "Alt+A",
                    () => BtnSelect_Click(BtnSelect, null)),
                new ShortcutDefinition("tool.line", tools, "Draw straight line", "Alt+L",
                    () => KeyDrawLine(null, null)),
                new ShortcutDefinition("tool.arrow", tools, "Draw arrow", "Alt+G",
                    () => { SetColorByIndex(); BtnDrawArrow_Click(lastMouseDownSender, null); }),
                new ShortcutDefinition("tool.fingerDrag", tools, "Toggle single-finger drag", "Alt+F",
                    () => BtnFingerDragMode_Click(BtnFingerDragMode, null)),

                // Canvas
                new ShortcutDefinition("canvas.undo", canvas, "Undo", "Ctrl+Z",
                    () => BtnUndo_Click(BtnUndo, null)),
                new ShortcutDefinition("canvas.redo", canvas, "Redo", "Ctrl+Y",
                    () => BtnRedo_Click(BtnRedo, null)),
                new ShortcutDefinition("canvas.clear", canvas, "Clear all ink", "Alt+X",
                    () => BtnClear_Click(BtnClear, null)),
                new ShortcutDefinition("canvas.widthIncrease", canvas, "Thicker pen", "Alt+OemPlus",
                    () => BtnPenWidthIncrease_Click(null, null)),
                new ShortcutDefinition("canvas.widthDecrease", canvas, "Thinner pen", "Alt+OemMinus",
                    () => BtnPenWidthDecrease_Click(null, null)),

                // Pen colours
                new ShortcutDefinition("color.black", colours, "Black", "Alt+D1",
                    () => BtnColorBlack_Click(BtnColorBlack, null)),
                new ShortcutDefinition("color.red", colours, "Red", "Alt+D2",
                    () => BtnColorRed_Click(BtnColorRed, null)),
                new ShortcutDefinition("color.green", colours, "Green", "Alt+D3",
                    () => BtnColorGreen_Click(BtnColorGreen, null)),
                new ShortcutDefinition("color.blue", colours, "Blue", "Alt+D4",
                    () => BtnColorBlue_Click(BtnColorBlue, null)),
                new ShortcutDefinition("color.yellow", colours, "Yellow", "Alt+D5",
                    () => BtnColorYellow_Click(BtnColorYellow, null)),
                new ShortcutDefinition("color.white", colours, "White", "Alt+D6",
                    () => BorderPenColorWhite_MouseUp(null, null)),

                // Whiteboard pages (board mode only)
                new ShortcutDefinition("board.previousPage", board, "Previous page", "Alt+Left",
                    () => { if (currentMode != 0) BtnWhiteBoardSwitchPrevious_Click(null, null); }),
                new ShortcutDefinition("board.nextPage", board, "Next page", "Alt+Right",
                    () => { if (currentMode != 0) BtnWhiteBoardSwitchNext_Click(null, null); }),
                new ShortcutDefinition("board.addPage", board, "Add page", "Alt+N",
                    () => { if (currentMode != 0) BtnWhiteBoardAdd_Click(null, null); }),

                // PowerPoint
                new ShortcutDefinition("ppt.previousSlide", powerPoint, "Previous slide", "Alt+Up",
                    () => BtnPPTSlidesUp_Click(BtnPPTSlidesUp, null)),
                new ShortcutDefinition("ppt.nextSlide", powerPoint, "Next slide", "Alt+Down",
                    () => BtnPPTSlidesDown_Click(BtnPPTSlidesDown, null)),
                new ShortcutDefinition("ppt.endShow", powerPoint, "End slideshow", "Shift+Escape",
                    () => BtnPPTSlideShowEnd_Click(BtnPPTSlideShowEnd, null)),

                // Application
                new ShortcutDefinition("app.screenshot", app, "Screenshot", "Alt+C",
                    () => BtnScreenshot_Click(BtnScreenshot, null)),
                new ShortcutDefinition("app.saveInk", app, "Save ink to file", "Ctrl+S",
                    () => SaveInkCanvasStrokes()),
                new ShortcutDefinition("app.toggleToolbar", app, "Hide / show floating toolbar", "Alt+V",
                    () => SymbolIconEmoji_MouseUp(null, null)),
                new ShortcutDefinition("app.settings", app, "Open / close settings", "Alt+O",
                    () => BtnSettings_Click(BtnSettings, null)),
                new ShortcutDefinition("app.exit", app, "Exit Screen Ink Master", "Ctrl+Shift+Q",
                    ConfirmAndExitFromShortcut),
            };
        }

        #endregion Setup

        #region Mode actions

        /// <summary>
        /// True when the overlay is letting clicks through to the desktop. A fully transparent
        /// Main_Grid is what actually makes the layered window click-through, so it is the only
        /// reliable indicator - inkCanvas.Visibility depends on the "hide strokes" setting.
        /// </summary>
        private bool IsInDesktopPassThroughMode => Main_Grid.Background == Brushes.Transparent;

        /// <summary>Drawing mode &lt;-&gt; desktop mode, where the mouse and app clicks work normally.</summary>
        private void ToggleDesktopPassThroughMode()
        {
            SetDesktopPassThroughMode(!IsInDesktopPassThroughMode);
        }

        private void SetDesktopPassThroughMode(bool passThrough)
        {
            if (IsInDesktopPassThroughMode == passThrough) return;

            BtnHideInkCanvas_Click(BtnHideInkCanvas, null);

            // The overlay looks almost identical in both modes, so say which one is active.
            ShowNotification(passThrough
                ? "Desktop mode - clicks go to your apps"
                : "Drawing mode - you can write again");
        }

        /// <summary>
        /// Switches the eraser tool from a shortcut and activates it. Mirrors what the
        /// toolbar picker does, so the two entry points cannot drift apart.
        /// </summary>
        private void SelectEraserToolModeFromShortcut(int toolMode)
        {
            if (Settings.Canvas == null) return;

            Settings.Canvas.EraserToolMode = toolMode;
            SaveSettingsToFile();
            SyncEraserModeUi();
            if (BorderEraserSettings != null) BorderEraserSettings.Visibility = Visibility.Collapsed;

            if (toolMode == EraserToolModeLasso)
            {
                ActivateLassoEraser();
                ShowNotification("Lasso eraser - circle the ink to erase it");
            }
            else
            {
                DeactivateLassoEraser();
                ApplyInvertedStylusEraserMode();
                BtnErase_Click(BtnErase, null);
                ShowNotification("Normal eraser");
            }
        }

        private void ConfirmAndExitFromShortcut()
        {
            string message = inkCanvas.Strokes.Count > 0
                ? $"Exit Screen Ink Master?\n\n{inkCanvas.Strokes.Count} unsaved stroke(s) will be lost."
                : "Exit Screen Ink Master?";

            if (MessageBox.Show(message, "Screen Ink Master", MessageBoxButton.OKCancel,
                    MessageBoxImage.Warning) == MessageBoxResult.OK)
            {
                BtnExit_Click(BtnExit, null);
            }
        }

        #endregion Mode actions

        #region Binding

        private string GetShortcutGesture(ShortcutDefinition definition)
        {
            if (Settings.Shortcuts?.Bindings != null
                && Settings.Shortcuts.Bindings.TryGetValue(definition.Id, out string stored))
            {
                // An entry that exists but is empty means "user removed this shortcut".
                return stored ?? string.Empty;
            }
            return definition.DefaultGesture;
        }

        private static string CanonicalizeGesture(string gesture)
        {
            return ShortcutGesture.TryParse(gesture, out var modifiers, out var key)
                ? ShortcutGesture.ToStorageString(modifiers, key)
                : string.Empty;
        }

        /// <summary>Rebuilds the window InputBindings and the global hotkeys from the current settings.</summary>
        private void ApplyShortcutBindings()
        {
            InputBindings.Clear();
            UnregisterGlobalShortcuts();

            if (_shortcutDefinitions == null) return;
            if (Settings.Shortcuts == null || !Settings.Shortcuts.IsEnabled) return;

            // While a combo is being recorded the OS must not swallow it, so global
            // registration is postponed until the capture box loses focus.
            bool allowGlobal = Settings.Shortcuts.AreModeShortcutsGlobal && !IsCapturingShortcut;

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ShortcutDefinition definition in _shortcutDefinitions)
            {
                string gesture = GetShortcutGesture(definition);
                if (!ShortcutGesture.TryParse(gesture, out var modifiers, out var key)) continue;

                // A stale config could contain the same combo twice; first one wins.
                if (!used.Add(ShortcutGesture.ToStorageString(modifiers, key))) continue;

                // A successful global registration already covers the focused case, and the
                // keystroke never reaches WPF, so no InputBinding is needed for it.
                if (allowGlobal && definition.IsGlobalCapable
                    && TryRegisterGlobalShortcut(definition, modifiers, key)) continue;

                // Key/Modifiers are set separately on purpose: KeyGesture itself rejects
                // unmodified keys such as F2, KeyBinding does not.
                InputBindings.Add(new KeyBinding
                {
                    Key = key,
                    Modifiers = modifiers,
                    Command = new ShortcutCommand(definition),
                });
            }
        }

        #endregion Binding

        #region Global hotkeys

        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;
        private const int GlobalHotkeyBaseId = 0xA100;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Dictionary<int, ShortcutDefinition> _globalHotkeys =
            new Dictionary<int, ShortcutDefinition>();
        private HwndSource _shortcutHwndSource;

        private bool TryRegisterGlobalShortcut(ShortcutDefinition definition, ModifierKeys modifiers, Key key)
        {
            IntPtr handle = EnsureShortcutWindowHook();
            if (handle == IntPtr.Zero) return false;

            uint fsModifiers = MOD_NOREPEAT;
            if ((modifiers & ModifierKeys.Alt) != 0) fsModifiers |= MOD_ALT;
            if ((modifiers & ModifierKeys.Control) != 0) fsModifiers |= MOD_CONTROL;
            if ((modifiers & ModifierKeys.Shift) != 0) fsModifiers |= MOD_SHIFT;
            if ((modifiers & ModifierKeys.Windows) != 0) fsModifiers |= MOD_WIN;

            int id = GlobalHotkeyBaseId + _globalHotkeys.Count;
            uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);

            if (!RegisterHotKey(handle, id, fsModifiers, virtualKey))
            {
                // Usually means another application already owns the combination.
                LogHelper.WriteLogToFile("Global shortcut for '" + definition.Id + "' ("
                    + ShortcutGesture.ToDisplayString(modifiers, key) + ") is unavailable",
                    LogHelper.LogType.Trace);
                return false;
            }

            _globalHotkeys[id] = definition;
            return true;
        }

        private IntPtr EnsureShortcutWindowHook()
        {
            if (_shortcutHwndSource == null || _shortcutHwndSource.IsDisposed)
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero) return IntPtr.Zero;

                _shortcutHwndSource = HwndSource.FromHwnd(handle);
                if (_shortcutHwndSource == null) return IntPtr.Zero;

                _shortcutHwndSource.AddHook(ShortcutWndProc);
            }
            return _shortcutHwndSource.Handle;
        }

        private IntPtr ShortcutWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_HOTKEY) return IntPtr.Zero;
            if (IsCapturingShortcut) return IntPtr.Zero;
            if (!_globalHotkeys.TryGetValue(wParam.ToInt32(), out ShortcutDefinition definition)) return IntPtr.Zero;

            handled = true;
            try
            {
                definition.Execute?.Invoke();
            }
            catch (Exception ex)
            {
                LogHelper.WriteLogToFile("Global shortcut '" + definition.Id + "' failed | " + ex.Message,
                    LogHelper.LogType.Error);
            }
            return IntPtr.Zero;
        }

        private void UnregisterGlobalShortcuts()
        {
            if (_shortcutHwndSource != null && !_shortcutHwndSource.IsDisposed)
            {
                foreach (int id in _globalHotkeys.Keys)
                {
                    UnregisterHotKey(_shortcutHwndSource.Handle, id);
                }
            }
            _globalHotkeys.Clear();
        }

        /// <summary>Hands the global combinations back to the system when the window goes away.</summary>
        private void ReleaseShortcutHooks()
        {
            UnregisterGlobalShortcuts();

            if (_shortcutHwndSource != null && !_shortcutHwndSource.IsDisposed)
            {
                _shortcutHwndSource.RemoveHook(ShortcutWndProc);
            }
            _shortcutHwndSource = null;
        }

        #endregion Global hotkeys

        #region Editing

        private void SetShortcutGesture(string id, string gesture)
        {
            if (Settings.Shortcuts == null) Settings.Shortcuts = new Shortcuts();
            if (Settings.Shortcuts.Bindings == null) Settings.Shortcuts.Bindings = new Dictionary<string, string>();

            string canonical = CanonicalizeGesture(gesture);
            string displacedName = null;

            if (canonical.Length > 0)
            {
                foreach (ShortcutDefinition other in _shortcutDefinitions)
                {
                    if (other.Id == id) continue;
                    if (!string.Equals(CanonicalizeGesture(GetShortcutGesture(other)), canonical,
                            StringComparison.OrdinalIgnoreCase)) continue;

                    Settings.Shortcuts.Bindings[other.Id] = string.Empty;
                    displacedName = other.DisplayName;
                }
            }

            Settings.Shortcuts.Bindings[id] = canonical;
            SaveSettingsToFile();
            ApplyShortcutBindings();
            RefreshShortcutInputs();

            if (displacedName != null)
            {
                ShowNotification(ShortcutGesture.ToDisplayString(canonical)
                                 + " was taken from \"" + displacedName + "\"");
            }
        }

        private void ResetShortcutToDefault(string id)
        {
            if (Settings.Shortcuts?.Bindings == null) return;

            ShortcutDefinition definition = FindShortcutDefinition(id);
            if (definition == null) return;

            Settings.Shortcuts.Bindings.Remove(id);

            // Restoring a default can collide with another custom binding; clear that one.
            string canonical = CanonicalizeGesture(definition.DefaultGesture);
            if (canonical.Length > 0)
            {
                foreach (ShortcutDefinition other in _shortcutDefinitions)
                {
                    if (other.Id == id) continue;
                    if (string.Equals(CanonicalizeGesture(GetShortcutGesture(other)), canonical,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        Settings.Shortcuts.Bindings[other.Id] = string.Empty;
                    }
                }
            }

            SaveSettingsToFile();
            ApplyShortcutBindings();
            RefreshShortcutInputs();
        }

        private ShortcutDefinition FindShortcutDefinition(string id)
        {
            if (_shortcutDefinitions == null) return null;
            foreach (ShortcutDefinition definition in _shortcutDefinitions)
            {
                if (definition.Id == id) return definition;
            }
            return null;
        }

        #endregion Editing
    }
}
