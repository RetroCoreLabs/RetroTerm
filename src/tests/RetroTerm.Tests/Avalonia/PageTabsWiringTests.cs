//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The tab strip is RetroFrame's PageTabs (4 December 2026, MainWindow.PageTabs.cs). These tests
/// drive the strip's own parts and check the window follows: the tab order, the title, the
/// status dot, choosing, closing, popping out by dragging, the right-click menu and the
/// all-sessions list in Tools. Two pictures of the main window with more tabs than fit, in the
/// dark and the light theme.
/// </summary>
[Collection("Avalonia")]
public sealed class PageTabsWiringTests
{
    [Fact]
    public void TheStatusDotFollowsTheConnectionState()
    {
        Assert.Equal(ItemStatus.On, MainWindow.TabDotFor(ConnectionStatus.Connected));
        Assert.Equal(ItemStatus.Warning, MainWindow.TabDotFor(ConnectionStatus.Connecting));
        Assert.Equal(ItemStatus.Warning, MainWindow.TabDotFor(ConnectionStatus.Disconnecting));
        Assert.Equal(ItemStatus.Fault, MainWindow.TabDotFor(ConnectionStatus.Error));
        Assert.Equal(ItemStatus.None, MainWindow.TabDotFor(ConnectionStatus.Disconnected));
    }

    [AvaloniaFact]
    public void EveryTabIsInTheStripInOrderWithItsTitleAndNoDotWhileNotConnected()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession first = window.AddTabForTesting("alpha:23");
            TabSession second = window.AddTabForTesting("beta:23");
            Dispatcher.UIThread.RunJobs();

            PageTabs strip = window.PageTabsForTesting!;
            Assert.Equal(window.TabCountForTesting, strip.Count);
            int n = strip.Count;
            Assert.Equal(MainWindow.PageTabKey(first), strip.Keys[n - 2]);
            Assert.Equal(MainWindow.PageTabKey(second), strip.Keys[n - 1]);
            Assert.Equal("alpha:23 (VT100)", window.TabHeaderTextForTesting(n - 2));

            // The last one added is in front, in the strip and in the window.
            Assert.Equal(MainWindow.PageTabKey(second), strip.SelectedKey);
            Assert.Same(second, window.ActiveTabForTesting);

            // Not connected: no dot.
            Ellipse dot = window.FindPageTabsPart<Ellipse>("TabDot_" + MainWindow.PageTabKey(first))!;
            Assert.False(dot.IsVisible, "a tab that is not connected shows a status dot");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ANewTitleIsWrittenIntoTheStrip()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession tab = window.AddTabForTesting("alpha:23");
            Dispatcher.UIThread.RunJobs();

            tab.Host = "renamed:23";
            tab.NotifyTitleChanged();
            Dispatcher.UIThread.RunJobs();

            string key = MainWindow.PageTabKey(tab);
            Button pick = window.FindPageTabsPart<Button>("TabTitle_" + key)!;
            Assert.Equal(tab.Title, ((TextBlock)pick.Content!).Text);
            Assert.Equal(tab.Title, ToolTip.GetTip(pick));
            Assert.EndsWith(tab.Title, window.TabCloseButtonForTesting(tab)!.Title);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ClickingATabTitleBringsThatTerminalToTheFront()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession first = window.AddTabForTesting("alpha:23");
            TabSession second = window.AddTabForTesting("beta:23");
            Dispatcher.UIThread.RunJobs();
            Assert.Same(second, window.ActiveTabForTesting);

