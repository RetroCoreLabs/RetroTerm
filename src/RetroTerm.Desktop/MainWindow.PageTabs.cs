//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop;

/// <summary>
/// The tab strip: RetroFrame's <see cref="PageTabs"/>, the standard strip of every Retro app.
/// </summary>
/// <remarks>
/// <para><b>Why this exists</b></para>
/// Ronny, 4 December 2026: the old strip (plain text tabs, the tab in front cut off, loose
/// unframed scroll, list and plus glyphs at the right) was replaced by the shared component
/// RetroFrame built for all Retro apps (RetroFrame commit e8e429b).
///
/// <para><b>How it is wired</b></para>
/// Only the strip of <see cref="PageTabs"/> is used. Every tab is opened with one shared empty
/// page, and the window keeps putting the terminal of the tab in front into <c>TabContent</c>
/// below the special-keys bar, exactly as before. So docking, pop-out, put-back and the Settings
/// tab work on the same content area they always did, and the strip only shows which tab is in
/// front and passes the user's clicks back.
///
/// What each old piece became:
/// - the status dot: <see cref="PageTabs.SetStatus"/> (connected on, connecting or closing a
///   warning, a failed connection a fault, otherwise none);
/// - the + (Quick Connect): <see cref="PageTabs.NewTabRequested"/>, with the old tooltip;
/// - the all-sessions list (docked tabs AND popped-out windows): a framed button in
///   <see cref="PageTabs.Tools"/>, still named TabListButton;
/// - the scroll buttons: the strip's own, shown only while the tabs do not fit;
/// - Pop Out from the right-click menu: still there, and dragging a tab down out of the strip
///   does the same through <see cref="PageTabs.PopOutRequested"/>;
/// - each tab's right-click menu (Pop Out, Terminal Color, Close, Close All Tabs): filled when it
///   opens, through <see cref="PageTabs.TabMenuOpening"/>;
/// - a title that changes (connect, disconnect, host name): <see cref="PageTabs.SetTitle"/>.
///
/// <para><b>Two-line tabs with an icon</b></para>
/// Ronny, 4 December 2026 (UI style guide section 1): two-line tabs are the default and every tab
/// has an icon. The icon says what kind of connection the tab is (<see cref="TabIconFor"/>, the
/// same icons the side panel's connection list uses), and the second line says its state in plain
/// words, kept live from the status changes (<see cref="TabDetailFor"/>). The Settings tab has the
/// gear, and its second line is "Unsaved changes" while it has some. The one-line card (icon and
/// name only) is the other style, chosen under Tab style on the Appearance page of Preferences
/// (<see cref="ThemeManager.OneLineTabs"/>, applied by ApplyTabStyle).
///
/// The tab row (<c>TabRow</c>) is still reached by name, to follow a tab dragged to a new place;
/// PageTabs has no event for that.
/// </remarks>
public partial class MainWindow
{
    /// <summary>
    /// The key of the Settings tab in the strip. Terminal tabs use their session id.
    /// </summary>
    internal const string SettingsTabKey = "settings";

    private PageTabs? _pageTabs;

    /// <summary>
    /// The one page every tab is opened with: empty, so the strip's own page area takes no room
    /// (see the class remarks). Never shown with anything in it.
    /// </summary>
    private readonly Panel _emptyTabPage = new Panel { Height = 0 };

    /// <summary>
    /// The all-sessions list button, framed at the right end of the strip.
    /// </summary>
    private Button? _tabListButton;

    /// <summary>
    /// Set while this window itself shows a tab in the strip, so the strip's Selected event (it
    /// raises one for every Show) is not taken as the user choosing a tab.
    /// </summary>
    private bool _pageTabsFromCode;

    /// <summary>
    /// Set while this window itself takes a tab out of the strip. A close the user asks for (the
    /// close button, a middle click, Ctrl+W) is refused by MayClose and run through the window's
    /// own close path instead, which comes back here with this set.
    /// </summary>
    private bool _pageTabsClosing;

    /// <summary>
    /// The strip, for tests.
    /// </summary>
    internal PageTabs? PageTabsForTesting => _pageTabs;

    /// <summary>
    /// Marks the open Settings tab as changed, as a user editing a field does, for tests.
    /// </summary>
    internal void MarkSettingsChangedForTesting() => _settingsView?.MarkChangedForTesting();

    /// <summary>
    /// The key a terminal tab has in the strip.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <returns>
    /// Its session id as 32 hex digits.
    /// </returns>
    internal static string PageTabKey(TabSession tab) => tab.Id.ToString("N");

