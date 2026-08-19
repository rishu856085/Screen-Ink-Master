// =====================================================================================
//  Settings UI for the configurable keyboard shortcuts.
//
//  The whole "Keyboard Shortcuts" group is built in code and injected into the existing
//  settings page, so the feature needs no XAML of its own. That keeps the very large
//  MainWindow.xaml untouched and means one row per action instead of ~35 hand-written
//  markup blocks that would have to be kept in sync with the action list.
// =====================================================================================

using ScreenInkMaster.Helpers;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ModernControls = iNKORE.UI.WPF.Modern.Controls;

namespace ScreenInkMaster
{
    public partial class MainWindow
    {
        #region Section construction

        /// <summary>
        /// Creates the "Keyboard Shortcuts" group and drops it into the settings page.
        /// Also wires the two lifetime hooks the feature needs. Runs once.
        /// </summary>
        private void EnsureShortcutSettingsSection()
        {
            if (_isShortcutSectionBuilt) return;
            _isShortcutSectionBuilt = true;

            // Global combinations must go back to the system when the window closes.
            Closed += (s, e) => ReleaseShortcutHooks();

            // Closing the settings page while a capture box still had focus would otherwise
            // leave the global hotkeys released (they are dropped for the duration of a capture).
            if (BorderSettings != null)
            {
                BorderSettings.IsVisibleChanged += (s, e) =>
                {
                    if (BorderSettings.IsVisible || !IsCapturingShortcut) return;
                    _capturingShortcutId = null;
                    ApplyShortcutBindings();
                };
            }

            Panel settingsList = ResolveSettingsListPanel();
            if (settingsList == null)
            {
                LogHelper.WriteLogToFile("Shortcuts: settings page layout not found, section not added",
                    LogHelper.LogType.Error);
                return;
            }

            foreach (GroupBox group in CreateShortcutSettingsGroups())
            {
                settingsList.Children.Add(group);
            }
        }

        /// <summary>
        /// Finds the panel this section fills: the dedicated Shortcuts settings page. That
        /// page is declared empty in XAML precisely so the rows can be generated here.
        /// The logical tree is used for the fallback on purpose - it is available straight
        /// after InitializeComponent, without waiting for a layout pass.
        /// </summary>
        private Panel ResolveSettingsListPanel()
        {
            if (SettingsPageShortcuts is Panel shortcutsPage) return shortcutsPage;

            // Fallback for a reshuffled page: the first StackPanel inside the settings
            // scroll viewer. Better a misplaced section than a silently missing one.
            if (BorderSettings?.Child is Panel outerGrid)
            {
                foreach (UIElement child in outerGrid.Children)
                {
                    // ScrollViewerEx derives from ScrollViewer.
                    if (child is ScrollViewer scrollViewer && scrollViewer.Content is Panel list) return list;
                }
            }
            return null;
        }

        /// <summary>
        /// Builds the page as two groups so the on/off switches are not buried above a very
        /// long list: behaviour first, then the bindings themselves.
        /// </summary>
        private IEnumerable<GroupBox> CreateShortcutSettingsGroups()
        {
            var behaviour = new StackPanel();

            _toggleEnableShortcuts = CreateSettingsToggle("Enable keyboard shortcuts", true);
            _toggleEnableShortcuts.Toggled += ToggleSwitchEnableShortcuts_Toggled;
            behaviour.Children.Add(_toggleEnableShortcuts);

            _toggleGlobalShortcuts = CreateSettingsToggle("Mode shortcuts work system-wide", true);
            _toggleGlobalShortcuts.Toggled += ToggleSwitchGlobalShortcuts_Toggled;
            behaviour.Children.Add(_toggleGlobalShortcuts);

            behaviour.Children.Add(CreateHelpText(
                "Registers \"Drawing <-> Desktop\" and \"Go back to drawing\" with Windows, so they "
                + "still work in desktop mode when your clicks are going to other apps. Keep this on - "
                + "without it there is no way back to drawing from the keyboard. While registered, "
                + "those two combinations are unavailable to other applications."));

            yield return new GroupBox { Header = "Shortcut behaviour", Content = behaviour };

            var bindings = new StackPanel();

            bindings.Children.Add(CreateHelpText(
                "Click a box, then press the combination you want. Ctrl, Alt or Shift is required "
                + "(F1-F12 may be used on their own). Press Delete to remove a shortcut, Esc to "
                + "cancel, or use the arrow button to restore the default."));

            _shortcutsListPanel = new StackPanel();
            BuildShortcutSettingsRows();
            bindings.Children.Add(_shortcutsListPanel);

            var resetAll = new Button
            {
                Content = "Reset all shortcuts",
                Width = 168,
                HorizontalAlignment = HorizontalAlignment.Left,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                Margin = new Thickness(0, 16, 0, 0),
            };
            resetAll.Click += BtnResetAllShortcuts_Click;
            bindings.Children.Add(resetAll);

            yield return new GroupBox { Header = "Shortcuts", Content = bindings };
        }

        private static ModernControls.ToggleSwitch CreateSettingsToggle(string header, bool isOn)
        {
            return new ModernControls.ToggleSwitch
            {
                Header = header,
                IsOn = isOn,
                OnContent = "On",
                OffContent = "Off",
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                Margin = new Thickness(0, 0, 0, 12),
            };
        }

