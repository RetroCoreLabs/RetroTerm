//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Fonts;
using RetroTerm.Core.Configuration;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// A 3270 tab draws its characters from the IBM 3191 ROM's dots (Ibm3191Glyphs), one dot per
    /// pixel in the 9 x 16 cell, group by group. The picture is saved as
    /// <c>images\rendered\ibm3270-rom-charset.png</c>.
    /// </summary>
    [Collection("Avalonia")]
    public class Ibm3191RenderTests
    {
        private static readonly string[] Groups =
        {
            "0123456789",
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
            "abcdefghijklmnopqrstuvwxyz",
            "àèìòùãõÿäëïöüâêîôûáéíóúñæøåçþðý",
            "ÀÈÌÒÙÃÕÄËÏÖÜÂÊÎÔÛÁÉÍÓÚÑÆØÅÇÞÐÝ",
            "><[])(}{=\"/|?!$#@%_&-.,:+;*'",
            "¦¢£¥·¤ß§¬¯°µ^~¨`´¸«»¶±½¿¡ªº",
        };

        [AvaloniaFact]
        public void EveryCharacterGroupIsDrawnDotForDotFromTheRom()
        {
            // Each group on its own screen row, from column 1: column 0 of row 0 holds the cursor.
            // The IBM 3191 font, chosen as a connection chooses it (TerminalFontChoices).
            var emulator = new Ibm3270Emulator(2) { FontName = TerminalFontChoices.Ibm3191 };
            var data = new List<byte> { Command3270.EraseWrite, 0x02 };
            for (int g = 0; g < Groups.Length; g++)
            {
                int address = (g * 2 * 80) + 1;
                data.Add(Order3270.SetBufferAddress);
                data.Add(Address12(address >> 6));
                data.Add(Address12(address & 0x3F));
                for (int i = 0; i < Groups[g].Length; i++)
                {
                    Assert.True(CodePage.Cp037.TryFromUnicode(Groups[g][i], out byte b), "not in code page 037: " + Groups[g][i]);
                    data.Add(b);
                }
            }

            emulator.ProcessData(data.ToArray());
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-rom-charset");
            Assert.Equal(Ibm3191Glyphs.CellWidth, shot.CellWidth);
            Assert.Equal(Ibm3191Glyphs.CellHeight, shot.CellHeight);

            var wrong = new StringBuilder();
            for (int g = 0; g < Groups.Length; g++)
            {
                for (int i = 0; i < Groups[g].Length; i++)
                {
                    Assert.True(Ibm3191Glyphs.TryGet(Groups[g][i], out Ibm3191Glyph? glyph), "the ROM has no " + Groups[g][i]);
                    string differs = CompareCell(shot, g * 2, i + 1, glyph!);
                    if (differs.Length != 0)
                    {
                        wrong.Append(Groups[g][i]).Append(':').Append(differs).Append('\n');
                    }
                }
            }

            Assert.True(wrong.Length == 0, wrong + shot.SavedPath);
        }

        /// <summary>
        /// Compares one rendered cell with a ROM glyph, dot by dot at each dot's centre.
        /// </summary>
        /// <param name="shot">
        /// The rendered screen.
        /// </param>
        /// <param name="row">
        /// Screen row.
        /// </param>
        /// <param name="column">
        /// Screen column.
        /// </param>
        /// <param name="glyph">
        /// The glyph expected there.
        /// </param>
        /// <param name="skipTopRow">
        /// Skip dot row 0 (line 25, where the rule above the line runs along it).
        /// </param>
        /// <returns>
        /// The dots that differ, empty when none does.
        /// </returns>
        internal static string CompareCell(RenderedScreenshot shot, int row, int column, Ibm3191Glyph glyph, bool skipTopRow = false)
        {
            var differs = new StringBuilder();
            double dotWidth = shot.CellWidth / Ibm3191Glyphs.CellWidth;
            double dotHeight = shot.CellHeight / Ibm3191Glyphs.CellHeight;
            for (int r = skipTopRow ? 1 : 0; r < Ibm3191Glyphs.CellHeight; r++)
            {
                for (int c = 0; c < Ibm3191Glyphs.CellWidth; c++)
                {
                    int px = (int)((column * shot.CellWidth) + ((c + 0.5) * dotWidth));
                    int py = (int)((row * shot.CellHeight) + ((r + 0.5) * dotHeight));
                    var p = shot.PixelAt(px, py);
                    bool lit = Math.Max(p.Red, Math.Max(p.Green, p.Blue)) > 80;
                    if (lit != glyph.IsLit(r, c))
                    {
                        differs.Append(' ').Append(c).Append(',').Append(r).Append(lit ? "+" : "-");
                    }
                }
            }

            return differs.ToString();
        }

        // A 12-bit buffer address byte (GA23-0059-4 p. 4-7, Figure 4-5).
        private static byte Address12(int sixBits)
        {
            byte[] table =
            {
                0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
                0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
                0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
                0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
            };
            return table[sixBits];
        }
    }
}
