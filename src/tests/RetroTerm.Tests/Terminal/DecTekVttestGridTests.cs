//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//
using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// vttest's Tektronix grid in the xterm and VT340 Tektronix mode (DECTEK), from bytes recorded off
/// the wire (BUGS.md B71 and B72).
/// </summary>
/// <remarks>
/// <para>
/// vttest 20251205, menu 11.8.6 "Draw a grid", run on ubuntu18 in an xterm tab on 10 December
/// 2026. It sent, in order: ESC FF, ESC FF, ESC ETX, CSI ? 38 h, then for every line a pattern
/// (ESC ` or ESC a, b, c), GS, start, GS, BEL, end; then US, ESC ETX and its menu as VT text.
/// </para>
/// <para>
/// The window stayed empty. Three things were wrong: GS BEL xy moved instead of drawing (B71), ESC c
/// (short dash) ran the VT reset and left Tektronix mode (B72), and ESC ETX, xterm's way back to
/// the VT terminal, was ignored, so the menu went to the Tektronix screen (B72).
/// </para>
/// </remarks>
public class DecTekVttestGridTests
{
    private static byte[] RecordedStart() => new byte[]
    {
        0x1B, 0x0C, 0x1B, 0x0C, 0x1B, 0x03,
        0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68,                 // CSI ? 38 h
        0x1B, 0x60,                                         // ESC ` solid
        0x1D, 0x20, 0x60, 0x60, 0x20, 0x40,                 // GS, start
        0x1D, 0x07, 0x20, 0x63, 0x60, 0x3F, 0x5F,           // GS BEL, end
        0x1B, 0x63,                                         // ESC c short dash
        0x1D, 0x24, 0x60, 0x70, 0x20, 0x40,
        0x1D, 0x07, 0x24, 0x63, 0x70, 0x3F, 0x5F,
    };

    private static byte[] RecordedEnd() => new byte[]
    {
        0x1F, 0x1B, 0x03,                                   // US, ESC ETX
        0x1B, 0x5B, 0x32, 0x4A,                             // CSI 2 J
        0x1B, 0x5B, 0x33, 0x3B, 0x31, 0x30, 0x48,           // CSI 3 ; 10 H
        (byte)'M', (byte)'e', (byte)'n', (byte)'u',
    };

    private static TerminalEmulatorBase NewVt340() => EmulatorFactory.CreateEmulator("VT340", 80, 24, 100);

    private static int LitPixels(TerminalEmulatorBase emulator)
    {
        var plane = emulator.Graphics!.FindPlane("dectek");
        Assert.NotNull(plane);
        int lit = 0;
        for (int y = 0; y < plane!.Height; y++)
        {
            for (int x = 0; x < plane.Width; x++)
            {
                if (!plane.Surface.GetPixel(x, y).IsTransparent) lit++;
            }
        }

        return lit;
    }

    private static string Row(TerminalEmulatorBase emulator, int row)
    {
        var text = new StringBuilder();
        var buffer = emulator.GetBuffer();
        for (int col = 0; col < buffer.Width; col++)
        {
            uint cp = buffer.GetCell(row, col).Codepoint;
            text.Append(cp == 0 ? ' ' : (char)cp);
        }

        return text.ToString();
    }

    [Fact]
    public void EscCIsTheShortDashPatternNotAResetWhileInTektronixMode()
    {
        var emulator = NewVt340();

        emulator.ProcessData(RecordedStart());

        Assert.True(emulator.TektronixMode, "ESC c must not reset the terminal out of Tektronix mode");
    }

    [Fact]
    public void TheGridLinesDraw()
    {
        var emulator = NewVt340();

        emulator.ProcessData(RecordedStart());

        Assert.True(LitPixels(emulator) > 100, "the grid lines are GS BEL vectors and must draw");
    }

    [Fact]
    public void EscEtxGoesBackToTheVtTerminalAndTheMenuShows()
    {
        var emulator = NewVt340();

        emulator.ProcessData(RecordedStart());
        emulator.ProcessData(RecordedEnd());

        Assert.False(emulator.TektronixMode, "ESC ETX must leave Tektronix mode");
        Assert.StartsWith("         Menu", Row(emulator, 2));
    }

    [Fact]
    public void OnAVt340CsiTwoJAfterEscEtxErasesTheGridWithTheText()
    {
        // Live run, 10 December 2026: vttest draws the grid, then at once US, ESC ETX, CSI 2 J and
        // its menu, so the window showed only the menu. That is RIGHT for a VT340: text and graphics
        // are one bitmap, and erase-all takes both (HandleEraseInDisplay mode 2). vttest is written
        // for xterm, whose Tektronix picture is a separate window that CSI 2 J does not reach.
        var emulator = NewVt340();

        emulator.ProcessData(RecordedStart());
        Assert.True(LitPixels(emulator) > 100, "the grid is drawn first");

        emulator.ProcessData(RecordedEnd());
        Assert.Equal(0, LitPixels(emulator));
    }

    [Fact]
    public void TheWholeRecordedGridDrawsOnAnXtermToo()
    {
        // The live run was in an XTERM tab, not a VT340 one: same class, another profile.
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);

        emulator.ProcessData(RecordedStart());

        Assert.True(emulator.TektronixMode);
        Assert.True(LitPixels(emulator) > 100, "the grid must draw on an xterm too");
    }

    [Fact]
    public void EscEnqInTektronixModeAnswersWithFiveBytes()
    {
        // A second live run (10 December 2026) went differently: vttest sent CSI ? 38 h, ESC FF,
        // BS, ESC ENQ and then WAITED for the answer before drawing. With no answer the window
        // stayed empty. The answer is a status byte and a four-byte position. On XTERM the status
        // is xterm's: 34h, plus 02h in margin 2, where BS from home has just put the cursor (xterm 406
        // Tekproc.c CASE_REPORT and TCursorBack; BUGS.md B75).
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        byte[]? sent = null;
        emulator.DataToSend += data => sent = data;

        emulator.ProcessData(new byte[]
        {
            0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68,   // CSI ? 38 h
            0x1B, 0x0C, 0x08, 0x1B, 0x05,         // ESC FF, BS, ESC ENQ
        });

        Assert.NotNull(sent);
        Assert.Equal(5, sent!.Length);
        Assert.Equal(0x36, sent[0]);
    }

    [Fact]
    public void EscFfInTektronixModeErasesThePicture()
    {
        var emulator = NewVt340();
        emulator.ProcessData(RecordedStart());
        Assert.True(LitPixels(emulator) > 0);

        emulator.ProcessData(new byte[] { 0x1B, 0x0C });

        Assert.Equal(0, LitPixels(emulator));
    }
}
