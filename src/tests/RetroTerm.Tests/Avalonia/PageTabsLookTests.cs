//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Two-line tabs with an icon (UI style guide section 1, Ronny 4 December 2026): every tab in the
/// strip has an icon for its kind of connection, the same as the side panel's, and a second line
/// with its state in plain words that follows the connection live. The Settings tab has the gear
/// and says "Unsaved changes" while it has some. The right-click menu comes through PageTabs'
/// TabMenuOpening (checked in PageTabsWiringTests, with the pictures of a strip holding every
/// kind of tab).
/// </summary>
[Collection("Avalonia")]
public sealed class PageTabsLookTests
{
    private static ConnectionFactory.ConnectionParameters Net(ConnectionFactory.ProtocolType protocol, string host, int port, string emulator = "VT100")
        => new ConnectionFactory.ConnectionParameters { Protocol = protocol, Host = host, Port = port, EmulatorType = emulator };

    [Fact]
    public void EachKindOfTabHasTheSidePanelsIcon()
    {
        Assert.Equal(LineIcons.Prompt, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.Telnet, "VT100"));
        Assert.Equal(LineIcons.Key, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.SSH, "VT100"));
        Assert.Equal(LineIcons.BlockTerminal, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2"));
        Assert.Equal(LineIcons.Page, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.TN3270, ConnectionFactory.Ibm3287));
        Assert.Equal(LineIcons.SerialPort, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.Serial, "TDV2200"));
        Assert.Equal(LineIcons.Gateway, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.Gateway, "TDV2200"));
        Assert.Equal(LineIcons.Pulse, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.OpcomSimulator, "VT100"));
        Assert.Equal(LineIcons.Page, MainWindow.TabIconFor(ConnectionFactory.ProtocolType.LinePrinter, "VT100"));
        Assert.Equal(LineIcons.HomeComputer, MainWindow.TabIconFor(null, "VT100"));
    }

    [Fact]
    public void TheSecondLineSaysTheStateInPlainWords()
    {
        var telnet = Net(ConnectionFactory.ProtocolType.Telnet, "nd100", 9010);
        Assert.Equal("Connected, nd100:9010", MainWindow.TabDetailFor(ConnectionStatus.Connected, true, telnet));
        Assert.Equal("Connecting..., nd100:9010", MainWindow.TabDetailFor(ConnectionStatus.Connecting, false, telnet));
        Assert.Equal("Disconnected, nd100:9010", MainWindow.TabDetailFor(ConnectionStatus.Disconnected, false, telnet));
        Assert.Equal("Connection failed, nd100:9010", MainWindow.TabDetailFor(ConnectionStatus.Error, false, telnet));

        var serial = new ConnectionFactory.ConnectionParameters { Protocol = ConnectionFactory.ProtocolType.Serial, PortName = "COM11", BaudRate = 9600 };
        Assert.Equal("Connected, COM11 9600", MainWindow.TabDetailFor(ConnectionStatus.Connected, true, serial));

        // The welcome tab, never connected: one line only.
        Assert.Null(MainWindow.TabDetailFor(ConnectionStatus.Disconnected, false, null));
    }

    /// <summary>
    /// One tab list at the end of the row, not two (Ronny, 10 December 2026): the strip's own arrow,
    /// which lists only docked tabs, is off; RetroTerm's list, which has popped-out windows too, stays.
    /// </summary>
    [AvaloniaFact]
    public void TheRowHasOneTabListButton()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.FindPageTabsPart<Button>("TabList")!.IsVisible, "the strip's own arrow is still shown");
            Assert.True(window.FindPageTabsPart<Control>("TabListButton")!.IsVisible, "RetroTerm's list button is gone");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void EveryTabShowsAnIconAndTheWelcomeTabHasOneLine()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            TabSession welcome = window.ActiveTabForTesting!;
            string key = MainWindow.PageTabKey(welcome);
            Assert.True(window.FindPageTabsPart<ContentControl>("TabIcon_" + key)!.IsVisible, "the welcome tab has no icon");
            Assert.False(window.FindPageTabsPart<TextBlock>("TabDetail_" + key)!.IsVisible, "the welcome tab has a second line");

            TabSession ssh = window.AddTabForTesting("vax");
            ssh.LastConnectionParameters = Net(ConnectionFactory.ProtocolType.SSH, "vax", 22);
            ssh.NotifyTitleChanged();
            Dispatcher.UIThread.RunJobs();
            string sshKey = MainWindow.PageTabKey(ssh);
            ContentControl icon = window.FindPageTabsPart<ContentControl>("TabIcon_" + sshKey)!;
            Assert.True(icon.IsVisible);
            Assert.Equal(LineIcons.Key, ((global::Avalonia.Controls.Shapes.Path)icon.Content!).Tag);
            Assert.Equal("Disconnected, vax:22", window.FindPageTabsPart<TextBlock>("TabDetail_" + sshKey)!.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheSecondLineAndTheTitleFollowTheConnection()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession tab = window.AddTabForTesting("nd100");
            tab.LastConnectionParameters = Net(ConnectionFactory.ProtocolType.Telnet, "nd100", 9010);
            tab.NotifyTitleChanged();
            Dispatcher.UIThread.RunJobs();
            string key = MainWindow.PageTabKey(tab);
            TextBlock detail = window.FindPageTabsPart<TextBlock>("TabDetail_" + key)!;
            Assert.Equal("Disconnected, nd100:9010", detail.Text);

            var connection = new InMemoryConnection();
            await tab.Session.ConnectAsync(connection);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Connected, nd100:9010", detail.Text);
            Assert.True(window.FindPageTabsPart<Ellipse>("TabDot_" + key)!.IsVisible, "the status dot is gone");

            connection.SimulateRemoteDrop();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Disconnected, nd100:9010", detail.Text);

            tab.Host = "nd100-renamed";
            tab.NotifyTitleChanged();
            Dispatcher.UIThread.RunJobs();
            Button pick = window.FindPageTabsPart<Button>("TabTitle_" + key)!;
            Assert.Equal(tab.Title, window.TabHeaderTextForTesting(window.TabCountForTesting - 1));
            Assert.Equal(tab.Title, ToolTip.GetTip(pick));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheSettingsTabHasTheGearAndSaysWhenItHasUnsavedChanges()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();

            ContentControl icon = window.FindPageTabsPart<ContentControl>("TabIcon_" + MainWindow.SettingsTabKey)!;
            Assert.True(icon.IsVisible, "the Settings tab has no gear");
            Assert.Equal(LineIcons.Gear, ((global::Avalonia.Controls.Shapes.Path)icon.Content!).Tag);
            TextBlock detail = window.FindPageTabsPart<TextBlock>("TabDetail_" + MainWindow.SettingsTabKey)!;
            Assert.False(detail.IsVisible, "a Settings tab with nothing changed has a second line");

            window.MarkSettingsChangedForTesting();
            Dispatcher.UIThread.RunJobs();
            Assert.True(detail.IsVisible);
            Assert.Equal("Unsaved changes", detail.Text);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// RetroTerm uses the shared Tab style (Ronny, 4 December 2026): it never sets the strip's
    /// look itself, so the strip follows RetroFrame's setting live, and ui.tabs.style sets it.
    /// </summary>
    [AvaloniaFact]
    public async Task TheStripFollowsTheSharedTabStyleAndUiTabsStyleSetsIt()
    {
        var themes = RetroFrame.Avalonia.Themes.ThemeManager.Instance;
        themes.SetTabLook(TabLook.TwoLines, persist: false);
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(TabLook.TwoLines, window.PageTabsForTesting!.Look);

            // Changed in the shared setting: the strip follows at once.
            themes.SetTabLook(TabLook.Card, persist: false);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(TabLook.Card, window.PageTabsForTesting.Look);
            themes.SetTabLook(TabLook.TwoLines, persist: false);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(TabLook.TwoLines, window.PageTabsForTesting.Look);

            // The command sets it too, and refuses what it does not know.
            CommandResult card = await window.RunUiCommandAsync("ui.tabs.style", "style", "card");
            Assert.True(card.Success, card.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(TabLook.Card, themes.TabLook);
            Assert.Equal(TabLook.Card, window.PageTabsForTesting.Look);
            Assert.False((await window.RunUiCommandAsync("ui.tabs.style", "style", "sideways")).Success);
        }
        finally
        {
            themes.SetTabLook(TabLook.TwoLines, persist: false);
            window.Close();
        }
    }

    /// <summary>
    /// The shared Tab style's picture choices in Settings, Appearance run ui.tabs.style, and
    /// RetroTerm's own Tab style card is gone.
    /// </summary>
    [AvaloniaFact]
    public async Task TheSettingsPageOffersTheSharedTabStyleThroughTheCommand()
    {
        var themes = RetroFrame.Avalonia.Themes.ThemeManager.Instance;
        themes.SetTabLook(TabLook.TwoLines, persist: false);
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(window.SettingsViewForTesting!.FindControl<ComboBox>("TabStyleCombo"));
            Assert.NotNull(window.SettingsViewForTesting!.SettingsPage.TabLookChoices.PickTabLook);

            window.SettingsViewForTesting!.SettingsPage.TabLookChoices.PickTabLook!(TabLook.Card);
            for (int i = 0; i < 20 && themes.TabLook != TabLook.Card; i++)
            {
                await Task.Yield();
                Dispatcher.UIThread.RunJobs();
            }

            Assert.Equal(TabLook.Card, themes.TabLook);
            Assert.Equal(TabLook.Card, window.PageTabsForTesting!.Look);
        }
        finally
        {
            themes.SetTabLook(TabLook.TwoLines, persist: false);
            window.Close();
        }
    }
}
