//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Fonts;
using Xunit;

namespace RetroTerm.Tests.Fonts;

/// <summary>
/// Pins the TDV 2200 font glyphs that once differed from the terminal's character-generator ROM
/// U63 (965115 -2-) to that ROM's bytes (BUGS.md B68).
/// </summary>
/// <remarks>
/// Glyph n of <see cref="FontTDV2200"/> is U63 at 16 times n, one byte per scan line, bit 7 the
/// leftmost dot. On 9 December 2026 every one of the font's 1018 glyphs was compared with the ROM
/// dump and these 28 differed: the font had a grid of dots where the ROM has a letter or a symbol
/// (13C-13F are the Icelandic letters used for @ [ ` and the left brace), and 100h, the # of
/// page 1, sat one scan line too low. The bytes below are copied from the dump, because the
/// repository holds no ROM files. The other 990 glyphs already matched.
/// </remarks>
public class Tdv2200FontMatchesCharacterRomTests
{
    /// <summary>
    /// Each glyph number with its 16 bytes in U63.
    /// </summary>
    public static TheoryData<int, string> RomGlyphs => new()
    {
        { 0x100, "28 28 28 FE 28 FE 28 28 28 00 00 00 00 00 00 00" },
        { 0x13C, "00 F8 44 42 42 F2 42 42 44 F8 00 00 00 00 00 00" },
        { 0x13D, "00 E0 40 7C 42 42 42 7C 40 E0 00 00 00 00 00 00" },
        { 0x13E, "00 50 20 50 18 24 44 44 44 38 00 00 00 00 00 00" },
        { 0x13F, "00 C0 40 40 5C 62 42 42 62 5C 40 40 40 00 00 00" },
        { 0x17F, "18 30 82 82 44 28 10 10 10 10 00 00 00 00 00 00" },
        { 0x1A2, "00 F8 44 42 42 F2 42 42 44 F8 00 00 00 00 00 00" },
        { 0x1AC, "00 E0 40 7C 42 42 42 7C 40 E0 00 00 00 00 00 00" },
        { 0x1B3, "00 50 20 50 18 24 44 44 44 38 00 00 00 00 00 00" },
        { 0x1BC, "00 C0 40 40 5C 62 42 42 62 5C 40 40 40 00 00 00" },
        { 0x2E0, "00 10 10 28 EE 44 28 54 6C 44 00 00 00 00 00 00" },
        { 0x2E1, "00 10 10 38 FE 7C 38 7C 6C 44 00 00 00 00 00 00" },
        { 0x2E2, "00 00 00 00 00 00 00 00 10 10 08 08 30 00 00 00" },
        { 0x2E3, "00 00 7C 38 10 FE 00 00 00 00 00 00 00 00 00 00" },
        { 0x2E4, "00 00 00 00 44 AA 10 00 00 00 00 00 00 00 00 00" },
        { 0x2E5, "00 00 00 0E 30 C0 30 0E 00 00 00 00 00 00 00 00" },
        { 0x2E6, "00 00 00 E0 18 06 18 E0 00 00 00 00 00 00 00 00" },
        { 0x2E7, "00 FE 92 92 92 92 92 92 92 FE 00 00 00 00 00 00" },
        { 0x2E8, "00 00 00 00 00 00 FF 00 00 00 00 00 00 00 00 00" },
        { 0x2E9, "00 00 00 00 00 00 3C 00 00 00 00 00 00 00 00 00" },
        { 0x2EA, "00 78 48 48 48 48 48 48 48 78 00 00 00 00 00 00" },
        { 0x2EB, "00 38 44 82 82 44 38 10 10 7C 10 10 00 00 00 00" },
        { 0x2EC, "00 00 0E 06 0A 38 44 82 44 38 00 00 00 00 00 00" },
        { 0x2ED, "00 00 00 02 00 08 00 20 00 80 00 00 00 00 00 00" },
        { 0x2EE, "00 7C 82 82 82 82 82 82 82 7C 00 00 00 00 00 00" },
        { 0x2EF, "00 00 38 44 44 44 44 38 00 00 00 00 00 00 00 00" },
        { 0x2F0, "00 00 00 00 38 7C 7C 38 00 00 00 00 00 00 00 00" },
        { 0x2F1, "00 38 44 BA 92 92 92 92 44 38 00 00 00 00 00 00" },
    };

    [Theory]
    [MemberData(nameof(RomGlyphs))]
    public void TheGlyphIsTheCharacterRomsGlyph(int glyph, string romBytes)
    {
        var font = new FontTDV2200();
        ushort[] glyphs = font.glyphs!;
        string[] want = romBytes.Split(' ');

        for (int row = 0; row < 16; row++)
        {
            ushort expected = Convert.ToUInt16(want[row], 16);
            ushort actual = glyphs[(glyph * 16) + row];
            Assert.True(
                expected == actual,
                $"glyph {glyph:X3} scan line {row}: U63 has {expected:X2}, the font has {actual:X2}");
        }
    }
}