    private void InitializePageTabs()
    {
        _pageTabs = this.FindControl<PageTabs>("PageTabs");
        if (_pageTabs == null)
        {
            return;
        }

        // The strip runs edge to edge; the terminal below has no margin round it.
        _pageTabs.PageMargin = new Thickness(0);

        // Two-line tabs or one-line cards, from Preferences (Appearance, Tab style); follows a
        // change at once.
        ApplyTabStyle();
        ThemeManager.Instance.TabStyleChanged += ApplyTabStyle;
        Closed += (_, _) => ThemeManager.Instance.TabStyleChanged -= ApplyTabStyle;
        _pageTabs.Selected += OnPageTabSelected;
        _pageTabs.MayClose = OnPageTabMayClose;

        // + opens Quick Connect, the same as Connection, Quick Connect and Ctrl+Shift+N; the new
        // tab appears only once the user connects (Ronny, 2 December 2026: it used to open an
        // empty VT100 tab with the welcome text). File, New Tab and Ctrl+T still open an empty tab.
        _pageTabs.NewTabRequested += () => OnQuickConnectClick(null, null!);
        Button? plus = FindPageTabsPart<Button>("TabNew");
        if (plus != null)
        {
            ToolTip.SetTip(plus, "Quick connect (Ctrl+Shift+N)");
            Avalonia.Automation.AutomationProperties.SetName(plus, "Quick connect");
        }

        // Dragging a tab down out of the strip: the same as Pop Out on its menu, through
        // ui.tab.popout. The Settings tab is not a terminal and is not popped out.
        _pageTabs.PopOutRequested += OnPageTabPopOutRequested;

        // Each tab's right-click menu, filled fresh every time it opens, so the Terminal Color
        // submenu already holds a preset saved a moment ago from the picker.
        _pageTabs.TabMenuOpening += OnPageTabMenuOpening;

        // Every open session, docked tabs AND popped-out windows, in one list. The strip's own
        // all-tabs list knows only the docked tabs, so this one stays: it is the only way to
        // reach a popped-out window from here.
        _tabListButton = new Button
        {
            Name = "TabListButton",
            Content = LineIcons.Make(LineIcons.Lines),
        };
        _tabListButton.Classes.Add("icon-button");
        _tabListButton.Classes.Add("tab-strip-button");
        ToolTip.SetTip(_tabListButton, "All open sessions");
        Avalonia.Automation.AutomationProperties.SetName(_tabListButton, "All open sessions");
        _tabListButton.Click += OnTabListClick;
        _pageTabs.Tools = _tabListButton;

        // A tab dragged along the strip moves there; the window's own tab order (Ctrl+Tab, the
        // side panel, ui.tab.switch by number) follows the strip.
        if (FindPageTabsPart<StackPanel>("TabRow") is StackPanel row)
        {
            row.Children.CollectionChanged += OnPageTabRowChanged;
        }
    }

    // The strip's look from the saved Tab style.
    private void ApplyTabStyle()
    {
        if (_pageTabs != null)
        {
            _pageTabs.Look = ThemeManager.Instance.OneLineTabs ? TabLook.Card : TabLook.TwoLines;
        }

        // The look changes every tab's width; keep the tab in front in view.
        Dispatcher.UIThread.Post(ScrollActiveTabIntoView, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Finds one of the parts PageTabs names itself (TabRow, TabScroll, TabScrollBack,
    /// TabScrollOn, TabList, TabNew, Tab_key, TabTitle_key, TabClose_key), or the all-sessions
    /// button in its Tools.
    /// </summary>
    /// <typeparam name="T">
    /// The part's type.
    /// </typeparam>
    /// <param name="name">
    /// The part's name.
    /// </param>
    /// <returns>
    /// The part, or null when there is none by that name.
    /// </returns>
    internal T? FindPageTabsPart<T>(string name) where T : Control
    {
        return _pageTabs == null ? null : FindLogicalByName<T>(_pageTabs, name);
    }

    // The strip builds its parts in code, so they are in no name scope; walk its logical tree.
    private static T? FindLogicalByName<T>(ILogical from, string name) where T : Control
    {
        var children = from.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            ILogical child = children[i];
            if (child is T found && found.Name == name)
            {
                return found;
            }

            T? deeper = FindLogicalByName<T>(child, name);
            if (deeper != null)
            {
                return deeper;
            }
        }

        return null;
    }

    /// <summary>
    /// Puts a terminal tab in the strip, with its title, status dot and right-click menu.
    /// </summary>
    /// <param name="tab">
    /// The tab. The strip shows it in front; the caller selects it properly.
    /// </param>
    private void CreateTabHeader(TabSession tab)
    {
        if (_pageTabs == null)
        {
            return;
        }

        string key = PageTabKey(tab);
        ShowInStrip(() => _pageTabs.Open(key, tab.Title, _emptyTabPage));

        // Wire title changes. A tab put back after a pop-out comes through here again; the
        // handler only writes into the strip's tab while there is one with this key.
        tab.TitleChanged += () =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _pageTabs?.SetTitle(PageTabKey(tab), tab.Title);
                UpdateTabIconAndDetail(tab);
                RefreshSidePanel();
            });
        };

