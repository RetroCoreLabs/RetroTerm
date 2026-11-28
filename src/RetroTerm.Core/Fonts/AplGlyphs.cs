//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;

namespace RetroTerm.Core.Fonts
{
    /// <summary>
    /// What kind of line one stroke of an APL glyph is.
    /// </summary>
    public enum AplStrokeKind
    {
        /// <summary>
        /// A straight line from (X1, Y1) to (X2, Y2).
        /// </summary>
        Line,

        /// <summary>
        /// An outlined rectangle: left X1, top Y1, width X2, height Y2.
        /// </summary>
        Box,

        /// <summary>
        /// An outlined ellipse: centre (X1, Y1), radii X2 and Y2.
        /// </summary>
        Ellipse,

        /// <summary>
        /// Part of an ellipse: centre (X1, Y1), radii X2 and Y2, from angle Start to angle End in
        /// degrees, increasing. 0 is the right-hand point, 90 the bottom, 180 the left, 270 the top
        /// (y grows downwards, as on the screen).
        /// </summary>
        Arc,

        /// <summary>
        /// A filled dot centred on (X1, Y1), the size of the line width.
        /// </summary>
        Dot,

        /// <summary>
        /// A straight line in WHOLE-CELL coordinates (0 to 1 across the full cell, both ways), for
        /// the bar graphics that sit on the cell edge.
        /// </summary>
        CellEdgeLine,
    }

    /// <summary>
    /// One stroke of an APL glyph.
    /// </summary>
    /// <remarks>
    /// Coordinates are in "letter units": x runs 0 to 1 across the letter width (the cell less a
    /// small side margin), y runs 0 at the top of a capital letter to 1 on the baseline. A value
    /// below 0 or above 1 reaches into the space above the capitals or below the baseline. The
    /// renderer maps these to the font's own capital height and baseline, so the glyph is the size
    /// of the letters beside it.
    /// </remarks>
    public readonly struct AplStroke
    {
        /// <summary>
        /// Creates a stroke.
        /// </summary>
        /// <param name="kind">
        /// What kind of line.
        /// </param>
        /// <param name="numbers">
        /// Its numbers, in the order <see cref="AplStrokeKind"/> names them.
        /// </param>
        public AplStroke(AplStrokeKind kind, double[] numbers)
        {
            Kind = kind;
            X1 = numbers.Length > 0 ? numbers[0] : 0;
            Y1 = numbers.Length > 1 ? numbers[1] : 0;
            X2 = numbers.Length > 2 ? numbers[2] : 0;
            Y2 = numbers.Length > 3 ? numbers[3] : 0;
            Start = numbers.Length > 4 ? numbers[4] : 0;
            End = numbers.Length > 5 ? numbers[5] : 0;
        }

        /// <summary>
        /// What kind of line.
        /// </summary>
        public AplStrokeKind Kind { get; }

        /// <summary>
        /// First x.
        /// </summary>
        public double X1 { get; }

        /// <summary>
        /// First y.
        /// </summary>
        public double Y1 { get; }

        /// <summary>
        /// Second x, width or x radius.
        /// </summary>
        public double X2 { get; }

        /// <summary>
        /// Second y, height or y radius.
        /// </summary>
        public double Y2 { get; }

        /// <summary>
        /// Arc start angle, degrees.
        /// </summary>
        public double Start { get; }

        /// <summary>
        /// Arc end angle, degrees.
        /// </summary>
        public double End { get; }
    }

