//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using FrameThemeManager = RetroFrame.Avalonia.Themes.ThemeManager;

namespace RetroTerm.Desktop.Themes;

/// <summary>
/// Manages application themes. Builds ResourceDictionaries from ThemeDefinition
/// objects and swaps them at runtime via Application.Resources.MergedDictionaries.
/// Persists the selected theme ID to disk.
/// </summary>
public sealed class ThemeManager
{
    private static ThemeManager? s_instance;
    public static ThemeManager Instance => s_instance ??= new ThemeManager();

    private ResourceDictionary? _currentDictionary;

    /// <summary>
    /// The colours of the theme before the last change, or null before the first change. A window
    /// whose controls hold brushes read with <see cref="ThemeBrushes.Get"/> hands it to
    /// <see cref="ThemeBrushes.Recolour"/> in its <see cref="ThemeChanged"/> handler.
    /// </summary>
    public ResourceDictionary? PreviousColours { get; private set; }

    /// <summary>
    /// The colours of the theme in use.
    /// </summary>
    public ResourceDictionary? CurrentColours => _currentDictionary;
    private ThemeDefinition _currentTheme;
    private bool _frameStarted;

    // RetroFrame's saved theme choice ("mode;light theme;dark theme"), null when the preferences
    // file has none yet.
    private string? _themeChoice;

    /// <summary>
    /// Auto-close transfer progress window after completion.
    /// </summary>
    public bool AutoCloseTransferWindow { get; set; }

    // ── Kermit Settings ─────────────────────────────────────────────
    public int KermitParity { get; set; }
    public bool KermitForce8BitQuoting { get; set; }
    public int KermitDelay { get; set; }
    public int KermitTimeout { get; set; } = 8;
    public int KermitMaxRetries { get; set; } = 10;
    public int KermitFileCollision { get; set; } // 0=Rename, 1=Overwrite, 2=Skip
    public int KermitBlockCheckType { get; set; } = 1;
    public int KermitPacketSize { get; set; } = 80;
    public bool KermitAutoDetectReceive { get; set; }

    // ── MCP Settings ────────────────────────────────────────────────
    /// <summary>
    /// Start the localhost MCP server with the app. Takes effect on next start.
    /// </summary>
    public bool McpEnabled { get; set; } = true;

    /// <summary>
    /// MCP server port (localhost only). This setting is the ONLY source - nothing overrides it.
    /// </summary>
    public int McpPort { get; set; } = 5715;

    private bool _oneLineTabs;

    /// <summary>
    /// The tab strip's style (UI style guide section 1, Ronny 4 December 2026): false for the
    /// default two-line tabs (icon, name, and the connection state under it), true for one-line
    /// cards (icon and name only). Chosen under Tab style on the Appearance page; saved as
    /// tab-style.
    /// </summary>
    public bool OneLineTabs
    {
        get => _oneLineTabs;
        set
        {
            if (_oneLineTabs == value) return;
            _oneLineTabs = value;
            TabStyleChanged?.Invoke();
        }
    }

    /// <summary>
    /// Raised when <see cref="OneLineTabs"/> changes, so the main window's strip follows at once.
    /// </summary>
    public event Action? TabStyleChanged;

    private KeyboardReleaseKey _keyboardReleaseKey = KeyboardReleaseKey.RightCtrl;

    /// <summary>
    /// The key that, pressed and let go on its own, takes the keyboard back from a terminal that
    /// has captured it (UI style guide section 12). Right Ctrl unless the user picks another,
    /// for hosts that need Right Ctrl themselves.
    /// </summary>
    public KeyboardReleaseKey KeyboardReleaseKey
    {
        get => _keyboardReleaseKey;
        set
        {
            if (_keyboardReleaseKey == value) return;
            _keyboardReleaseKey = value;
            KeyboardReleaseKeyChanged?.Invoke();
        }
    }

    /// <summary>
    /// Raised when <see cref="KeyboardReleaseKey"/> changes, so the bottom row can say so.
    /// </summary>
    public event Action? KeyboardReleaseKeyChanged;

    /// <summary>
    /// The tool windows that were docked into the main window when RetroTerm last closed, as ui.tool
    /// names separated by commas (log,protocol-monitor). Empty when none were. The main window docks
    /// them again when it opens (Ronny, 2 December 2026).
    /// </summary>
    public string DockedTools { get; private set; } = string.Empty;

    /// <summary>
    /// Sets <see cref="DockedTools"/>, and writes the preferences file unless told not to.
    /// </summary>
    /// <param name="tools">
    /// The ui.tool names, separated by commas.
    /// </param>
    /// <param name="persist">
    /// False to change it in memory only.
    /// </param>
    public void SetDockedTools(string tools, bool persist = true)
    {
        DockedTools = tools ?? string.Empty;
        if (persist) SavePreferences();
    }

    // ── Recording ───────────────────────────────────────────────────
    /// <summary>
    /// The ffmpeg program RECORDSTOP makes an MP4 with, or empty to use the one on the system
    /// PATH. A path that does not exist means no MP4 (and RECORDSTOP says so); it is never
    /// replaced by the PATH's one. See RetroTerm.Core.Recording.FfmpegLocator.
    /// </summary>
    public string FfmpegPath { get; set; } = string.Empty;

