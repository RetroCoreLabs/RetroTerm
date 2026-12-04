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
/// - each tab's right-click menu (Pop Out, Terminal Color, Close, Close All Tabs): put on the
///   strip's own tab frame;
/// - a title that changes (connect, disconnect, host name): written into the strip's tab.
///
/// <para><b>Two things PageTabs does not offer, done here by reaching into its parts</b></para>
/// PageTabs has no call to change a tab's title after it is opened and no hook for a tab's
/// right-click menu. Both are reached through the parts it names itself (<c>TabTitle_key</c>,
/// <c>TabClose_key</c>, <c>Tab_key</c>, <c>TabRow</c>), found in its logical tree. When RetroFrame
/// gains a SetTitle and a menu hook these should move to them.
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
        Border? frame = FindPageTabsPart<Border>("Tab_" + key);
        if (frame != null)
        {
            frame.ContextMenu = headerMenu;
        }

        // Wire title changes. A tab put back after a pop-out comes through here again; the
        // handler only writes into the strip's tab while there is one with this key.
        tab.TitleChanged += () =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                SetPageTabTitle(PageTabKey(tab), tab.Title);
                RefreshSidePanel();
            });
        };

        UpdateTabStatusDot(tab);
    }

    /// <summary>
    /// Writes a new title into a tab of the strip: the text, its tooltip (which is also what the
    /// strip's own all-tabs list shows) and the close button's spoken name.
    /// </summary>
    /// <param name="key">
    /// The tab's key.
    /// </param>
    /// <param name="title">
    /// The new title.
    /// </param>
    private void SetPageTabTitle(string key, string title)
    {
        Button? pick = FindPageTabsPart<Button>("TabTitle_" + key);
        if (pick == null)
        {
            return;
        }

        if (pick.Content is TextBlock text)
        {
            text.Text = title;
        }

        ToolTip.SetTip(pick, title);
        TabCloseButton? close = FindPageTabsPart<TabCloseButton>("TabClose_" + key);
        if (close != null)
        {
            close.Title = title;
        }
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
        RefreshSidePanel();
    }
}
