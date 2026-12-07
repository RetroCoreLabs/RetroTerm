//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Pins the TD720 board's five ROM fonts as extracted from ROM U53.
/// </summary>
/// <remarks>
/// The extraction was checked on 7 December 2026: decoding font 0 again from the ROM file gave all
/// 95 characters of the table as it had been, and fonts 1 to 4 differ from font 0 only in the
/// national positions listed here.
/// </remarks>
public class Td720TextFontTests
{
    // The positions each font changes, read from the extraction: 5B-5E and 7B-7E in all four, plus
    // 24 in font 2, 40 in font 3 and 23 in font 4.
    private static readonly int[][] NationalPositions =
    {
        new int[0],
        new[] { 0x5B, 0x5C, 0x5D, 0x5E, 0x7B, 0x7C, 0x7D, 0x7E },
        new[] { 0x24, 0x5B, 0x5C, 0x5D, 0x5E, 0x7B, 0x7C, 0x7D, 0x7E },
        new[] { 0x40, 0x5B, 0x5C, 0x5D, 0x5E, 0x7B, 0x7C, 0x7D, 0x7E },
        new[] { 0x23, 0x5B, 0x5C, 0x5D, 0x5E, 0x7B, 0x7C, 0x7D, 0x7E },
    };

    [Fact]
    public void TheFontsDifferFromFontZeroOnlyInTheirNationalPositions()
    {
        for (int font = 1; font < Td720TextFont.RomFonts; font++)
        {
            for (int code = 0x20; code <= 0x7E; code++)
            {
                bool same = SameGlyph(font, code);
                bool national = System.Array.IndexOf(NationalPositions[font], code) >= 0;
                Assert.True(same != national, $"font {font} code {code:X2}: same as font 0 = {same}, national = {national}");
            }
        }
    }

    [Fact]
    public void FontOnesLeftBracketIsTheRomsGlyph()
    {
        // Font 1, 5Bh, top row first, as the ROM at 3028 + 3Bh * 6 holds it.
        string[] rows = { "..####.", ".#.#...", "#...#..", "######.", "#...#..", "#...###" };
        for (int top = 0; top < Td720TextFont.Rows; top++)
        {
            for (int column = 0; column < Td720TextFont.Columns; column++)
            {
                Assert.Equal(rows[top][column] == '#', Td720TextFont.IsLit(1, 0x5B, column, Td720TextFont.Rows - 1 - top));
            }
        }
    }

    private static bool SameGlyph(int font, int code)
    {
        if (Td720TextFont.DrawsLower(font, code) != Td720TextFont.DrawsLower(0, code)) return false;
        for (int row = 0; row < Td720TextFont.Rows; row++)
        {
            for (int column = 0; column < Td720TextFont.Columns; column++)
            {
                if (Td720TextFont.IsLit(font, code, column, row) != Td720TextFont.IsLit(0, code, column, row)) return false;
            }
        }

        return true;
    }
}
