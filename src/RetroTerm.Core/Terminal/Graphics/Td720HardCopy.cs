//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// Receives the bytes of one hard copy, as the board sends them for the printer.
/// </summary>
/// <param name="bytes">
/// The bytes, in order.
/// </param>
public delegate void HardCopyMade(List<byte> bytes);

/// <summary>
/// The TD720 board's hard copy: the bytes the board sends for the printer when the host asks for a
/// copy of the picture (ESC ETB, the whole picture; ESC " 14 ; y1 ; y2 h, a band of dot rows).
/// </summary>
/// <remarks>
/// Read in board ROM 067142 (U53) on 8 December 2026: 2737 (ESC ETB), 2749 (the band), 279E and
/// 27D6 (the two layouts), 25E1 (the copy), 2875 and 288A (packing dots into bytes), 2924 (the
/// header of each printed line). Every byte goes to the main board as board command 83h followed by
/// the byte (0C77). The main board treats 83h as 82h (U32 table 9729): it passes the byte to 00B2
/// (U93 0D4E), which writes through port 18h, not through the host line at port 00h, and drops it
/// while its flag 5818 is set. Which connector port 18h drives is not read yet.
///
/// The stream:
///  - ESC A 8 (0F58), then one printed line per band of 8 dot rows: LF ESC K n1 n2 (0F5C, then the
///    column count as low and high byte, 2924) and one byte per column, the top dot in the high bit.
///  - CR LF at the end (0F60). Then the board sends 88h to the main board (0C52 at 2799); what the
///    main board does with 88h is not read yet.
///
/// Upright (ESC " n with p1 = 0, F0AB): columns run left to right across the 720 dots, a band is 8
/// rows from the top row down. Turned (p1 = 1): columns run down the band of rows, from the top row,
/// and a band is 8 dots across from the right edge leftwards, so the picture comes out turned a
/// quarter round.
///
/// Stretched (p2 = 1, F0AC): upright, every dot of a column is followed by an extra dot, the AND of
/// that dot and the next row's dot, so a band of 8 printed dots takes 4 rows and the copy comes out
/// twice as tall (F35A = 1 counts 1, 0, 1, 0 at 26BA; 26CA reads without stepping); turned, every third
/// byte is followed by the AND of it and the byte before it, so 3 columns print as 4 (F359, 28AD-28FF)
/// and the count says so (n + n / 3, 2932-294C). The board waits a count of 100 before the extra byte
/// (28BD); that only takes time.
///
/// Between lines the board looks for a byte from the main board (0C93 at 2608) and stops the copy
/// when handling it sets F013. RetroTerm makes the whole copy at once, so nothing can arrive in the
/// middle (BUGS.md B66).
/// </remarks>
public static class Td720HardCopy
{
    private const int BandHeight = 8;                        // F36D, 2770
    private const int StretchUprightPhase = 1;               // F35A, 27D2
    private const int StretchTurnedEvery = 3;                // F359, 2807

    private static readonly byte[] Start = { 0x1B, 0x41, 0x08 };          // 0F58
    private static readonly byte[] LineStart = { 0x0A, 0x1B, 0x4B };      // 0F5C
    private static readonly byte[] End = { 0x0D, 0x0A };                  // 0F60

    /// <summary>
    /// Writes the copy of the rows from <paramref name="topRow"/> down to <paramref name="bottomRow"/>.
    /// </summary>
    /// <param name="picture">
    /// The board's picture.
    /// </param>
    /// <param name="topRow">
    /// The top dot row, as the host gave it (clamped to 0-335 by 18C2).
    /// </param>
    /// <param name="bottomRow">
    /// The bottom dot row, as the host gave it (clamped the same way).
    /// </param>
    /// <param name="turned">
    /// True for the turned layout (F0AB).
    /// </param>
    /// <param name="stretched">
    /// True for the stretched copy (F0AC).
    /// </param>
    /// <param name="output">
    /// Receives the bytes for the printer.
    /// </param>
    /// <returns>
    /// False when the top row is below the bottom row: the board then sends nothing at all (2784).
    /// </returns>
    public static bool Write(Td720Picture picture, int topRow, int bottomRow, bool turned, bool stretched, List<byte> output)
    {
        int top = Clamp(topRow);
        int bottom = Clamp(bottomRow);
        if (top < bottom) return false;

        AddAll(output, Start);

        var copy = new Copy(picture, output);
        if (turned)
        {
            // 27D6
            copy.X = Td720Picture.Width - 1;
            copy.Y = top;
            copy.LastColumn = top - bottom;          // F363
            copy.RowsLeft = Td720Picture.Width - 1;  // F365
            copy.ColumnStepX = 0;                    // F369 = 0B05, the next row down
            copy.ColumnStepY = -1;
            copy.DotStepX = -1;                      // F36B = 0ADC, one dot left
            copy.DotStepY = 0;
            copy.RepeatEvery = stretched ? StretchTurnedEvery : 0;
        }
        else
        {
            // 279E
            copy.X = 0;
            copy.Y = top;
            copy.LastColumn = Td720Picture.Width - 1;
            copy.RowsLeft = top - bottom;
            copy.ColumnStepX = 1;                    // F369 = 0AD0, one dot right
            copy.ColumnStepY = 0;
            copy.DotStepX = 0;                       // F36B = 0B05, the next row down
            copy.DotStepY = -1;
            copy.ExtraDotPhase = stretched ? StretchUprightPhase : 0;
        }

        copy.Run();
        AddAll(output, End);
        return true;
    }

