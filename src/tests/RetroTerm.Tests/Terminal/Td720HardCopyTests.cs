//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The TD720 board's hard copy, read in board ROM 067142 (2737, 2749, 25E1, 2875, 2924) on
/// 8 December 2026.
/// </summary>
public class Td720HardCopyTests
{
    private static List<byte> Copy(Td720Picture picture, int top, int bottom, bool turned = false, bool stretched = false)
    {
        var output = new List<byte>();
        Assert.True(Td720HardCopy.Write(picture, top, bottom, turned, stretched, output));
        return output;
    }

    [Fact]
    public void AnEmptyOneLineBandIsTheStartOneLineAndTheEnd()
    {
        // Rows 7 to 0: one band. ESC A 8, LF ESC K 720 (D0 02), 720 zero bytes, CR LF.
        var output = Copy(new Td720Picture(), 7, 0);

        Assert.Equal(3 + 5 + 720 + 2, output.Count);
        Assert.Equal(new byte[] { 0x1B, 0x41, 0x08, 0x0A, 0x1B, 0x4B, 0xD0, 0x02 }, output.GetRange(0, 8).ToArray());
        Assert.Equal(0x0D, output[output.Count - 2]);
        Assert.Equal(0x0A, output[output.Count - 1]);
    }

    [Fact]
    public void TheWholePictureIsFortyTwoLines()
    {
        // ESC ETB copies rows 335 to 0: 336 rows, 42 bands of 8.
        var output = Copy(new Td720Picture(), 335, 0);
        Assert.Equal(3 + (42 * (5 + 720)) + 2, output.Count);
    }

    [Fact]
    public void TheTopDotOfAColumnIsTheHighBit()
    {
        // Upright: columns left to right, 8 rows from the top down, the first dot shifted in first.
        var picture = new Td720Picture();
        picture.WriteDot(0, 7);   // column 0, top row of the band
        picture.WriteDot(3, 0);   // column 3, bottom row of the band
        var output = Copy(picture, 7, 0);

        Assert.Equal(0x80, output[8]);
        Assert.Equal(0x00, output[9]);
        Assert.Equal(0x01, output[8 + 3]);
    }

    [Fact]
    public void RowsBelowTheBottomPrintBlank()
    {
        // Rows 11 to 2 are 10 rows: the second band has rows 3 and 2, and rows 1 and 0 below the
        // bottom are sent as 0 (2702) even where the picture has dots.
        var picture = new Td720Picture();
        picture.WriteDot(3, 11);
        picture.WriteDot(2, 2);
        picture.WriteDot(0, 1);
        picture.WriteDot(1, 0);
        var output = Copy(picture, 11, 2);

        Assert.Equal(0x80, output[8 + 3]);
        int second = 8 + 720 + 5;
        Assert.Equal(0x40, output[second + 2]);
        Assert.Equal(0x00, output[second]);
        Assert.Equal(0x00, output[second + 1]);
        Assert.Equal(3 + (2 * 725) + 2, output.Count);
    }

    [Fact]
    public void TheTopBelowTheBottomSendsNothing()
    {
        var output = new List<byte>();
        Assert.False(Td720HardCopy.Write(new Td720Picture(), 3, 10, false, false, output));
        Assert.Empty(output);
    }

    [Fact]
    public void TheRowsAreClamped()
    {
        // 18C2: 999 is 335 and -5 is 0, so this is the whole picture.
        var output = Copy(new Td720Picture(), 999, -5);
        Assert.Equal(3 + (42 * (5 + 720)) + 2, output.Count);
    }

    [Fact]
    public void TurnedColumnsRunDownFromTheRightEdge()
    {
        // 27D6: start at (719, top); a column steps down a row, a dot steps one left. Rows 7..0
        // turned are 8 columns per line and 720 / 8 = 90 lines.
        var picture = new Td720Picture();
        picture.WriteDot(719, 7);   // column 0, first dot
        picture.WriteDot(712, 6);   // column 1, eighth dot
        var output = Copy(picture, 7, 0, turned: true);

        Assert.Equal(3 + (90 * (5 + 8)) + 2, output.Count);
        Assert.Equal(new byte[] { 0x0A, 0x1B, 0x4B, 0x08, 0x00 }, output.GetRange(3, 5).ToArray());
        Assert.Equal(0x80, output[8]);
        Assert.Equal(0x01, output[9]);
    }

    [Fact]
    public void StretchedTurnedAddsTheAndOfTwoBytesEveryThird()
    {
        // 28AD: every third byte is followed by the AND of it and the one before; the count is
        // n + n / 3 (2938).
        var picture = new Td720Picture();
        for (int x = 712; x <= 719; x++)
        {
            picture.WriteDot(x, 5);   // column 2: all 8 dots
            picture.WriteDot(x, 4);   // column 3: all 8 dots
        }

        picture.WriteDot(719, 6);     // row 6: the first dot only

        var output = Copy(picture, 8, 0, turned: true, stretched: true);

        // Rows 8..0 are 9 columns: count 9 + 9 / 3 = 12 = 0C 00.
        Assert.Equal(new byte[] { 0x0A, 0x1B, 0x4B, 0x0C, 0x00 }, output.GetRange(3, 5).ToArray());

        // Columns are rows 8, 7, 6, 5, 4, 3: 00 00 80 FF FF 00. The third and the sixth byte are
        // each sent after an extra one, the AND of the byte before and itself.
        Assert.Equal(0x00, output[8]);    // row 8
        Assert.Equal(0x00, output[9]);    // row 7
        Assert.Equal(0x00, output[10]);   // extra: 00 AND 80
        Assert.Equal(0x80, output[11]);   // row 6
        Assert.Equal(0xFF, output[12]);   // row 5
        Assert.Equal(0xFF, output[13]);   // row 4
        Assert.Equal(0x00, output[14]);   // extra: FF AND 00
        Assert.Equal(0x00, output[15]);   // row 3
    }

    [Fact]
    public void StretchedUprightDoublesEachDot()
    {
        // 26BA-26ED: after each dot an extra dot, that dot AND the next row's dot, read without a
        // step; a band takes 4 rows.
        var picture = new Td720Picture();
        picture.WriteDot(0, 3);
        picture.WriteDot(0, 2);
        picture.WriteDot(1, 3);
        var output = Copy(picture, 3, 0, stretched: true);

        // Column 0: row3=1, extra (row2 AND 1)=1, row2=1, extra(row1 AND 1)=0, row1=0, 0, row0=0, 0.
        Assert.Equal(0xE0, output[8]);
        // Column 1: row3=1, extra (row2=0 AND 1)=0, then zeros.
        Assert.Equal(0x80, output[9]);
        // 4 rows used per band: rows 3..0 is one band.
        Assert.Equal(3 + 725 + 2, output.Count);
    }
}
