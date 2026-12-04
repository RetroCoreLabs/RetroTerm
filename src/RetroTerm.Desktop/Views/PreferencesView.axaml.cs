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
using Avalonia.Interactivity;
using Avalonia.Media;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Core.Protocols.WebSocket.Gateway.Ethernet;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The Settings tab of the main window (UI style guide section 4). It used to be a Preferences
/// window that wrote each change the moment it was made; since 2 December 2026 nothing on it
/// applies until Save, and Cancel throws the changes away. The theme is the one exception the
/// guide names: it applies at once and saves itself, through the ui.theme.set command, so the
/// list here, the MCP server and a script all change it the same way.
/// </summary>
public partial class PreferencesView : UserControl
{
    private bool _initializing = true;

    /// <summary>True once something on the tab has changed since it opened or was last saved.</summary>
    private bool _dirty;

    /// <summary>
    /// The unsaved-changes flag. Every change goes through here so the tab strip can show
    /// "Unsaved changes" on the Settings tab the moment it becomes true, and drop it on Save or
    /// Cancel (UnsavedChangesChanged).
    /// </summary>
    private bool Dirty
    {
        get => _dirty;
        set
        {
            if (_dirty == value)
            {
                return;
            }

            _dirty = value;
            UnsavedChangesChanged?.Invoke();
        }
    }

    /// <summary>
    /// Raised when <see cref="HasUnsavedChanges"/> changes, on the UI thread.
    /// </summary>
    public event Action? UnsavedChangesChanged;

    /// <summary>
    /// Marks the tab as changed, as editing any field does, for tests.
    /// </summary>
    internal void MarkChangedForTesting() => Dirty = true;

    // The terminal colour default as chosen on this tab and not yet saved. Null colours mean
    // "follow the window theme", as in ThemeManager.
    private string? _pendingTerminalForeground;
    private string? _pendingTerminalBackground;
    private bool _pendingTerminalMono;

    /// <summary>
    /// Runs ui.theme.set with a theme's display name, set by MainWindow. The theme list goes
    /// through the command so that the list, scripts and the MCP server share one way of changing
    /// the theme (UI style guide section 13). Left null, choosing a theme says so in the red strip.
    /// </summary>
    public Func<string, Task<CommandResult>>? ThemeCommand { get; set; }

    /// <summary>
    /// Runs ui.theme.mode with "light", "dark" or "windows", set by MainWindow: the picker's three
    /// mode buttons go through it, for the same reason as <see cref="ThemeCommand"/>. Left null,
    /// a mode button says so in the red strip.
    /// </summary>
    public Func<string, Task<CommandResult>>? ModeCommand { get; set; }

    /// <summary>
    /// Runs ui.icons.coloured, set by MainWindow: the Coloured icons box goes through it, for the
    /// same reason as <see cref="ThemeCommand"/>. Left null, a click on the box says so in the red strip.
    /// </summary>
    public Func<bool, Task<CommandResult>>? IconsCommand { get; set; }

    /// <summary>
    /// Runs ui.tabs.style, set by MainWindow: the shared Tab style choice goes through it, for the
    /// same reason as <see cref="ThemeCommand"/>. Left null, a click says so in the red strip.
    /// </summary>
    public Func<string, Task<CommandResult>>? TabStyleCommand { get; set; }

    /// <summary>
    /// Runs a ui.settings.* command by name; the Save and Cancel buttons go through it. Set by
    /// MainWindow.
    /// </summary>
    public Func<string, Task<CommandResult>>? SettingsCommand { get; set; }

    /// <summary>
    /// What the red strip says, or null when it is hidden. ui.settings.save reports it.
    /// </summary>
    public string? SaveError { get; private set; }

    /// <summary>
    /// Raised when the tab is done: true after a successful Save, false after Cancel. MainWindow
    /// closes the tab on it.
    /// </summary>
    public event Action<bool>? Finished;

    /// <summary>True when the tab holds changes that Save has not written yet.</summary>
    public bool HasUnsavedChanges => _dirty;

    /// <summary>The window this tab is in, for the file pickers and the dialogs it opens.</summary>
    private Window? OwnerWindow => TopLevel.GetTopLevel(this) as Window;

    /// <summary>Notes that something changed, unless the tab is still filling itself in.</summary>
    private void MarkDirty()
    {
        if (_initializing) return;
        Dirty = true;
    }

    /// <summary>
    /// How this window reaches the running gateway, set once by MainWindow. A provider rather
    /// than a constructor argument because Preferences is opened from several places and none
    /// of them should have to know the gateway exists.
    /// </summary>
    public static Func<GatewayListener?>? GatewayListenerProvider { get; set; }

    /// <summary>The gateway's own persisted settings (enabled, port), owned by MainWindow.</summary>
    public static Func<GatewaySettings?>? GatewaySettingsProvider { get; set; }

    /// <summary>
    /// The real network cards, in the order the adapter list shows them. The list shows each
    /// card's description; the saved value is its system name (see PopulateAdapters).
    /// </summary>
    private readonly List<PcapEthernetBackend.AdapterInfo> _adapters = new();

    /// <summary>The text each text mapping had last, so switching modes never carries one
    /// mode's value into another's box - an adapter's \\Device\\NPF_{GUID} showing up as a
    /// "host:port" was exactly that.</summary>
    private readonly Dictionary<EthernetMappingMode, string> _targetByMode = new();

    /// <summary>What a text mapping's box holds when it has never been set.</summary>
    private static string DefaultTarget(EthernetMappingMode mode) => mode switch
    {
        EthernetMappingMode.JoinSegment => "127.0.0.1:3094",
        EthernetMappingMode.HostSegment => "3094",
        EthernetMappingMode.Multicast => "239.3.9.4:3094",
        _ => string.Empty
    };

    /// <summary>True when <paramref name="text"/> can be a value for <paramref name="mode"/>.
    /// An adapter system name never is a valid address, port or group.</summary>
    private static bool FitsMode(EthernetMappingMode mode, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (text.Contains('\\') || text.Contains('{')) return false;
        return mode switch
        {
            EthernetMappingMode.HostSegment => int.TryParse(text, out int p) && p > 0 && p < 65536,
            EthernetMappingMode.JoinSegment or EthernetMappingMode.Multicast => text.Contains(':'),
            _ => true
        };
    }

    private EthernetMappingMode _shownMode = EthernetMappingMode.None;

    /// <summary>
    /// The network choices on the Emulators tab, in the order shown, with the radio button for
    /// each, the hint shown beneath, and the two lines of the picture's right-hand box. The words
    /// were redone 1 December 2026 so a normal user can follow them; the mapping saved for each
    /// (eth-mapping in preferences.txt) and the spec built from it are the same as before, so a
    /// spec stays portable between RetroTerm and RetroCore.
    /// </summary>
    private static readonly (EthernetMappingMode Mode, string Radio, string Hint, string Title, string Detail)[] EthernetModes =
    {
        (EthernetMappingMode.None, "NetNoneRadio",
            "The machine runs with no network.",
            "Nothing", "cable unplugged"),
        (EthernetMappingMode.HostAdapter, "NetLanRadio",
            "Pick your PC's network card. On Windows this needs Npcap and RetroTerm run as administrator; if it does not work, use a private network instead.",
            "Your real network", "router, other PCs, internet"),
        (EthernetMappingMode.JoinSegment, "NetJoinRadio",
            "The address of the emulator that started the network, as host:port. 127.0.0.1:3094 reaches an nd100x running in WSL on this PC; the button fills in RetroServer's COSMOS hub.",
            "Other emulators", "private network, joined"),
        (EthernetMappingMode.HostSegment, "NetStartRadio",
            "The port other emulators join on, for example 3094. Any number of machines can join. They choose \"Join a private network\" and give this PC's address and this port.",
            "Other emulators", "private network, started here"),
        (EthernetMappingMode.Multicast, "NetSharedRadio",
            "group:port, for example 239.3.9.4:3094. Every emulator on your LAN with the same group:port is on this network.",
            "Other emulators", "private network on this LAN")
    };