            Button pick = window.FindPageTabsPart<Button>("TabTitle_" + MainWindow.PageTabKey(first))!;
            pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.Same(first, window.ActiveTabForTesting);
            Assert.Equal(MainWindow.PageTabKey(first), window.PageTabsForTesting!.SelectedKey);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ClosingTheLastTabInTheStripOpensTheWelcomeTabAsBefore()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            // Only the welcome tab is open; closing it from the strip runs the window's own close,
            // which opens a fresh welcome tab rather than leaving the strip empty.
            Assert.Equal(1, window.TabCountForTesting);
            TabSession welcome = window.ActiveTabForTesting!;
            window.TabCloseButtonForTesting(welcome)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, window.TabCountForTesting);
            Assert.Equal(1, window.PageTabsForTesting!.Count);
            Assert.NotSame(welcome, window.ActiveTabForTesting);
            Assert.Equal(MainWindow.PageTabKey(window.ActiveTabForTesting!), window.PageTabsForTesting.SelectedKey);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DraggingATabOutOfTheStripPopsItOut()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            window.AddTabForTesting("alpha:23");
            TabSession second = window.AddTabForTesting("beta:23");
            Dispatcher.UIThread.RunJobs();
            int tabs = window.TabCountForTesting;

            // What letting go of a tab dragged down out of the strip does.
            Assert.True(window.PageTabsForTesting!.RequestPopOut(MainWindow.PageTabKey(second)));
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, window.PopoutCountForTesting);
            Assert.Equal(tabs - 1, window.TabCountForTesting);
            Assert.Equal(tabs - 1, window.PageTabsForTesting.Count);

            // And it comes back as a tab.
            CommandResult back = window.PutBack(null);
            Assert.True(back.Success, back.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, window.PopoutCountForTesting);
            Assert.Equal(tabs, window.PageTabsForTesting.Count);
            Assert.Equal(MainWindow.PageTabKey(second), window.PageTabsForTesting.SelectedKey);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MovingATabInTheStripMovesItInTheWindowsTabOrder()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            window.AddTabForTesting("alpha:23");
            TabSession second = window.AddTabForTesting("beta:23");
            Dispatcher.UIThread.RunJobs();

            window.PageTabsForTesting!.Move(MainWindow.PageTabKey(second), 0);
            Dispatcher.UIThread.RunJobs();

            // Ctrl+Tab, the side panel and ui.tab.switch by number read this order.
            Assert.Equal("beta:23 (VT100)", window.TabHeaderTextForTesting(0));
            var sessions = window.EnumerateOpenSessions();
            Assert.Same(second, sessions[0].Tab);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void EachTabKeepsItsRightClickMenuAndTheStripKeepsTheSessionList()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession tab = window.AddTabForTesting("alpha:23");
            Dispatcher.UIThread.RunJobs();

            Border frame = window.TabHeaderForTesting(tab)!;
            Assert.NotNull(frame.ContextMenu);
            var items = frame.ContextMenu!.Items;
            Assert.Equal("Pop Out", ((MenuItem)items[0]!).Header);
            Assert.Equal("Terminal Color", ((MenuItem)items[1]!).Header);
            Assert.Equal("Close", ((MenuItem)items[3]!).Header);
            Assert.Equal("Close All Tabs", ((MenuItem)items[4]!).Header);

            // The all-sessions list (popped-out windows too) is the framed button in Tools.
            Button list = window.FindControlForTesting<Button>("TabListButton")!;
            Assert.Same(list, window.PageTabsForTesting!.Tools);
            Assert.Equal("All open sessions", ToolTip.GetTip(list));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheSettingsTabSitsInTheStripAndStepsBackForATerminal()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession tab = window.AddTabForTesting("alpha:23");
            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(MainWindow.SettingsTabKey, window.PageTabsForTesting!.SelectedKey);

            Button pick = window.FindPageTabsPart<Button>("TabTitle_" + MainWindow.PageTabKey(tab))!;
            pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.IsSettingsShownForTesting);
            Assert.Equal(MainWindow.PageTabKey(tab), window.PageTabsForTesting.SelectedKey);

            Button settings = window.FindPageTabsPart<Button>("TabTitle_" + MainWindow.SettingsTabKey)!;
            settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.IsSettingsShownForTesting);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheStripWithMoreTabsThanFitInDarkAndLight()
    {
        var window = new MainWindow { Width = 900, Height = 420 };
        window.Show();
        try
        {
            for (int i = 0; i < 10; i++)
            {
                window.AddTabForTesting("host-" + i + ".example:23");
            }

            string[] themes = { "Dark", "Light" };
            string[] pictures = { "page-tabs-overflow-dark", "page-tabs-overflow-light" };
            for (int i = 0; i < themes.Length; i++)
            {
                CommandResult set = await window.RunUiCommandAsync("ui.theme.set", "theme", themes[i]);
                Assert.True(set.Success, set.Error);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.True(window.FindControlForTesting<Button>("TabScrollBack")!.IsVisible, "ten tabs in 900 do not overflow");
                Assert.True(window.FindControlForTesting<Button>("TabScrollOn")!.IsVisible, "ten tabs in 900 do not overflow");

                // The first capture only forces a fresh frame.
                RenderedScreenshot.CaptureWindow(window)?.Dispose();
                Dispatcher.UIThread.RunJobs();
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, pictures[i], saveZoom: 1)!;
                Assert.NotNull(shot);
            }
        }
        finally
        {
            window.Close();
            RetroTerm.Desktop.Themes.ThemeManager.Instance.ApplyTheme(RetroTerm.Desktop.Themes.BuiltInThemes.Dark, persist: false);
        }
    }
}
