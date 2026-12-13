//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Terminal.Emulators.TDV;

/// <summary>
/// Which TDV character-generator ROM a terminal has, and so which picture each character code
/// shows in each of its character sets.
/// </summary>
public enum TdvCharacterRom
{
    /// <summary>
    /// The TDV 2200 ROM (RetroTerm.Core.Fonts.FontTDV2200).
    /// </summary>
    Tdv2200 = 0,

    /// <summary>
    /// The TDV 2215 ROM (RetroTerm.Core.Fonts.FontTDV2215).
    /// </summary>
    Tdv2215 = 1,
}

/// <summary>
/// The Unicode character that each TDV character-generator address shows, so that a cell can hold
/// the character the screen shows while the ROM font still finds its glyph.
/// </summary>
/// <remarks>
/// <para><b>What a TDV cell holds (30 November 2026)</b></para>
/// On the terminal a screen position holds a character-generator address: the character set
/// (<see cref="TerminalCell.FontNumber"/>) and the code the host sent. The picture comes from
/// the ROM at that address. RetroTerm keeps both, each in a field of its own:
/// <para>
/// - <see cref="TerminalCell.FontNumber"/>: the character set, as before.
/// </para>
/// <para>
/// - <see cref="TerminalCell.CharacterSet"/>: <see cref="RomCodeMarker"/> plus the 7-bit code. The
/// ROM font (BitmapFontRenderer) draws from this, so its pictures do not change.
/// </para>
/// <para>
/// - <see cref="TerminalCell.Codepoint"/>: the Unicode character the ROM picture shows, from the
/// tables below. Copy, paste, scrollback search, the MCP screen read and the TrueType font all
/// read this.
/// </para>
/// A ROM picture with no matching Unicode character gets a code in the Private Use Area,
/// <see cref="NoUnicodeBase"/> plus set times 0x80 plus code. It copies as that private
/// character (nothing pretends it is something else), and the TrueType font draws it from the
/// ROM dots instead of from the font.
///
/// <para><b>Why the marker bit</b></para>
/// The other numbers in <see cref="TerminalCell.CharacterSet"/> are all below 0x80 (soft font 3,
/// edge bars 4, System Operator 5, programmed symbols 6, APL 7, line-25 pictures 33 to 55), so a
/// value with bit 7 set cannot be mistaken for any of them.
///
/// <para><b>Where each table comes from</b></para>
/// Every entry was read off the ROM pictures in this repository - FontTDV2200.cs and
/// FontTDV2215.cs - by printing each glyph as dots and naming the character it draws
/// (30 November 2026). Where the manual names a set, it is cited on the table. An entry of 0
/// means "no Unicode character draws this", and the cell gets a private code.
/// </remarks>
public static class TdvCharacterGenerator
{
    /// <summary>
    /// Set in <see cref="TerminalCell.CharacterSet"/> when the low 7 bits hold the ROM code.
    /// </summary>
    public const byte RomCodeMarker = 0x80;

    /// <summary>
    /// The first Private Use Area code, for ROM pictures with no Unicode character.
    /// </summary>
    public const uint NoUnicodeBase = 0xE000;

    /// <summary>
    /// The number of character sets (font numbers 0 to 4) the private codes cover.
    /// </summary>
    private const int SetCount = 5;

