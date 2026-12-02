//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RetroTerm.Core;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Kermit;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Core.Search;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Transfer;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;

namespace RetroTerm.Desktop;

public partial class MainWindow : Window
{
    // Tab management
    private readonly List<TabSession> _tabs = new();
    private TabSession? _activeTab;
    private readonly List<TerminalPopoutWindow> _popoutWindows = new();
    private bool _isClosingConfirmed;

    // Custom tab bar controls
    private StackPanel? _tabStrip;

    /// <summary>
    /// The status bar's display-size dropdown.
    /// </summary>
    private ComboBox? _zoomSelector;

    /// <summary>
    /// Set while the dropdown is being written to from code, so its selection-changed handler
    /// does not turn round and set the zoom it was only being told about.
    /// </summary>
    private bool _updatingZoomSelector;
    private ContentControl? _tabContent;

    // Per-tab header UI elements (for fast updates)
    private readonly Dictionary<Guid, Ellipse> _tabStatusDots = new();
    private readonly Dictionary<Guid, TextBlock> _tabTitleTexts = new();
    private readonly Dictionary<Guid, Button> _tabCloseButtons = new();
    private readonly Dictionary<Guid, Border> _tabHeaders = new();

    // Status bar controls
    // The shared frame (RetroFrame AppFrame); its StatusText is the bottom row's one status text.
    private RetroFrame.Avalonia.Controls.AppFrame? _frame;
    private TextBlock? _modeIndicator;
    private TextBlock? _connectionInfo;

    // The active tab's terminal status (IWindowStatusTerminal: a 3270's LU name and cursor
    // position), refreshed by _terminalStatusTimer because the cursor moves without any event the
    // window hears. The text is a snapshot the emulator writes when it paints, so the tick reads
    // no emulator state off the session thread.
    private TextBlock? _terminalStatusInfo;
    private DispatcherTimer? _terminalStatusTimer;
    private string? _savedStatusText;
    private readonly ConfigurationManager _configManager;

    /// <summary>
    /// A saved-connections file for the headless tests to use instead of the user's real one, or
    /// null for the real one. Read when a MainWindow is made.
    /// </summary>
    internal static string? ConfigPathForTesting { get; set; }

    // Search UI
    private Border? _searchBar;
    private TextBox? _searchTextBox;
    private TextBlock? _searchMatchCount;
    private ScrollbackSearch? _search;
    private List<SearchMatch>? _searchMatches;
    private int _currentMatchIndex = -1;
    private bool _searchBarVisible = false;

    // Virtual keyboard window
    private VirtualKeyboardWindow? _virtualKeyboardWindow;

    // Gateway
    private GatewayListener? _gatewayListener;
    private GatewaySettings? _gatewaySettings;
    private GatewayDiskSettings? _gatewayDiskSettings;
    private StackPanel? _gatewayStatus;
    // The gateway's status lights (UI style guide section 2). Their colours come from RetroFrame's
    // status-light classes, so from the theme; until 2 December 2026 they were Ellipses with fixed
    // green, red, yellow and grey fills that ignored the theme.
    private TextBlock? _gatewayLight;
    private TextBlock? _gatewayRxLight;
    private TextBlock? _gatewayTxLight;
    private DispatcherTimer? _gatewayActivityTimer;
    private long _gatewayLastRx;
    private long _gatewayLastTx;

    /// <summary>
    /// Sets a status light's state: one of the classes on, warning or fault, or off when
    /// <paramref name="state"/> is null; the tooltip says the state in words.
    /// </summary>
    /// <param name="light">
    /// A TextBlock with the class status-light.
    /// </param>
    /// <param name="state">
    /// on, warning, fault, or null for off.
    /// </param>
    /// <param name="words">
    /// The tooltip: what the light means in its current state.
    /// </param>
    internal static void SetStatusLight(TextBlock? light, string? state, string words)
    {
        if (light == null) return;
        light.Classes.Set("on", state == "on");
        light.Classes.Set("warning", state == "warning");
        light.Classes.Set("fault", state == "fault");
        ToolTip.SetTip(light, words);
    }

    // File transfer
    private FileTransferProgressWindow? _transferProgressWindow;
    private KermitDebugWindow? _kermitDebugWindow;
    private OpcomDebugWindow? _opcomDebugWindow;

    // Gateway terminal menu state (tabs in menu-selection mode)
    private readonly Dictionary<Guid, GatewayMenuState> _gatewayMenuTabs = new();

    // SSH login state (tabs in username/password prompt mode)
    private readonly Dictionary<Guid, SSHLoginState> _sshLoginTabs = new();

    // The built-in colour presets live in RetroTerm.Core (TerminalColourPresets.BuiltIn) together with
    // the ones the user saved, so the tab menu, the connection dialog and Preferences all read one
    // list. "Single phosphor" is not a preset: it is a switch that applies to any colour pair.
    // See TerminalColourPresets for why it stopped being two extra entries.

    /// <summary>
    /// Turns a SAVED CONNECTION's colours into the theme the renderer draws with.
    ///
    /// The single-phosphor flag has to be carried explicitly rather than worked out from the
    /// colours, because it cannot be worked out from them: a plain and a single-phosphor screen
    /// can store byte-for-byte identical foreground and background hex, and the flag is the only
    /// thing that tells them apart.
    /// </summary>
    internal static RetroTerm.Core.Terminal.Buffer.TerminalTheme BuildSavedConnectionTheme(
        RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters parameters)
        => BuildTerminalTheme(parameters.ForegroundColor!, parameters.BackgroundColor!,
            parameters.SinglePhosphor, parameters.DisplayName ?? "");

    /// <summary>
    /// Turns a pair of hex colours, and whether the screen is single-phosphor, into the theme the
    /// renderer draws with.
    /// </summary>
    /// <param name="foreground">Foreground hex.</param>
    /// <param name="background">Background hex.</param>
    /// <param name="singlePhosphor">Whether the sixteen ANSI colours collapse onto one hue.</param>
    /// <param name="name">A name for the theme. Display only.</param>
    /// <param name="ansiColours">
    /// The sixteen ANSI colours of a user's colour scheme, or null for the canonical palette.
    /// Single phosphor wins over them: a one-colour screen has no other hues to show.
    /// </param>
    internal static RetroTerm.Core.Terminal.Buffer.TerminalTheme BuildTerminalTheme(
        string foreground, string background, bool singlePhosphor, string name = "",
        IReadOnlyList<string>? ansiColours = null)
    {
        var fg = Color.Parse(foreground);
        var bg = Color.Parse(background);
        var fgRgb = (fg.R, fg.G, fg.B);
        var bgRgb = (bg.R, bg.G, bg.B);

        if (singlePhosphor)
        {
            return RetroTerm.Core.Terminal.Buffer.TerminalTheme.Monochrome(name, fgRgb, bgRgb);
        }

        if (ansiColours != null && ansiColours.Count == 16)
        {
            var colours = new (byte R, byte G, byte B)[16];
            for (int i = 0; i < 16; i++)
            {
                var c = Color.Parse(ansiColours[i]);
                colours[i] = (c.R, c.G, c.B);
            }

            return RetroTerm.Core.Terminal.Buffer.TerminalTheme.Custom(name, fgRgb, bgRgb, colours);
        }

        return RetroTerm.Core.Terminal.Buffer.TerminalTheme.Colour(name, fgRgb, bgRgb);
    }

    /// <summary>
    /// Gives a tab its colours and remembers which they are. The order, first that applies wins:
    /// the colours the user picked for this tab, the connection's saved colours, the terminal type's
    /// own default (black for a 3270), the default set in Preferences, and last the pair that goes
    /// with the window theme.
    /// </summary>
    /// <param name="tab">The tab to colour.</param>
    /// <param name="parameters">
    /// The connection's parameters, or null for a tab with no connection yet. Null makes the tab
    /// take the default or the theme's pair.
    /// </param>
    private void ApplyTerminalColours(TabSession tab, RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters? parameters)
    {
        // A pair the user picked from this tab's own menu outranks everything saved elsewhere.
        // A 3270 is drawn in the colour scheme its terminal holds now: the connection's, or one
        // chosen on the open tab since (the tab menu, COLOURSCHEME). The tab's own preset choice
        // does not apply to it; its menu offers the schemes instead.
        string? colourScheme = parameters?.ColourScheme;
        string? background = parameters?.BackgroundColor;
        var overrideColours = tab.TabColourOverride;
        if (tab.Session.Emulator is RetroTerm.Core.Configuration.IColourSchemeTerminal schemeTerminal)
        {
            colourScheme = schemeTerminal.ColourScheme.Name;
            background = schemeTerminal.ColourSchemeBackground;
            overrideColours = null;
        }

        var resolved = overrideColours ?? Themes.ThemeManager.Instance.ResolveTerminalColours(
            parameters?.ForegroundColor, background, parameters?.SinglePhosphor ?? false,
            parameters?.EmulatorType ?? tab.EmulatorType, colourScheme);

        try
        {
            tab.Control.SetTheme(BuildTerminalTheme(
                resolved.Foreground, resolved.Background, resolved.SinglePhosphor, parameters?.DisplayName ?? "", resolved.AnsiColours));
            tab.CurrentColours = resolved;
        }
        catch
        {
            // A colour that will not parse leaves the terminal on what it had.
        }
    }

