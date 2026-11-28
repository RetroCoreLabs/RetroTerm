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
using Avalonia.LogicalTree;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Auto resize checkbox in Manage Connections (Ronny, 24 November 2026: "for 3270, the size
/// is a setting ... we can allow auto resize, but then that is a checkbox in the connection
/// setup"): shown only for a terminal whose size the host can be told, saved with the connection,
/// and, through the tab, deciding whether a window resize reaches the host.
/// </summary>
[Collection("Avalonia")]
public class AutoResizeCheckboxTests
{
    private readonly ITestOutputHelper _output;

    public AutoResizeCheckboxTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [AvaloniaFact]
    public void TheCheckboxIsShownForAnXtermAndHiddenForA3270AndATdv()
    {
        WithWindow(window =>
        {
            window.LoadProfileForTesting(new HostConfiguration { Name = "x", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "XTERM" });
            CheckBox box = FindCheck(window, "AutoResizeCheck");
            Assert.True(box.IsVisible);
            // A connection that never said follows the window, as it did before the checkbox.
            Assert.True(box.IsChecked);
            Assert.Null(window.ProfileForTesting.ToHostConfiguration().FollowWindowSize);

            // The picture Ronny sees: the Terminal tab with the checkbox under the size box.
            var shot = RenderedScreenshot.CaptureWindow(window, "auto-resize-checkbox-xterm");
            Assert.NotNull(shot);
            using (shot!)
            {
                _output.WriteLine("saved to " + shot.SavedPath);
            }

            window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2" });
            Assert.False(box.IsVisible);

            var shot3270 = RenderedScreenshot.CaptureWindow(window, "auto-resize-checkbox-3270");
            Assert.NotNull(shot3270);
            using (shot3270!)
            {
                _output.WriteLine("saved to " + shot3270.SavedPath);
            }

            window.LoadProfileForTesting(new HostConfiguration { Name = "nd", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2200", Width = 80, Height = 25 });
            Assert.False(box.IsVisible);
        });
    }

    [AvaloniaFact]
    public void ChangingTheTerminalShowsOrHidesItAndAClickIsSaved()
    {
        WithWindow(window =>
        {
            window.LoadProfileForTesting(new HostConfiguration { Name = "x", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "VT100" });
            CheckBox box = FindCheck(window, "AutoResizeCheck");
            ComboBox terminal = FindCombo(window, "EmulatorCombo");

            box.IsChecked = false;
            HostConfiguration saved = window.ProfileForTesting.ToHostConfiguration();
            Assert.False(saved.FollowWindowSize);
            Assert.False(saved.ToConnectionParameters().FollowWindowSize);

            terminal.SelectedItem = "TDV2200";
            Assert.False(box.IsVisible);

            terminal.SelectedItem = "XTERM";
            Assert.True(box.IsVisible);
            Assert.False(box.IsChecked);

            // A saved connection with the box off loads with the box off.
            window.LoadProfileForTesting(new HostConfiguration { Name = "y", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "XTERM", FollowWindowSize = false });
            Assert.False(box.IsChecked);
            window.LoadProfileForTesting(new HostConfiguration { Name = "z", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "XTERM", FollowWindowSize = true });
            Assert.True(box.IsChecked);
        });
    }

    [AvaloniaFact]
    public async Task OnAWindowResizeTellsTheHostAndOffKeepsTheSize()
    {
        var emulator = new VT100Emulator(80, 24);
        using var session = new TerminalSession(emulator, "auto-resize");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        // The connect itself tells the host the starting size; only what follows is measured.
        connection.ResizeHistory.Clear();

        var control = new TerminalControl();
        control.SetEmulator(emulator);
        using var tab = new TabSession(session, control);

        int asked = 0;
        control.TerminalResizeRequested += (_, _) => asked++;

        // Off before the window is laid out at all: a large window asks for nothing, so neither
        // the emulator nor the host hears of it. The request is raised inside the layout pass,
        // which RunJobs runs here, so counting it needs no waiting.
        session.AutoResize = false;
        var window = new Window { Width = 1600, Height = 900, Content = control };
        try
        {
            window.Show();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, asked);
            Assert.Equal((80, 24), (emulator.Width, emulator.Height));
            Assert.Empty(connection.ResizeHistory);

            // On (as CONNECT sets it, on the session): the next layout asks, the emulator takes
            // the size and the host is told that same size. Waited for on the connection's own
            // signal.
            var told = new TaskCompletionSource<(int, int)>(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.Resized += (columns, rows) => told.TrySetResult((columns, rows));
            session.AutoResize = true;
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(asked > 0, "the layout asked for no new size");
            (int Columns, int Rows) hostSize = await told.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal((emulator.Width, emulator.Height), hostSize);
            Assert.NotEqual((80, 24), hostSize);
        }
        finally
        {
            window.Close();
        }

        await session.DisconnectAsync();
    }

    private static void WithWindow(Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermAutoResize-" + Guid.NewGuid().ToString("N") + ".json");
        var window = new ManageConnectionsWindow(new ConfigurationManager(path));
        try
        {
            window.ShowTerminalTabForTesting();
            window.Show();
            test(window);
        }
        finally
        {
            window.Close();
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }

    private static CheckBox FindCheck(ManageConnectionsWindow window, string name)
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is CheckBox box && box.Name == name)
            {
                return box;
            }
        }

        throw new Xunit.Sdk.XunitException("no CheckBox named " + name);
    }

    private static ComboBox FindCombo(ManageConnectionsWindow window, string name)
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is ComboBox combo && combo.Name == name)
            {
                return combo;
            }
        }

        throw new Xunit.Sdk.XunitException("no ComboBox named " + name);
    }
}
