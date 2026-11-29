//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Fonts
{
    /// <summary>
    /// One of the pictures the IBM 3278 draws on line 25, the Operator Information Area.
    /// </summary>
    /// <remarks>
    /// The shapes are the ones GA27-2890-4 (3278 Display Station Operator's Guide) prints on pages
    /// 2-19 to 2-27, and GA23-0061-2 Appendix B p. B-2 for the System Operator symbol. The manuals
    /// print them as small pictures and give no dot matrix, so the 9 x 16 patterns in
    /// <see cref="OiaPictures"/> are RetroTerm's own drawing of those pictures, not IBM's dots.
    /// </remarks>
    public enum OiaPicture : byte
    {
        /// <summary>
        /// No picture: the cell is drawn from the font as usual.
        /// </summary>
        None = 0,

        /// <summary>
        /// A cell under a picture that took the place of a word: nothing is drawn. The cell keeps
        /// its letter, so a script reading the screen still reads the word.
        /// </summary>
        Covered,

        /// <summary>
        /// The control-unit ready symbol: a 4 in a solid box (p. 2-20).
        /// </summary>
        Ready4,

        /// <summary>
        /// Online, A rules: an A over a bar (p. 2-20).
        /// </summary>
        OnlineA,

        /// <summary>
        /// Online, B rules: a B over a bar (p. 2-20).
        /// </summary>
        OnlineB,

        /// <summary>
        /// Connected to the host but not to a job or the system operator: a ? in an outlined
        /// box (p. 2-20).
        /// </summary>
        Unowned,

        /// <summary>
        /// The System Operator symbol: a figure in an outlined box (p. 2-20; GA23-0061-2 p. B-2).
        /// </summary>
        SystemOperator,

        /// <summary>
        /// Do Not Enter (Input Inhibited): the bold X (p. 2-21).
        /// </summary>
        DoNotEnter,

        /// <summary>
        /// Time is required: the left half of the clock (p. 2-19, 2-21). The clock is TWO cells
        /// wide on a real 3278: lowobservable/oec, which drives one over coax, writes the codes
        /// F4 F5 for it (oec display.py).
        /// </summary>
        ClockLeft,

        /// <summary>
        /// The right half of the clock.
        /// </summary>
        ClockRight,

        /// <summary>
        /// An arrow pointing left (Go Elsewhere, p. 2-22; partition wait, GA23-0059-4 p. 3-20).
        /// </summary>
        ArrowLeft,

        /// <summary>
        /// An arrow pointing right (Go Elsewhere, p. 2-22; partition wait).
        /// </summary>
        ArrowRight,

        /// <summary>
        /// The operator: a small figure with no box (Go Elsewhere, Too Much Data, p. 2-22).
        /// </summary>
        Operator,

        /// <summary>
        /// The "more than" sign after the operator in Too Much Data (p. 2-22).
        /// </summary>
        MoreThan,

        /// <summary>
        /// Insert mode: the caret (p. 2-27).
        /// </summary>
        Insert,
    }

    /// <summary>
    /// The 9 x 16 dot patterns RetroTerm draws for the Operator Information Area pictures.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A cell of line 25 carries its picture in <c>TerminalCell.CharacterSet</c> as
    /// <see cref="CharacterSetBase"/> plus the <see cref="OiaPicture"/> value, and keeps its text
    /// character in the codepoint. The screen therefore shows IBM's picture while a read of the
    /// screen (scripts, MCP readscreen, the clipboard) reads RetroIO's text for line 25: IBM's
    /// letters (X, SYSTEM, -f) and one stand-in character for each picture with no character
    /// code (U+231A for the clock, U+263A for the operator, arrows for the arrows). Since RetroIO
    /// 0.1.0-alpha.5 those are no longer x3270's words ("X Wait" and the rest are gone); the
    /// STATUSLINE command names the lock in words instead.
    /// </para>
    /// <para>
    /// '#' is a lit dot, anything else dark. Each pattern is 9 dots wide and 16 high, the cell of
    /// the 3278 screen. The renderer scales it to the cell it has, lighting a pixel when any dot
    /// that falls on it is lit, so a one-dot line never disappears in a narrower cell.
    /// </para>
    /// </remarks>
    public static class OiaPictures
    {
        /// <summary>
        /// The character-set number of <see cref="OiaPicture.None"/>; a picture's cell has this
        /// plus the picture's value. Well clear of the numbers 0 to 7 already in use.
        /// </summary>
        public const byte CharacterSetBase = 32;

        /// <summary>
        /// Dots across one pattern.
        /// </summary>
        public const int Width = 9;

        /// <summary>
        /// Dots down one pattern.
        /// </summary>
        public const int Height = 16;

        // The 4 in a solid box: p. 2-20 prints it lit, with the 4 cut out of it.
        private static readonly string[] Ready4Rows =
        {
            ".........",
            "#########",
            "#########",
            "######.##",
            "#####..##",
            "####.#.##",
            "###.##.##",
            "##.###.##",
            "##......#",
            "######.##",
            "######.##",
            "######.##",
            "#########",
            "#########",
            ".........",
            ".........",
        };

        // A, and a bar under it the width of the cell (p. 2-20 prints the bar heavier than an
        // underline).
        private static readonly string[] OnlineARows =
        {
            ".........",
            "....#....",
            "...#.#...",
            "..#...#..",
            "..#...#..",
            "..#...#..",
            "..#####..",
            "..#...#..",
            "..#...#..",
            "..#...#..",
            ".........",
            "#########",
            "#########",
            ".........",
            ".........",
            ".........",
        };

        private static readonly string[] OnlineBRows =
        {
            ".........",
            "..####...",
            "..#...#..",
            "..#...#..",
            "..#...#..",
            "..####...",
            "..#...#..",
            "..#...#..",
            "..#...#..",
            "..####...",
            ".........",
            "#########",
            "#########",
            ".........",
            ".........",
            ".........",
        };

        // A ? in an outlined box (p. 2-20), the box the same size as the System Operator's.
        private static readonly string[] UnownedRows =
        {
            "#########",
            "#.......#",
            "#..###..#",
            "#.#...#.#",
            "#.....#.#",
            "#....#..#",
            "#...#...#",
            "#...#...#",
            "#.......#",
            "#...#...#",
            "#.......#",
            "#.......#",
            "#.......#",
            "#########",
            ".........",
            ".........",
        };

        // The outlined box, the square head, the arm bar right across the box, the body and the
        // legs spreading to the bottom corners (GA23-0061-2 p. B-2 at 600 dpi). Ronny's pattern,
        // 28 November 2026.
        private static readonly string[] SystemOperatorRows =
        {
            "#########",
            "#.......#",
            "#..###..#",
            "#..#.#..#",
            "#..###..#",
            "#...#...#",
            "#########",
            "#...#...#",
            "#...#...#",
            "#...#...#",
            "#..#.#..#",
            "#.#...#.#",
            "##.....##",
            "#########",
            ".........",
            ".........",
        };

        // The bold X with flat ends (p. 2-21).
        private static readonly string[] DoNotEnterRows =
        {
            ".........",
            ".........",
            "##.....##",
            "##.....##",
            ".##...##.",
            "..##.##..",
            "...###...",
            "...###...",
            "..##.##..",
            ".##...##.",
            "##.....##",
            "##.....##",
            ".........",
            ".........",
            ".........",
            ".........",
        };

        // A dotted ring two cells wide with two hands meeting at its centre, one up and one to
        // the right (p. 2-19, 2-21; two cells as oec writes it).
        private static readonly string[] ClockLeftRows =
        {
            ".........",
            ".........",
            "......#.#",
            "...#.....",
            ".#.......",
            "........#",
            "#.......#",
            "........#",
            "#.......#",
            ".........",
            ".#.......",
            "...#.....",
            "......#.#",
            ".........",
            ".........",
            ".........",
        };

        private static readonly string[] ClockRightRows =
        {
            ".........",
            ".........",
            "#.#......",
            ".....#...",
            ".......#.",
            ".........",
            "........#",
            ".........",
            "####....#",
            ".........",
            ".......#.",
            ".....#...",
            "#.#......",
            ".........",
            ".........",
            ".........",
        };

        private static readonly string[] ArrowLeftRows =
        {
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            "..#......",
            ".##......",
            "#########",
            ".##......",
            "..#......",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
        };

        private static readonly string[] ArrowRightRows =
        {
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            "......#..",
            "......##.",
            "#########",
            "......##.",
            "......#..",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
        };

        // The operator without a box (p. 2-22): head, arms, body, legs.
        private static readonly string[] OperatorRows =
        {
            ".........",
            "...###...",
            "...#.#...",
            "...###...",
            "....#....",
            "#########",
            "....#....",
            "....#....",
            "....#....",
            "...#.#...",
            "..#...#..",
            ".#.....#.",
            "#.......#",
            ".........",
            ".........",
            ".........",
        };

        private static readonly string[] MoreThanRows =
        {
            ".........",
            ".........",
            ".........",
            "##.......",
            "..##.....",
            "....##...",
            "......##.",
            "....##...",
            "..##.....",
            "##.......",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
        };

        // The bold caret (p. 2-27).
        private static readonly string[] InsertRows =
        {
            ".........",
            ".........",
            ".........",
            "....#....",
            "...###...",
            "..##.##..",
            ".##...##.",
            "##.....##",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
            ".........",
        };

        /// <summary>
        /// The pixels one dot of a pattern lights, along one direction of the cell.
        /// </summary>
        /// <remarks>
        /// The pixels whose centres fall inside the dot. When the cell has fewer pixels than the
        /// pattern has dots, some dots hold no pixel centre; such a dot lights the one pixel under
        /// its own centre, so a thin line is never lost, while the gap beside it (which owns a
        /// pixel centre of its own) stays dark.
        /// </remarks>
        /// <param name="dot">
        /// The dot's index, from 0.
        /// </param>
        /// <param name="dots">
        /// Dots in that direction (9 across, 16 down).
        /// </param>
        /// <param name="pixels">
        /// Pixels the cell has in that direction.
        /// </param>
        /// <param name="first">
        /// The first pixel lit, from 0.
        /// </param>
        /// <param name="count">
        /// How many pixels are lit, at least 1.
        /// </param>
        public static void PixelsOfDot(int dot, int dots, int pixels, out int first, out int count)
        {
            // Pixel p's centre is at (p + 0.5) * dots / pixels in dot units; it is in this dot when
            // dot <= that < dot + 1, so p runs from ceil(dot * pixels / dots - 0.5) to below
            // ceil((dot + 1) * pixels / dots - 0.5).
            int from = (int)Math.Ceiling((dot * (double)pixels / dots) - 0.5);
            int to = (int)Math.Ceiling(((dot + 1) * (double)pixels / dots) - 0.5);
            if (to > from)
            {
                first = from;
                count = to - from;
                return;
            }

            first = Math.Min(pixels - 1, (int)Math.Floor((dot + 0.5) * pixels / dots));
            count = 1;
        }

        /// <summary>
        /// The picture a character-set number names, or <see cref="OiaPicture.None"/> when it is not
        /// a picture's number.
        /// </summary>
        /// <param name="characterSet">
        /// A cell's character-set number.
        /// </param>
        /// <returns>
        /// The picture.
        /// </returns>
        public static OiaPicture FromCharacterSet(byte characterSet)
        {
            if (characterSet <= CharacterSetBase || characterSet > CharacterSetBase + (byte)OiaPicture.Insert)
            {
                return OiaPicture.None;
            }

            return (OiaPicture)(characterSet - CharacterSetBase);
        }

        /// <summary>
        /// The character-set number a cell carries for a picture.
        /// </summary>
        /// <param name="picture">
        /// The picture.
        /// </param>
        /// <returns>
        /// <see cref="CharacterSetBase"/> plus the picture's value.
        /// </returns>
        public static byte CharacterSetOf(OiaPicture picture)
        {
            return (byte)(CharacterSetBase + (byte)picture);
        }

        /// <summary>
        /// The 16 rows of 9 dots of a picture, or an empty span for <see cref="OiaPicture.None"/>
        /// and <see cref="OiaPicture.Covered"/>.
        /// </summary>
        /// <param name="picture">
        /// The picture.
        /// </param>
        /// <returns>
        /// The rows, '#' for a lit dot.
        /// </returns>
        public static ReadOnlySpan<string> RowsOf(OiaPicture picture)
        {
            switch (picture)
            {
                case OiaPicture.Ready4: return Ready4Rows;
                case OiaPicture.OnlineA: return OnlineARows;
                case OiaPicture.OnlineB: return OnlineBRows;
                case OiaPicture.Unowned: return UnownedRows;
                case OiaPicture.SystemOperator: return SystemOperatorRows;
                case OiaPicture.DoNotEnter: return DoNotEnterRows;
                case OiaPicture.ClockLeft: return ClockLeftRows;
                case OiaPicture.ClockRight: return ClockRightRows;
                case OiaPicture.ArrowLeft: return ArrowLeftRows;
                case OiaPicture.ArrowRight: return ArrowRightRows;
                case OiaPicture.Operator: return OperatorRows;
                case OiaPicture.MoreThan: return MoreThanRows;
                case OiaPicture.Insert: return InsertRows;
                default: return ReadOnlySpan<string>.Empty;
            }
        }
    }
}