    /// <summary>The choice ticked last, as an index into <see cref="EthernetModes"/>. Kept here
    /// rather than read back from the buttons, because while the group swaps the tick two
    /// buttons are briefly ticked at once.</summary>
    private int _chosenEthernet;

    /// <summary>The choice ticked now, as an index into <see cref="EthernetModes"/>.</summary>
    private int SelectedEthernetChoice() => _chosenEthernet;

    // The About section: the build stamp, as the Welcome page shows it (MainWindow.WelcomeText).
    // SettingsTab shows it as the last section, one fact a line. It holds what the About window
    // said until 3 December 2026, when Help, About became this section (UI style guide section 4).
    private void FillAbout()
    {
        SettingsPage.About = "RetroTerm" + Environment.NewLine
            + "A modern terminal emulator with vintage soul" + Environment.NewLine
            + "Supports: VT100, VT220, TDV1200, TDV2215, TDV2200, ANSI" + Environment.NewLine
            + "Protocols: Telnet, SSH, ND-100 Gateway" + Environment.NewLine
            + Environment.NewLine
            + "Version " + BuildInfo.Version + Environment.NewLine
            + "Commit " + RetroTerm.Core.BuildIdentity.Commit
            + (RetroTerm.Core.BuildIdentity.IsDirty ? " (uncommitted changes)" : string.Empty) + Environment.NewLine
            + "Build: " + BuildInfo.BuildDateTimeString + Environment.NewLine
            + BuildInfo.Copyright;
    }

    public PreferencesView()
    {
        InitializeComponent();
        AddStorageSection();
        var tm0 = ThemeManager.Instance;
        _pendingTerminalForeground = tm0.DefaultTerminalForeground;
        _pendingTerminalBackground = tm0.DefaultTerminalBackground;
        _pendingTerminalMono = tm0.DefaultTerminalSinglePhosphor;
        WireThemePicker();
        // Save and Cancel are SettingsTab's buttons; they run the same commands as before.
        SettingsPage.SaveCommand = new Helpers.ActionCommand(() => RunSettingsCommand("ui.settings.save"));
        SettingsPage.CancelCommand = new Helpers.ActionCommand(() => RunSettingsCommand("ui.settings.cancel"));
        // The strip's Dismiss button empties ErrorMessage; SaveError follows it.
        SettingsPage.PropertyChanged += (_, e) =>
        {
            if (e.Property == SettingsTab.ErrorMessageProperty && string.IsNullOrEmpty(SettingsPage.ErrorMessage))
                SaveError = null;
        };
        FillAbout();
        LoadCurrentSettings();
        LoadTerminalColours();
        LoadKb3270PlusPfColour();
        LoadIbmKeyboardColours();
        LoadIbm3270StartCursor();
        LoadIbm3270IspfMenuKey();
        LoadPrintSettings();
        SetCosmosHubTip();
        _initializing = false;
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // The theme can change from the bottom row, a script or the MCP server while this tab is
        // open; the list follows so it never shows a theme that is not the one in use.
        ThemeManager.Instance.ThemeChanged += OnThemeChangedElsewhere;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeManager.Instance.ThemeChanged -= OnThemeChangedElsewhere;
        base.OnDetachedFromVisualTree(e);
    }

    // The picker follows the theme by itself; the terminal colour sample follows it here, when
    // the default follows the window theme.
    private void OnThemeChangedElsewhere()
    {
        RefreshTerminalSwatch();
    }

    // ── Save and Cancel ─────────────────────────────────────────────

    /// <summary>
    /// The Save and Cancel buttons run ui.settings.save and ui.settings.cancel, the same commands
    /// scripts and the MCP server use, so the buttons cannot do something the commands do not.
    /// </summary>
    private async void RunSettingsCommand(string name)
    {
        if (SettingsCommand == null)
        {
            ShowSaveError("This tab is not connected to the " + name + " command.");
            return;
        }

        CommandResult result = await SettingsCommand(name);
        if (!result.Success)
            ShowSaveError(result.Error);
    }

    /// <summary>
    /// Throws the changes away and closes the tab. Nothing was written while they were made, so
    /// there is nothing to undo.
    /// </summary>
    public void Cancel()
    {
        Dirty = false;
        Finished?.Invoke(false);
    }

