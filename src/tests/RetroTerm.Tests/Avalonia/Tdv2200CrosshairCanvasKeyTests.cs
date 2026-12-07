//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Desktop.Controls;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// A real key press on the terminal canvas reaches the TDV 2200 graphics board's cross-hair and
/// sends nothing to the host, through the session's TryGiveKeyToGraphicsBoard, which the main
/// window hands to every canvas.
/// </summary>
[Collection("Avalonia")]
public class Tdv2200CrosshairCanvasKeyTests
{
    private static void Press(TerminalCanvas canvas, Key key)
    {
        canvas.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = global::Avalonia.Input.KeyModifiers.None,
        });
        canvas.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyUpEvent,
            Key = key,
            KeyModifiers = global::Avalonia.Input.KeyModifiers.None,
        });
    }

    private static async Task<(TerminalSession Session, TDV2200Emulator Emulator, TerminalCanvas Canvas, List<string> Sent)> BuildAsync(bool wired)
    {
        TDVKeyBindingConfiguration.ResetForTesting();
        var emulator = new TDV2200Emulator(80, 25);
        var session = new TerminalSession(emulator, "CrosshairCanvas");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(new byte[] { 0x1F, 0x1B, 0x0C, 0x1B, 0x1A });   // US ESC FF, ESC SUB
        await session.FlushAsync();

        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        var sent = new List<string>();
        canvas.InputReceived += text => sent.Add(text);
        if (wired) canvas.TakeGraphicsBoardKey = session.TryGiveKeyToGraphicsBoard;
        return (session, emulator, canvas, sent);
    }

    [AvaloniaFact]
    public async Task TheUpArrowMovesTheCrossHairAndSendsNothing()
    {
        var (session, emulator, canvas, sent) = await BuildAsync(wired: true);

        Press(canvas, Key.Up);
        Press(canvas, Key.Right);
        await session.FlushAsync();

        Assert.Equal((361, 169), emulator.GraphicsModule!.CrosshairPosition);
        Assert.Empty(sent);
    }

    [AvaloniaFact]
    public async Task WithoutTheSessionWiredTheKeyGoesToTheHostAsBefore()
    {
        // The control on its own has no session, so it keeps sending the key's text.
        var (_, emulator, canvas, sent) = await BuildAsync(wired: false);

        Press(canvas, Key.Up);

        Assert.Equal((360, 168), emulator.GraphicsModule!.CrosshairPosition);
        Assert.Single(sent);
    }
}