    /// <summary>
    /// RetroTerm's own drawings of the 50 code page 310 (APL) characters that Consolas, the 3270
    /// screen font, does not have (Ronny, 28 November 2026: "draw all 50 ourselves at the font's
    /// size").
    /// </summary>
    /// <remarks>
    /// <para>
    /// Until 28 November 2026 these 50 were filled in by Windows from Segoe UI Symbol, at that
    /// font's own size and weight, so they stood out from the letters beside them
    /// (docs\spec\IBM3270\EBCDIC.md, "What RetroTerm draws for code page 310"). They are drawn as
    /// lines now, and the renderer scales the lines to the screen font's capital height and line
    /// width, so they look like part of the same font on every system - Linux and macOS have no
    /// Segoe UI Symbol at all.
    /// </para>
    /// <para>
    /// The shapes follow IBM's own pictures of the characters: GA27-2890-4 Figure 4-10 (the 3278
    /// Typewriter/APL keyboard characters, printed pages 4-17 and 4-18, PDF pages 111 and 112) and,
    /// for the characters that figure does not show, GA27-2837-9 fig. 10-41 and the IBM registry
    /// names in CP00310.txt. The figures give no dimensions, so the proportions are read off the
    /// printed pictures by eye - they are a drawing, not a measured copy of IBM's dot patterns.
    /// </para>
    /// <para>
    /// Each glyph is written as a short text of strokes so the shapes can be read and changed
    /// without a font editor: "L x1 y1 x2 y2" a line, "B x y w h" a box, "C cx cy rx ry" an
    /// ellipse, "A cx cy rx ry from to" an arc, "D x y" a dot, "E x1 y1 x2 y2" a line in whole-cell
    /// coordinates. Strokes are separated by ";".
    /// </para>
    /// </remarks>
    public static class AplGlyphs
    {
        // The delta, del and tilde pieces several glyphs share.
        private const string Delta = "L .5 0 .95 1; L .95 1 .05 1; L .05 1 .5 0";
        private const string Del = "L .05 0 .95 0; L .95 0 .5 1; L .5 1 .05 0";
        private const string Quad = "B .05 -.05 .9 1.2";
        private const string Circle = "C .5 .55 .42 .42";
        private const string Stile = "L .5 -.08 .5 1.18";
        private const string Underbar = "L 0 1.2 1 1.2";
        private const string Iota = "L .3 .35 .5 .35; L .5 .35 .5 .92; L .5 .92 .75 1";
        private const string Epsilon = "A .62 .675 .42 .325 90 270; L .2 .675 .75 .675";

