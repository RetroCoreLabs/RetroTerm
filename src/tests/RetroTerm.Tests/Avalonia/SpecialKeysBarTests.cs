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

            // A connection that can carry a break, so the VT Break key (IAC BRK on telnet) is
            // pressed here too; where it is refused is BreakIsGreyedOutWhereTheConnectionCannotCarryIt.
            var connection = new BreakableConnection();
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

    [AvaloniaFact]
    public async Task BreakIsGreyedOutWhereTheConnectionCannotCarryIt()
    {
        var window = new MainWindow();
        try
        {
            window.Show();

            // A connection with no break (SSH, a raw socket): the Break button is there but grey.
            var plain = window.AddTabForTesting("raw", "VT220");
            await plain.Session.ConnectAsync(new InMemoryConnection(), TestContext.Current.CancellationToken);
            window.SelectTabForTesting(plain);
            plain.ShowSpecialKeys = true;
            Button? grey = FindKeyButton(window, "VT.BREAK");
            Assert.NotNull(grey);
            Assert.False(grey!.IsEnabled);

            // A connection that carries a break (telnet): the button works and the break goes out.
            var telnet = window.AddTabForTesting("telnet", "VT220");
            var connection = new BreakableConnection();
            await telnet.Session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            window.SelectTabForTesting(telnet);
            telnet.ShowSpecialKeys = true;
            Button? live = FindKeyButton(window, "VT.BREAK");
            Assert.NotNull(live);
            Assert.True(live!.IsEnabled);

            Assert.True(window.SpecialKeysBarForTesting!.ClickForTesting("VT.BREAK"));
            await window.LastSpecialKeyPressForTesting;
            await telnet.Session.FlushAsync();
            Assert.Equal(1, connection.Breaks);
            Assert.Empty(connection.GetSentData());
        }
        finally
        {
            window.Close();
        }
    }

    private static Button? FindKeyButton(MainWindow window, string keyName)
    {
        var panel = window.SpecialKeysBarForTesting!.ButtonPanel;
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is Button b && b.Name == "SpecialKey_" + keyName)
            {
                return b;
            }
        }

        return null;
    }

    /// <summary>
    /// An in-memory connection that can carry a break, as telnet can, and counts the breaks.
    /// </summary>
    private sealed class BreakableConnection : InMemoryConnection, IBreakConnection
    {
        public int Breaks { get; private set; }

        public void SendBreak() => Breaks++;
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

    [Fact]
    public void TheTdv2215BarHasNoFunkButton()
    {
        // G51 is a key on the 4024 (ROM 52Fh = 93h), but the FUNK button stays off the 2215 row
        // (Ronny, 20 December 2026).
        var keys = ((ISpecialKeysTerminal)EmulatorFactory.CreateEmulator("TDV2215")).SpecialKeys;
        for (int i = 0; i < keys.Count; i++)
        {
            Assert.NotEqual("TDV.FUNK", keys[i].KeyName);
            Assert.NotEqual("TDV.G51", keys[i].KeyName);
        }
    }

    [Fact]
    public void TheTdv2215BarCarriesThe4024Legends()
    {
        // G13 is CLEAR on the 4024 (layout file line 156), ORD on the 4580; G48 has no name in the
        // file ("---"), so its button shows the position. Each presses its key by position.
        var keys = ((ISpecialKeysTerminal)EmulatorFactory.CreateEmulator("TDV2215")).SpecialKeys;
        bool clear = false;
        for (int i = 0; i < keys.Count; i++)
        {
            Assert.NotEqual("ORD", keys[i].Label);
            Assert.NotEqual("---", keys[i].Label);
            if (keys[i].KeyName == "TDV.G13")
            {
                Assert.Equal("CLEAR", keys[i].Label);
                clear = true;
            }
        }

        Assert.True(clear, "G13 is not on the 2215 bar");

        // The 2200's bar is unchanged: the 4580's names.
        var keys2200 = ((ISpecialKeysTerminal)EmulatorFactory.CreateEmulator("TDV2200")).SpecialKeys;
        var labels = new List<string>();
        for (int i = 0; i < keys2200.Count; i++) labels.Add(keys2200[i].Label);
        Assert.Contains("FUNK", labels);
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
    public void ANewTabStartsWithTheBarOffAndAReconnectLeavesTheLiveChoiceAlone()
    {
        // The bar is a live switch while the emulator is in use, never stored (Ronny,
        // 30 November 2026): "its a thing you enable/disable while you use the emulator. not
        // store or remember".
        var window = new MainWindow();
        try
        {
            window.Show();
            var tab = window.AddTabForTesting("tk5", "IBM-3278-2");
            tab.LastConnectionParameters = new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270 }.ToConnectionParameters();
            Assert.False(tab.ShowSpecialKeys);
            Assert.False(window.SpecialKeysBarForTesting!.IsVisible);

            tab.ShowSpecialKeys = true;
            Assert.True(window.SpecialKeysBarForTesting!.IsVisible);

            // A reconnect hands the tab its parameters again; the bar stays as the user left it.
            tab.LastConnectionParameters = new HostConfiguration { Name = "tk5", Protocol = "TN3270" }.ToConnectionParameters();
            Assert.True(tab.ShowSpecialKeys);
            Assert.True(window.SpecialKeysBarForTesting!.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AnOldConnectionFileThatStillCarriesTheFieldLoadsAndTheSetupHasNoCheckbox()
    {
        // A connection saved between 1025b06 and its removal carries "showSpecialKeys". It must
        // load as if the field were not there. A file of its own in %TEMP%, never the user's.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermSpecialKeys-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            System.IO.File.WriteAllText(path,
                "[{\"name\":\"tk5\",\"protocol\":\"TN3270\",\"host\":\"localhost\",\"port\":3270,\"showSpecialKeys\":true}]");
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            var saved = ConnectionCommands.FindByName(manager, "tk5");
            Assert.NotNull(saved);
            Assert.Equal("localhost", saved!.Host);

            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(saved);
            window.ShowKeyboardTabForTesting();
            var all = new List<ILogical>(window.GetLogicalDescendants());
            for (int i = 0; i < all.Count; i++)
            {
                Assert.False(all[i] is CheckBox check && check.Name == "ShowSpecialKeysCheck", "the setup still has the special-keys checkbox");
            }

            // Saved again, the field is gone from the file.
            await manager.UpdateAsync(saved);
            Assert.DoesNotContain("showSpecialKeys", System.IO.File.ReadAllText(path), System.StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
