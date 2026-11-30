//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// A few known codes in each TDV character set give the Unicode character the ROM draws.
/// </summary>
/// <remarks>
/// The tables are in TdvCharacterGenerator, each read off the ROM glyphs in FontTDV2200.cs and
/// FontTDV2215.cs. These pin a sample of each so a slip in a table shows up here.
/// </remarks>
public class TdvCharacterGeneratorTests
{
    [Theory]
    [InlineData(0, 0x41, 0, 'A')]            // set 1, plain ASCII
    [InlineData(0, 0x5B, 1, 'Æ')]            // set 1, Norwegian
    [InlineData(0, 0x7E, 3, 'ß')]            // set 1, German
    [InlineData(2, 0x21, 0, 'α')]            // set 2, Greek
    [InlineData(2, 0x3A, 0, 'Ω')]
    [InlineData(2, 0x53, 0, '√')]            // set 2, mathematics
    [InlineData(2, 0x67, 0, '┌')]            // set 2, box drawing
    [InlineData(2, 0x79, 0, '→')]            // set 2, arrows
    [InlineData(3, 0x40, 0, 'À')]            // font 3, accented capitals
    [InlineData(3, 0x6A, 0, 'ó')]
    public void Tdv2200KnownCodes(int set, int code, int variant, char expected)
    {
        Assert.Equal((uint)expected, TdvCharacterGenerator.ToUnicode(TdvCharacterRom.Tdv2200, (byte)set, (uint)code, variant));
    }

    [Theory]
    [InlineData(0, 0x5D, 2, 0x00C5)]         // set 1, Swedish Å
    [InlineData(2, 0x21, 0, 0x1FB00)]        // sextant, top left only
    [InlineData(2, 0x35, 0, 0x258C)]         // left column
    [InlineData(2, 0x5F, 0, 0x2588)]         // full block
    [InlineData(2, 0x60, 0, 0x2500)]         // ─
    [InlineData(2, 0x6A, 0, 0x2502)]         // │
    [InlineData(3, 0x02, 0, 0x00B2)]         // raised 2
    [InlineData(3, 0x13, 0, 0x2083)]         // lowered 3
    [InlineData(4, 0x1B, 0, 0x241B)]         // control picture for ESC
    public void Tdv2215KnownCodes(int set, int code, int variant, int expected)
    {
        Assert.Equal((uint)expected, TdvCharacterGenerator.ToUnicode(TdvCharacterRom.Tdv2215, (byte)set, (uint)code, variant));
    }

    [Theory]
    [InlineData(TdvCharacterRom.Tdv2200, 2, 0x45)]   // a rising bar
    [InlineData(TdvCharacterRom.Tdv2200, 3, 0x3C)]   // a dot grid
    [InlineData(TdvCharacterRom.Tdv2215, 2, 0x79)]   // a dot shade
    [InlineData(TdvCharacterRom.Tdv2215, 3, 0x1C)]   // lowered capital A
    public void APictureWithNoUnicodeGetsAPrivateCode(TdvCharacterRom rom, int set, int code)
    {
        uint unicode = TdvCharacterGenerator.ToUnicode(rom, (byte)set, (uint)code, 0);
        Assert.True(TdvCharacterGenerator.IsWithoutUnicode(unicode), "U+" + unicode.ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
    }
}