    // ---------------------------------------------------------------------------------------
    // TDV 2200, character set 2 (font number 2, ROM glyphs 0x80 to 0xFF).
    // TDV-2200/9 User's Guide (docs\spec\TDV2200\OCR\TDV-2200_9-User-s_Guide-ND_combined.md),
    // section 10.2: "ESC A: CHARACTER SET 2 contains the Greek alphabet, mathematical characters
    // and graphic symbols." The OCR misreads the lead-in: the scan's figure in section 10.1 (page 32)
    // labels this set "ESC N Character set 2", and ESC N c writes c + 80h (U93 28C0), so it is ESC N,
    // not ESC A (checked 13 December 2026). Read off FontTDV2200 glyphs 0xA1 to 0xFE.
    // 0x45-0x48 (bars rising from the bottom, 4/7/10/14 of 16 dots) and 0x49-0x4C (one to four
    // stacked lines) have no Unicode character of the same shape; 0x38 (a single low dot that is
    // not a full stop's position) neither.
    // ---------------------------------------------------------------------------------------
    private static readonly uint[] Tdv2200Set2 = Build(0x21, new uint[]
    {
        0x03B1, 0x03B2, 0x03B3, 0x03B4, 0x03B5, 0x03B6, 0x03B7,                 // 21-27 α β γ δ ε ζ η
        0x03B8, 0x03B9, 0x03BA, 0x03BB, 0x03BC, 0x03BD, 0x03BE, 0x03C0,         // 28-2F θ ι κ λ μ ν ξ π
        0x03C1, 0x03C3, 0x03C4, 0x03C5, 0x03C6, 0x03C7, 0x03C8, 0x03C9,         // 30-37 ρ σ τ υ φ χ ψ ω
        0,      0x0398, 0x03A9, 0x03A8, 0x03A5, 0x03A0, 0x03A3, 0x22BF,         // 38-3F (dot) Θ Ω Ψ Υ Π Σ ⊿
        0x03A6, 0x0393, 0x039B, 0x03A7, 0x039E, 0,      0,      0,              // 40-47 Φ Γ Λ Χ Ξ (bars)
        0,      0,      0,      0,      0,      0x00B7, 0x00F7, 0x223C,         // 48-4F (bar, lines) · ÷ ∼
        0x2282, 0x2283, 0x222B, 0x221A, 0x2229, 0x222A, 0x00B1, 0x2248,         // 50-57 ⊂ ⊃ ∫ √ ∩ ∪ ± ≈
        0x221E, 0x2208, 0x00AC, 0x2264, 0x2265, 0x2260, 0x2220, 0x2016,         // 58-5F ∞ ∈ ¬ ≤ ≥ ≠ ∠ ‖
        0x2500, 0x2514, 0x2534, 0x2518, 0x251C, 0x253C, 0x2524, 0x250C,         // 60-67 ─ └ ┴ ┘ ├ ┼ ┤ ┌
        0x252C, 0x2510, 0x2502, 0x005B, 0x005C, 0x005D, 0x007B, 0x007D,         // 68-6F ┬ ┐ │ [ \ ] { }
        0x25CF, 0x002B, 0x0023, 0x21B2, 0x00A3, 0x00A7, 0x00A9, 0x25AB,         // 70-77 ● + # ↲ £ § © ▫
        0x25A1, 0x2192, 0x2190, 0x2191, 0x2193, 0x2196, 0x2261,                 // 78-7E □ → ← ↑ ↓ ↖ ≡
    });