    /// <summary>
    /// Re-applies colours to every open tab that does not carry its own choice. Called when the
    /// window theme or the Preferences default changes, so open terminals follow immediately.
    /// </summary>
    private void RefreshTerminalColours()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            ApplyTerminalColours(tab, tab.LastConnectionParameters);
        }
    }

    // Tab header colours, read from the active theme each time a header is styled (B41, fixed
    // 2 December 2026). They were fixed dark colours until then, so in a light theme the tab
    // strip stayed dark. A theme change restyles every header (RestyleTabHeaders).
    // As RetroFrame's page tabs in RetroAdmin (2 December 2026): the strip sits on the page colour
    // (the window colour), the tab in front is filled with the panel colour and underlined in the
    // accent, the others have no fill of their own.
    private static IBrush TabActiveBackground => Themes.ThemeBrushes.Get("PanelBackgroundBrush");
    private static IBrush TabInactiveBackground => Brushes.Transparent;
    private static IBrush TabHoverBackground => Themes.ThemeBrushes.Get("HoverBackgroundBrush");
    private static IBrush TabAccent => Themes.ThemeBrushes.Get("AccentBrush");
    private static IBrush TabActiveText => Themes.ThemeBrushes.Get("PrimaryTextBrush");
    private static IBrush TabInactiveText => Themes.ThemeBrushes.Get("SecondaryTextBrush");
    private static readonly SolidColorBrush s_connectedDot = new(Color.Parse("#4EC9B0"));
    private static readonly SolidColorBrush s_transparent = new(Colors.Transparent);

    public MainWindow()
    {
        InitializeComponent();
        _configManager = new ConfigurationManager(ConfigPathForTesting);
        InitializeTabSystem();
        InitializeSearch();
        InitializeGateway();
        InitializeFavorites();

        // Terminals that use the default colours or the window theme's pair follow both live. The
        // subscriptions are on a process-wide singleton, so they are dropped when the window closes.
        Action followColours = () => Avalonia.Threading.Dispatcher.UIThread.Post(RefreshTerminalColours);
        Action restyleTabs = () => Avalonia.Threading.Dispatcher.UIThread.Post(RestyleTabHeaders);
        Themes.ThemeManager.Instance.ThemeChanged += followColours;
        Themes.ThemeManager.Instance.ThemeChanged += restyleTabs;
        Themes.ThemeManager.Instance.TerminalDefaultsChanged += followColours;
        Closed += (_, _) =>
        {
            Themes.ThemeManager.Instance.ThemeChanged -= followColours;
            Themes.ThemeManager.Instance.ThemeChanged -= restyleTabs;
            Themes.ThemeManager.Instance.TerminalDefaultsChanged -= followColours;
        };

        KeyDown += OnWindowKeyDown;

        // Open where it was left: size, place, monitor and maximised (UI style guide).
        RememberPlacementInApp(this, "main");

        // No size saved (a first run): once laid out, make room for the Welcome page beside the
        // open side panel. A saved size is the user's and is kept.
        if (Avalonia.Application.Current is App && Themes.ThemeManager.Instance.PlacementFor("main").Width <= 0)
        {
            Opened += (_, _) => Dispatcher.UIThread.Post(FitTheWelcomePage, DispatcherPriority.Loaded);
        }

        // TUNNEL routing, not the bubble-routed OnWindowKeyDown above. TerminalCanvas.OnKeyDown
        // claims a plain Enter unconditionally - it maps it through the keyboard mapper and marks
        // it Handled without ever asking whether a session is connected, because that is
        // TerminalSession.SendBytesAsync's job further downstream. A bubble-routed handler on the
        // window never sees the event once the focused canvas has already handled it. Tunnel
        // routing runs top-down, before the canvas gets a turn, so this is the only place able to
        // intercept Enter ahead of it. Found 31 August 2026 the first time this was written as a
        // bubble handler and a test proved it dead code - never once observed to run.
        AddHandler(KeyDownEvent, OnEnterReconnectsTunnel, RoutingStrategies.Tunnel);

        // Keyboard capture: the release key and the "Keys:" text in the bottom row.
        InitialiseKeyboardCapture();
    }

    /// <summary>
    /// Enter reconnects a disconnected tab, alongside the existing Connection -> Reconnect menu
    /// path - not instead of it.
    /// </summary>
    /// <remarks>
    /// The disconnected notice (<see cref="ShowDisconnectionNotice"/>) already tells the reader
    /// "Reconnect with Connection -> Reconnect", naming the menu as the only way; Ronny asked
    /// for Enter to do the same thing. Guarded by <see cref="CanReconnect"/>, the SAME check the
    /// menu item itself uses, so this can only ever fire in exactly the state where that menu item
    /// is enabled - an ordinary Enter keystroke to a connected session, or one with no
    /// <c>LastConnectionParameters</c> to go back to, is left alone and reaches the canvas exactly
    /// as it always did.
    /// </remarks>
    private void OnEnterReconnectsTunnel(object? sender, KeyEventArgs e)
    {
        // An Enter aimed at a control that has its own Enter (a side-panel row, a button, a text
        // box, a list, a menu) belongs to that control. Found 2 December 2026: with a
        // disconnected tab in front, Enter on a side panel row reconnected that tab instead of
        // opening the row's connection (UI style guide section 3).
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && !EnterBelongsToAControl(e.Source) && EnterShouldReconnect(_activeTab))
        {
            OnReconnectClick(null, null!);
            e.Handled = true;
        }
    }

    // Whether the key's target is, or is inside, a control that does something with Enter itself.
    private static bool EnterBelongsToAControl(object? source)
    {
        for (var visual = source as Visual; visual != null; visual = global::Avalonia.VisualTree.VisualExtensions.GetVisualParent(visual))
        {
            if (visual is Button or TextBox or ComboBox or ListBoxItem or MenuItem)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether an unmodified Enter on this tab means "reconnect", rather than being a keystroke
    /// the tab is waiting for.
    /// </summary>
    /// <remarks>
    /// <para><b>The SSH password that "did not work", 27 September 2026</b></para>
    /// A tab showing the in-terminal SSH login prompt, or the gateway terminal menu, is NOT
    /// connected and DOES have parameters to go back to - so <see cref="CanReconnect"/> was true
    /// while the user typed a password, and the Enter that ended the line went to this tunnel
    /// handler instead of the prompt. That restarted the connect from the saved parameters, which
    /// had no password, cleared the typed one and printed "Password:" again. Saving both the user
    /// name and the password never went through the prompt, which is why only that case worked.
    /// A tab waiting on one of those prompts owns its Enter key.
    /// </remarks>
    /// <param name="tab">
    /// The active tab, or null when there is none.
    /// </param>
    /// <returns>
    /// True when Enter should start a reconnect.
    /// </returns>
    private bool EnterShouldReconnect(TabSession? tab)
    {
        return CanReconnect(tab)
            && !_sshLoginTabs.ContainsKey(tab!.Id)
            && !_gatewayMenuTabs.ContainsKey(tab.Id);
    }

    private async void InitializeFavorites()
    {
        try
        {
            await _configManager.LoadAsync();
            BuildFavoritesSubmenu();
            // The side panel lists the saved connections, which are only known from here on.
            RefreshSidePanel();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load favorites: {ex.Message}");
        }

        _configManager.ConfigurationsChanged += () =>
        {
            Dispatcher.UIThread.Post(BuildFavoritesSubmenu);
        };
    }

    private void InitializeSearch()
    {
        // Search bar will be created when needed
    }

    private async void InitializeGateway()
    {
        _gatewayStatus = this.FindControl<StackPanel>("GatewayStatus");
        _gatewayLight = this.FindControl<TextBlock>("GatewayLight");
        _gatewayRxLight = this.FindControl<TextBlock>("GatewayRxLight");
        _gatewayTxLight = this.FindControl<TextBlock>("GatewayTxLight");

        // RX/TX lights: lit for one 100 ms tick after any WebSocket message moved. The counters
        // are Interlocked in GatewayStatistics, so reading them here races with nothing.
        _gatewayActivityTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _gatewayActivityTimer.Tick += OnGatewayActivityTick;
        _gatewayActivityTimer.Start();
        _gatewayListener = new GatewayListener();
        _gatewaySettings = GatewaySettings.Load();
        _gatewayDiskSettings = GatewayDiskSettings.Load();

        _gatewayListener.EmulatorConnected += OnGatewayStatusChanged;
        _gatewayListener.EmulatorDisconnected += OnGatewayStatusChanged;
        _gatewayListener.TerminalListChanged += OnGatewayStatusChanged;
        _gatewayListener.DiskWorkerConnected += OnGatewayStatusChanged;
        _gatewayListener.DiskWorkerDisconnected += OnGatewayStatusChanged;
        // So the indicator disappears the moment the gateway is switched off in Preferences,
        // instead of sitting there naming a port that is no longer open.
        _gatewayListener.ListeningChanged += OnGatewayStatusChanged;

        // Open any configured disk images
        _gatewayListener.OpenDiskImages(_gatewayDiskSettings);

        // Let the Preferences window reach the gateway. A provider rather than a constructor
        // argument, because Preferences is opened from several places and none of them should
        // have to know the gateway exists.
        Views.PreferencesView.GatewayListenerProvider = () => _gatewayListener;
        Views.PreferencesView.GatewaySettingsProvider = () => _gatewaySettings;

        // The Ethernet mapping is an APPLICATION setting, so it is applied at start rather than
        // waiting for someone to open Preferences. "none" is the default and costs nothing.
        _gatewayListener.ConfigureEthernet(
            Themes.ThemeManager.Instance.BuildEthernetSpec(),
            Themes.ThemeManager.Instance.EthernetSegment);

        // Capture starts with the gateway when Preferences says so.
        Helpers.EthernetCaptureSetting.Apply(_gatewayListener, Themes.ThemeManager.Instance);
        _gatewayListener.EthernetCaptureChanged += () => Dispatcher.UIThread.Post(UpdateCaptureStatus);

        if (_gatewaySettings.Enabled)
        {
            try
            {
                await _gatewayListener.StartAsync(_gatewaySettings.Port);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to start Gateway listener: {ex.Message}");
            }
        }

        UpdateGatewayStatus();
    }

    private void OnGatewayStatusChanged()
    {
        Dispatcher.UIThread.Post(UpdateGatewayStatus);
    }

    private void UpdateGatewayStatus()
    {
        if (_gatewayStatus == null || _gatewayListener == null) return;

        // Nothing at all unless the gateway is enabled in Preferences.
        bool enabled = _gatewaySettings?.Enabled == true;
        _gatewayStatus.IsVisible = enabled;
        if (!enabled) return;

        bool connected = _gatewayListener.IsEmulatorConnected;
        bool listening = _gatewayListener.IsListening;
        var stats = _gatewayListener.Statistics;
        string state = connected ? "emulator connected"
            : listening ? "listening, no emulator" : "not listening (port in use?)";

        // On with an emulator, off while waiting for one (nothing is wrong), a fault when the
        // gateway cannot listen at all.
        SetStatusLight(_gatewayLight, connected ? "on" : listening ? null : "fault", "Gateway " + state);
        ToolTip.SetTip(_gatewayStatus,
            $"Gateway {state} (port {_gatewayListener.Port})\n" +
            $"Received: {stats.WsReceivedMessages:N0} packets, {stats.WsReceivedBytes:N0} bytes\n" +
            $"Sent: {stats.WsSentMessages:N0} packets, {stats.WsSentBytes:N0} bytes");
    }

    private void OnGatewayActivityTick(object? sender, EventArgs e)
    {
        if (_gatewayListener == null || _gatewayStatus == null) return;

        // The connection LED, the tooltip and showing/hiding (Preferences can enable or disable
        // the gateway at any time) once a second, every tenth tick.
        if (++_gatewayStatusTicks % 10 == 0) UpdateGatewayStatus();
        if (!_gatewayStatus.IsVisible) return;

        if (_gatewayStatusTicks % 5 == 0) UpdateCaptureStatus();   // frame count twice a second

        var stats = _gatewayListener.Statistics;
        long rx = stats.WsReceivedMessages;
        long tx = stats.WsSentMessages;
        SetStatusLight(_gatewayRxLight, rx != _gatewayLastRx ? "on" : null,
            rx != _gatewayLastRx ? "Receiving from the emulator" : "Nothing received just now");
        SetStatusLight(_gatewayTxLight, tx != _gatewayLastTx ? "on" : null,
            tx != _gatewayLastTx ? "Sending to the emulator" : "Nothing sent just now");
        _gatewayLastRx = rx;
        _gatewayLastTx = tx;
    }

    private int _gatewayStatusTicks;

    /// <summary>The capture part of the status bar: hidden unless capture is enabled in
    /// Preferences; the PCAP light is on while writing, a warning while paused, off when stopped.</summary>
    private void UpdateCaptureStatus()
    {
        var panel = this.FindControl<StackPanel>("CaptureStatus");
        if (panel == null || _gatewayListener == null) return;

        bool enabled = Themes.ThemeManager.Instance.EthernetCaptureEnabled;
        panel.IsVisible = enabled;
        if (!enabled) return;

        var light = this.FindControl<TextBlock>("CaptureLight");
        var text = this.FindControl<TextBlock>("CaptureText");
        var pause = this.FindControl<Button>("CapturePauseButton");
        var stop = this.FindControl<Button>("CaptureStopButton");

        string? path = _gatewayListener.EthernetCapturePath;
        bool running = path != null;
        bool paused = running && _gatewayListener.EthernetCapturePaused;

        SetStatusLight(light, !running ? null : paused ? "warning" : "on",
            !running ? "Ethernet capture stopped" : paused ? "Ethernet capture paused" : "Ethernet capture writing");
        if (text != null)
        {
            text.Text = !running ? "pcap stopped"
                : $"pcap {(paused ? "paused" : "rec")} {_gatewayListener.EthernetCaptureFrames:N0}";
        }
        if (pause != null)
        {
            pause.IsEnabled = running;
            pause.Content = paused ? "Continue" : "Pause";
        }
        if (stop != null) stop.Content = running ? "Stop" : "Start";
        ToolTip.SetTip(panel, running
            ? $"Ethernet capture: {path}"
            : "Ethernet capture stopped. Start writes a new file.");
    }

    private void OnCapturePauseClick(object? sender, RoutedEventArgs e)
    {
        if (_gatewayListener?.EthernetCapturePath == null) return;
        _gatewayListener.EthernetCapturePaused = !_gatewayListener.EthernetCapturePaused;
        UpdateCaptureStatus();
    }

    /// <summary>Stop closes the file; Start opens a new one with a fresh date and time.</summary>
    private void OnCaptureStopClick(object? sender, RoutedEventArgs e)
    {
        if (_gatewayListener == null) return;

        if (_gatewayListener.EthernetCapturePath != null)
        {
            _gatewayListener.StopEthernetCapture();
        }
        else
        {
            string? error = Helpers.EthernetCaptureSetting.StartNew(_gatewayListener, Themes.ThemeManager.Instance);
            if (error != null) ShowError($"Capture not started: {error}");
        }
        UpdateCaptureStatus();
    }

    // ───────────────────────────────────────────────────────────────────
    // Tab System (custom tab bar — no TabControl)
    // ───────────────────────────────────────────────────────────────────

    private void InitializeTabSystem()
    {
        _tabStrip = this.FindControl<StackPanel>("TabStrip");
        _tabContent = this.FindControl<ContentControl>("TabContent");
        _frame = this.FindControl<RetroFrame.Avalonia.Controls.AppFrame>("Frame");
        _frame!.SettingsCommand = new SettingsGearCommand(this);
        TextBlock? version = this.FindControl<TextBlock>("VersionText");
        if (version != null) version.Text = "v" + BuildInfo.Version;
        InitializeSidePanel();

        // The red error strip's Dismiss button (RetroFrame raises ErrorDismissed; the app clears it).
        _frame.ErrorDismissed += (_, _) => _frame.ErrorMessage = null;
        _zoomSelector = this.FindControl<ComboBox>("ZoomSelector");
        BuildZoomSelector();
        _modeIndicator = this.FindControl<TextBlock>("ModeIndicator");
        _connectionInfo = this.FindControl<TextBlock>("ConnectionInfo");
        _terminalStatusInfo = this.FindControl<TextBlock>("TerminalStatusInfo");
        _terminalStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _terminalStatusTimer.Tick += (_, _) => UpdateTerminalStatusInfo();
        _terminalStatusTimer.Start();

        // Apply style class to "+" button
        var newTabButton = this.FindControl<Button>("NewTabButton");
        if (newTabButton != null)
        {
            newTabButton.Classes.Add("NewTabButton");
        }

        // The scroll buttons and the all-sessions list beside it.
        InitializeTabOverflow();

        // Every terminal the factory can build, openable without saving a connection first.
        BuildNewTabAsSubmenu();

        // And the same list again, this time changing the tab you are already looking at.
        BuildEmulationSubmenu();
        BuildFontSubmenu();

        // Create initial tab
        // Sized by the terminal, not by a literal: the profile knows its own screen.
        var (startWidth, startHeight) = EmulatorFactory.GetRecommendedSize("VT100");
        var tab = CreateTab("VT100", startWidth, startHeight);
        ShowWelcomeMessage(tab);
        UpdateStatusDisplay();

        // Start the localhost MCP server so an LLM can drive these tabs
        // (fire-and-forget: a failure is logged, never blocks startup).
        _ = InitializeMcpServerAsync();
    }

    private TabSession CreateTab(string emulatorType, int width, int height)
    {
        // 1. Create emulator
        var emulator = EmulatorFactory.CreateEmulator(emulatorType, width, height);
        if (emulator is not TerminalEmulatorBase emulatorBase)
            throw new InvalidOperationException($"Failed to create emulator: {emulatorType}");

        return CreateTab(emulatorType, emulatorBase);
    }

    // A tab around a terminal already built: the connect paths build theirs from the whole
    // connection (EmulatorFactory.CreateForConnection(parameters)), which carries what the type name
    // alone does not, such as a 3278's larger screen.
    private TabSession CreateTab(string emulatorType, TerminalEmulatorBase emulatorBase)
    {
        // 2. Create session
        var session = new TerminalSession(emulatorBase, "RetroTerm");

        // 3. Create terminal control
        var control = new TerminalControl();
        control.SetEmulator(emulatorBase);

        // 4. Create TabSession
        var tab = new TabSession(session, control)
        {
            EmulatorType = emulatorType
        };

        // Colour the new terminal from the Preferences default or the window theme's pair, so a
        // tab that never connects through a saved connection still matches the rest of the window.
        // A connection that saved its own colours overrides this when it opens.
        ApplyTerminalColours(tab, null);

        // A new 3270 tab starts with the cursor chosen in Preferences (blinking underline unless
        // changed; Ronny, 30 November 2026). Only here, when the tab is made, before its session
        // runs: an open tab keeps its cursor, and CURSR BLINK / ALT CURSR switch it from there.
        if (emulatorBase is RetroTerm.Core.Terminal.Emulators.IStartCursorTerminal startCursorTerminal)
        {
            startCursorTerminal.SetStartCursor(Themes.ThemeManager.Instance.Ibm3270StartCursor);
        }

        // The ISPF action-bar shortcut's modifiers, from Preferences (Ronny, 1 December 2026).
        // New tabs only, like the cursor above.
        if (emulatorBase is RetroTerm.Core.Terminal.Emulators.IIspfMenuKeyTerminal ispfMenuKeyTerminal)
        {
            ispfMenuKeyTerminal.IspfMenuKey = Themes.ThemeManager.Instance.Ibm3270IspfMenuKey;
        }

        // A 3270 tab's colour scheme changed (the connection, the tab menu, COLOURSCHEME): the
        // background and the cursor follow at once. Raised on the thread that chose it.
        if (emulatorBase is RetroTerm.Core.Configuration.IColourSchemeTerminal schemeTerminal)
        {
            schemeTerminal.ColourSchemeChanged += () =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyTerminalColours(tab, tab.LastConnectionParameters));
        }

        // 5. Wire session events with active-tab guards
        session.StatusChanged += (status) => OnTabStatusChanged(tab, status);
        session.ErrorOccurred += (ex) => OnTabError(tab, ex);
        session.DisplayInvalidated += () => OnTabDisplayInvalidated(tab);
        // Connection-drop hook: reads the tab's CURRENT parameters at fire time, so
        // one subscription covers every reconnect (see MainWindow.Mcp.cs).
        session.ConnectionLost += (reason) => OnTabConnectionLost(tab, reason);
        // An automatic reply fired: run its script, say so on the status bar (MainWindow.AllTabs.cs).
        session.AutoReplyFired += (rule, problem) => OnTabAutoReplyFired(tab, rule, problem);

        // The terminal type changed underneath a live connection. ONE subscription covers the View
        // menu, a .rts script and an MCP call alike, because all three go through the session - so
        // the canvas cannot end up rewired by one route and stale by another.
        session.EmulatorChanged += replacement => OnTabEmulatorChanged(tab, replacement);

        // 6. Wire control events
        control.InputReceived += (input) => OnTabInput(tab, input);
        control.KeyMirrored += (vk, mods, pressed) => OnTabKeyMirrored(tab, vk, mods, pressed);
        control.ScrollOffsetChanged += (offset) => OnTabScrollOffsetChanged(tab, offset);
        control.RegisGraphicsInputChanged += (mode) => OnTabRegisGraphicsInputChanged(tab, mode);

        // The window drives the terminal size: wired in the TabSession constructor, which links
        // the control to its session (moved there 28 November 2026 so a headless test drives the
        // same wiring the window uses).

        // Ctrl+plus, Ctrl+minus and Ctrl+0 change the zoom from the keyboard. The dropdown has
        // to follow, or the status bar would claim a size the terminal is not at.
        control.ZoomChanged += percent =>
        {
            if (ReferenceEquals(tab, _activeTab)) SyncZoomSelector(percent);
        };

        // The special-keys bar follows this tab's choice while it is in front.
        WatchSpecialKeys(tab);

        // 7. Create tab header + add to strip
        var header = CreateTabHeader(tab);
        _tabs.Add(tab);
        _tabStrip?.Children.Add(header);

        // One more tab may be the one that no longer fits.
        UpdateTabScrollButtons();

        // 8. Select the new tab
        SelectTab(tab);

        return tab;
    }

    /// <summary>
    /// A freshly filled Terminal Color menu for a tab, so a test can click its items.
    /// </summary>
    /// <param name="tab">The tab the menu belongs to.</param>
    internal MenuItem BuildTerminalColourMenuForTesting(TabSession tab)
    {
        var menu = new MenuItem { Header = "Terminal Color" };
        PopulateTerminalColourMenu(tab, menu);
        return menu;
    }

    /// <summary>
    /// Fills a tab's Terminal Color menu: Default, the built-in presets, the user's saved presets,
    /// Custom..., and the single-phosphor switch.
    /// </summary>
    /// <param name="tab">The tab the menu belongs to.</param>
    /// <param name="menu">The submenu to fill. Any items it has are replaced.</param>
    private void PopulateTerminalColourMenu(TabSession tab, MenuItem menu)
    {
        menu.Items.Clear();

        // A 3270 tab offers its colour schemes (Ronny, 30 November 2026), through COLOURSCHEME,
        // the same command scripts and MCP use; the tab redraws at once.
        if (tab.Session.Emulator is RetroTerm.Core.Configuration.IColourSchemeTerminal schemeTerminal)
        {
            string current3270 = schemeTerminal.ColourScheme.Name;
            string[] names = RetroTerm.Core.Configuration.ColourSchemeCatalogue.Names(RetroTerm.Core.Configuration.ColourSchemeFamily.Ibm3270);
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                var item = new MenuItem
                {
                    Header = name,
                    ToggleType = MenuItemToggleType.Radio,
                    IsChecked = string.Equals(name, current3270, StringComparison.Ordinal),
                };
                item.Click += (_, _) => _ = ChangeTabColourSchemeAsync(tab, name);
                menu.Items.Add(item);
            }

            return;
        }
        var current = tab.CurrentColours;

        var defaultItem = new MenuItem
        {
            Header = "Default (connection, Preferences or theme)",
            ToggleType = MenuItemToggleType.Radio,
            IsChecked = tab.TabColourOverride == null,
        };
        defaultItem.Click += (_, _) =>
        {
            tab.TabColourOverride = null;
            tab.ColorPreset = null;
            ApplyTerminalColours(tab, tab.LastConnectionParameters);
        };
        menu.Items.Add(defaultItem);
        menu.Items.Add(new Separator());

        foreach (var preset in RetroTerm.Core.Configuration.TerminalColourPresets.BuiltIn)
            menu.Items.Add(CreateColourPresetItem(tab, preset, current));

        var saved = RetroTerm.Core.Configuration.UserTerminalColourStore.Default.Presets;
        if (saved.Count > 0)
        {
            menu.Items.Add(new Separator());
            foreach (var preset in saved)
                menu.Items.Add(CreateColourPresetItem(tab, preset, current));
        }

        menu.Items.Add(new Separator());

        var customItem = new MenuItem { Header = "Custom..." };
        customItem.Click += async (_, _) =>
        {
            var from = tab.CurrentColours;
            var result = await Views.TerminalColourPickerDialog.ShowAsync(
                this, from?.Foreground, from?.Background);
            if (result == null) return;

            SetTabColours(tab, result.Foreground, result.Background, result.SavedPresetName ?? "Custom");
        };
        menu.Items.Add(customItem);

        var phosphorItem = new MenuItem
        {
            Header = "Single phosphor (ANSI colours as brightness)",
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = current?.SinglePhosphor ?? false,
        };
        phosphorItem.Click += (_, _) =>
        {
            var now = tab.CurrentColours;
            if (now == null) return;
            tab.TabColourOverride = new Themes.ResolvedTerminalColours(
                now.Foreground, now.Background, !now.SinglePhosphor, Themes.TerminalColourSource.Tab, now.AnsiColours);
            ApplyTerminalColours(tab, tab.LastConnectionParameters);
        };
        menu.Items.Add(phosphorItem);

        if (saved.Count > 0)
        {
            var removeMenu = new MenuItem { Header = "Remove Saved Preset" };
            foreach (var preset in saved)
            {
                var name = preset.Name;
                var removeItem = new MenuItem { Header = name };
                removeItem.Click += (_, _) => RetroTerm.Core.Configuration.UserTerminalColourStore.Default.Remove(name);
                removeMenu.Items.Add(removeItem);
            }
            menu.Items.Add(removeMenu);
        }
    }

    /// <summary>
    /// One preset entry: a small foreground-on-background swatch and the preset's name. Picking it
    /// colours this tab only, and keeps the tab's single-phosphor setting.
    /// </summary>
    private MenuItem CreateColourPresetItem(
        TabSession tab, RetroTerm.Core.Configuration.TerminalColourPreset preset, Themes.ResolvedTerminalColours? current)
    {
        var item = new MenuItem
        {
            ToggleType = MenuItemToggleType.Radio,
            IsChecked = tab.TabColourOverride != null && current != null
                        && string.Equals(current.Foreground, preset.Foreground, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(current.Background, preset.Background, StringComparison.OrdinalIgnoreCase),
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(new Border
        {
            Width = 20,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.Parse(preset.Background)),
            BorderBrush = new SolidColorBrush(Color.Parse("#555555")),
            BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = "A",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.Parse(preset.Foreground)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        panel.Children.Add(new TextBlock { Text = preset.Name, VerticalAlignment = VerticalAlignment.Center });
        item.Header = panel;

        item.Click += (_, _) => SetTabColours(tab, preset.Foreground, preset.Background, preset.Name);
        return item;
    }

    /// <summary>
    /// Colours one tab by the user's choice. It keeps the tab's single-phosphor setting, and from
    /// then on the tab ignores theme and Preferences changes until "Default" is chosen again.
    /// </summary>
    private void SetTabColours(TabSession tab, string foreground, string background, string presetName)
    {
        var mono = tab.CurrentColours?.SinglePhosphor ?? false;

        // A user's own text scheme brings its sixteen ANSI colours along.
        var scheme = RetroTerm.Core.Configuration.ColourSchemeCatalogue.Find(
            RetroTerm.Core.Configuration.ColourSchemeFamily.Text, presetName);
        tab.TabColourOverride = new Themes.ResolvedTerminalColours(
            foreground, background, mono, Themes.TerminalColourSource.Tab, scheme?.AnsiColoursIfChanged());
        tab.ColorPreset = presetName;
        ApplyTerminalColours(tab, tab.LastConnectionParameters);
    }

    private Border CreateTabHeader(TabSession tab)
    {
        // Status dot (connected indicator)
        var dot = new Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = s_transparent,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        // Title text
        var titleText = new TextBlock
        {
            Text = tab.Title,
            FontSize = 12,
            Foreground = TabInactiveText,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 180
        };

        // Close button (invisible by default, shown on hover/active)
        var closeButton = new Button
        {
            Content = "\u00d7",
            Classes = { "TabClose" },
            Margin = new Thickness(6, 0, 0, 0)
        };
        closeButton.Click += (_, _) => CloseTab(tab);

        // Layout: dot + title fill, close button on right
        var innerPanel = new DockPanel
        {
            LastChildFill = true
        };
        DockPanel.SetDock(closeButton, global::Avalonia.Controls.Dock.Right);
        innerPanel.Children.Add(closeButton);

        var leftPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        leftPanel.Children.Add(dot);
        leftPanel.Children.Add(titleText);
        innerPanel.Children.Add(leftPanel);

        // Tab header border
        var header = new Border
        {
            Child = innerPanel,
            Background = TabInactiveBackground,
            BorderThickness = new Thickness(0, 2, 0, 0),
            BorderBrush = s_transparent,
            Padding = new Thickness(12, 7, 8, 7),
            Margin = new Thickness(0, 0, 1, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = tab.Id
        };

        // Click to select
        header.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(header).Properties.IsLeftButtonPressed)
            {
                SelectTab(tab);
            }
        };

        // Hover effects
        header.PointerEntered += (_, _) =>
        {
            if (tab != _activeTab)
            {
                header.Background = TabHoverBackground;
            }
            closeButton.Foreground = TabInactiveText; // show close button
        };
        header.PointerExited += (_, _) =>
        {
            if (tab != _activeTab)
            {
                header.Background = TabInactiveBackground;
            }
            if (tab != _activeTab)
            {
                closeButton.Foreground = s_transparent; // hide close button
            }
        };

        // Context menu
        var popOutItem = new MenuItem { Header = "Pop Out" };
        popOutItem.Click += (_, _) => RunUiCommand("ui.tab.popout", "tab", (_tabs.IndexOf(tab) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Terminal Color submenu, rebuilt each time the menu opens so a preset saved a moment ago
        // from the picker is already in it.
        var colorMenu = new MenuItem { Header = "Terminal Color" };
        PopulateTerminalColourMenu(tab, colorMenu);

        var closeMenuItem = new MenuItem { Header = "Close" };
        closeMenuItem.Click += (_, _) => CloseTab(tab);
        var closeAllMenuItem = new MenuItem { Header = "Close All Tabs" };
        closeAllMenuItem.Click += (_, _) => CloseAllTabs();
        var headerMenu = new ContextMenu
        {
            Items = { popOutItem, colorMenu, new Separator(), closeMenuItem, closeAllMenuItem }
        };
        headerMenu.Opening += (_, _) => PopulateTerminalColourMenu(tab, colorMenu);
        header.ContextMenu = headerMenu;

        // Wire title changes
        tab.TitleChanged += () =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_tabTitleTexts.ContainsKey(tab.Id))
                {
                    _tabTitleTexts[tab.Id].Text = tab.Title;
                }

                RefreshSidePanel();
            });
        };

        // Store references for fast lookup
        _tabHeaders[tab.Id] = header;
        _tabStatusDots[tab.Id] = dot;
        _tabTitleTexts[tab.Id] = titleText;
        _tabCloseButtons[tab.Id] = closeButton;

        return header;
    }

    /// <summary>
    /// Fills the display-size dropdown from the canvas's own ladder and wires its selection.
    /// </summary>
    /// <remarks>
    /// The percentages come from <see cref="Controls.TerminalCanvas.ZoomSteps"/> rather than being
    /// listed again in the markup. Two lists would drift, and a dropdown offering a size the
    /// keyboard shortcuts cannot reach is worse than either on its own.
    /// </remarks>
    private void BuildZoomSelector()
    {
        if (_zoomSelector == null) return;

        // No separate "Fit" entry any more: 100% IS the fitted picture, so a second name for it
        // would be two entries doing the same thing - and the old pair actively misled, because
        // "Fit" and "100%" then showed noticeably different sizes.
        var items = new List<string>();
        for (int i = 0; i < Controls.TerminalCanvas.ZoomSteps.Length; i++)
        {
            items.Add(Controls.TerminalCanvas.ZoomSteps[i].ToString(CultureInfo.InvariantCulture) + "%");
        }

        _zoomSelector.ItemsSource = items;
        _zoomSelector.SelectionChanged += OnZoomSelectionChanged;

        SyncZoomSelector(_activeTab?.Control.ZoomPercent ?? Controls.TerminalCanvas.NaturalZoomPercent);
    }

    /// <summary>
    /// Points the dropdown at a zoom without treating that as the user choosing it.
    /// </summary>
    /// <param name="percent">
    /// Zoom as a percentage; zero is read as the normal view, which is what it used to mean.
    /// </param>
    private void SyncZoomSelector(int percent)
    {
        if (_zoomSelector?.ItemsSource == null) return;

        if (percent <= 0) percent = Controls.TerminalCanvas.NaturalZoomPercent;
        string wanted = percent.ToString(CultureInfo.InvariantCulture) + "%";

        int index = 0;
        var items = (List<string>)_zoomSelector.ItemsSource;
        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i], wanted, StringComparison.Ordinal)) { index = i; break; }
        }

        _updatingZoomSelector = true;
        try
        {
            _zoomSelector.SelectedIndex = index;
        }
        finally
        {
            _updatingZoomSelector = false;
        }
    }

    /// <summary>
    /// Applies a zoom the user picked from the dropdown to the active tab.
    /// </summary>
    /// <param name="sender">
    /// The dropdown.
    /// </param>
    /// <param name="e">
    /// Selection details, unused.
    /// </param>
    private void OnZoomSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updatingZoomSelector) return;
        if (_zoomSelector?.SelectedItem is not string chosen) return;
        if (_activeTab == null) return;

        // "150%" - everything before the sign. Through the ZOOM command, the same one a script,
        // an MCP client and the View menu use: one behaviour, one place. The dropdown follows the
        // result through the control's ZoomChanged, as it does for Ctrl+plus and Ctrl+minus.
        string number = chosen.Substring(0, chosen.Length - 1);
        _ = RunZoomCommandAsync(_activeTab, "percent", number);
    }

    /// <summary>
    /// View menu: one step up the zoom ladder.
    /// </summary>
    /// <param name="sender">
    /// The menu item.
    /// </param>
    /// <param name="e">
    /// Click details, unused.
    /// </param>
    private void OnZoomInClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null) _ = RunZoomCommandAsync(_activeTab, "step", "1");
    }

    // Runs ZOOM on a tab for the dropdown and the View menu; a refusal goes to the red strip.
    private async Task RunZoomCommandAsync(TabSession tab, string key, string value)
    {
        RetroTerm.Core.Commands.CommandResult result = await RunSessionCommandAsync(tab, "ZOOM", key, value);
        if (!result.Success) ShowError("Zoom not changed: " + result.Error);
    }

    /// <summary>
    /// View menu: one step down the zoom ladder.
    /// </summary>
    /// <param name="sender">
    /// The menu item.
    /// </param>
    /// <param name="e">
    /// Click details, unused.
    /// </param>
    private void OnZoomOutClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null) _ = RunZoomCommandAsync(_activeTab, "step", "-1");
    }

    /// <summary>
    /// View menu: back to letting the window decide the size.
    /// </summary>
    /// <param name="sender">
    /// The menu item.
    /// </param>
    /// <param name="e">
    /// Click details, unused.
    /// </param>
    private void OnZoomResetClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null) _ = RunZoomCommandAsync(_activeTab, "percent", Controls.TerminalCanvas.NaturalZoomPercent.ToString(CultureInfo.InvariantCulture));
    }

    private void SelectTab(TabSession tab)
    {
        // The Settings tab may be in front while _activeTab is still this terminal (it is not a
        // session tab, see MainWindow.Settings.cs); choosing the terminal brings it back.
        if (tab == _activeTab && _settingsShown)
        {
            HideSettingsTab();
            if (_tabContent != null)
            {
                _tabContent.Content = null;
                _tabContent.Content = tab.Control;
            }

            ApplyTabHeaderStyle(tab, true);
            tab.Control.Focus();
            return;
        }

        if (tab == _activeTab) return;
        HideSettingsTab();

        // Deactivate old tab header
        if (_activeTab != null)
        {
            ApplyTabHeaderStyle(_activeTab, false);
        }

        // Swap content
        if (_tabContent != null)
        {
            _tabContent.Content = null;
            _tabContent.Content = tab.Control;
        }

        _activeTab = tab;

        // Activate new tab header
        ApplyTabHeaderStyle(tab, true);

        // Update all UI state
        SyncZoomSelector(tab.Control.ZoomPercent);
        UpdateStatusDisplay();
        UpdateMenuState();
        UpdateRecIndicator();

        // The Keyboard Reference window describes the tab in front, so it follows the switch.
        if (_keyboardReferenceWindow != null)
        {
            _keyboardReferenceWindow.ShowFor(tab.Session.Emulator, tab.EmulatorType ?? tab.Session.Emulator.Profile.Name);
        }

        // Update virtual keyboard
        if (_virtualKeyboardWindow != null && IsToolWindowOpen(_virtualKeyboardWindow))
        {
            _virtualKeyboardWindow.SetKeyboardMapper(_activeTab?.Control.GetKeyboardMapper());
            _virtualKeyboardWindow.CurrentTerminalModes = GetCurrentTerminalModes();

            // Re-point the lamps at the newly active tab's emulator and connection.
            SyncVirtualKeyboardLamps();

            // Sync layout dropdown to match the active terminal's language
            var lang = _activeTab?.LastConnectionParameters?.Language;
            if (!string.IsNullOrEmpty(lang))
                _virtualKeyboardWindow.SetLayout(lang);
        }

        // Focus the terminal
        tab.Control.Focus();

        // Recreate search if search bar is open
        if (_searchBarVisible)
        {
            _search = new ScrollbackSearch(tab.Session.Emulator.GetBuffer());
            OnSearchTextChanged(null, null!);
        }
    }

    /// <summary>
    /// Styles every tab header again with the active theme's colours, after a theme change.
    /// </summary>
    private void RestyleTabHeaders()
    {
        for (int i = 0; i < _tabs.Count; i++)
            ApplyTabHeaderStyle(_tabs[i], _tabs[i] == _activeTab && !_settingsShown);
        if (_settingsHeader != null)
            ApplySettingsHeaderStyle(_settingsShown);
    }

    private void ApplyTabHeaderStyle(TabSession tab, bool active)
    {
        if (!_tabHeaders.TryGetValue(tab.Id, out var header)) return;

        if (active)
        {
            header.Background = TabActiveBackground;
            header.BorderBrush = TabAccent;
            if (_tabTitleTexts.TryGetValue(tab.Id, out var title))
            {
                title.Foreground = TabActiveText;
                title.FontWeight = FontWeight.SemiBold;
            }
            if (_tabCloseButtons.TryGetValue(tab.Id, out var close))
            {
                close.Foreground = TabInactiveText; // visible on active tab
            }
        }
        else
        {
            header.Background = TabInactiveBackground;
            header.BorderBrush = s_transparent;
            if (_tabTitleTexts.TryGetValue(tab.Id, out var title))
            {
                title.Foreground = TabInactiveText;
                title.FontWeight = FontWeight.Normal;
            }
            if (_tabCloseButtons.TryGetValue(tab.Id, out var close))
            {
                close.Foreground = s_transparent; // hidden on inactive tab
            }
        }
    }

    private void UpdateTabStatusDot(TabSession tab)
    {
        if (_tabStatusDots.TryGetValue(tab.Id, out var dot))
        {
            dot.Fill = tab.IsConnected ? s_connectedDot : s_transparent;
        }

        RefreshSidePanel();
    }

    // ───────────────────────────────────────────────────────────────────
    // Tab Event Handlers (with active-tab guards)
    // ───────────────────────────────────────────────────────────────────

    private void OnTabStatusChanged(TabSession tab, ConnectionStatus status)
    {
        Dispatcher.UIThread.Post(() =>
        {
            // Guard: skip if tab was removed (user-initiated close/pop-out)
            if (!_tabs.Contains(tab)) return;

            // Update status dot in header
            UpdateTabStatusDot(tab);

            if (tab == _activeTab)
            {
                // Keep the keyboard's LINE/CAR/WAIT/ERROR lamps in step with the line.
                SyncVirtualKeyboardLamps();

                UpdateStatus($"Connection: {status}");
                UpdateMenuState();
            }

            if (status == ConnectionStatus.Disconnected)
            {
                StopSessionLogging(tab);
                tab.Host = null;
                tab.NotifyTitleChanged();

                // Non-blocking: no modal dialog on a dropped connection. The tab gets
                // the notice on its own screen; scripts/MCP are told via the session's
                // ConnectionLost event; the status bar shows Disconnected.
                if (!tab.SuppressDisconnectDialog)
                {
                    ShowDisconnectionNotice(tab, "Connection closed by remote host");
                }

                if (tab == _activeTab)
                {
                    UpdateStatusDisplay();
                    UpdateStatus("Disconnected");
                }
            }
            else if (status == ConnectionStatus.Connected)
            {
                if (tab == _activeTab)
                {
                    UpdateStatusDisplay();
                }
            }
        });
    }

    private void OnTabDisplayInvalidated(TabSession tab)
    {
        if (tab == _activeTab)
        {
            Dispatcher.UIThread.Post(() => UpdateStatusDisplay());
        }
    }

    private void OnTabError(TabSession tab, Exception ex)
    {
        Dispatcher.UIThread.Post(() =>
        {
            // Guard: skip if tab was removed
            if (!_tabs.Contains(tab)) return;
            if (tab.SuppressDisconnectDialog) return;

            // Non-blocking: the error lands on the tab's screen and in the status
            // bar, never in a modal dialog.
            ShowDisconnectionNotice(tab, $"Connection error: {ex.Message}");
        });
    }

    private async void OnTabInput(TabSession tab, string input)
    {
        // Gateway menu mode: intercept input for terminal selection
        if (_gatewayMenuTabs.ContainsKey(tab.Id))
        {
            HandleGatewayMenuInput(tab, input);
            return;
        }

        // SSH login mode: intercept input for username/password
        if (_sshLoginTabs.ContainsKey(tab.Id))
        {
            HandleSSHLoginInput(tab, input);
            return;
        }

        if (tab.Session.IsConnected)
        {
            // The Keyboard tab's two typing settings live HERE and nowhere else, because this is
            // the path a person's keystrokes take. A script's SEND and the MCP tool deliberately
            // do not pass through: those say exactly what bytes they want and must stay verbatim,
            // which is the rule the SEND-swallowing-\r defect established.
            var settings = tab.LastConnectionParameters;

            string toSend = ApplyTransmitNewLine(input, settings?.NewLineTransmit);

            try
            {
                await tab.Session.SendInputAsync(toSend).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error sending input: {ex.Message}");
            }

            // Local echo AFTER the send, so what is on the glass is in the order it went out.
            // Echoing what was TYPED rather than what was transmitted: a person who pressed Enter
            // wants a new line, not to see the CR+LF pair they configured.
            if (settings != null && settings.LocalEcho)
            {
                tab.Session.WriteToTerminal(input);
            }
        }
    }

    /// <summary>
    /// Rewrites the carriage return the Enter key produces into what this connection asked for.
    /// </summary>
    /// <param name="input">
    /// The characters just typed.
    /// </param>
    /// <param name="mode">
    /// The connection's transmit choice, or null for a connection that has none.
    /// </param>
    /// <returns>
    /// The text to send.
    /// </returns>
    /// <remarks>
    /// CR is both the default and what this program has always sent, so a connection with no
    /// setting - every connection saved before the Keyboard tab existed - comes through here
    /// unchanged. Only a deliberate CR+LF or LF rewrites anything.
    /// </remarks>
    internal static string ApplyTransmitNewLine(string input, string? mode)
    {
        if (string.IsNullOrEmpty(input)) return input;
        if (input.IndexOf('\r') < 0) return input;

        if (string.Equals(mode, ConnectionFactory.NewLineModes.CrLf, StringComparison.OrdinalIgnoreCase))
        {
            return input.Replace("\r", "\r\n");
        }
        if (string.Equals(mode, ConnectionFactory.NewLineModes.Lf, StringComparison.OrdinalIgnoreCase))
        {
            return input.Replace("\r", "\n");
        }

        return input;
    }

    private void OnTabKeyMirrored(TabSession tab, int vkCode, RetroTerm.Core.Terminal.Input.KeyModifiers modifiers, bool pressed)
    {
        if (tab == _activeTab && _virtualKeyboardWindow != null && IsToolWindowOpen(_virtualKeyboardWindow))
        {
            _virtualKeyboardWindow.MirrorPhysicalKey(vkCode, modifiers, pressed);
        }
    }

    /// <summary>
    /// Says in the status line that ReGIS graphics input mode is running, and how to get out of it.
    /// </summary>
    /// <param name="tab">
    /// Which tab changed.
    /// </param>
    /// <param name="mode">
    /// The graphics input mode now running.
    /// </param>
    /// <remarks>
    /// One-shot mode suspends the host's data, so the screen stops changing entirely. A reader with
    /// no note would see a dead session. The old status text is put back afterwards, the same way the
    /// scrollback note does it.
    /// </remarks>
    private void OnTabRegisGraphicsInputChanged(TabSession tab,
        RetroTerm.Core.Terminal.Graphics.RegisGraphicsInputMode mode)
    {
        if (tab != _activeTab) return;

        Dispatcher.UIThread.Post(() =>
        {
            if (mode != RetroTerm.Core.Terminal.Graphics.RegisGraphicsInputMode.Off)
            {
                if (_savedStatusText == null && _frame != null)
                {
                    _savedStatusText = _frame.StatusText;
                }

                UpdateStatus(mode == RetroTerm.Core.Terminal.Graphics.RegisGraphicsInputMode.OneShot
                    ? "Graphics input: arrow keys move the crosshair, shift moves 10, any other key answers. Esc cancels."
                    : "Graphics input: the host is reading the crosshair position.");
            }
            else if (_savedStatusText != null)
            {
                UpdateStatus(_savedStatusText);
                _savedStatusText = null;
            }
        });
    }

    private void OnTabScrollOffsetChanged(TabSession tab, int offset)
    {
        if (tab != _activeTab) return;

        Dispatcher.UIThread.Post(() =>
        {
            if (offset > 0)
            {
                if (_savedStatusText == null && _frame != null)
                {
                    _savedStatusText = _frame.StatusText;
                }
                UpdateStatus(offset == 1
                    ? "Scrollback: 1 line back"
                    : $"Scrollback: {offset} lines back");
            }
            else
            {
                if (_savedStatusText != null)
                {
                    UpdateStatus(_savedStatusText);
                    _savedStatusText = null;
                }
            }
        });
    }

    // ───────────────────────────────────────────────────────────────────
    // Close / Pop-out Tab (async to avoid deadlock)
    // ───────────────────────────────────────────────────────────────────

    private async void CloseTab(TabSession tab)
    {
        StopSessionLogging(tab);
        EndRecordingForTab(tab);

        // Remove from tab list FIRST — prevents event handlers from showing dialogs
        _tabs.Remove(tab);

        // Remove header from tab strip
        RemoveTabHeader(tab);

        // If the closed tab was active, select an adjacent tab
        if (tab == _activeTab)
        {
            _activeTab = null;
            if (_tabContent != null)
            {
                _tabContent.Content = null;
            }

            if (_tabs.Count > 0)
            {
                SelectTab(_tabs[_tabs.Count - 1]);
            }
        }

        // If no tabs remain, create a fresh welcome tab
        if (_tabs.Count == 0)
        {
            var newTab = CreateTab("VT100", 80, 24);
            ShowWelcomeMessage(newTab);
        }

        // Disconnect ASYNC before dispose (avoids UI thread deadlock)
        if (tab.Session.IsConnected)
        {
            try { await tab.Session.DisconnectAsync(); }
            catch { /* ignore disconnect errors during close */ }
        }

        // Now safe to dispose (session already disconnected)
        tab.Dispose();
    }

    private async void CloseAllTabs()
    {
        // Snapshot the list — CloseTab modifies _tabs
        var tabsToClose = new TabSession[_tabs.Count];
        for (int i = 0; i < _tabs.Count; i++)
        {
            tabsToClose[i] = _tabs[i];
        }

        // Clear UI immediately
        _activeTab = null;
        if (_tabContent != null)
        {
            _tabContent.Content = null;
        }

        _tabs.Clear();
        if (_tabStrip != null)
        {
            _tabStrip.Children.Clear();
        }
        _tabHeaders.Clear();
        _tabStatusDots.Clear();
        _tabTitleTexts.Clear();
        _tabCloseButtons.Clear();

        // Disconnect and dispose all
        for (int i = 0; i < tabsToClose.Length; i++)
        {
            StopSessionLogging(tabsToClose[i]);
            EndRecordingForTab(tabsToClose[i]);
            if (tabsToClose[i].Session.IsConnected)
            {
                try { await tabsToClose[i].Session.DisconnectAsync(); }
                catch { /* ignore */ }
            }
            tabsToClose[i].Dispose();
        }

        // Create a fresh welcome tab
        var newTab = CreateTab("VT100", 80, 24);
        ShowWelcomeMessage(newTab);
    }

    private void RemoveTabHeader(TabSession tab)
    {
        if (_tabStrip != null && _tabHeaders.TryGetValue(tab.Id, out var header))
        {
            _tabStrip.Children.Remove(header);
        }

        // Clean up dictionaries
        _tabHeaders.Remove(tab.Id);
        _tabStatusDots.Remove(tab.Id);
        _tabTitleTexts.Remove(tab.Id);
        _tabCloseButtons.Remove(tab.Id);

        // The side panel loses the row too.
        RefreshSidePanel();

        // One fewer tab may be the one that made the strip fit again.
        UpdateTabScrollButtons();
    }

    private void PopOutTab(TabSession tab)
    {
        // Remove from tab list FIRST
        _tabs.Remove(tab);
        RemoveTabHeader(tab);

        // Detach control from content area
        if (tab == _activeTab)
        {
            _activeTab = null;
            if (_tabContent != null)
            {
                _tabContent.Content = null;
            }
        }

        // Create popout window (reparents the control)
        var popout = new TerminalPopoutWindow(tab);
        _popoutWindows.Add(popout);
        popout.PopoutClosed += OnPopoutWindowClosed;
        popout.PutBackRequested += window => RunUiCommand("ui.tab.putback", "tab", window.TabSession.Title);
        popout.Show();

        // Select another tab or create welcome tab
        if (_tabs.Count > 0)
        {
            SelectTab(_tabs[_tabs.Count - 1]);
        }
        else
        {
            var newTab = CreateTab("VT100", 80, 24);
            ShowWelcomeMessage(newTab);
        }
    }

    /// <summary>
    /// What ui.tab.putback does: finds the popped-out tab by name (or the only one), takes it out
    /// of its window and gives it back its place as a tab in the main window, connection and all.
    /// </summary>
    internal RetroTerm.Core.Commands.CommandResult PutBack(string? name)
    {
        TerminalPopoutWindow? found = null;
        if (string.IsNullOrEmpty(name))
        {
            if (_popoutWindows.Count == 1) found = _popoutWindows[0];
            else if (_popoutWindows.Count == 0) return RetroTerm.Core.Commands.CommandResult.Fail("no tab is popped out");
            else return RetroTerm.Core.Commands.CommandResult.Fail(_popoutWindows.Count + " tabs are popped out; name one with tab=");
        }
        else
        {
            for (int i = 0; found == null && i < _popoutWindows.Count; i++)
            {
                if (string.Equals(_popoutWindows[i].TabSession.Title, name, StringComparison.OrdinalIgnoreCase))
                    found = _popoutWindows[i];
            }

            if (found == null) return RetroTerm.Core.Commands.CommandResult.Fail("no popped-out tab called " + name + "; ui.state lists them");
        }

        PutBackTab(found);
        return RetroTerm.Core.Commands.CommandResult.Ok("put back: " + found.TabSession.Title);
    }

    private void PutBackTab(TerminalPopoutWindow popout)
    {
        _popoutWindows.Remove(popout);
        popout.PopoutClosed -= OnPopoutWindowClosed;
        TabSession tab = popout.HandBack();

        var header = CreateTabHeader(tab);
        _tabs.Add(tab);
        _tabStrip?.Children.Add(header);
        UpdateTabScrollButtons();
        SelectTab(tab);
        Activate();
    }

    private void OnPopoutWindowClosed(TerminalPopoutWindow window, TabSession tab)
    {
        _popoutWindows.Remove(window);

        // A popped-out tab closes with its window; its film is finished like any closed tab's.
        EndRecordingForTab(tab);
    }

    // ───────────────────────────────────────────────────────────────────
    // Keyboard Shortcuts
    // ───────────────────────────────────────────────────────────────────

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // Ctrl+Shift+Tab = Previous Tab (must check BEFORE Ctrl+Tab)
        if (e.Key == Key.Tab && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            RunUiCommand("ui.tab.switch", "tab", "previous");
            e.Handled = true;
            return;
        }

        // Ctrl+Tab = Next Tab
        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Control)
        {
            RunUiCommand("ui.tab.switch", "tab", "next");
            e.Handled = true;
            return;
        }

        // Ctrl+T = New Tab
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.T)
        {
            OnNewTabClick(null, null!);
            e.Handled = true;
            return;
        }

        // Ctrl+W = Close Tab
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.W)
        {
            if (_activeTab != null)
            {
                CloseTab(_activeTab);
            }
            e.Handled = true;
            return;
        }


        // Handle Ctrl+Shift shortcuts
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            if (e.Key == Key.A)
            {
                _activeTab?.Control.SelectAll();
                e.Handled = true;
                return;
            }
            else if (e.Key == Key.F)
            {
                ToggleSearchBar();
                e.Handled = true;
                return;
            }
            else if (e.Key == Key.N)
            {
                OnQuickConnectClick(null, null!);
                e.Handled = true;
                return;
            }
        }

        // Handle F3 for next match
        if (e.Key == Key.F3)
        {
            if (_searchBarVisible)
            {
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    FindPrevious();
                else
                    FindNext();
                e.Handled = true;
            }
        }
        // Handle Escape to close search
        else if (e.Key == Key.Escape && _searchBarVisible)
        {
            HideSearchBar();
            e.Handled = true;
        }
    }

    private void OnNewTabClick(object? sender, RoutedEventArgs e)
    {
        // Sized by the terminal, not by a literal: the profile knows its own screen.
        var (startWidth, startHeight) = EmulatorFactory.GetRecommendedSize("VT100");
        var tab = CreateTab("VT100", startWidth, startHeight);
        ShowWelcomeMessage(tab);
    }

    /// <summary>
    /// How many tabs are open. For tests, which should not reach into private fields.
    /// </summary>
    internal int OpenTabCount => _tabs.Count;

    /// <summary>The header of a tab in the tab strip. For tests.</summary>
    internal Border? TabHeaderForTesting(TabSession tab) => _tabHeaders.TryGetValue(tab.Id, out Border? header) ? header : null;

    /// <summary>
    /// Adds a tab carrying a given host string, for tests that need the tab list populated.
    /// </summary>
    /// <param name="host">
    /// The host the tab reports — a serial tab carries something like "COM11 (115200bps)",
    /// which is what the port-exclusivity check matches against.
    /// </param>
    /// <returns>
    /// The new tab, so the test can connect its session to an in-memory connection.
    /// </returns>
    /// <remarks>
    /// A seam rather than a public setter on the tab list: tests must be able to build the
    /// state without reaching into private fields, and nothing in the app needs to add a tab
    /// with a host and no connection.
    /// </remarks>
    internal TabSession AddTabForTesting(string host) => AddTabForTesting(host, "VT100");

    /// <summary>
    /// Adds a tab with the given terminal and no connection, as AddTabForTesting(host) does for a
    /// VT100. Used by the 3270 UI tests to put an IBM-3278-2 tab in the window.
    /// </summary>
    /// <param name="host">
    /// The host name shown on the tab.
    /// </param>
    /// <param name="emulatorType">
    /// The terminal type, as EmulatorFactory names it.
    /// </param>
    /// <returns>
    /// The new tab.
    /// </returns>
    internal TabSession AddTabForTesting(string host, string emulatorType)
    {
        // Sized by the terminal, not by a literal: the profile knows its own screen.
        var (startWidth, startHeight) = EmulatorFactory.GetRecommendedSize(emulatorType);
        var tab = CreateTab(emulatorType, startWidth, startHeight);
        tab.Host = host;

        // The header's text is only ever refreshed by this event - CreateTab built it while Host
        // was still null, so without this the strip keeps saying "RetroTerm" while Title says the
        // hostname. The real connect path raises it for the same reason; a test seam that skips it
        // renders a strip no user would ever see.
        tab.NotifyTitleChanged();
        return tab;
    }

    /// <summary>
    /// Replaces the window's gateway listener with one the test made, on a port of its own.
    /// </summary>
    /// <param name="listener">
    /// The listener to use. The test starts it and owns its port; the window stops and disposes it
    /// when it closes, as it does its own.
    /// </param>
    /// <remarks>
    /// A window starts its own listener from the saved gateway settings, on the port a real machine
    /// is probably using (a browser emulator reconnects to it every three seconds), so a test that
    /// needs a gateway under its tabs cannot use that one. The window's own listener is stopped and
    /// dropped first.
    /// </remarks>
    internal async Task UseGatewayListenerForTesting(GatewayListener listener)
    {
        var own = _gatewayListener;
        if (own != null)
        {
            own.EmulatorConnected -= OnGatewayStatusChanged;
            own.EmulatorDisconnected -= OnGatewayStatusChanged;
            own.TerminalListChanged -= OnGatewayStatusChanged;
            own.DiskWorkerConnected -= OnGatewayStatusChanged;
            own.DiskWorkerDisconnected -= OnGatewayStatusChanged;
            own.ListeningChanged -= OnGatewayStatusChanged;
            try { await own.StopAsync(); }
            catch { /* the window's own listener may never have started */ }
            own.Dispose();
        }

        _gatewayListener = listener;
    }

    /// <summary>
    /// Writes the disconnection notice onto a tab, for the test that pins its wording.
    /// </summary>
    /// <param name="tab">
    /// The tab to write on.
    /// </param>
    /// <param name="message">
    /// The reason to show.
    /// </param>
    internal void ShowDisconnectionNoticeForTesting(TabSession tab, string message)
        => ShowDisconnectionNotice(tab, message);

    /// <summary>
    /// Makes a tab the active one, for a test that needs <c>OnWindowKeyDown</c> to see it as
    /// <c>_activeTab</c> - the Enter-reconnects-a-disconnected-tab case, specifically.
    /// </summary>
    /// <param name="tab">
    /// The tab to select.
    /// </param>
    internal void SelectTabForTesting(TabSession tab) => SelectTab(tab);

    /// <summary>
    /// Starts the SSH connect path for a tab, which with no saved password shows the in-terminal
    /// login prompt and touches no network until a password line is entered. Test seam for the
    /// prompt, which had no test at all until 27 September 2026.
    /// </summary>
    /// <param name="tab">
    /// The tab to prompt in.
    /// </param>
    /// <param name="parameters">
    /// SSH parameters; leave the password null to get the prompt.
    /// </param>
    /// <returns>
    /// A task that completes once the prompt is on screen.
    /// </returns>
    internal Task BeginSshConnectForTesting(TabSession tab, ConnectionFactory.ConnectionParameters parameters)
        => ConnectSSHAsync(tab, parameters);

    /// <summary>
    /// Whether the tab is currently showing the in-terminal SSH login prompt.
    /// </summary>
    internal bool IsInSshLoginPromptForTesting(TabSession tab) => _sshLoginTabs.ContainsKey(tab.Id);

    /// <summary>
    /// The status bar's current text, for a test that needs to see the result of an attempted
    /// reconnect without waiting on real network or serial I/O to settle.
    /// </summary>
    internal string? StatusTextForTesting => _frame?.StatusText;

    /// <summary>
    /// Whether the tab is a tab of the main window now (not popped out, not closed). For tests.
    /// </summary>
    internal bool HasTabForTesting(TabSession tab) => _tabs.Contains(tab);

    /// <summary>How many tabs are popped out into windows of their own. For tests.</summary>
    internal int PopoutCountForTesting => _popoutWindows.Count;

    /// <summary>
    /// Pops a tab out the real way, for a test that needs the resulting window without going
    /// through <see cref="TerminalPopoutWindow"/>'s constructor directly — that constructor
    /// reparents <c>tab.Control</c>, which throws if the control still has a visual parent in
    /// this window's own tab content area.
    /// </summary>
    /// <param name="tab">
    /// The tab to pop out. Must be attached to this window (e.g. from
    /// <see cref="AddTabForTesting(string)"/>).
    /// </param>
    /// <returns>
    /// The popout window <see cref="PopOutTab"/> created and showed.
    /// </returns>
    internal TerminalPopoutWindow PopOutTabForTesting(TabSession tab)
    {
        PopOutTab(tab);
        return _popoutWindows[_popoutWindows.Count - 1];
    }

    /// <summary>
    /// The terminal type running in the active tab, or null when there is no tab.
    /// </summary>
    /// <remarks>
    /// The PROFILE's name rather than the string that was asked for, so this answers what the tab
    /// actually got - which is the question worth asking after the connection dialog spent months
    /// offering three terminals out of thirteen.
    /// </remarks>
    internal string? ActiveTabEmulatorName
        => (_activeTab?.Session?.Emulator as TerminalEmulatorBase)?.Profile.Name;

    /// <summary>
    /// Fills File → New Tab As with every terminal the program can build.
    /// </summary>
    /// <remarks>
    /// Built from <see cref="EmulatorFactory.AvailableEmulators"/> rather than written out, for the
    /// same reason the connection dialog is: a typed-in copy of that list is how ten terminals came
    /// to exist with no way to reach them. Plain New Tab still opens a VT100, because that is what
    /// Ctrl+T has always done and muscle memory should not change under anyone.
    ///
    /// This is the way to try a terminal WITHOUT saving a connection - before it, choosing a VT420
    /// meant creating and storing a connection profile first.
    /// </remarks>
    private void BuildNewTabAsSubmenu()
    {
        var parent = this.FindControl<MenuItem>("NewTabAsMenuItem");
        if (parent == null)
        {
            return;
        }

        var items = new List<MenuItem>();
        var names = EmulatorFactory.AvailableEmulators;
        for (int i = 0; i < names.Length; i++)
        {
            var name = names[i];      // captured per iteration, not shared across the loop
            var item = new MenuItem { Header = name, Padding = new Thickness(8, 6) };
            item.Click += (_, _) =>
            {
                // The terminal's own screen size - a TDV picked here used to open at 80 by 24 and
                // lose its 25th row, because this was the one path that never asked the factory.
                var (width, height) = EmulatorFactory.GetRecommendedSize(name);
                var tab = CreateTab(name, width, height);
                ShowWelcomeMessage(tab);
            };
            items.Add(item);
        }

        parent.ItemsSource = items;
    }

    /// <summary>
    /// Points a tab's control at its session's new emulator after a terminal-type change.
    /// </summary>
    /// <remarks>
    /// The canvas holds a renderer, a keyboard mapper and a selection manager built FROM the
    /// emulator, so all of them have to be rebuilt against the new one - which is exactly what
    /// SetEmulator does, and why it tears the old renderer down before replacing it.
    /// </remarks>
    /// <param name="tab">
    /// The tab whose session changed.
    /// </param>
    /// <param name="replacement">
    /// The emulator now in the session.
    /// </param>
    private void OnTabEmulatorChanged(TabSession tab, TerminalEmulatorBase replacement)
    {
        // The event comes off the session pump, and everything below touches controls.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            tab.Control.SetEmulator(replacement);
            // SetEmulator builds a new renderer, which starts on the built-in colours, so the tab's
            // colours have to be put back or switching terminal type would reset them.
            ApplyTerminalColours(tab, tab.LastConnectionParameters);
            tab.EmulatorType = replacement.Profile.Name;
            tab.NotifyTitleChanged();

            if (ReferenceEquals(tab, _activeTab))
            {
                UpdateStatusDisplay();
            }
        });
    }

    /// <summary>
    /// Wires View → Font: each time it opens it lists the fonts the ACTIVE tab's terminal offers
    /// (TerminalFontChoices), the one in use ticked. A click goes through the FONT command, the
    /// same one scripts and MCP use, and the tab redraws in the new font at once.
    /// </summary>
    private void BuildFontSubmenu()
    {
        var parent = this.FindControl<MenuItem>("FontMenuItem");
        if (parent == null)
        {
            return;
        }

        parent.SubmenuOpened += (_, _) => FillFontSubmenu(parent);
        FillFontSubmenu(parent);
    }

    /// <summary>
    /// Fills View, Font for the active tab, as opening the menu does, and returns the names it
    /// lists, in order. For the tests that check every surface shows the same font list.
    /// </summary>
    /// <returns>
    /// The menu's entries.
    /// </returns>
    internal List<string> FontMenuForTesting()
    {
        var parent = this.FindControl<MenuItem>("FontMenuItem")!;
        FillFontSubmenu(parent);
        var names = new List<string>();
        if (parent.ItemsSource is List<MenuItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                names.Add((string)items[i].Header!);
            }
        }

        return names;
    }

    /// <summary>
    /// Puts the active tab's fonts into View → Font.
    /// </summary>
    /// <param name="parent">
    /// The Font menu item.
    /// </param>
    private void FillFontSubmenu(MenuItem parent)
    {
        var tab = _activeTab;
        string terminal = tab?.Session.Emulator.Profile.Name ?? string.Empty;
        string current = tab?.Session.Emulator.Font ?? TerminalFontChoices.TrueType;
        // Listed, not Offered: the installed monospaced fonts and the loaded font files too, the
        // same list as the connection window and Quick Connect.
        string[] names = TerminalFontChoices.Listed(terminal);
        var items = new List<MenuItem>();
        for (int i = 0; i < names.Length; i++)
        {
            var name = names[i];      // captured per iteration, not shared across the loop
            var item = new MenuItem
            {
                Header = name,
                Padding = new Thickness(8, 6),
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = string.Equals(name, current, StringComparison.Ordinal),
            };
            item.Click += (_, _) => _ = ChangeActiveTabFontAsync(name);
            items.Add(item);
        }

        parent.ItemsSource = items;
    }

    /// <summary>
    /// Draws a 3270 tab in another colour scheme, through the COLOURSCHEME command. "Background
    /// only" keeps the background the tab has now.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <param name="scheme">
    /// The scheme name.
    /// </param>
    /// <returns>
    /// A task that completes once the change is done and the status bar has been told.
    /// </returns>
    private async Task ChangeTabColourSchemeAsync(TabSession tab, string scheme)
    {
        try
        {
            var args = new Core.Commands.CommandArgs();
            args.Set("name", scheme);
            var chosen = RetroTerm.Core.Configuration.Ibm3270ColourSchemes.Find(scheme);
            if (chosen != null && chosen.UsesConnectionBackground && tab.CurrentColours != null)
            {
                args.Set("background", tab.CurrentColours.Background);
            }

            var result = await GetOrCreateCommandRegistry()
                .ExecuteAsync("COLOURSCHEME", tab.Session, args)
                .ConfigureAwait(true);
            UpdateStatus(result.Success
                ? result.Output ?? $"colour scheme is now {scheme}"
                : $"Could not change the colour scheme: {result.Error}");
        }
        catch (Exception ex)
        {
            ShowError($"Could not change the colour scheme: {ex.Message}");
        }
    }

    /// <summary>
    /// Draws the active tab in another font, through the FONT command.
    /// </summary>
    /// <param name="font">
    /// The font name.
    /// </param>
    /// <returns>
    /// A task that completes once the change is done and the status bar has been told.
    /// </returns>
    private async Task ChangeActiveTabFontAsync(string font)
    {
        var tab = _activeTab;
        if (tab == null) return;

        try
        {
            var args = new Core.Commands.CommandArgs();
            args.Set("name", font);
            var result = await GetOrCreateCommandRegistry()
                .ExecuteAsync("FONT", tab.Session, args)
                .ConfigureAwait(true);
            UpdateStatus(result.Success
                ? result.Output ?? $"font is now {font}"
                : $"Could not change the font: {result.Error}");
        }
        catch (Exception ex)
        {
            ShowError($"Could not change the font: {ex.Message}");
        }
    }

    /// <summary>
    /// Fills Terminal → Emulation with every terminal type, changing the ACTIVE tab in place.
    /// </summary>
    /// <remarks>
    /// The type a host really wants is usually discovered after logging in, and until now correcting
    /// it meant disconnecting: the connect path replaced the whole tab when the type differed. This
    /// changes the terminal underneath a live connection instead.
    /// Built from the same list as New Tab As, and it goes through the same command as the script and
    /// MCP surfaces, so all three agree about what a change does.
    /// </remarks>
    private void BuildEmulationSubmenu()
    {
        var parent = this.FindControl<MenuItem>("EmulationMenuItem");
        if (parent == null)
        {
            return;
        }

        var items = new List<MenuItem>();
        var names = EmulatorFactory.AvailableEmulators;
        for (int i = 0; i < names.Length; i++)
        {
            var name = names[i];      // captured per iteration, not shared across the loop
            var item = new MenuItem { Header = name, Padding = new Thickness(8, 6) };
            item.Click += (_, _) => _ = ChangeActiveTabEmulationAsync(name);
            items.Add(item);
        }

        parent.ItemsSource = items;
    }

    /// <summary>
    /// Changes the active tab's terminal type, keeping its connection and its screen.
    /// </summary>
    /// <param name="emulatorType">
    /// The terminal to become.
    /// </param>
    /// <returns>
    /// A task that completes once the change is done and the status bar has been told.
    /// </returns>
    private async Task ChangeActiveTabEmulationAsync(string emulatorType)
    {
        var tab = _activeTab;
        if (tab == null) return;

        try
        {
            // Through the command registry, not around it. The menu, the .rts script command and the
            // MCP tool are three ways into one behaviour, and a rule implemented at the call site is
            // the two-surface trap this repository keeps a note about.
            var args = new Core.Commands.CommandArgs();
            args.Set("type", emulatorType);

            var result = await GetOrCreateCommandRegistry()
                .ExecuteAsync("EMULATION", tab.Session, args)
                .ConfigureAwait(true);

            UpdateStatus(result.Success
                ? result.Output ?? $"terminal is now {emulatorType}"
                : $"Could not change terminal: {result.Error}");
        }
        catch (Exception ex)
        {
            ShowError($"Could not change terminal: {ex.Message}");
        }
    }

    private void OnCloseTabClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null)
        {
            CloseTab(_activeTab);
        }
    }

    private void OnCloseAllTabsClick(object? sender, RoutedEventArgs e)
    {
        CloseAllTabs();
    }

    // ───────────────────────────────────────────────────────────────────
    // Search
    // ───────────────────────────────────────────────────────────────────

    private void ToggleSearchBar()
    {
        if (_searchBarVisible)
            HideSearchBar();
        else
            ShowSearchBar();
    }

    private void ShowSearchBar()
    {
        if (_searchBar != null)
        {
            _searchBar.IsVisible = true;
            _searchTextBox?.Focus();
            _searchBarVisible = true;
            return;
        }

        var dockPanel = this.FindControl<DockPanel>("MainDockPanel");
        if (dockPanel == null) return;

        _searchBar = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#2D2D30")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3C3C3C")),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 8)
        };
        DockPanel.SetDock(_searchBar, global::Avalonia.Controls.Dock.Top);

        var searchPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };

        searchPanel.Children.Add(new TextBlock
        {
            Text = "Find:",
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        });

        _searchTextBox = new TextBox
        {
            Width = 300,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3C3C3C")),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4)
        };
        _searchTextBox.TextChanged += OnSearchTextChanged;
        _searchTextBox.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter) { FindNext(); e.Handled = true; }
            else if (e.Key == Key.Escape) { HideSearchBar(); e.Handled = true; }
        };
        searchPanel.Children.Add(_searchTextBox);

        _searchMatchCount = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.Parse("#999999")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        searchPanel.Children.Add(_searchMatchCount);

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        // The Secondary class: these three were bare Fluent buttons until 27 September 2026.
        var prevButton = new Button { Content = "\u2191 Prev", Classes = { "Secondary" }, Padding = new Thickness(0), Width = 70, Height = 28, Margin = new Thickness(8, 0, 0, 0) };
        prevButton.Click += (s, e) => FindPrevious();
        buttonPanel.Children.Add(prevButton);

        var nextButton = new Button { Content = "Next \u2193", Classes = { "Secondary" }, Padding = new Thickness(0), Width = 70, Height = 28 };
        nextButton.Click += (s, e) => FindNext();
        buttonPanel.Children.Add(nextButton);

        var closeButton = new Button { Content = "\u2715", Classes = { "Secondary" }, Padding = new Thickness(0), Width = 28, Height = 28, Margin = new Thickness(8, 0, 0, 0) };
        closeButton.Click += (s, e) => HideSearchBar();
        buttonPanel.Children.Add(closeButton);

        searchPanel.Children.Add(buttonPanel);
        _searchBar.Child = searchPanel;

        dockPanel.Children.Insert(0, _searchBar);
        _searchBarVisible = true;
        _searchTextBox.Focus();

        if (_activeTab != null)
        {
            _search = new ScrollbackSearch(_activeTab.Session.Emulator.GetBuffer());
        }
    }

    private void HideSearchBar()
    {
        if (_searchBar != null)
        {
            _searchBar.IsVisible = false;
            _searchBarVisible = false;
            _searchMatches = null;
            _currentMatchIndex = -1;
            _activeTab?.Control.SetSearchMatches(null, -1);
            _activeTab?.Control.Focus();
        }
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_search == null || _searchTextBox == null) return;

        var pattern = _searchTextBox.Text ?? "";
        if (string.IsNullOrEmpty(pattern))
        {
            _searchMatches = new List<SearchMatch>();
            _currentMatchIndex = -1;
            UpdateSearchMatchCount();
            _activeTab?.Control.SetSearchMatches(null, -1);
            return;
        }

        var options = new SearchOptions { CaseSensitive = false, WholeWord = false, UseRegex = false, SearchUp = false };
        _searchMatches = _search.Search(pattern, options);
        _currentMatchIndex = _searchMatches.Count > 0 ? 0 : -1;
        UpdateSearchMatchCount();
        _activeTab?.Control.SetSearchMatches(_searchMatches, _currentMatchIndex);
    }

    private void FindNext()
    {
        if (_searchMatches == null || _searchMatches.Count == 0) return;
        _currentMatchIndex = (_currentMatchIndex + 1) % _searchMatches.Count;
        UpdateSearchMatchCount();
        // Scroll BEFORE handing the matches over: the scroll asks for a new frame, and the
        // highlight is resolved against the frame the renderer is given.
        _activeTab?.Control.ScrollToSearchRow(_searchMatches[_currentMatchIndex].Row);
        _activeTab?.Control.SetSearchMatches(_searchMatches, _currentMatchIndex);
    }

    private void FindPrevious()
    {
        if (_searchMatches == null || _searchMatches.Count == 0) return;
        _currentMatchIndex = _currentMatchIndex <= 0 ? _searchMatches.Count - 1 : _currentMatchIndex - 1;
        UpdateSearchMatchCount();
        _activeTab?.Control.ScrollToSearchRow(_searchMatches[_currentMatchIndex].Row);
        _activeTab?.Control.SetSearchMatches(_searchMatches, _currentMatchIndex);
    }

    private void UpdateSearchMatchCount()
    {
        if (_searchMatchCount == null) return;
        _searchMatchCount.Text = (_searchMatches == null || _searchMatches.Count == 0)
            ? ""
            : $"{_currentMatchIndex + 1} of {_searchMatches.Count}";
    }

    // ───────────────────────────────────────────────────────────────────
    // Welcome Message
    // ───────────────────────────────────────────────────────────────────

    private void ShowWelcomeMessage(TabSession tab)
    {
        tab.Session.WriteToTerminal(WelcomeText());
    }

    /// <summary>
    /// The welcome screen a new tab shows: the logo, what this program emulates and speaks, and
    /// which build this is, read from the assembly stamp so it cannot drift from Help, About.
    /// </summary>
    /// <remarks>
    /// Until 28 September 2026 this named four terminals of the fourteen, promised TN3270 "coming
    /// soon" (it is not started, and the README says why), and printed a hand-typed
    /// "1.0.0-alpha (Phase 4 - Canvas Rendering)" beside a hand-typed copyright year. Pinned by
    /// WelcomeScreenTests.
    /// </remarks>
    /// <returns>
    /// The whole screen as one string, carriage returns and line feeds included.
    /// </returns>
    internal static string WelcomeText()
    {
        return @"

 ██████╗ ███████╗████████╗██████╗  ██████╗ ████████╗███████╗██████╗ ███╗   ███╗
 ██╔══██╗██╔════╝╚══██╔══╝██╔══██╗██╔═══██╗╚══██╔══╝██╔════╝██╔══██╗████╗ ████║
 ██████╔╝█████╗     ██║   ██████╔╝██║   ██║   ██║   █████╗  ██████╔╝██╔████╔██║
 ██╔══██╗██╔══╝     ██║   ██╔══██╗██║   ██║   ██║   ██╔══╝  ██╔══██╗██║╚██╔╝██║
 ██║  ██║███████╗   ██║   ██║  ██║╚██████╔╝   ██║   ███████╗██║  ██║██║ ╚═╝ ██║
 ╚═╝  ╚═╝╚══════╝   ╚═╝   ╚═╝  ╚═╝ ╚═════╝    ╚═╝   ╚══════╝╚═╝  ╚═╝╚═╝     ╚═╝

 A modern terminal emulator with vintage soul
 ──────────────────────────────────────────────────────────────────────────────

 Terminal Emulation:  TDV2200, TDV2215, TDV1200, VT52, VT100, VT102, VT220, VT240,
                      VT320, VT340, VT420, xterm, xterm-256color, Tektronix 4014
                      IBM 3278 and 3279 models 2, 3, 4 and 5, IBM 3277, 3179, 3180,
                      IBM 3287 printer (TN3270E), Hercules 1403 line printer
 Protocols:           Telnet, SSH, serial, ND-100 gateway
 Graphics:            Sixel, ReGIS, Tektronix vectors, TDV2200 graphics planes
 Features:            Virtual TDV keyboard, scripts, an MCP server for an LLM,
                      Kermit file transfer, scrollback, authentic CRT colours

 RetroTerm " + BuildInfo.Version + ", commit " + BuildIdentity.Commit + (BuildIdentity.IsDirty ? " (uncommitted changes)" : "") + @"
 Build: " + BuildInfo.BuildDateTimeString + @"
 " + BuildInfo.Copyright + @"


";
    }

    // ───────────────────────────────────────────────────────────────────
    // Connect / Disconnect
    // ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Gets the Quick Connect dialog the last click opened, for the tests.
    /// </summary>
    internal QuickConnectWindow? LastQuickConnectDialogForTesting { get; private set; }

    // Quick Connect: the File and Connection menus, Ctrl+Shift+N and the + at the end of the tab
    // strip. A tab is made only when the dialog returns a connection.
    private async void OnQuickConnectClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _configManager.LoadAsync();

            var dialog = new QuickConnectWindow(_configManager);
            LastQuickConnectDialogForTesting = dialog;
            var parameters = await dialog.ShowDialog<ConnectionFactory.ConnectionParameters?>(this);

            if (parameters != null)
            {
                await ConnectWithParameters(parameters);
            }
        }
        catch (Exception ex)
        {
            ShowError($"Connection Error: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"Quick connect error: {ex}");
        }
    }

    private async void OnManageConnectionsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _configManager.LoadAsync();

            var dialog = new ManageConnectionsWindow(_configManager, _gatewayListener);
            var parameters = await dialog.ShowDialog<ConnectionFactory.ConnectionParameters?>(this);

            // Rebuild favorites whenever the manager closes (may have changed)
            BuildFavoritesSubmenu();

            if (parameters != null)
            {
                await ConnectWithParameters(parameters);
            }
        }
        catch (Exception ex)
        {
            ShowError($"Connection Error: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"Manage connections error: {ex}");
        }
    }

    private async void OnReconnectClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab == null || _activeTab.LastConnectionParameters == null)
            return;

        if (_activeTab.IsConnected)
            return;

        try
        {
            await ConnectWithParameters(_activeTab.LastConnectionParameters);
        }
        catch (Exception ex)
        {
            ShowError($"Reconnect Error: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"Reconnect error: {ex}");
        }
    }

    /// <summary>
    /// Whether a serial port this application is ALREADY holding would be opened twice.
    /// </summary>
    /// <param name="parameters">
    /// The connection about to be made. Anything that is not serial always passes.
    /// </param>
    /// <returns>
    /// Null when the connection may go ahead, or a sentence naming the port and saying it
    /// is already open here.
    /// </returns>
    /// <remarks>
    /// <para><b>A serial port is exclusive, and the second open fails ugly</b></para>
    /// Windows hands a COM port to one owner. A second <c>SerialPort.Open</c> on a port this
    /// same process already holds throws "Access to the path 'COM11' is denied", which reads
    /// like a permissions problem on the device and is nothing of the kind.
    /// <para><b>Why this is its own method: the two-surface trap</b></para>
    /// This check used to live inside <c>ConnectWithParameters</c>, which is the UI path only.
    /// MCP's <c>terminal_open</c> goes through <c>OpenMcpSessionAsync</c> straight to
    /// <c>ConnectToHostCore</c> and never saw it. That was harmless only for as long as MCP
    /// could not open a serial port at all; the moment it could (30 August 2026), one MCP call
    /// could take the console port out from under a tab that was talking to a live machine, and
    /// the person at the keyboard got the denial message with no idea what had caused it.
    /// So the rule lives here and BOTH surfaces ask it, which is the same lesson this
    /// repository already wrote down about SEND and about connection creation.
    /// <para><b>UI thread only</b></para>
    /// It reads the tab and pop-out lists, which are UI-thread state.
    /// </remarks>
    internal string? SerialPortAlreadyInUse(ConnectionFactory.ConnectionParameters parameters)
    {
        if (parameters.Protocol != ConnectionFactory.ProtocolType.Serial)
        {
            return null;
        }

        string? portName = parameters.PortName;

        for (int i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].IsConnected && IsSerialPort(_tabs[i].Host, portName))
            {
                return $"Serial port {portName} is already in use by another tab";
            }
        }

        for (int i = 0; i < _popoutWindows.Count; i++)
        {
            if (_popoutWindows[i].TabSession.IsConnected &&
                IsSerialPort(_popoutWindows[i].TabSession.Host, portName))
            {
                return $"Serial port {portName} is already in use by another window";
            }
        }

        return null;
    }

    private async Task ConnectWithParameters(ConnectionFactory.ConnectionParameters parameters)
    {
        // Serial port exclusivity — shared with the MCP open path, see SerialPortAlreadyInUse.
        var portClash = SerialPortAlreadyInUse(parameters);
        if (portClash != null)
        {
            // No modal dialogs for connection problems — status bar only.
            UpdateStatus(portClash);
            return;
        }

        // Gateway: no pre-selection needed — ConnectGatewayAsync shows in-terminal menu
        // (or auto-connects if GatewaySelectFirstFree is set)

        // The protocol may fix the terminal (TN3270 -> IBM 3278) - same rule as the MCP path.
        parameters.EmulatorType = ConnectionFactory.EmulatorTypeFor(parameters.Protocol, parameters.EmulatorType);

        // Determine which tab to use — same rule for UI and MCP connects.
        var (tab, _) = GetOrCreateTabForNewConnection(parameters.EmulatorType, parameters.Width, parameters.Height);

        if (parameters.Protocol == ConnectionFactory.ProtocolType.Gateway)
            await ConnectGatewayAsync(tab, parameters);
        else if (parameters.Protocol == ConnectionFactory.ProtocolType.SSH)
            await ConnectSSHAsync(tab, parameters);
        else
            await ConnectToHost(tab, parameters);

        UpdateStatusDisplay();
        UpdateTabStatusDot(tab);
    }

    private void BuildFavoritesSubmenu()
    {
        var favMenuItem = this.FindControl<MenuItem>("FavoritesMenuItem");
        if (favMenuItem == null) return;

        favMenuItem.Items.Clear();

        var configs = _configManager.Configurations;
        bool hasFavorites = false;

        for (int i = 0; i < configs.Count; i++)
        {
            if (!configs[i].IsFavorite) continue;

            hasFavorites = true;
            var config = configs[i];
            var menuItem = new MenuItem
            {
                Header = config.Name,
                Padding = new Thickness(8, 6),
                Tag = config.Id
            };
            menuItem.Click += OnFavoriteMenuItemClick;
            favMenuItem.Items.Add(menuItem);
        }

        if (!hasFavorites)
        {
            favMenuItem.Items.Add(new MenuItem
            {
                Header = "(No favorites)",
                IsEnabled = false,
                Padding = new Thickness(8, 6)
            });
        }
    }

    private async void OnFavoriteMenuItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem || menuItem.Tag is not string configId)
            return;

        var configs = _configManager.Configurations;
        HostConfiguration? config = null;
        for (int i = 0; i < configs.Count; i++)
        {
            if (configs[i].Id == configId)
            {
                config = configs[i];
                break;
            }
        }

        if (config == null) return;

        // The same connect as a click in the side panel and ui.connection.open.
        await ConnectSavedAsync(config);
    }

    /// <summary>
    /// Whether a new connection may take over the active tab instead of opening another one.
    /// </summary>
    /// <param name="activeTab">
    /// The tab currently on screen, or null when there is none.
    /// </param>
    /// <param name="callerCanSeeTheTab">
    /// True when a person clicked Connect and is looking at the tab; false for a remote caller such
    /// as the MCP tools or a script, which cannot see which tab is active.
    /// </param>
    /// <returns>
    /// True to reuse <paramref name="activeTab"/>, false to build a new one.
    /// </returns>
    /// <remarks>
    /// <para><b>Why the two callers differ, when one behaviour in one place is the rule here</b></para>
    /// They do not differ in the RULE. They differ in one fact: whether the caller can see what it is
    /// about to overwrite. A person clicking Connect on a disconnected tab is pointing at it and means
    /// that tab - reusing it is the whole point, and piling a second tab beside the welcome screen
    /// would be wrong. A remote caller has no idea which tab is active or what is on it.
    /// <para><b>What this cost, 27 August 2026</b></para>
    /// One <c>terminal_open</c> aimed at a test server took over a tab that had been holding a
    /// SINTRAN session on D100. The tab was disconnected at that moment, so the old rule reused it,
    /// and the caller had no way to know. Ronny had said not to touch those sessions.
    /// So: a remote caller reuses only a tab that has NEVER held a connection - a true welcome tab,
    /// which is exactly what <c>LastConnectionParameters</c> being null means, and is the same
    /// discriminator the script "Run on" picker already uses.
    /// </remarks>
    internal static bool CanReuseTabForNewConnection(TabSession? activeTab, bool callerCanSeeTheTab)
    {
        if (activeTab == null) return false;
        if (activeTab.IsConnected) return false;

        if (callerCanSeeTheTab) return true;

        // Never connected means nothing on it but the welcome message, so nothing to lose.
        return activeTab.LastConnectionParameters == null;
    }

    /// <summary>
    /// The tab a NEW connection should use — ONE rule shared by the UI connect paths
    /// and MCP terminal_open: reuse the active tab when it is NOT connected (that is
    /// the welcome tab, or a tab whose session died) instead of leaving blank tabs
    /// behind; otherwise create a fresh tab. UI thread only.
    /// Returns whether the tab was freshly created — a failed MCP connect must only
    /// close a tab it created itself, never the reused welcome tab.
    /// </summary>
    private (TabSession Tab, bool Created) GetOrCreateTabForNewConnection(string emulatorType, int width, int height,
        bool callerCanSeeTheTab = true)
    {
        if (CanReuseTabForNewConnection(_activeTab, callerCanSeeTheTab))
        {
            return (_activeTab!, false);
        }
        return (CreateTab(emulatorType, width, height), true);
    }

    private static bool IsSerialPort(string? tabHost, string? portName)
    {
        // A tab with no host, or a connection with no port name, can never be a
        // match - guard both before comparing.
        if (string.IsNullOrEmpty(tabHost) || string.IsNullOrEmpty(portName)) return false;
        return tabHost.StartsWith(portName, StringComparison.OrdinalIgnoreCase);
    }

    private async Task ConnectToHost(TabSession tab, ConnectionFactory.ConnectionParameters parameters)
    {
        try
        {
            await ConnectToHostCore(tab, parameters);
        }
        catch (Exception ex)
        {
            // No modal dialogs for connection problems — the status bar carries the
            // reason (single line; inner exception appended when present).
            var errorMessage = ex.InnerException != null
                ? $"{ex.Message} — {ex.InnerException.Message}"
                : ex.Message;
            ShowError($"Connection failed: {errorMessage}");
        }
    }

    /// <summary>
    /// The one connect pipeline (emulator swap, language variant, colors, Kermit
    /// auto-detect, on-connect hook). THROWS on failure — the UI wrapper above turns
    /// that into a status-bar line, the MCP path turns it into a tool error.
    /// Returns the tab that ended up connected: an emulator mismatch REPLACES the
    /// tab, so the caller must not keep using the one it passed in.
    /// </summary>
    private async Task<TabSession> ConnectToHostCore(TabSession tab, ConnectionFactory.ConnectionParameters parameters)
    {
        {
            UpdateStatus($"Connecting to {parameters.DisplayName}...");

            if (tab.Session.IsConnected)
            {
                await tab.Session.DisconnectAsync();
            }

            // Replace emulator if needed
            var newEmulator = CreateEmulatorFromParameters(parameters);

            if (newEmulator != null && newEmulator is TerminalEmulatorBase newEmulatorBase &&
                EmulatorFactory.NeedsNewEmulator(tab.Session.Emulator, newEmulatorBase))
            {
                ApplicationLogger.Log($"[MainWindow.ConnectToHost] Replacing emulator from {tab.Session.Emulator.GetType().Name} to {newEmulatorBase.GetType().Name}");

                // Dispose the old tab properly
                bool wasActive = (tab == _activeTab);
                _tabs.Remove(tab);
                RemoveTabHeader(tab);
                if (wasActive && _tabContent != null)
                {
                    _tabContent.Content = null;
                    _activeTab = null;
                }

                if (tab.Session.IsConnected)
                {
                    try { await tab.Session.DisconnectAsync(); }
                    catch { /* ignore */ }
                }
                tab.Dispose();

                // Create fresh tab with the right emulator
                tab = CreateTab(parameters.EmulatorType, newEmulatorBase);
            }
            else
            {
                tab.Session.Emulator.Reset();
            }

            var connection = ConnectionFactory.CreateConnection(parameters);
            await tab.Session.ConnectAsync(connection);

            tab.Host = parameters.DisplayName;
            tab.EmulatorType = parameters.EmulatorType;
            tab.LastConnectionParameters = parameters;

            // Drive the emulator's ISO 646 national variant from the selected connection
            // language. This is the single source of truth for both the display font and the
            // keyboard's national-character conversion. A host ESC % command can still override it.
            ApplyLanguageVariant(tab, parameters.Language);

            tab.NotifyTitleChanged();
            UpdateTabStatusDot(tab);

            // Wire Kermit auto-detect if enabled
            tab.Session.KermitAutoDetectEnabled = Themes.ThemeManager.Instance.KermitAutoDetectReceive;
            tab.Session.KermitSendInitDetected -= OnKermitSendInitDetected;
            tab.Session.KermitSendInitDetected += OnKermitSendInitDetected;

            // Colours: this connection's own if it saved some, else the Preferences default, else the window theme's pair.
            ApplyTerminalColours(tab, parameters);

            UpdateStatus($"Connected to {tab.Host}");
            UpdateStatusDisplay();
            tab.Control.Focus();

            // Stored-connection OnConnect hook (auto-login scripts and the like).
            FireOnConnectHook(tab);
        }
        return tab;
    }

    // ── Gateway In-Terminal Menu ──────────────────────────────────────

    /// <summary>
    /// Tracks state for a tab that is in gateway terminal menu mode.
    /// </summary>
    private sealed class GatewayMenuState
    {
        public ConnectionFactory.ConnectionParameters Parameters;
        public List<GatewayTerminalInfo> Terminals;
        public string InputBuffer = "";

        public GatewayMenuState(ConnectionFactory.ConnectionParameters p, List<GatewayTerminalInfo> t)
        {
            Parameters = p;
            Terminals = t;
        }
    }

    private string BuildGatewayMenuText(List<GatewayTerminalInfo> terminals)
    {
        var sb = new StringBuilder();
        sb.Append("\r\n");
        sb.Append("  ND-100/CX Terminal Server\r\n");
        sb.Append("  =========================\r\n");
        sb.Append("\r\n");

        if (terminals.Count == 0)
        {
            sb.Append("  No terminals available. Is the emulator connected?\r\n\r\n");
            sb.Append("  Press Enter to refresh, or 0 to disconnect.\r\n");
            return sb.ToString();
        }

        sb.Append("  Available terminals:\r\n\r\n");
        for (int i = 0; i < terminals.Count; i++)
        {
            var t = terminals[i];
            bool inUse = _gatewayListener != null && _gatewayListener.IsIdentCodeInUse(t.IdentCode);
            // The logical device number is what SINTRAN prints (@WHO), so it is shown next to
            // the emulator's label; the menu number on the left is still what you type. A
            // terminal with no logical device (NDIX has no SINTRAN) shows none.
            sb.Append(Helpers.GatewayMenuFormatter.TerminalLine(i + 1, t, inUse)).Append("\r\n");
        }
        sb.Append("\r\n   0. Disconnect\r\n");
        sb.Append("\r\n  Select terminal (1-");
        sb.Append(terminals.Count);
        sb.Append(", Enter=first free, 0=quit): ");
        return sb.ToString();
    }

    private async Task ConnectGatewayAsync(TabSession tab, ConnectionFactory.ConnectionParameters parameters)
    {
        if (_gatewayListener == null)
            return;

        try
        {
            if (tab.Session.IsConnected)
                await tab.Session.DisconnectAsync();

            // Replace emulator if needed
            var newEmulator = CreateEmulatorFromParameters(parameters);
            if (newEmulator != null && newEmulator is TerminalEmulatorBase newEmulatorBase &&
                EmulatorFactory.NeedsNewEmulator(tab.Session.Emulator, newEmulatorBase))
            {
                bool wasActive = (tab == _activeTab);
                _tabs.Remove(tab);
                RemoveTabHeader(tab);
                if (wasActive && _tabContent != null)
                {
                    _tabContent.Content = null;
                    _activeTab = null;
                }

                if (tab.Session.IsConnected)
                {
                    try { await tab.Session.DisconnectAsync(); }
                    catch { /* ignore */ }
                }
                tab.Dispose();

                tab = CreateTab(parameters.EmulatorType, newEmulatorBase);
            }
            else
            {
                tab.Session.Emulator.Reset();
            }

            tab.EmulatorType = parameters.EmulatorType;
            tab.LastConnectionParameters = parameters;

            var terminals = _gatewayListener.GetTerminals();

            // "Select first free" mode: show the menu, then auto-connect
            if (parameters.GatewaySelectFirstFree)
            {
                tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals));

                // Find first free
                int freeIdentCode = -1;
                string freeName = "";
                for (int i = 0; i < terminals.Count; i++)
                {
                    if (!_gatewayListener.IsIdentCodeInUse(terminals[i].IdentCode))
                    {
                        freeIdentCode = terminals[i].IdentCode;
                        freeName = terminals[i].Name;
                        break;
                    }
                }

                if (freeIdentCode < 0)
                {
                    tab.Session.WriteToTerminal("\r\n\r\n  No free terminals available.\r\n");
                    UpdateStatus("Gateway: no free terminals");
                    return;
                }

                tab.Session.WriteToTerminal($"\r\n\r\n  Auto-connecting to {freeName}...\r\n\r\n");
                await FinishGatewayConnect(tab, parameters, freeIdentCode, freeName);
                return;
            }

            // Interactive menu mode: show menu and wait for input
            tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals));
            _gatewayMenuTabs[tab.Id] = new GatewayMenuState(parameters, terminals);

            UpdateStatus("Gateway: select a terminal");
            tab.Control.Focus();
        }
        catch (Exception ex)
        {
            // No modal dialogs for connection problems — status bar only.
            var errorMessage = ex.InnerException != null
                ? $"{ex.Message} — {ex.InnerException.Message}"
                : ex.Message;
            ShowError($"Gateway connection failed: {errorMessage}");
        }
    }

    private async Task FinishGatewayConnect(TabSession tab, ConnectionFactory.ConnectionParameters parameters,
        int identCode, string termName)
    {
        if (_gatewayListener == null) return;

        if (_gatewayListener.IsIdentCodeInUse(identCode))
        {
            tab.Session.WriteToTerminal($"\r\n  {termName} is already in use.\r\n");
            // Re-show menu
            var terminals = _gatewayListener.GetTerminals();
            tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals));
            _gatewayMenuTabs[tab.Id] = new GatewayMenuState(parameters, terminals);
            return;
        }

        tab.Session.WriteToTerminal($"  Connected to {termName}\r\n\r\n");

        var connection = new GatewayConnection(_gatewayListener, identCode, termName);
        await tab.Session.ConnectAsync(connection);

        tab.Host = $"GW:{termName}";
        tab.LastConnectionParameters = parameters;
        tab.NotifyTitleChanged();
        UpdateTabStatusDot(tab);

        // Wire Kermit auto-detect if enabled
        tab.Session.KermitAutoDetectEnabled = Themes.ThemeManager.Instance.KermitAutoDetectReceive;
        tab.Session.KermitSendInitDetected -= OnKermitSendInitDetected;
        tab.Session.KermitSendInitDetected += OnKermitSendInitDetected;

        // Colours: this connection's own if it saved some, else the Preferences default, else the window theme's pair.
        ApplyTerminalColours(tab, parameters);

        UpdateStatus($"Connected to {termName} via Gateway");
        UpdateStatusDisplay();
        tab.Control.Focus();
    }

    private async void HandleGatewayMenuInput(TabSession tab, string input)
    {
        if (!_gatewayMenuTabs.TryGetValue(tab.Id, out var menuState))
            return;

        for (int ci = 0; ci < input.Length; ci++)
        {
            char c = input[ci];

            if (c == '\r' || c == '\n')
            {
                // Echo newline
                tab.Session.WriteToTerminal("\r\n");

                string line = menuState.InputBuffer.Trim();
                menuState.InputBuffer = "";

                if (line.Length == 0)
                {
                    // Enter alone = first free
                    _gatewayMenuTabs.Remove(tab.Id);

                    int freeIdentCode = -1;
                    string freeName = "";
                    for (int i = 0; i < menuState.Terminals.Count; i++)
                    {
                        if (_gatewayListener != null && !_gatewayListener.IsIdentCodeInUse(menuState.Terminals[i].IdentCode))
                        {
                            freeIdentCode = menuState.Terminals[i].IdentCode;
                            freeName = menuState.Terminals[i].Name;
                            break;
                        }
                    }

                    if (freeIdentCode < 0)
                    {
                        tab.Session.WriteToTerminal("\r\n  No free terminals available.\r\n");
                        // Re-show menu
                        var terminals2 = _gatewayListener?.GetTerminals() ?? menuState.Terminals;
                        tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals2));
                        _gatewayMenuTabs[tab.Id] = new GatewayMenuState(menuState.Parameters, terminals2);
                        return;
                    }

                    try
                    {
                        await FinishGatewayConnect(tab, menuState.Parameters, freeIdentCode, freeName);
                    }
                    catch (Exception ex)
                    {
                        tab.Session.WriteToTerminal($"\r\n  Connection failed: {ex.Message}\r\n");
                        ShowError($"Gateway connection failed: {ex.Message}");
                    }
                    return;
                }

                if (!int.TryParse(line, out int choice))
                {
                    tab.Session.WriteToTerminal("\r\n  Invalid selection. Try again.\r\n");
                    var terminals3 = _gatewayListener?.GetTerminals() ?? menuState.Terminals;
                    tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals3));
                    menuState.Terminals = terminals3;
                    return;
                }

                if (choice == 0)
                {
                    // Disconnect
                    _gatewayMenuTabs.Remove(tab.Id);
                    tab.Session.WriteToTerminal("\r\n  Goodbye.\r\n");
                    UpdateStatus("Disconnected");
                    return;
                }

                if (choice < 1 || choice > menuState.Terminals.Count)
                {
                    tab.Session.WriteToTerminal("\r\n  Invalid selection. Try again.\r\n");
                    var terminals4 = _gatewayListener?.GetTerminals() ?? menuState.Terminals;
                    tab.Session.WriteToTerminal(BuildGatewayMenuText(terminals4));
                    menuState.Terminals = terminals4;
                    return;
                }

                // Valid choice
                _gatewayMenuTabs.Remove(tab.Id);
                var terminal = menuState.Terminals[choice - 1];

                try
                {
                    await FinishGatewayConnect(tab, menuState.Parameters, terminal.IdentCode, terminal.Name);
                }
                catch (Exception ex)
                {
                    tab.Session.WriteToTerminal($"\r\n  Connection failed: {ex.Message}\r\n");
                    ShowError($"Gateway connection failed: {ex.Message}");
                }
                return;
            }
            else if (c == '\b' || c == 0x7F)
            {
                // Backspace
                if (menuState.InputBuffer.Length > 0)
                {
                    menuState.InputBuffer = menuState.InputBuffer.Substring(0, menuState.InputBuffer.Length - 1);
                    tab.Session.WriteToTerminal("\b \b");
                }
            }
            else if (c >= '0' && c <= '9')
            {
                menuState.InputBuffer += c;
                tab.Session.WriteToTerminal(c.ToString());
            }
            // Ignore other characters
        }
    }

    // ── SSH In-Terminal Login ──────────────────────────────────────────

    private sealed class SSHLoginState
    {
        public ConnectionFactory.ConnectionParameters Parameters;
        public string InputBuffer = "";
        public bool IsPasswordPhase;
        public string? Username;

        public SSHLoginState(ConnectionFactory.ConnectionParameters p) { Parameters = p; }
    }

    private async Task ConnectSSHAsync(TabSession tab, ConnectionFactory.ConnectionParameters parameters)
    {
        try
        {
            if (tab.Session.IsConnected)
                await tab.Session.DisconnectAsync();

            // Replace emulator if needed
            var newEmulator = CreateEmulatorFromParameters(parameters);
            if (newEmulator != null && newEmulator is TerminalEmulatorBase newEmulatorBase &&
                EmulatorFactory.NeedsNewEmulator(tab.Session.Emulator, newEmulatorBase))
            {
                bool wasActive = (tab == _activeTab);
                _tabs.Remove(tab);
                RemoveTabHeader(tab);
                if (wasActive && _tabContent != null)
                {
                    _tabContent.Content = null;
                    _activeTab = null;
                }

                if (tab.Session.IsConnected)
                {
                    try { await tab.Session.DisconnectAsync(); }
                    catch { /* ignore */ }
                }
                tab.Dispose();
                tab = CreateTab(parameters.EmulatorType, newEmulatorBase);
            }
            else
            {
                tab.Session.Emulator.Reset();
            }

            tab.EmulatorType = parameters.EmulatorType;
            tab.LastConnectionParameters = parameters;

            // If credentials are already provided, connect directly
            if (!string.IsNullOrEmpty(parameters.Username) && !string.IsNullOrEmpty(parameters.Password))
            {
                await FinishSSHConnectAsync(tab, parameters, parameters.Username, parameters.Password);
                return;
            }

            // In-terminal login prompt
            tab.Session.WriteToTerminal($"\r\n  SSH Login to {parameters.Host}:{parameters.Port}\r\n");
            tab.Session.WriteToTerminal("  ─────────────────────────────\r\n\r\n");

            var loginState = new SSHLoginState(parameters);

            // If username is already set, skip to password
            if (!string.IsNullOrEmpty(parameters.Username))
            {
                loginState.Username = parameters.Username;
                loginState.IsPasswordPhase = true;
                tab.Session.WriteToTerminal($"  Username: {parameters.Username}\r\n");
                tab.Session.WriteToTerminal("  Password: ");
            }
            else
            {
                tab.Session.WriteToTerminal("  Username: ");
            }

            _sshLoginTabs[tab.Id] = loginState;
            UpdateStatus($"SSH: enter credentials for {parameters.Host}");
            tab.Control.Focus();
        }
        catch (Exception ex)
        {
            ShowError($"SSH connection failed: {ex.Message}");
        }
    }

    private async void HandleSSHLoginInput(TabSession tab, string input)
    {
        if (!_sshLoginTabs.TryGetValue(tab.Id, out var loginState))
            return;

        for (int ci = 0; ci < input.Length; ci++)
        {
            char c = input[ci];

            // Ctrl+C or Escape: cancel
            if (c == 0x03 || c == 0x1B)
            {
                _sshLoginTabs.Remove(tab.Id);
                tab.SuppressDisconnectDialog = false;
                tab.Session.WriteToTerminal("\r\n\r\n  Cancelled.\r\n");
                UpdateStatus("SSH login cancelled");
                return;
            }

            if (c == '\r' || c == '\n')
            {
                tab.Session.WriteToTerminal("\r\n");
                string line = loginState.InputBuffer;
                loginState.InputBuffer = "";

                if (!loginState.IsPasswordPhase)
                {
                    // Username entered
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        tab.Session.WriteToTerminal("  Username: ");
                        return;
                    }
                    loginState.Username = line;
                    loginState.IsPasswordPhase = true;
                    tab.Session.WriteToTerminal("  Password: ");
                }
                else
                {
                    // Password entered — connect
                    _sshLoginTabs.Remove(tab.Id);
                    tab.Session.WriteToTerminal("\r\n");

                    try
                    {
                        await FinishSSHConnectAsync(tab, loginState.Parameters,
                            loginState.Username!, line);
                    }
                    catch (Exception ex)
                    {
                        string msg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;

                        // Authentication failure: let user retry
                        if (msg.Contains("Authentication", StringComparison.OrdinalIgnoreCase)
                            || msg.Contains("denied", StringComparison.OrdinalIgnoreCase)
                            || msg.Contains("password", StringComparison.OrdinalIgnoreCase))
                        {
                            tab.Session.WriteToTerminal($"  Authentication failed.\r\n\r\n");
                            loginState.InputBuffer = "";
                            loginState.IsPasswordPhase = false;
                            loginState.Username = null;
                            tab.Session.WriteToTerminal("  Username: ");
                            _sshLoginTabs[tab.Id] = loginState;
                            ShowError("SSH: authentication failed, try again");
                        }
                        else
                        {
                            tab.SuppressDisconnectDialog = false;
                            tab.Session.WriteToTerminal($"  Connection failed: {msg}\r\n");
                            ShowError($"SSH connection failed: {msg}");
                        }
                    }
                }
                return;
            }
            else if (c == '\b' || c == 0x7F)
            {
                if (loginState.InputBuffer.Length > 0)
                {
                    loginState.InputBuffer = loginState.InputBuffer.Substring(
                        0, loginState.InputBuffer.Length - 1);
                    if (loginState.IsPasswordPhase)
                        tab.Session.WriteToTerminal("\b \b");
                    else
                        tab.Session.WriteToTerminal("\b \b");
                }
            }
            else if (c >= 0x20) // printable
            {
                loginState.InputBuffer += c;
                if (loginState.IsPasswordPhase)
                    tab.Session.WriteToTerminal("*"); // mask password
                else
                    tab.Session.WriteToTerminal(c.ToString()); // echo username
            }
        }
    }

    private async Task FinishSSHConnectAsync(TabSession tab,
        ConnectionFactory.ConnectionParameters parameters, string username, string password)
    {
        tab.Session.WriteToTerminal($"  Connecting to {parameters.Host}:{parameters.Port}...\r\n");
        UpdateStatus($"Connecting to {parameters.Host}:{parameters.Port} via SSH...");

        // Set credentials on parameters for ConnectionFactory
        parameters.Username = username;
        parameters.Password = password;

        var connection = ConnectionFactory.CreateConnection(parameters);
        if (connection is not RetroTerm.Core.Protocols.Net.SSHConnection sshConn)
            throw new InvalidOperationException("Failed to create SSH connection");

        // Set up host key validation with TCS to pause SSH thread while UI dialog runs
        var hostKeyManager = new RetroTerm.Core.Protocols.Net.SSHHostKeyManager();
        sshConn.HostKeyValidation = (host, hostKey) =>
        {
            var result = hostKeyManager.ValidateHostKey(host, parameters.Port, hostKey);
            if (result.IsValid) return true;

            // Unknown or changed key — must ask user on UI thread
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    var accepted = await SSHHostKeyDialog.ShowConfirmationAsync(
                        this, host, parameters.Port,
                        result.Fingerprint, result.FingerprintMD5,
                        result.KnownFingerprint);
                    if (accepted)
                        hostKeyManager.TrustHostKey(host, parameters.Port, hostKey);
                    tcs.SetResult(accepted);
                }
                catch
                {
                    tcs.SetResult(false);
                }
            });

            // Block SSH.NET's background thread until dialog completes
            // Safe: SSH connect runs on Task.Run thread, not UI thread
            return tcs.Task.GetAwaiter().GetResult();
        };

        // Suppress spurious disconnect dialogs during entire SSH login flow.
        // Only cleared on success — retries keep the flag true.
        tab.SuppressDisconnectDialog = true;
        try
        {
            await tab.Session.ConnectAsync(connection);

            tab.Host = $"{parameters.Host}:{parameters.Port}";
            tab.LastConnectionParameters = parameters;
            tab.NotifyTitleChanged();
            UpdateTabStatusDot(tab);

            // Wire Kermit auto-detect if enabled
            tab.Session.KermitAutoDetectEnabled = Themes.ThemeManager.Instance.KermitAutoDetectReceive;
            tab.Session.KermitSendInitDetected -= OnKermitSendInitDetected;
            tab.Session.KermitSendInitDetected += OnKermitSendInitDetected;

            // Colours: this connection's own if it saved some, else the Preferences default, else the window theme's pair.
            ApplyTerminalColours(tab, parameters);

            tab.SuppressDisconnectDialog = false;
            UpdateStatus($"Connected to {tab.Host} (SSH)");
            UpdateStatusDisplay();
            tab.Control.Focus();
        }
        catch
        {
            // Do NOT clear SuppressDisconnectDialog here — the caller
            // (HandleSSHLoginInput) may retry, and async StatusChanged events
            // can arrive after this catch runs.
            // Clean up the session if it partially connected
            if (tab.Session.IsConnected)
            {
                try { await tab.Session.DisconnectAsync(); }
                catch { /* ignore */ }
            }
            throw; // re-throw for caller to handle
        }
    }

    private async void OnDisconnectClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null && _activeTab.Session.IsConnected)
        {
            try
            {
                StopSessionLogging(_activeTab);
                await _activeTab.Session.DisconnectAsync();
                _activeTab.Host = null;
                _activeTab.NotifyTitleChanged();
                UpdateTabStatusDot(_activeTab);
                UpdateStatus("Disconnected");
                UpdateStatusDisplay();
                UpdateMenuState();
            }
            catch (Exception ex)
            {
                ShowError($"Disconnect error: {ex.Message}");
            }
        }
    }

    // ───────────────────────────────────────────────────────────────────
    // File Transfer
    // ───────────────────────────────────────────────────────────────────

    private KermitOptions BuildKermitOptionsFromPreferences()
    {
        var tm = Themes.ThemeManager.Instance;
        return new KermitOptions
        {
            Parity = (ParityMode)tm.KermitParity,
            Force8BitQuoting = tm.KermitForce8BitQuoting,
            Delay = tm.KermitDelay,
            Timeout = tm.KermitTimeout,
            MaxRetries = tm.KermitMaxRetries,
            BlockCheckType = Math.Max(1, tm.KermitBlockCheckType),
            MaxReceivePacketSize = tm.KermitPacketSize > 0 ? tm.KermitPacketSize : 80
        };
    }

    private FileCollisionMode GetFileCollisionFromPreferences()
    {
        return (FileCollisionMode)Themes.ThemeManager.Instance.KermitFileCollision;
    }

    // The running IND transfer of a 3270 tab, so Cancel Transfer can stop it. Null when none.
    private CancellationTokenSource? _hostTransferCancel;

    /// <summary>
    /// Transfer, Send or Receive, on a 3270 tab: IND instead of Kermit. The dialog collects
    /// the fields and the registered HOSTSEND or HOSTRECEIVE command does the work, the same
    /// command a .rts script and MCP run.
    /// </summary>
    /// <param name="upload">
    /// True for Send (IND PUT), false for Receive (GET).
    /// </param>
    /// <returns>
    /// True when the tab is a 3270 tab and the request was handled here.
    /// </returns>
    private bool TryHostFileTransfer(bool upload)
    {
        TabSession? tab = _activeTab;
        if (tab == null || tab.Session.Emulator is not Core.Transfer.IHostFileTransfer)
        {
            return false;
        }

        _ = RunHostFileTransferAsync(tab, upload);
        return true;
    }

    private async Task RunHostFileTransferAsync(TabSession tab, bool upload)
    {
        if (_hostTransferCancel != null)
        {
            UpdateStatus("A host file transfer is already running.");
            return;
        }

        // The host type choice starts at the connection's (HostFileTransfer.HostOf).
        var dialog = new Views.HostFileTransferDialog(upload, Core.Commands.Builtin.HostFileTransfer.HostOf(tab.Session));
        Core.Commands.CommandArgs? args = await dialog.AskAsync(this).ConfigureAwait(true);
        if (args == null)
        {
            return;
        }

        // A download over a PC file that is already there: Replace, Append or Cancel, passed on
        // as exists= (HostFileTransfer.ExistingPcFileChoice, the one rule; Ronny, 30 November
        // 2026). APPEND typed into the options already says append.
        string pcPath = args.GetString("path") ?? string.Empty;
        string options = (args.GetString("options") ?? string.Empty).Trim();
        if (!upload && System.IO.File.Exists(pcPath) && !Core.Commands.Builtin.HostFileTransfer.HasAppend(options))
        {
            string question = "The PC file " + pcPath + " is already there. Replace it, or append the data set to its end?";
            Core.Commands.Builtin.ExistingPcFile choice = await Views.ConfirmReplaceDialog.AskExistingAsync(this, question).ConfigureAwait(true);
            if (choice == Core.Commands.Builtin.ExistingPcFile.Refuse)
            {
                UpdateStatus("Nothing was sent: the PC file " + pcPath + " is already there.");
                return;
            }

            args.Set("exists", choice == Core.Commands.Builtin.ExistingPcFile.Append ? "append" : "replace");
        }

        // Ask before a transfer replaces something; the command refuses without overwrite=yes,
        // and this is the person saying yes (HostFileTransfer.WhatWouldBeReplaced, the one rule).
        string? replaced = upload ? Core.Commands.Builtin.HostFileTransfer.WhatWouldBeReplaced(upload,
            args.GetString("dataset") ?? string.Empty, pcPath, options) : null;
        if (replaced != null)
        {
            if (!await Views.ConfirmReplaceDialog.AskAsync(this, replaced).ConfigureAwait(true))
            {
                UpdateStatus("Nothing was sent: " + replaced);
                return;
            }

            args.Set("overwrite", "yes");
        }

        _hostTransferCancel = new CancellationTokenSource();
        CancelTransferMenuItem.IsEnabled = true;
        string what = (upload ? "Sending " : "Receiving ") + args.GetString("path");
        UpdateStatus(what + " ...");

        // The bytes moved so far on the status bar (RetroIO IndFileTransfer.Progress through the
        // session), posted from the session thread.
        bool finished = false;
        Action<long> onProgress = bytes => Dispatcher.UIThread.Post(() =>
        {
            if (!finished)
            {
                UpdateStatus(what + ": " + bytes + " bytes moved");
            }
        });
        tab.Session.HostFileTransferProgress += onProgress;
        try
        {
            var result = await GetOrCreateCommandRegistry()
                .ExecuteAsync(dialog.CommandName, tab.Session, args, _hostTransferCancel.Token)
                .ConfigureAwait(true);
            finished = true;
            UpdateStatus(result.Success ? result.Output ?? "Transfer complete" : "Transfer failed: " + result.Error);
        }
        catch (Exception ex)
        {
            finished = true;
            ShowError("Transfer failed: " + ex.Message);
        }
        finally
        {
            tab.Session.HostFileTransferProgress -= onProgress;
            _hostTransferCancel.Dispose();
            _hostTransferCancel = null;
            CancelTransferMenuItem.IsEnabled = false;
        }
    }

    private async void OnSendFileClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab == null || !_activeTab.Session.IsConnected) return;
        if (TryHostFileTransfer(true)) return;

        try
        {
            // Pick files
            var storageProvider = StorageProvider;
            if (storageProvider == null) return;

            var files = await storageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = "Select Files to Send",
                AllowMultiple = true
            });

            if (files == null || files.Count == 0) return;

            var paths = new string[files.Count];
            for (int i = 0; i < files.Count; i++)
            {
                paths[i] = files[i].Path.LocalPath;
            }

            var options = BuildKermitOptionsFromPreferences();
            var handler = new KermitFileTransfer(options);
            handler.FileCollision = GetFileCollisionFromPreferences();

            _transferProgressWindow = new FileTransferProgressWindow(_activeTab.Session, TransferDirection.Send);
            _transferProgressWindow.Show(this);

            _activeTab.Session.TransferStateChanged -= OnActiveTabTransferStateChanged;
            _activeTab.Session.TransferStateChanged += OnActiveTabTransferStateChanged;

            await _activeTab.Session.StartFileTransferAsync(
                handler, TransferDirection.Send, paths, CancellationToken.None);
        }
        catch (Exception ex)
        {
            ShowError($"Send failed: {ex.Message}");
        }
    }

    private async void OnReceiveFileClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab == null || !_activeTab.Session.IsConnected) return;
        if (TryHostFileTransfer(false)) return;

        try
        {
            // Pick destination folder
            var storageProvider = StorageProvider;
            if (storageProvider == null) return;

            var folders = await storageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
            {
                Title = "Select Save Directory",
                AllowMultiple = false
            });

            if (folders == null || folders.Count == 0) return;

            var folderPath = folders[0].Path.LocalPath;

            var options = BuildKermitOptionsFromPreferences();
            var handler = new KermitFileTransfer(options);
            handler.FileCollision = GetFileCollisionFromPreferences();

            _transferProgressWindow = new FileTransferProgressWindow(_activeTab.Session, TransferDirection.Receive);
            _transferProgressWindow.Show(this);

            _activeTab.Session.TransferStateChanged -= OnActiveTabTransferStateChanged;
            _activeTab.Session.TransferStateChanged += OnActiveTabTransferStateChanged;

            await _activeTab.Session.StartFileTransferAsync(
                handler, TransferDirection.Receive, new[] { folderPath }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            ShowError($"Receive failed: {ex.Message}");
        }
    }

    private void OnCancelTransferClick(object? sender, RoutedEventArgs e)
    {
        if (_hostTransferCancel != null)
        {
            _hostTransferCancel.Cancel();
            return;
        }

        _activeTab?.Session.CancelFileTransfer();
    }

    private void OnKermitSendInitDetected()
    {
        Dispatcher.UIThread.Post(async () =>
        {
            if (_activeTab == null || !_activeTab.Session.IsConnected || _activeTab.Session.IsTransferActive)
                return;

            try
            {
                var storageProvider = StorageProvider;
                if (storageProvider == null) return;

                var folders = await storageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
                {
                    Title = "Kermit auto-detect: Select Save Directory",
                    AllowMultiple = false
                });

                if (folders == null || folders.Count == 0) return;

                var folderPath = folders[0].Path.LocalPath;
                var options = BuildKermitOptionsFromPreferences();
                var handler = new KermitFileTransfer(options);
                handler.FileCollision = GetFileCollisionFromPreferences();

                _transferProgressWindow = new FileTransferProgressWindow(_activeTab.Session, TransferDirection.Receive);
                _transferProgressWindow.Show(this);

                _activeTab.Session.TransferStateChanged -= OnActiveTabTransferStateChanged;
                _activeTab.Session.TransferStateChanged += OnActiveTabTransferStateChanged;

                await _activeTab.Session.StartFileTransferAsync(
                    handler, TransferDirection.Receive, new[] { folderPath }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                ShowError($"Auto-detect receive failed: {ex.Message}");
            }
        });
    }

    private void OnActiveTabTransferStateChanged(bool active)
    {
        Dispatcher.UIThread.Post(() =>
        {
            UpdateTransferMenuState();
            UpdateTransferIndicator();
            UpdateKermitDebugStatistics();
        });
    }

    private void UpdateTransferMenuState()
    {
        bool isConnected = _activeTab != null && _activeTab.Session.IsConnected;
        bool isTransferring = _activeTab != null && _activeTab.Session.IsTransferActive;

        var sendItem = this.FindControl<MenuItem>("SendFileMenuItem");
        var receiveItem = this.FindControl<MenuItem>("ReceiveFileMenuItem");
        var cancelItem = this.FindControl<MenuItem>("CancelTransferMenuItem");

        if (sendItem != null) sendItem.IsEnabled = isConnected && !isTransferring;
        if (receiveItem != null) receiveItem.IsEnabled = isConnected && !isTransferring;
        if (cancelItem != null) cancelItem.IsEnabled = isTransferring;

        // IBM Host Files moves files with IND$FILE, so only a connected 3270 tab can use it.
        var hostFilesItem = this.FindControl<MenuItem>("HostFilesMenuItem");
        if (hostFilesItem != null) hostFilesItem.IsEnabled = isConnected && _activeTab!.Session.Emulator is Core.Transfer.IHostFileTransfer;
    }

    /// <summary>
    /// Transfer, IBM Host Files: the window that views, downloads and uploads a host data set by
    /// name on the active 3270 tab (HostFilesWindow; the work is HostFileTransfer in Core).
    /// </summary>
    /// <param name="sender">
    /// The menu item.
    /// </param>
    /// <param name="e">
    /// The click.
    /// </param>
    private void OnHostFilesClick(object? sender, RoutedEventArgs e)
    {
        TabSession? tab = _activeTab;
        if (tab == null || !tab.Session.IsConnected || tab.Session.Emulator is not Core.Transfer.IHostFileTransfer)
        {
            return;
        }

        new Views.HostFilesWindow(tab.Session, tab.Title).Show(this);
    }

    private void UpdateTransferIndicator()
    {
        var indicator = this.FindControl<TextBlock>("TransferIndicator");
        if (indicator != null)
            indicator.IsVisible = _activeTab != null && _activeTab.Session.IsTransferActive;
    }

    // ───────────────────────────────────────────────────────────────────
    // Disconnection Dialog
    // ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether Connection - Reconnect can do anything for a tab.
    /// </summary>
    /// <param name="tab">
    /// The tab to ask about, or null when there is none.
    /// </param>
    /// <returns>
    /// True when the tab is disconnected and still remembers what it was connected to.
    /// </returns>
    /// <remarks>
    /// One rule, read by the menu AND by the message that points at the menu. They were two copies
    /// of the same condition until 31 August 2026, and they disagreed: a connect that FAILED never
    /// reached the line that stores the parameters, so Reconnect was greyed out while the notice on
    /// screen told the reader to use it. Telling somebody to click a disabled item is worse than
    /// telling them nothing.
    /// </remarks>
    internal static bool CanReconnect(TabSession? tab)
    {
        return tab != null
            && !tab.Session.IsConnected
            && tab.LastConnectionParameters != null;
    }

    /// <summary>
    /// Non-blocking replacement for the old "Connection Lost" modal dialog:
    /// the reason is written into the tab's own terminal and shown in the status
    /// bar when the tab is active. Nothing blocks — MCP clients and scripts learn
    /// about the drop through the session's ConnectionLost event, and a human sees
    /// it on the screen it belongs to.
    /// </summary>
    /// <param name="tab">
    /// The tab whose screen the notice is written on.
    /// </param>
    /// <param name="message">
    /// The reason the connection ended.
    /// </param>
    private void ShowDisconnectionNotice(TabSession tab, string message)
    {
        // The advice has to match what the menu will actually let the reader do. A dropped
        // connection can be reconnected; a connect that never succeeded has nothing to go back to,
        // and must be sent somewhere that works instead.
        string advice = CanReconnect(tab)
            ? "Reconnect with Connection \u2192 Reconnect."
            : "This tab has nothing to reconnect to \u2014 open the connection again from "
              + "Connection \u2192 Manage Connections, or Connection \u2192 Quick Connect.";

        tab.Session.WriteToTerminal($"\r\n\r\n  [{message}]\r\n  {advice}\r\n");
        if (tab == _activeTab)
        {
            UpdateStatus(message);
        }

        // The menu is re-evaluated here too, so what is greyed out agrees with what was just
        // printed rather than with whatever state the menu was last updated for.
        UpdateMenuState();
    }

    // ───────────────────────────────────────────────────────────────────
    // Status Display
    // ───────────────────────────────────────────────────────────────────

    private void UpdateStatus(string message)
    {
        if (_frame != null) _frame.StatusText = message;
    }

    /// <summary>
    /// Shows a failure in the red error strip at the top of the work area (UI style guide
    /// section 7: errors never go in the bottom row; the strip stays until dismissed). The bottom
    /// row keeps its normal status text.
    /// </summary>
    /// <param name="message">
    /// What failed, and what to do about it when that is known.
    /// </param>
    internal void ShowError(string message)
    {
        if (_frame != null) _frame.ErrorMessage = message;
    }

    /// <summary>The red error strip's text, or null while it is hidden. For tests.</summary>
    internal string? ErrorTextForTesting => _frame?.ErrorMessage;

    // Shows the active tab's IWindowStatusTerminal text, or hides the field when the terminal has
    // none (every terminal but the 3270).
    private void UpdateTerminalStatusInfo()
    {
        if (_terminalStatusInfo == null)
        {
            return;
        }

        string? text = _activeTab?.Session.Emulator is RetroTerm.Core.Terminal.Input.IWindowStatusTerminal terminal
            ? terminal.WindowStatusText
            : null;
        bool show = !string.IsNullOrEmpty(text);
        if (show && _terminalStatusInfo.Text != text)
        {
            _terminalStatusInfo.Text = text;
        }

        if (_terminalStatusInfo.IsVisible != show)
        {
            _terminalStatusInfo.IsVisible = show;
        }
    }

    /// <summary>
    /// The title row's connection chip and the window title follow the tab in front (UI style
    /// guide section 12, Ronny 2 December 2026): the app name is shown once, in the Windows title
    /// bar as "RetroTerm - tab"; the title row shows the connection with its status dot instead.
    /// The welcome tab and an empty window show "No connection" and plain "RetroTerm".
    /// </summary>
    private void UpdateTitleRow()
    {
        TabSession? tab = _activeTab;
        bool hasConnection = tab != null && !string.IsNullOrEmpty(tab.Host);
        Title = hasConnection ? "RetroTerm - " + tab!.Title : "RetroTerm";
        RefreshSidePanel();

        TextBlock? name = this.FindControl<TextBlock>("ConnectionName");
        Avalonia.Controls.Shapes.Ellipse? dot = this.FindControl<Avalonia.Controls.Shapes.Ellipse>("ConnectionDot");
        Border? chip = this.FindControl<Border>("ConnectionChip");
        if (name == null || dot == null || chip == null) return;

        name.Text = hasConnection ? tab!.Title : "No connection";
        bool connected = hasConnection && tab!.IsConnected;

        // Theme colours, bound so they follow a theme change: green-ish "on" from the theme's
        // success colour when connected, the disabled text colour when not.
        Themes.ThemeBrushes.Bind(dot, Avalonia.Controls.Shapes.Shape.FillProperty, connected ? "SuccessBrush" : "DisabledTextBrush");
        ToolTip.SetTip(chip, !hasConnection
            ? "No connection in the tab in front"
            : (connected ? "Connected: " : "Not connected: ") + tab!.Title);
    }

    /// <summary>What the title row's connection chip says. For tests.</summary>
    internal string? ConnectionChipTextForTesting => this.FindControl<TextBlock>("ConnectionName")?.Text;

    private void UpdateStatusDisplay()
    {
        UpdateTitleRow();
        UpdateTerminalStatusInfo();

        // The tab in front, or its terminal, may have changed: the special-keys bar follows.
        RefreshSpecialKeysBar();
        if (_connectionInfo != null)
        {
            var host = _activeTab?.Host;
            var emType = _activeTab?.EmulatorType;
            if (!string.IsNullOrEmpty(host) && !string.IsNullOrEmpty(emType))
            {
                // "host | TLS | terminal" on a TLS connection (TlsTransport.ConnectionInfoText).
                _connectionInfo.Text = RetroTerm.Core.Protocols.TlsTransport.ConnectionInfoText(host, emType, _activeTab?.Session.Connection);
                _connectionInfo.IsVisible = true;
            }
            else
            {
                _connectionInfo.IsVisible = false;
            }
        }

        if (_modeIndicator != null && _activeTab != null)
        {
            bool is2115Mode = false;
            if (_activeTab.Session.Emulator is TDV1200Emulator tdv1200)
                is2115Mode = tdv1200.Is2115CompatibilityMode;
            else if (_activeTab.Session.Emulator is TDV2215Emulator tdv2215)
                is2115Mode = tdv2215.Is2115CompatibilityMode;
            else if (_activeTab.Session.Emulator is TDV2200Emulator tdv2200)
                is2115Mode = tdv2200.Is2115CompatibilityMode;

            _modeIndicator.Text = is2115Mode ? "\u26a0 2115 MODE" : "";
            _modeIndicator.IsVisible = is2115Mode;
        }
        else if (_modeIndicator != null)
        {
            _modeIndicator.IsVisible = false;
        }
    }

    private void UpdateMenuState()
    {
        var disconnectItem = this.FindControl<MenuItem>("DisconnectMenuItem");
        if (disconnectItem != null)
            disconnectItem.IsEnabled = _activeTab != null && _activeTab.Session.IsConnected;

        var reconnectItem = this.FindControl<MenuItem>("ReconnectMenuItem");
        if (reconnectItem != null)
            reconnectItem.IsEnabled = CanReconnect(_activeTab);

        UpdateTransferMenuState();
        UpdateTransferIndicator();
    }

    private void UpdateRecIndicator()
    {
        var recIndicator = this.FindControl<TextBlock>("RecIndicator");
        if (recIndicator != null)
            recIndicator.IsVisible = _activeTab?.Logger != null && _activeTab.Logger.IsLogging;

        var startItem = this.FindControl<MenuItem>("StartSessionLogMenuItem");
        var stopItem = this.FindControl<MenuItem>("StopSessionLogMenuItem");
        if (startItem != null && stopItem != null)
        {
            bool isLogging = _activeTab?.Logger != null && _activeTab.Logger.IsLogging;
            startItem.IsEnabled = !isLogging;
            stopItem.IsEnabled = isLogging;
        }
    }

    // ───────────────────────────────────────────────────────────────────
    // Session Logging (per-tab)
    // ───────────────────────────────────────────────────────────────────

    private async void OnStartSessionLogClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab == null) return;
        try
        {
            var storageProvider = StorageProvider;
            if (storageProvider == null) return;

            var file = await storageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = "Save Session Log",
                ShowOverwritePrompt = true,
                SuggestedFileName = "session.log",
                FileTypeChoices = new[]
                {
                    new Avalonia.Platform.Storage.FilePickerFileType("Hex Dump Log") { Patterns = new[] { "*.log" } },
                    new Avalonia.Platform.Storage.FilePickerFileType("Decoded Text") { Patterns = new[] { "*.txt" } },
                    new Avalonia.Platform.Storage.FilePickerFileType("Raw Binary") { Patterns = new[] { "*.bin" } },
                    new Avalonia.Platform.Storage.FilePickerFileType("All files") { Patterns = new[] { "*" } }
                }
            });
            if (file == null) return;

            var filePath = file.Path.LocalPath;
            SessionLogFormat format;
            if (filePath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                format = SessionLogFormat.RawBinary;
            else if (filePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                format = SessionLogFormat.DecodedText;
            else
                format = SessionLogFormat.HexDump;

            var logger = new FileSessionDataLogger();
            logger.Start(filePath, format);
            _activeTab.Logger = logger;
            _activeTab.Session.DataLogger = logger;
            UpdateRecIndicator();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error starting session log: {ex.Message}");
        }
    }

    private void OnStopSessionLogClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null) StopSessionLogging(_activeTab);
    }

    private void StopSessionLogging(TabSession tab)
    {
        if (tab.Logger == null) return;
        tab.Session.DataLogger = null;
        tab.Logger.Dispose();
        tab.Logger = null;
        if (tab == _activeTab) UpdateRecIndicator();
    }

    // ───────────────────────────────────────────────────────────────────
    // Menu Handlers
    // ───────────────────────────────────────────────────────────────────

    // Preferences is the Settings tab now (UI style guide section 4), not a window of its own.
    private void OnPreferencesClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.settings.open");

    private void OnExitClick(object? sender, RoutedEventArgs e) => Close();

    private static string GetAssemblyMetadata(System.Reflection.Assembly assembly, string key)
    {
        var attributes = assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false);
        for (int i = 0; i < attributes.Length; i++)
        {
            var attr = (System.Reflection.AssemblyMetadataAttribute)attributes[i];
            if (string.Equals(attr.Key, key, StringComparison.Ordinal))
                return attr.Value ?? string.Empty;
        }
        return string.Empty;
    }

    /// <summary>
    /// The 3270 introduction on the docs site (docs\IBM3270-INTRODUCTION.md, published by DocFX
    /// at docs/IBM3270-INTRODUCTION.html). Ronny, 23 November 2026: the Help menu opens the web
    /// page rather than showing the Markdown inside the app.
    /// </summary>
    public const string Ibm3270IntroductionUrl = "https://retrocorelabs.github.io/RetroTerm/docs/IBM3270-INTRODUCTION.html";

    /// <summary>
    /// Gets or sets what opens a web page, so a test can see the address instead of a browser
    /// starting. Null opens it with the system's browser through Avalonia's launcher.
    /// </summary>
    public System.Func<System.Uri, System.Threading.Tasks.Task>? OpenWebPageForTesting { get; set; }

    private async void OnIbm3270IntroductionClick(object? sender, RoutedEventArgs e)
    {
        var uri = new System.Uri(Ibm3270IntroductionUrl);
        if (OpenWebPageForTesting != null)
        {
            await OpenWebPageForTesting(uri);
            return;
        }

        try
        {
            await Launcher.LaunchUriAsync(uri);
        }
        catch (System.Exception ex)
        {
            ShowError("Could not open " + Ibm3270IntroductionUrl + ": " + ex.Message);
        }
    }

    private async void OnAboutClick(object? sender, RoutedEventArgs e)
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        var version = assembly.GetName().Version;
        string appVersion = version != null ? version.ToString() : "unknown";

        string buildDate = GetAssemblyMetadata(assembly, "BuildDate");
        string buildTime = GetAssemblyMetadata(assembly, "BuildTime");
        string buildInfo = string.Empty;
        if (buildDate.Length > 0 || buildTime.Length > 0)
            buildInfo = $" ({buildDate} {buildTime})".TrimEnd();

        var aboutDialog = new Window
        {
            Title = "About RetroTerm",
            Width = 450,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };
        // Theme brushes throughout, and the OK button on the shared dialog class - until
        // 27 September 2026 this dialog was hex-coded and its OK button lost its fill under the
        // mouse (see the note above the Button styles in DarkTheme.axaml).
        aboutDialog[!Window.BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var border = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(24)
        };
        border[!Border.BackgroundProperty] = new DynamicResourceExtension("PanelBackgroundBrush");
        border[!Border.BorderBrushProperty] = new DynamicResourceExtension("BorderBrush");

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(ThemedText("RetroTerm", "PrimaryTextBrush", 24, FontWeight.SemiBold, 0));
        panel.Children.Add(ThemedText($"Version {appVersion}{buildInfo}", "SecondaryTextBrush", 13, FontWeight.Normal, 0));
        panel.Children.Add(ThemedText("A modern terminal emulator with vintage soul", "PrimaryTextBrush", 13, FontWeight.Normal, 8));
        panel.Children.Add(ThemedText("Supports: VT100, VT220, TDV1200, TDV2215, TDV2200, ANSI\nProtocols: Telnet, SSH, ND-100 Gateway", "SecondaryTextBrush", 13, FontWeight.Normal, 4));
        panel.Children.Add(ThemedText("Copyright Ronny Hansen 2024-2026", "DisabledTextBrush", 12, FontWeight.Normal, 4));

        var aboutOkButton = new Button
        {
            Content = "OK",
            Classes = { "Primary" },
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0)
        };
        aboutOkButton.Click += (_, _) => aboutDialog.Close();
        panel.Children.Add(aboutOkButton);

        border.Child = panel;
        aboutDialog.Content = border;
        await aboutDialog.ShowDialog(this);
    }

    /// <summary>
    /// A text block for the About dialog, coloured by a theme brush rather than a hex value.
    /// </summary>
    /// <param name="text">
    /// The text to show.
    /// </param>
    /// <param name="brushKey">
    /// The theme brush resource for the text colour, for example PrimaryTextBrush.
    /// </param>
    /// <param name="fontSize">
    /// Font size in points.
    /// </param>
    /// <param name="weight">
    /// Font weight.
    /// </param>
    /// <param name="topMargin">
    /// Space above the block.
    /// </param>
    /// <returns>
    /// A wrapping text block bound to the brush.
    /// </returns>
    private static TextBlock ThemedText(string text, string brushKey, double fontSize, FontWeight weight, double topMargin)
    {
        var block = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontSize = fontSize,
            FontWeight = weight,
            Margin = new Thickness(0, topMargin, 0, 0)
        };
        block[!TextBlock.ForegroundProperty] = new DynamicResourceExtension(brushKey);
        return block;
    }

    // Every tool window menu item runs ui.tool.open (MainWindow.UiCommands.cs), the same
    // command the MCP server calls (UI style guide section 13).
    private void OnLogClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "log");

    /// <summary>
    /// Opens the two-pane protocol trace. Opening the window enables capture in
    /// <see cref="ProtocolTracer"/>; closing it disables capture again.
    /// </summary>
    private void OnProtocolMonitorClick(object? sender, RoutedEventArgs e)
        => RunUiCommand("ui.tool.open", "tool", "protocol-monitor");

    private void OnKeyboardReferenceClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "keyboard-reference");

    // What ui.tool.open tool=keyboard-reference does.
    private void OpenKeyboardReference()
    {
        var emulatorType = _activeTab?.EmulatorType ?? "TDV2200";

        // One reference window, kept so a tab change can rebuild it for the new tab's terminal.
        if (_keyboardReferenceWindow != null)
        {
            _keyboardReferenceWindow.ShowFor(_activeTab?.Session.Emulator, emulatorType);
            _keyboardReferenceWindow.Activate();
            return;
        }

        var keyboardWindow = new KeyboardReferenceWindow(_activeTab?.Session.Emulator, emulatorType);
        keyboardWindow.Closed += (_, _) => _keyboardReferenceWindow = null;
        _keyboardReferenceWindow = keyboardWindow;
        keyboardWindow.Show(this);
    }

    // The open Keyboard Reference window, or null. It follows the active tab (28 November 2026).
    private KeyboardReferenceWindow? _keyboardReferenceWindow;

    private void OnConfigurePushKeysClick(object? sender, RoutedEventArgs e)
    {
        var pushKeysDialog = new ProgrammableKeysDialog();
        pushKeysDialog.TestKeyRequested += async (s, byteString) =>
        {
            if (_activeTab != null && _activeTab.Session.IsConnected)
                await _activeTab.Session.SendInputAsync(byteString);
        };
        pushKeysDialog.ShowDialog(this);
    }

    private void OnGatewayDebugClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "gateway-debug");

    // What ui.tool.open tool=gateway-debug does.
    private void OpenGatewayDebug()
    {
        if (_gatewayListener == null) return;

        GatewayListener listener = _gatewayListener;
        ShowToolWindow("gateway-debug", () => new GatewayDebugWindow(listener));
    }

    private void OnKermitDebugClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "kermit-debug");

    // What ui.tool.open tool=kermit-debug does.
    private void OpenKermitDebug()
    {
        // Reuse existing window if open
        if (_kermitDebugWindow != null && IsToolWindowOpen(_kermitDebugWindow))
        {
            _kermitDebugWindow.Activate();
            return;
        }

        _kermitDebugWindow = new KermitDebugWindow();

        // If there's an active transfer, wire up the statistics immediately
        if (_activeTab?.Session.ActiveTransferHandler is KermitFileTransfer kermit)
        {
            _kermitDebugWindow.SetStatistics(kermit.Statistics);
        }

        _kermitDebugWindow.Closed += (_, _) => { _kermitDebugWindow = null; };
        _kermitDebugWindow.Show(this);
    }

    private void OnOpcomDebugClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "opcom-debug");

    // What ui.tool.open tool=opcom-debug does.
    private void OpenOpcomDebug()
    {
        // Reuse existing window if open
        if (_opcomDebugWindow != null && IsToolWindowOpen(_opcomDebugWindow))
        {
            _opcomDebugWindow.Activate();
            return;
        }

        if (_activeTab?.Session == null) return;

        _opcomDebugWindow = new OpcomDebugWindow();
        _opcomDebugWindow.Initialize(_activeTab.Session);
        _opcomDebugWindow.Closed += (_, _) => { _opcomDebugWindow = null; };
        _opcomDebugWindow.Show(this);
    }

    private void UpdateKermitDebugStatistics()
    {
        if (_kermitDebugWindow == null || !IsToolWindowOpen(_kermitDebugWindow)) return;

        // Only push new statistics when a transfer starts — don't null them out
        // on completion so the debug window keeps showing the final counters
        if (_activeTab?.Session.ActiveTransferHandler is KermitFileTransfer kermit)
            _kermitDebugWindow.SetStatistics(kermit.Statistics);
    }

    private void OnGatewayStatisticsClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "gateway-statistics");

    // What ui.tool.open tool=gateway-statistics does.
    private void OpenGatewayStatistics()
    {
        if (_gatewayListener == null) return;

        GatewayListener listener = _gatewayListener;
        ShowToolWindow("gateway-statistics", () => new GatewayStatisticsWindow(listener));
    }

    private async void OnGatewayDiskImagesClick(object? sender, RoutedEventArgs e)
    {
        if (_gatewayListener == null || _gatewayDiskSettings == null) return;

        var diskWindow = new GatewayDiskConfigWindow(_gatewayListener, _gatewayDiskSettings);
        await diskWindow.ShowDialog(this);

        // Reload settings after dialog closes (Apply may have saved new settings)
        _gatewayDiskSettings = GatewayDiskSettings.Load();
    }

    /// <summary>
    /// Opens (or, when open, closes) the keyboard window exactly as the menu item does, and hands
    /// it back so a test can drive it.
    /// </summary>
    /// <returns>
    /// The keyboard window.
    /// </returns>
    internal VirtualKeyboardWindow ToggleVirtualKeyboardForTesting()
    {
        OnVirtualKeyboardClick(null, new RoutedEventArgs());
        return _virtualKeyboardWindow!;
    }

    // The menu item is a switch: it closes the keyboard window when it is showing.
    private void OnVirtualKeyboardClick(object? sender, RoutedEventArgs e)
        => RunUiCommand(FindToolWindow("virtual-keyboard") != null ? "ui.tool.close" : "ui.tool.open", "tool", "virtual-keyboard");

    // What ui.tool.open and ui.tool.close do for tool=virtual-keyboard: show it, or hide it when showing.
    private void ToggleVirtualKeyboard()
    {
        var menuItem = this.FindControl<MenuItem>("VirtualKeyboardMenuItem");

        if (_virtualKeyboardWindow == null)
        {
            _virtualKeyboardWindow = new VirtualKeyboardWindow();
            _virtualKeyboardWindow.InputReceived += OnVirtualKeyboardInput;
            _virtualKeyboardWindow.LayoutChanged += OnVirtualKeyboardLayoutChanged;
            _virtualKeyboardWindow.DescribedKeyPressed += OnDescribedKeyPressed;
        }

        _virtualKeyboardWindow.SetKeyboardMapper(_activeTab?.Control.GetKeyboardMapper());
        _virtualKeyboardWindow.CurrentTerminalModes = GetCurrentTerminalModes();

        // Mirror the active terminal's indicator lamps on the keyboard panel.
        SyncVirtualKeyboardLamps();

        // Sync layout dropdown to active terminal's language
        var lang = _activeTab?.LastConnectionParameters?.Language;
        if (!string.IsNullOrEmpty(lang))
            _virtualKeyboardWindow.SetLayout(lang);

        if (IsToolDocked("virtual-keyboard"))
        {
            // Docked: closing takes it out of the dock and keeps the window hidden, as Hide does.
            CloseDockedTool("virtual-keyboard");
            if (menuItem != null) menuItem.Header = "Virtual Keyboard";
        }
        else if (_virtualKeyboardWindow.IsVisible)
        {
            _virtualKeyboardWindow.Hide();
            if (menuItem != null) menuItem.Header = "Virtual Keyboard";
        }
        else
        {
            _virtualKeyboardWindow.Show();
            if (menuItem != null) menuItem.Header = "\u2713 Virtual Keyboard";
        }
    }

    private void OnCopyClick(object? sender, RoutedEventArgs e) => _activeTab?.Control.Copy();
    private void OnPasteClick(object? sender, RoutedEventArgs e) => _activeTab?.Control.Paste();
    private void OnSelectAllClick(object? sender, RoutedEventArgs e) => _activeTab?.Control.SelectAll();
    private void OnFindClick(object? sender, RoutedEventArgs e) => ToggleSearchBar();

    // ───────────────────────────────────────────────────────────────────
    // Virtual Keyboard
    // ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Points the virtual keyboard's indicator lamps at the active tab's emulator and
    /// connection state. Safe to call when the keyboard window is closed or the active
    /// terminal is not a TDV model.
    /// </summary>
    private void SyncVirtualKeyboardLamps()
    {
        if (_virtualKeyboardWindow == null)
            return;

        // Non-TDV emulators (VT100 etc.) have no indicator lamps; passing null blanks them.
        _virtualKeyboardWindow.AttachLedSource(_activeTab?.Session?.Emulator as TDVEmulatorBase);

        // The keyboard of the tab's own terminal: a 3270 brings its descriptions, every other
        // terminal shows the TDV panel (until the TDV moves onto the shared model, docs\PLAN.md).
        // Called on tab change, on open and after a connect, so the window always follows the tab.
        _virtualKeyboardWindow.ShowKeyboardsFor(
            (_activeTab?.Session?.Emulator as RetroTerm.Core.Terminal.Input.Keyboards.IHasOnScreenKeyboards)?.OnScreenKeyboards);
        _virtualKeyboardWindow.UpdateConnectionLamps(
            _activeTab?.Session?.Status ?? ConnectionStatus.Disconnected);
    }

    /// <summary>
    /// The terminal modes that affect key encoding, for the virtual keyboard.
    ///
    /// Was a copy of the same emulator type-check chain that lived in TerminalCanvas. Both are now
    /// one call to the emulator, which is where the mode state actually is — and which is what
    /// finally lets DECCKM and DECKPAM reach the keyboard mapper.
    /// </summary>
    private RetroTerm.Core.Terminal.Input.TerminalModes GetCurrentTerminalModes()
    {
        return _activeTab?.Session?.Emulator?.GetActiveModes()
            ?? RetroTerm.Core.Terminal.Input.TerminalModes.None;
    }

    /// <summary>
    /// A press on the shared keyboard control (a 3270 keyboard) goes to the active tab's terminal
    /// through its key table; anything that could not be sent is said in the status bar.
    /// </summary>
    private void OnDescribedKeyPressed(RetroTerm.Core.Terminal.Input.Keyboards.KeyCap cap, string? keyName, string? text)
    {
        string family = _virtualKeyboardWindow?.CurrentDescribedKeyboard?.Family ?? string.Empty;
        string? problem = RetroTerm.Core.Terminal.Input.Keyboards.OnScreenKeyPress.Deliver(
            _activeTab?.Session?.Emulator, family, keyName, text);
        if (problem != null)
        {
            UpdateStatus(problem);
        }
    }

    private async void OnVirtualKeyboardInput(object? sender, string input)
    {
        if (_activeTab == null || !_activeTab.Session.IsConnected || string.IsNullOrEmpty(input))
            return;
        await _activeTab.Session.SendInputAsync(input);
    }

    /// <summary>
    /// Keeps the active terminal's national variant in sync when the user changes the virtual
    /// keyboard layout dropdown, so the display font and keyboard conversion follow the selection.
    /// </summary>
    private void OnVirtualKeyboardLayoutChanged(object? sender, string languageCode)
    {
        if (_activeTab == null) return;

        ApplyLanguageVariant(_activeTab, languageCode);

        // Persist so the choice survives tab switches (which re-sync the dropdown from this value).
        if (_activeTab.LastConnectionParameters != null)
            _activeTab.LastConnectionParameters.Language = languageCode;

        _activeTab.Control.InvalidateVisual();
    }

    /// <summary>
    /// Sets a tab's emulator ISO 646 national variant from a connection/keyboard language string.
    /// Accepts both display names ("Norwegian") and codes ("no").
    /// </summary>
    /// <remarks>
    /// The mapping itself lives in <see cref="TDVLanguageOptions"/>, next to the list of languages
    /// the dialog offers, because the two used to be written separately and disagreed: Finnish was
    /// offered and had no case here, so it silently produced US ASCII.
    /// </remarks>
    private void ApplyLanguageVariant(TabSession? tab, string? language)
    {
        if (tab?.Session?.Emulator is not TDVEmulatorBase tdv)
            return;
        tdv.CharacterSetVariant = (int)LanguageToVariant(language);
    }

    private static TDV2200ISO646Variant LanguageToVariant(string? language)
        => TDVLanguageOptions.ToVariant(language);

    // ───────────────────────────────────────────────────────────────────
    // Emulator Factory
    // ───────────────────────────────────────────────────────────────────

    private ITerminalEmulator? CreateEmulatorFromParameters(ConnectionFactory.ConnectionParameters parameters)
    {
        try
        {
            // The connection's terminal, with a 3278's larger screen when it has one.
            var emulator = EmulatorFactory.CreateForConnection(parameters);
            return emulator as ITerminalEmulator;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MainWindow] Failed to create emulator {parameters.EmulatorType}: {ex.Message}");
            ApplicationLogger.Log($"[MainWindow] Failed to create emulator {parameters.EmulatorType}: {ex.Message}");
            return null;
        }
    }

    // ───────────────────────────────────────────────────────────────────
    // Window Closing (with confirmation)
    // ───────────────────────────────────────────────────────────────────

    /// <remarks>
    /// <para><b>Why <c>e.Cancel = true</c> is the first statement, unconditionally</b></para>
    /// This handler is <c>async void</c>. Avalonia reads <c>e.Cancel</c> the moment the method
    /// call returns control to it - which for an <c>async void</c> method is at the first
    /// incomplete <c>await</c>, not when the method is logically done. The old version left
    /// <c>Cancel</c> at its default (false) through <c>await ShutdownMcpServerAsync()</c> and
    /// the gateway shutdown, so Avalonia went ahead and actually closed the window while this
    /// method was still awaiting. By the time execution reached <c>e.Cancel = true</c> and
    /// <c>ShowCloseConfirmationDialog</c> tried <c>ShowDialog(this)</c>, the owner was already
    /// closed. Reported live, 1 September 2026 — the app crashed on exit with "Cannot show a
    /// window with a closed owner" whenever a confirmation dialog needed to be shown.
    /// <para>
    /// <see cref="_isClosingConfirmed"/> lets the self-issued <c>Close()</c> at the bottom pass
    /// straight through on the second pass instead of re-running teardown and asking again.
    /// </para>
    /// </remarks>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_isClosingConfirmed)
        {
            base.OnClosing(e);
            return;
        }

        // HandleCloseRequestAsync sets e.Cancel before its first await, so Avalonia still reads
        // true the moment this method gives control back. The task is kept so a test can wait for
        // the whole close request to be handled (see CloseRequestHandledForTesting).
        var handling = HandleCloseRequestAsync(e);
        CloseRequestHandledForTesting = handling;
        await handling;
    }

    /// <summary>
    /// Completes when the most recent close request this window started handling is finished:
    /// the confirmation dialog (if one was needed) has been answered, and either the window
    /// stayed open (Cancel) or teardown ran and the final <c>Close()</c> was issued. Already
    /// complete when no close was ever requested.
    /// </summary>
    /// <remarks>
    /// Added 30 November 2026 so the closing tests wait on this instead of running the UI
    /// queue for a fixed time and then asserting that something did not happen.
    /// </remarks>
    internal Task CloseRequestHandledForTesting { get; private set; } = Task.CompletedTask;

    private async Task HandleCloseRequestAsync(WindowClosingEventArgs e)
    {
        e.Cancel = true;

        // Unsaved settings first (UI style guide section 4): Save, Don't save or Cancel. Cancel,
        // or a Save that failed, keeps the window open with the Settings tab showing.
        if (!await RequestCloseSettingsTabAsync()) return;

        // ASK FIRST, tear down afterwards (9 October 2026). This used to stop the MCP server and the
        // gateway listener BEFORE the question, so answering Cancel left a window that was still
        // open with no MCP and no gateway. It also made the count below wrong: stopping the
        // listener disconnects every gateway tab, so those tabs were no longer "active" by the time
        // they were counted and the dialog never mentioned them.
        int activeCount = 0;
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].IsConnected) activeCount++;
        }
        for (int i = 0; i < _popoutWindows.Count; i++)
        {
            if (_popoutWindows[i].TabSession.IsConnected) activeCount++;
        }

        if (activeCount > 0)
        {
            var confirmed = await ShowCloseConfirmationDialog(activeCount);
            if (!confirmed)
            {
                // e.Cancel is already true — the window stays open, and nothing was stopped.
                return;
            }
        }

        // The close is decided: write down which tools are docked, before teardown closes any
        // (only the real app asks for this; see KeepDockedToolsAcrossRestarts).
        if (_rememberDockedTools)
            Themes.ThemeManager.Instance.SetDockedTools(DockedToolList());

        // Stop the MCP server first so no new LLM calls arrive during teardown
        await ShutdownMcpServerAsync();

        // Close virtual keyboard window
        if (_virtualKeyboardWindow != null)
        {
            _virtualKeyboardWindow.InputReceived -= OnVirtualKeyboardInput;
            _virtualKeyboardWindow.DescribedKeyPressed -= OnDescribedKeyPressed;
            _virtualKeyboardWindow.AllowClose = true;
            _virtualKeyboardWindow.Close();
            _virtualKeyboardWindow = null;
        }

        // Stop gateway listener
        if (_gatewayListener != null)
        {
            _gatewayListener.EmulatorConnected -= OnGatewayStatusChanged;
            _gatewayListener.EmulatorDisconnected -= OnGatewayStatusChanged;
            _gatewayListener.TerminalListChanged -= OnGatewayStatusChanged;
            _gatewayListener.DiskWorkerConnected -= OnGatewayStatusChanged;
            _gatewayListener.DiskWorkerDisconnected -= OnGatewayStatusChanged;

            try { await _gatewayListener.StopAsync(); }
            catch { /* ignore */ }
            _gatewayListener.Dispose();
            _gatewayListener = null;
        }

        _isClosingConfirmed = true;
        await CleanUpAllTabsAndPopouts();
        Close();
    }

    private async Task CleanUpAllTabsAndPopouts()
    {
        // Close popout windows
        var popouts = _popoutWindows.ToArray();
        for (int i = 0; i < popouts.Length; i++)
        {
            await popouts[i].ForceCloseAsync();
        }
        _popoutWindows.Clear();

        // Disconnect and dispose all tabs (async to avoid deadlock)
        for (int i = 0; i < _tabs.Count; i++)
        {
            StopSessionLogging(_tabs[i]);
            EndRecordingForTab(_tabs[i]);
            if (_tabs[i].Session.IsConnected)
            {
                try { await _tabs[i].Session.DisconnectAsync(); }
                catch { /* ignore */ }
            }
            _tabs[i].Dispose();
        }
        _tabs.Clear();

        // Every film the closes above ended is finishing its MP4 in the background; wait for them,
        // with a time limit, so the report is written and no ffmpeg outlives the window
        // (MainWindow.Recording.cs, FilmFinishLimitOnExit, says why).
        await FinishClosedFilmsBeforeExitAsync();

        _tabHeaders.Clear();
        _tabStatusDots.Clear();
        _tabTitleTexts.Clear();
        _tabCloseButtons.Clear();
    }

    private async Task<bool> ShowCloseConfirmationDialog(int activeCount)
    {
        // Themed like every other dialog, through the shared dialog button classes.
        //
        // Until 27 September 2026 this window was a hand-built LIGHT dialog inside a dark app:
        // white background, hex-coded grey and red buttons with their brushes set on the Button
        // itself. Ronny's report: "colours very odd (gray and red) but worse, when I hover over
        // them with the mouse the button disappears." The hover was the Fluent Button theme doing
        // what FluentTheme.axaml says it does at the dialog-primary style: on :pointerover it
        // swaps the ContentPresenter's background for its own resource, which the hand-set brush
        // on the Button cannot reach - so the fill vanished under the pointer. The dialog-* classes
        // exist precisely to pin the fill through hover and press; this dialog just never used
        // them. Nothing here sets a colour by hand any more. Since 2 December 2026 the dialog-*
        // classes are folded into Primary, Secondary and Danger, the one button style set (UI style
        // guide section 15), which pin their fill the same way.
        var dialog = new Window
        {
            Title = "Close RetroTerm",
            Width = 420,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };
        dialog[!Window.BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        bool result = false;

        var border = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(24),
            Margin = new Thickness(16)
        };
        border[!Border.BackgroundProperty] = new DynamicResourceExtension("FluentSurfaceAltBrush");
        border[!Border.BorderBrushProperty] = new DynamicResourceExtension("FluentBorderLightBrush");

        var panel = new StackPanel { Spacing = 16 };
        var connectionWord = activeCount == 1 ? "connection" : "connections";
        var heading = new TextBlock
        {
            Text = $"Close all {activeCount} active {connectionWord}?",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        heading[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("FluentTextPrimaryBrush");
        panel.Children.Add(heading);
        var detail = new TextBlock
        {
            Text = "All active sessions will be disconnected.",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };
        detail[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("FluentTextSecondaryBrush");
        panel.Children.Add(detail);

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };

        var cancelButton = new Button
        {
            Name = "CloseConfirmationCancelButton",
            Content = "Cancel",
            Classes = { "Secondary" }
        };
        cancelButton.Click += (_, _) => { result = false; dialog.Close(); };

        var closeAllButton = new Button
        {
            Name = "CloseConfirmationCloseAllButton",
            Content = "Close All",
            Classes = { "Danger" }
        };
        closeAllButton.Click += (_, _) => { result = true; dialog.Close(); };

        buttonPanel.Children.Add(cancelButton);
        buttonPanel.Children.Add(closeAllButton);
        panel.Children.Add(buttonPanel);

        border.Child = panel;
        dialog.Content = border;
        await dialog.ShowDialog(this);
        return result;
    }
}
