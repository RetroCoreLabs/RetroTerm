//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Emulators.TDV;

/// <summary>
/// The TDV 2200/9 S set-up's Terminal Nationality, in the order of the firmware's table columns.
/// </summary>
/// <remarks>
/// The order is the set-up menu's (TDV-2200/9 User's Guide, section 6, "Terminal Nationality":
/// Norwegian / Danish / Swedish / SDS / USASCII / French / German / English / FAO / Swiss /
/// Finnish / Icelandic). The firmware's table agrees: column 4 maps [ \ ] to the plain brackets,
/// as USASCII must, and column 0 maps them to Æ Ø Å.
/// </remarks>
public enum Tdv2200Nationality
{
    /// <summary>
    /// Norwegian, the set-up's first choice.
    /// </summary>
    Norwegian = 0,

    /// <summary>
    /// Danish.
    /// </summary>
    Danish = 1,

    /// <summary>
    /// Swedish.
    /// </summary>
    Swedish = 2,

    /// <summary>
    /// SDS.
    /// </summary>
    Sds = 3,

    /// <summary>
    /// US ASCII: every national position shows its ASCII character.
    /// </summary>
    UsAscii = 4,

    /// <summary>
    /// French.
    /// </summary>
    French = 5,

    /// <summary>
    /// German.
    /// </summary>
    German = 6,

    /// <summary>
    /// English (British: # shows £).
    /// </summary>
    English = 7,

    /// <summary>
    /// FAO.
    /// </summary>
    Fao = 8,

    /// <summary>
    /// Swiss.
    /// </summary>
    Swiss = 9,

    /// <summary>
    /// Finnish.
    /// </summary>
    Finnish = 10,

    /// <summary>
    /// Icelandic.
    /// </summary>
    Icelandic = 11,
}

/// <summary>
/// The TDV 2200/9 S firmware's national character table: which character-generator code each of
/// the 16 national positions is stored as, for each nationality.
/// </summary>
/// <remarks>
/// <para><b>Read in main board ROM U93 (965090-24), 9 December 2026</b></para>
/// The ordinary byte handler (2320) sends every byte from 20h to 7Eh to U32 94AB, which calls
/// 2B2C. 2B2C turns the 16 national positions into a row: # $ % and ' are rows 0-4 (the byte less
/// 23h), @ row 5, [ \ ] ^ _ and ` rows 6-11 (less 55h), and { | } ~ rows 12-15 (less 6Fh). Any
/// other byte is not national and is stored as it came. For a national position 2B64 reads the
/// table at 2A2C, 16 bytes a row, at the column held in 5821, and 94B3 stores that code with
/// attribute page 1 (0181 with A = 1, then 00A9): character-generator ROM U63 at 1000h plus 16
/// times the code. A single-stepped trace from the RetroCore session (store at 14C0 while the '['
/// of 1B 5B 61 was handled, with 2A8C, the '[' row, on the stack) confirms the path.
///
/// 5821 is the nationality in force. Start-up (21B2) copies the set-up Nationality (5F36) into
/// it; CSI n U (34F0) sets it to n - 1 for n from 1 to 16, CSI 20 U copies the set-up value back,
/// and any other n does nothing. Columns 12 to 15 exist in the table and are all 0 (code 00 on
/// page 1 draws #), so CSI 13 U to CSI 16 U make every national position show #.
///
/// <para><b>How RetroTerm keeps page 1</b></para>
/// RetroTerm's TDV 2200 font (FontTDV2200) holds the U63 glyphs in ROM order: glyph n is U63 at
/// 16 times n, and character set 3 starts at glyph 100h. So character set 3 code c is page 1
/// code c, and the national code is stored as set 3 (checked glyph by glyph, 9 December 2026:
/// page 1 code 02 is the same Æ in both).
/// </remarks>
public static class Tdv2200NationalCharacters
{
    /// <summary>
    /// The number of columns 5821 can select (CSI 1 U to CSI 16 U).
    /// </summary>
    public const int Columns = 16;

