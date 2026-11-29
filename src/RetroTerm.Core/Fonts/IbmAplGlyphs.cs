//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Fonts
{
    /// <summary>
    /// One APL character as IBM's terminal firmware draws it: 9 dots by 16 rows.
    /// </summary>
    public sealed class IbmAplGlyph
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="IbmAplGlyph"/> class.
        /// </summary>
        /// <param name="code">
        /// The code page 310 byte (the byte after Graphic Escape).
        /// </param>
        /// <param name="character">
        /// The character, as the screen buffer holds it.
        /// </param>
        /// <param name="name">
        /// IBM's registry name.
        /// </param>
        /// <param name="rows">
        /// 16 rows of 9 dots, '#' lit.
        /// </param>
        public IbmAplGlyph(byte code, char character, string name, string[] rows)
        {
            Code = code;
            Character = character;
            Name = name;
            Rows = rows;
        }

        /// <summary>
        /// Gets the code page 310 byte.
        /// </summary>
        public byte Code { get; }

        /// <summary>
        /// Gets the character.
        /// </summary>
        public char Character { get; }

        /// <summary>
        /// Gets IBM's registry name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the 16 rows of 9 dots.
        /// </summary>
        public string[] Rows { get; }
    }

    /// <summary>
    /// IBM's own dots for the code page 310 (APL) characters that <see cref="AplGlyphs"/> draws,
    /// taken from 3274 control unit firmware (docs\spec\IBM3270\FIRMWARE-FONTS.md). On a 3270 tab
    /// they are drawn instead of RetroTerm's own drawings, for every character IBM's font has; the
    /// rest keep RetroTerm's drawing.
    /// </summary>
    /// <remarks>
    /// IBM's APL font is 7 dots wide, with a separate 9-dot set for the glyphs that touch the cell
    /// edges. A 7-dot glyph is placed in dot columns 1 to 7 of the 9-dot cell: the 9-dot set puts
    /// the middle stroke of its centred glyphs (the cross) in column 4, and a 7-dot centred glyph
    /// has its middle in its own column 3, so one blank column on each side lines the two up. The
    /// same placement as the IBM 3191 ROM's letters (<see cref="Ibm3191Glyphs"/>).
    /// </remarks>
    public static partial class IbmAplGlyphs
    {
        private static Dictionary<char, IbmAplGlyph>? _byCharacter;
        private static readonly object BuildLock = new object();

        /// <summary>
        /// Gets every glyph, in code order.
        /// </summary>
        public static IReadOnlyList<IbmAplGlyph> All => Table;

        /// <summary>
        /// IBM's glyph for a character, when its firmware font has one.
        /// </summary>
        /// <param name="character">
        /// The character.
        /// </param>
        /// <param name="glyph">
        /// The glyph, or null.
        /// </param>
        /// <returns>
        /// True when IBM's font has it.
        /// </returns>
        public static bool TryGet(char character, out IbmAplGlyph? glyph)
        {
            if (_byCharacter == null)
            {
                lock (BuildLock)
                {
                    if (_byCharacter == null)
                    {
                        var map = new Dictionary<char, IbmAplGlyph>(Table.Length);
                        for (int i = 0; i < Table.Length; i++)
                        {
                            map[Table[i].Character] = Table[i];
                        }

                        _byCharacter = map;
                    }
                }
            }

            if (_byCharacter.TryGetValue(character, out IbmAplGlyph? found))
            {
                glyph = found;
                return true;
            }

            glyph = null;
            return false;
        }
    }
}
