//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Helpers;

namespace RetroTerm.Desktop.Views
{
    public partial class VirtualKeyboardWindow : Window
    {
        private VirtualKeyboardPanel? _virtualKeyboard;

        // "No keyboard for this terminal type", for a tab whose terminal has no keyboard drawing.
        private TextBlock? _noKeyboardText;

        // The shared keyboard control and its keyboard choice (a 3270 tab).
        private StackPanel? _describedPanel;
        private ComboBox? _describedChoice;
        private DescribedKeyboardView? _describedKeyboard;
        private IReadOnlyList<KeyboardDescription>? _describedKeyboards;
        private bool _settingChoice;

        // The colour style choice and the legend strip that explains the Colour guide.
        private ComboBox? _colourStyleChoice;
        private WrapPanel? _colourLegend;
        private bool _settingColourStyle;

        // The Colour guide groups in the legend, in reading order, with the words shown.
        private static readonly KeyColourGroup[] LegendGroups =
        {
            KeyColourGroup.ProgramFunction, KeyColourGroup.Host, KeyColourGroup.Enter,
            KeyColourGroup.Editing, KeyColourGroup.Cursor, KeyColourGroup.Typing, KeyColourGroup.Modifier,
        };

        private static readonly string[] LegendWords =
        {
            "PF keys", "Talk to the host (PA, Clear, Attn, Sys Req)", "Enter",
            "Editing (Reset, Erase, Ins, Del, Dup, Field Mark)", "Cursor and movement", "Typing", "Shift, Alt, locks",
        };

        /// <summary>
        /// Raised when a key on the shared keyboard control is pressed. MainWindow hands it to the
        /// active tab's terminal.
        /// </summary>
        public event OnScreenKeyPressed? DescribedKeyPressed;

        /// <summary>
        /// True while the window shows a described keyboard (a 3270 tab) instead of the TDV panel.
        /// </summary>
        public bool ShowsDescribedKeyboard => _describedPanel?.IsVisible == true;

        /// <summary>
        /// True while the window shows the TDV panel (a TDV tab).
        /// </summary>
        public bool ShowsTdvKeyboard => _virtualKeyboard?.IsVisible == true;

        /// <summary>
        /// True while the window says "No keyboard for this terminal type" (a tab whose terminal
        /// has no keyboard drawing).
        /// </summary>
        public bool ShowsNoKeyboard => _noKeyboardText?.IsVisible == true;

        /// <summary>
        /// The keyboard shown by the shared control, or null while the TDV panel shows.
        /// </summary>
        public KeyboardDescription? CurrentDescribedKeyboard => ShowsDescribedKeyboard ? _describedKeyboard?.Description : null;

        /// <summary>
        /// Shows the keyboard that belongs to the active tab's terminal: its own descriptions when
        /// it has them (the 3270), the TDV panel for a TDV terminal, and otherwise the sentence
        /// "No keyboard for this terminal type" rather than another terminal's keyboard (Ronny,
        /// 3 December 2026; until then every other terminal got the TDV panel).
        /// </summary>
        /// <param name="keyboards">
        /// The terminal's keyboards, or null for a terminal without descriptions.
        /// </param>
        /// <param name="isTdv">
        /// True when the terminal is a TDV, whose keyboard is the TDV panel.
        /// </param>
        /// <remarks>
        /// The window stays open across tab changes and resizes to fit, so every key is visible
        /// (Ronny, 22 November 2026). Which keyboard is shown comes from
        /// <see cref="OnScreenKeyboardChoice"/> in Core.
        /// </remarks>
        public void ShowKeyboardsFor(IReadOnlyList<KeyboardDescription>? keyboards, bool isTdv)
        {
            ShowKeyboardsFor(keyboards, isTdv, isTdv2215: false);
        }

