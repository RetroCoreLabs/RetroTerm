//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The TD720 graphics board's line patterns: the five in its ROM, the three a host defines, and
/// the per-pixel walk the board runs through the selected one.
/// </summary>
/// <remarks>
/// <para><b>Where every number here comes from</b></para>
/// All read in the board's ROM (U61, 067141, Ghidra program TDV2200-graphics):
///  - Pattern select, 03BC: ESC ` and ESC a to ESC d pick patterns 0 to 4 (final AND 7), and so
///    do ESC h-l and ESC p-t, since 0290-0296 send every final from 60h to 7Ah here; ESC x,
///    ESC y and ESC z pick 5 to 7 (final minus 73h); finals whose low three bits are 5 to 7
///    (e-g, m-o, u-w) are ignored. The number goes
///    to F071 and the pattern's address, from the table at 0F3C, to F057.
///  - The table at 0F3C: 0F4C, 0F4E, 0F50, 0F54, 0F56 in ROM, then F2BF, F2C9, F2D3 in RAM.
///  - The ROM patterns: 0F4C 7F FF, 0F4E 09 88, 0F50 09 08 11 88, 0F54 11 90, 0F56 19 98.
///  - Defining, 02FC and 0318-0343: ESC /a writes at F2BF, ESC /b AND ESC /c both write at
///    F2C9. Nothing in the ROM writes F2D3, so ESC z draws whatever start-up left there.
///    Each number n becomes one byte, (n AND 3Fh) times 2 plus an on bit that starts at 1 and
///    flips for every number; the last byte gets bit 7. The count is the parser's (04FF), which
///    stores up to eleven numbers and always at least one, a missing number being 0.
///  - The walk, draw_vector 08A8-08DB: B holds the current byte without bit 7. Before each
///    pixel B goes down by 2; while it is still 0 or more the pixel uses B's bit 0; when it goes
///    below 0 the board moves to the next byte (back to the first after a byte with bit 7) and
///    that pixel uses the new byte's bit 0 straight away. The walk starts from the first byte
///    for every line (F057 is loaded into IY each time), and the line is walked from its left
///    end (0811 swaps the ends when the second x is smaller), one step per board dot, longer side
///    plus one steps (F028, counted down at 095E).
///
/// <para><b>The run lengths are not what the numbers say, and that is the board</b></para>
/// Because of the order of the decrement and the reload, the first run of a line is n dots long
/// and every later run n + 1. ESC /1;4a (NOTIS-BG's grid) draws 1 on, 5 off, 2 on, 5 off and so
/// on. This class runs the board's own steps rather than the lengths, so that comes out by itself.
///
/// <para><b>The user patterns' start values</b></para>
/// The board's start-up code sets all three RAM patterns to FF, a solid line (read in the same
/// ROM, 5 December 2026; BUGS.md B59). <see cref="Reset"/> does the same. Whether the board
/// also does this when RetroTerm's terminal reset happens is not known; RetroTerm's reset is
/// treated as a power-on.
/// </remarks>
public sealed class Td720LinePatterns
{
    // F2BF up to F2DC: three ten-byte areas side by side. Kept as one array because the board's
    // define loop does not stop at ten bytes: eleven numbers after ESC /a run into the ESC /b
    // area, exactly as the board's RAM would.
    private readonly byte[] _userRam = new byte[UserRamLength];

    // The ROM patterns, 0F4C to 0F57.
    private static readonly byte[] s_romPatterns =
    {
        0x7F, 0xFF,             // 0F4C: ESC ` solid
        0x09, 0x88,             // 0F4E: ESC a
        0x09, 0x08, 0x11, 0x88, // 0F50: ESC b
        0x11, 0x90,             // 0F54: ESC c
        0x19, 0x98,             // 0F56: ESC d
    };

    // Where each of patterns 0 to 4 starts in s_romPatterns, from the table at 0F3C.
    private static readonly int[] s_romStart = { 0, 2, 4, 8, 10 };

