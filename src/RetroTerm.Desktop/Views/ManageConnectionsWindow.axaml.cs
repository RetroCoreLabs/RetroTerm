//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.ViewModels;

namespace RetroTerm.Desktop.Views;

public partial class ManageConnectionsWindow : Window
{
    // Theme colours, read when a control is built - never kept in a static field, which would
    // capture one theme for the life of the program (UI style guide section 9).
    private static IBrush BgDark => ThemeBrushes.Get("WindowBackgroundBrush");
    private static IBrush BorderDark => ThemeBrushes.Get("BorderBrush");
    private static IBrush TextPrimary => ThemeBrushes.Get("PrimaryTextBrush");
    private static IBrush TextSecondary => ThemeBrushes.Get("SecondaryTextBrush");
    private static IBrush TextDisabled => ThemeBrushes.Get("DisabledTextBrush");
    private static IBrush StarGold => ThemeBrushes.Get("WarningBrush");

    private readonly ConnectionsManagerViewModel _viewModel;
    private readonly GatewayListener? _gatewayListener;

    // Tab content panels (pre-built, swapped on tab change)
    private StackPanel? _generalPanel;
    private StackPanel? _protocolPanel;
    private StackPanel? _terminalPanel;
    private StackPanel? _keyboardPanel;
    private StackPanel? _scriptsPanel;

    // Automatic Replies tab: the shared rule grid and editor (AutoReplyEditor), on the stored
    // connection's rules, so they can be set before connecting (Ronny, 1 December 2026).
    private StackPanel? _autoRepliesPanel;
    private AutoReplyEditor? _autoReplyEditor;
    private TextBlock? _autoReplyStatus;
    private bool _loadingAutoReplies;

    // Printer tab: where an IBM 3287 printer connection puts its print jobs (Ronny, 23 November 2026).
    private StackPanel? _printerPanel;
    private ComboBox? _printerOutputCombo;
    private TextBox? _printerFolderBox;
    private CheckBox? _printerDeletePdfCheck;
    private ComboBox? _printActionCombo;
    private TextBox? _printerQuietBox;
    private TextBox? _printerLinesPerPageBox;
    private StackPanel? _linePrinterPanel;
    private CheckBox? _linePrinterCheck;
    private TextBox? _linePrinterPortBox;
    private TextBox? _linePrinterHostBox;
    private TextBlock? _linePrinterProblem;
    private StackPanel? _printerAssociatePanel;
    private TextBox? _printerAssociateBox;
    private TextBlock? _printerAssociateProblem;
    private CheckBox? _printerTractorCheck;
    private ComboBox? _printerTractorColourCombo;

    // Protocol-specific sub-panels within Protocol tab
    private StackPanel? _telnetProtocolPanel;
    private StackPanel? _sshProtocolPanel;
    private StackPanel? _serialProtocolPanel;
    private StackPanel? _gatewayProtocolPanel;

    // Form controls
    private TextBox? _nameBox;
    private RadioButton? _telnetRadio;
    private RadioButton? _sshRadio;
    private RadioButton? _serialRadio;
    private RadioButton? _gatewayRadio;
    private RadioButton? _opcomSimRadio;
    private RadioButton? _tn3270Radio;
    private RadioButton? _linePrinterRadio;

    // The protocol's terminal rule, and the choice made before TN3270 (Core, shared).
    private readonly TerminalChoiceTracker _terminalChoice = new();
    private TextBox? _hostBox;
    private TextBox? _portBox;
    private TextBox? _usernameBox;
    private TextBox? _passwordBox;
    private ComboBox? _emulatorCombo;
    private ComboBox? _sizeCombo;

    // True while RefreshSizeBox refills the size box, so its own selections are not written back.
    private bool _refreshingSizeBox;

    // Under the size box: why a size typed for a 3278 was not taken (the emulator's own limits,
    // TerminalSizeChoices.Read3278Size), so a refusal is said on screen rather than dropped.
    private TextBlock? _sizeProblem;

    /// <summary>
    /// Whether this connection follows the window or keeps the size above.
    /// </summary>
    private CheckBox? _autoResizeCheck;
    private ComboBox? _languageCombo;
    private CheckBox? _graphicsBoardCheck;
    private StackPanel? _printerModePanel;
    private ComboBox? _printerModeCombo;
    private ComboBox? _colorPresetCombo;
    private CheckBox? _singlePhosphorCheck;
    private Border? _colourSwatch;
    private TextBlock? _colourSwatchText;
    private TextBlock? _colourWarning;

    /// <summary>First entry of the Terminal Color list: no colours saved, follow the Preferences default or the theme.</summary>
    private const string DefaultColourItem = "Default (follow theme or Preferences)";

    /// <summary>Last entry of the Terminal Color list: opens the colour picker.</summary>
    private const string CustomColourItem = "Custom...";

    /// <summary>The entry selected before "Custom..." was chosen, so cancelling the picker can put it back.</summary>
    private string? _lastColourItem;

    // Scripts tab: connection event hooks — "(none)" + the script library names.
    private ComboBox? _onConnectCombo;
    private ComboBox? _onDisconnectCombo;
    private const string NoScript = "(none)";

    // Transmit pacing, for hardware that drops characters when a line arrives with no gap.
    private TextBox? _txDelayCharBox;
    private TextBox? _txDelayLineBox;

    // Serial controls
    private ComboBox? _serialPortCombo;
    private ComboBox? _baudRateCombo;
    private ComboBox? _dataBitsCombo;
    private ComboBox? _stopBitsCombo;
    private ComboBox? _parityCombo;
    private ComboBox? _flowControlCombo;

    // Gateway controls
    private TextBlock? _gatewayStatusLabel;
    private CheckBox? _gatewaySelectFirstFreeCheck;

    // Keyboard tab: what the keys send, how line endings are handled, and local echo.

    // The code page box's item for a saved code page: 0 (the default) when none is saved or the
    // number is not a base page RetroIO knows.
    private static int CodePageIndex(int? number)
    {
        IReadOnlyList<RetroIO.Protocols.Tn3270.CodePage> pages = RetroIO.Protocols.Tn3270.CodePage.All;
        for (int i = 0; number != null && i < pages.Count; i++)
        {
            if (pages[i].Number == number)
            {
                return i + 1;
            }
        }

        return 0;
    }
    private ComboBox? _codePageCombo;
    private ComboBox? _doubleClickCombo;

    // The 3270 key map (Ibm3270KeyMaps), and the user's own maps it lists beside the built-in ones.
    private ComboBox? _keyMapCombo;
    private readonly Ibm3270KeyMapStore _keyMapStore = Ibm3270KeyMapStore.Default;

    // The font the screen is drawn in; its entries follow the terminal (TerminalFontChoices).
    private ComboBox? _fontCombo;

    // True while RefreshFontBox refills the font box, so that is not taken as a choice.
    private bool _refreshingFontBox;

    // The font size box, and the line under it (why a size is refused, why a dot font has none,
    // or that the chosen font is gone).
    private TextBox? _fontSizeBox;
    private TextBlock? _fontNote;

    /// <summary>
    /// The font box's last entry: opens a file picker for a .ttf or .otf file.
    /// </summary>
    public const string LoadFontFileText = "Load font file...";
    private CheckBox? _deleteSendsDelCheck;
    private ComboBox? _newLineReceiveCombo;
    private ComboBox? _newLineTransmitCombo;
    private CheckBox? _localEchoCheck;

    // Active tab index
    private int _activeTab;

    // Suppress selection change events during programmatic updates
    private bool _suppressSelectionChange;

    // The user's own colour schemes (Preferences, Colour schemes), offered beside the built-in ones.
    private readonly ColourSchemeStore _schemeStore = ColourSchemeStore.Default;

    // Set when the loaded connection names a colour scheme that no longer exists (it was deleted
    // in the editor); shown under the colour list. Null otherwise.
    private string? _missingSchemeNote;

    public ManageConnectionsWindow()
    {
        InitializeComponent();
        _viewModel = null!;
    }

    public ManageConnectionsWindow(ConfigurationManager configManager, GatewayListener? gatewayListener = null)
        : this(configManager, gatewayListener, null)
    {
    }

    /// <summary>
    /// The window on a store of the user's colour schemes of its own. Tests pass one in a
    /// temporary folder.
    /// </summary>
    /// <param name="configManager">
    /// The connections.
    /// </param>
    /// <param name="schemeStore">
    /// The user's colour schemes.
    /// </param>
    public ManageConnectionsWindow(ConfigurationManager configManager, ColourSchemeStore schemeStore)
        : this(configManager, null, schemeStore)
    {
    }

    /// <summary>
    /// Selects a saved connection in the list and loads it into the form, as a click on it would:
    /// the side panel row's "Edit settings..." opens the window this way.
    /// </summary>
    /// <param name="id">
    /// The saved connection's id.
    /// </param>
    /// <returns>
    /// False when no saved connection has that id; nothing is changed then.
    /// </returns>
    public bool SelectConnection(string id)
    {
        IReadOnlyList<HostConfiguration> all = _viewModel.AllConnections;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id != id) continue;
            _viewModel.SelectProfile(all[i]);
            LoadProfileIntoForm();
            // Rebuilding marks the selected row without running the selection handler again.
            RebuildConnectionList();
            var deleteBtn = this.FindControl<Button>("DeleteBtn");
            if (deleteBtn != null) deleteBtn.IsEnabled = true;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The id of the connection loaded in the form, or null for a new one. For tests.
    /// </summary>
    internal string? SelectedConnectionIdForTesting => _viewModel.SelectedConfiguration?.Id;

    private void OnThemeChanged()
    {
        ThemeBrushes.Recolour(this, ThemeManager.Instance.PreviousColours, ThemeManager.Instance.CurrentColours);
    }

    private ManageConnectionsWindow(ConfigurationManager configManager, GatewayListener? gatewayListener, ColourSchemeStore? schemeStore)
    {
        _schemeStore = schemeStore ?? ColourSchemeStore.Default;
        InitializeComponent();

        // The controls are built in code with the theme colours of the moment; a theme change
        // while the window is open gives each one the new theme's colour of the same name.
        ThemeManager.Instance.ThemeChanged += OnThemeChanged;
        Closed += (_, _) => ThemeManager.Instance.ThemeChanged -= OnThemeChanged;

        // A USB adapter plugged in or pulled out while this window is open shows up in the port
        // list by itself (Ronny, 17 December 2026); before, only Refresh or a new window read it.
        Action portsChanged = RefreshSerialPorts;
        SerialPortList.Changed += portsChanged;
        Closed += (_, _) => SerialPortList.Changed -= portsChanged;

        _viewModel = new ConnectionsManagerViewModel(configManager);
        _gatewayListener = gatewayListener;

        BuildTabPanels();
        WireEvents();
        SelectTab(0); // General tab
        _viewModel.LoadConnections();
        RebuildConnectionList();
    }

