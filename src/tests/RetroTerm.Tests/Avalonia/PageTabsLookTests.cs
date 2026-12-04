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

    [AvaloniaFact]
    public void TheTabStyleIsSavedAndLoadedAndTheStripFollowsIt()
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTabStyle-" + System.Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = file;
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(ThemeManager.Instance.OneLineTabs, "two-line tabs are not the default");
            Assert.Equal(TabLook.TwoLines, window.PageTabsForTesting!.Look);

            // Chosen: the strip follows at once.
            ThemeManager.Instance.OneLineTabs = true;
            Assert.Equal(TabLook.Card, window.PageTabsForTesting.Look);

            // Saved and read back.
            ThemeManager.Instance.SavePreferences();
            Assert.Contains("tab-style=one-line", System.IO.File.ReadAllText(file), System.StringComparison.Ordinal);
            ThemeManager.Instance.OneLineTabs = false;
            Assert.Equal(TabLook.TwoLines, window.PageTabsForTesting.Look);
            ThemeManager.Instance.LoadPreferencesForTesting();
            Assert.True(ThemeManager.Instance.OneLineTabs);
            Assert.Equal(TabLook.Card, window.PageTabsForTesting.Look);
        }
        finally
        {
            ThemeManager.Instance.OneLineTabs = false;
            window.Close();
            ThemeManager.PreferencesPathForTesting = TestApp.PreferencesFile;
            System.IO.File.Delete(file);
        }
    }

    [AvaloniaFact]
    public async Task TheSettingsPageOffersTheTabStyleAndSaveAppliesIt()
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTabStyle-" + System.Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = file;
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();
            ComboBox combo = window.SettingsViewForTesting!.FindControl<ComboBox>("TabStyleCombo")!;
            Assert.NotNull(combo);
            Assert.Equal(0, combo.SelectedIndex);
            Assert.Equal(2, combo.ItemCount);

            combo.SelectedIndex = 1;
            CommandResult saved = await window.RunUiCommandAsync("ui.settings.save");
            Assert.True(saved.Success, saved.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.True(ThemeManager.Instance.OneLineTabs);
            Assert.Equal(TabLook.Card, window.PageTabsForTesting!.Look);
        }
        finally
        {
            ThemeManager.Instance.OneLineTabs = false;
            window.Close();
            ThemeManager.PreferencesPathForTesting = TestApp.PreferencesFile;
            System.IO.File.Delete(file);
        }
    }
}
