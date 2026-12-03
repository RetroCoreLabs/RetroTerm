//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The side panel of connections (UI style guide section 2, Ronny 2 December 2026): the SAVED
/// connections, each with its kind's tile, its name and a dot lit while a tab for it is open; a
/// single click only selects it, a double click or Enter brings its tab to the front or connects
/// it in a new tab; a connection typed in and not
/// saved is only a tab. Open, a narrow strip of icons, or hidden with a summary; the
/// ui.sidepanel command, the View menu and Ctrl+B move between them; it starts open.
/// </summary>
[Collection("Avalonia")]
public sealed class SidePanelTests
{
    // A saved-connections file of the test's own, never the user's real one: D100 (Telnet),
    // Lab (SSH) and Sim (the OPCOM simulator, which runs inside RetroTerm, so connecting it needs
    // no network).
    internal static async Task<string> SavedConnectionsFileAsync()
    {
        string path = Path.Combine(Path.GetTempPath(), "RetroTermSidePanel-" + System.Guid.NewGuid().ToString("N") + ".json");
        var configs = new ConfigurationManager(path);
        await configs.AddAsync(new HostConfiguration { Name = "D100", Host = "d100", Port = 9010, Protocol = "Telnet" });
        await configs.AddAsync(new HostConfiguration { Name = "Lab", Host = "lab", Port = 22, Protocol = "SSH" });
        await configs.AddAsync(new HostConfiguration { Name = "Sim", Host = string.Empty, Protocol = "OpcomSimulator" });
        return path;
    }

    // A tab that came from a saved connection, as ToConnectionParameters marks it.
    private static TabSession TabFor(MainWindow window, string savedName, string host)
    {
        TabSession tab = window.AddTabForTesting(host, "VT100");
        tab.LastConnectionParameters = new ConnectionFactory.ConnectionParameters { Host = host, ConnectionName = savedName };
        return tab;
    }