        /// <summary>
        /// Shows the keyboard for the active tab's terminal. A TDV 2215 gets the same 4580 picture as
        /// a TDV 2200.
        /// </summary>
        /// <remarks>
        /// From 20 December 2026 a TDV 2215 got a drawing of the "4024" keyboard instead. That
        /// keyboard had no photo or manual behind it (a text chart of key-matrix names, sizes made
        /// up), and photos of a TDV 2215 keyboard in the Tandberg hardware folder show the 4580
        /// shape, so the drawing was unwired 21 December 2026 (Ronny; BUGS.md B53). The panel can
        /// still draw it (<see cref="VirtualKeyboardPanel.Draws4024Keyboard"/>); nothing turns it on.
        /// </remarks>
        /// <param name="keyboards">
        /// The terminal's described keyboards, or null.
        /// </param>
        /// <param name="isTdv">
        /// True when the terminal is a TDV.
        /// </param>
        /// <param name="isTdv2215">
        /// True when the terminal is a TDV 2215. It no longer changes what is drawn (see remarks).
        /// </param>
        public void ShowKeyboardsFor(IReadOnlyList<KeyboardDescription>? keyboards, bool isTdv, bool isTdv2215)
        {
            if (_virtualKeyboard != null)
            {
                _virtualKeyboard.Draws4024Keyboard = false;
            }

            _ = isTdv2215;
            ShowKeyboardsForCore(keyboards, isTdv, isTdv2215: false);
        }

        private void ShowKeyboardsForCore(IReadOnlyList<KeyboardDescription>? keyboards, bool isTdv, bool isTdv2215)
        {
            if (_describedPanel == null || _describedChoice == null || _virtualKeyboard == null || _noKeyboardText == null)
            {
                return;
            }

            if ((keyboards == null || keyboards.Count == 0) && !isTdv)
            {
                _describedKeyboards = null;
                _describedPanel.IsVisible = false;
                _virtualKeyboard.IsVisible = false;
                _noKeyboardText.IsVisible = true;
                Title = "Virtual Keyboard";
                return;
            }

            _noKeyboardText.IsVisible = false;
            if (keyboards == null || keyboards.Count == 0)
            {
                _describedKeyboards = null;
                _describedPanel.IsVisible = false;
                _virtualKeyboard.IsVisible = true;
                Title = isTdv2215 ? "TDV 2215 Virtual Keyboard (4024)" : "TDV2200 Virtual Keyboard";
                SizeToContent = SizeToContent.Manual;
                Width = 900;
                Height = 350;
                return;
            }

            _virtualKeyboard.IsVisible = false;
            _describedPanel.IsVisible = true;

            if (!ReferenceEquals(keyboards, _describedKeyboards))
            {
                _describedKeyboards = keyboards;
                int chosen = OnScreenKeyboardChoice.IndexToShow(keyboards);

                _settingChoice = true;
                _describedChoice.Items.Clear();
                for (int i = 0; i < keyboards.Count; i++)
                {
                    _describedChoice.Items.Add(keyboards[i].Name);
                }

                _describedChoice.SelectedIndex = chosen;
                _settingChoice = false;
                ShowDescribed(keyboards[chosen]);
            }
        }

        /// <summary>
        /// The legend strip that explains the Colour guide colours, for tests.
        /// </summary>
        internal WrapPanel? ColourLegendStrip => _colourLegend;

        // One swatch and its words per group, drawn with the brush the keys use.
        private void BuildColourLegend()
        {
            if (_colourLegend == null)
            {
                return;
            }

            for (int i = 0; i < LegendGroups.Length; i++)
            {
                var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 5, Margin = new Thickness(0, 0, 14, 2) };
                row.Children.Add(new Border
                {
                    Width = 16,
                    Height = 12,
                    CornerRadius = new CornerRadius(3),
                    Background = DescribedKeyboardView.GuideBrush(LegendGroups[i]),
                    [!Border.BorderBrushProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("BorderBrush"),
                    BorderThickness = new Thickness(1),
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                });
                row.Children.Add(new TextBlock
                {
                    Text = LegendWords[i],
                    FontSize = 11,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    [!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("SecondaryTextBrush"),
                });
                _colourLegend.Children.Add(row);
            }
        }

        // Shows the saved style in the dropdown and the legend only in the Colour guide.
        private void ShowColourStyle()
        {
            IbmKeyboardColourStyle style = RetroTerm.Desktop.Themes.ThemeManager.Instance.IbmKeyboardColourStyle;
            if (_colourStyleChoice != null)
            {
                _settingColourStyle = true;
                _colourStyleChoice.SelectedIndex = (int)style;
                _settingColourStyle = false;
            }

            if (_colourLegend != null)
            {
                _colourLegend.IsVisible = style == IbmKeyboardColourStyle.ColourGuide;
            }
        }

        private void OnColourStyleChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_settingColourStyle || _colourStyleChoice == null || _colourStyleChoice.SelectedIndex < 0)
            {
                return;
            }