    // ── Printing ────────────────────────────────────────────────────
    /// <summary>
    /// Gets the RetroTerm print folder (Preferences, Printing; Ronny, 1 December 2026), or empty
    /// for the standard one, Documents\RetroTerm\Printer. Every print whose connection names no
    /// folder of its own goes here. Set it with <see cref="SetPrintFolder"/>, which also hands it
    /// to Core (PrintJobFiles.GlobalFolder), the one place that decides the folder.
    /// </summary>
    public string PrintFolder { get; private set; } = string.Empty;

    /// <summary>
    /// Sets the RetroTerm print folder, hands it to Core, and saves it.
    /// </summary>
    /// <param name="folder">
    /// The folder; null, empty or blank for the standard one.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetPrintFolder(string? folder, bool persist = true)
    {
        PrintFolder = string.IsNullOrWhiteSpace(folder) ? string.Empty : folder.Trim();
        RetroTerm.Core.Terminal.Printing.PrintJobFiles.GlobalFolder = PrintFolder;
        if (persist) SavePreferences();
    }

    // ── Gateway Ethernet ────────────────────────────────────────────
    // An APPLICATION setting, not a per-connection one. The mapping describes how THIS
    // machine's network is shared with an emulated guest - which adapter, which segment -
    // and that is a property of the installation, not of any one saved host.

    /// <summary>
    /// Whether the gateway carries an emulated machine's Ethernet frames at all. Off by
    /// default: a guest's frames should not reach a real LAN because the gateway happened
    /// to be switched on for terminals.
    /// </summary>
    public bool EthernetEnabled { get; set; }

    /// <summary>Where those frames go. See <see cref="EthernetMappingMode"/>.</summary>
    public EthernetMappingMode EthernetMapping { get; set; } = EthernetMappingMode.None;

    /// <summary>
    /// The parameter for the chosen mapping, whose meaning depends on it: an adapter for
    /// <see cref="EthernetMappingMode.HostAdapter"/>, <c>host:port</c> for
    /// <see cref="EthernetMappingMode.JoinSegment"/>, a port for
    /// <see cref="EthernetMappingMode.HostSegment"/>, and <c>group:port</c> for
    /// <see cref="EthernetMappingMode.Multicast"/>. Empty means "the defaults for that mode".
    /// </summary>
    public string EthernetTarget { get; set; } = string.Empty;

    /// <summary>Which emulated segment number these frames belong to. A machine with two
    /// cards would use two segments.</summary>
    public int EthernetSegment { get; set; }

    /// <summary>Write every Ethernet frame the gateway carries to a pcapng file, from the
    /// moment the gateway starts. The status bar then shows pause/continue and stop/start.</summary>
    public bool EthernetCaptureEnabled { get; set; }

    // Where each window was left (UI style guide: every window opens with its last size, place and
    // monitor), by window name: "main", "log", "printed-files" and so on. Saved as
    // window-<name>=x;y;width;height;maximised. RetroFrame's WindowPlacement does the work.
    private readonly System.Collections.Generic.Dictionary<string, RetroFrame.Avalonia.Controls.WindowPlacement> _placements =
        new System.Collections.Generic.Dictionary<string, RetroFrame.Avalonia.Controls.WindowPlacement>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the remembered size and place of the window with this name, a new empty one when it
    /// was never saved. The same object comes back each time, so tracking it keeps it up to date.
    /// </summary>
    /// <param name="name">
    /// The window's name, without spaces, = or line breaks.
    /// </param>
    /// <returns>
    /// The placement kept under that name.
    /// </returns>
    public RetroFrame.Avalonia.Controls.WindowPlacement PlacementFor(string name)
    {
        if (!_placements.TryGetValue(name, out RetroFrame.Avalonia.Controls.WindowPlacement? placement))
        {
            placement = new RetroFrame.Avalonia.Controls.WindowPlacement();
            _placements[name] = placement;
        }

        return placement;
    }

    /// <summary>The capture file name. Each start adds a date and time before the extension,
    /// so a restart never overwrites an earlier capture. Empty = Documents\RetroTerm\ethernet.pcapng.</summary>
    public string EthernetCaptureFile { get; set; } = string.Empty;

    /// <summary>
    /// The backend spec built from the mapping and its target, in the same grammar RetroCore
    /// uses so a spec is portable between the two products.
    /// </summary>
    public string BuildEthernetSpec()
        => EthernetMappingSpec.Build(EthernetEnabled, EthernetMapping, EthernetTarget);

    public ThemeDefinition CurrentTheme => _currentTheme;

    // ── Default terminal colours ────────────────────────────────────
    // What a terminal looks like when its connection did not save colours of its own. Null means
    // "follow the window theme" (each theme carries a matching pair), which is the default.

    /// <summary>
    /// Default terminal foreground as hex, or null to follow the window theme.
    /// </summary>
    public string? DefaultTerminalForeground { get; private set; }

    /// <summary>
    /// Default terminal background as hex, or null to follow the window theme.
    /// </summary>
    public string? DefaultTerminalBackground { get; private set; }

