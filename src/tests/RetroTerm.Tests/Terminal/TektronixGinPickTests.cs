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

    // A Tektronix point as hi-y, lo-y, hi-x, lo-x (the four-byte form, no extra byte).
    private static void TekPoint(List<byte> o, int x, int y)
    {
        o.Add((byte)(0x20 | (y >> 5)));
        o.Add((byte)(0x60 | (y & 31)));
        o.Add((byte)(0x20 | (x >> 5)));
        o.Add((byte)(0x40 | (x & 31)));
    }

    [Fact]
    public void OnA4014TextAfterAPickStartsAtTheLastPointDrawn()
    {
        // Test server click page on a TEK4014 tab, 11 December 2026: the label after each pick
        // (GS to the point, US, the numbers) ran on after the title on the top line instead of
        // beside the cross. The title itself, drawn the same way before any pick, was placed right.
        var emulator = new Tek4014Emulator();
        // The page starts with CSI ? 38 h (DECTEK), as it does for an xterm; a 4014 already IS a
        // Tektronix terminal and the stream must mean the same with it as without it.
        var o = new List<byte> { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x0C, 0x1D };
        TekPoint(o, 20, 740);
        o.Add(0x1F);
        o.AddRange(System.Text.Encoding.ASCII.GetBytes("Title"));
        o.Add(0x1F);
        o.Add(0x1B);
        o.Add(0x1A);
        emulator.ProcessData(o.ToArray());
        Assert.True(emulator.TektronixGinActive);

        emulator.MoveTektronixCrosshair(10, 10);
        Assert.True(emulator.SendTektronixGinPick((byte)'a'));

        // The label: GS, move to (100,100) - near the bottom left - US, then text.
        var label = new List<byte> { 0x1D };
        TekPoint(label, 100, 100);
        label.Add(0x1F);
        label.AddRange(System.Text.Encoding.ASCII.GetBytes("101,100"));
        emulator.ProcessData(label.ToArray());

        int expectedRow = (780 - 1 - 100) * emulator.Height / 780;
        Assert.Equal(expectedRow, emulator.Cursor.Row);

        // And the text really went there: into the 4014's own character cells, not into the
        // xterm-style Tektronix text layer, whose cursor this terminal's plotter never moves.
        Assert.True(emulator.TektronixText == null || emulator.TektronixText.Count == 0,
            "the 4014's text went to the xterm Tektronix text layer");
    }

    [Fact]
    public void AVt340HoldsHostInputBackUntilThePickEnds()
    {
        // "In GIN mode, the terminal buffers all host input until you leave GIN mode. You can only
        // leave GIN mode from the keyboard." EK-VT3XX-GP-002 page 220 (BUGS.md B70).
        var emulator = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        var sent = new List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);

        // ESC SUB and text after it in ONE chunk: the rest of the chunk must be held too.
        var chunk = new List<byte>(EnterDecTekAndGin);
        chunk.AddRange(System.Text.Encoding.ASCII.GetBytes("held"));
        chunk.Add(0x1B);
        chunk.Add(0x05);   // ESC ENQ - a status request, held like the rest
        emulator.ProcessData(chunk.ToArray());
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("more"));

        Assert.True(emulator.TektronixGinActive);
        Assert.True(emulator.TektronixText == null || emulator.TektronixText.Count == 0,
            "text was shown while the pick was waiting");
        Assert.Empty(sent);

        emulator.MoveTektronixCrosshair(100, 100);
        Assert.True(emulator.SendTektronixGinPick((byte)'a'));

        // The pick report first, then the held status request's answer, then the held text.
        Assert.Equal(2, sent.Count);
        Assert.Equal((byte)'a', sent[0][0]);
        Assert.NotNull(emulator.TektronixText);
        Assert.Equal(8, emulator.TektronixText!.Count);
    }

    [Fact]
    public void AVt340HidesTheTextCursorWhileItDrawsLines()
    {
        // Ronny's decision, 11 December 2026: the VT340 manual does not say, and the text cursor
        // is hidden in graph mode (GS) and shown again in alpha mode (US).
        var emulator = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        var o = new List<byte> { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1D };
        TekPoint(o, 100, 100);
        TekPoint(o, 200, 200);
        emulator.ProcessData(o.ToArray());

        Assert.False(emulator.LatestFrame!.CursorVisible, "the cursor shows in graph mode");
        Assert.True(emulator.Cursor.Visible, "the host's own cursor setting was changed");

        emulator.ProcessData(new byte[] { 0x1F });
        Assert.True(emulator.LatestFrame!.CursorVisible, "the cursor stays hidden in alpha mode");
    }

    [Fact]
    public void AnXtermDoesNotHoldHostInputBackDuringAPick()
    {
        // The hold-back is the VT340's (manual page 220). xterm's is not verified, so xterm keeps
        // acting on host data at once, as it did before.
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var chunk = new List<byte>(EnterDecTekAndGin);
        chunk.AddRange(System.Text.Encoding.ASCII.GetBytes("now"));
        emulator.ProcessData(chunk.ToArray());

        Assert.True(emulator.TektronixGinActive);
        Assert.NotNull(emulator.TektronixText);
        Assert.Equal(3, emulator.TektronixText!.Count);
    }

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