    // 18C2: below 0 is 0, above 335 is 335.
    private static int Clamp(int row)
    {
        if (row < 0) return 0;
        return row > Td720Picture.Height - 1 ? Td720Picture.Height - 1 : row;
    }

    private static void AddAll(List<byte> output, byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++) output.Add(bytes[i]);
    }

    /// <summary>
    /// The state of one copy, named after the board's own variables.
    /// </summary>
    private sealed class Copy
    {
        private readonly Td720Picture _picture;
        private readonly List<byte> _output;

        private int _accumulator;      // F357
        private int _previousByte;     // F358
        private int _bitMask;          // F35E
        private int _counter;          // F35C
        private int _savedCounter;     // F35B
        private int _extraDots;        // F35D

        public Copy(Td720Picture picture, List<byte> output)
        {
            _picture = picture;
            _output = output;
        }

        public int X;
        public int Y;
        public int LastColumn;      // F363
        public int RowsLeft;        // F365, then F36E
        public int ColumnStepX;
        public int ColumnStepY;
        public int DotStepX;
        public int DotStepY;
        public int ExtraDotPhase;   // F35A
        public int RepeatEvery;     // F359

        /// <summary>
        /// 25E1.
        /// </summary>
        public void Run()
        {
            ResetPacker();               // 2875 with FFFF
            int rowsLeft = RowsLeft;     // F36E = F365
            _counter = ExtraDotPhase;    // F35C = F35A

            while (rowsLeft >= 0)        // 2602
            {
                WriteLineStart();        // 2924
                int bandX = X;           // 280B
                int bandY = Y;

                if (RepeatEvery != 0)    // 2619
                {
                    _counter = RepeatEvery;
                    _previousByte = 0;
                }

                _savedCounter = _counter;   // 2629

                for (int column = 0; column <= LastColumn; column++)   // 262F-2657, 26EF-26FF
                {
                    int columnX = X;     // 280B
                    int columnY = Y;
                    int left = rowsLeft;          // F370 = F36E
                    if (ExtraDotPhase != 0) _counter = _savedCounter;
                    _extraDots = 0;               // 2698

                    for (int dot = 0; dot < BandHeight; dot++)   // 26A2-2734
                    {
                        if (ExtraDotPhase != 0)
                        {
                            int was = _counter;
                            _counter--;
                            if (was == 0)
                            {
                                // 26CA: the dot here AND the last dot packed, with no step.
                                Feed((IsLit(X, Y) ? 1 : 0) & (_accumulator & 1));
                                _extraDots++;
                                _counter = ExtraDotPhase;
                                continue;
                            }
                        }

                        // 2702: rows past the bottom print blank.
                        Feed(left < 0 ? 0 : (IsLit(X, Y) ? 1 : 0));
                        left--;
                        X += DotStepX;
                        Y += DotStepY;
                    }

                    X = columnX + ColumnStepX;   // 2833, then F369
                    Y = columnY + ColumnStepY;
                }

                // 2659-2696: back to the band's start, then down by the rows this band used.
                X = bandX;
                Y = bandY;
                for (int used = _extraDots; used < BandHeight; used++)
                {
                    X += DotStepX;
                    Y += DotStepY;
                    rowsLeft--;
                }
            }
        }

        // The board reads its memory wherever the walk is; the picture answers only inside itself
        // (BUGS.md B64).
        private bool IsLit(int x, int y)
            => x >= 0 && y >= 0 && x < Td720Picture.Width && y < Td720Picture.Height && _picture.IsLit(x, y);

        // 2924: LF ESC K, then the column count low byte (237D, the remainder by 100h) and high
        // byte (234B, the quotient).
        private void WriteLineStart()
        {
            AddAll(_output, LineStart);
            int count = LastColumn + 1;
            if (RepeatEvery != 0) count += count / RepeatEvery;
            _output.Add((byte)(count % 0x100));
            _output.Add((byte)(count / 0x100));
        }

        private void ResetPacker()
        {
            _accumulator = 0;
            _bitMask = 0x80;
        }

        // 288A: shift the dot in; after eight, send the byte (28DF), and when turned and stretched
        // the extra byte every third one (28B3-28FF).
        private void Feed(int bit)
        {
            _accumulator = ((_accumulator << 1) | bit) & 0xFF;
            _bitMask >>= 1;
            if (_bitMask != 0) return;

            if (RepeatEvery != 0)
            {
                _counter--;
                if (_counter == 0)
                {
                    _output.Add((byte)(_previousByte & _accumulator));
                    _counter = RepeatEvery;
                }
            }

            _output.Add((byte)_accumulator);
            _previousByte = _accumulator;
            ResetPacker();
        }
    }
}
