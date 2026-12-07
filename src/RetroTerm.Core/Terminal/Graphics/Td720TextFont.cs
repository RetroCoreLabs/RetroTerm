//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The five ROM fonts of the TD720 graphics board: the dots it draws into its picture for text
/// sent in alpha mode, 20h to 7Eh.
/// </summary>
/// <remarks>
/// <para><b>Where it comes from</b></para>
/// The board's ROM U53 (Td720TextFont.Table.cs has the file and its SHA1). The descriptors at
/// 3000, eight bytes each, give every font 7 columns, 6 rows, an advance of 9 dots, a line of 10
/// dots and a drop of FE (two rows) for characters flagged to sit lower; the tables start at 296E,
/// 3028, 326E, 34B4 and 36FA. The fonts differ only in the national positions: 5B-5E and 7B-7E in
/// all four, plus 24 in font 2, 40 in font 3 and 23 in font 4. Routine 0F7E picks the path for
/// the font in F0A3 from the list at 0F63 (through 22D0): fonts 0 to 4 all go to 0F8B, which
/// reads the descriptor at 3000 plus 8 times F0A3; 125D draws the set dots only (clear bits are
/// skipped, 128F-1294) through the same dot writer the vectors use.
///
/// <para><b>Checked against the real firmware</b></para>
/// RetroCore's emulated TDV 2200 running both real firmwares drew "ABC" with exactly these dots
/// for A (its message of 6 December 2026).
///
/// <para><b>Not here</b></para>
/// Fonts 7 to 9 go to another routine (10F3), not read; they are not in the ROM (BUGS.md B59).
/// </remarks>
public static partial class Td720TextFont
{
    /// <summary>
    /// Dots across one character.
    /// </summary>
    public const int Columns = 7;

    /// <summary>
    /// Rows in one character.
    /// </summary>
    public const int Rows = 6;

    /// <summary>
    /// How far the board moves right after a character, in dots (F2E1).
    /// </summary>
    public const int Advance = 9;

    /// <summary>
    /// How far a line feed moves down, in dots (F2E3).
    /// </summary>
    public const int LineHeight = 10;

    /// <summary>
    /// How many rows lower a flagged character is drawn (descriptor byte 5, FE).
    /// </summary>
    public const int Drop = -2;

    /// <summary>
    /// Whether the font has a character for this code.
    /// </summary>
    /// <param name="code">
    /// The byte from the host.
    /// </param>
    /// <returns>
    /// True for 20h to 7Eh.
    /// </returns>
    public static bool Has(int code) => code >= 0x20 && code <= 0x7E;

    /// <summary>
    /// How many fonts the ROM holds: 0 to 4.
    /// </summary>
    public const int RomFonts = 5;

    /// <summary>
    /// Whether one dot of a character is lit.
    /// </summary>
    /// <param name="font">
    /// The ROM font, 0 to 4.
    /// </param>
    /// <param name="code">
    /// The character, 20h to 7Eh.
    /// </param>
    /// <param name="column">
    /// 0 to 6, from the left.
    /// </param>
    /// <param name="rowFromBottom">
    /// 0 to 5, from the bottom row, which the board puts on the current point's row.
    /// </param>
    /// <returns>
    /// True when the dot is lit.
    /// </returns>
    public static bool IsLit(int font, int code, int column, int rowFromBottom)
    {
        // Each entry is six rows of seven, top row first, joined by '|': eight characters a row.
        string rows = s_rows[font][code - 0x20];
        int topRow = Rows - 1 - rowFromBottom;
        return rows[(topRow * (Columns + 1)) + column] == '#';
    }

    /// <summary>
    /// Whether the character is drawn two rows lower, as g and p are.
    /// </summary>
    /// <param name="font">
    /// The ROM font, 0 to 4.
    /// </param>
    /// <param name="code">
    /// The character, 20h to 7Eh.
    /// </param>
    /// <returns>
    /// True when the ROM flags it (bit 7 of its first byte).
    /// </returns>
    public static bool DrawsLower(int font, int code) => s_drop[font][code - 0x20];
}