    /// <summary>
    /// Writes every setting on the tab and puts the ones that act on running things into effect
    /// (the gateway, the Ethernet mapping and its capture). On a failure the tab stays open with
    /// the changes kept and the red strip says what failed (UI style guide section 4).
    /// </summary>
    /// <returns>True when everything was written.</returns>
    public bool Save()
    {
        var tm = ThemeManager.Instance;
        ShowSaveError(null);

        // 1. Every value into ThemeManager, without writing the file yet.
        tm.AutoCloseTransferWindow = this.FindControl<CheckBox>("AutoCloseCheck")?.IsChecked == true;
        CollectKermitSettings(tm);
        CollectMcpSettings(tm);
        var releaseCombo = this.FindControl<ComboBox>("ReleaseKeyCombo");
        if (releaseCombo != null && releaseCombo.SelectedIndex >= 0)
            tm.KeyboardReleaseKey = ReleaseKeys[releaseCombo.SelectedIndex];
        tm.FfmpegPath = this.FindControl<TextBox>("FfmpegPathBox")?.Text?.Trim() ?? string.Empty;
        tm.SetPrintFolder(this.FindControl<TextBox>("PrintFolderBox")?.Text, persist: false);
        tm.SetTerminalDefaults(_pendingTerminalForeground, _pendingTerminalBackground, _pendingTerminalMono, persist: false);
        var ibmColours = this.FindControl<ComboBox>("IbmKeyboardColoursCombo");
        if (ibmColours != null && ibmColours.SelectedIndex >= 0)
            tm.SetIbmKeyboardColourStyle((RetroTerm.Core.Terminal.Input.Keyboards.IbmKeyboardColourStyle)ibmColours.SelectedIndex, persist: false);
        var pfColour = this.FindControl<ComboBox>("Kb3270PlusPfColourCombo");
        if (pfColour != null && pfColour.SelectedIndex >= 0)
            tm.SetKb3270PlusPfKeysBlue(pfColour.SelectedIndex == 1, persist: false);
        var startCursor = this.FindControl<ComboBox>("Ibm3270StartCursorCombo");
        if (startCursor != null && startCursor.SelectedIndex >= 0)
            tm.SetIbm3270StartCursor((RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor)startCursor.SelectedIndex, persist: false);
        var ispf = this.FindControl<ComboBox>("Ibm3270IspfMenuKeyCombo");
        if (ispf != null && ispf.SelectedIndex >= 0)
            tm.SetIbm3270IspfMenuKey((RetroTerm.Core.Terminal.Emulators.Ibm3270IspfMenuKey)ispf.SelectedIndex, persist: false);
        // Only when a network control was touched: an adapter that is configured but unplugged
        // shows no selection, and collecting it untouched would wipe the saved adapter.
        if (_ethernetTouched) CollectEthernetSettings(tm);
        tm.EthernetCaptureEnabled = this.FindControl<CheckBox>("EthernetCaptureCheck")?.IsChecked == true;
        tm.EthernetCaptureFile = this.FindControl<TextBox>("EthernetCaptureFileBox")?.Text?.Trim() ?? string.Empty;

        // 2. The gateway's own settings file, then the preferences file. Two files, so a failure
        // of the second can leave the first written; the strip says which one failed.
        var settings = GatewaySettingsProvider?.Invoke();
        bool gatewayEnabled = this.FindControl<CheckBox>("GatewayEnabledCheck")?.IsChecked == true;
        int gatewayPort = (int)(this.FindControl<NumericUpDown>("GatewayPortUpDown")?.Value ?? 8765);
        bool gatewayChanged = false;
        // Only when the gateway's own controls were touched, so a Save of something else never
        // rewrites the gateway's file.
        if (settings != null && _gatewayTouched)
        {
            gatewayChanged = gatewayEnabled != settings.Enabled || gatewayPort != settings.Port;
            settings.Enabled = gatewayEnabled;
            settings.Port = gatewayPort;
            try
            {
                settings.Save();
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or NotSupportedException)
            {
                ShowSaveError("The gateway settings could not be written: " + ex.Message);
                return false;
            }
        }

        if (!tm.TrySavePreferences(out string? error))
        {
            ShowSaveError(error);
            return false;
        }

        // 3. Put into effect what acts on running things. Applied at once rather than at the next
        // start: changing where the guest's wire goes should not need the gateway restarted.
        var listener = GatewayListenerProvider?.Invoke();
        listener?.ConfigureEthernet(tm.BuildEthernetSpec(), tm.EthernetSegment);
        Helpers.EthernetCaptureSetting.Apply(listener, tm);
        if (listener != null && gatewayChanged)
        {
            _ = RestartGatewayAsync(listener, gatewayEnabled, gatewayPort);
        }

        UpdateMcpInfoText();
        Dirty = false;
        _ethernetTouched = false;
        _gatewayTouched = false;
        Finished?.Invoke(true);
        return true;
    }

    /// <summary>Shows a failure in the red strip at the top of the tab, or hides the strip.</summary>
    private void ShowSaveError(string? message)
    {
        SaveError = message;
        SettingsPage.ErrorMessage = message;
    }

    /// <summary>
    /// A part of the page by its name, also one RetroFrame's SettingsTab builds in code (SettingsSave,
    /// SettingsCancel, SettingsError, SettingsAbout, SettingsSections, ModeLight, and Theme_ followed by a theme id). For tests.
    /// </summary>
    /// <typeparam name="T">
    /// The control's type.
    /// </typeparam>
    /// <param name="name">
    /// Its name.
    /// </param>
    /// <returns>
    /// The control, or null when there is none of that name and type.
    /// </returns>
    internal T? PartForTesting<T>(string name) where T : Control => FindPart<T>(this, name);