    /// <summary>
    /// Whether terminals without their own colours draw the sixteen ANSI colours as brightnesses
    /// of one hue. Applies to the default pair and to the theme's pair alike.
    /// </summary>
    public bool DefaultTerminalSinglePhosphor { get; private set; }

    /// <summary>
    /// Raised when the default terminal colours changed, so open terminals that use them redraw.
    /// A window theme change raises <see cref="ThemeChanged"/> instead, and terminals follow both.
    /// </summary>
    public event Action? TerminalDefaultsChanged;

    /// <summary>
    /// Sets the default terminal colours and saves them.
    /// </summary>
    /// <param name="foreground">
    /// Foreground hex, or null together with <paramref name="background"/> to follow the window theme.
    /// </param>
    /// <param name="background">
    /// Background hex, or null together with <paramref name="foreground"/> to follow the window theme.
    /// </param>
    /// <param name="singlePhosphor">
    /// Whether to collapse the ANSI colours onto one hue.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetTerminalDefaults(string? foreground, string? background, bool singlePhosphor, bool persist = true)
    {
        bool valid = RetroTerm.Core.Configuration.TerminalColourMath.TryParseHex(foreground, out _)
                     && RetroTerm.Core.Configuration.TerminalColourMath.TryParseHex(background, out _);

        DefaultTerminalForeground = valid ? RetroTerm.Core.Configuration.TerminalColourMath.Normalise(foreground!) : null;
        DefaultTerminalBackground = valid ? RetroTerm.Core.Configuration.TerminalColourMath.Normalise(background!) : null;
        DefaultTerminalSinglePhosphor = singlePhosphor;

        if (persist) SavePreferences();
        TerminalDefaultsChanged?.Invoke();
    }

    /// <summary>
    /// The colours a terminal gets, given what its connection saved (null for nothing).
    /// </summary>
    /// <param name="connectionForeground">
    /// The connection's saved foreground, if any.
    /// </param>
    /// <param name="connectionBackground">
    /// The connection's saved background, if any.
    /// </param>
    /// <param name="connectionSinglePhosphor">
    /// The connection's single-phosphor flag.
    /// </param>
    /// <param name="emulatorType">
    /// The connection's terminal type, or null. A 3270 type gets black when the connection chose
    /// no colours (TerminalColourPresets.DefaultFor).
    /// </param>
    /// <param name="colourScheme">
    /// A 3270's colour scheme by name, or null (TerminalColourResolver.Resolve).
    /// </param>
    public ResolvedTerminalColours ResolveTerminalColours(
        string? connectionForeground = null, string? connectionBackground = null, bool connectionSinglePhosphor = false,
        string? emulatorType = null, string? colourScheme = null)
        => TerminalColourResolver.Resolve(
            connectionForeground, connectionBackground, connectionSinglePhosphor,
            DefaultTerminalForeground, DefaultTerminalBackground, DefaultTerminalSinglePhosphor,
            _currentTheme, emulatorType, colourScheme);

    public event Action? ThemeChanged;

    /// <summary>
    /// Whether the PF1 to PF12 keys of the on-screen KB 3270 Plus keyboard are drawn blue. False
    /// (the default) draws them grey, as on Ronny's photo of a real one. Chosen in Preferences,
    /// Appearance (Ronny, 28 November 2026).
    /// </summary>
    public bool Kb3270PlusPfKeysBlue { get; private set; }

    /// <summary>
    /// Raised when a keyboard colour changed, so an open on-screen keyboard redraws.
    /// </summary>
    public event Action? KeyboardColoursChanged;

    /// <summary>
    /// Sets the colour of the KB 3270 Plus PF1 to PF12 keys and saves it.
    /// </summary>
    /// <param name="blue">
    /// True for blue, false for grey as on the photo.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetKb3270PlusPfKeysBlue(bool blue, bool persist = true)
    {
        Kb3270PlusPfKeysBlue = blue;
        if (persist) SavePreferences();
        KeyboardColoursChanged?.Invoke();
    }

    /// <summary>
    /// How the on-screen IBM keyboards (3278 and KB 3270 Plus) colour their keys: Colour guide
    /// (the default, keys coloured by what they do) or IBM original (the real keyboards' colours,
    /// where <see cref="Kb3270PlusPfKeysBlue"/> still decides the KB 3270 Plus PF keys). Chosen in
    /// Preferences or on the keyboard window (Ronny, 1 December 2026).
    /// </summary>
    public RetroTerm.Core.Terminal.Input.Keyboards.IbmKeyboardColourStyle IbmKeyboardColourStyle { get; private set; }

    /// <summary>
    /// Sets how the on-screen IBM keyboards colour their keys, and saves it.
    /// </summary>
    /// <param name="style">
    /// The colour style.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetIbmKeyboardColourStyle(RetroTerm.Core.Terminal.Input.Keyboards.IbmKeyboardColourStyle style, bool persist = true)
    {
        IbmKeyboardColourStyle = style;
        if (persist) SavePreferences();
        KeyboardColoursChanged?.Invoke();
    }

