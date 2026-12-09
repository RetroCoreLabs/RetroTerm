//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Quick Connect ALWAYS opens a new tab and a new connection, also to a host and port that
/// already has a tab open (Ronny, 9 December 2026). Only a SAVED connection brings its open tab
/// to the front instead; that side is held by SidePanelTests.DoubleClickAndEnterNeverOpenASecondOneTheRowMenuDoes.
/// </summary>
[Collection("Avalonia")]
public sealed class QuickConnectAlwaysNewTabTests
{
    [AvaloniaFact]
    public Task QuickConnectTwiceToTheSameTelnetHostAndPortGivesTwoTabsAndTwoConnections() => TwiceAsync("Telnet", false);

    [AvaloniaFact]
    public Task QuickConnectTwiceToTheSameTn3270HostAndPortGivesTwoTabsAndTwoConnections() => TwiceAsync("TN3270", false);

    // Connection, Quick Connect... in the menu bar - the way Ronny opened it on 9 December 2026.
    [AvaloniaFact]
    public Task QuickConnectFromTheConnectionMenuTwiceToTheSameHostAndPortGivesTwoTabs() => TwiceAsync("TN3270", true);

    // The tab in front lost its connection (the host hung up). Quick Connect used to connect
    // again IN that tab; it must open a new one and leave the dead tab where it is.
    [AvaloniaFact]
    public async Task QuickConnectWhenTheTabInFrontHasLostItsConnectionStillOpensANewTab()
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        TcpClient? first = null;
        TcpClient? second = null;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            QuickConnectWindow.ForgetLastUsed();

            first = await QuickConnectAsync(window, server, port, "Telnet", true);
            TabSession firstTab = window.ActiveTabForTesting!;
            Assert.True(firstTab.IsConnected, "the first quick connect did not connect");
            int tabsAfterFirst = window.TabCountForTesting;

            first.Close();
            var deadline = System.DateTime.UtcNow.AddSeconds(10);
            while (firstTab.IsConnected && System.DateTime.UtcNow < deadline)
            {
                Dispatcher.UIThread.RunJobs();
                await Task.Yield();
            }
            Assert.False(firstTab.IsConnected, "the first tab did not see the host hang up");
            Assert.Same(firstTab, window.ActiveTabForTesting);

            second = await QuickConnectAsync(window, server, port, "Telnet", true);
            TabSession secondTab = window.ActiveTabForTesting!;

            Assert.Equal(tabsAfterFirst + 1, window.TabCountForTesting);
            Assert.NotSame(firstTab, secondTab);
            Assert.True(secondTab.IsConnected, "the second tab is not connected");
        }
        finally
        {
            QuickConnectWindow.ForgetLastUsed();
            await window.CleanUpForExitForTesting();
            window.Close();
            first?.Close();
            second?.Close();
            server.Stop();
        }
    }

    private static async Task TwiceAsync(string protocol, bool fromConnectionMenu)
    {
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        TcpClient? first = null;
        TcpClient? second = null;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            QuickConnectWindow.ForgetLastUsed();

            first = await QuickConnectAsync(window, server, port, protocol, fromConnectionMenu);
            TabSession firstTab = window.ActiveTabForTesting!;
            Assert.True(firstTab.IsConnected, "the first quick connect did not connect");
            int tabsAfterFirst = window.TabCountForTesting;

            second = await QuickConnectAsync(window, server, port, protocol, fromConnectionMenu);
            TabSession secondTab = window.ActiveTabForTesting!;

            Assert.Equal(tabsAfterFirst + 1, window.TabCountForTesting);
            Assert.NotSame(firstTab, secondTab);
            Assert.True(firstTab.IsConnected, "the first tab lost its connection");
            Assert.True(secondTab.IsConnected, "the second tab is not connected");
        }
        finally
        {
            QuickConnectWindow.ForgetLastUsed();
            await window.CleanUpForExitForTesting();
            window.Close();
            first?.Close();
            second?.Close();
            server.Stop();
        }
    }

    // Opens Quick Connect as the + does, types 127.0.0.1:port, presses Connect and waits until the
    // server has taken the new connection and the window has finished connecting. Returns the
    // server's side of that connection. Fails if no connection arrives within ten seconds.
    private static async Task<TcpClient> QuickConnectAsync(MainWindow window, TcpListener server, int port, string protocol, bool fromConnectionMenu)
    {
        if (fromConnectionMenu)
        {
            ConnectionMenuQuickConnect(window).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        else
        {
            window.FindControlForTesting<Button>("TabNew")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        QuickConnectWindow dialog = window.LastQuickConnectDialogForTesting!;
        Assert.True(dialog.IsVisible, "Quick Connect is not shown");
        dialog.FindControl<ComboBox>("ProtocolBox")!.SelectedItem = protocol;
        Dispatcher.UIThread.RunJobs();
        dialog.FindControl<TextBox>("HostBox")!.Text = "127.0.0.1:" + port;
        Dispatcher.UIThread.RunJobs();
        int tabsBefore = window.TabCountForTesting;
        TabSession? activeBefore = window.ActiveTabForTesting;
        dialog.FindControl<Button>("ConnectBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Task<TcpClient> accept = server.AcceptTcpClientAsync();
        for (int wait = 0; wait < 1000 && !accept.IsCompleted; wait++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(accept.IsCompleted, "Quick Connect made no connection to the server");

        // The connect finishes on the UI thread after the socket is up: wait for the tab in front
        // to be a connected one that was not in front before (or the reused welcome tab).
        for (int wait = 0; wait < 1000; wait++)
        {
            TabSession? now = window.ActiveTabForTesting;
            if (now != null && now.IsConnected && (window.TabCountForTesting > tabsBefore || !ReferenceEquals(now, activeBefore) || activeBefore == null || !activeBefore.IsConnected))
            {
                break;
            }

            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }

        return await accept;
    }

    // The "Quick Connect..." item under the menu bar's "Connection" menu.
    private static MenuItem ConnectionMenuQuickConnect(MainWindow window)
    {
        var menus = new System.Collections.Generic.List<global::Avalonia.LogicalTree.ILogical>(global::Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window));
        for (int i = 0; i < menus.Count; i++)
        {
            if (menus[i] is MenuItem top && Equals(top.Header, "_Connection"))
            {
                for (int j = 0; j < top.Items.Count; j++)
                {
                    if (top.Items[j] is MenuItem item && Equals(item.Header, "_Quick Connect..."))
                    {
                        return item;
                    }
                }
            }
        }

        Assert.Fail("no Connection, Quick Connect... menu item");
        return null!;
    }
}