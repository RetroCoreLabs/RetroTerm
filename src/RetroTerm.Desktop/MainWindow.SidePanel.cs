//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The side panel of connections (UI style guide section 2): the SAVED connections, the address
/// book of Manage Connections, each with its kind's tile, its name and a status dot that is lit
/// while a tab for it is open (Ronny, 2 December 2026: listing the open tabs there showed every
/// open connection twice, once in the panel and once in the tabs). The tabs stay the list of open
/// sessions; a connection typed in and not saved (Quick Connect) is only a tab. RetroFrame's
/// AppFrame draws the panel open, as a narrow strip of icons with their dots, or hidden with a
/// one-line summary in the bottom row; the side-panel button, Ctrl+B, View, Side panel and the
/// ui.sidepanel command move between the three.
/// </summary>
public partial class MainWindow
{
    // The rows by saved connection id, kept so a refresh only changes what changed and a click
    // keeps its row.
    private readonly StackPanel _sideList = new StackPanel { Name = "ConnectionList", Spacing = 2, Margin = new global::Avalonia.Thickness(4, 6) };
    private readonly Dictionary<string, SideNavItem> _sideRows = new(StringComparer.Ordinal);

    // The row the user picked with a single click, or the row of the tab in front. A single click
    // only selects (UI style guide section 3, Ronny 2 December 2026); the front tab changing picks
    // its own row again.
    private string? _sideChosenKey;

    // The saved connection whose tab was in front at the last refresh, so a refresh moves the
    // selection only when the front tab changed.
    private string? _sideFrontKey;

    /// <summary>
    /// Puts the connection list in the frame's side panel. Called once, from the constructor.
    /// </summary>
    private void InitializeSidePanel()
    {
        if (_frame == null) return;
        WireBottomThemePicker();

        // RetroFrame's side panel part (UI style guide section 14: the shared parts, not an own
        // copy). It holds the rows and scrolls them; no filter box and no grouping choice, as
        // before - a part an app does not use takes no space.
        _frame.SidePanel = new SideMenu { Name = "ConnectionMenu", Rows = _sideList };
        _frame.PropertyChanged += (_, e) =>
        {
            if (e.Property == AppFrame.SidePanelStateProperty)
                UpdateSidePanelMenu();
        };

        // A connection saved, renamed or deleted in Manage Connections shows at once.
        _configManager.ConfigurationsChanged += () => Dispatcher.UIThread.Post(RefreshSidePanel);
        UpdateSidePanelMenu();
        RefreshSidePanel();
    }

    /// <summary>
    /// Brings the side panel's rows up to date: one row per saved connection, in the saved order,
    /// each with its kind's tile (or a plain icon for a type with no kind), its name and a dot:
    /// on while a tab for it is connected, a warning while its tab is open but not connected,
    /// off when no tab is open for it. The row of the tab in front is marked. Cheap; called
    /// whenever a tab is added, removed, selected or connects or disconnects, and whenever the
    /// saved connections change.
    /// </summary>
    private void RefreshSidePanel()
    {
        if (_frame == null) return;

        IReadOnlyList<HostConfiguration> saved = _configManager.Configurations;

        // Rows of saved connections that are gone.
        var keep = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < saved.Count; i++) keep.Add(saved[i].Id);
        var gone = new List<string>();
        for (int i = 0; i < _sideList.Children.Count; i++)
        {
            if (_sideList.Children[i] is SideNavItem shown && !keep.Contains(shown.Key))
                gone.Add(shown.Key);
        }

        for (int i = 0; i < gone.Count; i++)
        {
            _sideList.Children.Remove(_sideRows[gone[i]]);
            _sideRows.Remove(gone[i]);
        }

