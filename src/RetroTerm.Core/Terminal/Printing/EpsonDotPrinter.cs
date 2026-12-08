//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A 9-pin Epson ESC/P printer's paper: where its head goes and which dots its pins strike, for
    /// the bit-image commands a TDV 2200 graphics board sends.
    /// </summary>
    /// <remarks>
    /// <para><b>Source</b></para>
    /// EPSON ESC/P Reference Manual, part 1 (escp2manual_part1_en.pdf, download.epson-europe.com),
    /// the 9-pin ESC/P pages, read 8 December 2026:
    ///  - ESC K nL nH d1 ... dk, C-183: "Prints bit-image graphics in 8-dot columns, at a density of
    ///    60 horizontal by 72 vertical dpi", k = nH x 256 + nL; "The ESC * 0 command is identical".
    ///  - ESC A n, C-58: "Sets the line spacing to n/72 inch", 0 to 85; default 1/6-inch.
    /// Part 2 (R-62, R-68): LF moves one line forward in the line spacing and moves the head to the
    /// left margin; in a column byte the top dot is worth 128 and the bottom 1.
    /// <para><b>Why a 9-pin printer</b></para>
    /// Which printer an ND site hung on the terminal is not known. The board sends ESC A 8 and then
    /// bands of 8 dot rows, each ended by LF (board ROM 067142, 2749 and 2924); with the 9-pin rule
    /// of n/72 inch that is exactly one band height, so the bands meet with no gap and no overlap.
    /// <para><b>Not modelled</b></para>
    /// Characters: there is no printer font here, so a printable byte moves the head one character
    /// (6 columns, 10 per inch at 60 dpi; the ESC/P default pitch) and prints nothing. Any other
    /// ESC command is skipped as ESC and one byte, and ESC [ ... (a VT printer sequence) to its final byte. Neither matters for the board's hard copy, which
    /// has no text; both are BUGS.md B66.
    /// </remarks>
    public sealed class EpsonDotPrinter
    {
        /// <summary>
        /// Columns per inch of ESC K, single density.
        /// </summary>
        public const int ColumnsPerInch = 60;

        /// <summary>
        /// Rows per inch: one row per pin, 1/72 inch apart.
        /// </summary>
        public const int RowsPerInch = 72;

        // The dots struck so far, one list of rows; each row grows as the head reaches further.
        private readonly List<bool[]> _rows = new List<bool[]>();
        private int _width;
        private int _x;
        private int _y;
        private int _lineSpacing = 12;   // 1/6 inch in 1/72-inch rows: the ESC A default

        // Reading a command across Write calls.
        private int _state;
        private int _count;
        private int _remaining;

        private const int Ground = 0;
        private const int Escape = 1;
        private const int SpacingByte = 2;
        private const int CountLow = 3;
        private const int CountHigh = 4;
        private const int Columns = 5;
        private const int ControlSequence = 6;

        /// <summary>
        /// Gets a value indicating whether any bit-image column has been printed on this sheet.
        /// </summary>
        public bool HasPicture => _width > 0;

        /// <summary>
        /// Feeds the printer bytes as they arrive.
        /// </summary>
        /// <param name="data">
        /// The bytes.
        /// </param>
        public void Write(ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                Take(data[i]);
            }
        }

        /// <summary>
        /// Feeds the printer one byte and says whether it was part of an ESC command (the ESC, the
        /// command letter, its numbers or its bit-image columns), so a text reader can leave it out.
        /// </summary>
        /// <param name="b">
        /// The byte.
        /// </param>
        /// <returns>
        /// True when the byte belongs to a command; false for text and control bytes.
        /// </returns>
        public bool TakeByte(byte b)
        {
            bool command = _state != Ground || b == 0x1B;
            Take(b);
            return command;
        }

        /// <summary>
        /// Takes the sheet out: the picture of every dot struck since the last one, or null when no
        /// bit image was printed. The next sheet starts at the top left.
        /// </summary>
        /// <returns>
        /// The picture, or null.
        /// </returns>
        public DotPicture? TakeSheet()
        {
            DotPicture? picture = null;
            if (_width > 0 && _rows.Count > 0)
            {
                int height = _rows.Count;
                var dots = new bool[_width * height];
                for (int y = 0; y < height; y++)
                {
                    bool[] row = _rows[y];
                    Array.Copy(row, 0, dots, y * _width, Math.Min(row.Length, _width));
                }

                picture = new DotPicture(_width, height, dots, ColumnsPerInch, RowsPerInch);
            }

            _rows.Clear();
            _width = 0;
            _x = 0;
            _y = 0;
            return picture;
        }

        private void Take(byte b)
        {
            switch (_state)
            {
                case Escape:
                    if (b == (byte)'K')
                    {
                        _state = CountLow;
                    }
                    else if (b == (byte)'A')
                    {
                        _state = SpacingByte;
                    }
                    else if (b == (byte)'[')
                    {
                        // ESC [ parameters final, a VT host's printer sequence: not an Epson
                        // command, skipped to its final byte as the text reader always did.
                        _state = ControlSequence;
                    }
                    else
                    {
                        _state = Ground;
                    }

                    return;

                case SpacingByte:
                    // 0 to 85 (C-58); a larger value is outside the range and left as it was.
                    if (b <= 85) _lineSpacing = b;
                    _state = Ground;
                    return;

                case CountLow:
                    _count = b;
                    _state = CountHigh;
                    return;

                case CountHigh:
                    _remaining = _count + (b * 256);
                    _state = _remaining > 0 ? Columns : Ground;
                    return;

                case ControlSequence:
                    if (b >= 0x40 && b <= 0x7E) _state = Ground;
                    return;

                case Columns:
                    StrikeColumn(b);
                    if (--_remaining == 0) _state = Ground;
                    return;
            }

            if (b == 0x1B)
            {
                _state = Escape;
                return;
            }

            if (b == 0x0D)
            {
                _x = 0;
                return;
            }

            if (b == 0x0A)
            {
                _x = 0;
                _y += _lineSpacing;
                return;
            }

            if (b >= 0x20 && b < 0x7F)
            {
                _x += ColumnsPerInch / 10;
            }
        }

        // One 8-dot column at the head: bit 7 is the top pin, at the current row.
        private void StrikeColumn(byte b)
        {
            int column = _x++;
            if (column + 1 > _width) _width = column + 1;
            for (int pin = 0; pin < 8; pin++)
            {
                if ((b & (0x80 >> pin)) == 0) continue;

                bool[] row = Row(_y + pin);
                if (row.Length <= column)
                {
                    var wider = new bool[Math.Max(column + 1, row.Length * 2)];
                    Array.Copy(row, wider, row.Length);
                    _rows[_y + pin] = wider;
                    row = wider;
                }

                row[column] = true;
            }

            // The rows the head passed are part of the sheet even where no pin struck.
            Row(_y + 7);
        }

        private bool[] Row(int y)
        {
            while (_rows.Count <= y)
            {
                _rows.Add(new bool[8]);
            }

            return _rows[y];
        }
    }
}