    // ---------------------------------------------------------------------------------------
    // TDV 2200, font number 3 (ROM glyphs 0x100 to 0x17F).
    // The emulator calls this set "SS3/subscript" and the manual lists ESC 0 as "subscripts,
    // superscripts and other special characters", but the ROM holds accented Latin letters here
    // (BUGS.md B32). The table follows the ROM, because the ROM is what the screen shows.
    // Read off FontTDV2200 glyphs 0x121 to 0x17E. 0x2B and 0x2C (a dollar-like and a
    // two-diamond sign) and 0x3C-0x3F (dot grids, like the unassigned positions the manual
    // shows) have no Unicode character of that shape; 0x7C is a second pair of dots beside the
    // diaeresis at 0x7B, and which accent it is meant to be is not known.
    // ---------------------------------------------------------------------------------------
    private static readonly uint[] Tdv2200Set3 = WithNationalCodes(Build(0x21, new uint[]
    {
        0x00E3, 0x00F5, 0x017D, 0x0106, 0x010C, 0x0160, 0x017E,                 // 21-27 ã õ Ž Ć Č Š ž
        0x0107, 0x010D, 0x0161, 0,      0,      0x005B, 0x005C, 0x005D,         // 28-2F ć č š (?) (?) [ \ ]
        0x007B, 0x00A6, 0x007D, 0x0025, 0x0026, 0x2019, 0x005E, 0x005F,         // 30-37 { ¦ } % & ’ ^ _
        0x00BF, 0x00A1, 0x007C, 0x00B4, 0,      0,      0,      0,              // 38-3F ¿ ¡ | ´ (dot grids)
        0x00C0, 0x00C1, 0x00C2, 0x00C3, 0x0104, 0x00C8, 0x00C9, 0x1EBC,         // 40-47 À Á Â Ã Ą È É Ẽ
        0x00CB, 0x0118, 0x011E, 0x00CC, 0x00CD, 0x00CE, 0x0128, 0x0130,         // 48-4F Ë Ę Ğ Ì Í Î Ĩ İ
        0x00CF, 0x0143, 0x00D2, 0x00D3, 0x00D4, 0x015A, 0x015E, 0x00D9,         // 50-57 Ï Ń Ò Ó Ô Ś Ş Ù
        0x00DA, 0x0168, 0x00DD, 0x0178, 0x0179, 0x017B, 0x00E1, 0x00E2,         // 58-5F Ú Ũ Ý Ÿ Ź Ż á â
        0x0105, 0x00EA, 0x00EB, 0x0119, 0x011F, 0x00ED, 0x00EE, 0x0129,         // 60-67 ą ê ë ę ğ í î ĩ
        0x00EF, 0x0144, 0x00F3, 0x00F4, 0x015B, 0x015F, 0x00FA, 0x00FB,         // 68-6F ï ń ó ô ś ş ú û
        0x0169, 0x00FD, 0x00FF, 0x017A, 0x017C, 0x0060, 0x00B4, 0x02C6,         // 70-77 ũ ý ÿ ź ż ` ´ ˆ
        0x02DC, 0x02C7, 0x02D9, 0x00A8, 0,      0x02DA, 0x00B8,                 // 78-7E ˜ ˇ ˙ ¨ (two dots, set wider) ˚ ¸
    }));

    // ---------------------------------------------------------------------------------------
    // TDV 2215, character set 2 (font number 2, FontTDV2215.Charset2LineDrawing).
    // 0x20-0x5F: a cell of 2 x 3 blocks; the code minus 0x20 is six bits, bit 0 top left,
    // bit 1 top right, bit 2 middle left, bit 3 middle right, bit 4 bottom left, bit 5 bottom
    // right (read off the glyphs). Unicode 13 "Symbols for Legacy Computing" has these as the
    // sextants U+1FB00-U+1FB3B, in the same bit order, leaving out the four that already
    // existed: empty (space), left column (U+258C ▌), right column (U+2590 ▐) and full (U+2588 █).
    // 0x60-0x6C: box drawing. 0x6D-0x70 and 0x73-0x7E (short crosses, arrow heads, partial and
    // striped blocks, dot shades) have no Unicode character of that shape.
    // ---------------------------------------------------------------------------------------
    private static readonly uint[] Tdv2215Set2 = BuildTdv2215Set2();