        UpdateTabStatusDot(tab);
    }

    // Fills a terminal tab's right-click menu: Pop Out, Terminal Color, Close, Close All Tabs.
    // The Settings tab has no menu (a menu left empty is not shown).
    private void OnPageTabMenuOpening(string key, ItemCollection items)
    {
        TabSession? tab = FindTabByPageKey(key);
        if (tab == null)
        {
            return;
        }

        var popOutItem = new MenuItem { Header = "Pop Out" };
        popOutItem.Click += (_, _) => RunUiCommand("ui.tab.popout", "tab", (_tabs.IndexOf(tab) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));

        var colorMenu = new MenuItem { Header = "Terminal Color" };
        PopulateTerminalColourMenu(tab, colorMenu);

        var closeMenuItem = new MenuItem { Header = "Close" };
        closeMenuItem.Click += (_, _) => CloseTab(tab);
        var closeAllMenuItem = new MenuItem { Header = "Close All Tabs" };
        closeAllMenuItem.Click += (_, _) => CloseAllTabs();

        items.Add(popOutItem);
        items.Add(colorMenu);
        items.Add(new Separator());
        items.Add(closeMenuItem);
        items.Add(closeAllMenuItem);
    }

    /// <summary>
    /// The line icon a terminal tab shows for its kind of connection: the same icon the side
    /// panel's connection list shows for that connection, so the two always agree. A connection
    /// type with a RetroFrame kind (Telnet, SSH, TN3270, serial, gateway) gets that kind's icon,
    /// as the side panel's tinted tile does; the others get the side panel's plain icon
    /// (<c>IconFor</c> in MainWindow.SidePanel.cs).
    /// </summary>
    /// <remarks>
    /// Two tabs differ from the side panel on purpose: a 3287 printer on TN3270 shows the printed
    /// page rather than the 3270 display, and the welcome tab (never connected, so no connection
    /// type) shows a home computer.
    /// </remarks>
    /// <param name="protocol">
    /// The connection's protocol, or null for a tab that has never connected (the welcome tab).
    /// </param>
    /// <param name="emulatorType">
    /// The terminal type, which tells a 3287 printer from a 3270 display on TN3270.
    /// </param>
    /// <returns>
    /// The path data of one of RetroFrame's <see cref="LineIcons"/>.
    /// </returns>
    internal static string TabIconFor(ConnectionFactory.ProtocolType? protocol, string? emulatorType)
    {
        if (protocol is not ConnectionFactory.ProtocolType known)
        {
            return LineIcons.HomeComputer;
        }

        if (known == ConnectionFactory.ProtocolType.TN3270
            && string.Equals(emulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
        {
            return LineIcons.Page;
        }

        RetroFrame.Avalonia.Themes.ItemKind kind = Helpers.ConnectionDisplayHelper.KindOf(known);
        return kind == RetroFrame.Avalonia.Themes.ItemKind.None
            ? IconFor(known)
            : RetroFrame.Avalonia.Themes.ItemKinds.Icon(kind);
    }

    /// <summary>
    /// The second line of a terminal tab: its state in plain words, and where it goes when that
    /// is short to say.
    /// </summary>
    /// <param name="status">
    /// The connection's state.
    /// </param>
    /// <param name="connected">
    /// True when the session calls itself connected, whatever its last status said.
    /// </param>
    /// <param name="parameters">
    /// The tab's last connection, or null for the welcome tab.
    /// </param>
    /// <returns>
    /// For example "Connected, nd100:9010" or "Disconnected, COM11 9600"; null for a tab that
    /// has never connected, which then has one line only.
    /// </returns>
    internal static string? TabDetailFor(ConnectionStatus status, bool connected, ConnectionFactory.ConnectionParameters? parameters)
    {
        if (parameters == null && !connected && status == ConnectionStatus.Disconnected)
        {
            return null;
        }

        string state;
        if (connected)
        {
            state = "Connected";
        }
        else
        {
            switch (status)
            {
                case ConnectionStatus.Connecting:
                    state = "Connecting...";
                    break;
                case ConnectionStatus.Disconnecting:
                    state = "Disconnecting...";
                    break;
                case ConnectionStatus.Error:
                    state = "Connection failed";
                    break;
                case ConnectionStatus.Connected:
                    state = "Connected";
                    break;
                default:
                    state = "Disconnected";
                    break;
            }
        }

        string? where = null;
        if (parameters != null)
        {
            if (parameters.Protocol == ConnectionFactory.ProtocolType.Serial)
            {
                if (!string.IsNullOrEmpty(parameters.PortName))
                {
                    where = parameters.PortName + " " + parameters.BaudRate.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            else if (!string.IsNullOrEmpty(parameters.Host))
            {
                where = parameters.Port > 0
                    ? parameters.Host + ":" + parameters.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : parameters.Host;
            }
        }

        return where == null ? state : state + ", " + where;
    }

    /// <summary>
    /// Puts a terminal tab's icon and second line in the strip, from its connection now.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    private void UpdateTabIconAndDetail(TabSession tab)
    {
        if (_pageTabs == null)
        {
            return;
        }

        string key = PageTabKey(tab);
        ConnectionFactory.ConnectionParameters? parameters = tab.LastConnectionParameters;
        ConnectionFactory.ProtocolType? protocol = parameters?.Protocol;
        string data = TabIconFor(protocol, parameters?.EmulatorType ?? tab.EmulatorType);
        string? detail = TabDetailFor(tab.Session.Status, tab.IsConnected, parameters);

        // Nothing new: leave the strip alone (this runs on every status and title change).
        string look = data + "|" + detail;
        if (_tabLooks.TryGetValue(key, out string? had) && had == look)
        {
            return;
        }

        _tabLooks[key] = look;

        // The icon's path data rides in its Tag, so a test (or the MCP state) can tell which it is.
        var icon = LineIcons.Make(data);
        icon.Tag = data;
        _pageTabs.SetIcon(key, icon);
        _pageTabs.SetDetail(key, detail);

        // A new icon or second line changes the tab's width, and so the place of every tab after
        // it. PageTabs brings the tab in front into view only when it is shown, so with more tabs
        // than fit the tab in front could end up outside the strip's view; bring it back once the
        // strip is laid out again.
        Dispatcher.UIThread.Post(ScrollActiveTabIntoView, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// The icon and second line last put on each terminal tab, by key, so an unchanged look is
    /// not written again.
    /// </summary>
    private readonly System.Collections.Generic.Dictionary<string, string> _tabLooks = new System.Collections.Generic.Dictionary<string, string>();

    /// <summary>
    /// Puts the Settings tab's gear and second line in the strip: "Unsaved changes" while it has
    /// some, otherwise nothing.
    /// </summary>
    private void UpdateSettingsTabLook()
    {
        if (_pageTabs == null)
        {
            return;
        }

        var gear = LineIcons.Make(LineIcons.Gear);
        gear.Tag = LineIcons.Gear;
        _pageTabs.SetIcon(SettingsTabKey, gear);
        _pageTabs.SetDetail(SettingsTabKey, _settingsView != null && _settingsView.HasUnsavedChanges ? "Unsaved changes" : null);
    }

    /// <summary>
    /// Shows a tab in the strip as the one in front, without that counting as the user's choice.
    /// </summary>
    /// <param name="key">
    /// The tab's key.
    /// </param>
    private void ShowPageTab(string key)
    {
        if (_pageTabs == null || _pageTabs.SelectedKey == key)
        {
            return;
        }

        ShowInStrip(() => _pageTabs.Show(key));
    }

    private void ShowInStrip(Action action)
    {
        bool was = _pageTabsFromCode;
        _pageTabsFromCode = true;
        try
        {
            action();
        }
        finally
        {
            _pageTabsFromCode = was;
        }
    }

    /// <summary>
    /// Takes a tab out of the strip, for the window's own close, pop-out and close-all paths.
    /// </summary>
    /// <param name="key">
    /// The tab's key.
    /// </param>
    private void RemovePageTab(string key)
    {
        if (_pageTabs == null)
        {
            return;
        }

        bool was = _pageTabsClosing;
        _pageTabsClosing = true;
        try
        {
            ShowInStrip(() => _pageTabs.Close(key));
        }
        finally
        {
            _pageTabsClosing = was;
        }
    }

    /// <summary>
    /// The terminal tab with a strip key, or null.
    /// </summary>
    /// <param name="key">
    /// The key.
    /// </param>
    /// <returns>
    /// The tab, or null when no docked tab has that key.
    /// </returns>
    private TabSession? FindTabByPageKey(string key)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (PageTabKey(_tabs[i]) == key)
            {
                return _tabs[i];
            }
        }

        return null;
    }

    // The user picked a tab in the strip (its title, or the strip's all-tabs list).
    private void OnPageTabSelected(string? key)
    {
        if (_pageTabsFromCode || key == null)
        {
            return;
        }

        if (key == SettingsTabKey)
        {
            ShowSettingsTab();
            return;
        }

        TabSession? tab = FindTabByPageKey(key);
        if (tab != null)
        {
            SelectTab(tab);
        }
    }

    // The user asked to close a tab (its close button, a middle click, Ctrl+W). The strip is told
    // no, and the window's own close runs instead: it stops logging and recording, picks the
    // next tab, opens the welcome tab when the last one goes, and asks about unsaved Settings.
    // It runs after this returns, so the strip is not changed under its own feet.
    private bool OnPageTabMayClose(string key)
    {
        if (_pageTabsClosing)
        {
            return true;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (key == SettingsTabKey)
            {
                _ = RequestCloseSettingsTabAsync();
                return;
            }

            // Ctrl+W may reach both this and the window's own key handler; close once.
            TabSession? tab = FindTabByPageKey(key);
            if (tab != null)
            {
                CloseTab(tab);
            }
        });
        return false;
    }

    private void OnPageTabPopOutRequested(string key)
    {
        TabSession? tab = FindTabByPageKey(key);
        if (tab == null)
        {
            return;
        }

        RunUiCommand("ui.tab.popout", "tab", (_tabs.IndexOf(tab) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    // The strip's row changed: a tab added, removed or moved by dragging. Put the window's own
    // list in the strip's order; tabs not (or not yet) in the strip keep their place at the end.
    private void OnPageTabRowChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_pageTabs == null || _tabs.Count < 2)
        {
            return;
        }

        var keys = _pageTabs.Keys;
        var ordered = new TabSession[_tabs.Count];
        bool[] placed = new bool[_tabs.Count];
        int next = 0;
        for (int k = 0; k < keys.Count; k++)
        {
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (!placed[i] && PageTabKey(_tabs[i]) == keys[k])
                {
                    ordered[next++] = _tabs[i];
                    placed[i] = true;
                    break;
                }
            }
        }

        for (int i = 0; i < _tabs.Count; i++)
        {
            if (!placed[i])
            {
                ordered[next++] = _tabs[i];
            }
        }

        bool changed = false;
        for (int i = 0; i < ordered.Length; i++)
        {
            if (!ReferenceEquals(ordered[i], _tabs[i]))
            {
                changed = true;
                break;
            }
        }

        if (!changed)
        {
            return;
        }

        for (int i = 0; i < ordered.Length; i++)
        {
            _tabs[i] = ordered[i];
        }

        RefreshSidePanel();
    }

    /// <summary>
    /// What the strip's status dot shows for a connection state.
    /// </summary>
    /// <param name="status">
    /// The connection's state.
    /// </param>
    /// <returns>
    /// On while connected, a warning while connecting or closing, a fault after an error, and no
    /// dot otherwise.
    /// </returns>
    internal static ItemStatus TabDotFor(ConnectionStatus status)
    {
        switch (status)
        {
            case ConnectionStatus.Connected:
                return ItemStatus.On;
            case ConnectionStatus.Connecting:
            case ConnectionStatus.Disconnecting:
                return ItemStatus.Warning;
            case ConnectionStatus.Error:
                return ItemStatus.Fault;
            default:
                return ItemStatus.None;
        }
    }

    private void UpdateTabStatusDot(TabSession tab)
    {
        // A connection the session calls connected always shows on, whatever its last status.
        ItemStatus dot = tab.IsConnected ? ItemStatus.On : TabDotFor(tab.Session.Status);
        _pageTabs?.SetStatus(PageTabKey(tab), dot);
        UpdateTabIconAndDetail(tab);
        RefreshSidePanel();
    }
}
