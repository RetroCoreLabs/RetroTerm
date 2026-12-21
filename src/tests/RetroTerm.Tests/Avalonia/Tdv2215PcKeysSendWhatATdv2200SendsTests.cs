//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// A PC key pressed on a TDV 2215 tab sends what the same key sends on a TDV 2200 tab: PC Escape
/// sends 1B, Backspace and the arrows the TDV 2200's bytes. Driven through the real main window, so
/// the wiring the window gives every canvas is what is tested.
/// </summary>
/// <remarks>
/// Until 21 December 2026 a 2215 tab looked the TDV 2200 key's grid position up on the "4024"
/// keyboard's table, where G0 (ESC on the 4580) is DEL, so PC Escape sent 7F. The 4024 assignment
/// had no photo or manual behind it; photos of a TDV 2215 keyboard in the Tandberg hardware folder
/// show the 4580 shape, and Ronny had the 2215 put back on the TDV 2200's key path (BUGS.md B53).
/// </remarks>
[Collection("Avalonia")]
public class Tdv2215PcKeysSendWhatATdv2200SendsTests
{
    [AvaloniaFact]
    public async Task PcEscapeOnATdv2215SendsEscapeAlone()
    {
        byte[] sent = await PressOnAFreshTabAsync("TDV2215", Key.Escape);

        Assert.Equal(new byte[] { 0x1B }, sent);
    }

    [AvaloniaTheory]
    [InlineData(Key.Escape)]
    [InlineData(Key.Back)]
    [InlineData(Key.Up)]
    [InlineData(Key.Down)]
    [InlineData(Key.Left)]
    [InlineData(Key.Right)]
    public async Task APcKeyOnATdv2215SendsWhatItSendsOnATdv2200(Key key)
    {
        byte[] on2200 = await PressOnAFreshTabAsync("TDV2200", key);
        byte[] on2215 = await PressOnAFreshTabAsync("TDV2215", key);

        Assert.NotEmpty(on2200);
        Assert.Equal(on2200, on2215);
    }

    [AvaloniaFact]
    public async Task AltOStillEndsATdv2215PrivacyMessageAndSendsNothing()
    {
        // Kept from Ronny's decision of 20 December 2026: G13 (Alt+O on the PC) is CLEAR while a
        // 2215 privacy message is up (TerminalSession.TryGiveKeyToGraphicsBoard), whatever keyboard
        // the rest of the keys go through.
        var window = new MainWindow();
        try
        {
            window.Show();
            TabSession tab = window.AddTabForTesting("keys", "TDV2215");
            var connection = new InMemoryConnection();
            await tab.Session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            window.SelectTabForTesting(tab);
            connection.SimulateReceive(System.Text.Encoding.ASCII.GetBytes("\u001b^PRIVACY\u001b\\"));
            await tab.Session.FlushAsync();
            var emulator = Assert.IsType<RetroTerm.Core.Terminal.Emulators.TDV.TDV2215Emulator>(tab.Session.Emulator);
            Assert.True(emulator.PrivacyMessage.IsActive);
            connection.ClearSentData();

            TerminalCanvas canvas = tab.Control.FindControl<TerminalCanvas>("TerminalCanvas")!;
            canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.O, KeyModifiers = KeyModifiers.Alt });
            canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.O, KeyModifiers = KeyModifiers.Alt });
            Dispatcher.UIThread.RunJobs();
            await tab.Session.FlushAsync();

            Assert.False(emulator.PrivacyMessage.IsActive);
            Assert.Empty(connection.GetSentData());
        }
        finally
        {
            window.Close();
        }
    }

    // A main window with one tab of the given terminal on an in-memory connection; the key is
    // pressed on the tab's canvas and every byte the host receives for it is returned.
    private static async Task<byte[]> PressOnAFreshTabAsync(string terminal, Key key)
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            TabSession tab = window.AddTabForTesting("keys", terminal);
            var connection = new InMemoryConnection();
            await tab.Session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            window.SelectTabForTesting(tab);
            Dispatcher.UIThread.RunJobs();
            await tab.Session.FlushAsync();
            connection.ClearSentData();

            TerminalCanvas canvas = tab.Control.FindControl<TerminalCanvas>("TerminalCanvas")!;
            Assert.NotNull(canvas);
            canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = KeyModifiers.None });
            canvas.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, KeyModifiers = KeyModifiers.None });

            // The key reaches the host through the window's input handler or the session thread;
            // wait on the bytes themselves, with a deadline, never on a fixed sleep.
            var clock = Stopwatch.StartNew();
            while (connection.GetSentData().Count == 0 && clock.ElapsedMilliseconds < 5000)
            {
                Dispatcher.UIThread.RunJobs();
                await tab.Session.FlushAsync();
                await Task.Yield();
            }

            Dispatcher.UIThread.RunJobs();
            await tab.Session.FlushAsync();

            var all = new List<byte>();
            IReadOnlyList<byte[]> chunks = connection.GetSentData();
            for (int i = 0; i < chunks.Count; i++) all.AddRange(chunks[i]);
            return all.ToArray();
        }
        finally
        {
            window.Close();
        }
    }
}
