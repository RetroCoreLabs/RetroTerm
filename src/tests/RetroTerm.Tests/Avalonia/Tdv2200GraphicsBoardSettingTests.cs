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
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The per-connection setting "graphics board fitted" for a TDV 2200 (Ronny, 5 December 2026): on
/// by default, a tick in Manage Connections shown only for a TDV 2200, the CONNSAVE/CONNECT
/// argument graphics_board, and put on the terminal by Ibm3270ConnectionSettings.ApplyToSession.
/// What the board answers is Tdv2200GraphicsBoardIdentifyTests.
/// </summary>
[Collection("Avalonia")]
public class Tdv2200GraphicsBoardSettingTests
{
    private readonly ITestOutputHelper _output;

    public Tdv2200GraphicsBoardSettingTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TheConnectionPutsItOnTheTerminalAndAConnectionThatDoesNotSayHasTheBoard()
    {
        var emulator = new TDV2200Emulator(80, 24);
        using var session = new TerminalSession(emulator, "test");

        Ibm3270ConnectionSettings.ApplyToSession(session, new RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters
        {
            Tdv2200GraphicsBoardFitted = false,
        });
        Assert.False(emulator.GraphicsBoardFitted);

        Ibm3270ConnectionSettings.ApplyToSession(session, null);
        Assert.True(emulator.GraphicsBoardFitted);
    }

    [Fact]
    public async Task ConnsaveStoresItAndRefusesItForAnotherTerminal()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermGraphicsBoard-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Assert.True((await SaveAsync(path, "TDV2200", null)).Success);
            HostConfiguration stored = await ReadAsync(path);
            Assert.Null(stored.Tdv2200GraphicsBoardFitted);
            Assert.True(stored.ToConnectionParameters().Tdv2200GraphicsBoardFitted);

            CommandResult off = await SaveAsync(path, "TDV2200", "false");
            Assert.True(off.Success, off.Error);
            stored = await ReadAsync(path);
            Assert.False(stored.Tdv2200GraphicsBoardFitted);
            Assert.False(stored.ToConnectionParameters().Tdv2200GraphicsBoardFitted);
            Assert.False(stored.Clone().Tdv2200GraphicsBoardFitted);

            Assert.True((await SaveAsync(path, "TDV2200", "true")).Success);
            Assert.Null((await ReadAsync(path)).Tdv2200GraphicsBoardFitted);

            CommandResult refused = await SaveAsync(path, "VT100", "false");
            Assert.False(refused.Success);
            Assert.Contains(Ibm3270ConnectionSettings.GraphicsBoardArgument, refused.Error, StringComparison.Ordinal);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [AvaloniaFact]
    public void TheTickIsShownForATdv2200OnlyAndUntickingIsSaved()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                WithWindow(window =>
                {
                    window.LoadProfileForTesting(new HostConfiguration { Name = "nd", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2200", Width = 80, Height = 25 });
                    CheckBox box = FindCheck(window, "GraphicsBoardCheck");
                    Assert.True(box.IsVisible);
                    Assert.True(box.IsChecked);

                    var shot = RenderedScreenshot.CaptureWindow(window, "graphics-board-check-" + (t == 0 ? "dark" : "light"));
                    Assert.NotNull(shot);
                    using (shot!)
                    {
                        _output.WriteLine("saved to " + shot.SavedPath);
                    }

                    box.IsChecked = false;
                    Assert.False(window.ProfileForTesting.ToHostConfiguration().Tdv2200GraphicsBoardFitted);
                    box.IsChecked = true;
                    Assert.Null(window.ProfileForTesting.ToHostConfiguration().Tdv2200GraphicsBoardFitted);

                    window.LoadProfileForTesting(new HostConfiguration { Name = "x", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "VT100" });
                    Assert.False(box.IsVisible);

                    window.LoadProfileForTesting(new HostConfiguration { Name = "nd2", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2200", Tdv2200GraphicsBoardFitted = false });
                    Assert.True(box.IsVisible);
                    Assert.False(box.IsChecked);
                });
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }
    }

    private static async Task<CommandResult> SaveAsync(string path, string emulator, string? value)
    {
        var manager = new ConfigurationManager(path);
        await manager.LoadAsync();
        var registry = new CommandRegistry();
        ConnectionCommands.RegisterAll(registry, manager);
        using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
        var args = new CommandArgs().Set("name", "gb").Set("protocol", "telnet").Set("host", "localhost").Set("port", "23")
            .Set("emulator", emulator);
        if (value != null)
        {
            args.Set(Ibm3270ConnectionSettings.GraphicsBoardArgument, value);
        }

        return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
    }

    private static async Task<HostConfiguration> ReadAsync(string path)
    {
        var reread = new ConfigurationManager(path);
        await reread.LoadAsync();
        return ConnectionCommands.FindByName(reread, "gb")!;
    }

    private static void WithWindow(Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermGraphicsBoardUi-" + Guid.NewGuid().ToString("N") + ".json");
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
}