    /// <summary>
    /// How the cursor of a new 3270 tab starts: blinking underline (the default), blinking block
    /// or steady underline as on the IBM 3278. Chosen in Preferences, Appearance (Ronny,
    /// 30 November 2026). Open tabs keep their cursor; Alt+B and Alt+Shift+B still switch it
    /// on a tab and are not saved.
    /// </summary>
    public RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor Ibm3270StartCursor { get; private set; }

    /// <summary>
    /// Sets how the cursor of a new 3270 tab starts, and saves it.
    /// </summary>
    /// <param name="start">
    /// The starting cursor.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetIbm3270StartCursor(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor start, bool persist = true)
    {
        Ibm3270StartCursor = start;
        if (persist) SavePreferences();
    }

    /// <summary>
    /// Which modifiers, held with a letter, pick an ISPF action-bar choice on a new 3270 tab:
    /// Alt+Shift (the default on Windows and Linux), Ctrl+Alt (Ctrl+Option, the default on a Mac)
    /// or Off. Chosen in Preferences, Appearance (Ronny, 1 December 2026; KEYBOARD.md section 8.1,
    /// clash 1). Open tabs keep the one they started with.
    /// </summary>
    public RetroTerm.Core.Terminal.Emulators.Ibm3270IspfMenuKey Ibm3270IspfMenuKey { get; private set; }
        = RetroTerm.Core.Terminal.Emulators.Ibm3270IspfMenuKeys.ForThisSystem();

    /// <summary>
    /// Sets the ISPF shortcut's modifiers for new 3270 tabs, and saves it.
    /// </summary>
    /// <param name="key">
    /// The modifiers, or Off.
    /// </param>
    /// <param name="persist">
    /// False in tests, so a test run never overwrites the user's real preferences.
    /// </param>
    public void SetIbm3270IspfMenuKey(RetroTerm.Core.Terminal.Emulators.Ibm3270IspfMenuKey key, bool persist = true)
    {
        Ibm3270IspfMenuKey = key;
        if (persist) SavePreferences();
    }

    private ThemeManager()
    {
        _currentTheme = BuiltInThemes.Dark;
    }

    /// <summary>
    /// Loads saved preferences from disk and applies the saved theme.
    /// Call once during App.OnFrameworkInitializationCompleted.
    /// </summary>
    public void Initialize()
    {
        LoadPreferences();

        var app = Application.Current;
        if (app == null) return;

        // RetroFrame keeps the choice (light, dark or Follow Windows, and one theme for each) and
        // draws the theme picker; RetroTerm follows whatever it applies. A preferences file from
        // before the switch has only "theme=<id>", which RetroFrame reads as that one theme.
        string saved = _themeChoice ?? _currentTheme.FrameId;
        StartFrame(app, saved);
    }

    /// <summary>
    /// RetroFrame's saved theme choice, "mode;light theme;dark theme", or null before the first
    /// choice is saved.
    /// </summary>
    public string? ThemeChoice => _themeChoice;

    // Hooks RetroTerm to RetroFrame's theme manager once, and puts its theme on screen.
    private void StartFrame(Application app, string saved)
    {
        if (_frameStarted)
            return;
        _frameStarted = true;
        FrameThemeManager.Instance.Applied += OnFrameApplied;
        FrameThemeManager.Instance.Initialize(app, saved, SaveThemeChoice);
    }

    // RetroTerm's id of the theme RetroFrame has in use, or the current one before RetroFrame runs.
    private string ThemeIdInUse()
    {
        if (_frameStarted)
        {
            ThemeDefinition? inUse = BuiltInThemes.FindByFrameId(FrameThemeManager.Instance.ActiveThemeId);
            if (inUse != null)
                return inUse.Id;
        }

        return _currentTheme.Id;
    }

    // RetroFrame's saver: keeps its choice and writes the preferences file.
    private void SaveThemeChoice(string choice)
    {
        _themeChoice = choice;
        SavePreferences();
    }

    // RetroFrame has put a theme on screen (a pick in the theme picker, Windows switching between
    // light and dark, or ApplyTheme below): RetroTerm's own colours follow it.
    private void OnFrameApplied(string frameId)
    {
        ThemeDefinition? theme = BuiltInThemes.FindByFrameId(frameId);
        if (theme == null)
            return;
        ApplyResources(theme);
    }

    /// <summary>
    /// Switches to the specified theme and persists the choice.
    /// </summary>
    /// <param name="theme">
    /// The theme to apply.
    /// </param>
    /// <param name="persist">
    /// True to write the choice to the preferences file, which is what the app wants.
    /// Pass false to re-colour without touching disk — the headless test app does this,
    /// because a test run must never overwrite the user's real preferences. Mirrors
    /// RetroCommanderUI.Themes.ThemeManager.Apply(themeId, persist).
    /// </param>
    public void ApplyTheme(ThemeDefinition theme, bool persist = true)
    {
        var app = Application.Current;
        if (app == null)
        {
            _currentTheme = theme;
            return;
        }

        // The choice goes through RetroFrame, which keeps it, tells the theme picker and calls
        // OnFrameApplied. A headless test app never ran Initialize, so RetroFrame is started here.
        // RetroFrame saves only when asked with persist, so a test that passes persist: false
        // never writes a preferences file; one that persists writes to PreferencesPathForTesting.
        // (Until 2 December 2026 the test start had no saver, so a persisted choice was dropped
        // without a word: SettingsTabTests.TheThemeListGoesThroughUiThemeSet.)
        if (!_frameStarted)
            StartFrame(app, theme.FrameId);

        FrameThemeManager.Instance.Apply(theme.FrameId, persist);
    }

