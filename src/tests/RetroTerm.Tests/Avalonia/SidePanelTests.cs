//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The side panel of connections (UI style guide section 2, Ronny 2 December 2026): one row per
/// tab with its icon, name and status dot; open, a narrow strip of icons, or hidden with a summary;
/// the ui.sidepanel command, the View menu and Ctrl+B move between them; it starts open.
/// </summary>
[Collection("Avalonia")]
public sealed class SidePanelTests
{
    [AvaloniaFact]
    public async Task EveryTabHasARowWithItsNameAndStatus()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            AppFrame frame = window.FrameForTesting!;
            Assert.Equal(SidePanelState.Open, frame.SidePanelState);

            // The welcome tab is called Welcome, not the app name, and has no status dot.
            IReadOnlyList<SideNavItem> rows = window.SidePanelRowsForTesting;
            Assert.Single(rows);
            Assert.Equal("Welcome", rows[0].Text);
            Assert.Equal(ItemStatus.None, rows[0].Status);

            TabSession first = window.AddTabForTesting("d100:9010", "TDV2200");
            await first.Session.ConnectAsync(new InMemoryConnection());
            TabSession second = window.AddTabForTesting("d102:9102", "VT100");
            window.SelectTabForTesting(first);
            Dispatcher.UIThread.RunJobs();

            rows = window.SidePanelRowsForTesting;
            Assert.Equal(3, rows.Count);
            Assert.Equal(first.Title, rows[1].Text);
            Assert.Equal(ItemStatus.On, rows[1].Status);
            Assert.True(rows[1].IsSelected, "the tab in front is not marked");
            Assert.Equal(second.Title, rows[2].Text);
            Assert.Equal(ItemStatus.Off, rows[2].Status);
            Assert.False(rows[2].IsSelected);

            // A click on a row brings its tab to the front.
            rows[2].RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.SidePanelRowsForTesting[2].IsSelected, "clicking the row did not select its tab");

            // Closing a tab takes its row away.
            window.CloseTabForTesting(second);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, window.SidePanelRowsForTesting.Count);
            Assert.Equal("1 of 1 connected", frame.SidePanelSummary);
        }
        finally
        {
            window.Close();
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
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1000, Height = 420 };
                window.Show();
                try
                {
                    TabSession tab = window.AddTabForTesting("d100:9010", "TDV2200");
                    await tab.Session.ConnectAsync(new InMemoryConnection());
                    window.AddTabForTesting("tk5:3270", "VT220");
                    window.SelectTabForTesting(tab);
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot open = RenderedScreenshot.CaptureWindow(window, "side-panel-open-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(open);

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
        }
    }
}
