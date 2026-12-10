//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//
using System.Collections.Generic;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// GS BEL xy draws a vector instead of moving (BUGS.md B71).
/// </summary>
/// <remarks>
/// <para>
/// Tektronix 4110/4120 Series Command Reference (070-5141-01, page 7-13): "A BEL in vector mode
/// sets the move/draw flag to draw, so that GS BEL xy causes a vector to be drawn from the current
/// position to the specified xy coordinate."
/// </para>
/// <para>
/// The bytes are vttest 20251205's own (menu 11.8.6, "Draw a grid"), recorded off the wire from
/// ubuntu18 on 10 December 2026: GS, 20 60 60 20 40, GS, BEL, 20 63 60 3F 5F. Without the rule the
/// whole grid was moves and the screen stayed empty.
/// </para>
/// <para>
/// The TDV 2200's TD720 board does not do it: its drawing loop sends BEL to 0EF9, which only passes
/// the bell (link byte 85h) to the main board (board ROM 067141, 0252). So the rule is a switch, on
/// for the Tektronix 4014 and the xterm-style Tektronix mode, off for the board.
/// </para>
/// </remarks>
public class TektronixBellDrawsTests
{
    private static readonly byte[] VttestGridLine =
    {
        0x1D, 0x20, 0x60, 0x60, 0x20, 0x40,
        0x1D, 0x07, 0x20, 0x63, 0x60, 0x3F, 0x5F,
    };

    /// <summary>
    /// Feeds the bytes and records, for every point, whether it started a figure (a move).
    /// </summary>
    private static List<bool> MovesFor(TektronixVectorDecoder decoder, byte[] bytes, out int bellsPassedOn)
    {
        var moves = new List<bool>();
        decoder.PointReady += (x, y) => moves.Add(decoder.NextPointStartsAFigure);
        bellsPassedOn = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            bool consumed = decoder.Consume(bytes[i]);
            if (bytes[i] == 0x07 && !consumed) bellsPassedOn++;
        }

        return moves;
    }

    [Fact]
    public void WithTheRuleTheSecondPointOfVttestsGridLineDraws()
    {
        var decoder = new TektronixVectorDecoder { BellDrawsNextVector = true };

        List<bool> moves = MovesFor(decoder, VttestGridLine, out int bells);

        Assert.Equal(2, moves.Count);
        Assert.True(moves[0], "the point after the first GS moves");
        Assert.False(moves[1], "the point after GS BEL must draw");
        Assert.Equal(1, bells);   // the BEL still reaches the caller, which rings the bell
    }

    [Fact]
    public void TheTdvBoardDefaultKeepsBothPointsAsMoves()
    {
        var decoder = new TektronixVectorDecoder();

        List<bool> moves = MovesFor(decoder, VttestGridLine, out _);

        Assert.Equal(2, moves.Count);
        Assert.True(moves[0]);
        Assert.True(moves[1], "the TD720 board only rings the bell on BEL (ROM 0252 -> 0EF9)");
    }

    [Fact]
    public void ABellInAlphaModeChangesNothing()
    {
        var decoder = new TektronixVectorDecoder { BellDrawsNextVector = true };

        // BEL before GS, while still in alpha: the first point after GS must still move.
        List<bool> moves = MovesFor(decoder, new byte[] { 0x07, 0x1D, 0x20, 0x60, 0x20, 0x40 }, out _);

        Assert.Single(moves);
        Assert.True(moves[0]);
    }
}
