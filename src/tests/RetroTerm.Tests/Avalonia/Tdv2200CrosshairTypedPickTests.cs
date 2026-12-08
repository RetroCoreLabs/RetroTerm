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
/// A letter typed on the PC keyboard while the TDV 2200 graphics board's cross-hair is up is a pick:
/// the key that makes the letter goes to the board (TDV2200KeyRegistry.TryFindNorwegianCharacterKey),
/// and the board's reply is all the host gets.
/// </summary>
[Collection("Avalonia")]
public class Tdv2200CrosshairTypedPickTests
{
    private static void Type(TerminalCanvas canvas, string text)
    {
        canvas.RaiseEvent(new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = text,
        });
    }

    [AvaloniaFact]
    public async Task ATypedLetterIsAPickAndOnlyTheBoardsReplyReachesTheHost()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
        var emulator = new TDV2200Emulator(80, 25);
        var session = new TerminalSession(emulator, "CrosshairTypedPick");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(new byte[] { 0x1F, 0x1B, 0x0C, 0x1B, 0x1A });   // US ESC FF, ESC SUB
        await session.FlushAsync();
        connection.ClearSentData();

        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        var sent = new List<string>();
        canvas.InputReceived += text => sent.Add(text);
        canvas.TakeGraphicsBoardKey = session.TryGiveKeyToGraphicsBoard;

        Type(canvas, "a");
        await session.FlushAsync();

        // The pick ends the cross-hair (board 1C88) and its reply starts with the key (1D31).
        Assert.Empty(sent);
        Assert.False(emulator.GraphicsBoardHasKeyboard);
        IReadOnlyList<byte[]> reply = connection.GetSentData();
        Assert.NotEmpty(reply);
        Assert.Equal((byte)'a', reply[0][0]);
    }

    [Fact]
    public void ALetterIsFoundOnItsPlainKeyAndACapitalWithShift()
    {
        Assert.True(TDV2200KeyRegistry.TryFindNorwegianCharacterKey("a", out string plain, out bool plainShift));
        Assert.Equal("C1", plain);
        Assert.False(plainShift);

        Assert.True(TDV2200KeyRegistry.TryFindNorwegianCharacterKey("A", out string capital, out bool capitalShift));
        Assert.Equal("C1", capital);
        Assert.True(capitalShift);
    }
}