    // Depth first through the logical tree, which holds the parts before the page is on screen.
    private static T? FindPart<T>(global::Avalonia.LogicalTree.ILogical parent, string name) where T : Control
    {
        var children = parent.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is T control && control.Name == name) return control;
            T? deeper = FindPart<T>(children[i], name);
            if (deeper != null) return deeper;
        }

        return null;
    }

    private const string FollowThemeItem = "Follow the window theme";
    private const string CustomItem = "Custom...";
    private string? _lastColourItem;

    private static string[] BuildColourItems()
    {
        var items = new List<string> { FollowThemeItem };
        foreach (var preset in TerminalColourPresets.All) items.Add(preset.Name);
        items.Add(CustomItem);
        return items.ToArray();
    }

    /// <summary>
    /// Shows the saved default (or "follow the window theme"), without writing anything back.
    /// </summary>
    private void LoadTerminalColours()
    {
        var combo = this.FindControl<ComboBox>("TerminalColourCombo");
        var mono = this.FindControl<CheckBox>("TerminalMonoCheck");
        if (combo == null) return;

        var tm = ThemeManager.Instance;
        var wasInitializing = _initializing;
        _initializing = true;
        try
        {
            combo.ItemsSource = BuildColourItems();
            string selected;
            // The colours chosen on this tab, which are the saved ones until something changes.
            if (_pendingTerminalForeground == null || _pendingTerminalBackground == null)
                selected = FollowThemeItem;
            else
                selected = TerminalColourPresets.FindByColours(_pendingTerminalForeground, _pendingTerminalBackground)?.Name
                           ?? CustomItem;
            combo.SelectedItem = selected;
            _lastColourItem = selected;
            if (mono != null) mono.IsChecked = _pendingTerminalMono;
        }
        finally
        {
            _initializing = wasInitializing;
        }

        RefreshTerminalSwatch();
    }

    private async void OnTerminalColourChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var combo = this.FindControl<ComboBox>("TerminalColourCombo");
        if (combo?.SelectedItem is not string item) return;

        // Held on the tab until Save (UI style guide section 4); the sample shows it at once.
        if (item == FollowThemeItem)
        {
            _pendingTerminalForeground = null;
            _pendingTerminalBackground = null;
            _lastColourItem = item;
            MarkDirty();
        }
        else if (item == CustomItem)
        {
            var previous = _lastColourItem;
            var now = ResolvePendingTerminalColours();
            var owner = OwnerWindow;
            var result = owner == null ? null : await TerminalColourPickerDialog.ShowAsync(owner, now.Foreground, now.Background);
            if (result == null)
            {
                _initializing = true;
                try { combo.SelectedItem = previous ?? FollowThemeItem; }
                finally { _initializing = false; }
            }
            else
            {
                _pendingTerminalForeground = result.Foreground;
                _pendingTerminalBackground = result.Background;
                MarkDirty();
                LoadTerminalColours();   // a preset saved in the picker is in the list now
                return;
            }
        }
        else
        {
            var presets = TerminalColourPresets.All;
            for (int i = 0; i < presets.Count; i++)
            {
                if (presets[i].Name != item) continue;
                _pendingTerminalForeground = presets[i].Foreground;
                _pendingTerminalBackground = presets[i].Background;
                _lastColourItem = item;
                MarkDirty();
                break;
            }
        }

        RefreshTerminalSwatch();
    }

    /// <summary>
    /// Opens the colour scheme editor; when it closes, the colour list here is filled again so a
    /// scheme made or deleted there shows at once.
    /// </summary>
    private async void OnColourSchemesClick(object? sender, RoutedEventArgs e)
    {
        var owner = OwnerWindow;
        if (owner == null) return;
        await ColourSchemeEditorWindow.ShowAsync(owner);
        LoadTerminalColours();
    }

    /// <summary>
    /// Opens the 3270 key map editor. A connection picks its map in Manage Connections.
    /// </summary>
    private async void OnKeyMapsClick(object? sender, RoutedEventArgs e)
    {
        var owner = OwnerWindow;
        if (owner == null) return;
        await Ibm3270KeyMapEditorWindow.ShowAsync(owner);
    }

    /// <summary>
    /// Shows the saved IBM keyboard colour style (Ronny, 1 December 2026), without writing anything
    /// back. The combo's index is the IbmKeyboardColourStyle value.
    /// </summary>
    // The IBM keyboard colour style (Ronny, 1 December 2026); index = IbmKeyboardColourStyle.
    private void LoadIbmKeyboardColours()
    {
        var combo = this.FindControl<ComboBox>("IbmKeyboardColoursCombo");
        if (combo == null) return;
        _loadingIbmKeyboardColours = true;
        combo.SelectedIndex = (int)ThemeManager.Instance.IbmKeyboardColourStyle;
        _loadingIbmKeyboardColours = false;
    }

    private bool _loadingIbmKeyboardColours;

    private void OnIbmKeyboardColoursChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loadingIbmKeyboardColours) return;
        var combo = this.FindControl<ComboBox>("IbmKeyboardColoursCombo");
        if (combo == null || combo.SelectedIndex < 0) return;
        MarkDirty();   // written on Save
    }

    /// <summary>
    /// Shows the saved colour of the KB 3270 Plus PF1 to PF12 keys, without writing anything back.
    /// </summary>
    private void LoadKb3270PlusPfColour()
    {
        var combo = this.FindControl<ComboBox>("Kb3270PlusPfColourCombo");
        if (combo == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        combo.SelectedIndex = ThemeManager.Instance.Kb3270PlusPfKeysBlue ? 1 : 0;
        _initializing = wasInitializing;
    }

    private void OnKb3270PlusPfColourChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var combo = this.FindControl<ComboBox>("Kb3270PlusPfColourCombo");
        if (combo == null || combo.SelectedIndex < 0) return;
        MarkDirty();   // written on Save
    }

    /// <summary>
    /// Shows the saved starting cursor of a new 3270 tab, without writing anything back. The
    /// item order is the order of Ibm3270StartCursor.
    /// </summary>
    private void LoadIbm3270StartCursor()
    {
        var combo = this.FindControl<ComboBox>("Ibm3270StartCursorCombo");
        if (combo == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        combo.SelectedIndex = (int)ThemeManager.Instance.Ibm3270StartCursor;
        _initializing = wasInitializing;
    }

    // Saved on Save. It reaches the next 3270 tab made (MainWindow.CreateTab); open tabs keep
    // their cursor, as the label under the box says.
    private void OnIbm3270StartCursorChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var combo = this.FindControl<ComboBox>("Ibm3270StartCursorCombo");
        if (combo == null || combo.SelectedIndex < 0) return;
        MarkDirty();
    }

    /// <summary>
    /// Shows the saved ISPF shortcut modifiers, without writing anything back. The item order is
    /// the order of Ibm3270IspfMenuKey.
    /// </summary>
    private void LoadIbm3270IspfMenuKey()
    {
        var combo = this.FindControl<ComboBox>("Ibm3270IspfMenuKeyCombo");
        if (combo == null) return;
        var wasInitializing = _initializing;
        _initializing = true;
        combo.SelectedIndex = (int)ThemeManager.Instance.Ibm3270IspfMenuKey;
        _initializing = wasInitializing;
    }

    // Saved on Save. It reaches the next 3270 tab made (MainWindow.CreateTab).
    private void OnIbm3270IspfMenuKeyChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        var combo = this.FindControl<ComboBox>("Ibm3270IspfMenuKeyCombo");
        if (combo == null || combo.SelectedIndex < 0) return;
        MarkDirty();
    }

    private void OnTerminalMonoChanged(object? sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _pendingTerminalMono = this.FindControl<CheckBox>("TerminalMonoCheck")?.IsChecked == true;
        MarkDirty();
        RefreshTerminalSwatch();
    }

    /// <summary>
    /// Updates the sample and the low-contrast warning from what the default resolves to now.
    /// </summary>
    private void RefreshTerminalSwatch()
    {
        var swatch = this.FindControl<Border>("TerminalColourSwatch");
        var sample = this.FindControl<TextBlock>("TerminalColourSample");
        var warning = this.FindControl<TextBlock>("TerminalColourWarning");

        var resolved = ResolvePendingTerminalColours();
        if (swatch != null && sample != null &&
            TerminalColourMath.TryParseHex(resolved.Foreground, out var f) &&
            TerminalColourMath.TryParseHex(resolved.Background, out var b))
        {
            swatch.Background = new SolidColorBrush(Color.FromRgb(b.R, b.G, b.B));
            sample.Foreground = new SolidColorBrush(Color.FromRgb(f.R, f.G, f.B));
            sample.FontFamily = new FontFamily(RetroTerm.Desktop.Rendering.SystemFontRenderer.DefaultFontFamily);
        }

        if (warning != null)
        {
            var text = TerminalColourMath.ContrastWarning(resolved.Foreground, resolved.Background);
            warning.Text = text == null ? "" : "\u26A0 " + text;
            warning.IsVisible = text != null;
        }
    }

    private void LoadCurrentSettings()
    {
        var autoClose = this.FindControl<CheckBox>("AutoCloseCheck");
        if (autoClose != null)
            autoClose.IsChecked = ThemeManager.Instance.AutoCloseTransferWindow;

        // Kermit settings
        var tm = ThemeManager.Instance;
        var parityCombo = this.FindControl<ComboBox>("KermitParityCombo");
        if (parityCombo != null) parityCombo.SelectedIndex = tm.KermitParity;

        var force8bit = this.FindControl<CheckBox>("KermitForce8BitCheck");
        if (force8bit != null) force8bit.IsChecked = tm.KermitForce8BitQuoting;

        var delayUpDown = this.FindControl<NumericUpDown>("KermitDelayUpDown");
        if (delayUpDown != null) delayUpDown.Value = tm.KermitDelay;

        var timeoutUpDown = this.FindControl<NumericUpDown>("KermitTimeoutUpDown");
        if (timeoutUpDown != null) timeoutUpDown.Value = tm.KermitTimeout;

        LoadGatewaySettings();

        var retriesUpDown = this.FindControl<NumericUpDown>("KermitRetriesUpDown");
        if (retriesUpDown != null) retriesUpDown.Value = tm.KermitMaxRetries;

        var collisionCombo = this.FindControl<ComboBox>("KermitFileCollisionCombo");
        if (collisionCombo != null) collisionCombo.SelectedIndex = tm.KermitFileCollision;

        var blockCheckCombo = this.FindControl<ComboBox>("KermitBlockCheckCombo");
        if (blockCheckCombo != null) blockCheckCombo.SelectedIndex = Math.Max(0, tm.KermitBlockCheckType - 1);

        var packetSizeUpDown = this.FindControl<NumericUpDown>("KermitPacketSizeUpDown");
        if (packetSizeUpDown != null) packetSizeUpDown.Value = tm.KermitPacketSize;

        var autoDetect = this.FindControl<CheckBox>("KermitAutoDetectCheck");
        if (autoDetect != null) autoDetect.IsChecked = tm.KermitAutoDetectReceive;

        // MCP settings
        var mcpEnabled = this.FindControl<CheckBox>("McpEnabledCheck");
        if (mcpEnabled != null) mcpEnabled.IsChecked = tm.McpEnabled;

        var mcpPort = this.FindControl<NumericUpDown>("McpPortUpDown");
        if (mcpPort != null) mcpPort.Value = tm.McpPort;

        LoadReleaseKey();

        UpdateMcpInfoText();

        LoadRecordingSettings();
    }

    // SettingsTab's theme picker runs the app's commands instead of changing the theme itself
    // (UI style guide section 13): a theme through ui.theme.set, a mode through ui.theme.mode.
    // The theme and the mode apply at once and save themselves, outside Save and Cancel
    // (section 4). The Coloured icons box runs ui.icons.coloured the same way.
    /// <summary>
    /// The title of a section as the Settings list shows it, found in any case.
    /// </summary>
    /// <param name="section">
    /// A section title, in any case.
    /// </param>
    /// <returns>
    /// The title, or null when there is no such section.
    /// </returns>
    internal string? FindSectionTitle(string section)
    {
        if (string.Equals(section, SettingsTab.AppearanceTitle, StringComparison.OrdinalIgnoreCase)) return SettingsTab.AppearanceTitle;
        if (string.Equals(section, SettingsTab.AboutTitle, StringComparison.OrdinalIgnoreCase)) return SettingsTab.AboutTitle;
        var own = SettingsPage.Sections;
        for (int i = 0; i < own.Count; i++)
        {
            if (string.Equals(section, own[i].Title, StringComparison.OrdinalIgnoreCase)) return own[i].Title;
        }

        return null;
    }

    /// <summary>
    /// Every section title in list order, joined with commas, for a message.
    /// </summary>
    /// <returns>
    /// "Appearance, Kermit, ..., About".
    /// </returns>
    internal string SectionTitles()
    {
        var text = new System.Text.StringBuilder(SettingsTab.AppearanceTitle);
        var own = SettingsPage.Sections;
        for (int i = 0; i < own.Count; i++) text.Append(", ").Append(own[i].Title);
        return text.Append(", ").Append(SettingsTab.AboutTitle).ToString();
    }

    private void WireThemePicker()
    {
        SettingsPage.ThemeChoices.PickTheme = OnThemePicked;
        // The shared Tab style's picture choices run ui.tabs.style, so a click and MCP do the same.
        SettingsPage.TabLookChoices.PickTabLook = OnTabLookPicked;
        SettingsPage.ThemeChoices.PickMode = OnModePicked;
        SettingsPage.ColouredIconsBox.PickColouredIcons = OnColouredIconsPicked;
    }

    private async void OnColouredIconsPicked(bool coloured)
    {
        if (IconsCommand == null)
        {
            ShowSaveError("The icons cannot be changed here: this tab is not connected to the ui.icons.coloured command.");
            return;
        }

        CommandResult result = await IconsCommand(coloured);
        if (!result.Success)
            ShowSaveError(result.Error);
    }

    private async void OnTabLookPicked(RetroFrame.Avalonia.Controls.TabLook look)
    {
        if (TabStyleCommand == null)
        {
            ShowSaveError("The tab style cannot be changed here: this tab is not connected to the ui.tabs.style command.");
            return;
        }

        CommandResult result = await TabStyleCommand(look == RetroFrame.Avalonia.Controls.TabLook.Card ? "card" : "twolines");
        if (!result.Success)
            ShowSaveError(result.Error);
    }

    private async void OnThemePicked(string frameThemeId)
    {
        ThemeDefinition? theme = BuiltInThemes.FindByFrameId(frameThemeId);
        if (theme == null)
        {
            ShowSaveError("RetroTerm has no theme " + frameThemeId + ".");
            return;
        }

        if (ThemeCommand == null)
        {
            ShowSaveError("The theme cannot be changed here: this tab is not connected to the ui.theme.set command.");
            return;
        }

        CommandResult result = await ThemeCommand(theme.DisplayName);
        if (!result.Success)
        {
            ShowSaveError(result.Error);
            return;
        }

        // When the default follows the window theme, the sample follows it too.
        RefreshTerminalSwatch();
    }

    private async void OnModePicked(RetroFrame.Avalonia.Themes.ThemeMode mode)
    {
        if (ModeCommand == null)
        {
            ShowSaveError("The theme mode cannot be changed here: this tab is not connected to the ui.theme.mode command.");
            return;
        }

        CommandResult result = await ModeCommand(UiThemeModeName(mode));
        if (!result.Success)
            ShowSaveError(result.Error);
    }

    /// <summary>
    /// The ui.theme.mode word for a RetroFrame theme mode.
    /// </summary>
    /// <param name="mode">
    /// The mode.
    /// </param>
    /// <returns>
    /// "light", "dark" or "windows".
    /// </returns>
    internal static string UiThemeModeName(RetroFrame.Avalonia.Themes.ThemeMode mode) => mode switch
    {
        RetroFrame.Avalonia.Themes.ThemeMode.Light => "light",
        RetroFrame.Avalonia.Themes.ThemeMode.Dark => "dark",
        _ => "windows",
    };

    /// <summary>
    /// What the terminal default chosen on this tab looks like now: the unsaved choice, or the
    /// window theme's pair when it follows the theme.
    /// </summary>
    private ResolvedTerminalColours ResolvePendingTerminalColours()
        => TerminalColourResolver.Resolve(
            null, null, false,
            _pendingTerminalForeground, _pendingTerminalBackground, _pendingTerminalMono,
            ThemeManager.Instance.CurrentTheme);

    private void OnAutoCloseChanged(object? sender, RoutedEventArgs e) => MarkDirty();

    private void OnKermitSettingChanged(object? sender, SelectionChangedEventArgs e) => MarkDirty();

    private void OnKermitCheckChanged(object? sender, RoutedEventArgs e) => MarkDirty();

    private void OnKermitNumericChanged(object? sender, NumericUpDownValueChangedEventArgs e) => MarkDirty();

    /// <summary>Copies the Kermit boxes into ThemeManager; Save writes the file.</summary>
    private void CollectKermitSettings(ThemeManager tm)
    {
        var parityCombo = this.FindControl<ComboBox>("KermitParityCombo");
        if (parityCombo != null) tm.KermitParity = parityCombo.SelectedIndex;

        var force8bit = this.FindControl<CheckBox>("KermitForce8BitCheck");
        if (force8bit != null) tm.KermitForce8BitQuoting = force8bit.IsChecked == true;

        var delayUpDown = this.FindControl<NumericUpDown>("KermitDelayUpDown");
        if (delayUpDown != null) tm.KermitDelay = (int)(delayUpDown.Value ?? 0);

        var timeoutUpDown = this.FindControl<NumericUpDown>("KermitTimeoutUpDown");
        if (timeoutUpDown != null) tm.KermitTimeout = (int)(timeoutUpDown.Value ?? 8);

        var retriesUpDown = this.FindControl<NumericUpDown>("KermitRetriesUpDown");
        if (retriesUpDown != null) tm.KermitMaxRetries = (int)(retriesUpDown.Value ?? 10);

        var collisionCombo = this.FindControl<ComboBox>("KermitFileCollisionCombo");
        if (collisionCombo != null) tm.KermitFileCollision = collisionCombo.SelectedIndex;

        var blockCheckCombo = this.FindControl<ComboBox>("KermitBlockCheckCombo");
        if (blockCheckCombo != null) tm.KermitBlockCheckType = blockCheckCombo.SelectedIndex + 1;

        var packetSizeUpDown = this.FindControl<NumericUpDown>("KermitPacketSizeUpDown");
        if (packetSizeUpDown != null) tm.KermitPacketSize = (int)(packetSizeUpDown.Value ?? 80);

        var autoDetect = this.FindControl<CheckBox>("KermitAutoDetectCheck");
        if (autoDetect != null) tm.KermitAutoDetectReceive = autoDetect.IsChecked == true;
    }

    // ── MCP ─────────────────────────────────────────────────────────

    // The release key choices, in the order the list shows them.
    private static readonly KeyboardReleaseKey[] ReleaseKeys =
    {
        KeyboardReleaseKey.RightCtrl, KeyboardReleaseKey.ScrollLock, KeyboardReleaseKey.Pause, KeyboardReleaseKey.None,
    };

    private void LoadReleaseKey()
    {
        var combo = this.FindControl<ComboBox>("ReleaseKeyCombo");
        if (combo == null) return;
        var names = new string[ReleaseKeys.Length];
        int selected = 0;
        for (int i = 0; i < ReleaseKeys.Length; i++)
        {
            names[i] = ReleaseKeys[i] == KeyboardReleaseKey.None ? "None (click outside the terminal)" : MainWindow.NameOf(ReleaseKeys[i]);
            if (ReleaseKeys[i] == ThemeManager.Instance.KeyboardReleaseKey) selected = i;
        }

        combo.ItemsSource = names;
        combo.SelectedIndex = selected;
    }

    private void OnReleaseKeyChanged(object? sender, SelectionChangedEventArgs e) => MarkDirty();

    private void OnMcpSettingChanged(object? sender, RoutedEventArgs e) => MarkDirty();

    private void OnMcpPortChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        MarkDirty();
        UpdateMcpInfoText();
    }

    /// <summary>Copies the MCP boxes into ThemeManager; Save writes the file.</summary>
    private void CollectMcpSettings(ThemeManager tm)
    {
        var mcpEnabled = this.FindControl<CheckBox>("McpEnabledCheck");
        if (mcpEnabled != null) tm.McpEnabled = mcpEnabled.IsChecked == true;

        var mcpPort = this.FindControl<NumericUpDown>("McpPortUpDown");
        if (mcpPort != null) tm.McpPort = (int)(mcpPort.Value ?? 5715);
    }

    /// <summary>
    /// Keeps the connect-command hint in step with the chosen port.
    /// </summary>
    private void UpdateMcpInfoText()
    {
        var info = this.FindControl<TextBlock>("McpInfoText");
        if (info == null) return;

        // The port in the box, saved or not, so the hint matches what Save will write.
        int port = (int)(this.FindControl<NumericUpDown>("McpPortUpDown")?.Value ?? ThemeManager.Instance.McpPort);
        info.Text =
            "The MCP server listens on localhost only. Changes take effect the next time " +
            "RetroTerm starts. " +
            $"Connect Claude Code with: claude mcp add --transport http --scope user retroterm http://127.0.0.1:{port}/mcp " +
            "— see docs\\MCP-AND-SCRIPTING.md.";
    }

    // ── Recording ───────────────────────────────────────────────────

    /// <summary>
    /// Puts the saved ffmpeg path in its box and starts watching the box.
    /// </summary>
    /// <remarks>
    /// The box is watched through <see cref="TextBox.TextProperty"/>, not TextChanged: TextChanged
    /// does not fire on a programmatic Text set (CLAUDE.md, Avalonia), and Browse sets it that way.
    /// </remarks>
    private void LoadRecordingSettings()
    {
        var box = this.FindControl<TextBox>("FfmpegPathBox");
        if (box == null) return;
        box.Text = ThemeManager.Instance.FfmpegPath;
        box.PropertyChanged += (s, e) =>
        {
            // Saved on Save, trimmed; an empty box means the PATH's ffmpeg.
            if (e.Property == TextBox.TextProperty) MarkDirty();
        };
    }

    private async void OnFfmpegBrowseClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage == null) return;
        var files = await storage.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "ffmpeg program",
            AllowMultiple = false
        });
        if (files.Count == 0) return;
        string? path = files[0].Path.LocalPath;
        if (path == null) return;

        var box = this.FindControl<TextBox>("FfmpegPathBox");
        if (box != null) box.Text = path;
    }

    // ── Printing ────────────────────────────────────────────────────

    /// <summary>
    /// Puts the print folder in its box, with the standard folder as the placeholder, and starts
    /// watching the box.
    /// </summary>
    /// <remarks>
    /// Watched through <see cref="TextBox.TextProperty"/>, not TextChanged, which does not fire on
    /// the programmatic Text set Browse makes (CLAUDE.md, Avalonia).
    /// </remarks>
    private void LoadPrintSettings()
    {
        var box = this.FindControl<TextBox>("PrintFolderBox");
        if (box == null) return;
        box.PlaceholderText = "empty: " + RetroTerm.Core.Terminal.Printing.PrintJobFiles.StandardFolder;
        box.Text = ThemeManager.Instance.PrintFolder;
        box.PropertyChanged += (s, e) =>
        {
            // Saved on Save.
            if (e.Property == TextBox.TextProperty) MarkDirty();
        };
    }

    private async void OnPrintFolderBrowseClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage == null) return;
        var folders = await storage.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
        {
            Title = "Print folder",
            AllowMultiple = false
        });
        if (folders.Count == 0) return;
        string? path = folders[0].Path.LocalPath;
        if (string.IsNullOrEmpty(path)) return;

        var box = this.FindControl<TextBox>("PrintFolderBox");
        if (box != null) box.Text = path;
    }

    // ── Gateway ─────────────────────────────────────────────────────

    private void LoadGatewaySettings()
    {
        var settings = GatewaySettingsProvider?.Invoke();

        var enabled = this.FindControl<CheckBox>("GatewayEnabledCheck");
        if (enabled != null) enabled.IsChecked = settings?.Enabled == true;

        var port = this.FindControl<NumericUpDown>("GatewayPortUpDown");
        if (port != null) port.Value = settings?.Port ?? 8765;

        var tm = ThemeManager.Instance;

        // Only a text mapping's own value goes in the text box; an adapter's lives in the list.
        if (tm.EthernetMapping != EthernetMappingMode.HostAdapter &&
            FitsMode(tm.EthernetMapping, tm.EthernetTarget))
        {
            _targetByMode[tm.EthernetMapping] = tm.EthernetTarget;
        }

        PopulateAdapters(tm.EthernetTarget);

        var captureCheck = this.FindControl<CheckBox>("EthernetCaptureCheck");
        if (captureCheck != null) captureCheck.IsChecked = tm.EthernetCaptureEnabled;
        var captureFile = this.FindControl<TextBox>("EthernetCaptureFileBox");
        if (captureFile != null)
        {
            captureFile.Text = tm.EthernetCaptureFile;
            captureFile.PlaceholderText = Helpers.EthernetCaptureSetting.BaseFile(tm);
        }

        // "No network" is shown both for the mapping None and for a mapping that is saved but
        // switched off (eth-enabled=False): either way the cable goes nowhere. The saved values
        // are not touched until the user picks a choice.
        int selected = 0;
        if (tm.EthernetEnabled)
        {
            for (int i = 0; i < EthernetModes.Length; i++)
            {
                if (EthernetModes[i].Mode == tm.EthernetMapping) selected = i;
            }
        }

        _chosenEthernet = selected;
        var radio = this.FindControl<RadioButton>(EthernetModes[selected].Radio);
        if (radio != null) radio.IsChecked = true;
        UpdateEthernetControls(selected);
    }

    /// <summary>
    /// Fill the adapter list from the machine's real adapters. The DESCRIPTION is shown and the
    /// system NAME is stored: on Windows the name is a GUID, which nobody can type and nobody
    /// should have to, while a description can change when a driver is updated.
    /// </summary>
    private void PopulateAdapters(string storedName)
    {
        var combo = this.FindControl<ComboBox>("EthernetAdapterCombo");
        if (combo == null) return;

        _adapters.Clear();
        var found = PcapEthernetBackend.ListInterfaces();
        for (int i = 0; i < found.Count; i++)
        {
            _adapters.Add(found[i]);
        }

        if (_adapters.Count == 0)
        {
            // Say why the list is empty instead of showing an empty dropdown.
            combo.ItemsSource = new[] { "No capture driver found - install npcap" };
            combo.SelectedIndex = 0;
            combo.IsEnabled = false;
            return;
        }

        var descriptions = new string[_adapters.Count];
        int selected = -1;
        for (int i = 0; i < _adapters.Count; i++)
        {
            descriptions[i] = _adapters[i].Description;
            if (string.Equals(_adapters[i].Name, storedName, StringComparison.OrdinalIgnoreCase))
            {
                selected = i;
            }
        }

        combo.IsEnabled = true;
        combo.ItemsSource = descriptions;

        // An adapter that is configured but not present now - a USB dongle unplugged, say -
        // must not silently become "the first one in the list".
        combo.SelectedIndex = selected >= 0 ? selected : (storedName.Length == 0 ? 0 : -1);
    }

    /// <summary>Show the control the chosen mapping actually needs, and name it correctly. The
    /// same slot is an adapter for one mapping, a host:port for another and a bare port for a
    /// third, so a single label like "target" would be wrong in most of them.</summary>
    private void UpdateEthernetControls(int index)
    {
        UpdateEthernetHint(index);
        UpdateNetworkPicture(index);

        var label = this.FindControl<TextBlock>("EthernetTargetLabel");
        var adapterCombo = this.FindControl<ComboBox>("EthernetAdapterCombo");
        var targetBox = this.FindControl<TextBox>("EthernetTargetBox");
        if (label == null || adapterCombo == null || targetBox == null) return;

        EthernetMappingMode mode = index >= 0 && index < EthernetModes.Length
            ? EthernetModes[index].Mode
            : EthernetMappingMode.None;

        bool isAdapter = mode == EthernetMappingMode.HostAdapter;
        bool needsParameter = mode != EthernetMappingMode.None;

        // Keep what the previous text mode had, then show this mode's own value.
        if (_shownMode != EthernetMappingMode.None && _shownMode != EthernetMappingMode.HostAdapter)
        {
            _targetByMode[_shownMode] = targetBox.Text?.Trim() ?? string.Empty;
        }
        if (needsParameter && !isAdapter)
        {
            string text = _targetByMode.TryGetValue(mode, out var saved) && FitsMode(mode, saved)
                ? saved
                : DefaultTarget(mode);
            targetBox.Text = text;
            targetBox.PlaceholderText = DefaultTarget(mode);
        }
        _shownMode = mode;

        label.IsVisible = needsParameter;
        adapterCombo.IsVisible = needsParameter && isAdapter;
        targetBox.IsVisible = needsParameter && !isAdapter;

        label.Text = mode switch
        {
            EthernetMappingMode.HostAdapter => "Adapter:",
            EthernetMappingMode.JoinSegment => "Address:",
            EthernetMappingMode.HostSegment => "Listen port:",
            EthernetMappingMode.Multicast => "Group:",
            _ => string.Empty
        };

        // The COSMOS hub shortcut only means something for "Join".
        var hubButton = this.FindControl<Button>("EthernetCosmosHubButton");
        if (hubButton != null) hubButton.IsVisible = mode == EthernetMappingMode.JoinSegment;
    }

    /// <summary>The hover tip on the COSMOS hub button. Built here, not in the axaml, so the
    /// address it names comes from the one constant that holds it.</summary>
    private void SetCosmosHubTip()
    {
        var hubButton = this.FindControl<Button>("EthernetCosmosHubButton");
        if (hubButton == null) return;
        ToolTip.SetTip(hubButton,
            "Fills in " + EthernetBackendFactory.CosmosHubOnThisPc + ": the COSMOS network hub that " +
            "RetroServer runs on this PC (off by default; switch it on in RetroServer). Every ND " +
            "machine joined to it can reach every other one, and RetroServer's own COSMOS node.");
    }

    /// <summary>Put RetroServer's COSMOS hub address in the Join box and save it, the same as
    /// typing it and leaving the box.</summary>
    private void OnEthernetCosmosHubClick(object? sender, RoutedEventArgs e)
    {
        var targetBox = this.FindControl<TextBox>("EthernetTargetBox");
        if (targetBox == null) return;
        targetBox.Text = EthernetBackendFactory.CosmosHubOnThisPc;
        _targetByMode[EthernetMappingMode.JoinSegment] = EthernetBackendFactory.CosmosHubOnThisPc;
        MarkEthernetTouched();
    }

    private void UpdateEthernetHint(int index)
    {
        var hint = this.FindControl<TextBlock>("EthernetHintText");
        if (hint != null && index >= 0 && index < EthernetModes.Length)
        {
            hint.Text = EthernetModes[index].Hint;
        }
    }

    /// <summary>The picture under the choices: the right-hand box says where the cable goes,
    /// and with no network the cable has a gap and the box is drawn in the faint colour.</summary>
    private void UpdateNetworkPicture(int index)
    {
        if (index < 0 || index >= EthernetModes.Length) return;

        var title = this.FindControl<TextBlock>("NetTargetTitle");
        var detail = this.FindControl<TextBlock>("NetTargetDetail");
        var middle = this.FindControl<Border>("NetCableMiddle");
        var right = this.FindControl<Border>("NetCableRight");
        var box = this.FindControl<Border>("NetTargetBox");
        if (title == null || detail == null || middle == null || right == null || box == null) return;

        title.Text = EthernetModes[index].Title;
        detail.Text = EthernetModes[index].Detail;

        bool plugged = EthernetModes[index].Mode != EthernetMappingMode.None;
        string lineKey = plugged ? "AccentBrush" : "DisabledTextBrush";
        middle.Opacity = plugged ? 1 : 0;
        right.Bind(Border.BackgroundProperty, this.GetResourceObservable(lineKey));
        box.Bind(Border.BorderBrushProperty, this.GetResourceObservable(lineKey));
    }

    private void OnEmulatorsAdvancedClick(object? sender, RoutedEventArgs e)
    {
        var panel = this.FindControl<StackPanel>("EmulatorsAdvancedPanel");
        var button = this.FindControl<Button>("EmulatorsAdvancedButton");
        if (panel == null || button == null) return;

        panel.IsVisible = !panel.IsVisible;
        button.Content = panel.IsVisible ? "Hide advanced (troubleshooting)" : "Show advanced (troubleshooting)";
    }

    // The gateway and Ethernet choices are written and put into effect on Save.
    /// <summary>True once the network choice, its value or the hub button was used.</summary>
    private bool _ethernetTouched;

    private void MarkEthernetTouched()
    {
        if (_initializing) return;
        _ethernetTouched = true;
        Dirty = true;
    }

    /// <summary>True once the gateway's on/off box or port was changed.</summary>
    private bool _gatewayTouched;

    private void MarkGatewayTouched()
    {
        if (_initializing) return;
        _gatewayTouched = true;
        Dirty = true;
    }

    private void OnGatewaySettingChanged(object? sender, RoutedEventArgs e) => MarkGatewayTouched();

    private void OnGatewayPortChanged(object? sender, NumericUpDownValueChangedEventArgs e) => MarkGatewayTouched();

    private void OnEthernetSettingChanged(object? sender, RoutedEventArgs e) => MarkEthernetTouched();

    private void OnEthernetCaptureChanged(object? sender, RoutedEventArgs e) => MarkDirty();

    private async void OnEthernetCaptureBrowseClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage == null) return;
        var file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            Title = "Ethernet capture file",
            ShowOverwritePrompt = true,
            SuggestedFileName = "ethernet.pcapng",
            DefaultExtension = "pcapng",
            FileTypeChoices = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("pcapng capture") { Patterns = new[] { "*.pcapng" } }
            }
        });
        string? path = file?.Path.LocalPath;
        if (path == null) return;

        var box = this.FindControl<TextBox>("EthernetCaptureFileBox");
        if (box != null) box.Text = path;
        OnEthernetCaptureChanged(sender, e);
    }

    private void OnEthernetChoiceChanged(object? sender, RoutedEventArgs e)
    {
        // Each radio button reports both being unticked and being ticked; only the tick counts.
        // The ticked button is taken from the sender, not by asking every button: the group
        // unticks the old one only AFTER the new one has reported its tick, so at this moment
        // two buttons are ticked.
        if (sender is not RadioButton { IsChecked: true } radio) return;
        int index = 0;
        for (int i = 0; i < EthernetModes.Length; i++)
        {
            if (EthernetModes[i].Radio == radio.Name) index = i;
        }

        _chosenEthernet = index;
        UpdateEthernetControls(index);
        MarkEthernetTouched();
    }

    /// <summary>Start or stop the gateway to match what Save wrote. Restarting is the only way a
    /// port change can take effect, and doing it here means the user does not have to know
    /// that.</summary>
    private static async Task RestartGatewayAsync(GatewayListener listener, bool enabled, int port)
    {
        try
        {
            if (listener.IsListening) await listener.StopAsync();
            if (enabled) await listener.StartAsync(port);
        }
        catch (Exception)
        {
            // A port already in use is the common case; the gateway status line reports it.
        }
    }

    /// <summary>Copies the network choice into ThemeManager; Save writes the file and hands the
    /// new spec to the running gateway.</summary>
    private void CollectEthernetSettings(ThemeManager tm)
    {
        var target = this.FindControl<TextBox>("EthernetTargetBox");

        // There is no separate on/off box any more. "No network" saves eth-enabled=False and
        // leaves the last mapping and its value saved, exactly as unticking the old "Carry the
        // machine's Ethernet frames" box did, so the spec is "none" and the old choice is still
        // there in the settings file. Any other choice switches it on with that mapping.
        EthernetMappingMode chosen = EthernetModes[SelectedEthernetChoice()].Mode;
        if (chosen == EthernetMappingMode.None)
        {
            tm.EthernetEnabled = false;
            return;
        }

        tm.EthernetEnabled = true;
        tm.EthernetMapping = chosen;

        // Read the parameter from the control the mode actually uses. The adapter's stored
        // value is its system name, never the description on screen.
        if (tm.EthernetMapping == EthernetMappingMode.HostAdapter)
        {
            var adapterCombo = this.FindControl<ComboBox>("EthernetAdapterCombo");
            int adapterIndex = adapterCombo?.SelectedIndex ?? -1;
            tm.EthernetTarget = adapterIndex >= 0 && adapterIndex < _adapters.Count
                ? _adapters[adapterIndex].Name
                : string.Empty;
        }
        else
        {
            tm.EthernetTarget = target?.Text?.Trim() ?? string.Empty;
        }
    }

    /// <summary>
    /// The title of the Storage section.
    /// </summary>
    internal const string StorageTitle = "Storage";

    /// <summary>
    /// Gets the Storage page's RetroFrame part; null when the folders were never chosen (a test or
    /// the designer that did not run AppStorage).
    /// </summary>
    internal StorageSettings? StorageSettingsForTesting { get; private set; }

    /// <summary>
    /// Gets the warning card above the Storage page, listing each file still used from the old place;
    /// null when there is no Storage page.
    /// </summary>
    internal SelectableTextBlock? NotMovedTextForTesting { get; private set; }

    /// <summary>
    /// Adds the Storage section (UI style guide section 17): RetroFrame's StorageSettings, which shows
    /// every folder with its size and an Open button and moves the data folder, and above it, in the
    /// warning colour, each file still used from the old place because it did not fit, with the room
    /// it needs and the room that is free (Storage/AppStorage.cs).
    /// </summary>
    private void AddStorageSection()
    {
        RetroFrame.Storage.AppFolders? folders = RetroTerm.Desktop.Storage.AppStorage.Folders;
        if (folders == null)
        {
            return;
        }

        var page = new StackPanel { Spacing = 12 };
        System.Collections.Generic.IReadOnlyList<string> notMoved = RetroTerm.Desktop.Storage.AppStorage.NotMoved;
        if (notMoved.Count > 0)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < notMoved.Count; i++)
            {
                if (i > 0)
                {
                    text.AppendLine();
                }

                text.Append(notMoved[i]);
            }

            var heading = new TextBlock { Text = "Still used from the old place", FontSize = 13, FontWeight = FontWeight.SemiBold };
            ThemeBrushes.Bind(heading, TextBlock.ForegroundProperty, "WarningBrush");
            var lines = new SelectableTextBlock { Name = "NotMovedText", Text = text.ToString(), FontSize = 12, TextWrapping = TextWrapping.Wrap };
            ThemeBrushes.Bind(lines, SelectableTextBlock.ForegroundProperty, "PrimaryTextBrush");
            var card = new Border
            {
                BorderThickness = new Thickness(1, 1, 1, 1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 10, 12, 10),
                Child = new StackPanel { Spacing = 6, Children = { heading, lines } },
            };
            ThemeBrushes.Bind(card, Border.BackgroundProperty, "SectionBackgroundBrush");
            ThemeBrushes.Bind(card, Border.BorderBrushProperty, "WarningBrush");
            page.Children.Add(card);
            NotMovedTextForTesting = lines;
        }

        StorageSettingsForTesting = new StorageSettings(folders);
        page.Children.Add(StorageSettingsForTesting);
        SettingsPage.Sections.Add(new SettingsSection { Title = StorageTitle, Content = page });
    }
}