    // ---------------------------------------------------------------------------------------
    // TDV 2215, character set 3 (font number 3, FontTDV2215.Charset3Subscript).
    // 0x00-0x0F raised, 0x10-0x1F lowered: digits 0-9, minus, plus and the capitals A B C D.
    // There is no subscript capital in Unicode, so 0x1C-0x1F are private. The rest of the set is
    // empty in the ROM.
    // ---------------------------------------------------------------------------------------
    private static readonly uint[] Tdv2215Set3 = Build(0x00, new uint[]
    {
        0x2070, 0x00B9, 0x00B2, 0x00B3, 0x2074, 0x2075, 0x2076, 0x2077,         // 00-07 ⁰ ¹ ² ³ ⁴ ⁵ ⁶ ⁷
        0x2078, 0x2079, 0x207B, 0x207A, 0x1D2C, 0x1D2E, 0xA7F2, 0x1D30,         // 08-0F ⁸ ⁹ ⁻ ⁺ ᴬ ᴮ ꟲ ᴰ
        0x2080, 0x2081, 0x2082, 0x2083, 0x2084, 0x2085, 0x2086, 0x2087,         // 10-17 ₀ ₁ ₂ ₃ ₄ ₅ ₆ ₇
        0x2088, 0x2089, 0x208B, 0x208A, 0,      0,      0,      0,              // 18-1F ₈ ₉ ₋ ₊ (A B C D)
    });

    /// <summary>
    /// The Unicode character a TDV character-generator address shows.
    /// </summary>
    /// <param name="rom">
    /// Which terminal's ROM.
    /// </param>
    /// <param name="fontNumber">
    /// The character set, as in <see cref="TerminalCell.FontNumber"/>.
    /// </param>
    /// <param name="code">
    /// The code the host sent, 0 to 0x7F.
    /// </param>
    /// <param name="nationalVariant">
    /// The national variant of character set 1 (a <see cref="TDV2200ISO646Variant"/> value).
    /// </param>
    /// <returns>
    /// The character, or a Private Use Area code (<see cref="IsWithoutUnicode"/>) when the ROM
    /// picture has no Unicode character.
    /// </returns>
    public static uint ToUnicode(TdvCharacterRom rom, byte fontNumber, uint code, int nationalVariant)
    {
        if (code > 0x7F)
        {
            return code;
        }

        if (code == 0x20)
        {
            // The ROM fonts draw the space of every set as blank (FontBase maps 0x20 to glyph 0
            // of the set, which is empty in both ROMs).
            return 0x20;
        }

        switch (fontNumber)
        {
            case 1 when rom == TdvCharacterRom.Tdv2200:
                // On the TDV 2200 set 1 is the ROM's last quarter (glyphs 380h-3FFh, ESC J to
                // ESC L; FontTDV2200.fontNumOffset), pictures with no Unicode character here.
                return NoUnicodeBase + (uint)(fontNumber * 0x80) + code;
            case 0:
            case 1:
                return MainSet(rom, code, nationalVariant);
            case 2:
                return FromTable(rom == TdvCharacterRom.Tdv2200 ? Tdv2200Set2 : Tdv2215Set2, fontNumber, code);
            case 3:
                return FromTable(rom == TdvCharacterRom.Tdv2200 ? Tdv2200Set3 : Tdv2215Set3, fontNumber, code);
            case 4:
                // The 2215's set 4 shows control codes in transparent mode, one picture per code
                // 0x00-0x1F. Unicode's Control Pictures U+2400-U+241F are exactly "symbol for"
                // each of those codes, so the meaning matches even though the drawing differs.
                if (rom == TdvCharacterRom.Tdv2215 && code < 0x20)
                {
                    return 0x2400 + code;
                }

                return NoUnicodeBase + (uint)(fontNumber * 0x80) + code;
            default:
                return NoUnicodeBase + (uint)((fontNumber % SetCount) * 0x80) + code;
        }
    }

    /// <summary>
    /// Writes a character-generator address into a cell: the set, the ROM code and the Unicode
    /// character it shows.
    /// </summary>
    /// <param name="cell">
    /// The cell.
    /// </param>
    /// <param name="rom">
    /// Which terminal's ROM.
    /// </param>
    /// <param name="fontNumber">
    /// The character set.
    /// </param>
    /// <param name="code">
    /// The code the host sent.
    /// </param>
    /// <param name="nationalVariant">
    /// The national variant of character set 1.
    /// </param>
    public static void Write(ref TerminalCell cell, TdvCharacterRom rom, byte fontNumber, uint code, int nationalVariant)
    {
        cell.FontNumber = fontNumber;
        if (code > 0x7F)
        {
            // Not a ROM address (nothing the host sends on a 7-bit line); kept as it is.
            cell.CharacterSet = 0;
            cell.Codepoint = code;
            return;
        }

        cell.CharacterSet = (byte)(RomCodeMarker | code);
        cell.Codepoint = ToUnicode(rom, fontNumber, code, nationalVariant);
    }

