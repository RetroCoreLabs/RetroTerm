//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The one shared Put back button (UI style guide section 5, Ronny 2 December 2026): a popped-out
/// tab has it, and it puts the tab back into the main window with its connection untouched; the
/// same goes through ui.tab.putback.
/// </summary>
[Collection("Avalonia")]
public class PutBackButtonTests
{
    [AvaloniaFact]
    public async Task APoppedOutTabHasThePutBackButtonAndItPutsTheTabBackStillConnected()
    {
        var window = new MainWindow();
        window.Show();
        TabSession tab = window.AddTabForTesting("localhost:23");
        var connection = new InMemoryConnection();
        await tab.Session.ConnectAsync(connection);

        TerminalPopoutWindow popout = window.PopOutTabForTesting(tab);
        Assert.False(window.HasTabForTesting(tab));
        Assert.NotNull(popout.PutBackButton);
        Assert.True(popout.PutBackButton!.IsInOwnWindow);
        Assert.True(popout.PutBackButton.IsEffectivelyVisible);
        // An icon, no words (UI style guide section 5): the tooltip says what it does.
        Assert.False(popout.PutBackButton.Content is string, "the back button still has words");
        Assert.Equal(RetroFrame.Avalonia.Controls.PopOutButton.BackTip, ToolTip.GetTip(popout.PutBackButton));

        popout.PutBackButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await window.RunUiCommandAsync("ui.state");

        Assert.True(window.HasTabForTesting(tab));
        Assert.Equal(0, window.PopoutCountForTesting);
        Assert.True(popout.IsHandedBack);
        Assert.True(tab.IsConnected);
        Assert.NotNull(tab.Control.Parent);

        window.Close();
    }

    [AvaloniaFact]
    public async Task UiTabPutbackPutsTheOnlyPoppedOutTabBack()
    {
        var window = new MainWindow();
        window.Show();
        TabSession tab = window.AddTabForTesting("putback-host");
        window.PopOutTabForTesting(tab);

        CommandResult result = await window.RunUiCommandAsync("ui.tab.putback");

        Assert.True(result.Success, result.Error);
        Assert.True(window.HasTabForTesting(tab));
        Assert.Equal(0, window.PopoutCountForTesting);
        window.Close();
    }

    [AvaloniaFact]
    public async Task UiTabPutbackWithNothingPoppedOutSaysSo()
    {
        var window = new MainWindow();
        window.Show();

        CommandResult result = await window.RunUiCommandAsync("ui.tab.putback");

        Assert.False(result.Success);
        Assert.Contains("no tab is popped out", result.Error);
        window.Close();
    }

    [AvaloniaFact]
    public void TheToolFrameUsesTheSameButton()
    {
        var frame = new ToolFrame(new TextBlock(), () => { }, () => { });
        Assert.IsType<RetroFrame.Avalonia.Controls.PopOutButton>(frame.ToggleButton);
        Assert.True(frame.ToggleButton.IsInOwnWindow);
        frame.IsDocked = true;
        Assert.False(frame.ToggleButton.IsInOwnWindow);
        Assert.Equal(RetroFrame.Avalonia.Controls.PopOutButton.OpenTip, ToolTip.GetTip(frame.ToggleButton));
    }
}
