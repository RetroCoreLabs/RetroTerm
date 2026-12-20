//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// Where each key of the TDV 2215's keyboard, the 4024, is drawn on the on-screen keyboard, and
    /// what is written on it.
    /// </summary>
    /// <remarks>
    /// <para><b>Where the places come from</b></para>
    /// The key grid in the Tandberg "Keyboards Technical Info" text (the "Keyboard keynames"
    /// drawing), copied below line by line as <see cref="GridDrawing"/>. Each key is put at the
    /// character column its name starts at in that drawing, four columns to a key, and its row is
    /// its letter (G at the top, A at the bottom). The drawing gives no key sizes, so every key is
    /// drawn the same size, except the space bar A5, which is drawn from B2's place to B9's (a
    /// choice, written here so nobody takes it for a measurement).
    ///
    /// <para><b>Where the legends come from</b></para>
    /// The 4024 layout file (<see cref="Tdv4024Keyboard.Legend"/>) and its "Special keys" list
    /// (<see cref="Tdv4024Keyboard.SpecialKeyLegend"/>). The file's own note "(np)" (numeric pad)
    /// is left off the keycap. A position in the drawing with no row in the file and no special key
    /// is not drawn.
    ///
    /// <para><b>Why a class of its own</b></para>
    /// The 4580's drawing (<see cref="TDV2200KeyVisualRegistry"/>) has no column 50, sizes from the
    /// 4580's own specification and its own legends; it is not touched. The 2215 draws this one.
    /// </remarks>
    public static class Tdv4024KeyVisualLayout
    {
        /// <summary>
        /// The width of one character column of the drawing, in layout units.
        /// </summary>
        public const double ColumnWidth = 16.0;

        /// <summary>
        /// The width and height of a key, in layout units (one key every four columns, 64 units).
        /// </summary>
        public const double KeySize = 58.0;

        /// <summary>
        /// The distance from one row to the next, in layout units.
        /// </summary>
        public const double RowPitch = 65.0;

        /// <summary>
        /// The key lines of the "Keyboard keynames" drawing in "Keyboards Technical Info", top row
        /// first, with the tab and the left frame bar taken off. Column 0 is the first character
        /// after the bar.
        /// </summary>
        public static readonly string[] GridDrawing =
        {
            "  G0  G1  G2  G3  G4  G5  G6  G7  G8  G9  G10 G11 G12 G13 G14      G47 G48 G49 G50 G51 G52 G53 G54  ",
            "                                                                   F47 F48 F49 F50 F51 F52 F53 F54  ",
            "    E0  E1  E2  E3  E4  E5  E6  E7  E8  E9  E10 E11 E12 E13 E14    E47 E48 E49 E50 E51 E52 E53 E54  ",
            "  D99 D0  D1  D2  D3  D4  D5  D6  D7  D8  D9  D10 D11 D12 D13      D47 D48 D49 D50 D51 D52 D53 D54  ",
            "  C99  C0  C1  C2  C3  C4  C5  C6  C7  C8  C9  C10 C11 C12 C13     C47 C48 C49 C50 C51 C52 C53 C54  ",
            "    B99   B0  B1  B2  B3  B4  B5  B6  B7  B8  B9  B10 B11          B47 B48 B49 B50 B51 B52 B53 B54  ",
            "                                A5                                 A47 A48 A49 A50 A51     A53      ",
        };

        private static readonly TDVKeyVisualMetadata[] s_keys = Build();

        /// <summary>
        /// Every key to draw, top row first, left to right.
        /// </summary>
        /// <returns>
        /// The keys. The same array every call; do not change it.
        /// </returns>
        public static TDVKeyVisualMetadata[] GetAllKeys() => s_keys;

        /// <summary>
        /// The width of the whole drawing, in layout units.
        /// </summary>
        public static double TotalWidth
        {
            get
            {
                double w = 0;
                for (int i = 0; i < s_keys.Length; i++)
                {
                    double r = s_keys[i].X + s_keys[i].Width;
                    if (r > w) w = r;
                }

                return w;
            }
        }

        /// <summary>
        /// The text on a key's cap.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <returns>
        /// The special key's name, or the layout file's legend without "(np)"; an empty string for a
        /// position the 4024 does not have.
        /// </returns>
        public static string CapLegend(string position)
        {
            string? special = Tdv4024Keyboard.SpecialKeyLegend(position);
            if (special != null) return special;
            if (!Tdv4024Keyboard.HasKey(position)) return string.Empty;

            string legend = Tdv4024Keyboard.Legend(position);
            int np = legend.IndexOf(" (np)", StringComparison.Ordinal);
            return np >= 0 ? legend.Substring(0, np) : legend;
        }

        /// <summary>
        /// Says whether a key is one of the 2215's local keys: MODE, BREAK, LINE, CLEAR or PRINT
        /// (codes F8h to FDh), which the terminal handles itself.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <returns>
        /// True when any of the key's codes is F8h to FDh.
        /// </returns>
        public static bool IsLocalKey(string position)
        {
            if (!Tdv4024Keyboard.HasKey(position)) return false;
            return IsLocalCode(Tdv4024Keyboard.KeyboardCode(position, false, false))
                || IsLocalCode(Tdv4024Keyboard.KeyboardCode(position, true, false))
                || IsLocalCode(Tdv4024Keyboard.KeyboardCode(position, false, true));
        }

        private static bool IsLocalCode(int code) => code >= 0xF8 && code <= 0xFD;

        private static TDVKeyVisualMetadata[] Build()
        {
            var keys = new List<TDVKeyVisualMetadata>(130);
            for (int row = 0; row < GridDrawing.Length; row++)
            {
                string line = GridDrawing[row];
                int i = 0;
                while (i < line.Length)
                {
                    char c = line[i];
                    if (c < 'A' || c > 'G' || i + 1 >= line.Length || line[i + 1] < '0' || line[i + 1] > '9')
                    {
                        i++;
                        continue;
                    }

                    int start = i;
                    while (i < line.Length && line[i] != ' ') i++;
                    string position = line.Substring(start, i - start);
                    if (!Tdv4024Keyboard.HasKey(position) && !Tdv4024Keyboard.IsSpecialKey(position)) continue;

                    double x = start * ColumnWidth;
                    double width = KeySize;
                    if (position == "A5")
                    {
                        // The space bar: from B2's column (18) to B9's (46) plus a key; a choice.
                        x = 18 * ColumnWidth;
                        width = (46 - 18) * ColumnWidth + KeySize;
                    }

                    keys.Add(Make(position, row, x, width));
                }
            }

            return keys.ToArray();
        }

        private static TDVKeyVisualMetadata Make(string position, int row, double x, double width)
        {
            char rowLetter = position[0];
            int column = int.Parse(position.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture);

            // SHIFT and CTRL are held (sticky on the on-screen keyboard); LOCK and CAPS are pressed
            // through to the session, which keeps them (Tdv4024KeyboardState); P1-P8 keep the push
            // key right-click. Everything else is pressed through as it is.
            KeyCategory category = KeyCategory.Function;
            if (position == "B99" || position == "B11" || position == "D0") category = KeyCategory.Modifier;
            else if (column >= 1 && column <= 8 && rowLetter == 'G') category = KeyCategory.PushKey;

            return new TDVKeyVisualMetadata(
                position, rowLetter, column,
                x, row * RowPitch, width, KeySize,
                TDVKeyColor.White, category, KeyRenderMode.Text,
                hasLED: false, symbolId: null, symbolSizeFactor: 1.0, symbolFilled: false,
                multiLineTexts: null, overlayText: null,
                isBindable: false, virtualKeyCode: 0);
        }
    }
}