    private void WireEvents()
    {
        var newBtn = this.FindControl<Button>("NewConnectionBtn");
        var deleteBtn = this.FindControl<Button>("DeleteBtn");
        var cancelBtn = this.FindControl<Button>("CancelBtn");
        var saveBtn = this.FindControl<Button>("SaveBtn");
        var connectBtn = this.FindControl<Button>("ConnectBtn");
        var searchBox = this.FindControl<TextBox>("SearchBox");
        var listBox = this.FindControl<ListBox>("ConnectionsListBox");

        var generalTabBtn = this.FindControl<Button>("GeneralTabBtn");
        var protocolTabBtn = this.FindControl<Button>("ProtocolTabBtn");
        var terminalTabBtn = this.FindControl<Button>("TerminalTabBtn");
        var keyboardTabBtn = this.FindControl<Button>("KeyboardTabBtn");
        var scriptsTabBtn = this.FindControl<Button>("ScriptsTabBtn");

        if (newBtn != null) newBtn.Click += (_, _) => OnNewConnection();
        if (deleteBtn != null) deleteBtn.Click += async (_, _) => await OnDeleteClick();
        if (cancelBtn != null) cancelBtn.Click += (_, _) => Close(null);
        if (saveBtn != null) saveBtn.Click += async (_, _) => await OnSaveClick();
        if (connectBtn != null) connectBtn.Click += async (_, _) => await OnConnectClick();

        if (searchBox != null)
        {
            searchBox.TextChanged += (_, _) =>
            {
                _viewModel.SearchText = searchBox.Text ?? "";
                RebuildConnectionList();
            };
        }

        if (listBox != null)
        {
            listBox.SelectionChanged += OnListSelectionChanged;
            listBox.DoubleTapped += async (_, _) => await OnConnectClick();
            listBox.ItemTemplate = CreateConnectionItemTemplate();
        }

        if (generalTabBtn != null) generalTabBtn.Click += (_, _) => SelectTab(0);
        if (protocolTabBtn != null) protocolTabBtn.Click += (_, _) => SelectTab(1);
        if (terminalTabBtn != null) terminalTabBtn.Click += (_, _) => SelectTab(2);
        if (keyboardTabBtn != null) keyboardTabBtn.Click += (_, _) => SelectTab(3);
        if (scriptsTabBtn != null) scriptsTabBtn.Click += (_, _) => SelectTab(4);
        var printerTabBtn = this.FindControl<Button>("PrinterTabBtn");
        if (printerTabBtn != null) printerTabBtn.Click += (_, _) => SelectTab(5);
        var autoRepliesTabBtn = this.FindControl<Button>("AutoRepliesTabBtn");
        if (autoRepliesTabBtn != null) autoRepliesTabBtn.Click += (_, _) => SelectTab(6);

        // Dirty tracking => update save button
        _viewModel.CurrentProfile.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ConnectionProfileViewModel.Protocol) ||
                args.PropertyName == nameof(ConnectionProfileViewModel.EmulatorType))
            {
                UpdatePrinterAssociateVisible();
                UpdateLinePrinterVisible();
                UpdateGraphicsBoardCheck();
                UpdatePrinterModeCombo();
            }
            if (args.PropertyName == nameof(ConnectionProfileViewModel.CanSave) ||
                args.PropertyName == nameof(ConnectionProfileViewModel.IsDirty))
            {
                var btn = this.FindControl<Button>("SaveBtn");
                if (btn != null) btn.IsEnabled = _viewModel.CurrentProfile.CanSave;
            }
        };
    }

    #region Tab Panel Building

    private void BuildTabPanels()
    {
        // General tab
        _generalPanel = new StackPanel { Spacing = 16 };
        _generalPanel.Children.Add(CreateLabeledTextBox("Connection Name", out _nameBox, "Enter connection name..."));

        // Protocol radio buttons
        var protocolLabel = new TextBlock
        {
            Text = "Protocol",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold
        };
        var protocolPanel = new StackPanel { Spacing = 4 };
        protocolPanel.Children.Add(protocolLabel);

        // A wrapping row: with the Line printer button (29 November 2026) the seven buttons no
        // longer fit one line of the dialog, and a plain row cut "OPCOM Sim" off at the edge (seen
        // in the rendered manage-connections-line-printer-general.png). Each button carries its
        // own gap, since the panel has no spacing of its own.
        var radioPanel = new WrapPanel { Name = "ProtocolRadioPanel", Orientation = Orientation.Horizontal };
        _telnetRadio = new RadioButton { Content = "Telnet", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13, IsChecked = true };
        _sshRadio = new RadioButton { Content = "SSH", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13 };
        _serialRadio = new RadioButton { Content = "Serial", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13 };
        _gatewayRadio = new RadioButton { Content = "Gateway", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13 };
        _opcomSimRadio = new RadioButton { Name = "OpcomSimRadio", Content = "OPCOM Sim", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13 };

        // TN3270 (Ronny, 22 November 2026: "in the Manage connections there is no 3270 support").
        // Host and port like telnet; the terminal is always the IBM 3278 model 2.
        _tn3270Radio = new RadioButton { Content = "TN3270", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13 };
        radioPanel.Children.Add(_telnetRadio);
        radioPanel.Children.Add(_sshRadio);
        radioPanel.Children.Add(_tn3270Radio);

        // A Hercules 1403/3211 line printer whose output is a socket (docs\spec\IBM3270\LINE-PRINTER.md).
        // Not offered for a new connection: the line printer is a setting of a TN3270 connection,
        // on the Printer tab (Ronny, 14 December 2026). SetProtocolRadio shows the button only for
        // a connection already saved with this protocol (an older one, or CONNSAVE
        // protocol=lineprinter), which would otherwise open here as Telnet.
        _linePrinterRadio = new RadioButton { Name = "LinePrinterRadio", Content = "Line printer", GroupName = "Protocol", Foreground = TextPrimary, FontSize = 13, IsVisible = false };
        radioPanel.Children.Add(_linePrinterRadio);
        radioPanel.Children.Add(_serialRadio);
        radioPanel.Children.Add(_gatewayRadio);
        radioPanel.Children.Add(_opcomSimRadio);
        for (int i = 0; i < radioPanel.Children.Count; i++)
        {
            radioPanel.Children[i].Margin = new Thickness(0, 0, 16, 4);
        }

        protocolPanel.Children.Add(radioPanel);
        _generalPanel.Children.Add(protocolPanel);

        if (_nameBox != null)
        {
            _nameBox.TextChanged += (_, _) => _viewModel.CurrentProfile.Name = _nameBox.Text ?? "";
        }

        // Each radio button writes the protocol's one stored spelling, the same one CONNSAVE
        // stores (ConnectionFactory.ProtocolName, BUGS.md B25).
        _telnetRadio.IsCheckedChanged += (_, _) => { if (_telnetRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.Telnet)); };
        _sshRadio.IsCheckedChanged += (_, _) => { if (_sshRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.SSH)); };
        _serialRadio.IsCheckedChanged += (_, _) => { if (_serialRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.Serial)); };
        _gatewayRadio.IsCheckedChanged += (_, _) => { if (_gatewayRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.Gateway)); };
        _opcomSimRadio.IsCheckedChanged += (_, _) => { if (_opcomSimRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.OpcomSimulator)); };
        _tn3270Radio.IsCheckedChanged += (_, _) => { if (_tn3270Radio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.TN3270)); };
        _linePrinterRadio.IsCheckedChanged += (_, _) => { if (_linePrinterRadio.IsChecked == true) OnProtocolRadioChanged(ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.LinePrinter)); };

        // Protocol tab
        _protocolPanel = new StackPanel { Spacing = 16 };
        BuildProtocolSubPanels();

        // Terminal tab
        _terminalPanel = new StackPanel { Spacing = 16 };
        // The list comes from the FACTORY, which is the thing that has to build whatever is picked.
        // It used to be three names typed in here, so every terminal added since - the VT52, VT102,
        // VT220, VT240, VT340, VT420, both xterms, the TDV1200 and the TEK4014 - existed, passed
        // its tests, and could not be chosen for a connection by anybody. A hardcoded copy of a
        // list that lives somewhere else is a promise to update two places forever.
        _terminalPanel.Children.Add(CreateLabeledComboBox("Terminal Type", out _emulatorCombo,
            RetroTerm.Core.Configuration.EmulatorFactory.AvailableEmulators));
        // The sizes follow the terminal (TerminalSizeChoices, Ronny 23 November 2026): a 3278
        // lists its four models, a terminal that follows the window takes any size typed in, and
        // every other terminal shows its one screen. RefreshSizeBox fills it.
        _terminalPanel.Children.Add(CreateLabeledComboBox("Terminal Size", out _sizeCombo,
            TerminalSizeChoices.AnySizeShortcuts));
        if (_sizeCombo != null) _sizeCombo.Name = "SizeCombo";
        _sizeProblem = new TextBlock
        {
            Name = "SizeProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        _terminalPanel.Children.Add(_sizeProblem);
        if (_emulatorCombo != null) _emulatorCombo.Name = "EmulatorCombo";
        // Straight after the size, because it says what that size MEANS: off, the connection keeps
        // it; on, the window decides the columns and rows and the host is told each new size.
        // Shown only for a terminal whose size the host can be told (Ronny, 24 November 2026:
        // "for 3270, the size is a setting"), never for a 3278 or a fixed-size TDV - the rule is
        // TerminalSizeChoices.OffersAutoResize, the same one CONNECT, CONNSAVE and terminal_open
        // apply to auto_resize. It replaced the three-way "Screen Size Mode" dropdown.
        _autoResizeCheck = new CheckBox
        {
            Name = "AutoResizeCheck",
            Content = "Auto resize (the window sets columns and rows, and the host is told)",
            Foreground = TextPrimary,
            FontSize = 13,
        };
        ToolTip.SetTip(_autoResizeCheck,
            "On: resizing the window changes the terminal's columns and rows and tells the host (telnet NAWS, SSH window-change). Off: the size above is kept.");
        _terminalPanel.Children.Add(_autoResizeCheck);

        // The font (Ronny, 29 November 2026): the fonts the terminal offers, its default first
        // (TerminalFontChoices, the rule CONNECT, CONNSAVE and terminal_open use too).
        // RefreshFontBox fills it whenever the terminal changes.
        _terminalPanel.Children.Add(CreateLabeledComboBox("Font", out _fontCombo, TerminalFontChoices.Offered(null)));
        if (_fontCombo != null)
        {
            _fontCombo.Name = "FontCombo";
            ToolTip.SetTip(_fontCombo, "The font the screen is drawn in. A 3270's line 25 keeps IBM's own symbols in either font.");
            _fontCombo.SelectionChanged += async (_, _) =>
            {
                if (_refreshingFontBox || _suppressSelectionChange || _fontCombo.SelectedItem is not string font) return;

                // The last entry opens a file picker; a font loaded there is selected, anything
                // else puts the box back on the connection's font.
                if (string.Equals(font, LoadFontFileText, StringComparison.Ordinal))
                {
                    await PickFontFileAsync();
                    return;
                }

                // The terminal's default is stored as no choice (null), the way every other box
                // stores its first entry, so a connection follows the default if it ever changes.
                var profile = _viewModel.CurrentProfile;
                profile.Font = string.Equals(font, TerminalFontChoices.DefaultFor(profile.EmulatorType), StringComparison.Ordinal)
                    ? null
                    : font;
                RefreshFontSizeBox();
            };
        }

        // The size (Ronny, 30 November 2026): empty is the default. Off for the dot fonts, with
        // the reason under it.
        var sizeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        sizeRow.Children.Add(new TextBlock { Text = "Font size:", Foreground = TextPrimary, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        _fontSizeBox = new TextBox { Name = "FontSizeBox", Width = 80, PlaceholderText = TerminalFontChoices.DefaultSize.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        _fontSizeBox.PropertyChanged += (_, e) =>
        {
            // TextChanged does not fire on a programmatic set; TextProperty does.
            if (e.Property == TextBox.TextProperty && !_refreshingFontBox && !_suppressSelectionChange) OnFontSizeTyped();
        };
        sizeRow.Children.Add(_fontSizeBox);
        _terminalPanel.Children.Add(sizeRow);
        _fontNote = new TextBlock { Name = "FontNote", FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrushes.Get("WarningBrush"), IsVisible = false };
        _terminalPanel.Children.Add(_fontNote);

        _terminalPanel.Children.Add(CreateLabeledComboBox("Language", out _languageCombo,
            RetroTerm.Core.Terminal.Emulators.TDV.TDVLanguageOptions.DisplayNames()));

        // TDV 2200 graphics board fitted (Ronny, 5 December 2026): on by default, so NOTIS-BG gets
        // the board's answer; unticked, the terminal behaves as one without it. Shown only for a
        // TDV 2200. Stored as null when ticked, so older saved connections count as fitted.
        _graphicsBoardCheck = new CheckBox
        {
            Name = "GraphicsBoardCheck",
            Content = "Graphics board fitted (answers NOTIS-BG's graphics question)",
            Foreground = TextPrimary,
            FontSize = 13,
            IsChecked = true,
            IsVisible = false,
        };
        _graphicsBoardCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.Tdv2200GraphicsBoardFitted = _graphicsBoardCheck.IsChecked == true ? null : false;
        };
        _terminalPanel.Children.Add(_graphicsBoardCheck);

        // TDV 2215 Printer Mode (Ronny, 20 December 2026): the set-up switch PM, what the PRINT
        // key does. Shown only for a TDV 2215. The default, Local/Remote, is stored as null.
        _printerModePanel = CreateLabeledComboBox("Printer Mode (PRINT key)", out _printerModeCombo,
            CopyOf(RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.DisplayNames));
        _printerModePanel.Name = "PrinterModePanel";
        _printerModePanel.IsVisible = false;
        _printerModeCombo!.Name = "PrinterModeCombo";
        _printerModeCombo.Width = 480;
        _printerModeCombo.SelectionChanged += (_, _) =>
        {
            if (_suppressSelectionChange || _printerModeCombo.SelectedIndex < 0) return;
            var mode = (RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterMode)_printerModeCombo.SelectedIndex;
            _viewModel.CurrentProfile.Tdv2215PrinterMode = mode == RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterMode.LocalRemote
                ? null
                : RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.Name(mode);
        };
        _terminalPanel.Children.Add(_printerModePanel);

        // Terminal colours: a list (Default, the built-in presets, the user's saved presets, Custom...),
        // a swatch showing the result, and the single-phosphor switch, which applies to any colours.
        {
            _terminalPanel.Children.Add(CreateLabeledComboBox("Terminal Color", out _colorPresetCombo, BuildColourItems()));
            if (_colorPresetCombo != null)
            {
                // Named so the headless tests can find it. A 3270 lists its colour schemes here.
                _colorPresetCombo.Name = "ColourCombo";
            }

            _colourSwatchText = new TextBlock
            {
                Text = "Sample text  0123456789",
                FontSize = 13,
                FontFamily = new FontFamily(RetroTerm.Desktop.Rendering.SystemFontRenderer.DefaultFontFamily),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _colourSwatch = new Border
            {
                Width = 200,
                Padding = new Thickness(8, 4),
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = BorderDark,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = _colourSwatchText,
            };
            // The list shows "Custom..." for colours that match no preset, and selecting an entry
            // that is already selected does nothing - so the swatch is the way back into the picker.
            _colourSwatch.Cursor = new Cursor(StandardCursorType.Hand);
            ToolTip.SetTip(_colourSwatch, "Click to choose custom colours");
            _colourSwatch.PointerPressed += async (_, _) => await EditColoursAsync(restoreOnCancel: null);
            _terminalPanel.Children.Add(_colourSwatch);

            _colourWarning = new TextBlock
            {
                Name = "ColourWarning",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrushes.Get("WarningBrush"),
                IsVisible = false,
            };
            _terminalPanel.Children.Add(_colourWarning);

            _singlePhosphorCheck = new CheckBox
            {
                Content = "Single phosphor   (draw the ANSI colours as brightnesses of the text colour, like a one-colour CRT)",
                Foreground = TextPrimary,
                FontSize = 13,
            };
            _singlePhosphorCheck.IsCheckedChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;
                _viewModel.CurrentProfile.SinglePhosphor = _singlePhosphorCheck.IsChecked == true;
            };
            _terminalPanel.Children.Add(_singlePhosphorCheck);
        }

        if (_emulatorCombo != null)
        {
            _emulatorCombo.SelectionChanged += (_, _) =>
            {
                // A 3270 display family (IBM-3278, IBM-3279, ...): the size box picks the model.
                // Picking a family keeps the model number where the family has it
                // (TerminalSizeChoices.DisplayForFamily), so a load that selects the saved
                // display's family writes back the same display.
                if (_emulatorCombo.SelectedItem is string emu)
                {
                    string? family = ConnectionFactory.Ibm3270FamilyOf(emu);
                    if (family != null && family == emu)
                    {
                        string display = TerminalSizeChoices.DisplayForFamily(family, _viewModel.CurrentProfile.EmulatorType);
                        if (!string.Equals(display, _viewModel.CurrentProfile.EmulatorType, StringComparison.Ordinal))
                        {
                            _viewModel.CurrentProfile.EmulatorType = display;
                        }

                        RefreshSizeBox();
                        return;
                    }

                    _viewModel.CurrentProfile.EmulatorType = emu;
                    RefreshSizeBox();
                }
            };
        }
        if (_sizeCombo != null)
        {
            _sizeCombo.SelectionChanged += (_, _) =>
            {
                if (_refreshingSizeBox || _sizeCombo.SelectedItem is not string size) return;
                string? model = TerminalSizeChoices.ModelFor(size, _viewModel.CurrentProfile.EmulatorType ?? string.Empty);
                if (model != null)
                    _viewModel.CurrentProfile.EmulatorType = model;
                else if (TerminalSizeChoices.TryParse(size, out int columns, out int rows))
                    _viewModel.CurrentProfile.Size = TerminalSizeChoices.Format(columns, rows);
            };
            // A typed size (only possible where the box is editable): kept when it is a size, held
            // to the limits in TerminalSizeChoices.TryParse; anything else leaves the stored size.
            // Watched through the property, because TextChanged does not fire on a set from code.
            // On a 3278 the typed size is a screen larger than the model's, held to the emulator's
            // own limits (TerminalSizeChoices.Read3278Size); a refusal is shown under the box and
            // the stored screen stays as it was.
            _sizeCombo.PropertyChanged += (_, e) =>
            {
                if (e.Property != ComboBox.TextProperty || _refreshingSizeBox || !_sizeCombo.IsEditable) return;
                var profile = _viewModel.CurrentProfile;
                if (TerminalSizeChoices.Is3270Display(profile.EmulatorType))
                {
                    string? problem = TerminalSizeChoices.Read3278Size(_sizeCombo.Text, profile.EmulatorType, out string model, out string? screen);
                    ShowSizeProblem(problem);
                    if (problem == null)
                    {
                        // The model first: setting it clears the larger screen, which then goes back.
                        profile.EmulatorType = model;
                        profile.Ibm3270ScreenSize = screen;
                    }
                    return;
                }
                if (TerminalSizeChoices.TryParse(_sizeCombo.Text, out int columns, out int rows))
                    profile.Size = TerminalSizeChoices.Format(columns, rows);
            };
        }
        if (_autoResizeCheck != null)
        {
            _autoResizeCheck.IsCheckedChanged += (_, _) =>
            {
                // Only a click writes the setting: a load sets the box through RefreshAutoResizeBox
                // with this guard up, so an untouched connection stays null (the terminal's default).
                if (_refreshingAutoResizeBox) return;
                _viewModel.CurrentProfile.AutoResize = _autoResizeCheck.IsChecked == true;
            };
        }
        if (_languageCombo != null)
        {
            _languageCombo.SelectionChanged += (_, _) =>
            {
                if (_languageCombo.SelectedItem is string lang)
                    _viewModel.CurrentProfile.Language = lang;
            };
        }
        if (_colorPresetCombo != null)
        {
            _colorPresetCombo.SelectionChanged += async (_, _) =>
            {
                if (_suppressSelectionChange) return;
                if (_colorPresetCombo.SelectedItem is not string item) return;
                var profile = _viewModel.CurrentProfile;

                // A 3270 chooses a colour scheme, not a pair (Ronny, 30 November 2026).
                if (Is3270Profile(profile))
                {
                    await ChooseColourSchemeAsync(profile, item);
                    return;
                }

                if (item == DefaultColourItem)
                {
                    // No colours saved: the connection follows the Preferences default or the theme.
                    profile.ForegroundColor = "";
                    profile.BackgroundColor = "";
                    profile.ColourScheme = null;
                    _missingSchemeNote = null;
                    _lastColourItem = item;
                }
                else if (item == CustomColourItem)
                {
                    await EditColoursAsync(restoreOnCancel: _lastColourItem ?? DefaultColourItem);
                    return;
                }
                else
                {
                    // A scheme, built-in or the user's own: its two colours are saved too, so the
                    // connection keeps them if the scheme is ever deleted.
                    ColourScheme? scheme = ColourSchemeCatalogue.Find(ColourSchemeFamily.Text, item, _schemeStore);
                    if (scheme != null)
                    {
                        profile.ForegroundColor = scheme.Foreground;
                        profile.BackgroundColor = scheme.Background;
                        profile.ColourScheme = scheme.Name;
                    }

                    _missingSchemeNote = null;
                    _lastColourItem = item;
                }

                RefreshColourPreview(profile);
            };
        }

        // Keyboard tab: what the keys send, line endings, local echo
        BuildKeyboardPanel();

        // Scripts tab: connection event hooks
        BuildScriptsPanel();
        BuildPrinterPanel();
        BuildAutoRepliesPanel();
    }

    /// <summary>
    /// Automatic Replies tab: the connection's rules (text on the screen, then a typed answer) in
    /// the same grid and editor as Connection, Automatic Replies, so they can be set up before the
    /// connection is ever opened. A change goes into the form at once and is kept by Save, like
    /// every other tab.
    /// </summary>
    private void BuildAutoRepliesPanel()
    {
        _autoRepliesPanel = new StackPanel { Spacing = 12 };

        var intro = new TextBlock
        {
            Text = "When a rule's text appears on the screen, its reply is typed for you (a login prompt, a --More-- pager). "
                 + "These rules are put on every tab opened from this connection. Save keeps them with the connection.",
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
        };
        intro[!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("SecondaryTextBrush");
        _autoRepliesPanel.Children.Add(intro);

        // A fixed height: the tabs scroll, and a grid in a scrolling panel would otherwise be given
        // all the height it asks for and draw every row with no scroll bar of its own.
        _autoReplyEditor = new AutoReplyEditor { Name = "AutoReplyEditor", Height = 400 };
        _autoReplyEditor.RulesChanged += text =>
        {
            if (_loadingAutoReplies) return;
            _viewModel.CurrentProfile.SetAutoReplies(_autoReplyEditor.CurrentRules());
            if (_autoReplyStatus != null) _autoReplyStatus.Text = text;
        };
        _autoRepliesPanel.Children.Add(_autoReplyEditor);

        _autoReplyStatus = new TextBlock { Name = "AutoReplyStatus", FontSize = 12, TextWrapping = TextWrapping.Wrap };
        _autoReplyStatus[!TextBlock.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("SecondaryTextBrush");
        _autoRepliesPanel.Children.Add(_autoReplyStatus);
    }

    /// <summary>
    /// Shows the form's connection's rules on the Automatic Replies tab, with the script library's
    /// names for the script box (read again each time: scripts may have been added meanwhile).
    /// </summary>
    private void LoadAutoRepliesIntoForm()
    {
        if (_autoReplyEditor == null) return;
        IReadOnlyList<string> scripts;
        try
        {
            scripts = RetroTerm.Core.Scripting.ScriptLibrary.CreateDefault().List();
        }
        catch (Exception ex)
        {
            // An unreadable scripts folder leaves the script box empty and says why; the rules work.
            scripts = Array.Empty<string>();
            if (_autoReplyStatus != null) _autoReplyStatus.Text = "The script library could not be read: " + ex.Message;
        }

        _loadingAutoReplies = true;
        try
        {
            _autoReplyEditor.Load(_viewModel.CurrentProfile.AutoReplies, scripts);
        }
        finally
        {
            _loadingAutoReplies = false;
        }
    }

    /// <summary>
    /// The Automatic Replies tab's editor (for tests).
    /// </summary>
    internal AutoReplyEditor? AutoReplyEditorForTesting => _autoReplyEditor;

    /// <summary>
    /// Shows the Automatic Replies tab.
    /// </summary>
    internal void ShowAutoRepliesTabForTesting() => SelectTab(6);

    /// <summary>
    /// Saves the form as the Save button does (for tests).
    /// </summary>
    /// <returns>
    /// The save.
    /// </returns>
    internal Task SaveForTesting() => OnSaveClick();

    /// <summary>
    /// Keyboard tab: what Backspace and Delete send, how line endings are handled in each
    /// direction, and whether this terminal echoes what is typed.
    /// </summary>
    /// <remarks>
    /// <para><b>Per connection rather than in Preferences</b></para>
    /// Every one of these is a property of the HOST, not of the keyboard or of the person. A
    /// SINTRAN line and a Unix login want opposite answers to the DEL question and to local echo,
    /// and both are commonly open in this window at once. A single global setting would be wrong
    /// for one of them at all times.
    /// <para><b>The defaults change nothing</b></para>
    /// Both DEL boxes start clear, transmit starts at CR and receive at AUTO, which is what every
    /// connection did before this tab existed - so opening an old connection and pressing Save
    /// cannot alter how it behaves.
    /// </remarks>
    private void BuildKeyboardPanel()
    {
        _keyboardPanel = new StackPanel { Spacing = 16 };

        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "What the keys send and how line endings are handled. These belong to the host, "
                + "not to your keyboard, so they are saved with this connection.",
            Foreground = TextSecondary,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });

        // ── Transmit DEL by ────────────────────────────────────────
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "Transmit DEL (0x7F) by:",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 8, 0, 0)
        });

        // There was a "Backspace key" box here until 19 December 2026. Removed everywhere on
        // Ronny's word: the terminal type decides what Backspace sends (DEL on a TDV, by the
        // shared PC key map ndterm and RetroCore follow too; BS on a VT).

        _deleteSendsDelCheck = new CheckBox
        {
            Content = "Delete key   (otherwise it sends this terminal's own sequence)",
            Foreground = TextPrimary,
            FontSize = 13
        };
        _deleteSendsDelCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.DeleteSendsDel = _deleteSendsDelCheck.IsChecked == true;
        };
        _keyboardPanel.Children.Add(_deleteSendsDelCheck);

        // ── New-line ───────────────────────────────────────────────
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "New-line",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 12, 0, 0)
        });

        _keyboardPanel.Children.Add(CreateLabeledComboBox("Receive — how an incoming line ending is read",
            out _newLineReceiveCombo, ConnectionFactory.NewLineModes.ReceiveChoices));
        _keyboardPanel.Children.Add(CreateLabeledComboBox("Transmit — what the Enter key sends",
            out _newLineTransmitCombo, ConnectionFactory.NewLineModes.TransmitChoices));

        if (_newLineReceiveCombo != null)
        {
            _newLineReceiveCombo.SelectionChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;
                if (_newLineReceiveCombo.SelectedItem is string mode)
                    _viewModel.CurrentProfile.NewLineReceive = mode;
            };
        }
        if (_newLineTransmitCombo != null)
        {
            _newLineTransmitCombo.SelectionChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;
                if (_newLineTransmitCombo.SelectedItem is string mode)
                    _viewModel.CurrentProfile.NewLineTransmit = mode;
            };
        }

        // ── Local echo ─────────────────────────────────────────────
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "Local echo",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 12, 0, 0)
        });

        _localEchoCheck = new CheckBox
        {
            Content = "Echo what I type on this screen   (for a host that does not echo)",
            Foreground = TextPrimary,
            FontSize = 13
        };
        _localEchoCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.LocalEcho = _localEchoCheck.IsChecked == true;
        };
        _keyboardPanel.Children.Add(_localEchoCheck);

        // ── 3270 code page ─────────────────────────────────────────
        // Item 0 is "not chosen", which leaves the terminal on 037; then every base page, in
        // RetroIO's order. Only a TN3270 connection uses it; every other terminal ignores it.
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "IBM 3270 code page (decides what the host's characters show as, and what typed ones are sent as):",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        });
        _codePageCombo = new ComboBox { Name = "CodePageCombo", MinWidth = 280 };
        _codePageCombo.Items.Add("Terminal's default (037 USA, Canada)");
        IReadOnlyList<RetroIO.Protocols.Tn3270.CodePage> pages = RetroIO.Protocols.Tn3270.CodePage.All;
        for (int i = 0; i < pages.Count; i++)
        {
            _codePageCombo.Items.Add(pages[i].Number.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + pages[i].Name);
        }

        _codePageCombo.SelectedIndex = 0;
        _codePageCombo.SelectionChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            int index = _codePageCombo.SelectedIndex;
            _viewModel.CurrentProfile.CodePage = index <= 0 ? null : RetroIO.Protocols.Tn3270.CodePage.All[index - 1].Number;
        };
        _keyboardPanel.Children.Add(_codePageCombo);

        // What a double click does on a 3270 screen (Ronny, 23 November 2026: a setting per
        // connection). The first entry is the terminal's default.
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "IBM 3270 double click:",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        });
        _doubleClickCombo = new ComboBox { Name = "DoubleClickCombo", MinWidth = 280 };
        _doubleClickCombo.Items.Add(DoubleClickPressesEnterText);
        _doubleClickCombo.Items.Add(DoubleClickSelectsWordText);
        _doubleClickCombo.SelectedIndex = 0;
        _doubleClickCombo.SelectionChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.DoubleClickPressesEnter = _doubleClickCombo.SelectedIndex == 1 ? false : null;
        };
        _keyboardPanel.Children.Add(_doubleClickCombo);

        // The 3270 key map (Ronny, 30 November 2026): which PC key presses which 3270 key.
        // The first entry is RetroTerm default, stored as no choice (null). Maps are made and
        // changed in Preferences, 3270 key maps.
        _keyboardPanel.Children.Add(new TextBlock
        {
            Text = "IBM 3270 key map (which PC key presses which 3270 key; make your own in Preferences):",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        });
        _keyMapCombo = new ComboBox { Name = "KeyMapCombo", MinWidth = 280 };
        _keyMapCombo.ItemsSource = Ibm3270KeyMaps.Names(_keyMapStore);
        _keyMapCombo.SelectedIndex = 0;
        _keyMapCombo.SelectionChanged += (_, _) =>
        {
            if (_suppressSelectionChange || _keyMapCombo.SelectedItem is not string name) return;
            _viewModel.CurrentProfile.KeyMap = string.Equals(name, Ibm3270KeyMaps.RetroTermDefaultName, StringComparison.Ordinal) ? null : name;
        };
        _keyboardPanel.Children.Add(_keyMapCombo);
    }

    /// <summary>
    /// Shows a connection's key map in the key map box, the list read again so a map made in
    /// Preferences since shows. A map that is gone shows as RetroTerm default, which is what the
    /// tab uses (Ibm3270KeyMaps.Choose).
    /// </summary>
    /// <param name="profile">
    /// The connection.
    /// </param>
    private void RefreshKeyMapBox(ConnectionProfileViewModel profile)
    {
        if (_keyMapCombo == null) return;
        _keyMapCombo.ItemsSource = Ibm3270KeyMaps.Names(_keyMapStore);
        _keyMapCombo.SelectedItem = Ibm3270KeyMaps.Choose(profile.KeyMap, _keyMapStore).Name;
    }

    /// <summary>
    /// The double-click box's entry for moving the cursor and pressing Enter (the default).
    /// </summary>
    public const string DoubleClickPressesEnterText = "Move the cursor there and press Enter (as tnz)";

    /// <summary>
    /// The double-click box's entry for selecting the word.
    /// </summary>
    public const string DoubleClickSelectsWordText = "Select the word (as wc3270 and x3270)";

    /// <summary>
    /// Scripts tab: pick a library script to run on connect (auto-login) and one to
    /// run when the line DROPS (auto-reconnect). Same settings as CONNSAVE's
    /// onconnect=/ondisconnect= — this is just the clickable way to set them.
    /// </summary>
    private void BuildScriptsPanel()
    {
        _scriptsPanel = new StackPanel { Spacing = 16 };

        var scriptNames = LoadScriptNamesWithNone();

        _scriptsPanel.Children.Add(new TextBlock
        {
            Text = $"Scripts from the library ({RetroTerm.Core.Storage.DataFolders.InSettings("scripts")}) can run automatically " +
                   "on connection events. Manage them in View → Script Editor.",
            Foreground = TextSecondary,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap
        });

        _scriptsPanel.Children.Add(CreateLabeledComboBox("On connect — runs right after the connection is established (auto-login)",
            out _onConnectCombo, scriptNames));
        _scriptsPanel.Children.Add(CreateLabeledComboBox("On disconnect — runs when the line DROPS (never on a deliberate disconnect)",
            out _onDisconnectCombo, scriptNames));

        if (_onConnectCombo != null)
        {
            _onConnectCombo.Width = 280;
            _onConnectCombo.SelectionChanged += (_, _) =>
            {
                var name = _onConnectCombo.SelectedItem as string;
                _viewModel.CurrentProfile.OnConnectScript = name == null || name == NoScript ? null : name;
            };
        }
        if (_onDisconnectCombo != null)
        {
            _onDisconnectCombo.Width = 280;
            _onDisconnectCombo.SelectionChanged += (_, _) =>
            {
                var name = _onDisconnectCombo.SelectedItem as string;
                _viewModel.CurrentProfile.OnDisconnectScript = name == null || name == NoScript ? null : name;
            };
        }
    }

    /// <summary>
    /// Printer tab: what an IBM 3287 printer connection (terminal type IBM-3287-1 on TN3270) does
    /// with each print job. Ignored by every other terminal.
    /// </summary>
    private void BuildPrinterPanel()
    {
        _printerPanel = new StackPanel { Spacing = 16 };

        _printerPanel.Children.Add(new TextBlock
        {
            Text = "For an IBM 3287 printer connection (TN3270, terminal type " + ConnectionFactory.Ibm3287 + ") " +
                   "and the IBM 1403 line printer of a TN3270 display connection. " +
                   "Each print job becomes one file in the output folder.",
            Foreground = TextSecondary,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap
        });

        BuildLinePrinterPanel();

        // Every connection, not only printers: any tab can print its screen (View, Print Screen
        // to PDF; PRINTSCREEN), and this says what happens once the PDF is made (Ronny, 30
        // November 2026). Ask, the first entry, is stored as nothing.
        _printerPanel.Children.Add(CreateLabeledComboBox("After a print PDF is made (every connection)", out _printActionCombo, ConnectionFactory.PrintActions.Labels));
        if (_printActionCombo != null)
        {
            _printActionCombo.Name = "PrintActionCombo";
            _printActionCombo.MinWidth = 280;
            _printActionCombo.SelectionChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;
                int index = _printActionCombo.SelectedIndex;
                _viewModel.CurrentProfile.PrintAction = index <= 0 ? null : ConnectionFactory.PrintActions.Choices[index];
            };
        }

        _printerPanel.Children.Add(CreateLabeledComboBox("Output", out _printerOutputCombo, new[] { PrinterOutputTextText, PrinterOutputPdfText, PrinterOutputPrinterText }));
        if (_printerOutputCombo != null)
        {
            _printerOutputCombo.Name = "PrinterOutputCombo";
            _printerOutputCombo.MinWidth = 280;
            _printerOutputCombo.SelectionChanged += (_, _) =>
            {
                UpdatePrinterDeleteEnabled();
                if (_suppressSelectionChange) return;
                int index = _printerOutputCombo.SelectedIndex;
                _viewModel.CurrentProfile.PrinterOutput = index <= 0 ? null : ConnectionFactory.PrinterOutputs.Choices[index];
            };
        }

        _printerPanel.Children.Add(CreateLabeledTextBox("Output folder (empty: " + RetroTerm.Core.Terminal.Printing.PrintJobFiles.DefaultFolderWords + ")", out _printerFolderBox));
        if (_printerFolderBox != null)
        {
            _printerFolderBox.Name = "PrinterFolderBox";

            // Watched through the property, because TextChanged does not fire on a set from code.
            _printerFolderBox.PropertyChanged += (_, e) =>
            {
                if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
                string text = _printerFolderBox.Text ?? "";
                _viewModel.CurrentProfile.PrinterFolder = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            };
        }

        _printerDeletePdfCheck = new CheckBox
        {
            Name = "PrinterDeletePdfCheck",
            Content = "Delete the PDF after printing",
            Foreground = TextPrimary,
            FontSize = 13,
            IsEnabled = false,
        };
        _printerDeletePdfCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.PrinterDeletePdf = _printerDeletePdfCheck.IsChecked == true ? true : null;
        };
        _printerPanel.Children.Add(_printerDeletePdfCheck);

        _printerPanel.Children.Add(CreateLabeledTextBox("Seconds with no data that end a print job (0: never)", out _printerQuietBox,
            RetroTerm.Ibm3270.Ibm3287PrinterEmulator.DefaultQuietSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (_printerQuietBox != null)
        {
            _printerQuietBox.Name = "PrinterQuietBox";
            _printerQuietBox.Width = 120;
            _printerQuietBox.HorizontalAlignment = HorizontalAlignment.Left;
            _printerQuietBox.PropertyChanged += (_, e) =>
            {
                if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
                string text = (_printerQuietBox.Text ?? "").Trim();
                if (text.Length == 0)
                {
                    _viewModel.CurrentProfile.PrinterQuietSeconds = null;
                }
                else if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int seconds))
                {
                    _viewModel.CurrentProfile.PrinterQuietSeconds = seconds;
                }

                // Anything else is not a number of seconds; the stored value stays as it was.
            };
        }

        // PDF sheets (Ronny, 23 November 2026). Both only change the PDF, never the text file.
        _printerPanel.Children.Add(CreateLabeledTextBox("PDF lines per page (empty: a new sheet only on a form feed; TK5 needs 56)", out _printerLinesPerPageBox));
        if (_printerLinesPerPageBox != null)
        {
            _printerLinesPerPageBox.Name = "PrinterLinesPerPageBox";
            _printerLinesPerPageBox.Width = 120;
            _printerLinesPerPageBox.HorizontalAlignment = HorizontalAlignment.Left;
            _printerLinesPerPageBox.PropertyChanged += (_, e) =>
            {
                if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
                string text = (_printerLinesPerPageBox.Text ?? "").Trim();
                if (text.Length == 0)
                {
                    _viewModel.CurrentProfile.PrinterLinesPerPage = null;
                }
                else if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int lines) && lines > 0)
                {
                    _viewModel.CurrentProfile.PrinterLinesPerPage = lines;
                }

                // Anything else (0, letters) is not a number of lines; the stored value stays as it was.
            };
        }

        // The partner display (CONNSAVE printer_associate, RFC 2355 section 7.1.1 ASSOCIATE).
        // Only a 3287 over TN3270 asks for one, so the box is shown only for that connection
        // (UpdatePrinterAssociateVisible). A refused name is said under the box, the way the
        // Terminal tab's size box does, and the stored name stays as it was.
        _printerAssociatePanel = new StackPanel { Spacing = 4, IsVisible = false };
        _printerAssociatePanel.Children.Add(CreateLabeledTextBox("Partner display LU (TN3270E ASSOCIATE; empty: any printer the host gives)", out _printerAssociateBox));
        _printerAssociateProblem = new TextBlock
        {
            Name = "PrinterAssociateProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        _printerAssociatePanel.Children.Add(_printerAssociateProblem);
        _printerAssociatePanel.Name = "PrinterAssociatePanel";
        if (_printerAssociateBox != null)
        {
            _printerAssociateBox.Name = "PrinterAssociateBox";
            _printerAssociateBox.Width = 160;
            _printerAssociateBox.HorizontalAlignment = HorizontalAlignment.Left;
            _printerAssociateBox.PropertyChanged += (_, e) =>
            {
                // Watched through the property: TextChanged does not fire on a set from code.
                if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
                string? problem = Ibm3270ConnectionSettings.CheckPrinterAssociate(_printerAssociateBox.Text, out string? lu);
                ShowPrinterAssociateProblem(problem);
                if (problem == null)
                    _viewModel.CurrentProfile.PrinterAssociate = lu;
            };
        }
        _printerPanel.Children.Add(_printerAssociatePanel);
        _printerTractorCheck = new CheckBox
        {
            Name = "PrinterTractorCheck",
            Content = "Draw the PDF as tractor feed paper (bands and sprocket holes)",
            Foreground = TextPrimary,
            FontSize = 13,
        };
        _printerTractorCheck.IsCheckedChanged += (_, _) =>
        {
            UpdatePrinterTractorEnabled();
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.PrinterTractorPaper = _printerTractorCheck.IsChecked == true ? true : null;
        };
        _printerPanel.Children.Add(_printerTractorCheck);

        _printerPanel.Children.Add(CreateLabeledComboBox("Band colour", out _printerTractorColourCombo, new[] { PrinterTractorBlueText, PrinterTractorGreenText }));
        if (_printerTractorColourCombo != null)
        {
            _printerTractorColourCombo.Name = "PrinterTractorColourCombo";
            _printerTractorColourCombo.MinWidth = 280;
            _printerTractorColourCombo.SelectedIndex = 0;
            _printerTractorColourCombo.IsEnabled = false;
            _printerTractorColourCombo.SelectionChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;
                int index = _printerTractorColourCombo.SelectedIndex;
                _viewModel.CurrentProfile.PrinterTractorColour = index <= 0 ? null : ConnectionFactory.TractorPaperColours.Choices[index];
            };
        }

        _printerPanel.Children.Add(new TextBlock
        {
            Text = "A job also ends when the connection closes, and on a 3287 when the host sends telnet Abort Output " +
                   "or TN3270E PRINT-EOJ. " +
                   "Printer output makes the PDF and hands it to the system's print command " +
                   "(the default printer on Windows, lp on Linux and macOS).",
            Foreground = TextSecondary,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });
    }

    // The IBM 1403 line printer of a TN3270 display connection (Ronny, 14 December 2026: a property
    // of the managed 3270 connection only). Shown for a TN3270 display and nothing else
    // (UpdateLinePrinterVisible). The tick is the same switch as On in View, Printers and Jobs.
    private void BuildLinePrinterPanel()
    {
        _linePrinterPanel = new StackPanel { Name = "LinePrinterPanel", Spacing = 8, IsVisible = false };
        _linePrinterCheck = new CheckBox
        {
            Name = "LinePrinterCheck",
            Content = LinePrinterCheckText,
            Foreground = TextPrimary,
            FontSize = 13,
        };

        // Named before they go into the window: Avalonia refuses a Name on a styled control.
        StackPanel portPanel = CreateLabeledTextBox("Line printer port (empty: this host has no line printer)", out _linePrinterPortBox);
        StackPanel hostPanel = CreateLabeledTextBox("Line printer host (empty: the host of this connection)", out _linePrinterHostBox);
        _linePrinterPortBox!.Name = "LinePrinterPortBox";
        _linePrinterPortBox.Width = 120;
        _linePrinterPortBox.HorizontalAlignment = HorizontalAlignment.Left;
        _linePrinterHostBox!.Name = "LinePrinterHostBox";
        _linePrinterProblem = new TextBlock
        {
            Name = "LinePrinterProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        _linePrinterPanel.Children.Add(_linePrinterCheck);
        _linePrinterPanel.Children.Add(portPanel);
        _linePrinterPanel.Children.Add(hostPanel);
        _linePrinterPanel.Children.Add(_linePrinterProblem);
        _linePrinterPanel.Children.Add(new TextBlock
        {
            Text = LinePrinterSettingHelpText,
            Foreground = TextSecondary,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });
        _printerPanel!.Children.Add(_linePrinterPanel);

        _linePrinterCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            bool on = _linePrinterCheck.IsChecked == true;
            _viewModel.CurrentProfile.PrinterEnabled = on ? true : null;

            // 1403 is the port of the example in the help below, and of LINE-PRINTER.md.
            if (on && string.IsNullOrWhiteSpace(_linePrinterPortBox.Text))
            {
                _linePrinterPortBox.Text = ConnectionFactory.DefaultPortFor(ConnectionFactory.ProtocolType.LinePrinter)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            ReadLinePrinterPort();
        };

        // Watched through the property, because TextChanged does not fire on a set from code.
        _linePrinterPortBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty && !_suppressSelectionChange) ReadLinePrinterPort();
        };
        _linePrinterHostBox.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string text = _linePrinterHostBox.Text ?? "";
            _viewModel.CurrentProfile.LinePrinterHost = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        };
    }

    // Takes the line printer's port from its box. Text that is not a port is said under the box and
    // the stored port stays as it was; a tick with no port is said too, since nothing would open.
    private void ReadLinePrinterPort()
    {
        string text = (_linePrinterPortBox?.Text ?? "").Trim();
        string? problem = null;
        if (text.Length == 0)
        {
            _viewModel.CurrentProfile.LinePrinterPort = null;
            if (_linePrinterCheck?.IsChecked == true) problem = "The line printer needs its port; with none it is not connected.";
        }
        else if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port) && port >= 1 && port <= 65535)
        {
            _viewModel.CurrentProfile.LinePrinterPort = port;
        }
        else
        {
            problem = "The line printer port has to be a number from 1 to 65535.";
        }

        ShowLinePrinterProblem(problem);
    }

    private void ShowLinePrinterProblem(string? problem)
    {
        if (_linePrinterProblem == null) return;
        _linePrinterProblem.Text = problem ?? string.Empty;
        _linePrinterProblem.IsVisible = problem != null;
    }

    private void UpdateLinePrinterVisible()
    {
        if (_linePrinterPanel == null) return;
        _linePrinterPanel.IsVisible = PrinterConnections.CanHaveLinePrinter(_viewModel.CurrentProfile.Protocol, _viewModel.CurrentProfile.EmulatorType);
    }

    /// <summary>
    /// The text of the tick that connects a TN3270 connection's IBM 1403 line printer.
    /// </summary>
    public const string LinePrinterCheckText = "Connect this host's IBM 1403 line printer   (in a tab of its own, whenever RetroTerm is open)";

    /// <summary>
    /// What to put in the Hercules configuration, under the line printer boxes of a TN3270 connection.
    /// </summary>
    public const string LinePrinterSettingHelpText =
        "Receives what a 1403 or 3211 line printer on this host prints. In the Hercules configuration, make the "
        + "printer a socket: for example change \"000E 1403 prt/prt00e.txt ${TK5CRLF}\" in TK5's conf\\tk5.cnf to "
        + "\"000E 1403 1403 sockdev\" (the last 1403 is the port). Do not keep crlf: "
        + "Hercules refuses crlf with sockdev. Restart Hercules after the change. The settings below say where the jobs go; "
        + "View, Printers and Jobs shows whether the printer is connected.";

    // The partner display box: only a 3287 on TN3270 sends ASSOCIATE (RFC 2355 section 7.1.1).
    private void UpdatePrinterAssociateVisible()
    {
        if (_printerAssociatePanel == null) return;
        var profile = _viewModel.CurrentProfile;
        _printerAssociatePanel.IsVisible = string.Equals(profile.Protocol, "TN3270", StringComparison.OrdinalIgnoreCase)
            && string.Equals(profile.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase);
    }

    private void ShowPrinterAssociateProblem(string? problem)
    {
        if (_printerAssociateProblem == null) return;
        _printerAssociateProblem.Text = problem ?? string.Empty;
        _printerAssociateProblem.IsVisible = problem != null;
    }
    // The band colour only means something with the tractor paper look on.
    private void UpdatePrinterTractorEnabled()
    {
        if (_printerTractorColourCombo == null || _printerTractorCheck == null) return;
        _printerTractorColourCombo.IsEnabled = _printerTractorCheck.IsChecked == true;
    }

    /// <summary>
    /// The Band colour box's entry for white and pale blue (the default).
    /// </summary>
    public const string PrinterTractorBlueText = "White and pale blue";

    /// <summary>
    /// The Band colour box's entry for white and pale green, the classic green bar sheet.
    /// </summary>
    public const string PrinterTractorGreenText = "White and pale green (green bar)";

    // "Delete the PDF after printing" only means something when the PDF goes to a printer.
    private void UpdatePrinterDeleteEnabled()
    {
        if (_printerDeletePdfCheck == null || _printerOutputCombo == null) return;
        _printerDeletePdfCheck.IsEnabled = _printerOutputCombo.SelectedIndex == 2;
    }

    /// <summary>
    /// The Output box's entry for a text file per job (the default).
    /// </summary>
    public const string PrinterOutputTextText = "Text file";

    /// <summary>
    /// The Output box's entry for a PDF per job.
    /// </summary>
    public const string PrinterOutputPdfText = "PDF";

    /// <summary>
    /// The Output box's entry for a PDF sent to the printer.
    /// </summary>
    public const string PrinterOutputPrinterText = "Printer (via PDF)";

    /// <summary>
    /// "(none)" followed by every script in the library, in list order.
    /// </summary>
    private static string[] LoadScriptNamesWithNone()
    {
        var library = RetroTerm.Core.Scripting.ScriptLibrary.CreateDefault();
        var names = library.List();
        var items = new string[names.Count + 1];
        items[0] = NoScript;
        for (int i = 0; i < names.Count; i++)
        {
            items[i + 1] = names[i];
        }
        return items;
    }

    /// <summary>
    /// Sets a hook combo to the profile's script name. A saved name that no longer
    /// exists in the library is APPENDED (marked missing) rather than silently
    /// dropped — selecting "(none)" is the user's decision, not ours.
    /// </summary>
    private static void SelectScriptInCombo(ComboBox? combo, string? scriptName)
    {
        if (combo == null) return;
        if (string.IsNullOrEmpty(scriptName))
        {
            combo.SelectedIndex = 0; // "(none)"
            return;
        }
        var items = combo.ItemsSource as string[] ?? Array.Empty<string>();
        for (int i = 0; i < items.Length; i++)
        {
            if (string.Equals(items[i], scriptName, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        var extended = new string[items.Length + 1];
        for (int i = 0; i < items.Length; i++) extended[i] = items[i];
        extended[items.Length] = scriptName;
        combo.ItemsSource = extended;
        combo.SelectedIndex = extended.Length - 1;
    }

    /// <summary>
    /// Shows the graphics-board tick for a TDV 2200 connection only, and sets it from the profile
    /// without writing anything back.
    /// </summary>
    private void UpdateGraphicsBoardCheck()
    {
        if (_graphicsBoardCheck == null) return;
        var profile = _viewModel.CurrentProfile;
        _graphicsBoardCheck.IsVisible = string.Equals(profile.EmulatorType, "TDV2200", StringComparison.OrdinalIgnoreCase);

        bool previous = _suppressSelectionChange;
        _suppressSelectionChange = true;
        _graphicsBoardCheck.IsChecked = profile.Tdv2200GraphicsBoardFitted != false;
        _suppressSelectionChange = previous;
    }

    /// <summary>
    /// Shows the Printer Mode list for a TDV 2215 connection only, and sets it from the profile
    /// without writing anything back.
    /// </summary>
    private void UpdatePrinterModeCombo()
    {
        if (_printerModePanel == null || _printerModeCombo == null) return;
        var profile = _viewModel.CurrentProfile;
        _printerModePanel.IsVisible = string.Equals(profile.EmulatorType, "TDV2215", StringComparison.OrdinalIgnoreCase);

        bool previous = _suppressSelectionChange;
        _suppressSelectionChange = true;
        _printerModeCombo.SelectedIndex = (int)RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.FromStored(profile.Tdv2215PrinterMode);
        _suppressSelectionChange = previous;
    }

    // The display names as the array CreateLabeledComboBox takes.
    private static string[] CopyOf(System.Collections.Generic.IReadOnlyList<string> names)
    {
        var copy = new string[names.Count];
        for (int i = 0; i < names.Count; i++) copy[i] = names[i];
        return copy;
    }

    private void BuildProtocolSubPanels()
    {
        // Telnet panel
        _telnetProtocolPanel = new StackPanel { Spacing = 12 };
        _telnetProtocolPanel.Children.Add(CreateLabeledTextBox("Host", out _hostBox, "localhost"));
        _telnetProtocolPanel.Children.Add(CreateLabeledTextBox("Port", out _portBox, "23"));

        if (_hostBox != null)
            _hostBox.TextChanged += (_, _) => _viewModel.CurrentProfile.Host = _hostBox.Text ?? "";
        if (_portBox != null)
        {
            _portBox.TextChanged += (_, _) =>
            {
                if (int.TryParse(_portBox.Text, out var port))
                    _viewModel.CurrentProfile.Port = port;
            };
        }

        // SSH panel (reuses host/port controls, adds username/password)
        _sshProtocolPanel = new StackPanel { Spacing = 12 };
        // Host and Port are shared with telnet — we rebuild them as needed

        // Serial panel
        _serialProtocolPanel = new StackPanel { Spacing = 12 };
        BuildSerialPanel();

        // Gateway panel
        _gatewayProtocolPanel = new StackPanel { Spacing = 12 };
        BuildGatewayPanel();
    }

    private void BuildSerialPanel()
    {
        if (_serialProtocolPanel == null) return;

        var portRow = new StackPanel { Spacing = 4 };
        portRow.Children.Add(new TextBlock { Text = "Serial Port", Foreground = TextPrimary, FontSize = 13 });
        var portPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _serialPortCombo = new ComboBox
        {
            Name = "SerialPortCombo",
            PlaceholderText = "No serial ports found",
            Width = 190,
            Background = BgDark,
            Foreground = TextPrimary,
            BorderBrush = BorderDark,
            BorderThickness = new Thickness(1)
        };
        // Themed through the Secondary class rather than hand brushes: a brush set on the Button
        // itself is lost under the mouse (see the note above the Button styles in DarkTheme.axaml).
        var refreshBtn = new Button
        {
            Content = "Refresh",
            Width = 70,
            Height = 30,
            Classes = { "Secondary" },
            Padding = new Thickness(0),
            FontSize = 12
        };
        refreshBtn.Click += (_, _) => RefreshSerialPorts();
        portPanel.Children.Add(_serialPortCombo);
        portPanel.Children.Add(refreshBtn);
        portRow.Children.Add(portPanel);
        _serialProtocolPanel.Children.Add(portRow);

        _serialProtocolPanel.Children.Add(CreateLabeledComboBox("Speed (Baud)", out _baudRateCombo,
            new[] { "300", "1200", "2400", "4800", "9600", "19200", "38400", "57600", "115200" }));
        _serialProtocolPanel.Children.Add(CreateLabeledComboBox("Data Bits", out _dataBitsCombo,
            new[] { "5", "6", "7", "8" }));
        _serialProtocolPanel.Children.Add(CreateLabeledComboBox("Stop Bits", out _stopBitsCombo,
            new[] { "1", "1.5", "2" }));
        _serialProtocolPanel.Children.Add(CreateLabeledComboBox("Parity", out _parityCombo,
            new[] { "None", "Odd", "Even", "Mark", "Space" }));
        _serialProtocolPanel.Children.Add(CreateLabeledComboBox("Flow Control", out _flowControlCombo,
            new[] { "None", "XOn/XOff", "RTS/CTS", "Both" }));

        // ── Transmit delay ────────────────────────────────────────
        // Here rather than in Preferences because it belongs to the far end, exactly like the
        // baud rate above it. One machine needing 20 ms a character is no reason to throttle a
        // telnet session in the next tab, and both are normally open at once.
        _serialProtocolPanel.Children.Add(new TextBlock
        {
            Text = "Transmit delay",
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 12, 0, 0)
        });
        _serialProtocolPanel.Children.Add(new TextBlock
        {
            Text = "For hardware that polls its UART in software and drops characters when a whole "
                + "line arrives with no gap. 0 = send at full speed.",
            Foreground = TextSecondary,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        });
        _serialProtocolPanel.Children.Add(CreateLabeledTextBox("msec/char — between each byte",
            out _txDelayCharBox, "0"));
        _serialProtocolPanel.Children.Add(CreateLabeledTextBox("msec/line — extra, after CR or LF",
            out _txDelayLineBox, "0"));

        // Wire serial events
        if (_serialPortCombo != null) _serialPortCombo.SelectionChanged += (_, _) =>
            _viewModel.CurrentProfile.PortName = _serialPortCombo.SelectedItem?.ToString() ?? "";
        if (_baudRateCombo != null) _baudRateCombo.SelectionChanged += (_, _) =>
        {
            if (int.TryParse(_baudRateCombo.SelectedItem?.ToString(), out var baud))
                _viewModel.CurrentProfile.BaudRate = baud;
        };
        if (_dataBitsCombo != null) _dataBitsCombo.SelectionChanged += (_, _) =>
        {
            if (int.TryParse(_dataBitsCombo.SelectedItem?.ToString(), out var db))
                _viewModel.CurrentProfile.DataBits = db;
        };
        if (_stopBitsCombo != null) _stopBitsCombo.SelectionChanged += (_, _) =>
        {
            var text = _stopBitsCombo.SelectedItem?.ToString() ?? "1";
            _viewModel.CurrentProfile.StopBitsValue = text switch { "1" => 1, "1.5" => 3, "2" => 2, _ => 1 };
        };
        if (_parityCombo != null) _parityCombo.SelectionChanged += (_, _) =>
            _viewModel.CurrentProfile.ParityValue = _parityCombo.SelectedIndex;
        if (_flowControlCombo != null) _flowControlCombo.SelectionChanged += (_, _) =>
            _viewModel.CurrentProfile.HandshakeValue = _flowControlCombo.SelectedIndex;

        // Blank or nonsense reads as 0, which is "no delay" - the same thing an empty box looks
        // like it should mean. The guard stops loading a profile from marking it dirty.
        if (_txDelayCharBox != null) _txDelayCharBox.TextChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.TransmitDelayPerCharMs = ParseDelay(_txDelayCharBox.Text);
        };
        if (_txDelayLineBox != null) _txDelayLineBox.TextChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.TransmitDelayPerLineMs = ParseDelay(_txDelayLineBox.Text);
        };

        // Initial serial port load
        RefreshSerialPorts();

        // Default selections
        if (_baudRateCombo != null) _baudRateCombo.SelectedItem = "9600";
        if (_dataBitsCombo != null) _dataBitsCombo.SelectedItem = "8";
        if (_stopBitsCombo != null) _stopBitsCombo.SelectedIndex = 0;
        if (_parityCombo != null) _parityCombo.SelectedIndex = 0;
        if (_flowControlCombo != null) _flowControlCombo.SelectedIndex = 0;
    }

    /// <summary>
    /// Reads a delay box: a non-negative whole number of milliseconds, or 0.
    /// </summary>
    /// <param name="text">
    /// What is typed in the box.
    /// </param>
    /// <returns>
    /// The delay, or 0 for anything empty, negative or not a number.
    /// </returns>
    /// <remarks>
    /// Deliberately forgiving. The box is being typed INTO, so it passes through "", "-" and "2x"
    /// on the way to a real value, and none of those should throw or clear what is already stored
    /// elsewhere - they simply mean "no delay yet".
    /// </remarks>
    private static int ParseDelay(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        if (!int.TryParse(text.Trim(), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int value))
        {
            return 0;
        }
        return value < 0 ? 0 : value;
    }

    /// <summary>
    /// <see cref="ParseDelay"/>, for tests. The rule is worth pinning; the dialog is not worth
    /// constructing to do it.
    /// </summary>
    /// <param name="text">
    /// What is typed in the box.
    /// </param>
    /// <returns>
    /// The delay in milliseconds.
    /// </returns>
    internal static int ParseDelayForTesting(string? text) => ParseDelay(text);

    /// <summary>The profile the form is editing, for the tests.</summary>
    internal ConnectionProfileViewModel ProfileForTesting => _viewModel.CurrentProfile;

    /// <summary>Loads a saved connection into the form the way picking it in the list does.</summary>
    internal void LoadProfileForTesting(HostConfiguration config)
    {
        _viewModel.CurrentProfile.LoadFromConfiguration(config);
        LoadProfileIntoForm();
    }

    /// <summary>Shows the Terminal tab, which holds the colour controls.</summary>
    internal void ShowTerminalTabForTesting() => SelectTab(2);

    /// <summary>Shows the Protocol tab, which holds host, port and the card reader boxes.</summary>
    internal void ShowProtocolTabForTesting() => SelectTab(1);

    // The Keyboard tab, for a headless test: its panel is only in the window while it is shown.
    internal void ShowKeyboardTabForTesting() => SelectTab(3);

    /// <summary>
    /// Shows the Printer tab, for the tests.
    /// </summary>
    internal void ShowPrinterTabForTesting() => SelectTab(5);

    /// <summary>The Terminal Color list entry that is selected.</summary>
    internal string? SelectedColourItemForTesting => _colorPresetCombo?.SelectedItem as string;

    /// <summary>Picks a Terminal Color list entry as a click would. Not for "Custom...", which opens the picker.</summary>
    internal void SelectColourItemForTesting(string item)
    {
        if (_colorPresetCombo != null) _colorPresetCombo.SelectedItem = item;
    }

    /// <summary>Whether the single-phosphor box is ticked.</summary>
    internal bool SinglePhosphorTickedForTesting => _singlePhosphorCheck?.IsChecked == true;

    /// <summary>Whether the single-phosphor box can be used (it cannot while the connection follows the default).</summary>
    internal bool SinglePhosphorEnabledForTesting => _singlePhosphorCheck?.IsEnabled == true;

    /// <summary>The low-contrast warning text shown under the swatch, or empty.</summary>
    internal string ColourWarningForTesting => _colourWarning is { IsVisible: true } ? _colourWarning.Text ?? "" : "";

    private void BuildGatewayPanel()
    {
        if (_gatewayProtocolPanel == null) return;

        _gatewayStatusLabel = new TextBlock
        {
            Text = "Terminal selection happens in the terminal after connecting.",
            Foreground = TextSecondary,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        _gatewayProtocolPanel.Children.Add(_gatewayStatusLabel);

        _gatewaySelectFirstFreeCheck = new CheckBox
        {
            Content = "Auto-connect to first free terminal",
            Foreground = TextPrimary,
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 8)
        };
        _gatewaySelectFirstFreeCheck.IsCheckedChanged += (_, _) =>
        {
            _viewModel.CurrentProfile.GatewaySelectFirstFree = _gatewaySelectFirstFreeCheck.IsChecked == true;
        };
        _gatewayProtocolPanel.Children.Add(_gatewaySelectFirstFreeCheck);
    }

    #endregion

    #region Connection List

    // Marker class for group headers in the ListBox
    private sealed class GroupHeader
    {
        public string Title { get; }
        public GroupHeader(string title) { Title = title; }
    }

    private FuncDataTemplate<object> CreateConnectionItemTemplate()
    {
        return new FuncDataTemplate<object>((item, _) =>
        {
            if (item is GroupHeader header)
            {
                return new TextBlock
                {
                    Text = header.Title,
                    FontSize = 11,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TextDisabled,
                    Padding = new Thickness(4, 8, 4, 4),
                    IsHitTestVisible = false
                };
            }

            if (item is HostConfiguration config)
            {
                var outerPanel = new DockPanel { Margin = new Thickness(0, 1) };

                // Star button
                // The StarToggle class carries the size, the transparent fill and the hover; it
                // existed in DarkTheme.axaml and was used nowhere until 27 September 2026, while
                // this button set the same things by hand and turned into a grey block under
                // the mouse. Only the "is a favourite" gold is decided here.
                var starBtn = new Button
                {
                    Content = config.IsFavorite ? "\u2605" : "\u2606",
                    Classes = { "StarToggle" }
                };
                if (config.IsFavorite)
                {
                    starBtn.Foreground = StarGold;
                }
                starBtn.Click += async (s, e) =>
                {
                    e.Handled = true;
                    await _viewModel.ToggleFavoriteAsync(config);
                    RebuildConnectionList();
                };
                DockPanel.SetDock(starBtn, global::Avalonia.Controls.Dock.Left);
                outerPanel.Children.Add(starBtn);

                // The connection type's tinted tile (UI style guide, item colours), then its
                // protocol badge beside it, both in the type's one kind colour from RetroFrame
                // (Ronny, 2 December 2026: the same colour as the side panel's tiles, so Serial is
                // no longer orange). The colour is the theme's own shade of the kind's colour; a
                // type with no kind (OPCOM simulator, line printer) is in the text colour.
                RetroFrame.Avalonia.Themes.ItemKind kind = ConnectionDisplayHelper.GetProtocolKind(config.Protocol);
                if (kind != RetroFrame.Avalonia.Themes.ItemKind.None)
                {
                    var tile = new RetroFrame.Avalonia.Controls.ItemTile
                    {
                        Kind = kind,
                        Margin = new Thickness(4, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    DockPanel.SetDock(tile, global::Avalonia.Controls.Dock.Left);
                    outerPanel.Children.Add(tile);
                }
                else
                {
                    // An empty space the size of a tile, so the badges and names line up.
                    var space = new Border
                    {
                        Width = RetroFrame.Avalonia.Controls.ItemTile.TileSize,
                        Height = RetroFrame.Avalonia.Controls.ItemTile.TileSize,
                        Margin = new Thickness(4, 0, 0, 0),
                    };
                    DockPanel.SetDock(space, global::Avalonia.Controls.Dock.Left);
                    outerPanel.Children.Add(space);
                }

                string badgeKey = RetroFrame.Avalonia.Themes.ThemeKeys.Item(RetroFrame.Avalonia.Themes.ItemKinds.Colour(kind));
                var badgeText = new TextBlock
                {
                    Text = ConnectionDisplayHelper.GetProtocolBadge(config.Protocol),
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                };
                badgeText[!TextBlock.ForegroundProperty] = new global::Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(badgeKey);
                var badge = new Border
                {
                    Name = "ProtocolBadge",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(4, 1),
                    Margin = new Thickness(6, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = badgeText
                };
                badge[!Border.BorderBrushProperty] = new global::Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(badgeKey);
                DockPanel.SetDock(badge, global::Avalonia.Controls.Dock.Left);
                outerPanel.Children.Add(badge);

                // Text
                var textPanel = new StackPanel { Spacing = 2 };
                textPanel.Children.Add(new TextBlock
                {
                    Text = config.Name,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TextPrimary
                });
                textPanel.Children.Add(new TextBlock
                {
                    Text = ConnectionDisplayHelper.GetConnectionDetail(config),
                    FontSize = 11,
                    Foreground = TextSecondary
                });
                outerPanel.Children.Add(textPanel);

                return outerPanel;
            }

            return new TextBlock { Text = "?" };
        });
    }

    private void RebuildConnectionList()
    {
        var listBox = this.FindControl<ListBox>("ConnectionsListBox");
        if (listBox == null) return;

        var items = new List<object>();

        if (_viewModel.FavoriteConnections.Count > 0)
        {
            items.Add(new GroupHeader("FAVORITES"));
            for (int i = 0; i < _viewModel.FavoriteConnections.Count; i++)
                items.Add(_viewModel.FavoriteConnections[i]);
        }

        if (_viewModel.AllConnections.Count > 0)
        {
            items.Add(new GroupHeader("ALL CONNECTIONS"));
            for (int i = 0; i < _viewModel.AllConnections.Count; i++)
                items.Add(_viewModel.AllConnections[i]);
        }

        _suppressSelectionChange = true;
        listBox.ItemsSource = null;
        listBox.ItemsSource = items;
        _suppressSelectionChange = false;

        // Re-select if we have a selected config
        if (_viewModel.SelectedConfiguration != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is HostConfiguration cfg && cfg.Id == _viewModel.SelectedConfiguration.Id)
                {
                    listBox.SelectedIndex = i;
                    break;
                }
            }
        }
    }

    private async void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChange) return;

        var listBox = this.FindControl<ListBox>("ConnectionsListBox");
        if (listBox == null) return;

        // Ignore GroupHeader selection
        if (listBox.SelectedItem is GroupHeader)
        {
            // Skip to next non-header item
            int idx = listBox.SelectedIndex;
            var items = listBox.ItemsSource as IList<object>;
            if (items != null && idx + 1 < items.Count && items[idx + 1] is HostConfiguration)
            {
                listBox.SelectedIndex = idx + 1;
            }
            else
            {
                _suppressSelectionChange = true;
                listBox.SelectedIndex = -1;
                _suppressSelectionChange = false;
            }
            return;
        }

        if (listBox.SelectedItem is HostConfiguration selectedConfig)
        {
            // Check dirty state
            if (_viewModel.CurrentProfile.IsDirty)
            {
                var result = await ErrorDialogHelper.ShowConfirmDialogAsync(this,
                    "Unsaved Changes",
                    $"Discard unsaved changes to '{_viewModel.CurrentProfile.Name}'?",
                    "Discard", "Cancel");

                if (!result)
                {
                    // Revert selection
                    _suppressSelectionChange = true;
                    if (_viewModel.SelectedConfiguration != null)
                    {
                        var items = listBox.ItemsSource as IList<object>;
                        if (items != null)
                        {
                            for (int i = 0; i < items.Count; i++)
                            {
                                if (items[i] is HostConfiguration cfg && cfg.Id == _viewModel.SelectedConfiguration.Id)
                                {
                                    listBox.SelectedIndex = i;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        listBox.SelectedIndex = -1;
                    }
                    _suppressSelectionChange = false;
                    return;
                }
            }

            _viewModel.SelectProfile(selectedConfig);
            LoadProfileIntoForm();

            var deleteBtn = this.FindControl<Button>("DeleteBtn");
            if (deleteBtn != null) deleteBtn.IsEnabled = true;
        }
    }

    #endregion

    #region Tab Switching

    private void SelectTab(int tabIndex)
    {
        _activeTab = tabIndex;

        var generalTabBtn = this.FindControl<Button>("GeneralTabBtn");
        var protocolTabBtn = this.FindControl<Button>("ProtocolTabBtn");
        var terminalTabBtn = this.FindControl<Button>("TerminalTabBtn");
        var keyboardTabBtn = this.FindControl<Button>("KeyboardTabBtn");
        var scriptsTabBtn = this.FindControl<Button>("ScriptsTabBtn");
        var printerTabBtn = this.FindControl<Button>("PrinterTabBtn");
        var autoRepliesTabBtn = this.FindControl<Button>("AutoRepliesTabBtn");
        var tabContent = this.FindControl<ContentControl>("TabContent");

        Button?[] buttons = { generalTabBtn, protocolTabBtn, terminalTabBtn, keyboardTabBtn, scriptsTabBtn, printerTabBtn, autoRepliesTabBtn };
        StackPanel?[] panels = { _generalPanel, _protocolPanel, _terminalPanel, _keyboardPanel, _scriptsPanel, _printerPanel, _autoRepliesPanel };

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null)
            {
                if (i == tabIndex)
                    buttons[i]!.Classes.Add("active");
                else
                    buttons[i]!.Classes.Remove("active");
            }
        }

        if (tabContent != null && tabIndex >= 0 && tabIndex < panels.Length)
        {
            tabContent.Content = panels[tabIndex];
            if (tabIndex == 1) UpdateProtocolPanel();
            // Scripts moved from 3 to 4 when the Keyboard tab went in between. Getting this
            // wrong is silent: the wrong panel simply never refreshes.
            if (tabIndex == 4) RefreshScriptCombos();
        }
    }

    /// <summary>
    /// Re-reads the script library (it may have changed while this dialog is open)
    /// and re-selects the profile's hooks.
    /// </summary>
    private void RefreshScriptCombos()
    {
        var scriptNames = LoadScriptNamesWithNone();
        if (_onConnectCombo != null) _onConnectCombo.ItemsSource = scriptNames;
        if (_onDisconnectCombo != null) _onDisconnectCombo.ItemsSource = scriptNames;
        SelectScriptInCombo(_onConnectCombo, _viewModel.CurrentProfile.OnConnectScript);
        SelectScriptInCombo(_onDisconnectCombo, _viewModel.CurrentProfile.OnDisconnectScript);
    }

    private void UpdateProtocolPanel()
    {
        if (_protocolPanel == null) return;
        _protocolPanel.Children.Clear();

        var protocol = _viewModel.CurrentProfile.Protocol;

        if (string.Equals(protocol, "Serial", StringComparison.OrdinalIgnoreCase))
        {
            _protocolPanel.Children.Add(_serialProtocolPanel!);
        }
        else if (string.Equals(protocol, "Gateway", StringComparison.OrdinalIgnoreCase))
        {
            _protocolPanel.Children.Add(_gatewayProtocolPanel!);
            RefreshGatewayTerminalList();
        }
        else if (string.Equals(protocol, "SSH", StringComparison.OrdinalIgnoreCase))
        {
            // SSH: host, port, username, password
            _protocolPanel.Children.Add(CreateLabeledTextBox("Host", out var sshHost, "localhost"));
            _protocolPanel.Children.Add(CreateLabeledTextBox("Port", out var sshPort, "22"));
            _protocolPanel.Children.Add(CreateLabeledTextBox("Username", out _usernameBox, ""));
            var pwPanel = CreateLabeledPasswordBox("Password", out _passwordBox);
            _protocolPanel.Children.Add(pwPanel);

            // Sync from ViewModel
            if (sshHost != null) { sshHost.Text = _viewModel.CurrentProfile.Host; _hostBox = sshHost; }
            if (sshPort != null) { sshPort.Text = _viewModel.CurrentProfile.Port.ToString(); _portBox = sshPort; }
            if (_usernameBox != null) _usernameBox.Text = _viewModel.CurrentProfile.Username;
            if (_passwordBox != null) _passwordBox.Text = _viewModel.CurrentProfile.Password;

            // Wire events
            if (sshHost != null) sshHost.TextChanged += (_, _) => _viewModel.CurrentProfile.Host = sshHost.Text ?? "";
            if (sshPort != null) sshPort.TextChanged += (_, _) =>
            {
                if (int.TryParse(sshPort.Text, out var p)) _viewModel.CurrentProfile.Port = p;
            };
            if (_usernameBox != null) _usernameBox.TextChanged += (_, _) =>
                _viewModel.CurrentProfile.Username = _usernameBox.Text ?? "";
            if (_passwordBox != null) _passwordBox.TextChanged += (_, _) =>
                _viewModel.CurrentProfile.Password = _passwordBox.Text ?? "";
        }
        else if (string.Equals(protocol, "OpcomSimulator", StringComparison.OrdinalIgnoreCase))
        {
            // OPCOM Simulator: no configuration needed
            var infoText = new Avalonia.Controls.TextBlock
            {
                Text = "ND-100 OPCOM Simulator\n\nSimulates the ND-100 OPCOM microprogram for testing.\nNo additional configuration required.\n\nSimulated: 64KW memory, 16 program levels,\n14 internal registers, all OPCOM commands.",
                Foreground = TextSecondary,
                FontSize = 13,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Margin = new Avalonia.Thickness(0, 8)
            };
            _protocolPanel.Children.Add(infoText);
        }
        else
        {
            // Telnet: host, port
            _protocolPanel.Children.Add(CreateLabeledTextBox("Host", out var telHost, "localhost"));
            _protocolPanel.Children.Add(CreateLabeledTextBox("Port", out var telPort, "23"));

            if (telHost != null) { telHost.Text = _viewModel.CurrentProfile.Host; _hostBox = telHost; }
            if (telPort != null) { telPort.Text = _viewModel.CurrentProfile.Port.ToString(); _portBox = telPort; }

            if (telHost != null) telHost.TextChanged += (_, _) => _viewModel.CurrentProfile.Host = telHost.Text ?? "";
            if (telPort != null) telPort.TextChanged += (_, _) =>
            {
                if (int.TryParse(telPort.Text, out var p)) _viewModel.CurrentProfile.Port = p;
            };

            if (string.Equals(protocol, "LinePrinter", StringComparison.OrdinalIgnoreCase))
            {
                // A line printer has no card reader; what it needs is one line in Hercules'
                // configuration, which the person makes. The port in that line goes in Port above.
                _protocolPanel.Children.Add(new TextBlock
                {
                    Name = "LinePrinterHelp",
                    Text = LinePrinterHelpText,
                    Foreground = TextSecondary,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                // TLS sits below telnet, so a Telnet connection and every TN3270 connection
                // (display or printer) get the ticks; the line printer is a raw socket that
                // Hercules serves without TLS.
                if (string.Equals(protocol, "Telnet", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(protocol, "TN3270", StringComparison.OrdinalIgnoreCase))
                {
                    AddTlsBoxes();

                    // The keepalive is a telnet NOP, so it goes wherever TLS does.
                    AddKeepaliveBox();
                }

                AddCardReaderBoxes();
            }

            if (string.Equals(protocol, "TN3270", StringComparison.OrdinalIgnoreCase))
            {
                AddTn3270Boxes();
            }
        }
    }

    /// <summary>
    /// The text of the tick that draws the underscore across the empty positions of an
    /// underlined input field (TN3270 displays only).
    /// </summary>
    public const string UnderlineEmptyFieldsText = "Underline empty input fields   (an input field the host marks underlined shows the line across its whole length, empty positions too)";

    /// <summary>
    /// The text of the tick that keeps the keys typed while the keyboard waits on the host
    /// (TN3270 displays only).
    /// </summary>
    public const string KeepLockedKeysText = "Keep keys typed while the keyboard is locked   (typed in order when the host unlocks it; Reset throws them away. Off: thrown away, as on a real 3278)";

    /// <summary>
    /// The text of the tick that makes a Telnet or TN3270 connection TLS from its first byte.
    /// </summary>
    public const string UseTlsText = "Use TLS   (the connection is encrypted from its first byte, as on port 992; the host's certificate is checked)";

    /// <summary>
    /// The text of the tick that starts TLS by telnet STARTTLS instead of from the first byte.
    /// </summary>
    public const string TlsStartTlsText = "Start with STARTTLS   (plain telnet on the ordinary port that switches to TLS when the host agrees; the connect fails if it refuses)";

    /// <summary>
    /// The text of the tick that accepts a certificate that fails the check.
    /// </summary>
    public const string TlsAcceptInvalidText = "Accept an invalid certificate   (self-signed, expired or issued to another name; STATUS shows its fingerprint and why it failed)";

    // The TLS ticks (CONNSAVE tls and tls_accept_invalid; Ronny, 30 November 2026). The others
    // only mean something with the first, so they are greyed out until TLS is ticked, and
    // unticking TLS leaves them as they were, ready for the next time. STARTTLS (tls=starttls,
    // 1 December 2026) is the second tick: TLS ticked alone is tls=on, both ticked tls=starttls.
    private void AddTlsBoxes()
    {
        if (_protocolPanel == null) return;
        var useTls = new CheckBox
        {
            Name = "UseTlsCheck",
            Content = UseTlsText,
            Foreground = TextPrimary,
            FontSize = 13,
            IsChecked = _viewModel.CurrentProfile.UseTls == true,
        };
        var startTls = new CheckBox
        {
            Name = "TlsStartTlsCheck",
            Content = TlsStartTlsText,
            Foreground = TextPrimary,
            FontSize = 13,
            Margin = new Avalonia.Thickness(24, 0, 0, 0),
            IsChecked = _viewModel.CurrentProfile.TlsStartTls == true,
            IsEnabled = _viewModel.CurrentProfile.UseTls == true,
        };
        var acceptInvalid = new CheckBox
        {
            Name = "TlsAcceptInvalidCheck",
            Content = TlsAcceptInvalidText,
            Foreground = TextPrimary,
            FontSize = 13,
            Margin = new Avalonia.Thickness(24, 0, 0, 0),
            IsChecked = _viewModel.CurrentProfile.TlsAcceptInvalidCertificate == true,
            IsEnabled = _viewModel.CurrentProfile.UseTls == true,
        };
        useTls.IsCheckedChanged += (_, _) =>
        {
            acceptInvalid.IsEnabled = useTls.IsChecked == true;
            startTls.IsEnabled = useTls.IsChecked == true;
            if (_suppressSelectionChange) return;

            // Stored the way the other ticks are: unticked is null.
            _viewModel.CurrentProfile.UseTls = useTls.IsChecked == true ? true : null;
        };
        startTls.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.TlsStartTls = startTls.IsChecked == true ? true : null;
        };
        acceptInvalid.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;
            _viewModel.CurrentProfile.TlsAcceptInvalidCertificate = acceptInvalid.IsChecked == true ? true : null;
        };
        _protocolPanel.Children.Add(useTls);
        _protocolPanel.Children.Add(startTls);
        _protocolPanel.Children.Add(acceptInvalid);
    }

    /// <summary>
    /// The text of the tick that makes a TN3270 connection refuse TN3270E.
    /// </summary>
    public const string PlainTn3270Text = "Plain TN3270 only, never TN3270E   (for a host whose TN3270E is broken: its offer is refused with WONT TN3270E)";

    // The TN3270 settings of the Protocol tab, display and printer alike: the tick that refuses
    // TN3270E. Built with the panel, which is rebuilt for every protocol and every connection
    // picked, so it is filled from the profile here.
    private void AddTn3270Boxes()
    {
        if (_protocolPanel == null) return;
        var plain = new CheckBox
        {
            Name = "PlainTn3270Check",
            Content = PlainTn3270Text,
            Foreground = TextPrimary,
            FontSize = 13,
            IsChecked = _viewModel.CurrentProfile.PlainTn3270Only == true,
        };
        plain.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;

            // Stored the way the other ticks are: unticked is null.
            _viewModel.CurrentProfile.PlainTn3270Only = plain.IsChecked == true ? true : null;
        };
        _protocolPanel.Children.Add(plain);

        // Underline empty input fields (CONNSAVE underline_empty_fields; Ronny, 30 November 2026):
        // a display setting only, so the 3287 printer does not get the tick.
        if (!string.Equals(_viewModel.CurrentProfile.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
        {
            var underline = new CheckBox
            {
                Name = "UnderlineEmptyFieldsCheck",
                Content = UnderlineEmptyFieldsText,
                Foreground = TextPrimary,
                FontSize = 13,
                IsChecked = _viewModel.CurrentProfile.Ibm3270UnderlineEmptyInputFields == true,
            };
            underline.IsCheckedChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;

                // Stored the way the other ticks are: unticked is null.
                _viewModel.CurrentProfile.Ibm3270UnderlineEmptyInputFields = underline.IsChecked == true ? true : null;
            };
            _protocolPanel.Children.Add(underline);

            // Keep keys typed while the keyboard is locked (CONNSAVE keep_locked_keys; Ronny,
            // 30 November 2026): a display setting only, off by default, as a real 3278 has none.
            var keepKeys = new CheckBox
            {
                Name = "KeepLockedKeysCheck",
                Content = KeepLockedKeysText,
                Foreground = TextPrimary,
                FontSize = 13,
                IsChecked = _viewModel.CurrentProfile.Ibm3270KeepKeysTypedWhileLocked == true,
            };
            keepKeys.IsCheckedChanged += (_, _) =>
            {
                if (_suppressSelectionChange) return;

                // Stored the way the other ticks are: unticked is null.
                _viewModel.CurrentProfile.Ibm3270KeepKeysTypedWhileLocked = keepKeys.IsChecked == true ? true : null;
            };
            _protocolPanel.Children.Add(keepKeys);
        }

        // The LU or device asked for (CONNSAVE lu_name): sent as type@name, RFC 1646, and in
        // TN3270E as CONNECT. A refused name is said under the box, and the stored name stays.
        StackPanel luPanel = CreateLabeledTextBox(LuNameLabel, out var luBox, "");
        if (luBox == null) return;
        luBox.Name = "LuNameBox";
        luBox.Width = 160;
        luBox.HorizontalAlignment = HorizontalAlignment.Left;
        var luProblem = new TextBlock
        {
            Name = "LuNameProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        luPanel.Children.Add(luProblem);
        _protocolPanel.Children.Add(luPanel);
        luBox.Text = _viewModel.CurrentProfile.Ibm3270LuName ?? "";
        luBox.PropertyChanged += (_, e) =>
        {
            // Watched through the property: TextChanged does not fire on a set from code.
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string? problem = Ibm3270ConnectionSettings.CheckLuName(Ibm3270ConnectionSettings.LuNameArgument, luBox.Text, out string? lu);
            luProblem.Text = problem ?? string.Empty;
            luProblem.IsVisible = problem != null;
            if (problem == null)
                _viewModel.CurrentProfile.Ibm3270LuName = lu;
        };

        AddTransferBufferSizeBox();
        AddFileTransferHostCombo();
        AddMvsMfBoxes();
    }

    /// <summary>
    /// The label above the IND$FILE host type choice.
    /// </summary>
    public const string FileTransferHostLabel = "File transfer host type (IND$FILE: how the command is written and which screen counts as ready)";

    // The IND$FILE host type (CONNSAVE transfer_host; Ronny, 30 November 2026), displays only:
    // the 3287 printer moves no files. TSO, the first choice, is stored as null.
    private void AddFileTransferHostCombo()
    {
        if (_protocolPanel == null || string.Equals(_viewModel.CurrentProfile.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var names = RetroTerm.Core.Transfer.HostFileTransferHosts.DisplayNames;
        string[] items = new string[names.Count];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = names[i];
        }

        // The name is set before the panel joins the window: Avalonia refuses a name on a
        // control that is already styled.
        StackPanel panel = CreateLabeledComboBox(FileTransferHostLabel, out ComboBox? combo, items);
        if (combo == null) return;
        combo.Name = "FileTransferHostCombo";
        _protocolPanel.Children.Add(panel);
        combo.SelectedIndex = (int)RetroTerm.Core.Transfer.HostFileTransferHosts.FromStored(_viewModel.CurrentProfile.Ibm3270FileTransferHost);
        combo.SelectionChanged += (_, _) =>
        {
            if (_suppressSelectionChange || combo.SelectedIndex < 0) return;
            var host = (RetroTerm.Core.Transfer.HostFileTransferHost)combo.SelectedIndex;
            _viewModel.CurrentProfile.Ibm3270FileTransferHost = host == RetroTerm.Core.Transfer.HostFileTransferHost.Tso
                ? null
                : RetroTerm.Core.Transfer.HostFileTransferHosts.Name(host);
        };
    }

    /// <summary>
    /// The label above the IND$FILE transfer buffer size box.
    /// </summary>
    public const string TransferBufferSizeLabel = "File transfer buffer size in bytes (IND$FILE; 2048 to 32639, empty is 16384)";

    /// <summary>
    /// The label above the keepalive box.
    /// </summary>
    public const string KeepaliveLabel = "Keepalive in seconds   (a telnet NOP while connected; 10 to 3600, 0 or empty is off)";

    // The telnet keepalive (CONNSAVE keepalive; PLAN item from the Vista TN3270 comparison,
    // 30 November 2026). A refused number is said under the box, and the stored value stays as
    // it was.
    private void AddKeepaliveBox()
    {
        if (_protocolPanel == null) return;
        StackPanel panel = CreateLabeledTextBox(KeepaliveLabel, out var box, "");
        if (box == null) return;
        box.Name = "KeepaliveBox";
        box.Width = 120;
        box.HorizontalAlignment = HorizontalAlignment.Left;
        box.PlaceholderText = "240 (the default)";
        var problem = new TextBlock
        {
            Name = "KeepaliveProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        panel.Children.Add(problem);
        _protocolPanel.Children.Add(panel);
        int? stored = _viewModel.CurrentProfile.KeepaliveSeconds;
        box.Text = stored.HasValue ? stored.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        box.PropertyChanged += (_, e) =>
        {
            // Watched through the property: TextChanged does not fire on a set from code.
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string text = (box.Text ?? string.Empty).Trim();
            string? refused = null;
            int? seconds = null;
            if (text.Length > 0)
            {
                if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number))
                {
                    refused = RetroTerm.Core.Protocols.TelnetKeepalive.CheckSeconds(number);
                    seconds = number;
                }
                else
                {
                    refused = "The keepalive must be a number of seconds, not " + text + ".";
                }
            }

            problem.Text = refused ?? string.Empty;
            problem.IsVisible = refused != null;
            if (refused == null)
            {
                // Empty is no choice (null), which is the default - off since 21 December 2026 (it
                // was 240 seconds); 0 is a chosen off and is stored as 0 so it survives a save and
                // a load (Ronny, 30 November 2026).
                _viewModel.CurrentProfile.KeepaliveSeconds = seconds;
            }
        };
    }

    // The IND$FILE transfer buffer size (CONNSAVE transfer_buffer_size; Ronny, 30 November 2026),
    // displays only: the 3287 printer moves no files. A refused number is said under the box,
    // and the stored size stays as it was.
    private void AddTransferBufferSizeBox()
    {
        if (_protocolPanel == null || string.Equals(_viewModel.CurrentProfile.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        StackPanel panel = CreateLabeledTextBox(TransferBufferSizeLabel, out var box, "");
        if (box == null) return;
        box.Name = "TransferBufferSizeBox";
        box.Width = 120;
        box.HorizontalAlignment = HorizontalAlignment.Left;
        box.PlaceholderText = RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var problem = new TextBlock
        {
            Name = "TransferBufferSizeProblem",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrushes.Get("WarningBrush"),
            IsVisible = false,
        };
        panel.Children.Add(problem);
        _protocolPanel.Children.Add(panel);
        int? stored = _viewModel.CurrentProfile.Ibm3270TransferBufferSize;
        box.Text = stored.HasValue ? stored.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        box.PropertyChanged += (_, e) =>
        {
            // Watched through the property: TextChanged does not fire on a set from code.
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string text = (box.Text ?? string.Empty).Trim();
            string? refused = null;
            int? size = null;
            if (text.Length > 0)
            {
                if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number))
                {
                    refused = RetroTerm.Core.Transfer.HostFileTransferSettings.CheckBufferSize(number);
                    size = number;
                }
                else
                {
                    refused = "The transfer buffer size must be a number of bytes, not " + text + ".";
                }
            }

            problem.Text = refused ?? string.Empty;
            problem.IsVisible = refused != null;
            if (refused == null)
            {
                // Stored the way the other settings are: the default is null.
                _viewModel.CurrentProfile.Ibm3270TransferBufferSize = size == RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize ? null : size;
            }
        };
    }

    /// <summary>
    /// The text of the tick that says a TN3270 host also has mvsMF.
    /// </summary>
    public const string MvsMfText = "This host also has mvsMF (the z/OSMF-style REST service of MVS 3.8J) for files and jobs";

    /// <summary>
    /// The label above the mvsMF address box.
    /// </summary>
    public const string MvsMfUrlLabel = "mvsMF address (e.g. http://localhost:8080)";

    /// <summary>
    /// The label above the mvsMF user ID box.
    /// </summary>
    public const string MvsMfUserLabel = "mvsMF user ID (the password is asked for when mvsMF is used; none is saved)";

    // The ports the Find button tries. A test points it at its own in-process listener.
    private IReadOnlyList<int> _mvsMfDiscoveryPorts = MvsMfDiscovery.DefaultPorts;

    // The search the Find button started last, so a test can wait for it.
    private Task _mvsMfDiscovery = Task.CompletedTask;

    // mvsMF on a TN3270 connection (PLAN.md, Ronny's decisions of 28 November 2026): a tick, the
    // address, the user ID, and a Find button that asks /zosmf/info on a short fixed list of ports
    // of the connection's host (MvsMfDiscovery; never a port scan).
    private void AddMvsMfBoxes()
    {
        if (_protocolPanel == null) return;
        var profile = _viewModel.CurrentProfile;
        var tick = new CheckBox
        {
            Name = "MvsMfCheck",
            Content = MvsMfText,
            Foreground = TextPrimary,
            FontSize = 13,
            IsChecked = profile.MvsMfEnabled == true,
        };
        tick.IsCheckedChanged += (_, _) =>
        {
            if (_suppressSelectionChange) return;

            // Stored the way the other ticks are: unticked is null.
            _viewModel.CurrentProfile.MvsMfEnabled = tick.IsChecked == true ? true : null;
        };
        _protocolPanel.Children.Add(tick);

        StackPanel urlPanel = CreateLabeledTextBox(MvsMfUrlLabel, out var urlBox, "http://localhost:8080");
        StackPanel userPanel = CreateLabeledTextBox(MvsMfUserLabel, out var userBox, "");
        if (urlBox == null || userBox == null) return;
        urlBox.Name = "MvsMfUrlBox";
        urlBox.Width = 320;
        urlBox.HorizontalAlignment = HorizontalAlignment.Left;
        userBox.Name = "MvsMfUserBox";
        userBox.Width = 160;
        userBox.HorizontalAlignment = HorizontalAlignment.Left;
        urlBox.Text = profile.MvsMfUrl ?? "";
        userBox.Text = profile.MvsMfUser ?? "";

        // Watched through the property: TextChanged does not fire on a set from code.
        urlBox.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string text = (urlBox.Text ?? "").Trim();
            _viewModel.CurrentProfile.MvsMfUrl = text.Length == 0 ? null : text;
        };
        userBox.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || _suppressSelectionChange) return;
            string text = (userBox.Text ?? "").Trim();
            _viewModel.CurrentProfile.MvsMfUser = text.Length == 0 ? null : text;
        };

        var result = new TextBlock
        {
            Name = "MvsMfFindResult",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = TextSecondary,
            IsVisible = false,
        };
        var find = new Button
        {
            Name = "MvsMfFindButton",
            Content = "Find mvsMF on this host",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        find.Click += (_, _) =>
        {
            _mvsMfDiscovery = FindMvsMfAsync(find, tick, urlBox, result);
        };

        _protocolPanel.Children.Add(urlPanel);
        _protocolPanel.Children.Add(userPanel);
        _protocolPanel.Children.Add(find);
        _protocolPanel.Children.Add(result);
    }

    // Runs the search on the connection's host. When found, the address box is filled and the
    // tick set; either way every port tried is listed under the button.
    private async Task FindMvsMfAsync(Button find, CheckBox tick, TextBox urlBox, TextBlock result)
    {
        string host = (_viewModel.CurrentProfile.Host ?? "").Trim();
        if (host.Length == 0)
        {
            result.Text = "Set the host first.";
            result.IsVisible = true;
            return;
        }

        find.IsEnabled = false;
        result.Text = "Asking " + host + " for /zosmf/info ...";
        result.IsVisible = true;
        try
        {
            MvsMfDiscoveryResult found = await MvsMfDiscovery.DiscoverAsync(host, _mvsMfDiscoveryPorts, MvsMfDiscovery.DefaultTimeoutPerPortMs, default);
            var text = new System.Text.StringBuilder();
            text.Append(found.FoundUrl != null ? "Found mvsMF at " + found.FoundUrl + "." : "No mvsMF found on " + host + ".");
            for (int i = 0; i < found.Tried.Count; i++)
            {
                text.Append(Environment.NewLine).Append("port ").Append(found.Tried[i]);
            }

            result.Text = text.ToString();
            if (found.FoundUrl != null)
            {
                urlBox.Text = found.FoundUrl;
                tick.IsChecked = true;
            }
        }
        finally
        {
            find.IsEnabled = true;
        }
    }

    /// <summary>
    /// Points the Find mvsMF button at other ports (a test's own listener).
    /// </summary>
    /// <param name="ports">
    /// The ports to try, in order.
    /// </param>
    internal void SetMvsMfDiscoveryPortsForTesting(IReadOnlyList<int> ports) => _mvsMfDiscoveryPorts = ports;

    /// <summary>
    /// The search the Find mvsMF button started last.
    /// </summary>
    internal Task MvsMfDiscoveryForTesting => _mvsMfDiscovery;

    /// <summary>
    /// The label above the LU or device name box of a TN3270 connection.
    /// </summary>
    public const string LuNameLabel = "LU or device to ask for (TK5: e.g. 00C2; empty: any free one)";

    /// <summary>
    /// What the line printer protocol panel says: what to put in the Hercules configuration.
    /// </summary>
    /// <remarks>
    /// From the Hercules source (printer.c): the "file name" of a sockdev printer is the port to
    /// listen on, and crlf may not be given with sockdev. TK5's line has ${TK5CRLF} after the
    /// file name, which must go. Full text in docs\spec\IBM3270\LINE-PRINTER.md.
    /// </remarks>
    public const string LinePrinterHelpText =
        "Receives what a Hercules 1403 or 3211 line printer prints. In the Hercules configuration, make the "
        + "printer a socket: for example change \"000E 1403 prt/prt00e.txt ${TK5CRLF}\" in TK5's conf\\tk5.cnf to "
        + "\"000E 1403 1403 sockdev\" (1403 is the port; put the same number in Port above). Do not keep crlf: "
        + "Hercules refuses crlf with sockdev. Restart Hercules after the change. Where the jobs go is on the Printer tab.";

    /// <summary>
    /// The label above the card reader port box.
    /// </summary>
    public const string CardReaderPortLabel = "Card reader port for SUBMIT (IBM host; empty: none)";

    /// <summary>
    /// The label above the card reader host box.
    /// </summary>
    public const string CardReaderHostLabel = "Card reader host (empty: the host above)";

    // The card reader SUBMIT sends a job to (Ronny, 22 November 2026): on Hercules a card
    // reader device that listens on a TCP port; on TK5 the line "000C 3505 ${RDRPORT:=3505}
    // sockdev ..." in conf/tk5.cnf. No default port is filled in: it is whatever that host's
    // Hercules configuration says. Watched through TextProperty, because TextChanged does not
    // fire on a set from code (CLAUDE.md, Avalonia).
    private void AddCardReaderBoxes()
    {
        if (_protocolPanel == null) return;

        // Named before they go into the window: Avalonia refuses a Name on a styled control.
        StackPanel portPanel = CreateLabeledTextBox(CardReaderPortLabel, out var readerPort, "");
        StackPanel hostPanel = CreateLabeledTextBox(CardReaderHostLabel, out var readerHost, "");
        if (readerPort == null || readerHost == null) return;

        readerPort.Name = "CardReaderPortBox";
        readerPort.Width = 120;
        readerPort.HorizontalAlignment = HorizontalAlignment.Left;
        readerHost.Name = "CardReaderHostBox";
        _protocolPanel.Children.Add(portPanel);
        _protocolPanel.Children.Add(hostPanel);
        readerPort.Text = _viewModel.CurrentProfile.CardReaderPort?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        readerHost.Text = _viewModel.CurrentProfile.CardReaderHost ?? "";

        readerPort.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            string text = (readerPort.Text ?? "").Trim();
            if (text.Length == 0)
            {
                _viewModel.CurrentProfile.CardReaderPort = null;
            }
            else if (int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port) && port >= 1 && port <= 65535)
            {
                _viewModel.CurrentProfile.CardReaderPort = port;
            }

            // Anything else (letters, 0, over 65535) leaves the saved port as it was, the way the
            // Port box above treats text that is not a number.
        };
        readerHost.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            string text = readerHost.Text ?? "";
            _viewModel.CurrentProfile.CardReaderHost = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        };
    }

    #endregion

    #region Form Loading / Extracting

    // True while LoadProfileIntoForm sets the radio buttons from a stored connection, so the
    // protocol-change rules that only make sense for a person's click do not rewrite it.
    private bool _loadingProfile;

    private void LoadProfileIntoForm()
    {
        var profile = _viewModel.CurrentProfile;

        // The Automatic Replies tab shows this connection's rules.
        LoadAutoRepliesIntoForm();

        if (_nameBox != null) _nameBox.Text = profile.Name;

        // Read the saved terminal BEFORE the protocol is set: setting it refills the terminal box
        // and selects that list's first entry, and the box's change handler writes that entry into
        // the profile. Read afterwards, a saved IBM-3278-5 came back as IBM-3278-2.
        string savedTerminal = profile.EmulatorType;

        // Set the correct protocol radio button. Opening a connection is not changing its
        // protocol, so the port-follows-the-protocol rule (AutoUpdatePort) must not run: it read
        // the port box still holding the previous form's port and wrote a default over the stored
        // port whenever that port was one of the defaults, so an SSH connection saved on port
        // 3270 opened as port 22 and as already changed (found with BUGS.md B25).
        _loadingProfile = true;
        try
        {
            SetProtocolRadio(profile.Protocol);
        }
        finally
        {
            _loadingProfile = false;
        }

        // The terminal box follows the protocol through SetProtocolRadio above (its change event
        // applies ApplyTerminalRuleForProtocol), so a saved TN3270 connection shows the 3278 models.
        if (TerminalSizeChoices.Is3270Display(savedTerminal))
        {
            // The box shows the family (IBM-3279); the saved model goes back into the profile and
            // the size box. Selecting the family keeps the saved model (DisplayForFamily).
            profile.EmulatorType = savedTerminal;
            if (_emulatorCombo != null)
            {
                _emulatorCombo.SelectedItem = ConnectionFactory.Ibm3270FamilyOf(savedTerminal);
            }
        }
        else if (_emulatorCombo != null)
        {
            _emulatorCombo.SelectedItem = savedTerminal;
        }

        RefreshSizeBox();
        if (_languageCombo != null) _languageCombo.SelectedItem = profile.Language;
        UpdateGraphicsBoardCheck();
        UpdatePrinterModeCombo();
        // Terminal colours: select the matching list entry without writing anything back.
        LoadColourControls(profile);
        if (_gatewaySelectFirstFreeCheck != null) _gatewaySelectFirstFreeCheck.IsChecked = profile.GatewaySelectFirstFree;

        // Keyboard tab: its settings follow the profile. Loading these fires the change
        // handlers, which would mark a freshly loaded profile dirty and light up Save on a
        // connection nobody has touched - so the handlers are suppressed while they are set.
        _suppressSelectionChange = true;
        if (_codePageCombo != null) _codePageCombo.SelectedIndex = CodePageIndex(profile.CodePage);
        if (_doubleClickCombo != null) _doubleClickCombo.SelectedIndex = profile.DoubleClickPressesEnter == false ? 1 : 0;
        RefreshKeyMapBox(profile);
        if (_deleteSendsDelCheck != null) _deleteSendsDelCheck.IsChecked = profile.DeleteSendsDel;
        if (_newLineReceiveCombo != null) _newLineReceiveCombo.SelectedItem = profile.NewLineReceive;
        if (_newLineTransmitCombo != null) _newLineTransmitCombo.SelectedItem = profile.NewLineTransmit;
        if (_localEchoCheck != null) _localEchoCheck.IsChecked = profile.LocalEcho;

        // Printer tab.
        if (_printerOutputCombo != null)
            _printerOutputCombo.SelectedIndex = System.Array.IndexOf(ConnectionFactory.PrinterOutputs.Choices, ConnectionFactory.PrinterOutputs.Normalise(profile.PrinterOutput));
        if (_printerFolderBox != null) _printerFolderBox.Text = profile.PrinterFolder ?? "";
        if (_printerDeletePdfCheck != null) _printerDeletePdfCheck.IsChecked = profile.PrinterDeletePdf == true;
        if (_printActionCombo != null)
        {
            string action = ConnectionFactory.PrintActions.Normalise(profile.PrintAction);
            _printActionCombo.SelectedIndex = Array.IndexOf(ConnectionFactory.PrintActions.Choices, action);
        }
        if (_printerQuietBox != null)
            _printerQuietBox.Text = profile.PrinterQuietSeconds?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        if (_printerLinesPerPageBox != null)
            _printerLinesPerPageBox.Text = profile.PrinterLinesPerPage?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        if (_printerTractorCheck != null) _printerTractorCheck.IsChecked = profile.PrinterTractorPaper == true;
        if (_printerTractorColourCombo != null)
            _printerTractorColourCombo.SelectedIndex = System.Array.IndexOf(ConnectionFactory.TractorPaperColours.Choices, ConnectionFactory.TractorPaperColours.Normalise(profile.PrinterTractorColour));
        if (_printerAssociateBox != null) _printerAssociateBox.Text = profile.PrinterAssociate ?? "";
        ShowPrinterAssociateProblem(null);
        if (_linePrinterCheck != null) _linePrinterCheck.IsChecked = profile.PrinterEnabled == true;
        if (_linePrinterPortBox != null)
            _linePrinterPortBox.Text = profile.LinePrinterPort?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        if (_linePrinterHostBox != null) _linePrinterHostBox.Text = profile.LinePrinterHost ?? "";
        ShowLinePrinterProblem(null);
        UpdateLinePrinterVisible();
        UpdatePrinterAssociateVisible();
        UpdatePrinterDeleteEnabled();
        UpdatePrinterTractorEnabled();
        _suppressSelectionChange = false;

        // Scripts tab: hook selections follow the profile
        SelectScriptInCombo(_onConnectCombo, profile.OnConnectScript);
        SelectScriptInCombo(_onDisconnectCombo, profile.OnDisconnectScript);

        // Protocol tab will update when selected — gateway gets identCode passed through
        UpdateProtocolPanel();

        // Serial-specific
        if (string.Equals(profile.Protocol, "Serial", StringComparison.OrdinalIgnoreCase))
        {
            // Through the refresh, which puts the stored port in the list when it is not plugged in.
            if (_serialPortCombo != null && !string.IsNullOrEmpty(profile.PortName))
                RefreshSerialPorts();
            if (_baudRateCombo != null) _baudRateCombo.SelectedItem = profile.BaudRate.ToString();
            if (_dataBitsCombo != null) _dataBitsCombo.SelectedItem = profile.DataBits.ToString();
            if (_stopBitsCombo != null)
            {
                var stopText = profile.StopBitsValue switch { 1 => "1", 2 => "2", 3 => "1.5", _ => "1" };
                _stopBitsCombo.SelectedItem = stopText;
            }
            if (_parityCombo != null) _parityCombo.SelectedIndex = profile.ParityValue;
            if (_flowControlCombo != null) _flowControlCombo.SelectedIndex = profile.HandshakeValue;

            // Suppressed while loading: writing .Text fires TextChanged, which would mark a
            // freshly opened profile dirty and light up Save on a connection nobody has touched.
            _suppressSelectionChange = true;
            if (_txDelayCharBox != null)
                _txDelayCharBox.Text = profile.TransmitDelayPerCharMs.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (_txDelayLineBox != null)
                _txDelayLineBox.Text = profile.TransmitDelayPerLineMs.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _suppressSelectionChange = false;
        }
    }

    // The port follows the protocol while it still shows a default; the rule is in Core.
    // The profile is written here too: setting .Text from code does not raise TextChanged, so
    // the box's own handler never sees this change (a saved SSH profile kept port 23 that way).
    private void AutoUpdatePort(string protocol)
    {
        if (_portBox == null)
        {
            return;
        }

        string port = ConnectionFactory.PortAfterProtocolChange(ConnectionFactory.ParseProtocolType(protocol), _portBox.Text);
        _portBox.Text = port;
        if (int.TryParse(port, out int number))
        {
            _viewModel.CurrentProfile.Port = number;
        }
    }

    private void OnProtocolRadioChanged(string protocol)
    {
        _viewModel.CurrentProfile.Protocol = protocol;
        UpdateProtocolPanel();
        if (!_loadingProfile)
        {
            AutoUpdatePort(protocol);

            // Look for the ports when Serial is picked, and put the one the box shows into the
            // profile: the box was filled when the window opened, so showing it again raises no
            // change, and a new serial connection could be saved with no port.
            if (string.Equals(protocol, "Serial", StringComparison.OrdinalIgnoreCase))
            {
                RefreshSerialPorts();
                _viewModel.CurrentProfile.PortName = _serialPortCombo?.SelectedItem?.ToString() ?? "";
            }
        }
        ApplyTerminalRuleForProtocol(protocol);
    }

    /// <summary>
    /// Puts the protocol's terminal rule on the terminal box (TN3270 shows the IBM 3278, fixed).
    /// </summary>
    /// <param name="protocol">
    /// The protocol name as the profile stores it.
    /// </param>
    /// <remarks>
    /// The rule is shared with Quick Connect (<see cref="TerminalChoiceBox"/>). The box's own
    /// change handler writes the shown terminal into the profile.
    /// </remarks>
    private void ApplyTerminalRuleForProtocol(string protocol)
    {
        if (_emulatorCombo != null)
        {
            TerminalChoiceBox.Apply(_emulatorCombo, _terminalChoice, ConnectionFactory.ParseProtocolType(protocol));

            // On TN3270 the box shows the display families (IBM-3278, IBM-3279, IBM-3277,
            // IBM-3179, IBM-3180) and the 3287 printer; a display model it picked moves to the
            // size box.
            if (_emulatorCombo.SelectedItem is string chosen && TerminalSizeChoices.Is3270Display(chosen))
            {
                _viewModel.CurrentProfile.EmulatorType = chosen;
                _emulatorCombo.ItemsSource = Tn3270TerminalBoxItems();
                _emulatorCombo.SelectedItem = ConnectionFactory.Ibm3270FamilyOf(chosen);
            }
            else if (_emulatorCombo.SelectedItem is string printer && string.Equals(printer, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
            {
                _emulatorCombo.ItemsSource = Tn3270TerminalBoxItems();
                _emulatorCombo.SelectedItem = ConnectionFactory.Ibm3287;
            }

            RefreshSizeBox();
        }
    }

    // The terminal box on TN3270: every display family, then the 3287 printer.
    private static string[] Tn3270TerminalBoxItems()
    {
        string[] items = new string[ConnectionFactory.Ibm3270DisplayFamilies.Length + 1];
        ConnectionFactory.Ibm3270DisplayFamilies.CopyTo(items, 0);
        items[items.Length - 1] = ConnectionFactory.Ibm3287;
        return items;
    }

    // True while RefreshAutoResizeBox sets the checkbox, so that setting is not taken as a click.
    private bool _refreshingAutoResizeBox;

    /// <summary>
    /// Shows the Auto resize checkbox only for a terminal that is offered it, ticked as the
    /// profile says. Nothing is written to the profile.
    /// </summary>
    private void RefreshAutoResizeBox()
    {
        if (_autoResizeCheck == null) return;
        var profile = _viewModel.CurrentProfile;
        _refreshingAutoResizeBox = true;
        try
        {
            _autoResizeCheck.IsVisible = profile.OffersAutoResize;
            _autoResizeCheck.IsChecked = profile.AutoResize;
        }
        finally
        {
            _refreshingAutoResizeBox = false;
        }
    }

    /// <summary>
    /// Fills the size box for the profile's terminal and selects the profile's size.
    /// </summary>
    /// <remarks>
    /// A 3278 selects its model; a terminal that takes any size becomes editable and shows the
    /// stored size even when it is not one of the shortcuts; any other terminal shows its one
    /// size. Nothing is written to the profile while the box is refilled.
    /// </remarks>
    private void RefreshSizeBox()
    {
        if (_sizeCombo == null) return;
        string terminal = _viewModel.CurrentProfile.EmulatorType;
        _refreshingSizeBox = true;
        try
        {
            string[] items = TerminalSizeChoices.For(terminal);
            _sizeCombo.ItemsSource = items;
            // A 3278 lists its four models and also takes a larger screen typed in.
            _sizeCombo.IsEditable = TerminalSizeChoices.AcceptsTypedSize(terminal);
            ToolTip.SetTip(_sizeCombo, TerminalSizeChoices.AcceptsTypedSize(terminal) && TerminalSizeChoices.Is3270Display(terminal)
                ? "Pick a model, or type a larger screen such as 100x50 (the host is then told IBM-DYNAMIC)"
                : null);
            ShowSizeProblem(null);
            string wanted = (TerminalSizeChoices.Is3270Display(terminal) ? _viewModel.CurrentProfile.Ibm3270ScreenSize : null)
                ?? TerminalSizeChoices.LabelFor3278(terminal) ?? _viewModel.CurrentProfile.Size;
            _sizeCombo.SelectedItem = System.Array.IndexOf(items, wanted) >= 0 ? wanted : null;
            if (_sizeCombo.IsEditable)
                _sizeCombo.Text = wanted;
            else if (_sizeCombo.SelectedItem == null && items.Length > 0)
                _sizeCombo.SelectedItem = items[0];
        }
        finally
        {
            _refreshingSizeBox = false;
        }

        // The terminal decides the size box AND whether Auto resize is offered, so both follow
        // a change of terminal from the same place. The font box too.
        RefreshAutoResizeBox();
        RefreshFontBox();

        // A 3270 offers colour schemes and every other terminal colour pairs, so the colour list
        // follows a change of terminal as well. Loading writes nothing back.
        LoadColourControls(_viewModel.CurrentProfile);
    }

    /// <summary>
    /// Fills the font box with the fonts the profile's terminal offers and selects the profile's
    /// font, or the terminal's default when it has none.
    /// </summary>
    /// <remarks>
    /// A stored font the new terminal does not offer (the terminal was just changed from a 3270
    /// to a VT100, say) is cleared from the profile, so the saved connection cannot hold a font
    /// its terminal would refuse.
    /// </remarks>
    private void RefreshFontBox()
    {
        if (_fontCombo == null) return;
        var profile = _viewModel.CurrentProfile;
        string terminal = profile.EmulatorType;
        // Only a built-in font the terminal does not offer is cleared (the terminal was changed).
        // An installed font or a loaded file that is gone is kept and the note says so, so
        // reinstalling it brings the connection back as it was.
        if (profile.Font != null && IndexOfName(TerminalFontChoices.AllNames, profile.Font) >= 0
            && TerminalFontChoices.Check(terminal, profile.Font, out _) != null)
        {
            profile.Font = null;
        }

        // The same list Quick Connect and the View, Font menu show (TerminalFontChoices.Listed),
        // plus this window's own "load a file" entry at the end.
        var items = new List<string>(TerminalFontChoices.Listed(terminal));
        items.Add(LoadFontFileText);
        _refreshingFontBox = true;
        try
        {
            _fontCombo.ItemsSource = items.ToArray();
            _fontCombo.SelectedItem = TerminalFontChoices.Resolve(terminal, profile.Font);
            _fontCombo.IsEnabled = true;
        }
        finally
        {
            _refreshingFontBox = false;
        }

        RefreshFontSizeBox();
    }

    // Shows the connection's size, off for a dot font, and the note line.
    private void RefreshFontSizeBox()
    {
        if (_fontSizeBox == null || _fontNote == null) return;
        var profile = _viewModel.CurrentProfile;
        string font = TerminalFontChoices.Resolve(profile.EmulatorType, profile.Font);
        bool dot = TerminalFontChoices.IsDotFont(font);
        _refreshingFontBox = true;
        try
        {
            _fontSizeBox.IsEnabled = !dot;
            _fontSizeBox.Text = dot || profile.FontSize is not double size ? string.Empty : size.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            _refreshingFontBox = false;
        }

        string? note = TerminalFontChoices.MissingNote(profile.EmulatorType, profile.Font);
        if (note == null && dot)
        {
            note = "No size: the " + font + " font " + TerminalFontChoices.DotFontsHaveNoSize + ".";
        }

        ShowFontNote(note);
    }

    private void OnFontSizeTyped()
    {
        var profile = _viewModel.CurrentProfile;
        string font = TerminalFontChoices.Resolve(profile.EmulatorType, profile.Font);
        string? problem = TerminalFontChoices.CheckSize(font, _fontSizeBox!.Text, out double? size);
        if (problem != null)
        {
            // Half typed or out of range: nothing is stored until the box holds a size.
            ShowFontNote(problem);
            return;
        }

        profile.FontSize = size;
        ShowFontNote(TerminalFontChoices.MissingNote(profile.EmulatorType, profile.Font));
    }

    private void ShowFontNote(string? note)
    {
        if (_fontNote == null) return;
        _fontNote.Text = note ?? string.Empty;
        _fontNote.IsVisible = note != null;
    }

    /// <summary>
    /// Gets the line under the font size box, for the tests.
    /// </summary>
    internal string FontNoteShown => _fontNote != null && _fontNote.IsVisible ? _fontNote.Text ?? string.Empty : string.Empty;

    /// <summary>
    /// Loads a font file as the "Load font file..." entry does after the picker, for the tests and
    /// for the picker itself: copied into the fonts folder, selected, or refused in the note line.
    /// </summary>
    /// <param name="path">
    /// The .ttf or .otf file.
    /// </param>
    /// <returns>
    /// True when loaded and chosen.
    /// </returns>
    internal bool LoadFontFile(string path)
    {
        var profile = _viewModel.CurrentProfile;
        if (TerminalFontChoices.Catalogue is not RetroTerm.Desktop.Fonts.InstalledFonts fonts)
        {
            ShowFontNote("No font list here.");
            return false;
        }

        string? problem = fonts.TryLoadFile(path, out string? stored);
        if (problem != null)
        {
            RefreshFontBox();
            ShowFontNote("Not loaded: " + problem + ".");
            return false;
        }

        profile.Font = stored;
        RefreshFontBox();
        return true;
    }

    private async Task PickFontFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Load a monospaced font file",
            AllowMultiple = false,
            FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType("Font files") { Patterns = new[] { "*.ttf", "*.otf" } } },
        });
        string? path = files.Count > 0 ? files[0].Path.LocalPath : null;
        if (path == null)
        {
            RefreshFontBox();
            return;
        }

        LoadFontFile(path);
    }

    private static int IndexOfName(string[] names, string name)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(names[i], name.Trim(), StringComparison.OrdinalIgnoreCase)) return i;
        }

        return -1;
    }

    // Shows why a typed size was refused under the size box, or hides the line.
    private void ShowSizeProblem(string? problem)
    {
        if (_sizeProblem == null) return;
        _sizeProblem.Text = problem ?? string.Empty;
        _sizeProblem.IsVisible = problem != null;
    }

    private void SetProtocolRadio(string protocol)
    {
        if (_telnetRadio == null) return;

        _linePrinterRadio!.IsVisible = string.Equals(protocol, "LinePrinter", StringComparison.OrdinalIgnoreCase);

        // Suppress events while setting programmatically by just setting IsChecked directly
        if (string.Equals(protocol, "SSH", StringComparison.OrdinalIgnoreCase))
            _sshRadio!.IsChecked = true;
        else if (string.Equals(protocol, "Serial", StringComparison.OrdinalIgnoreCase))
            _serialRadio!.IsChecked = true;
        else if (string.Equals(protocol, "Gateway", StringComparison.OrdinalIgnoreCase))
            _gatewayRadio!.IsChecked = true;
        else if (string.Equals(protocol, "OpcomSimulator", StringComparison.OrdinalIgnoreCase))
            _opcomSimRadio!.IsChecked = true;
        else if (string.Equals(protocol, "TN3270", StringComparison.OrdinalIgnoreCase))
            _tn3270Radio!.IsChecked = true;
        else if (string.Equals(protocol, "LinePrinter", StringComparison.OrdinalIgnoreCase))
            _linePrinterRadio!.IsChecked = true;
        else
            _telnetRadio.IsChecked = true;
    }

    #endregion

    #region Button Handlers

    private void OnNewConnection()
    {
        _viewModel.NewProfile();
        LoadProfileIntoForm();

        var listBox = this.FindControl<ListBox>("ConnectionsListBox");
        if (listBox != null)
        {
            _suppressSelectionChange = true;
            listBox.SelectedIndex = -1;
            _suppressSelectionChange = false;
        }

        var deleteBtn = this.FindControl<Button>("DeleteBtn");
        if (deleteBtn != null) deleteBtn.IsEnabled = false;
    }

    private async Task OnSaveClick()
    {
        // A rule with no text or nothing to do is refused by number, on its own tab, before saving.
        string? autoReplyProblem = _autoReplyEditor?.Validate();
        if (autoReplyProblem != null)
        {
            SelectTab(6);
            if (_autoReplyStatus != null) _autoReplyStatus.Text = autoReplyProblem;
            return;
        }

        try
        {
            await _viewModel.SaveCurrentProfileAsync();

            _suppressSelectionChange = true;
            RebuildConnectionList();
            _suppressSelectionChange = false;

            LoadProfileIntoForm();
        }
        catch (Exception ex)
        {
            await ErrorDialogHelper.ShowErrorDialogAsync(this, $"Failed to save: {ex.Message}");
        }
    }

    private async Task OnConnectClick()
    {
        // If there are unsaved changes, prompt
        if (_viewModel.CurrentProfile.IsDirty && !string.IsNullOrWhiteSpace(_viewModel.CurrentProfile.Name))
        {
            var result = await ErrorDialogHelper.ShowSavePromptAsync(this,
                "Save changes before connecting?");

            if (result == "cancel") return;
            if (result == "save")
            {
                try
                {
                    await _viewModel.SaveCurrentProfileAsync();
                    RebuildConnectionList();
                }
                catch (Exception ex)
                {
                    await ErrorDialogHelper.ShowErrorDialogAsync(this, $"Failed to save: {ex.Message}");
                    return;
                }
            }
        }

        var parameters = _viewModel.CurrentProfile.ToConnectionParameters();

        // Mark as used if this is an existing profile
        if (!_viewModel.CurrentProfile.IsNew && _viewModel.SelectedConfiguration != null)
        {
            _viewModel.SelectedConfiguration.MarkAsUsed();
            try
            {
                var configManager = GetConfigManager();
                if (configManager != null)
                    await configManager.UpdateAsync(_viewModel.SelectedConfiguration);
            }
            catch { /* best effort */ }
        }

        Close(parameters);
    }

    private ConfigurationManager? GetConfigManager()
    {
        // Access via reflection since we only store the ViewModel
        var field = typeof(ConnectionsManagerViewModel).GetField("_configManager",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return field?.GetValue(_viewModel) as ConfigurationManager;
    }

    private async Task OnDeleteClick()
    {
        if (_viewModel.SelectedConfiguration == null) return;

        var confirmed = await ErrorDialogHelper.ShowConfirmDialogAsync(this,
            "Confirm Delete",
            $"Delete '{_viewModel.SelectedConfiguration.Name}'?",
            "Delete", "Cancel", isDanger: true);

        if (confirmed)
        {
            try
            {
                await _viewModel.DeleteSelectedAsync();
                RebuildConnectionList();

                var deleteBtn = this.FindControl<Button>("DeleteBtn");
                if (deleteBtn != null) deleteBtn.IsEnabled = false;

                // Load defaults
                LoadProfileIntoForm();
            }
            catch (Exception ex)
            {
                await ErrorDialogHelper.ShowErrorDialogAsync(this, $"Failed to delete: {ex.Message}");
            }
        }
    }

    #endregion

    #region Gateway / Serial Helpers

    private void RefreshGatewayTerminalList()
    {
        if (_gatewayStatusLabel == null) return;

        if (_gatewayListener == null || !_gatewayListener.IsListening)
        {
            _gatewayStatusLabel.Text = "Gateway listener is not active. Enable it in Preferences > Gateway.";
            return;
        }

        if (!_gatewayListener.IsEmulatorConnected)
        {
            _gatewayStatusLabel.Text = $"Listening on port {_gatewayListener.Port} \u2014 no emulator connected.";
            return;
        }

        var terminals = _gatewayListener.GetTerminals();
        _gatewayStatusLabel.Text = $"Emulator connected \u2014 {terminals.Count} terminal(s). Terminal selection happens in the terminal after connecting.";
    }

    private void RefreshSerialPorts()
    {
        if (_serialPortCombo == null) return;

        try
        {
            string[] ports = SerialPortList.Read(out string? problem);
            if (problem != null) System.Diagnostics.Debug.WriteLine(problem);

            // The connection's own port is the one to show, even when it is not plugged in now: a
            // list of only the ports present could not select a stored COM11 on a PC without one,
            // and the box then wrote an empty port (or the first port present) into the
            // connection just by opening it (found with BUGS.md B25). So the stored port is
            // added to the list when the system does not report it.
            string? wanted = _viewModel.CurrentProfile.PortName;
            if (string.IsNullOrEmpty(wanted))
            {
                wanted = _serialPortCombo.SelectedItem?.ToString();
            }
            if (!string.IsNullOrEmpty(wanted) && System.Array.IndexOf(ports, wanted) < 0)
            {
                var withStored = new string[ports.Length + 1];
                System.Array.Copy(ports, withStored, ports.Length);
                withStored[ports.Length] = wanted!;
                ports = withStored;
            }
            _serialPortCombo.ItemsSource = ports;

            if (!string.IsNullOrEmpty(wanted))
            {
                _serialPortCombo.SelectedIndex = System.Array.IndexOf(ports, wanted);
                return;
            }

            if (ports.Length > 0) _serialPortCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to enumerate serial ports: {ex.Message}");
        }
    }

    #endregion

    #region Control Factory Helpers

    private static StackPanel CreateLabeledTextBox(string label, out TextBox? textBox, string watermark = "")
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold
        });
        textBox = new TextBox
        {
            PlaceholderText = watermark,
            Background = BgDark,
            Foreground = TextPrimary,
            BorderBrush = BorderDark,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6),
            FontSize = 13
        };
        panel.Children.Add(textBox);
        return panel;
    }

    private static StackPanel CreateLabeledPasswordBox(string label, out TextBox? textBox)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold
        });
        textBox = new TextBox
        {
            PasswordChar = '\u25CF',
            Background = BgDark,
            Foreground = TextPrimary,
            BorderBrush = BorderDark,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6),
            FontSize = 13
        };
        panel.Children.Add(textBox);
        return panel;
    }

    /// <summary>
    /// Whether the profile's terminal is a 3270 display, which chooses a colour scheme rather
    /// than a foreground and background pair.
    /// </summary>
    private static bool Is3270Profile(ConnectionProfileViewModel profile)
        => TerminalSizeChoices.Is3270Display(profile.EmulatorType);

    /// <summary>
    /// Puts a 3270 colour scheme on the profile. "Background only" opens the colour picker for
    /// the background; cancelling it keeps the background the connection had, or, when it had
    /// none, puts the previous scheme back.
    /// </summary>
    /// <param name="profile">
    /// The profile being edited.
    /// </param>
    /// <param name="name">
    /// The scheme picked in the list.
    /// </param>
    private async Task ChooseColourSchemeAsync(ConnectionProfileViewModel profile, string name)
    {
        Ibm3270ColourScheme? scheme = Ibm3270ColourSchemes.Find(name, _schemeStore);
        if (scheme == null) return;
        _missingSchemeNote = null;

        if (scheme.UsesConnectionBackground)
        {
            var (fg, bg) = Ibm3270ColourSchemes.ScreenColours(scheme, profile.BackgroundColor);
            var result = await TerminalColourPickerDialog.ShowAsync(this, fg, bg);
            if (result != null)
            {
                profile.BackgroundColor = result.Background;
            }
            else if (!TerminalColourMath.TryParseHex(profile.BackgroundColor, out _))
            {
                SelectColourItem(_lastColourItem ?? Ibm3270ColourSchemes.Ibm3279Name);
                RefreshColourPreview(profile);
                return;
            }
        }

        // Stored by name, the default too: with no name, a connection that saved a background
        // would be read as "Background only" (Ibm3270ColourSchemes.Choose).
        profile.ColourScheme = scheme.Name;
        _lastColourItem = scheme.Name;
        RefreshColourPreview(profile);
    }

    /// <summary>
    /// The swatch for a 3270 profile: the scheme's background with the scheme's neutral colour,
    /// and for "Background only" the warning that some host colours may be hard to read.
    /// </summary>
    private void Refresh3270ColourPreview(ConnectionProfileViewModel profile)
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Choose(profile.ColourScheme, profile.BackgroundColor, _schemeStore);
        var (fg, bg) = Ibm3270ColourSchemes.ScreenColours(scheme, profile.BackgroundColor);
        if (_colourSwatch != null && _colourSwatchText != null &&
            TerminalColourMath.TryParseHex(fg, out var f) && TerminalColourMath.TryParseHex(bg, out var b))
        {
            _colourSwatch.Background = new SolidColorBrush(Color.FromRgb(b.R, b.G, b.B));
            _colourSwatchText.Foreground = new SolidColorBrush(Color.FromRgb(f.R, f.G, f.B));
        }

        if (_colourWarning != null)
        {
            string? warning = scheme.UsesConnectionBackground ? Ibm3270ColourSchemes.BackgroundOnlyWarning : null;
            if (_missingSchemeNote != null)
            {
                warning = warning == null ? _missingSchemeNote : _missingSchemeNote + " " + warning;
            }

            _colourWarning.Text = warning == null ? "" : "\u26A0 " + warning;
            _colourWarning.IsVisible = warning != null;
        }

        // Single phosphor is about the sixteen ANSI colours; a 3270 has its own in the scheme.
        if (_singlePhosphorCheck != null)
        {
            _singlePhosphorCheck.IsEnabled = false;
            ToolTip.SetTip(_singlePhosphorCheck, "A 3270 draws in its colour scheme; single phosphor is for ANSI terminals.");
        }
    }

    /// <summary>
    /// The Terminal Color list: Default, the built-in presets, the user's saved presets, Custom...
    /// </summary>
    private string[] BuildColourItems()
    {
        var items = new List<string> { DefaultColourItem };
        items.AddRange(ColourSchemeCatalogue.Names(ColourSchemeFamily.Text, _schemeStore));
        items.Add(CustomColourItem);
        return items.ToArray();
    }

    /// <summary>
    /// Opens the colour picker on this connection's colours and applies what it returns.
    /// </summary>
    /// <param name="restoreOnCancel">
    /// The list entry to put back when the picker is cancelled, or null to leave the list alone.
    /// </param>
    private async Task EditColoursAsync(string? restoreOnCancel)
    {
        var profile = _viewModel.CurrentProfile;
        var (fg, bg) = CurrentColourPair(profile);

        var result = await TerminalColourPickerDialog.ShowAsync(this, fg, bg);
        if (result == null)
        {
            if (restoreOnCancel != null) SelectColourItem(restoreOnCancel);
            return;
        }

        profile.ForegroundColor = result.Foreground;
        profile.BackgroundColor = result.Background;
        profile.ColourScheme = null;   // a pair of its own, no scheme
        _missingSchemeNote = null;
        LoadColourControls(profile);   // a preset saved in the picker is in the list now
    }

    /// <summary>
    /// The note shown when a connection names a colour scheme that no longer exists, or null.
    /// </summary>
    /// <param name="named">
    /// The scheme the connection names, or null.
    /// </param>
    /// <param name="family">
    /// The connection's family.
    /// </param>
    /// <param name="instead">
    /// What it draws in instead, in words.
    /// </param>
    private string? MissingSchemeNote(string? named, ColourSchemeFamily family, string instead)
    {
        if (string.IsNullOrWhiteSpace(named) || ColourSchemeCatalogue.Find(family, named, _schemeStore) != null)
        {
            return null;
        }

        return "The colour scheme \"" + named!.Trim() + "\" no longer exists, so this connection draws in " + instead + ".";
    }

    /// <summary>
    /// The colours the picker should start from: the connection's own, or what "Default" currently
    /// resolves to, so the picker never opens on a blank pair.
    /// </summary>
    private static (string Foreground, string Background) CurrentColourPair(ConnectionProfileViewModel profile)
    {
        if (TerminalColourMath.TryParseHex(profile.ForegroundColor, out _) &&
            TerminalColourMath.TryParseHex(profile.BackgroundColor, out _))
        {
            return (profile.ForegroundColor, profile.BackgroundColor);
        }

        // With the profile's terminal type, so a 3270 profile's picker opens on its black.
        var resolved = RetroTerm.Desktop.Themes.ThemeManager.Instance.ResolveTerminalColours(
            emulatorType: profile.EmulatorType);
        return (resolved.Foreground, resolved.Background);
    }

    private void SelectColourItem(string item)
    {
        if (_colorPresetCombo == null) return;
        var was = _suppressSelectionChange;
        _suppressSelectionChange = true;
        try
        {
            _colorPresetCombo.SelectedItem = item;
        }
        finally
        {
            _suppressSelectionChange = was;
        }
    }

    /// <summary>
    /// Brings the list, the swatch, the warning and the single-phosphor box in line with a profile.
    /// Nothing is written back to the profile, so loading a connection does not mark it changed -
    /// and a connection saved as single phosphor stays one.
    /// </summary>
    private void LoadColourControls(ConnectionProfileViewModel profile)
    {
        if (_colorPresetCombo == null) return;

        var was = _suppressSelectionChange;
        _suppressSelectionChange = true;
        try
        {
            if (Is3270Profile(profile))
            {
                string scheme = Ibm3270ColourSchemes.Choose(profile.ColourScheme, profile.BackgroundColor, _schemeStore).Name;
                _missingSchemeNote = MissingSchemeNote(profile.ColourScheme, ColourSchemeFamily.Ibm3270, scheme);
                _colorPresetCombo.ItemsSource = ColourSchemeCatalogue.Names(ColourSchemeFamily.Ibm3270, _schemeStore);
                _colorPresetCombo.SelectedItem = scheme;
                _lastColourItem = scheme;
                if (_singlePhosphorCheck != null) _singlePhosphorCheck.IsChecked = false;
            }
            else
            {
                _colorPresetCombo.ItemsSource = BuildColourItems();

                string selected;
                ColourScheme? named = ColourSchemeCatalogue.Find(ColourSchemeFamily.Text, profile.ColourScheme, _schemeStore);
                bool hasColours = TerminalColourMath.TryParseHex(profile.ForegroundColor, out _) &&
                                  TerminalColourMath.TryParseHex(profile.BackgroundColor, out _);
                if (named != null)
                {
                    selected = named.Name;
                }
                else if (!hasColours)
                {
                    selected = DefaultColourItem;
                }
                else
                {
                    // Matched on the two colours alone. The single-phosphor flag is its own box, so a
                    // single-phosphor Amber connection shows as "Amber" with the box ticked.
                    selected = TerminalColourPresets.FindByColours(profile.ForegroundColor, profile.BackgroundColor)?.Name
                               ?? CustomColourItem;
                }

                _colorPresetCombo.SelectedItem = selected;
                _lastColourItem = selected;
                _missingSchemeNote = MissingSchemeNote(profile.ColourScheme, ColourSchemeFamily.Text,
                    selected == DefaultColourItem ? "the default colours (Preferences, or the window theme)" : selected == CustomColourItem ? "its own saved colours" : selected);

                if (_singlePhosphorCheck != null) _singlePhosphorCheck.IsChecked = profile.SinglePhosphor;
            }
        }
        finally
        {
            _suppressSelectionChange = was;
        }

        RefreshColourPreview(profile);
    }

    /// <summary>
    /// Updates the swatch and the low-contrast warning, and switches the single-phosphor box off
    /// while the connection follows the default, because then the Preferences switch decides.
    /// </summary>
    private void RefreshColourPreview(ConnectionProfileViewModel profile)
    {
        if (Is3270Profile(profile))
        {
            Refresh3270ColourPreview(profile);
            return;
        }

        bool following = !(TerminalColourMath.TryParseHex(profile.ForegroundColor, out _) &&
                           TerminalColourMath.TryParseHex(profile.BackgroundColor, out _));
        var (fg, bg) = CurrentColourPair(profile);

        if (_colourSwatch != null && _colourSwatchText != null &&
            TerminalColourMath.TryParseHex(fg, out var f) && TerminalColourMath.TryParseHex(bg, out var b))
        {
            _colourSwatch.Background = new SolidColorBrush(Color.FromRgb(b.R, b.G, b.B));
            _colourSwatchText.Foreground = new SolidColorBrush(Color.FromRgb(f.R, f.G, f.B));
        }

        if (_colourWarning != null)
        {
            var warning = TerminalColourMath.ContrastWarning(fg, bg);
            if (_missingSchemeNote != null)
            {
                // Shown as it is, without the warning sign the contrast warning gets below.
                warning = warning == null ? _missingSchemeNote : _missingSchemeNote + " " + warning;
            }
            _colourWarning.Text = warning == null ? "" : "\u26A0 " + warning;
            _colourWarning.IsVisible = warning != null;
        }

        if (_singlePhosphorCheck != null)
        {
            _singlePhosphorCheck.IsEnabled = !following;
            ToolTip.SetTip(_singlePhosphorCheck, following
                ? "While this connection follows the default, single phosphor is set in Preferences."
                : null);
        }
    }

    private static StackPanel CreateLabeledComboBox(string label, out ComboBox? comboBox, string[] items)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = TextPrimary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold
        });
        comboBox = new ComboBox
        {
            Width = 200,
            Background = BgDark,
            Foreground = TextPrimary,
            BorderBrush = BorderDark,
            BorderThickness = new Thickness(1),
            SelectedIndex = 0
        };
        comboBox.ItemsSource = items;
        panel.Children.Add(comboBox);
        return panel;
    }

    #endregion
}
