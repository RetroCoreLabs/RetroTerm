//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The side panel of connections (UI style guide section 2, Ronny 2 December 2026): one row per
/// tab with its icon, name and status dot. RetroFrame's AppFrame draws it open, as a narrow strip
/// of icons with their dots, or hidden with a one-line summary in the bottom row; the side-panel
/// button, Ctrl+B, View, Side panel and the ui.sidepanel command move between the three.
/// </summary>
public partial class MainWindow
{
    // The rows, kept so a refresh only changes what changed and a click keeps its row.
    private readonly StackPanel _sideList = new StackPanel { Name = "ConnectionList", Spacing = 2, Margin = new global::Avalonia.Thickness(4, 6) };
    private readonly Dictionary<Guid, SideNavItem> _sideRows = new();

    /// <summary>
    /// Puts the connection list in the frame's side panel. Called once, from the constructor.
    /// </summary>
    private void InitializeSidePanel()
    {
        if (_frame == null) return;
        _frame.SidePanel = _sideList;
        _frame.PropertyChanged += (_, e) =>
        {
            if (e.Property == AppFrame.SidePanelStateProperty)
                UpdateSidePanelMenu();
        };
        UpdateSidePanelMenu();
    }

    /// <summary>
    /// Brings the side panel's rows up to date with the tabs: one row per tab, in tab order, the
    /// tab in front marked, each with its connection's icon and a status dot. Cheap; called
    /// whenever a tab is added, removed, selected, renamed or connects or disconnects.
    /// </summary>
    private void RefreshSidePanel()
    {
        if (_frame == null) return;

        // Rows of tabs that are gone.
        var gone = new List<Guid>();
        for (int i = 0; i < _sideList.Children.Count; i++)
        {
            if (_sideList.Children[i] is SideNavItem shown && Guid.TryParse(shown.Key, out Guid id) && FindTabById(id) == null)
                gone.Add(id);
        }

        for (int i = 0; i < gone.Count; i++)
        {
            _sideList.Children.Remove(_sideRows[gone[i]]);
            _sideRows.Remove(gone[i]);
        }

        int connected = 0;
        int connections = 0;
        for (int i = 0; i < _tabs.Count; i++)
        {
            TabSession tab = _tabs[i];
            if (!_sideRows.TryGetValue(tab.Id, out SideNavItem? row))
            {
                row = new SideNavItem { Key = tab.Id.ToString() };
                TabSession clicked = tab;
                row.Click += (_, _) => SelectTab(clicked);
                _sideRows[tab.Id] = row;
            }

            // Tab order, also after a tab moved.
            int at = _sideList.Children.IndexOf(row);
            if (at != i)
            {
                if (at >= 0) _sideList.Children.RemoveAt(at);
                _sideList.Children.Insert(Math.Min(i, _sideList.Children.Count), row);
            }

            bool isConnection = !string.IsNullOrEmpty(tab.Host);
            if (isConnection) connections++;
            if (tab.IsConnected) connected++;

            row.Text = tab.Title;
            // A connection type with a kind in RetroFrame gets its tinted tile and icon (UI style
            // guide, item colours); the others keep a plain icon in the text colour.
            row.Kind = KindFor(tab);
            row.Icon = row.Kind == RetroFrame.Avalonia.Themes.ItemKind.None ? IconFor(tab) : string.Empty;
            row.Status = !isConnection && !tab.IsConnected ? ItemStatus.None : (tab.IsConnected ? ItemStatus.On : ItemStatus.Off);
            row.StatusText = !isConnection && !tab.IsConnected ? string.Empty : (tab.IsConnected ? "Connected" : "Not connected");
            ToolTip.SetTip(row, row.StatusText.Length == 0 ? tab.Title : tab.Title + " - " + row.StatusText);
        }

        _frame.SelectedNavKey = _activeTab?.Id.ToString();

        // Stands in for the hidden panel (clicking it opens the panel again).
        _frame.SidePanelSummary = connections == 0
            ? "No connections"
            : connected.ToString(CultureInfo.InvariantCulture) + " of " + connections.ToString(CultureInfo.InvariantCulture) + " connected";
    }

    // The tab with the id, or null when it is closed or popped out.
    private TabSession? FindTabById(Guid id)
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].Id == id) return _tabs[i];
        }

        return null;
    }

    // RetroFrame's kind for a tab, by how it connects (Telnet, SSH, 3270, serial, gateway; added
    // to RetroFrame 2 December 2026). None for the welcome tab, the OPCOM simulator and the line
    // printer, which have no kind.
    private static RetroFrame.Avalonia.Themes.ItemKind KindFor(TabSession tab)
    {
        if (string.IsNullOrEmpty(tab.Host) && !tab.IsConnected)
            return RetroFrame.Avalonia.Themes.ItemKind.None;
        ConnectionFactory.ProtocolType? protocol = tab.LastConnectionParameters?.Protocol;
        return protocol.HasValue ? Helpers.ConnectionDisplayHelper.KindOf(protocol.Value) : RetroFrame.Avalonia.Themes.ItemKind.None;
    }

    // The plain line icon for a tab with no kind, drawn in the text colour.
    private static string IconFor(TabSession tab)
    {
        if (string.IsNullOrEmpty(tab.Host) && !tab.IsConnected)
            return LineIcons.Overview;

        ConnectionFactory.ProtocolType? protocol = tab.LastConnectionParameters?.Protocol;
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

    /// <summary>The frame round the main window. For tests.</summary>
    internal AppFrame? FrameForTesting => _frame;
}