        string? selectedKey = null;
        for (int i = 0; i < saved.Count; i++)
        {
            HostConfiguration config = saved[i];
            if (!_sideRows.TryGetValue(config.Id, out SideNavItem? row))
            {
                row = new SideNavItem { Key = config.Id };
                string id = config.Id;
                // A single click selects the row and, when a tab is open for that connection,
                // brings that tab to the front (through ui.connection.open, which does exactly
                // that for an open one); with none open it only selects and connects nothing
                // (Ronny, 3 December 2026). A double click and Enter run, through RetroFrame's
                // StartCommand, the same command an MCP client or a script would: open it when it
                // is not open, bring its tab to the front when it is, never a second one.
                // RetroFrame's row opens the right-click menu from the menu key and Shift+F10 too.
                row.Click += (_, _) =>
                {
                    _sideChosenKey = id;
                    if (_frame != null) _frame.SelectedNavKey = id;
                    string? name = NameOfSaved(id);
                    if (name != null && FindTabForSaved(name) != null)
                        RunUiCommand("ui.connection.open", "name", name);
                };
                row.StartCommand = new Helpers.ActionCommand(() => RunUiCommand("ui.connection.open", "name", NameOfSaved(id) ?? string.Empty));
                // The row's right-click menu is RetroFrame's, also opened by the menu key and
                // Shift+F10 (Ronny, 3 December 2026): "Connect" runs ui.connection.another, which
                // connects it in a new tab when none is open and starts ANOTHER session when one is
                // (RetroTerm is the app where more than one of a thing is allowed, UI style guide
                // section 3); "Edit settings..." runs ui.connection.edit, Manage Connections with
                // that connection chosen.
                row.StartAnotherText = "Connect";
                row.StartAnotherCommand = new Helpers.ActionCommand(() => RunUiCommand("ui.connection.another", "name", NameOfSaved(id) ?? string.Empty));
                row.EditSettingsCommand = new Helpers.ActionCommand(() => RunUiCommand("ui.connection.edit", "name", NameOfSaved(id) ?? string.Empty));
                _sideRows[config.Id] = row;
            }

            // Saved order, also after a connection was added or moved.
            int at = _sideList.Children.IndexOf(row);
            if (at != i)
            {
                if (at >= 0) _sideList.Children.RemoveAt(at);
                _sideList.Children.Insert(Math.Min(i, _sideList.Children.Count), row);
            }

            TabSession? tab = FindTabForSaved(config.Name);
            if (tab != null && ReferenceEquals(tab, _activeTab)) selectedKey = config.Id;

            ConnectionFactory.ProtocolType protocol = ConnectionFactory.ParseProtocolType(config.Protocol);
            row.Text = config.Name;
            // A connection type with a kind in RetroFrame gets its tinted tile and icon (UI style
            // guide, item colours); the others keep a plain icon in the text colour.
            row.Kind = Helpers.ConnectionDisplayHelper.KindOf(protocol);
            row.Icon = row.Kind == RetroFrame.Avalonia.Themes.ItemKind.None ? IconFor(protocol) : string.Empty;
            row.Status = tab == null ? ItemStatus.Off : (tab.IsConnected ? ItemStatus.On : ItemStatus.Warning);
            row.StatusText = tab == null ? "Not open" : (tab.IsConnected ? "Connected" : "Open, not connected");
            ToolTip.SetTip(row, config.Name + " - " + row.StatusText);
        }

        // The front tab changed: its row is the chosen one. Otherwise the user's single click
        // stays, as long as its row is still there.
        if (!string.Equals(selectedKey, _sideFrontKey, StringComparison.Ordinal))
        {
            _sideFrontKey = selectedKey;
            _sideChosenKey = selectedKey;
        }
        else if (_sideChosenKey != null && !_sideRows.ContainsKey(_sideChosenKey))
        {
            _sideChosenKey = selectedKey;
        }

        _frame.SelectedNavKey = _sideChosenKey;