    // Swaps RetroTerm's own colour dictionary for the theme's and tells every listener.
    private void ApplyResources(ThemeDefinition theme)
    {
        var app = Application.Current;
        if (app == null)
        {
            _currentTheme = theme;
            return;
        }

        // The window colours are RetroFrame's: read from the brushes it has just put in the
        // application's resources (BuiltInThemes.WithFrameColours). A missing one fails loudly.
        if (theme.FrameId.Length != 0)
            theme = BuiltInThemes.WithFrameColours(theme, key => FrameColour(app, key));

        _currentTheme = theme;

        // Remove previous theme dictionary
        if (_currentDictionary != null)
        {
            app.Resources.MergedDictionaries.Remove(_currentDictionary);
        }

        // Build new dictionary from theme definition
        PreviousColours = _currentDictionary;
        _currentDictionary = BuildDictionary(theme);
        app.Resources.MergedDictionaries.Add(_currentDictionary);

        // RetroFrame has already set the application's theme variant (the theme's own variant,
        // under Light or Dark), so Fluent's built-in controls match.
        ThemeChanged?.Invoke();
    }

    // One of RetroFrame's colours from the application's resources, for the theme in use.
    private static Color FrameColour(Application app, string key)
    {
        if (app.TryFindResource(key, app.ActualThemeVariant, out object? value) && value is ISolidColorBrush brush)
            return brush.Color;

        throw new InvalidOperationException("RetroFrame has not published the colour " + key);
    }