    /// <summary>
    /// Whether a cell holds a TDV character-generator address.
    /// </summary>
    /// <param name="cell">
    /// The cell.
    /// </param>
    /// <returns>
    /// True when <see cref="TerminalCell.CharacterSet"/> carries the ROM code.
    /// </returns>
    public static bool HasRomCode(in TerminalCell cell) => (cell.CharacterSet & RomCodeMarker) != 0;

    /// <summary>
    /// The ROM code a cell holds; only meaningful when <see cref="HasRomCode"/> is true.
    /// </summary>
    /// <param name="cell">
    /// The cell.
    /// </param>
    /// <returns>
    /// The 7-bit code.
    /// </returns>
    public static ushort RomCode(in TerminalCell cell) => (ushort)(cell.CharacterSet & 0x7F);

    /// <summary>
    /// Whether a codepoint is one of the private codes given to ROM pictures with no Unicode
    /// character.
    /// </summary>
    /// <param name="codepoint">
    /// The codepoint.
    /// </param>
    /// <returns>
    /// True for <see cref="NoUnicodeBase"/> up to five sets of 0x80 after it.
    /// </returns>
    public static bool IsWithoutUnicode(uint codepoint) =>
        codepoint >= NoUnicodeBase && codepoint < NoUnicodeBase + (SetCount * 0x80);

    // Character set 1 with its national variant. The positions changed per variant are the ones
    // each ROM changes: FontTDV2200.RemapNationalGlyph (2200) and the national arrays of
    // FontTDV2215, compared glyph by glyph with its international array (30 November 2026).
    // Variant numbers as TDV2200ISO646Variant (TDV 2115 functional specification section 9.1).
    private static uint MainSet(TdvCharacterRom rom, uint code, int variant)
    {
        switch (variant)
        {
            case 1: // Norwegian / Danish
                switch (code)
                {
                    case 0x5B: return 0x00C6; // Æ
                    case 0x5C: return 0x00D8; // Ø
                    case 0x5D: return 0x00C5; // Å
                    case 0x7B: return 0x00E6; // æ
                    case 0x7C: return 0x00F8; // ø
                    case 0x7D: return 0x00E5; // å
                    case 0x7E: return rom == TdvCharacterRom.Tdv2215 ? 0x007C : code; // the 2215 draws a bar here
                }

                break;
            case 2: // Swedish
                switch (code)
                {
                    case 0x5B: return 0x00C4; // Ä
                    case 0x5C: return 0x00D6; // Ö
                    case 0x5D: return 0x00C5; // Å
                    case 0x7B: return 0x00E4; // ä
                    case 0x7C: return 0x00F6; // ö
                    case 0x7D: return 0x00E5; // å
                    case 0x7E: return rom == TdvCharacterRom.Tdv2215 ? 0x007C : code;
                }

                break;
            case 3: // German
                switch (code)
                {
                    case 0x5B: return 0x00C4; // Ä
                    case 0x5C: return 0x00D6; // Ö
                    case 0x5D: return 0x00DC; // Ü
                    case 0x5E: return rom == TdvCharacterRom.Tdv2215 ? 0x007C : code;
                    case 0x7B: return 0x00E4; // ä
                    case 0x7C: return 0x00F6; // ö
                    case 0x7D: return 0x00FC; // ü
                    case 0x7E: return 0x00DF; // ß
                }

                break;
        }

        return code;
    }