        private static TextBlock CreateHelpText(string text)
        {
            return new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)),
                Margin = new Thickness(0, 0, 0, 12),
            };
        }

        #endregion Section construction

        #region Rows

        private void BuildShortcutSettingsRows()
        {
            _shortcutsListPanel.Children.Clear();
            _shortcutInputs.Clear();

            string currentCategory = null;
            foreach (ShortcutDefinition definition in _shortcutDefinitions)
            {
                if (definition.Category != currentCategory)
                {
                    currentCategory = definition.Category;
                    _shortcutsListPanel.Children.Add(new TextBlock
                    {
                        Text = currentCategory,
                        FontFamily = new FontFamily("Microsoft YaHei UI"),
                        FontSize = 14,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, 12, 0, 4),
                    });
                }

                _shortcutsListPanel.Children.Add(CreateShortcutRow(definition));
            }
        }

        private UIElement CreateShortcutRow(ShortcutDefinition definition)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = definition.DisplayName,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            Grid.SetColumn(label, 0);
            row.Children.Add(label);

            var input = new TextBox
            {
                Tag = definition.Id,
                Width = 132,
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                TextAlignment = TextAlignment.Center,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Click, then press the key combination. Delete clears it, Esc cancels.",
            };
            InputMethod.SetIsInputMethodEnabled(input, false);
            input.GotFocus += ShortcutInput_GotFocus;
            input.LostFocus += ShortcutInput_LostFocus;
            input.PreviewKeyDown += ShortcutInput_PreviewKeyDown;
            Grid.SetColumn(input, 1);
            row.Children.Add(input);
            _shortcutInputs[definition.Id] = input;

            var reset = new Button
            {
                Tag = definition.Id,
                Content = "\u21BA",
                Width = 30,
                FontSize = 14,
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Reset to default (" +
                          (string.IsNullOrEmpty(definition.DefaultGesture)
                              ? ShortcutUnassignedText
                              : ShortcutGesture.ToDisplayString(definition.DefaultGesture)) + ")",
            };
            reset.Click += ShortcutReset_Click;
            Grid.SetColumn(reset, 2);
            row.Children.Add(reset);

            UpdateShortcutInputText(definition.Id);
            return row;
        }

        private void RefreshShortcutInputs()
        {
            foreach (string id in _shortcutInputs.Keys)
            {
                UpdateShortcutInputText(id);
            }
        }

        private void UpdateShortcutInputText(string id)
        {
            if (!_shortcutInputs.TryGetValue(id, out TextBox input)) return;

            ShortcutDefinition definition = FindShortcutDefinition(id);
            if (definition == null) return;

            string gesture = GetShortcutGesture(definition);
            input.Text = string.IsNullOrWhiteSpace(gesture)
                ? ShortcutUnassignedText
                : ShortcutGesture.ToDisplayString(gesture);
        }

        #endregion Rows

        #region Capture

        private void ShortcutInput_GotFocus(object sender, RoutedEventArgs e)
        {
            if (!(sender is TextBox input) || !(input.Tag is string id)) return;

            _capturingShortcutId = id;
            input.Text = ShortcutCaptureHintText;

            // Global hotkeys are consumed by the OS before WPF sees them, which would make
            // those combinations impossible to re-record. Release them while capturing.
            UnregisterGlobalShortcuts();
        }

        private void ShortcutInput_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!(sender is TextBox input) || !(input.Tag is string id)) return;

            if (_capturingShortcutId == id) _capturingShortcutId = null;
            UpdateShortcutInputText(id);
            ApplyShortcutBindings();
        }

        private void ShortcutInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!(sender is TextBox input) || !(input.Tag is string id)) return;

            // Handled here so the shortcut being typed does not also fire its action.
            e.Handled = true;

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.ImeProcessed) key = e.ImeProcessedKey;
            ModifierKeys modifiers = Keyboard.Modifiers;

            if (ShortcutGesture.IsModifierKey(key))
            {
                string pending = ShortcutGesture.ToDisplayString(modifiers, Key.None);
                input.Text = pending.Length == 0 ? ShortcutCaptureHintText : pending + " + ...";
                return;
            }

            if (modifiers == ModifierKeys.None && key == Key.Escape)
            {
                UpdateShortcutInputText(id);
                Keyboard.ClearFocus();
                return;
            }

            if (modifiers == ModifierKeys.None && (key == Key.Delete || key == Key.Back))
            {
                SetShortcutGesture(id, string.Empty);
                return;
            }

            if (modifiers == ModifierKeys.None && !ShortcutGesture.IsAllowedWithoutModifier(key))
            {
                input.Text = "Use Ctrl / Alt / Shift";
                return;
            }

            SetShortcutGesture(id, ShortcutGesture.ToStorageString(modifiers, key));
        }

        #endregion Capture

        #region Buttons and toggles

        private void ShortcutReset_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.Tag is string id)) return;
            ResetShortcutToDefault(id);
        }

        private void BtnResetAllShortcuts_Click(object sender, RoutedEventArgs e)
        {
            if (Settings.Shortcuts == null) Settings.Shortcuts = new Shortcuts();

            Settings.Shortcuts.Bindings = new Dictionary<string, string>();
            SaveSettingsToFile();
            ApplyShortcutBindings();
            RefreshShortcutInputs();
            ShowNotification("All keyboard shortcuts restored to defaults");
        }

        private void ToggleSwitchEnableShortcuts_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isShortcutUiReady) return;
            if (Settings.Shortcuts == null) Settings.Shortcuts = new Shortcuts();

            Settings.Shortcuts.IsEnabled = _toggleEnableShortcuts.IsOn;
            SaveSettingsToFile();
            ApplyShortcutBindings();
        }

        private void ToggleSwitchGlobalShortcuts_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_isShortcutUiReady) return;
            if (Settings.Shortcuts == null) Settings.Shortcuts = new Shortcuts();

            Settings.Shortcuts.AreModeShortcutsGlobal = _toggleGlobalShortcuts.IsOn;
            SaveSettingsToFile();
            ApplyShortcutBindings();
        }

        #endregion Buttons and toggles
    }
}