        // Stands in for the hidden panel (clicking it opens the panel again): the open sessions,
        // saved or not.
        int connected = 0;
        int connections = 0;
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (!string.IsNullOrEmpty(_tabs[i].Host) || _tabs[i].IsConnected) connections++;
            if (_tabs[i].IsConnected) connected++;
        }

        _frame.SidePanelSummary = connections == 0
            ? "No connections"
            : connected.ToString(CultureInfo.InvariantCulture) + " of " + connections.ToString(CultureInfo.InvariantCulture) + " connected";
    }

    // The theme picker at the bottom left (RetroFrame builds it inside the frame, from the start)
    // runs ui.theme.set and ui.theme.mode like the Settings tab's picker, so every way of changing
    // the theme is the one named command (UI style guide section 13). Wired once, here.
    private void WireBottomThemePicker()
    {
        ThemePickerButton? picker = FindThemePicker(_frame!);
        if (picker == null) return;
        picker.Choices.PickTheme = id =>
        {
            Themes.ThemeDefinition? theme = Themes.BuiltInThemes.FindByFrameId(id);
            if (theme == null)
                ShowError("RetroTerm has no theme " + id);
            else
                RunUiCommand("ui.theme.set", "theme", theme.DisplayName);
        };
        picker.Choices.PickMode = mode => RunUiCommand("ui.theme.mode", "mode", Views.PreferencesView.UiThemeModeName(mode));
        AddKeyboardButton(picker);
    }

    // The virtual keyboard's icon button, just right of the bottom theme picker (Ronny, 3 December
    // 2026). RetroFrame's IconToggleButton with its keyboard icon: pressed while the keyboard is
    // open (its own window or docked), and a click runs ui.tool.open or ui.tool.close like the menu.
    private IconToggleButton? _keyboardButton;

    private void AddKeyboardButton(ThemePickerButton picker)
    {
        if (picker.Parent is not Panel row) return;
        _keyboardButton = new IconToggleButton { Icon = LineIcons.Keyboard, Tip = "Virtual keyboard", Name = "VirtualKeyboardButton" };
        _keyboardButton.Click += (_, _) => OnVirtualKeyboardClick(null, new global::Avalonia.Interactivity.RoutedEventArgs());
        row.Children.Insert(row.Children.IndexOf(picker) + 1, _keyboardButton);
        SyncKeyboardButton();
    }

    // Shows the button pressed exactly while the keyboard is open. Called after every open, close,
    // dock and undock, and when the keyboard window is hidden or shown by any other way.
    private void SyncKeyboardButton()
    {
        if (_keyboardButton == null) return;
        _keyboardButton.IsChecked = IsToolDocked("virtual-keyboard") || _virtualKeyboardWindow?.IsVisible == true;
    }

    /// <summary>
    /// The virtual keyboard's icon button by the theme picker. For tests.
    /// </summary>
    internal IconToggleButton? KeyboardButtonForTesting => _keyboardButton;

    // The frame's theme picker, found in its logical tree (AppFrame does not hand it out).
    private static ThemePickerButton? FindThemePicker(global::Avalonia.LogicalTree.ILogical parent)
    {
        var children = parent.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is ThemePickerButton picker) return picker;
            ThemePickerButton? deeper = FindThemePicker(children[i]);
            if (deeper != null) return deeper;
        }

        return null;
    }

    /// <summary>
    /// The bottom-left theme picker. For tests.
    /// </summary>
    internal ThemePickerButton? ThemePickerForTesting => _frame == null ? null : FindThemePicker(_frame);

    // The saved connection's name by its id now (it may have been renamed since the row was made).
    private string? NameOfSaved(string id)
    {
        IReadOnlyList<HostConfiguration> saved = _configManager.Configurations;
        for (int i = 0; i < saved.Count; i++)
        {
            if (saved[i].Id == id) return saved[i].Name;
        }

        return null;
    }

    // The open tab for a saved connection: the one whose connection came from it (its
    // ConnectionName, which HostConfiguration.ToConnectionParameters sets), the connected one
    // first when there are several. Null when none is open.
    private TabSession? FindTabForSaved(string name)
    {
        TabSession? found = null;
        for (int i = 0; i < _tabs.Count; i++)
        {
            string? from = _tabs[i].LastConnectionParameters?.ConnectionName;
            if (from == null || !string.Equals(from, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (_tabs[i].IsConnected) return _tabs[i];
            found ??= _tabs[i];
        }

        return found;
    }

    /// <summary>
    /// Opens a saved connection by name, for ui.connection.open and a click in the side panel:
    /// brings its open tab to the front, or connects it in a new tab as the Favorites menu does.
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case.
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    internal async Task<CommandResult> OpenSavedConnectionAsync(string name)
    {
        HostConfiguration? config = ConnectionCommands.FindByName(_configManager, name);
        if (config == null)
            return CommandResult.Fail("no saved connection named '" + name + "' - CONNLIST shows them");

        TabSession? tab = FindTabForSaved(config.Name);
        if (tab != null)
        {
            SelectTab(tab);
            return CommandResult.Ok(config.Name + ": its tab is in front");
        }

        await ConnectSavedAsync(config);
        return CommandResult.Ok(config.Name + ": connecting in a new tab");
    }

    /// <summary>
    /// Opens Manage Connections with a saved connection chosen, for ui.connection.edit and the
    /// side panel row's "Edit settings...". Returns once the window is open, not when it closes.
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case.
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    internal Task<CommandResult> EditSavedConnectionAsync(string name)
    {
        HostConfiguration? config = ConnectionCommands.FindByName(_configManager, name);
        if (config == null)
            return Task.FromResult(CommandResult.Fail("no saved connection named '" + name + "' - CONNLIST shows them"));

        // Not awaited: the window stays open until the user closes it, and the command answers now.
        _ = ShowManageConnectionsAsync(config.Id);
        return Task.FromResult(CommandResult.Ok(config.Name + ": Manage Connections is open on it"));
    }

    /// <summary>
    /// Opens another session of a saved connection in a new tab, whether or not one is open:
    /// ui.connection.another and the row's right-click menu.
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case.
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    internal async Task<CommandResult> OpenAnotherConnectionAsync(string name)
    {
        HostConfiguration? config = ConnectionCommands.FindByName(_configManager, name);
        if (config == null)
            return CommandResult.Fail("no saved connection named '" + name + "' - CONNLIST shows them");

        await ConnectSavedAsync(config);
        return CommandResult.Ok(config.Name + ": another session, connecting in a new tab");
    }

    // Connects a saved connection in a new tab: the Favorites menu, ui.connection.open and
    // ui.connection.another.
    // A failure goes to the red error strip, as every connection failure does.
    private async Task ConnectSavedAsync(HostConfiguration config)
    {
        try
        {
            var parameters = config.ToConnectionParameters();
            config.MarkAsUsed();
            _ = _configManager.UpdateAsync(config);
            await ConnectWithParameters(parameters);
        }
        catch (Exception ex)
        {
            ShowError($"Connection Error: {ex.Message}");
            System.Diagnostics.Debug.WriteLine($"Saved connection connect error: {ex}");
        }
    }

    // The plain line icon for a connection type with no kind, drawn in the text colour.
    private static string IconFor(ConnectionFactory.ProtocolType protocol)
    {
        return protocol switch
        {
            ConnectionFactory.ProtocolType.Serial => LineIcons.Plug,
            ConnectionFactory.ProtocolType.Gateway => LineIcons.Hub,
            ConnectionFactory.ProtocolType.OpcomSimulator => LineIcons.Pulse,
            ConnectionFactory.ProtocolType.LinePrinter => LineIcons.Page,
            _ => LineIcons.Screen,
        };
    }

    /// <summary>
    /// Sets the side panel's state, for the ui.sidepanel command.
    /// </summary>
    /// <param name="state">
    /// "open", "narrow", "hidden" or "next".
    /// </param>
    /// <returns>
    /// The state it is in now, or why not.
    /// </returns>
    private CommandResult SetSidePanel(string state)
    {
        if (_frame == null) return CommandResult.Fail("the main window has no side panel");

        switch (state.ToLowerInvariant())
        {
            case "open": _frame.SidePanelState = SidePanelState.Open; break;
            case "narrow": _frame.SidePanelState = SidePanelState.Narrow; break;
            case "hidden": _frame.SidePanelState = SidePanelState.Hidden; break;
            case "next": _frame.CycleSidePanel(); break;
            default: return CommandResult.Fail("no side panel state " + state + "; open, narrow, hidden or next");
        }

        return CommandResult.Ok("side panel: " + SidePanelStateName(_frame.SidePanelState));
    }

    private static string SidePanelStateName(SidePanelState state) => state switch
    {
        SidePanelState.Narrow => "narrow",
        SidePanelState.Hidden => "hidden",
        _ => "open",
    };

    // View, Side panel: the three states, the one showing ticked.
    private void OnSidePanelOpenClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.sidepanel", "state", "open");

    private void OnSidePanelNarrowClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.sidepanel", "state", "narrow");

    private void OnSidePanelHiddenClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.sidepanel", "state", "hidden");

    private void OnSidePanelNextClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.sidepanel", "state", "next");

    private void UpdateSidePanelMenu()
    {
        if (_frame == null) return;
        SidePanelState state = _frame.SidePanelState;
        SetTick("SidePanelOpenMenuItem", state == SidePanelState.Open);
        SetTick("SidePanelNarrowMenuItem", state == SidePanelState.Narrow);
        SetTick("SidePanelHiddenMenuItem", state == SidePanelState.Hidden);
    }

    private void SetTick(string name, bool on)
    {
        MenuItem? item = this.FindControl<MenuItem>(name);
        if (item != null) item.IsChecked = on;
    }

    /// <summary>The side panel's rows, in order: each row's name. For tests.</summary>
    internal IReadOnlyList<SideNavItem> SidePanelRowsForTesting
    {
        get
        {
            var rows = new List<SideNavItem>();
            for (int i = 0; i < _sideList.Children.Count; i++)
            {
                if (_sideList.Children[i] is SideNavItem row) rows.Add(row);
            }

            return rows;
        }
    }

    /// <summary>
    /// Waits until the saved connections are read and the side panel shows them. For tests,
    /// which cannot see when the window's own load (InitializeFavorites) has finished.
    /// </summary>
    /// <returns>
    /// Completes once the rows are there.
    /// </returns>
    internal async Task LoadSavedConnectionsForTesting()
    {
        await _configManager.LoadAsync();
        RefreshSidePanel();
    }

    /// <summary>
    /// The lines on the screen of the tab in front, top to bottom, read on the session thread
    /// once everything posted to it has run (the session thread rule, SessionPump). For tests.
    /// </summary>
    /// <returns>
    /// One string per row.
    /// </returns>
    internal async Task<List<string>> ActiveScreenLinesForTestingAsync()
    {
        if (_activeTab == null) return new List<string>();
        RetroTerm.Core.Session.TerminalSession session = _activeTab.Session;
        await session.FlushAsync();
        return await session.RunOnSessionThreadAsync(() => session.Emulator.PrintableScreenLines());
    }

    /// <summary>Sizes the window for the Welcome page as a first run does. For tests.</summary>
    internal void FitTheWelcomePageForTesting() => FitTheWelcomePage();

    /// <summary>
    /// Makes the window wide and tall enough for the Welcome page at the normal font and zoom, with
    /// the side panel open, so no Welcome line wraps (Ronny, 2 December 2026: the lines wrapped
    /// once the side panel took 240 of the 800 the window opened with). Called on a first run, and
    /// whenever no size was saved; a saved size is the user's choice and is left alone.
    /// </summary>
    /// <remarks>
    /// The size is worked out, not typed in: the widest Welcome line in characters, times the
    /// terminal's cell width, plus whatever the frame takes round the terminal (side panel, tab
    /// strip, borders), measured from the laid-out window. It is kept inside the monitor's working
    /// area; when the monitor is too narrow for the page with the panel open, the panel becomes
    /// the narrow strip, which is better than a wrapped page.
    /// </remarks>
    private void FitTheWelcomePage()
    {
        if (_frame == null || _activeTab == null) return;

        Size cell = _activeTab.Control.CellSize;
        Size canvas = _activeTab.Control.CanvasSize;
        if (cell.Width <= 0 || cell.Height <= 0 || canvas.Width <= 0 || canvas.Height <= 0) return;

        // The widest line and the number of lines of the page, in cells.
        string[] lines = WelcomeText().Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        int columns = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            int length = lines[i].TrimEnd().Length;
            if (length > columns) columns = length;
        }

        int rows = lines.Length;

        // What the frame takes round the terminal now, with the panel as it is.
        double aroundWidth = ClientSize.Width - canvas.Width;
        double aroundHeight = ClientSize.Height - canvas.Height;

        // One cell spare, so a rounding down of the column count never costs the last character.
        double wantWidth = Math.Ceiling(aroundWidth + ((columns + 1) * cell.Width));
        double wantHeight = Math.Ceiling(aroundHeight + ((rows + 1) * cell.Height));

        // The monitor's working area, in window units; unknown (a headless test) means no limit.
        double roomWidth = double.MaxValue;
        double roomHeight = double.MaxValue;
        Screen? screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen != null)
        {
            roomWidth = screen.WorkingArea.Width / screen.Scaling;
            roomHeight = screen.WorkingArea.Height / screen.Scaling;
        }

        // Too narrow for the page beside the open panel: the strip instead of a wrapped page.
        if (wantWidth > roomWidth && _frame.SidePanelState == SidePanelState.Open)
        {
            wantWidth -= _frame.SidePanelWidth - AppFrame.NarrowWidth;
            _frame.SidePanelState = SidePanelState.Narrow;
        }

        Width = Math.Max(MinWidth, Math.Min(Math.Max(Width, wantWidth), roomWidth));
        Height = Math.Max(MinHeight, Math.Min(Math.Max(Height, wantHeight), roomHeight));
    }

    /// <summary>How many tabs are open in the main window. For tests.</summary>
    internal int TabCountForTesting => _tabs.Count;

    /// <summary>The frame round the main window. For tests.</summary>
    internal AppFrame? FrameForTesting => _frame;
}
