//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Desktop;
using RetroTerm.Desktop.ViewModels;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The special-keys bar between the tab strip and the screen (Ronny, 30 November 2026): each
/// terminal's keys, pressed through SENDKEY, shown per connection, wrapping on a narrow window.
/// </summary>
[Collection("Avalonia")]
public class SpecialKeysBarTests
{
    // A 3270 screen with one unprotected field, so the keyboard is unlocked (as in
    // Ibm3270SessionTests).
    private static readonly byte[] Screen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
        Order3270.StartField, 0x40,
        Order3270.InsertCursor,
        Order3270.SetBufferAddress, 0x40, 0xD4,
        Order3270.StartField, 0xF0,
    };

    [Theory]
    [InlineData("IBM-3278-2", 35)]
    [InlineData("TDV2200", 1)]
    [InlineData("TDV2215", 1)]
    [InlineData("TDV1200", 1)]
    [InlineData("VT100", 8)]
    [InlineData("VT220", 8)]
    [InlineData("VT420", 8)]
    [InlineData("XTERM", 8)]
    [InlineData("ANSI", 8)]
    public async Task EveryKeyOnTheBarIsOneSendKeyPresses(string terminal, int atLeast)
    {
        // The two-surface rule: a button is SENDKEY with its name, so every name a terminal puts
        // on the bar must be one SENDKEY presses on that terminal - not unknown, not "not built".
        var keys = ((ISpecialKeysTerminal)EmulatorFactory.CreateEmulator(terminal)).SpecialKeys;
        Assert.True(keys.Count >= atLeast, terminal + " has " + keys.Count + " keys on the bar");

        var registry = new CommandRegistry();
        registry.Register(new SendKeyCommand());
        for (int i = 0; i < keys.Count; i++)
        {
            // A fresh terminal for each key, so a key that locks the keyboard cannot stop the next.
            var emulator = EmulatorFactory.CreateEmulator(terminal);
            using var session = new TerminalSession(emulator, "test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            if (emulator is RetroTerm.Ibm3270.Ibm3270Emulator)
            {
                connection.SimulateReceive(Screen);
                await session.FlushAsync();
            }

            var result = await registry.ExecuteAsync("SENDKEY", session,
                new CommandArgs().Set("key", keys[i].KeyName), TestContext.Current.CancellationToken);
            Assert.True(result.Success, terminal + " " + keys[i].KeyName + ": " + result.Error);
        }
    }

    [Fact]
    public void TheTdvBarHoldsTheKeysAPcKeyboardDoesNotHave()
    {
        var keys = ((ISpecialKeysTerminal)EmulatorFactory.CreateEmulator("TDV2200")).SpecialKeys;
        var names = new List<string>();
        for (int i = 0; i < keys.Count; i++)
        {
            names.Add(keys[i].KeyName);
        }

        // HJELP, ANGRE, MERK, FELT, FUNK have no PC key (TDV2200KeyRegistry, virtual-key code 0).
        Assert.Contains("TDV.HJELP", names);
        Assert.Contains("TDV.ANGRE", names);
        Assert.Contains("TDV.MERK", names);
        Assert.Contains("TDV.FUNK", names);

        // F1 and SLUTT are on the PC keyboard (F1, End); the PUSH keys send nothing fixed.
        Assert.DoesNotContain("TDV.F1", names);
        Assert.DoesNotContain("TDV.SLUTT", names);
        Assert.DoesNotContain("TDV.P1", names);
    }

    [AvaloniaFact]
    public async Task ThePa1ButtonSendsAid6C()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var tab = window.AddTabForTesting("tk5", "IBM-3278-2");
            var connection = new InMemoryConnection();
            await tab.Session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            connection.SimulateReceive(Screen);
            await tab.Session.FlushAsync();
            connection.ClearSentData();

            tab.ShowSpecialKeys = true;
            var bar = window.SpecialKeysBarForTesting;
            Assert.NotNull(bar);
            Assert.True(bar!.IsVisible);

            Assert.True(bar.ClickForTesting("IBM.PA1"));
            await window.LastSpecialKeyPressForTesting;
            await tab.Session.FlushAsync();

            // PA1 is a short read: the AID byte alone, 0x6C (GA23-0059-4, the AID table).
            var sent = connection.GetSentData();
            Assert.Single(sent);
            Assert.Equal(new byte[] { Aid.PA1 }, sent[0]);
            Assert.Equal(0x6C, sent[0][0]);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheBarFollowsTheTabInFrontAndWrapsOnANarrowWindow()
    {
        var window = new MainWindow { Width = 640, Height = 480 };
        try
        {
            window.Show();
            var plain = window.AddTabForTesting("vt", "VT100");
            var bar = window.SpecialKeysBarForTesting;
            Assert.NotNull(bar);
            Assert.False(bar!.IsVisible);

            var ibm = window.AddTabForTesting("tk5", "IBM-3278-2");
            ibm.ShowSpecialKeys = true;
            Assert.True(bar.IsVisible);
            Assert.Equal("IBM.PF1", bar.Keys[0].KeyName);

            // Back to the VT tab, which never asked for the bar.
            window.SelectTabForTesting(plain);
            Assert.False(bar.IsVisible);
            window.SelectTabForTesting(ibm);
            Assert.True(bar.IsVisible);

            using var shot = RenderedScreenshot.CaptureWindow(window, "special-keys-bar-3270");
            Assert.NotNull(shot);

            // 35 buttons do not fit 640 pixels: they must flow onto more rows, none cut off.
            var panel = bar.ButtonPanel;
            double firstTop = panel.Children[0].Bounds.Y;
            double lastTop = panel.Children[panel.Children.Count - 1].Bounds.Y;
            Assert.True(lastTop > firstTop, "the bar did not wrap: last button at " + lastTop);
            for (int i = 0; i < panel.Children.Count; i++)
            {
                Assert.True(panel.Children[i].Bounds.Right <= panel.Bounds.Width + 0.5,
                    "button " + i + " runs off the bar");
            }

            // The View menu flips it off for this tab.
            ibm.ShowSpecialKeys = false;
            Assert.False(bar.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheButtonsCannotTakeTheKeyboardFromTheTerminal()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var ibm = window.AddTabForTesting("tk5", "IBM-3278-2");
            ibm.ShowSpecialKeys = true;
            var panel = window.SpecialKeysBarForTesting!.ButtonPanel;
            for (int i = 0; i < panel.Children.Count; i++)
            {
                Assert.False(panel.Children[i].Focusable, "button " + i + " can take focus");
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AConnectionThatAsksForTheBarOpensWithIt()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var tab = window.AddTabForTesting("tk5", "IBM-3278-2");
            var config = new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, ShowSpecialKeys = true };
            tab.LastConnectionParameters = config.ToConnectionParameters();
            Assert.True(tab.ShowSpecialKeys);
            Assert.True(window.SpecialKeysBarForTesting!.IsVisible);

            tab.LastConnectionParameters = new HostConfiguration { Name = "tk5", Protocol = "TN3270" }.ToConnectionParameters();
            Assert.False(tab.ShowSpecialKeys);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheChoiceIsSavedWithTheConnectionAndReadBack()
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermSpecialKeys-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270 });
            window.ShowKeyboardTabForTesting();
            CheckBox? box = null;
            var all = new List<ILogical>(window.GetLogicalDescendants());
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is CheckBox check && check.Name == "ShowSpecialKeysCheck")
                {
                    box = check;
                }
            }

            Assert.NotNull(box);
            Assert.False(box!.IsChecked == true);

            box.IsChecked = true;
            Assert.True(window.ProfileForTesting.ShowSpecialKeys);
            Assert.True(window.ProfileForTesting.IsDirty);

            // Through the file and back.
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            await manager.AddAsync(window.ProfileForTesting.ToHostConfiguration());

            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            var saved = ConnectionCommands.FindByName(reread, "tk5");
            Assert.NotNull(saved);
            Assert.True(saved!.ShowSpecialKeys);
            Assert.True(saved.ToConnectionParameters().ShowSpecialKeys);
            Assert.True(saved.Clone().ShowSpecialKeys);

            var profile = new ConnectionProfileViewModel();
            profile.LoadFromConfiguration(saved);
            profile.MarkClean();
            Assert.True(profile.ShowSpecialKeys);
            Assert.False(profile.IsDirty);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
