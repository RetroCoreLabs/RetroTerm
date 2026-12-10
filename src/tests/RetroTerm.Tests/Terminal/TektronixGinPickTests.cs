//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators.Tektronix;

using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Tektronix GIN picks (BUGS.md B70): ESC SUB raises the cross-hair and waits, and a key or, on
/// xterm, a mouse button ends the pick with the 4010 GIN report: the key, then four position bytes
/// (070-5141-01 page 7-335): X first (BUGS.md B73).
/// </summary>
public class TektronixGinPickTests
{
    private static readonly byte[] EnterDecTekAndGin =
    {
        0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68,   // CSI ? 38 h
        0x1B, 0x1A,                           // ESC SUB
    };

    [Fact]
    public void EscSubInDecTekModeWaitsForAPick()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);

        emulator.ProcessData(EnterDecTekAndGin);

        Assert.True(emulator.TektronixGinActive);
    }

    [Fact]
    public void AnXtermMouseButtonEndsThePickWithTheLetterAndTheHighBit()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var sent = new List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);
        emulator.ProcessData(EnterDecTekAndGin);

        Assert.True(emulator.TektronixGinClickEndsPick);
        emulator.MoveTektronixCrosshair(100, 100);
        Assert.True(emulator.SendTektronixGinPick((byte)('l' | 0x80)));

        Assert.Single(sent);
        Assert.Equal(5, sent[0].Length);
        Assert.Equal((byte)('l' | 0x80), sent[0][0]);
        for (int i = 1; i < 5; i++)
        {
            Assert.True(sent[0][i] >= 0x20 && sent[0][i] < 0x80, $"position byte {i} is printable");
        }

        Assert.False(emulator.TektronixGinActive);
    }

    [Fact]
    public void ACrossHairAtTheTopLeftDecodesAsVttestReadsIt()
    {
        // Live run, 10 December 2026: the cross-hair sat at the top-left and vttest printed
        // "key: 120 (0,779)". vttest reads x from bytes 1-2 and y from bytes 3-4, five bits each
        // (tek4014.c, tek_coord), and prints (y, x); so it had decoded x=779, y=0, the opposite
        // corner. The top-left in Tektronix space is x=0, y=779 (Y runs up).
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        byte[]? sent = null;
        emulator.DataToSend += data => sent = data;
        emulator.ProcessData(EnterDecTekAndGin);

        emulator.MoveTektronixCrosshair(0, 0);
        emulator.SendTektronixGinPick((byte)'x');

        Assert.NotNull(sent);
        int x = ((sent![1] & 0x1F) << 5) | (sent[2] & 0x1F);
        int y = ((sent[3] & 0x1F) << 5) | (sent[4] & 0x1F);
        Assert.Equal(0, x);
        Assert.Equal(779, y);
    }

    [Fact]
    public void OnePickPerEscSub()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var sent = new List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);
        emulator.ProcessData(EnterDecTekAndGin);

        emulator.SendTektronixGinPick((byte)'A');

        Assert.False(emulator.SendTektronixGinPick((byte)'B'));
        Assert.Single(sent);
    }

    [Fact]
    public void OnXtermAStatusRequestEndsAWaitingPickWithTheCrossHairPosition()
    {
        // Until 10 December 2026 this was AStatusRequestDoesNotCancelAWaitingPick, a choice nobody
        // had checked. xterm 406 Tekproc.c CASE_REPORT: with GIN on, ESC ENQ turns GIN off and sends
        // the cross-hair position with no status byte (TekEnqMouse with 0; TekEnq leaves byte 0
        // out). BUGS.md B75.
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var sent = new System.Collections.Generic.List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);
        emulator.ProcessData(EnterDecTekAndGin);

        emulator.ProcessData(new byte[] { 0x1B, 0x05 });   // ESC ENQ

        Assert.False(emulator.TektronixGinActive);
        Assert.Single(sent);
        Assert.Equal(4, sent[0].Length);
    }

    [Fact]
    public void LeavingDecTekModeDropsAWaitingPick()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        emulator.ProcessData(EnterDecTekAndGin);

        emulator.ProcessData(new byte[] { 0x1B, 0x03 });   // ESC ETX

        Assert.False(emulator.TektronixGinActive);
    }

    [Fact]
    public void WithoutEscSubThereIsNoPick()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        emulator.ProcessData(new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68 });

        Assert.False(emulator.TektronixGinActive);
        Assert.False(emulator.SendTektronixGinPick((byte)'A'));
    }

    [Fact]
    public void OnThe4014AKeyEndsThePickAndAClickDoesNot()
    {
        var emulator = new Tek4014Emulator();
        var sent = new List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);

        emulator.ProcessData(new byte[] { 0x1B, 0x1A });   // ESC SUB

        Assert.True(emulator.TektronixGinActive);
        Assert.False(emulator.TektronixGinClickEndsPick);

        Assert.True(emulator.SendTektronixGinPick((byte)'A'));
        Assert.Single(sent);
        Assert.Equal(5, sent[0].Length);
        Assert.Equal((byte)'A', sent[0][0]);
        Assert.False(emulator.TektronixGinActive);
    }
}