    private const int UserRamLength = 30;
    private const int UserAreaLength = 10;
    private const int MaxNumbers = 11;

    /// <summary>
    /// Builds the store with all three user patterns solid, as after the board's start-up.
    /// </summary>
    public Td720LinePatterns()
    {
        Reset();
    }

    /// <summary>
    /// The selected pattern, 0 to 7, as in the board's F071.
    /// </summary>
    public int Selected { get; private set; }

    /// <summary>
    /// Puts the user patterns back to solid and selects pattern 0.
    /// </summary>
    public void Reset()
    {
        _userRam.AsSpan().Fill(0xFF);
        Selected = 0;
    }

    /// <summary>
    /// Selects a pattern from the final byte of a short escape, as the board's 03BC does.
    /// </summary>
    /// <param name="final">
    /// The character after ESC.
    /// </param>
    /// <returns>
    /// True when the character picks a pattern; false for anything else, which leaves the choice
    /// as it was.
    /// </returns>
    public bool TrySelect(char final)
    {
        if (final >= 'x' && final <= 'z')
        {
            Selected = final - 0x73;
            return true;
        }

        // The board sends every ESC 60h-7Ah here (0290-0296), so ESC h-l and ESC p-t pick 0-4
        // as well; 03C7 keeps only finals whose low three bits are below 5.
        if (final >= '`' && final < 'x' && (final & 7) < 5)
        {
            Selected = final & 7;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Defines a user pattern from an ESC / sequence, as the board's 0318-0343 does.
    /// </summary>
    /// <param name="final">
    /// a writes the pattern ESC x draws; b and c both write the one ESC y draws. Anything else
    /// does nothing and returns false.
    /// </param>
    /// <param name="numbers">
    /// The sequence's numbers as parsed. None counts as one 0, as on the board.
    /// </param>
    /// <returns>
    /// True when the final was a, b or c.
    /// </returns>
    public bool TryDefine(char final, ReadOnlySpan<int> numbers)
    {
        int at;
        if (final == 'a') at = 0;
        else if (final == 'b' || final == 'c') at = UserAreaLength;
        else return false;

        int count = numbers.Length;
        if (count < 1) count = 1;
        if (count > MaxNumbers) count = MaxNumbers;

        int on = 1;
        for (int i = 0; i < count; i++)
        {
            int n = i < numbers.Length ? numbers[i] : 0;
            byte value = (byte)(((n & 0x3F) << 1) + on);
            if (i == count - 1) value |= 0x80;
            _userRam[at + i] = value;
            on ^= 1;
        }

        return true;
    }

    /// <summary>
    /// Fills one entry per board dot of a line with 1 where the board lights it and 0 where it
    /// does not, by the board's own walk through the selected pattern.
    /// </summary>
    /// <param name="ink">
    /// One entry per dot, from the line's left end, as long as the line has dots.
    /// </param>
    public void Walk(Span<byte> ink)
    {
        ReadOnlySpan<byte> pattern = SelectedPattern();
        int index = 0;
        int b = pattern[0] & 0x7F;

        for (int i = 0; i < ink.Length; i++)
        {
            b -= 2;
            if (b < 0)
            {
                // A byte with bit 7 is the last one: back to the first. A pattern that never
                // sets bit 7 (only possible in RAM written past its end) is stopped at the end of
                // what this store holds rather than read beyond it.
                if ((pattern[index] & 0x80) != 0 || index + 1 >= pattern.Length) index = 0;
                else index++;
                b = pattern[index] & 0x7F;
            }

            ink[i] = (byte)(b & 1);
        }
    }

    private ReadOnlySpan<byte> SelectedPattern()
    {
        if (Selected < 5)
        {
            return s_romPatterns.AsSpan(s_romStart[Selected]);
        }

        return _userRam.AsSpan((Selected - 5) * UserAreaLength);
    }
}