        // Code page 310 byte, Unicode character (EBCDIC.md "Use" column), IBM registry name, strokes.
        private static readonly (byte Code, char Character, string Name, string Strokes)[] s_table =
        {
            (0x70, '⋄', "Less Greater (diamond)", "L .5 .3 .95 .65; L .95 .65 .5 1; L .5 1 .05 .65; L .05 .65 .5 .3"),
            (0x71, '∧', "Up Caret (and)", "L .08 1 .5 .2; L .5 .2 .92 1"),
            (0x73, '⌻', "Quad Jot", Quad + "; C .5 .55 .2 .2"),
            (0x74, '⍸', "Iota Underbar", Iota + "; " + Underbar),
            (0x75, '⍷', "Epsilon Underbar", Epsilon + "; " + Underbar),
            (0x76, '⊢', "Left Tack", "L .15 0 .15 1; L .15 .5 .9 .5"),
            (0x77, '⊣', "Right Tack", "L .85 0 .85 1; L .85 .5 .1 .5"),
            (0x78, '∨', "Down Caret (or)", "L .08 .2 .5 1; L .5 1 .92 .2"),
            (0x80, '∼', "Tilde", "L .05 .62 .22 .45; L .22 .45 .38 .45; L .38 .45 .62 .65; L .62 .65 .78 .65; L .78 .65 .95 .48"),
            (0x83, '⎸', "Left Vertical, Bar Graphic", "E 0 0 0 1"),
            (0x84, '⎹', "Right Vertical, Bar Graphic", "E 1 0 1 1"),
            (0x8D, '⌈', "Up Stile", "L .35 -.05 .35 1.18; L .35 -.05 .85 -.05"),
            (0x8E, '⌊', "Down Stile", "L .35 -.08 .35 1.15; L .35 1.15 .85 1.15"),
            (0x90, '⎕', "Quad", Quad),
            (0x9A, '⊃', "Right Shoe", "L .1 .25 .5 .25; A .5 .625 .4 .375 270 450; L .5 1 .1 1"),
            (0x9B, '⊂', "Left Shoe", "L .9 .25 .5 .25; A .5 .625 .4 .375 90 270; L .5 1 .9 1"),
            (0x9C, '⌑', "Lozenge", "B .3 .4 .4 .4; L .3 .4 .15 .25; L .7 .4 .85 .25; L .3 .8 .15 .95; L .7 .8 .85 .95"),
            (0xA4, 'ₙ', "n Small Subscript", "L .3 .85 .3 1.2; A .5 .98 .2 .13 180 360; L .7 .98 .7 1.2"),
            (0xAB, '∪', "Down Shoe (cup)", "L .1 .25 .1 .6; A .5 .6 .4 .4 0 180; L .9 .6 .9 .25"),
            (0xAC, '⊥', "Down Tack (base)", "L .5 .1 .5 1; L .05 1 .95 1"),
            (0xAF, '∘', "Jot (null)", "C .5 .6 .2 .2"),
            (0xB0, '⍺', "Alpha", "C .42 .675 .3 .325; L .7 .55 .95 .33; L .7 .8 .95 1"),
            (0xB1, '∊', "Epsilon", Epsilon),
            (0xB2, '⍳', "Iota", Iota),
            (0xB3, '⍴', "Rho", "C .55 .62 .3 .28; L .25 .62 .25 1.25"),
            (0xB4, '⍵', "Omega", "A .3 .55 .2 .45 0 180; A .7 .55 .2 .45 0 180"),
            (0xBA, '∇', "Del", Del),
            (0xBC, '⊤', "Up Tack (top)", "L .05 0 .95 0; L .5 0 .5 .9"),
            (0xBF, '∣', "Stile", Stile),
            (0xCA, '⍲', "Up Caret Tilde (nand)", "L .1 1 .5 .35; L .5 .35 .9 1; L .12 .14 .3 0; L .3 0 .7 .2; L .7 .2 .88 .06"),
            (0xCB, '⍱', "Down Caret Tilde (nor)", "L .1 .35 .5 1; L .5 1 .9 .35; L .12 .14 .3 0; L .3 0 .7 .2; L .7 .2 .88 .06"),
            (0xCC, '⌷', "Left Bracket Right Bracket (squish quad)", "B .3 -.05 .4 1.2"),
            (0xCD, '⌽', "Circle Stile", Circle + "; " + Stile),
            (0xCE, '⍂', "Quad Slope", Quad + "; L .15 .08 .85 1.02"),
            (0xCF, '⍉', "Circle Slope", Circle + "; L .1 .05 .9 1.05"),
            (0xDA, '⌶', "Down Tack Up Tack (I-beam)", "L .1 0 .9 0; L .5 0 .5 1; L .1 1 .9 1"),
            (0xDC, '⍒', "Del Stile", Del + "; " + Stile),
            (0xDD, '⍋', "Delta Stile", Delta + "; " + Stile),
            (0xDE, '⍞', "Quad Quote", Quad + "; L .5 .12 .5 .45"),
            (0xDF, '⍝', "Up Shoe Null (lamp)", "L .1 1 .1 .45; A .5 .45 .4 .4 180 360; L .9 .45 .9 1; C .5 .7 .14 .14"),
            (0xEA, '⌿', "Slash Bar", "L .15 1 .85 0; L .1 .5 .9 .5"),
            (0xEB, '⍀', "Slope Bar", "L .15 0 .85 1; L .1 .5 .9 .5"),
            (0xEC, '∵', "Diaeresis Dot", "D .25 .45; D .75 .45; D .5 .95"),
            (0xED, '⊖', "Circle Bar", Circle + "; L .05 .55 .95 .55"),
            (0xEE, '⌹', "Quad Divide (domino)", Quad + "; L .25 .55 .75 .55; D .5 .3; D .5 .8"),
            (0xEF, '⍕', "Up Tack Jot (top null)", "L .05 0 .95 0; L .5 0 .5 1.1; C .5 .62 .25 .25"),
            (0xFB, '⍫', "Del Tilde", Del + "; L .15 .45 .35 .32; L .35 .32 .65 .52; L .65 .52 .85 .4"),
            (0xFC, '⍙', "Delta Underbar", Delta + "; " + Underbar),
            (0xFD, '⍟', "Circle Star (log)", Circle + "; L .5 .3 .5 .8; L .28 .42 .72 .68; L .28 .68 .72 .42"),
            (0xFE, '⍎', "Down Tack Jot (base null)", "L .5 -.05 .5 1; L .05 1 .95 1; C .5 .45 .25 .25"),
        };

