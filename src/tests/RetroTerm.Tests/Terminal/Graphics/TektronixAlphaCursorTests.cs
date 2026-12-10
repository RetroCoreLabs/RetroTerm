//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Graphics;

using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// The 4014 beam and alpha cursor, and the ESC ENQ answer built from it. Ronny's report, 10 December
/// 2026: vttest's "mouse clicks, drawing lines between" drew each line a quarter of the way to the
/// click. vttest works out its scale from ESC ENQ after ESC FF BS and after ESC FF LF (tek4014.c,
/// tek_get_screensize); RetroTerm answered x 0, y 779 to both, so vttest fell back to scale 1. The
/// expected answers are xterm's, worked out from xterm 406 Tekproc.c (TektronixAlphaCursor).
/// </summary>
public class TektronixAlphaCursorTests
{
    private static (int X, int Y) Ask(byte[] moves)
    {
        var e = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var sent = new List<byte[]>();
        e.DataToSend += d => sent.Add(d);
        e.ProcessData(new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68 });   // CSI ? 38 h
        e.ProcessData(moves);
        e.ProcessData(new byte[] { 0x1B, 0x05 });                           // ESC ENQ
        Assert.Single(sent);
        byte[] r = sent[0];
        return (((r[1] & 31) << 5) | (r[2] & 31), ((r[3] & 31) << 5) | (r[4] & 31));
    }

    [Fact]
    public void BackspaceFromHomeWrapsToTheFarRightAsVttestExpects()
    {
        // ESC FF homes to (0, 34 x 88); BS wraps past the top into margin 2, line 0, column 73.
        Assert.Equal((1022, 0), Ask(new byte[] { 0x1B, 0x0C, 0x08 }));
    }

    [Fact]
    public void LineFeedFromHomeGoesDownOneLargeLine()
    {
        Assert.Equal((0, 726), Ask(new byte[] { 0x1B, 0x0C, 0x0A }));
    }

    [Fact]
    public void APlottedPointMovesTheBeamAndTheAnswerFollowsIt()
    {
        // GS, point (x 300, y 200), US: the answer is that point.
        Assert.Equal((300, 200), Ask(new byte[] { 0x1D, 0x26, 0x68, 0x29, 0x4C, 0x1F }));
    }

    [Fact]
    public void CarriageReturnGoesToTheLeftOfTheCurrentMargin()
    {
        var c = new TektronixAlphaCursor();
        c.Back();                // into margin 2
        c.CarriageReturn();
        Assert.True(c.InSecondMargin);
        Assert.Equal(TektronixAlphaCursor.FullWidth / 2, c.X);
    }

    [Fact]
    public void PrintingPastTheRightEdgeStartsTheLineBelow()
    {
        var c = new TektronixAlphaCursor();
        for (int i = 0; i < 74; i++) c.Forward();
        Assert.Equal(0, c.X);
        Assert.Equal(33 * 88, c.Y);
    }

    [Fact]
    public void TheSmallSizeStepsBySmallCharacters()
    {
        var c = new TektronixAlphaCursor();
        c.SetSize(3);
        c.Forward();
        Assert.Equal(31, c.X);
    }
}
