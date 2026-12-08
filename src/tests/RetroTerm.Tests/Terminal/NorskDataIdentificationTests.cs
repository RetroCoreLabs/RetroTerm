//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Answering <c>ESC ENQ</c> the way the TDV 2200/9 S graphics board (TD720) does.
/// </summary>
/// <remarks>
/// Read from the board's ROM in Ghidra (TDV2200-graphics; Ronny, 5 December 2026: do what the ROM
/// does). <c>07BA</c>: status byte <c>31h</c> (+4 in text mode, +2 with a margin), then x and y
/// (<c>0741</c>/<c>0775</c>: bits 5-9 + 20h, bits 0-4 + 20h, x first), scaled from dots back to
/// Tektronix units with rounding (<c>0BB6</c>), then the end bytes at <c>F0A7</c>/<c>F0A8</c>
/// unless <c>FF</c> (<c>0764</c>). Reset: CR and none. <c>ESC " p1;p2 l</c> sets them
/// (<c>03EB</c>), a missing number counting as 0 (<c>04FF</c> clears them first).
///
/// The ND test program GRAPHIC-TERM sends <c>ESC "13;10l</c> before <c>ESC ENQ</c>, so it gets
/// 5 + CR + LF = 7 bytes, which is the seven its validator needs. Until 5 December 2026 RetroTerm
/// read the last two as fixed "model bytes" 40h 40h (BUGS.md B54, B59).
///
/// A C0 arriving inside an escape sequence executes without abandoning it, which is what lets
/// <c>ESC ENQ</c> be told from a bare <c>ENQ</c>.
/// </remarks>
public class NorskDataIdentificationTests
{
    private static (TDV2200Emulator Emulator, List<byte[]> Sent) Build()
    {
        var emulator = new TDV2200Emulator(20, 4);
        var sent = new List<byte[]>();
        emulator.DataToSend += bytes => sent.Add(bytes);
        return (emulator, sent);
    }

    private static void Feed(TDV2200Emulator emulator, params byte[] bytes)
        => emulator.ProcessData(bytes);

    private static void Feed(TDV2200Emulator emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    private const byte Esc = 0x1B;
    private const byte Enq = 0x05;

    private static (int X, int Y) DecodeXy(byte[] reply)
    {
        int x = ((reply[1] - 0x20) << 5) | (reply[2] - 0x20);
        int y = ((reply[3] - 0x20) << 5) | (reply[4] - 0x20);
        return (x, y);
    }

    [Fact]
    public void AfterResetTheReplyIsFiveBytesAndCr()
    {
        var (emulator, sent) = Build();

        Feed(emulator, Esc, Enq);

        Assert.Single(sent);
        Assert.Equal(6, sent[0].Length);
        Assert.Equal(0x0D, sent[0][5]);
    }

    [Fact]
    public void ABareEnqIsNotAnswered()
    {
        var (emulator, sent) = Build();

        Feed(emulator, Enq);

        Assert.Empty(sent);
    }

    [Fact]
    public void TheStatusByteSaysTextModeOrGraphicsMode()
    {
        // 31h, plus 4 in text (alpha) mode (07CB).
        var (emulator, sent) = Build();

        Feed(emulator, Esc, Enq);
        Feed(emulator, 0x1D, 0x2C, 0x66, 0x30, 0x40);   // GS, then a point: graphics mode
        Feed(emulator, Esc, Enq);

        Assert.Equal(0x35, sent[0][0]);
        Assert.Equal(0x31, sent[1][0]);
    }

    [Fact]
    public void TheReplyCarriesTheDrawingPositionAfterTheBoardsRoundTrip()
    {
        // GS to x 512, y 390. The board keeps dots: x 512 -> 360 -> 512, y 390 -> 168 -> 391
        // (0BB6 rounding both ways, 719/1023 and 335/779).
        var (emulator, sent) = Build();

        Feed(emulator, 0x1D, 0x2C, 0x66, 0x30, 0x40);
        Feed(emulator, Esc, Enq);

        (int x, int y) = DecodeXy(sent[0]);
        Assert.Equal(512, x);
        Assert.Equal(391, y);
    }

    [Fact]
    public void TheDetectionBurstGetsSevenBytesEndingCrLf()
    {
        // GRAPHIC-TERM's burst: ESC "13;10l sets the end bytes to CR LF, then ESC ENQ asks.
        var (emulator, sent) = Build();

        Feed(emulator, "\u001f\u001b\"13;10l");
        Feed(emulator, "\u001b\"5d");
        Feed(emulator, Esc, Enq);

        Assert.Single(sent);
        Assert.Equal(7, sent[0].Length);
        Assert.Equal(0x0D, sent[0][5]);
        Assert.Equal(0x0A, sent[0][6]);
    }

    [Fact]
    public void AMissingSecondEndByteIsZero()
    {
        var (emulator, sent) = Build();

        Feed(emulator, "\u001f\u001b\"13l");
        Feed(emulator, Esc, Enq);

        Assert.Equal(7, sent[0].Length);
        Assert.Equal(0x0D, sent[0][5]);
        Assert.Equal(0x00, sent[0][6]);
    }

    [Fact]
    public void WithoutTheGraphicsBoardEscEnqIsNotAnswered()
    {
        var (emulator, sent) = Build();
        emulator.GraphicsBoardFitted = false;

        Feed(emulator, Esc, Enq);

        Assert.Empty(sent);
    }

    [Fact]
    public void TheDetectionBurstDrawsNothingOnScreen()
    {
        // Before the ground mode existed, ESC "5d printed a 'd' and ESC "13;10l printed "3;10l".
        var (emulator, _) = Build();

        Feed(emulator, "\u001f\u001b\"13;10l");
        Feed(emulator, "\u001b\"5d");

        var buffer = emulator.GetBuffer();
        for (int col = 0; col < buffer.Width; col++)
        {
            Assert.True(buffer.GetCell(0, col).IsEmpty,
                $"column {col} should be empty; a detection probe must leave no marks");
        }
    }

    [Fact]
    public void AskingTwiceAnswersTwice()
    {
        var (emulator, sent) = Build();

        Feed(emulator, Esc, Enq);
        Feed(emulator, Esc, Enq);

        Assert.Equal(2, sent.Count);
        Assert.Equal(6, sent[0].Length);
        Assert.Equal(6, sent[1].Length);
    }
}