        private static readonly Dictionary<char, AplStroke[]> s_strokes = Build();

        /// <summary>
        /// How many characters are drawn here (50).
        /// </summary>
        public static int Count => s_table.Length;

        /// <summary>
        /// The code page 310 byte of entry <paramref name="index"/>.
        /// </summary>
        /// <param name="index">
        /// 0 to <see cref="Count"/> - 1.
        /// </param>
        /// <returns>
        /// The byte.
        /// </returns>
        public static byte CodeAt(int index) => s_table[index].Code;

        /// <summary>
        /// The Unicode character of entry <paramref name="index"/>.
        /// </summary>
        /// <param name="index">
        /// 0 to <see cref="Count"/> - 1.
        /// </param>
        /// <returns>
        /// The character.
        /// </returns>
        public static char CharacterAt(int index) => s_table[index].Character;

        /// <summary>
        /// IBM's name of entry <paramref name="index"/> (CP00310.txt, shortened).
        /// </summary>
        /// <param name="index">
        /// 0 to <see cref="Count"/> - 1.
        /// </param>
        /// <returns>
        /// The name.
        /// </returns>
        public static string NameAt(int index) => s_table[index].Name;

        /// <summary>
        /// Whether RetroTerm draws this character itself.
        /// </summary>
        /// <param name="c">
        /// The character.
        /// </param>
        /// <returns>
        /// True for the 50.
        /// </returns>
        public static bool Has(char c) => s_strokes.ContainsKey(c);

        /// <summary>
        /// The strokes of a character, or an empty span when it is not one of the 50.
        /// </summary>
        /// <param name="c">
        /// The character.
        /// </param>
        /// <returns>
        /// The strokes.
        /// </returns>
        public static ReadOnlySpan<AplStroke> StrokesOf(char c)
        {
            return s_strokes.TryGetValue(c, out AplStroke[]? strokes) ? strokes : ReadOnlySpan<AplStroke>.Empty;
        }

        private static Dictionary<char, AplStroke[]> Build()
        {
            var result = new Dictionary<char, AplStroke[]>(s_table.Length);
            for (int i = 0; i < s_table.Length; i++)
            {
                result[s_table[i].Character] = Parse(s_table[i].Strokes);
            }

            return result;
        }

        // "L .1 .2 .3 .4; C ..." to strokes. A malformed text throws: it is a fixed table, so a
        // mistake in it must fail the first test that touches it, not draw half a glyph.
        private static AplStroke[] Parse(string text)
        {
            string[] parts = text.Split(';');
            var strokes = new AplStroke[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string[] words = parts[i].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                AplStrokeKind kind = words[0] switch
                {
                    "L" => AplStrokeKind.Line,
                    "B" => AplStrokeKind.Box,
                    "C" => AplStrokeKind.Ellipse,
                    "A" => AplStrokeKind.Arc,
                    "D" => AplStrokeKind.Dot,
                    "E" => AplStrokeKind.CellEdgeLine,
                    _ => throw new FormatException("unknown APL stroke '" + words[0] + "'"),
                };

                var numbers = new double[words.Length - 1];
                for (int n = 1; n < words.Length; n++)
                {
                    numbers[n - 1] = double.Parse(words[n], NumberStyles.Float, CultureInfo.InvariantCulture);
                }

                strokes[i] = new AplStroke(kind, numbers);
            }

            return strokes;
        }
    }
}
