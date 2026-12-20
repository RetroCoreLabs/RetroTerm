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
/// The per-connection setting Printer Mode for a TDV 2215 (Ronny, 20 December 2026): LOCAL/REM by
/// default (TDV 2215 Functional Specifications 4.2.14), a list in Manage Connections shown only for a
/// TDV 2215, the CONNSAVE/CONNECT argument printer_mode (the same parameter MCP's terminal_connsave
/// and terminal_open take), and put on the terminal by Ibm3270ConnectionSettings.ApplyToSession.
/// What the PRINT key does in each mode is Tdv2215KeyCodesTests.
/// </summary>
[Collection("Avalonia")]
public class Tdv2215PrinterModeSettingTests
{
    private readonly ITestOutputHelper _output;

    public Tdv2215PrinterModeSettingTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TheConnectionPutsItOnTheTerminalAndAConnectionThatDoesNotSayIsLocal()
    {
        var emulator = new TDV2215Emulator(80, 25);
        using var session = new TerminalSession(emulator, "test");

        Ibm3270ConnectionSettings.ApplyToSession(session, new RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters
        {
            Tdv2215PrinterMode = "remote",
        });
        Assert.Equal(Tdv2215PrinterMode.Remote, emulator.PrinterMode);

        Ibm3270ConnectionSettings.ApplyToSession(session, null);
        Assert.Equal(Tdv2215PrinterMode.LocalRemote, emulator.PrinterMode);
    }

    [Fact]
    public async Task ConnsaveStoresItAndRefusesABadWordOrAnotherTerminal()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermPrinterMode-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Assert.True((await SaveAsync(path, "TDV2215", null)).Success);
            HostConfiguration stored = await ReadAsync(path);
            Assert.Null(stored.Tdv2215PrinterMode);
            Assert.Equal("local", stored.ToConnectionParameters().Tdv2215PrinterMode);

            CommandResult remote = await SaveAsync(path, "TDV2215", "REMOTE");
            Assert.True(remote.Success, remote.Error);
            stored = await ReadAsync(path);
            Assert.Equal("remote", stored.Tdv2215PrinterMode);
            Assert.Equal("remote", stored.ToConnectionParameters().Tdv2215PrinterMode);
            Assert.Equal("remote", stored.Clone().Tdv2215PrinterMode);

            Assert.True((await SaveAsync(path, "TDV2215", "log")).Success);
            Assert.Equal("log", (await ReadAsync(path)).Tdv2215PrinterMode);

            Assert.True((await SaveAsync(path, "TDV2215", "local")).Success);
            Assert.Null((await ReadAsync(path)).Tdv2215PrinterMode);

            CommandResult bad = await SaveAsync(path, "TDV2215", "paper");
            Assert.False(bad.Success);
            Assert.Contains("paper", bad.Error, StringComparison.Ordinal);

            CommandResult refused = await SaveAsync(path, "TDV2200", "remote");
            Assert.False(refused.Success);
            Assert.Contains(Ibm3270ConnectionSettings.PrinterModeArgument, refused.Error, StringComparison.Ordinal);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [AvaloniaFact]
    public void TheListIsShownForATdv2215OnlyAndAChoiceIsSaved()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                WithWindow(window =>
                {
                    window.LoadProfileForTesting(new HostConfiguration { Name = "nd", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2215", Width = 80, Height = 25 });
                    StackPanel panel = Find<StackPanel>(window, "PrinterModePanel");
                    ComboBox list = Find<ComboBox>(window, "PrinterModeCombo");
                    Assert.True(panel.IsVisible);
                    Assert.Equal(0, list.SelectedIndex);

                    var shot = RenderedScreenshot.CaptureWindow(window, "tdv2215-printer-mode-" + (t == 0 ? "dark" : "light"));
                    Assert.NotNull(shot);
                    using (shot!)
                    {
                        _output.WriteLine("saved to " + shot.SavedPath);
                    }

                    list.SelectedIndex = 1;
                    Assert.Equal("remote", window.ProfileForTesting.ToHostConfiguration().Tdv2215PrinterMode);
                    list.SelectedIndex = 0;
                    Assert.Null(window.ProfileForTesting.ToHostConfiguration().Tdv2215PrinterMode);

                    window.LoadProfileForTesting(new HostConfiguration { Name = "x", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2200" });
                    Assert.False(panel.IsVisible);

                    window.LoadProfileForTesting(new HostConfiguration { Name = "nd2", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2215", Tdv2215PrinterMode = "log" });
                    Assert.True(panel.IsVisible);
                    Assert.Equal(2, list.SelectedIndex);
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
        var args = new CommandArgs().Set("name", "pm").Set("protocol", "telnet").Set("host", "localhost").Set("port", "23")
            .Set("emulator", emulator);
        if (value != null)
        {
            args.Set(Ibm3270ConnectionSettings.PrinterModeArgument, value);
        }

        return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
    }

    private static async Task<HostConfiguration> ReadAsync(string path)
    {
        var reread = new ConfigurationManager(path);
        await reread.LoadAsync();
        return ConnectionCommands.FindByName(reread, "pm")!;
    }

    private static void WithWindow(Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermPrinterModeUi-" + Guid.NewGuid().ToString("N") + ".json");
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

    private static T Find<T>(ManageConnectionsWindow window, string name)
        where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name)
            {
                return control;
            }
        }

        throw new Xunit.Sdk.XunitException("no " + typeof(T).Name + " named " + name);
    }
}
