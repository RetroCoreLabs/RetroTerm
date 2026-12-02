//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;

using Dock.Model.Core;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Docking;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Tool windows dock into the main window as one unit and come out again (UI style guide
/// section 5), through ui.tool.dock and ui.tool.undock and through the shared Put back / Pop out
/// button. Until 2 December 2026 no tool could be docked.
/// </summary>
[Collection("Avalonia")]
public sealed class ToolDockingTests
{
    [AvaloniaFact]
    public async Task TheLogDocksAsOneUnitAndComesOutAgain()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "log")).Success);
            LogViewerWindow log = OnlyOwned<LogViewerWindow>(window);
            var frame = Assert.IsType<ToolFrame>(log.Content);
            Control inner = frame.Content;
            Assert.Equal(PutBackButton.PutBackText, frame.ToggleButton.Content);

            CommandResult docked = await window.RunUiCommandAsync("ui.tool.dock", "tool", "log");
            Assert.True(docked.Success, docked.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.IsToolDocked("log"));
            Assert.False(log.IsVisible);
            Assert.Null(log.Content);
            Assert.Equal(PutBackButton.PopOutText, frame.ToggleButton.Content);

            // One unit: the same content, inside the main window, beside the work area.
            RetroTermDockFactory factory = window.DockFactoryForTesting!;
            ToolDockable dockable = FindTool(factory.Root!, "log")!;
            Assert.NotNull(dockable);
            Assert.Same(frame, dockable.Frame);
            Assert.Same(inner, frame.Content);
            Assert.Same(window, global::Avalonia.Controls.TopLevel.GetTopLevel(inner));
            Assert.Single(factory.WorkDock!.VisibleDockables!);
            Assert.IsType<WorkAreaDocument>(factory.WorkDock.VisibleDockables![0]);

            // Still one copy, and the state says where it is.
            // A hidden window leaves the owner's list, so the window kept under the name is asked.
            Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "log")).Success);
            Assert.Same(log, window.FindToolWindow("log"));
            Assert.Empty(Owned<LogViewerWindow>(window));
            Assert.True(window.IsToolDocked("log"));
            Assert.Contains("tool log: docked in the main window", (await window.RunUiCommandAsync("ui.state")).Output, StringComparison.Ordinal);

            CommandResult undocked = await window.RunUiCommandAsync("ui.tool.undock", "tool", "log");
            Assert.True(undocked.Success, undocked.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.IsToolDocked("log"));
            Assert.True(log.IsVisible);
            Assert.Same(frame, log.Content);
            Assert.Same(inner, frame.Content);
            Assert.Null(FindTool(factory.Root!, "log"));
            Assert.Equal(PutBackButton.PutBackText, frame.ToggleButton.Content);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheButtonDocksAndUndocks()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            await window.RunUiCommandAsync("ui.tool.open", "tool", "protocol-monitor");
            ProtocolMonitorWindow monitor = OnlyOwned<ProtocolMonitorWindow>(window);
            var frame = Assert.IsType<ToolFrame>(monitor.Content);

            frame.ToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitFor(() => window.IsToolDocked("protocol-monitor"));
            Assert.False(monitor.IsVisible);

            frame.ToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitFor(() => !window.IsToolDocked("protocol-monitor"));
            Assert.True(monitor.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ADockedToolClosesForRealAndTheKeyboardIsKept()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            // Docking a tool that is not open opens it first.
            Assert.True((await window.RunUiCommandAsync("ui.tool.dock", "tool", "log")).Success);
            Assert.IsType<LogViewerWindow>(window.FindToolWindow("log"));
            Assert.True((await window.RunUiCommandAsync("ui.tool.close", "tool", "log")).Success);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.IsToolDocked("log"));
            Assert.Empty(Owned<LogViewerWindow>(window));
            Assert.Null(window.FindToolWindow("log"));

            // The keyboard, docked, counts as open: opening it again does not make a second one.
            Assert.True((await window.RunUiCommandAsync("ui.tool.dock", "tool", "virtual-keyboard")).Success);
            Assert.NotNull(window.FindToolWindow("virtual-keyboard"));
            Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "virtual-keyboard")).Success);
            Assert.True(window.IsToolDocked("virtual-keyboard"));
            Assert.True((await window.RunUiCommandAsync("ui.tool.close", "tool", "virtual-keyboard")).Success);
            Assert.False(window.IsToolDocked("virtual-keyboard"));
            Assert.Null(window.FindToolWindow("virtual-keyboard"));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ADockedToolIsDrawnInTheDarkAndTheLightTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "docked-log-dark", "docked-log-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1200, Height = 700 };
                window.Show();
                try
                {
                    Assert.True((await window.RunUiCommandAsync("ui.tool.dock", "tool", "log")).Success);
                    Dispatcher.UIThread.RunJobs();
                    ToolDockable dockable = FindTool(window.DockFactoryForTesting!.Root!, "log")!;
                    Assert.True(dockable.Frame.ToggleButton.IsEffectivelyVisible);
                    Assert.True(dockable.Frame.Bounds.Width > 200, "the docked log is only " + dockable.Frame.Bounds.Width + " wide");
                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                    Assert.NotNull(shot);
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

    private static async Task WaitFor(Func<bool> condition)
    {
        // The button runs the command through the registry, which finishes on the UI thread.
        DateTime until = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < until)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
        }

        Assert.True(condition());
    }

    private static ToolDockable? FindTool(IDock dock, string name)
    {
        IList<IDockable>? list = dock.VisibleDockables;
        if (list == null) return null;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is ToolDockable tool && tool.ToolName == name) return tool;
            if (list[i] is IDock child)
            {
                ToolDockable? deeper = FindTool(child, name);
                if (deeper != null) return deeper;
            }
        }

        return null;
    }

    private static List<T> Owned<T>(Window owner) where T : Window
    {
        var found = new List<T>();
        IReadOnlyList<Window> owned = owner.OwnedWindows;
        for (int i = 0; i < owned.Count; i++)
        {
            if (owned[i] is T match) found.Add(match);
        }

        return found;
    }

    private static T OnlyOwned<T>(Window owner) where T : Window => Assert.Single(Owned<T>(owner));
}
