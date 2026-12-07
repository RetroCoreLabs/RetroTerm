//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Keys reach the TDV 2200 graphics board's cross-hair, and not the host, while the board holds
/// the keyboard: the main board then hands every key's own keyboard code to the board (main board
/// U32 9794). Every key surface goes through TerminalSession.TryGiveKeyToGraphicsBoard.
/// </summary>
[Collection("TDVKeyBinding")]
public class Tdv2200CrosshairKeyRoutingTests
{
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;

    public Tdv2200CrosshairKeyRoutingTests()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
    }

    private static async Task<(TerminalSession Session, TDV2200Emulator Emulator, InMemoryConnection Connection)> ConnectAsync()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var session = new TerminalSession(emulator, "Crosshair");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(new byte[] { 0x1F, 0x1B, 0x0C, 0x1B, 0x1A });   // US ESC FF, ESC SUB
        await session.FlushAsync();
        connection.ClearSentData();
        return (session, emulator, connection);
    }

    [Fact]
    public void ThePcArrowKeysAreTheTdvArrowKeys()
    {
        // The PC Up and Right keys press the TDV keys whose codes move the cross-hair up and right.
        Assert.True(TDV2200KeyboardMapper.TryResolveTdvKey(VkUp, KeyModifiers.None, out string up, out bool shift, out bool ctrl));
        Assert.False(shift);
        Assert.False(ctrl);
        Assert.Equal(0xB1, Tdv4580Keyboard.KeyboardCode(up, Tdv4580Modifiers.Plain));

        Assert.True(TDV2200KeyboardMapper.TryResolveTdvKey(VkRight, KeyModifiers.None, out string right, out _, out _));
        Assert.Equal(0xB3, Tdv4580Keyboard.KeyboardCode(right, Tdv4580Modifiers.Plain));
    }

    [Fact]
    public async Task WhileTheCrossHairIsUpAKeyGoesToTheBoard()
    {
        var (session, emulator, connection) = await ConnectAsync();
        TDV2200KeyboardMapper.TryResolveTdvKey(VkUp, KeyModifiers.None, out string up, out _, out _);

        Assert.True(session.TryGiveKeyToGraphicsBoard(up, false, false));
        await session.FlushAsync();

        Assert.Equal((360, 169), emulator.GraphicsModule!.CrosshairPosition);
        Assert.Empty(connection.GetSentData());
    }

    [Fact]
    public async Task WithoutTheCrossHairTheKeyIsNotTaken()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var session = new TerminalSession(emulator, "NoCrosshair");
        TDV2200KeyboardMapper.TryResolveTdvKey(VkUp, KeyModifiers.None, out string up, out _, out _);

        Assert.False(session.TryGiveKeyToGraphicsBoard(up, false, false));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SendKeyGoesToTheBoardWhileTheCrossHairIsUp()
    {
        var (session, emulator, connection) = await ConnectAsync();

        CommandResult result = await new SendKeyCommand().ExecuteAsync(session,
            new CommandArgs().Set("key", "C48"), TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.Equal((360, 169), emulator.GraphicsModule!.CrosshairPosition);
        Assert.Empty(connection.GetSentData());
    }
}