    // Character set 3 is character-generator page 1 (U63 1000h-17FFh), where the firmware stores
    // the national positions (Tdv2200NationalCharacters). These are the codes its national table
    // gives, named from the 9 S character ROM U63 (965115 -2-) dots, 9 December 2026. 2B is drawn
    // as a dollar sign with a bar and the table gives it for $ in every nationality. 3C-3F are
    // Ð Þ ð þ in U63, the Icelandic letters; RetroTerm's font has dot grids there (BUGS.md B68),
    // the earlier entries of 0 above came from that font.
    private static uint[] WithNationalCodes(uint[] table)
    {
        uint[] low =
        {
            0x0023, 0x0040, 0x00C6, 0x00D8, 0x00C5, 0x0060, 0x00E6, 0x00F8,     // 00-07 # @ Æ Ø Å ` æ ø
            0x00E5, 0x007E, 0x00A7, 0x00C4, 0x00D6, 0x00E4, 0x00F6, 0x00DC,     // 08-0F å ~ § Ä Ö ä ö Ü
            0x00FC, 0x00DF, 0x00A3, 0x00E0, 0x00B0, 0x00E7, 0x00E9, 0x00F9,     // 10-17 ü ß £ à ° ç é ù
            0x00E8, 0x00A8, 0,      0,      0x00D1, 0x00F1, 0,      0x00C7,     // 18-1F è ¨ (?) (?) Ñ ñ (?) Ç
        };
        for (int i = 0; i < low.Length; i++)
        {
            table[i] = low[i];
        }

        table[0x2B] = 0x0024; // $

        // 35 is the same dots as set 1's apostrophe (U63 27h), and 31 a broken bar like set 1's
        // vertical line (U63 7Ch), which RetroTerm names ' and |. They were named by shape, ’ and
        // ¦, before the firmware's table showed they are what every nationality uses for ' and
        // what US ASCII uses for |.
        table[0x31] = 0x007C; // |
        table[0x35] = 0x0027; // '
        table[0x3C] = 0x00D0; // Ð
        table[0x3D] = 0x00DE; // Þ
        table[0x3E] = 0x00F0; // ð
        table[0x3F] = 0x00FE; // þ
        return table;
    }

    private static uint FromTable(uint[] table, byte fontNumber, uint code)
    {
        uint unicode = table[code];
        return unicode != 0 ? unicode : NoUnicodeBase + (uint)(fontNumber * 0x80) + code;
    }

    private static uint[] Build(int first, uint[] entries)
    {
        var table = new uint[0x80];
        for (int i = 0; i < entries.Length; i++)
        {
            table[first + i] = entries[i];
        }

        return table;
    }

    private static uint[] BuildTdv2215Set2()
    {
        var table = new uint[0x80];
        for (int bits = 1; bits < 63; bits++)
        {
            uint unicode;
            if (bits == 21)
            {
                unicode = 0x258C; // left column ▌
            }
            else if (bits == 42)
            {
                unicode = 0x2590; // right column ▐
            }
            else
            {
                unicode = 0x1FB00 + (uint)bits - 1 - (bits > 21 ? 1u : 0u) - (bits > 42 ? 1u : 0u);
            }

            table[0x20 + bits] = unicode;
        }

        table[0x5F] = 0x2588; // full █

        uint[] boxes =
        {
            0x2500, 0x2514, 0x2534, 0x2518, 0x251C, 0x253C, 0x2524, 0x250C,     // 60-67 ─ └ ┴ ┘ ├ ┼ ┤ ┌
            0x252C, 0x2510, 0x2502, 0x2575, 0x2577,                             // 68-6C ┬ ┐ │ ╵ ╷
        };
        for (int i = 0; i < boxes.Length; i++)
        {
            table[0x60 + i] = boxes[i];
        }

        table[0x71] = 0x2191; // ↑
        table[0x72] = 0x2193; // ↓
        return table;
    }
}