    /// <summary>
    /// The U93 table at 2A2C, one row of 16 columns per national position, rows in the order
    /// # $ % ' @ [ \ ] ^ _ ` { | } ~ (see the class remarks). Copied byte for byte.
    /// </summary>
    private static readonly byte[] Table =
    {
        0x00, 0x00, 0x00, 0x0A, 0x00, 0x12, 0x00, 0x12, 0x12, 0x12, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00, // #
        0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x2B, 0x00, 0x00, 0x00, 0x00, // $
        0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x33, 0x00, 0x00, 0x00, 0x00, // %
        0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x34, 0x00, 0x00, 0x00, 0x00, // &
        0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x35, 0x00, 0x00, 0x00, 0x00, // '
        0x01, 0x01, 0x01, 0x01, 0x01, 0x13, 0x0A, 0x01, 0x01, 0x13, 0x01, 0x3C, 0x00, 0x00, 0x00, 0x00, // @
        0x02, 0x02, 0x0B, 0x02, 0x2D, 0x14, 0x0B, 0x2D, 0x1F, 0x14, 0x0B, 0x3D, 0x00, 0x00, 0x00, 0x00, // [
        0x03, 0x03, 0x0C, 0x03, 0x2E, 0x15, 0x0C, 0x2E, 0x39, 0x15, 0x0C, 0x76, 0x00, 0x00, 0x00, 0x00, // \
        0x04, 0x04, 0x04, 0x04, 0x2F, 0x0A, 0x0F, 0x2F, 0x1C, 0x0A, 0x04, 0x02, 0x00, 0x00, 0x00, 0x00, // ]
        0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x36, 0x0C, 0x00, 0x00, 0x00, 0x00, // ^
        0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x37, 0x00, 0x00, 0x00, 0x00, // _
        0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x05, 0x3E, 0x00, 0x00, 0x00, 0x00, // `
        0x06, 0x06, 0x0D, 0x06, 0x30, 0x16, 0x0D, 0x30, 0x15, 0x16, 0x0D, 0x3F, 0x00, 0x00, 0x00, 0x00, // {
        0x07, 0x07, 0x0E, 0x07, 0x31, 0x17, 0x0E, 0x31, 0x38, 0x17, 0x0E, 0x3B, 0x00, 0x00, 0x00, 0x00, // |
        0x08, 0x08, 0x08, 0x08, 0x32, 0x18, 0x10, 0x32, 0x1D, 0x18, 0x08, 0x06, 0x00, 0x00, 0x00, 0x00, // }
        0x09, 0x09, 0x09, 0x3A, 0x09, 0x19, 0x11, 0x09, 0x3B, 0x19, 0x09, 0x0E, 0x00, 0x00, 0x00, 0x00, // ~
    };

    // The language names and codes FromLanguage accepts.
    private static readonly (string Name, string Code, Tdv2200Nationality Nationality)[] Names =
    {
        ("Norwegian", "no", Tdv2200Nationality.Norwegian),
        ("Danish", "da", Tdv2200Nationality.Danish),
        ("Swedish", "sv", Tdv2200Nationality.Swedish),
        ("SDS", "sds", Tdv2200Nationality.Sds),
        ("US ASCII", "us", Tdv2200Nationality.UsAscii),
        ("English", "en", Tdv2200Nationality.UsAscii),
        ("French", "fr", Tdv2200Nationality.French),
        ("German", "de", Tdv2200Nationality.German),
        ("British", "gb", Tdv2200Nationality.English),
        ("FAO", "fao", Tdv2200Nationality.Fao),
        ("Swiss", "ch", Tdv2200Nationality.Swiss),
        ("Finnish", "fi", Tdv2200Nationality.Finnish),
        ("Icelandic", "is", Tdv2200Nationality.Icelandic),
    };

    /// <summary>
    /// The national position's row in the table, as U93 2B2C works it out.
    /// </summary>
    /// <param name="code">
    /// The byte the host sent.
    /// </param>
    /// <returns>
    /// The row, 0 to 15, or -1 when the byte is not a national position.
    /// </returns>
    public static int Row(byte code)
    {
        if (code < 0x23) return -1;
        if (code < 0x28) return code - 0x23;
        if (code == 0x40) return 5;
        if (code < 0x5B) return -1;
        if (code < 0x61) return code - 0x55;
        if (code < 0x7B) return -1;
        if (code < 0x7F) return code - 0x6F;
        return -1;
    }

    /// <summary>
    /// The character-generator code (on attribute page 1) a national position is stored as.
    /// </summary>
    /// <param name="code">
    /// The byte the host sent.
    /// </param>
    /// <param name="column">
    /// The nationality in force (5821), 0 to 15.
    /// </param>
    /// <param name="pageOneCode">
    /// The page 1 code.
    /// </param>
    /// <returns>
    /// True when the byte is a national position.
    /// </returns>
    public static bool TryMap(byte code, int column, out byte pageOneCode)
    {
        int row = Row(code);
        if (row < 0 || column < 0 || column >= Columns)
        {
            pageOneCode = 0;
            return false;
        }

        pageOneCode = Table[(row * Columns) + column];
        return true;
    }

    /// <summary>
    /// The nationality a connection's language setting names.
    /// </summary>
    /// <remarks>
    /// Takes the set-up menu's names and the language codes the connection dialog saves. English
    /// keeps the meaning the dialog has always given it, "US ASCII, no substitutions", so a saved
    /// connection shows what it showed before; the set-up's own ENGLISH (# shows £) is British.
    /// Nothing set means the set-up's first choice, Norwegian (Ronny, 9 December 2026: follow the
    /// ROM).
    /// </remarks>
    /// <param name="language">
    /// The language setting, a name or a code; null or empty for none.
    /// </param>
    /// <returns>
    /// The nationality.
    /// </returns>
    public static Tdv2200Nationality FromLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return Tdv2200Nationality.Norwegian;

        string wanted = language.Trim();
        for (int i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i].Name, wanted, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Names[i].Code, wanted, StringComparison.OrdinalIgnoreCase))
            {
                return Names[i].Nationality;
            }
        }

        // "dk" was the code saved for Danish before the language list existed.
        if (string.Equals(wanted, "dk", StringComparison.OrdinalIgnoreCase)) return Tdv2200Nationality.Danish;

        return Tdv2200Nationality.Norwegian;
    }
}
