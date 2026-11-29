//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Fonts
{
    /// <summary>
    /// One character of the IBM 3191 character set: its code in the 3270 character-generator
    /// order, the character it shows and its 8 x 16 dots.
    /// </summary>
    public sealed class Ibm3191Glyph
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Ibm3191Glyph"/> class.
        /// </summary>
        /// <param name="code">
        /// The character-generator code (the glyph's place in the ROM).
        /// </param>
        /// <param name="character">
        /// The character it shows, or '\0' for a status-line picture or a glyph not identified.
        /// </param>
        /// <param name="name">
        /// What it is, in words.
        /// </param>
        /// <param name="rows">
        /// 16 rows of 8 dots, '#' lit, as stored in the ROM (bit 7 is the leftmost dot).
        /// </param>
        public Ibm3191Glyph(byte code, char character, string name, string[] rows)
        {
            Code = code;
            Character = character;
            Name = name;
            Rows = rows;
        }

        /// <summary>
        /// Gets the character-generator code.
        /// </summary>
        public byte Code { get; }

        /// <summary>
        /// Gets the character shown, '\0' for a picture or a glyph not identified.
        /// </summary>
        public char Character { get; }

        /// <summary>
        /// Gets what the glyph is, in words.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the 16 rows of 8 stored dots.
        /// </summary>
        public string[] Rows { get; }

        /// <summary>
        /// Whether a dot of the 9-dot-wide displayed cell is lit (see
        /// <see cref="Ibm3191Glyphs.CellWidth"/> for the column rule).
        /// </summary>
        /// <param name="row">
        /// Row, 0 to 15.
        /// </param>
        /// <param name="column">
        /// Displayed column, 0 to 8.
        /// </param>
        /// <returns>
        /// True when lit.
        /// </returns>
        public bool IsLit(int row, int column)
        {
            string r = Rows[row];

            // Displayed column 0 is a copy of stored dot 8; columns 1 to 8 are stored dots 1 to 8.
            return column == 0 ? r[7] == '#' : r[column - 1] == '#';
        }
    }

    /// <summary>
    /// The character set of the IBM 3191 display, extracted from its character ROM (IBM part
    /// 6456239), and the rules for drawing it in a 9 x 16 cell.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The extraction, the map of the whole ROM and the evidence for every rule here are in
    /// docs\spec\IBM3270\ROM-3191.md. In short: the ROM holds 8 dots by 16 rows per character; ink
    /// is only ever on rows 1 to 14; the letters keep stored dot 8 dark; and the status-line boxes
    /// (4 in a box, ? in a box, the System Operator) have their RIGHT edge in stored dot 8 and NO
    /// left edge at all.
    /// </para>
    /// <para>
    /// The 9th column: the 3278 and 3191 cell is 9 dots wide (GA33-3056-0). Drawing it to the LEFT
    /// of the 8 stored dots as a copy of stored dot 8 closes every box and makes the bold X and the
    /// System Operator exactly symmetric; every other placement leaves the boxes open on one side.
    /// That is read from the dots, NOT from an IBM document, and is written down as such in the
    /// ROM document. For a letter it gives one dark column on each side.
    /// </para>
    /// </remarks>
    public static partial class Ibm3191Glyphs
    {
        /// <summary>
        /// Dots across the displayed cell: the 8 stored dots and the 9th column.
        /// </summary>
        public const int CellWidth = 9;

        /// <summary>
        /// Rows in a glyph, and in the displayed cell.
        /// </summary>
        public const int CellHeight = 16;

        private static Dictionary<char, Ibm3191Glyph>? _byCharacter;
        private static Ibm3191Glyph?[]? _byCode;
        private static readonly object BuildLock = new object();

        /// <summary>
        /// Gets every glyph in the table, in code order.
        /// </summary>
        public static IReadOnlyList<Ibm3191Glyph> All => Table;

        /// <summary>
        /// The glyph for a character, when the ROM has it.
        /// </summary>
        /// <param name="character">
        /// The character (as the screen buffer holds it, after the code page).
        /// </param>
        /// <param name="glyph">
        /// The glyph, or null.
        /// </param>
        /// <returns>
        /// True when the ROM has the character.
        /// </returns>
        public static bool TryGet(char character, out Ibm3191Glyph? glyph)
        {
            Build();
            if (character != '\0' && _byCharacter!.TryGetValue(character, out Ibm3191Glyph? found))
            {
                glyph = found;
                return true;
            }

            glyph = null;
            return false;
        }

        /// <summary>
        /// The glyph at a character-generator code, or null when the table has none there.
        /// </summary>
        /// <param name="code">
        /// The code.
        /// </param>
        /// <returns>
        /// The glyph.
        /// </returns>
        public static Ibm3191Glyph? ByCode(byte code)
        {
            Build();
            return _byCode![code];
        }

        /// <summary>
        /// The ROM code of the glyph a line-25 picture is drawn with, or -1 when the ROM has no
        /// glyph for it.
        /// </summary>
        /// <remarks>
        /// Matched by shape against GA27-2890-4 pp. 2-19 to 2-27 (p. 2-20: the solid block, the
        /// System Operator in a box, the ? in a box) and against the codes lowobservable/oec writes
        /// to a real 3278 (clock X'F4' X'F5', X X'F6', operator X'DB', arrows X'F8' and X'D8').
        /// The others (the boxed 4 X'FC', A and B over a bar X'FD' and X'DC', the caret X'D3') are
        /// the only ROM glyphs with that shape; the "more than" sign is the ordinary greater-than sign at X'08'.
        /// </remarks>
        /// <param name="picture">
        /// The picture.
        /// </param>
        /// <returns>
        /// The code, or -1.
        /// </returns>
        public static int PictureCode(OiaPicture picture)
        {
            switch (picture)
            {
                case OiaPicture.Ready4: return 0xFC;
                case OiaPicture.OnlineA: return 0xFD;
                case OiaPicture.OnlineB: return 0xDC;
                case OiaPicture.Unowned: return 0xDE;
                case OiaPicture.SystemOperator: return 0xFF;
                case OiaPicture.DoNotEnter: return 0xF6;
                case OiaPicture.ClockLeft: return 0xF4;
                case OiaPicture.ClockRight: return 0xF5;
                case OiaPicture.ArrowLeft: return 0xF8;
                case OiaPicture.ArrowRight: return 0xD8;
                case OiaPicture.Operator: return 0xDB;
                case OiaPicture.MoreThan: return 0x08;
                case OiaPicture.Insert: return 0xD3;
                default: return -1;
            }
        }

        private static void Build()
        {
            if (_byCode != null)
            {
                return;
            }

            lock (BuildLock)
            {
                if (_byCode != null)
                {
                    return;
                }

                var byCharacter = new Dictionary<char, Ibm3191Glyph>();
                var byCode = new Ibm3191Glyph?[256];
                for (int i = 0; i < Table.Length; i++)
                {
                    Ibm3191Glyph g = Table[i];
                    byCode[g.Code] = g;
                    if (g.Character != '\0' && !byCharacter.ContainsKey(g.Character))
                    {
                        byCharacter.Add(g.Character, g);
                    }
                }

                _byCharacter = byCharacter;
                _byCode = byCode;
            }
        }
    }
}