    /// <summary>
    /// Finds a theme by ID. Returns Dark if not found.
    /// </summary>
    public ThemeDefinition GetThemeById(string id)
    {
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            if (string.Equals(BuiltInThemes.All[i].Id, id, StringComparison.OrdinalIgnoreCase))
                return BuiltInThemes.All[i];
        }
        return BuiltInThemes.Dark;
    }

    private static ResourceDictionary BuildDictionary(ThemeDefinition t)
    {
        var dict = new ResourceDictionary();

        void Add(string key, Color color) => dict[key] = new SolidColorBrush(color);

        // Backgrounds
        Add("WindowBackgroundBrush", t.WindowBackground);
        Add("PanelBackgroundBrush", t.PanelBackground);
        Add("ControlBackgroundBrush", t.WindowBackground);
        Add("SectionBackgroundBrush", t.SectionBackground);
        Add("TextBoxBackgroundBrush", t.TextBoxBackground);
        Add("HoverBackgroundBrush", t.HoverBackground);
        Add("SelectedBackgroundBrush", t.SelectedBackground);

        // Borders
        Add("BorderBrush", t.Border);
        Add("FocusBorderBrush", t.FocusBorder);

        // Text
        Add("PrimaryTextBrush", t.PrimaryText);
        Add("SecondaryTextBrush", t.SecondaryText);
        Add("DisabledTextBrush", t.DisabledText);

        // Accent / Buttons
        Add("AccentBrush", t.Accent);
        Add("AccentHoverBrush", t.AccentHover);
        Add("OnAccentBrush", t.OnAccent);
        Add("OnErrorBrush", t.OnError);
        Add("OnSuccessBrush", t.OnSuccess);
        Add("SecondaryButtonBrush", t.SecondaryButton);
        Add("SecondaryButtonBorderBrush", t.SecondaryButtonBorder);
        Add("ErrorBrush", t.Error);
        Add("SuccessBrush", t.Success);
        Add("WarningBrush", t.Warning);

        // Section headers
        Add("SectionHeader1Brush", t.SectionHeader1);
        Add("SectionHeader2Brush", t.SectionHeader2);
        Add("SectionHeader3Brush", t.SectionHeader3);
        Add("SectionHeader4Brush", t.SectionHeader4);

        // Status indicators
        Add("TransferIndicatorBrush", t.TransferIndicator);
        Add("RecordIndicatorBrush", t.RecordIndicator);

        // Error panels
        Add("ErrorPanelBackgroundBrush", t.ErrorPanelBackground);
        Add("ErrorPanelBorderBrush", t.ErrorPanelBorder);
        Add("ErrorPanelTextBrush", t.ErrorPanelText);

        // Code/syntax
        Add("CodeKeywordBrush", t.CodeKeyword);
        Add("CodeStringBrush", t.CodeString);

        // The same colours published a second time under RetroCommander's key names, so this
        // app can include the suite's shared Styles\FluentTheme.axaml unchanged and get the
        // identical control vocabulary rather than a second set of styles that drifts. Only
        // nineteen of RetroTerm's twenty-nine map across; the code-syntax, section-header and
        // indicator colours have no counterpart there and stay RetroTerm's own.
        Add("FluentBackgroundPrimaryBrush", t.WindowBackground);
        Add("FluentBackgroundSecondaryBrush", t.SectionBackground);
        Add("FluentSurfaceAltBrush", t.PanelBackground);
        Add("FluentBorderLightBrush", t.Border);
        Add("FluentBorderDarkBrush", t.SecondaryButtonBorder);
        Add("FluentAccentBlueBrush", t.FocusBorder);
        Add("FluentTextPrimaryBrush", t.PrimaryText);
        Add("FluentTextSecondaryBrush", t.SecondaryText);
        Add("FluentSelectionHighlightBrush", t.SelectedBackground);
        Add("FluentHoverHighlightBrush", t.HoverBackground);
        Add("FluentSidebarBackgroundBrush", t.SectionBackground);
        Add("FluentSidebarSeparatorBrush", t.Border);
        Add("FluentWarningBackgroundBrush", t.SectionBackground);
        Add("FluentWarningBorderBrush", t.Warning);
        Add("FluentSuccessBackgroundBrush", t.SectionBackground);
        Add("FluentSuccessBorderBrush", t.Success);
        Add("FluentErrorBackgroundBrush", t.ErrorPanelBackground);
        Add("FluentErrorBorderBrush", t.ErrorPanelBorder);
        Add("FluentErrorTextBrush", t.ErrorPanelText);

        // The dock (Dock.Avalonia, a tool docked into the main window) in the theme's colours,
        // as RetroAdmin's panels (2 December 2026). Its own Fluent theme drew the title bar of the
        // active tool in the accent blue and its surfaces in its own greys. These keys are the
        // ones Dock.Avalonia.Themes.Fluent 12.1.0.9 reads; the application's resources are looked
        // up before the dock theme's, so these win.
        Add("DockThemeAccentBrush", t.Accent);
        Add("DockApplicationAccentBrushLow", t.SelectedBackground);
        Add("DockApplicationAccentBrushMed", t.SelectedBackground);
        Add("DockApplicationAccentBrushHigh", t.HoverBackground);
        Add("DockApplicationAccentBrushIndicator", t.Accent);
        Add("DockApplicationAccentForegroundBrush", t.PrimaryText);
        Add("DockThemeBackgroundBrush", t.WindowBackground);
        Add("DockThemeControlBackgroundBrush", t.PanelBackground);
        Add("DockThemeForegroundBrush", t.PrimaryText);
        Add("DockThemeBorderLowBrush", t.Border);
        Add("DockBorderSubtleBrush", t.Border);
        Add("DockBorderStrongBrush", t.SecondaryButtonBorder);
        Add("DockSeparatorBrush", t.Border);
        Add("DockSurfaceHeaderBrush", t.PanelBackground);
        Add("DockSurfaceHeaderActiveBrush", t.PanelBackground);
        Add("DockSurfacePanelBrush", t.PanelBackground);
        Add("DockSurfaceEditorBrush", t.WindowBackground);
        Add("DockSurfaceSidebarBrush", t.PanelBackground);
        Add("DockSurfaceWorkbenchBrush", t.WindowBackground);
        Add("DockToolChromeIconBrush", t.SecondaryText);
        Add("DockChromeButtonForegroundBrush", t.SecondaryText);
        Add("DockChromeButtonHoverBackgroundBrush", t.HoverBackground);
        Add("DockChromeButtonPressedBackgroundBrush", t.SelectedBackground);
        Add("DockChromeGripBrush", t.Border);
        Add("DockTabBackgroundBrush", t.PanelBackground);
        Add("DockTabActiveBackgroundBrush", t.PanelBackground);
        Add("DockTabActiveForegroundBrush", t.PrimaryText);
        Add("DockTabActiveIndicatorBrush", t.Accent);
        Add("DockTabForegroundBrush", t.SecondaryText);
        Add("DockTabSelectedForegroundBrush", t.PrimaryText);
        Add("DockTabHoverBackgroundBrush", t.HoverBackground);
        Add("DockTabCloseHoverBackgroundBrush", t.HoverBackground);
        Add("DockDocumentTabStripBackgroundBrush", t.WindowBackground);
        Add("DockDocumentContentBorderBrush", t.Border);

        return dict;
    }

    // ── Persistence ──────────────────────────────────────────────────

    /// <summary>
    /// A preferences file for a test to use instead of the user's real one, or null. Set by the
    /// headless tests that change a Preferences field, so they never write the real
    /// preferences.txt.
    /// </summary>
    internal static string? PreferencesPathForTesting { get; set; }

    private static string PreferencesPath
    {
        get
        {
            if (PreferencesPathForTesting != null) return PreferencesPathForTesting;
            return RetroTerm.Core.Storage.DataFolders.InSettings("preferences.txt");
        }
    }

    /// <summary>
    /// Persists all preferences to disk. Called automatically on theme change,
    /// but can also be called explicitly when other settings change.
    /// </summary>
    public void SavePreferences()
    {
        // Non-critical for the callers that save one value as it changes: a failed write is
        // ignored there. The Settings tab's Save uses TrySavePreferences instead, because it must
        // tell the user a Save failed (UI style guide section 4).
        TrySavePreferences(out _);
    }

    /// <summary>
    /// Writes the preferences file and says whether it worked.
    /// </summary>
    /// <param name="error">Why the write failed, in words for the user; null when it worked.</param>
    /// <returns>True when the file was written.</returns>
    public bool TrySavePreferences(out string? error)
    {
        error = null;
        try
        {
            string dir = Path.GetDirectoryName(PreferencesPath)!;
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Simple key=value format
            using var writer = new StreamWriter(PreferencesPath);
            // The theme in use as RetroFrame says: it saves its choice BEFORE it tells RetroTerm
            // the new theme, so _currentTheme is still the old one at that moment.
            writer.WriteLine($"theme={ThemeIdInUse()}");
            if (_themeChoice != null)
                writer.WriteLine($"theme-choice={_themeChoice}");
            writer.WriteLine($"autoclose-transfer={AutoCloseTransferWindow}");
            writer.WriteLine($"kermit-parity={KermitParity}");
            writer.WriteLine($"kermit-force8bit={KermitForce8BitQuoting}");
            writer.WriteLine($"kermit-delay={KermitDelay}");
            writer.WriteLine($"kermit-timeout={KermitTimeout}");
            writer.WriteLine($"kermit-retries={KermitMaxRetries}");
            writer.WriteLine($"kermit-collision={KermitFileCollision}");
            writer.WriteLine($"kermit-blockcheck={KermitBlockCheckType}");
            writer.WriteLine($"kermit-packetsize={KermitPacketSize}");
            writer.WriteLine($"kermit-autodetect={KermitAutoDetectReceive}");
            writer.WriteLine($"mcp-enabled={McpEnabled}");
            writer.WriteLine($"mcp-port={McpPort}");
            writer.WriteLine($"keyboard-release={KeyboardReleaseKey}");
            writer.WriteLine($"tab-style={(OneLineTabs ? "one-line" : "two-lines")}");
            writer.WriteLine($"docked-tools={DockedTools}");
            writer.WriteLine($"ffmpeg-path={FfmpegPath}");
            writer.WriteLine($"print-folder={PrintFolder}");
            writer.WriteLine($"eth-enabled={EthernetEnabled}");
            writer.WriteLine($"eth-mapping={(int)EthernetMapping}");
            writer.WriteLine($"eth-target={EthernetTarget}");
            writer.WriteLine($"eth-segment={EthernetSegment}");
            writer.WriteLine($"eth-capture={EthernetCaptureEnabled}");
            writer.WriteLine($"eth-capture-file={EthernetCaptureFile}");
            if (DefaultTerminalForeground != null && DefaultTerminalBackground != null)
            {
                writer.WriteLine($"terminal-fg={DefaultTerminalForeground}");
                writer.WriteLine($"terminal-bg={DefaultTerminalBackground}");
            }
            writer.WriteLine($"terminal-mono={DefaultTerminalSinglePhosphor}");
            writer.WriteLine($"kb3270plus-pf-blue={Kb3270PlusPfKeysBlue}");
            writer.WriteLine($"ibm-keyboard-colours={IbmKeyboardColourStyle}");
            writer.WriteLine($"ibm3270-start-cursor={Ibm3270StartCursor}");
            writer.WriteLine($"ibm3270-ispf-menu-key={Ibm3270IspfMenuKey}");
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            string[] names = new string[_placements.Count];
            _placements.Keys.CopyTo(names, 0);
            for (int i = 0; i < names.Length; i++)
            {
                RetroFrame.Avalonia.Controls.WindowPlacement p = _placements[names[i]];
                if (!p.X.HasValue || !p.Y.HasValue || p.Width <= 0 || p.Height <= 0)
                    continue;   // never placed, nothing to remember
                writer.WriteLine(string.Format(inv, "window-{0}={1};{2};{3};{4};{5}",
                    names[i], p.X.Value, p.Y.Value, p.Width, p.Height, p.Maximized));
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "The settings could not be written to " + PreferencesPath + ": " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Reads the preferences file again, so a test can check that a value it saved comes back.
    /// </summary>
    internal void LoadPreferencesForTesting() => LoadPreferences();

    // One window-<name>=x;y;width;height;maximised line. A line that does not read as five
    // numbers and a yes/no is skipped, and the window opens centred as if never saved.
    private void ReadPlacement(string name, string value)
    {
        string[] parts = value.Split(';');
        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        if (name.Length == 0 || parts.Length != 5
            || !int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, inv, out int x)
            || !int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, inv, out int y)
            || !double.TryParse(parts[2], System.Globalization.NumberStyles.Float, inv, out double width)
            || !double.TryParse(parts[3], System.Globalization.NumberStyles.Float, inv, out double height)
            || !bool.TryParse(parts[4], out bool maximized)
            || width <= 0 || height <= 0)
            return;

        RetroFrame.Avalonia.Controls.WindowPlacement placement = PlacementFor(name);
        placement.X = x;
        placement.Y = y;
        placement.Width = width;
        placement.Height = height;
        placement.Maximized = maximized;
    }

    private void LoadPreferences()
    {
        try
        {
            if (!File.Exists(PreferencesPath)) return;

            string[] lines = File.ReadAllLines(PreferencesPath);
            string? storedTerminalForeground = null;
            string? storedTerminalBackground = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int eq = line.IndexOf('=');
                if (eq < 0) continue;

                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();

                if (key.StartsWith("window-", StringComparison.Ordinal))
                    ReadPlacement(key.Substring(7), value);
                else if (key == "theme")
                    _currentTheme = GetThemeById(value);
                else if (key == "theme-choice")
                    _themeChoice = value;
                else if (key == "autoclose-transfer")
                    AutoCloseTransferWindow = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "kermit-parity" && int.TryParse(value, out var kp))
                    KermitParity = kp;
                else if (key == "kermit-force8bit")
                    KermitForce8BitQuoting = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "kermit-delay" && int.TryParse(value, out var kd))
                    KermitDelay = kd;
                else if (key == "kermit-timeout" && int.TryParse(value, out var kt))
                    KermitTimeout = kt;
                else if (key == "kermit-retries" && int.TryParse(value, out var kr))
                    KermitMaxRetries = kr;
                else if (key == "kermit-collision" && int.TryParse(value, out var kc))
                    KermitFileCollision = kc;
                else if (key == "kermit-blockcheck" && int.TryParse(value, out var kb))
                    KermitBlockCheckType = kb;
                else if (key == "kermit-packetsize" && int.TryParse(value, out var kps))
                    KermitPacketSize = kps;
                else if (key == "kermit-autodetect")
                    KermitAutoDetectReceive = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "mcp-enabled")
                    McpEnabled = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "mcp-port" && int.TryParse(value, out var mp) && mp > 0 && mp <= 65535)
                    McpPort = mp;
                else if (key == "keyboard-release" && Enum.TryParse<KeyboardReleaseKey>(value, out var krk) && Enum.IsDefined(krk))
                    KeyboardReleaseKey = krk;
                else if (key == "tab-style")
                    OneLineTabs = string.Equals(value, "one-line", StringComparison.OrdinalIgnoreCase);
                else if (key == "docked-tools")
                    DockedTools = value;
                else if (key == "ffmpeg-path")
                    FfmpegPath = value;
                else if (key == "print-folder")
                    // Empty means the standard folder; Core is told either way.
                    SetPrintFolder(value, persist: false);
                else if (key == "eth-enabled")
                    EthernetEnabled = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "eth-mapping" && int.TryParse(value, out var em) &&
                         Enum.IsDefined(typeof(EthernetMappingMode), em))
                    EthernetMapping = (EthernetMappingMode)em;
                else if (key == "eth-target")
                    EthernetTarget = value;
                else if (key == "eth-segment" && int.TryParse(value, out var es) && es >= 0 && es <= 255)
                    EthernetSegment = es;
                else if (key == "eth-capture")
                    EthernetCaptureEnabled = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "eth-capture-file")
                    EthernetCaptureFile = value;
                else if (key == "terminal-fg" && RetroTerm.Core.Configuration.TerminalColourMath.TryParseHex(value, out _))
                    storedTerminalForeground = RetroTerm.Core.Configuration.TerminalColourMath.Normalise(value);
                else if (key == "terminal-bg" && RetroTerm.Core.Configuration.TerminalColourMath.TryParseHex(value, out _))
                    storedTerminalBackground = RetroTerm.Core.Configuration.TerminalColourMath.Normalise(value);
                else if (key == "terminal-mono")
                    DefaultTerminalSinglePhosphor = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "kb3270plus-pf-blue")
                    Kb3270PlusPfKeysBlue = string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
                else if (key == "ibm-keyboard-colours"
                    && Enum.TryParse(value, ignoreCase: true, out RetroTerm.Core.Terminal.Input.Keyboards.IbmKeyboardColourStyle keyboardColours)
                    && Enum.IsDefined(keyboardColours))
                    // A word this version does not know leaves the default, Colour guide.
                    IbmKeyboardColourStyle = keyboardColours;
                else if (key == "ibm3270-start-cursor"
                    && Enum.TryParse(value, ignoreCase: true, out RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor startCursor)
                    && Enum.IsDefined(startCursor))
                    // A word this version does not know leaves the default, blinking underline.
                    Ibm3270StartCursor = startCursor;
                else if (key == "ibm3270-ispf-menu-key"
                    && Enum.TryParse(value, ignoreCase: true, out RetroTerm.Core.Terminal.Emulators.Ibm3270IspfMenuKey ispfMenuKey)
                    && Enum.IsDefined(ispfMenuKey))
                    // A word this version does not know leaves this system's default.
                    Ibm3270IspfMenuKey = ispfMenuKey;
            }

            // Only a complete pair counts, so a half-written file cannot give a terminal one colour
            // from the file and the other from the theme.
            if (storedTerminalForeground != null && storedTerminalBackground != null)
            {
                DefaultTerminalForeground = storedTerminalForeground;
                DefaultTerminalBackground = storedTerminalBackground;
            }
        }
        catch
        {
            // Non-critical — use defaults
        }
    }
}