    [AvaloniaFact]
    public async Task EverySavedConnectionHasARowLitWhileItsTabIsOpen()
    {
        string path = await SavedConnectionsFileAsync();
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();
            Dispatcher.UIThread.RunJobs();
            AppFrame frame = window.FrameForTesting!;
            Assert.Equal(SidePanelState.Open, frame.SidePanelState);

            // The saved connections, in order, none open; the welcome tab has no row.
            IReadOnlyList<SideNavItem> rows = window.SidePanelRowsForTesting;
            Assert.Equal(3, rows.Count);
            Assert.Equal("D100", rows[0].Text);
            Assert.Equal("Lab", rows[1].Text);
            Assert.Equal("Sim", rows[2].Text);
            Assert.Equal(RetroFrame.Avalonia.Themes.ItemKind.Telnet, rows[0].Kind);
            Assert.Equal(RetroFrame.Avalonia.Themes.ItemKind.Ssh, rows[1].Kind);
            for (int i = 0; i < rows.Count; i++) Assert.Equal(ItemStatus.Off, rows[i].Status);

            // D100 open and connected, Lab open but not connected (any case of the name), and a
            // connection typed in that is not saved: it gets no row.
            TabSession d100 = TabFor(window, "D100", "d100:9010");
            await d100.Session.ConnectAsync(new InMemoryConnection());
            TabSession lab = TabFor(window, "lab", "lab:22");
            window.AddTabForTesting("adhoc:23", "VT100");
            window.SelectTabForTesting(d100);
            Dispatcher.UIThread.RunJobs();

            rows = window.SidePanelRowsForTesting;
            Assert.Equal(3, rows.Count);
            Assert.Equal(ItemStatus.On, rows[0].Status);
            Assert.True(rows[0].IsSelected, "the row of the tab in front is not marked");
            Assert.Equal(ItemStatus.Warning, rows[1].Status);
            Assert.Equal(ItemStatus.Off, rows[2].Status);
            Assert.Equal("1 of 3 connected", frame.SidePanelSummary);

            // A single click selects the row and, when a tab is open for it, brings that tab to
            // the front; on one that is not open it only selects and connects nothing (Ronny,
            // 3 December 2026).
            int tabsBeforeClick = window.TabCountForTesting;
            rows[1].RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.SidePanelRowsForTesting[1].IsSelected, "the clicked row is not selected");
            Assert.False(window.SidePanelRowsForTesting[0].IsSelected);
            Assert.Same(lab, window.ActiveTabForTesting);
            Assert.Equal(tabsBeforeClick, window.TabCountForTesting);
            rows[2].RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.SidePanelRowsForTesting[2].IsSelected);
            Assert.Equal(ItemStatus.Off, window.SidePanelRowsForTesting[2].Status);
            Assert.Equal(tabsBeforeClick, window.TabCountForTesting);
            Assert.Same(lab, window.ActiveTabForTesting);

            // A refresh (a dot changing) keeps the user's pick; the front tab changing picks its row.
            window.SelectTabForTesting(d100);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.SidePanelRowsForTesting[0].IsSelected, "the front tab's row is not selected");

            // ui.connection.open does the same, and refuses a name that is not saved.
            CommandResult again = await window.RunUiCommandAsync("ui.connection.open", "name", "d100");
            Assert.True(again.Success, again.Error);
            Assert.True(window.SidePanelRowsForTesting[0].IsSelected);
            Assert.False((await window.RunUiCommandAsync("ui.connection.open", "name", "nowhere")).Success);

            // One that is not open connects in a new tab, and its dot lights.
            int tabsBefore = window.TabCountForTesting;
            CommandResult opened = await window.RunUiCommandAsync("ui.connection.open", "name", "Sim");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabsBefore + 1, window.TabCountForTesting);
            Assert.NotEqual(ItemStatus.Off, window.SidePanelRowsForTesting[2].Status);
            Assert.True(window.SidePanelRowsForTesting[2].IsSelected, "the new tab is not in front");

            // Closing a tab puts its dot out.
            window.CloseTabForTesting(lab);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ItemStatus.Off, window.SidePanelRowsForTesting[1].Status);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    // UI style guide section 14: the side panel is RetroFrame's SideMenu part, not an own copy,
    // and the rows are inside it.
    [AvaloniaFact]
    public async Task TheSidePanelIsRetroFramesSideMenu()
    {
        string path = await SavedConnectionsFileAsync();
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();
            Dispatcher.UIThread.RunJobs();
            SideMenu? menu = window.FrameForTesting!.SidePanel as SideMenu;
            Assert.NotNull(menu);
            Assert.False(menu!.ShowFilter);
            var rows = menu.Rows as Panel;
            Assert.NotNull(rows);
            Assert.Equal(3, rows!.Children.Count);
            Assert.Same(window.SidePanelRowsForTesting[0], rows.Children[0]);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    // UI style guide section 3, starting a thing from the side panel (Ronny, 2 December 2026):
    // double click or Enter opens a saved connection that is not open and brings it to the front
    // when it is, never a second one; another session comes only from the row's right-click
    // menu, which the keyboard opens too (Shift+F10), and from ui.connection.another.
    [AvaloniaFact]
    public async Task DoubleClickAndEnterNeverOpenASecondOneTheRowMenuDoes()
    {
        string path = await SavedConnectionsFileAsync();
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();
            Dispatcher.UIThread.RunJobs();
            window.ReleaseKeyboard();
            SideNavItem sim = window.SidePanelRowsForTesting[2];
            Assert.Equal("Sim", sim.Text);
            // Double click and Enter go through RetroFrame's StartCommand (ui.connection.open).
            Assert.NotNull(sim.StartCommand);
            int tabs = window.TabCountForTesting;

            // A real double click with the mouse on Sim, which is not open: ONE session of it.
            global::Avalonia.Point middle = global::Avalonia.VisualExtensions.TranslatePoint(sim, new global::Avalonia.Point(sim.Bounds.Width / 2, sim.Bounds.Height / 2), window)!.Value;
            for (int click = 0; click < 2; click++)
            {
                window.MouseDown(middle, MouseButton.Left, RawInputModifiers.None);
                window.MouseUp(middle, MouseButton.Left, RawInputModifiers.None);
                await Task.Yield();
                Dispatcher.UIThread.RunJobs();
            }

            // Sim opens in the empty Welcome tab that was in front, as every connect does, so
            // the count does not grow - and the second click did not open a second one.
            Assert.Equal(tabs, window.TabCountForTesting);
            Assert.NotEqual(ItemStatus.Off, window.SidePanelRowsForTesting[2].Status);
            Assert.True(window.SidePanelRowsForTesting[2].IsSelected, "Sim's tab is not in front");

            // Another tab in front, then Enter on the Sim row: its tab comes back, no new one.
            TabSession other = TabFor(window, "D100", "d100:9010");
            window.SelectTabForTesting(other);
            Dispatcher.UIThread.RunJobs();
            tabs = window.TabCountForTesting;
            Assert.False(window.SidePanelRowsForTesting[2].IsSelected);
            // Connecting gave the keyboard to the terminal; take it back for the side panel.
            window.ReleaseKeyboard();
            sim.Focus();
            Assert.True(sim.IsFocused, "the row did not take the focus");
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabs, window.TabCountForTesting);
            Assert.True(window.SidePanelRowsForTesting[2].IsSelected, "Enter did not bring the open tab to the front");

            // Shift+F10 opens the row's menu: "Connect" and "Edit settings...", nothing else
            // (Ronny 3 December 2026), both RetroFrame's entries: its start entry named "Connect"
            // and its "Edit settings...". Connect on Sim, which is open, makes a second session
            // through ui.connection.another.
            Assert.Equal("Connect", sim.StartAnotherText);
            Assert.NotNull(sim.StartAnotherCommand);
            Assert.NotNull(sim.EditSettingsCommand);
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            window.ReleaseKeyboard();
            sim.Focus();
            Assert.True(sim.IsFocused, "the row did not take the focus");
            window.KeyPressQwerty(PhysicalKey.F10, RawInputModifiers.Shift);
            Dispatcher.UIThread.RunJobs();
            ContextMenu menu = sim.ContextMenu!;
            Assert.True(menu.IsOpen, "Shift+F10 did not open the row's menu");
            Assert.Equal(2, menu.Items.Count);
            MenuItem connect = Assert.IsType<MenuItem>(menu.Items[0]);
            MenuItem edit = Assert.IsType<MenuItem>(menu.Items[1]);
            Assert.Equal("Connect", connect.Header);
            Assert.Equal("Edit settings...", edit.Header);
            connect.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            menu.Close();
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabs + 1, window.TabCountForTesting);

            // Edit settings... opens Manage Connections with Sim chosen (ui.connection.edit).
            edit.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            for (int wait = 0; wait < 500 && window.ManageConnectionsForTesting == null; wait++)
            {
                await Task.Delay(10);
                Dispatcher.UIThread.RunJobs();
            }

            ManageConnectionsWindow? manager = window.ManageConnectionsForTesting;
            Assert.NotNull(manager);
            Assert.Equal(sim.Key, manager!.SelectedConnectionIdForTesting);
            manager.Close();
            Dispatcher.UIThread.RunJobs();
            Assert.False((await window.RunUiCommandAsync("ui.connection.edit", "name", "nowhere")).Success);

            // The same as a named command, and a name that is not saved is refused.
            CommandResult third = await window.RunUiCommandAsync("ui.connection.another", "name", "sim");
            Assert.True(third.Success, third.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabs + 2, window.TabCountForTesting);
            Assert.False((await window.RunUiCommandAsync("ui.connection.another", "name", "nowhere")).Success);

            // Connect on Lab, which is not open, connects it in a new tab.
            int beforeLab = window.TabCountForTesting;
            SideNavItem labRow = window.SidePanelRowsForTesting[1];
            Assert.Equal(ItemStatus.Off, labRow.Status);
            MenuItem labConnect = Assert.IsType<MenuItem>(labRow.ContextMenu!.Items[0]);
            labConnect.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(beforeLab + 1, window.TabCountForTesting);
            Assert.NotEqual(ItemStatus.Off, window.SidePanelRowsForTesting[1].Status);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task TheCommandTheMenuAndCtrlBMoveBetweenTheThreeStates()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            AppFrame frame = window.FrameForTesting!;

            CommandResult result = await window.RunUiCommandAsync("ui.sidepanel", "state", "narrow");
            Assert.True(result.Success, result.Error);
            Assert.Equal(SidePanelState.Narrow, frame.SidePanelState);
            Assert.True(window.FindControl<MenuItem>("SidePanelNarrowMenuItem")!.IsChecked);
            Assert.False(window.FindControl<MenuItem>("SidePanelOpenMenuItem")!.IsChecked);

            window.FindControl<MenuItem>("SidePanelHiddenMenuItem")!.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SidePanelState.Hidden, frame.SidePanelState);

            // Ctrl+B with RetroTerm holding the keyboard: the next state, open.
            window.ReleaseKeyboard();
            window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SidePanelState.Open, frame.SidePanelState);

            Assert.False((await window.RunUiCommandAsync("ui.sidepanel", "state", "sideways")).Success);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheSidePanelIsDrawnOpenAndAsAStripInTheDarkAndTheLightTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "dark", "light" };
        string path = await SavedConnectionsFileAsync();
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1000, Height = 420 };
                window.Show();
                try
                {
                    await window.LoadSavedConnectionsForTesting();
                    TabSession tab = TabFor(window, "D100", "d100:9010");
                    await tab.Session.ConnectAsync(new InMemoryConnection());
                    TabFor(window, "Lab", "lab:22");
                    window.SelectTabForTesting(tab);
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot open = RenderedScreenshot.CaptureWindow(window, "side-panel-open-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(open);

                    // The row's right-click menu: Connect and Edit settings....
                    SideNavItem d100Row = window.SidePanelRowsForTesting[0];
                    d100Row.ContextMenu!.Open(d100Row);
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot menu = RenderedScreenshot.CaptureWindow(window, "side-panel-row-menu-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(menu);
                    d100Row.ContextMenu.Close();
                    Dispatcher.UIThread.RunJobs();

                    window.FrameForTesting!.SidePanelState = SidePanelState.Narrow;
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot strip = RenderedScreenshot.CaptureWindow(window, "side-panel-strip-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(strip);
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }
}