            // Saved as the preference; the keyboard and this window redraw through
            // KeyboardColoursChanged.
            RetroTerm.Desktop.Themes.ThemeManager.Instance.SetIbmKeyboardColourStyle((IbmKeyboardColourStyle)_colourStyleChoice.SelectedIndex);
        }

        private void OnDescribedChoiceChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_settingChoice || _describedKeyboards == null || _describedChoice == null)
            {
                return;
            }

            int i = _describedChoice.SelectedIndex;
            if (i < 0 || i >= _describedKeyboards.Count)
            {
                return;
            }

            OnScreenKeyboardChoice.Remember(_describedKeyboards[i]);
            ShowDescribed(_describedKeyboards[i]);
        }

        // Draws one keyboard and fits the window to it, so no key is cut off.
        private void ShowDescribed(KeyboardDescription keyboard)
        {
            if (_describedKeyboard == null)
            {
                return;
            }

            _describedKeyboard.Description = keyboard;
            Title = "Virtual Keyboard - " + keyboard.Name;
            SizeToContent = SizeToContent.WidthAndHeight;
        }
        /// <summary>
        /// The keyboard panel inside this window. Test seam.
        /// </summary>
        internal VirtualKeyboardPanel? PanelForTesting => _virtualKeyboard;

        /// <summary>
        /// Offers a TDV key to the TDV 2200 graphics board before anything is sent (the active
        /// session's TryGiveKeyToGraphicsBoard).
        /// </summary>
        public GraphicsBoardKeyTaker? TakeGraphicsBoardKey
        {
            get => _virtualKeyboard?.TakeGraphicsBoardKey;
            set
            {
                if (_virtualKeyboard != null) _virtualKeyboard.TakeGraphicsBoardKey = value;
            }
        }

        /// <summary>
        /// Presses a TDV key on a TDV 2215, through its own keyboard (the 4024) and its firmware's
        /// table, before the TDV 2200 key registry is asked; set by the window to the session's
        /// TryPressTdv2215Key, which answers false for every other terminal.
        /// </summary>
        public GraphicsBoardKeyTaker? PressTdv2215Key
        {
            get => _virtualKeyboard?.PressTdv2215Key;
            set
            {
                if (_virtualKeyboard != null) _virtualKeyboard.PressTdv2215Key = value;
            }
        }
        private IKeyboardMapper? _keyboardMapper;

        public TerminalModes CurrentTerminalModes { get; set; } = TerminalModes.None;

        public event EventHandler<string>? InputReceived;

        /// <summary>
        /// Raised when the keyboard layout changes. Carries the ISO 646 language code.
        /// </summary>
        public event EventHandler<string>? LayoutChanged;

        public VirtualKeyboardWindow()
        {
            InitializeComponent();
#if DEBUG
            this.AttachDevTools();
#endif
            // Handle physical keyboard input when this window has focus
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;
            TextInput += OnTextInput;
        }

        /// <summary>
        /// Set the keyboard mapper for handling physical keyboard input
        /// </summary>
        public void SetKeyboardMapper(IKeyboardMapper? mapper)
        {
            _keyboardMapper = mapper;
        }

        /// <summary>
        /// Mirror a physical key event from another window (e.g. TerminalCanvas)
        /// so the virtual keyboard highlights the pressed key.
        /// </summary>
        public void MirrorPhysicalKey(int vkCode, Core.Terminal.Input.KeyModifiers modifiers, bool pressed)
        {
            _virtualKeyboard?.MirrorKeyEvent(vkCode, modifiers, pressed);
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);

            // Get reference to virtual keyboard panel
            _virtualKeyboard = this.FindControl<VirtualKeyboardPanel>("VirtualKeyboard");
            _noKeyboardText = this.FindControl<TextBlock>("NoKeyboardText");

            if (_virtualKeyboard != null)
            {
                _virtualKeyboard.InputReceived += OnVirtualKeyboardInput;
                _virtualKeyboard.PushKeyRightClicked += OnPushKeyRightClicked;
                _virtualKeyboard.LayoutChanged += (s, lang) => LayoutChanged?.Invoke(this, lang);
            }

            _describedPanel = this.FindControl<StackPanel>("DescribedPanel");
            _describedChoice = this.FindControl<ComboBox>("DescribedChoice");
            _describedKeyboard = this.FindControl<DescribedKeyboardView>("DescribedKeyboard");
            if (_describedChoice != null)
            {
                _describedChoice.SelectionChanged += OnDescribedChoiceChanged;
            }

            if (_describedKeyboard != null)
            {
                _describedKeyboard.KeyPressed += (cap, keyName, text) => DescribedKeyPressed?.Invoke(cap, keyName, text);
            }

            _colourStyleChoice = this.FindControl<ComboBox>("ColourStyleChoice");
            _colourLegend = this.FindControl<WrapPanel>("ColourLegend");
            BuildColourLegend();
            ShowColourStyle();
            if (_colourStyleChoice != null)
            {
                _colourStyleChoice.SelectionChanged += OnColourStyleChanged;
            }

            // A style chosen in Preferences shows here at once; the window lives until shutdown
            // (closing only hides it), so it lets go of the event when it is really closed.
            RetroTerm.Desktop.Themes.ThemeManager.Instance.KeyboardColoursChanged += ShowColourStyle;
            this.Closed += (s, e) => RetroTerm.Desktop.Themes.ThemeManager.Instance.KeyboardColoursChanged -= ShowColourStyle;

            // Handle window closing to unsubscribe
            this.Closing += OnWindowClosing;
        }

        /// <summary>
        /// Says the user pressed Attach to main window.
        /// </summary>
        public delegate void AttachRequestedHandler();

        /// <summary>
        /// Raised when the Attach to main window button is pressed; the main window runs
        /// ui.keyboard.attach, so MCP and the button do the same thing.
        /// </summary>
        public event AttachRequestedHandler? AttachRequested;

        /// <summary>
        /// Shows whether the window is hooked on under the main window: the attach button is
        /// usable only while it is not.
        /// </summary>
        /// <param name="attached">
        /// True while the window follows the main window.
        /// </param>
        public void SetAttached(bool attached)
        {
            AttachButton.IsEnabled = !attached;
        }

        /// <summary>
        /// Gets the Attach to main window button. It is shown in the tool frame's top bar, beside
        /// the dock button, rather than inside this window's own content (MainWindow.Docking.cs).
        /// </summary>
        public Button AttachButton => _attachButton ??= MakeAttachButton();

        private Button? _attachButton;

        private Button MakeAttachButton()
        {
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6 };
            // A plug, not the dock button's arrow: hooking on under the main window and docking
            // inside it are different things, and two look-alike icons side by side invite the
            // wrong click.
            row.Children.Add(RetroFrame.Avalonia.Controls.LineIcons.Make(RetroFrame.Avalonia.Controls.LineIcons.Plug));
            row.Children.Add(new TextBlock { Text = "Attach to main window", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            var button = new Button
            {
                Name = "AttachButton",
                Content = row,
                Padding = new Thickness(8, 2),
                Margin = new Thickness(4, 2, 0, 2),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                IsEnabled = false,
            };
            ToolTip.SetTip(button, "Hook the keyboard back on under the main window, so it moves with it");
            button.Click += OnAttachClick;
            return button;
        }

        private void OnAttachClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => AttachRequested?.Invoke();

        /// <summary>
        /// Handle physical keyboard input - routes ALL keys through the mapper
        /// and supports key capture mode for binding assignment.
        /// </summary>
        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            // A described keyboard (3270) is mouse only; the physical keyboard belongs to the
            // terminal window, and the TDV mapper below must not turn keys into TDV bytes.
            if (ShowsDescribedKeyboard)
            {
                return;
            }

            // 1. If in key capture mode (binding popup), intercept for binding assignment
            if (_virtualKeyboard != null && _virtualKeyboard.IsCapturingKey)
            {
                _virtualKeyboard.HandleCapturedKey(e);
                e.Handled = true;
                return;
            }

            // 1b. Escape with the binding popup up and no capture running closes the popup.
            //     Before 27 September 2026 nothing did, and Escape went on to the host as ESC
            //     while the popup stayed - "the right click got stuck in a popup".
            if (e.Key == Key.Escape && _virtualKeyboard != null && _virtualKeyboard.IsBindingPopupOpen)
            {
                _virtualKeyboard.CloseBindingPopup();
                e.Handled = true;
                return;
            }

            if (_keyboardMapper == null) return;

            // 2. Mirror bare modifier presses on virtual keyboard for visual feedback
            if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            {
                var modVkCode = AvaloniaKeyHelper.ToVKCode(e.Key);
                _virtualKeyboard?.MirrorKeyEvent(modVkCode,
                    Core.Terminal.Input.KeyModifiers.None, true);
                return;
            }

            // NOTE: Ctrl+Backspace → NUL used to be intercepted here as well as in TerminalCanvas.
            // The mapper resolves it now (MapUniversalControl), so both windows get it from one
            // place instead of from two copies that could drift.

            // 3. Convert Avalonia key to VK code and modifiers
            var vkCode = AvaloniaKeyHelper.ToVKCode(e.Key);
            var modifiers = AvaloniaKeyHelper.ConvertModifiers(e.KeyModifiers);

            // 4. Route through mapper — handles Alt+key, Ctrl+key, F-keys, arrows, etc.
            bool hasAlt = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Alt);
            bool hasCtrl = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control);
            bool isSpecial = AvaloniaKeyHelper.IsSpecialKey(e.Key);

            if (hasAlt || hasCtrl || isSpecial)
            {
                var text = _keyboardMapper.MapKey(vkCode, modifiers, CurrentTerminalModes);
                if (text != null)
                {
                    InputReceived?.Invoke(this, text);
                    _virtualKeyboard?.MirrorKeyEvent(vkCode, modifiers, true);
                    e.Handled = true;
                    return;
                }
            }

            // NOTE: the Ctrl+letter → C0 and Ctrl+Space → NUL fallbacks used to be repeated here,
            // duplicating TerminalCanvas. Both now come out of the Core mapper above, so this
            // window and the terminal canvas cannot encode the same keypress differently.

            if (e.KeyModifiers == Avalonia.Input.KeyModifiers.Control && e.Key == Key.OemBackslash)
            {
                InputReceived?.Invoke(this, "\x1c");
                e.Handled = true;
                return;
            }

            if (e.KeyModifiers == Avalonia.Input.KeyModifiers.Control && e.Key == Key.OemCloseBrackets)
            {
                InputReceived?.Invoke(this, "\x1d");
                e.Handled = true;
                return;
            }

            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Key.D6)
            {
                InputReceived?.Invoke(this, "\x1e");
                e.Handled = true;
                return;
            }

            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Key.OemMinus)
            {
                InputReceived?.Invoke(this, "\x1f");
                e.Handled = true;
                return;
            }

            // 6. Mirror key press on virtual keyboard for visual feedback
            _virtualKeyboard?.MirrorKeyEvent(vkCode, modifiers, true);

            // 7. Regular characters fall through to TextInput handler
            //    (VirtualKeyboardPanel.Focusable = true ensures TextInput fires)
        }

        /// <summary>
        /// Handle text input for regular characters (letters, numbers, symbols).
        /// This fires after OnKeyDown for keys that produce text output.
        /// </summary>
        private void OnTextInput(object? sender, TextInputEventArgs e)
        {
            if (ShowsDescribedKeyboard)
            {
                return;
            }

            // Don't send text when in key capture mode
            if (_virtualKeyboard != null && _virtualKeyboard.IsCapturingKey)
                return;

            if (!string.IsNullOrEmpty(e.Text))
            {
                // Avoid duplicate Enter/LF — already handled by mapper in OnKeyDown
                if (e.Text == "\r" || e.Text == "\n")
                    return;

                // ISO 646 conversion: national characters (ÆØÅæøå etc.) → ASCII wire bytes
                // The TDV emulator renders bytes through the active NRC, so we must send
                // the ASCII position byte (e.g. ø → '|', Æ → '[', Å → ']')
                // Conversion lives in Core now. This site used to have its own loop that only
                // handled input exactly one character long, so a multi-character paste or IME
                // commit went out unconverted while the same text typed into the terminal canvas
                // was converted correctly.
                string text = Core.Terminal.Emulators.TDV.TDVCharacterSets
                    .ConvertToWireBytes(e.Text, _virtualKeyboard?.CurrentLanguageCode);

                InputReceived?.Invoke(this, text);

                // Mirror the character on virtual keyboard
                if (text.Length == 1)
                {
                    var ch = char.ToUpper(text[0]);
                    if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                    {
                        var charVk = (int)ch;
                        _virtualKeyboard?.MirrorKeyEvent(charVk, RetroTerm.Core.Terminal.Input.KeyModifiers.None, true);
                    }
                }

                e.Handled = true;
            }
        }

        /// <summary>
        /// Handle key release for visual feedback on virtual keyboard.
        /// During capture mode, notifies the panel so modifier release can reset status text.
        /// </summary>
        private void OnKeyUp(object? sender, KeyEventArgs e)
        {
            if (ShowsDescribedKeyboard)
            {
                return;
            }

            // During capture mode, notify panel of key release for modifier tracking
            if (_virtualKeyboard != null && _virtualKeyboard.IsCapturingKey)
            {
                _virtualKeyboard.HandleCapturedKeyUp(e);
                e.Handled = true;
                return;
            }

            var vkCode = AvaloniaKeyHelper.ToVKCode(e.Key);
            var modifiers = AvaloniaKeyHelper.ConvertModifiers(e.KeyModifiers);
            _virtualKeyboard?.MirrorKeyEvent(vkCode, modifiers, false);
        }

        private void OnVirtualKeyboardInput(object? sender, string input)
        {
            // Forward input event to parent
            InputReceived?.Invoke(this, input);
        }

        private void OnPushKeyRightClicked(object? sender, int gridNum)
        {
            // Open programming dialog pre-selected to the clicked key
            // gridNum is 1-8 (unshifted P1-P8), same as key number
            var dialog = new ProgrammableKeysDialog();
            dialog.TestKeyRequested += (s, byteString) =>
            {
                InputReceived?.Invoke(this, byteString);
            };
            dialog.Show();
            dialog.SelectKey(gridNum);
        }

        /// <summary>
        /// Set to true when the application is shutting down so the window actually closes.
        /// </summary>
        public bool AllowClose { get; set; }

        private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (AllowClose)
                return; // Let the window close for real

            // Normal user close → just hide the window
            e.Cancel = true;
            this.Hide();
        }

        /// <summary>
        /// Show the virtual keyboard window
        /// </summary>
        public new void Show()
        {
            base.Show();
            this.Activate();
        }

        /// <summary>
        /// Programmatically set the keyboard layout to match the active terminal's language.
        /// </summary>
        public void SetLayout(string languageName)
        {
            _virtualKeyboard?.SetLayout(languageName);
        }

        /// <summary>
        /// Set LED state on the virtual keyboard
        /// </summary>
        public void SetLEDState(string ledName, bool state)
        {
            _virtualKeyboard?.SetLEDState(ledName, state);
        }

        #region Indicator lamps

        // The emulator whose lamps this window mirrors, or null when the active tab is not a
        // TDV terminal (VT100 etc. have no such lamps).
        private TDVEmulatorBase? _ledSource;

        // Drives the L4 message lamp when the host has requested BLINK (NDBLED).
        // Only runs while something is actually blinking.
        private DispatcherTimer? _blinkTimer;
        private bool _blinkPhase;

        /// <summary>
        /// The four message lamps, in parameter order: EXPAND, APPEND, BUSY, MESSAGE.
        /// </summary>
        private readonly TDVMessageLampState[] _lampStates = new TDVMessageLampState[4];

        /// <summary>
        /// Lamps held on by 2115-compatible operation's C0 codes, whatever the message state says.
        /// </summary>
        private readonly bool[] _lampForcedOn = new bool[4];

        /// <summary>
        /// Mirrors the indicator lamps of the given TDV emulator on the keyboard panel.
        /// </summary>
        /// <param name="emulator">
        /// The emulator to follow, or null to stop mirroring (non-TDV terminal, or no tab).
        /// </param>
        public void AttachLedSource(TDVEmulatorBase? emulator)
        {
            if (ReferenceEquals(_ledSource, emulator))
            {
                RefreshLamps();
                return;
            }

            if (_ledSource != null)
                _ledSource.LedStateChanged -= OnEmulatorLedStateChanged;

            _ledSource = emulator;

            if (_ledSource != null)
                _ledSource.LedStateChanged += OnEmulatorLedStateChanged;

            RefreshLamps();
        }

        /// <summary>
        /// Updates the modem-style status lamps from the connection state.
        /// </summary>
        /// <param name="status">
        /// Current connection status of the active session.
        /// </param>
        /// <remarks>
        /// LINE/CAR/WAIT/ERROR are terminal-local hardware lamps on real TDV hardware - they
        /// reflect the line, not anything the host sends - so they are driven from the
        /// connection rather than from the data stream. ON is a power lamp and stays lit.
        /// </remarks>
        public void UpdateConnectionLamps(ConnectionStatus status)
        {
            bool connected = status == ConnectionStatus.Connected;
            bool connecting = status == ConnectionStatus.Connecting;
            bool error = status == ConnectionStatus.Error;

            SetLEDState("LINE", connected);
            SetLEDState("CAR", connected);
            SetLEDState("WAIT", connecting);
            SetLEDState("ERROR", error);
        }

        // Lamp changes are raised on whatever thread processed the host data, which is a
        // network callback thread - marshal before touching Avalonia controls.
        private void OnEmulatorLedStateChanged()
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(RefreshLamps);
        }

        private void RefreshLamps()
        {
            if (_virtualKeyboard == null)
                return;

            if (_ledSource == null)
            {
                SetLEDState("L1", false);
                SetLEDState("L2", false);
                SetLEDState("L3", false);
                SetLEDState("L4", false);
                StopBlink();
                return;
            }

            // FOUR lamps, from TWO sources, and a lamp is on if either says so.
            //
            // The message lamps are the host's: NDSLED, NDBLED and NDCLED, ND-1200 sections 5.52,
            // 5.37 and 5.38, numbered 1 EXPAND, 2 APPEND, 3 BUSY, 4 MESSAGE. Each is off, lit or
            // blinking.
            //
            // The keyboard lamps are 2115-compatible operation's: ENQ and ACK light lights 1 and 2
            // (TDV 2215 section 3.1), NAK lights the third and SYN clears them. They almost
            // certainly ARE the same physical lamps 1 to 3, but no manual held here says so
            // outright, so the two states are kept apart and merged only here, for drawing.
            //
            // Until 11 September 2026 the message side was three flags named after the three
            // OPERATIONS, and this method had to guess what a host meant: "Blink wins over Set, and
            // an explicit Clear with nothing else asserted means off". There is nothing to guess
            // now.
            var lights = _ledSource.KeyboardLights;
            var message = _ledSource.MessageLEDState;

            _lampStates[0] = message.Expand;
            _lampStates[1] = message.Append;
            _lampStates[2] = message.Busy;
            _lampStates[3] = message.Message;

            _lampForcedOn[0] = lights.L1;
            _lampForcedOn[1] = lights.L2;
            _lampForcedOn[2] = lights.L3;
            _lampForcedOn[3] = false;

            bool anyBlinking = false;
            for (int i = 0; i < _lampStates.Length; i++)
            {
                if (_lampStates[i] == TDVMessageLampState.Blinking)
                {
                    anyBlinking = true;
                    break;
                }
            }

            if (anyBlinking)
            {
                StartBlink();
            }
            else
            {
                StopBlink();
            }

            PaintLamps();
        }

        /// <summary>
        /// Draws the four lamps from the merged state and the current blink phase.
        /// </summary>
        private void PaintLamps()
        {
            for (int i = 0; i < _lampStates.Length; i++)
            {
                bool on = _lampForcedOn[i]
                    || _lampStates[i] == TDVMessageLampState.Lit
                    || (_lampStates[i] == TDVMessageLampState.Blinking && _blinkPhase);

                SetLEDState("L" + (i + 1).ToString(), on);
            }
        }

        private void StartBlink()
        {
            if (_blinkTimer != null)
                return;

            // ~1.5 Hz: on for 333 ms, off for 333 ms.
            _blinkTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(333)
            };

            // Any of the four lamps can blink, so the tick repaints all of them rather than one.
            _blinkTimer.Tick += (_, _) =>
            {
                _blinkPhase = !_blinkPhase;
                PaintLamps();
            };

            _blinkPhase = true;
            _blinkTimer.Start();
        }

        private void StopBlink()
        {
            if (_blinkTimer == null)
                return;

            _blinkTimer.Stop();
            _blinkTimer = null;
            _blinkPhase = false;
        }

        /// <inheritdoc/>
        protected override void OnClosed(EventArgs e)
        {
            // Leaving this subscribed would keep the window alive for the emulator's lifetime.
            if (_ledSource != null)
            {
                _ledSource.LedStateChanged -= OnEmulatorLedStateChanged;
                _ledSource = null;
            }

            StopBlink();
            base.OnClosed(e);
        }

        #endregion

        /// <summary>
        /// Mirror physical keyboard input
        /// </summary>
        public void MirrorPhysicalKey(int virtualKeyCode, bool pressed)
        {
            _virtualKeyboard?.MirrorPhysicalKey(virtualKeyCode, pressed);
        }
    }
}
