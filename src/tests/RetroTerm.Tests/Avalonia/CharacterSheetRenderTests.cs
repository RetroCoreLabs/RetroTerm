//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Avalonia.Headless.XUnit;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// Character sheets for checking the fonts by eye: every character code of a terminal, in
    /// every font it offers, with a table beside each picture that says which Unicode character
    /// each code was stored as.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Ronny, 29 November 2026: a few letters and digits tell nothing about the quality of a font;
    /// the full character set with its special symbols, and every line-25 symbol, must be shown.
    /// Each test saves charsheet-NAME.png (the rendered screen) and charsheet-NAME.tsv (one line
    /// per code: set, code, row, column, the Unicode code point stored in that cell, and the
    /// cell's character-set number) into the rendered-images folder.
    /// </para>
    /// <para>
    /// The table is read back from the emulator's own buffer after the bytes were processed, so it
    /// shows what the emulator really did with each code, not what this test expects.
    /// </para>
    /// </remarks>
    [Collection("Avalonia")]
    public class CharacterSheetRenderTests
    {
        [AvaloniaTheory]
        [InlineData(TerminalFontChoices.TrueType)]
        [InlineData(TerminalFontChoices.Ibm3191)]
        public void Ibm3270EveryCodeAndEveryLine25Symbol(string font)
        {
            // A model 4 (43 rows) so the whole EBCDIC chart, the whole APL chart and a row of
            // line-25 symbols fit on one screen.
            //  - rows 0 to 11: EBCDIC 40 to FF, one chart row per 16 codes, 3 columns apart;
            //  - rows 13 to 24: the same codes after Graphic Escape (the APL set);
            //  - row 27: every line-25 symbol, 3 columns apart;
            //  - line 25 (the last row) as the terminal draws it, connected.
            var emulator = new Ibm3270Emulator(4);
            emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
            var data = new System.Collections.Generic.List<byte> { Command3270.EraseWrite, 0x02 };
            for (int code = 0x40; code <= 0xFF; code++)
            {
                AddAt(data, ((code >> 4) - 4) * 80 + 8 + ((code & 0x0F) * 3), (byte)code, false);
                AddAt(data, (((code >> 4) - 4) + 13) * 80 + 8 + ((code & 0x0F) * 3), (byte)code, true);
            }

            emulator.ProcessData(data.ToArray());
            emulator.FontName = font;
            emulator.Refresh();

            Array pictures = Enum.GetValues(typeof(OiaPicture));
            int placed = 0;
            string name = "charsheet-ibm3278-4-" + Slug(font);
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, name, configureCanvas: _ => PlacePictures(emulator, pictures));

            var table = new StringBuilder("set\tcode\trow\tcolumn\tunicode\tcharacter\tcellset\n");
            for (int code = 0x40; code <= 0xFF; code++)
            {
                int row = (code >> 4) - 4;
                int column = 8 + ((code & 0x0F) * 3);
                AppendCell(table, "EBCDIC", code, emulator.Buffer, row, column);
                AppendCell(table, "APL (GE)", code, emulator.Buffer, row + 13, column);
            }

            placed = 0;
            for (int i = 0; i < pictures.Length; i++)
            {
                var picture = (OiaPicture)pictures.GetValue(i)!;
                if (picture == OiaPicture.None || picture == OiaPicture.Covered)
                {
                    continue;
                }

                table.Append("line 25\t").Append(picture).Append("\t27\t").Append(8 + (placed * 3)).Append("\t\t\t")
                    .Append(OiaPictures.CharacterSetOf(picture)).Append('\n');
                placed++;
            }

            for (int c = 0; c < 80; c++)
            {
                AppendCell(table, "line 25 drawn", c, emulator.Buffer, emulator.StatusRow, c);
            }

            File.WriteAllText(Path.ChangeExtension(shot.SavedPath!, ".tsv"), table.ToString());
            Assert.True(shot.CellHasInk(0xC - 4, 8 + 3), "nothing drawn for EBCDIC C1 (A): " + shot.SavedPath);
        }

        [AvaloniaTheory]
        [InlineData("TDV2200", TerminalFontChoices.Tdv2200Rom)]
        [InlineData("TDV2200", TerminalFontChoices.TrueType)]
        [InlineData("TDV2215", TerminalFontChoices.Tdv2215Rom)]
        [InlineData("TDV2215", TerminalFontChoices.TrueType)]
        public void TdvEveryCodeInEveryCharacterSet(string terminal, string font)
        {
            // Every code of character sets 1, 2 and 3, chosen the way a host chooses them: plain
            // for set 1, SS2 (ESC N) before each code for set 2, SS3 (ESC O) for set 3. Three rows
            // of 32 codes per set, two columns apart, a blank row between sets. Codes 0x00-0x1F
            // are not shown: on the wire they are control codes, even after a single shift (the
            // 2215 ROM has raised and lowered digits there in set 3, which no host byte reaches).
            //
            // Until 30 November 2026 this chose the sets with SetCharacterSet, which the 2215 does
            // not use at all, so its sheet showed set 1 five times.
            var emulator = (TDVEmulatorBase)EmulatorFactory.CreateEmulator(terminal, 80, 25);
            var table = new StringBuilder("set\tcode\trow\tcolumn\tunicode\tcharacter\tcellset\n");
            byte[] shifts = { 0, (byte)'N', (byte)'O' };
            string[] names = { "set 1", "set 2 (SS2)", "set 3 (SS3)" };
            for (int k = 0; k < shifts.Length; k++)
            {
                int first = 0x20;
                for (int code = first; code <= 0x7E; code++)
                {
                    int index = code - first;
                    int row = (k * 4) + (index / 32);
                    int column = 2 * (index % 32);
                    emulator.Cursor.Row = row;
                    emulator.Cursor.Column = column;
                    emulator.ProcessData(shifts[k] == 0 ? new[] { (byte)code } : new[] { (byte)0x1B, shifts[k], (byte)code });
                    AppendCell(table, names[k], code, emulator.Buffer, row, column);
                }
            }

            emulator.FontName = font;
            string name = "charsheet-" + terminal.ToLowerInvariant() + "-" + Slug(font);
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, name);
            File.WriteAllText(Path.ChangeExtension(shot.SavedPath!, ".tsv"), table.ToString());
            Assert.True(shot.CellHasInk(0, 2), "nothing drawn for code 21: " + shot.SavedPath);
        }

        [AvaloniaTheory]
        [InlineData("TDV2200", TerminalFontChoices.Tdv2200Rom)]
        [InlineData("TDV2215", TerminalFontChoices.Tdv2215Rom)]
        public void TheRomFontDrawsExactlyWhatItDrewBeforeCellsHeldUnicode(string terminal, string font)
        {
            // Every code of sets 1-3, drawn twice: as the emulator now stores it (Unicode in the
            // codepoint, the ROM code beside it), and rewritten the way cells were stored before
            // 30 November 2026 (the ROM code in the codepoint, nothing beside it). The pictures
            // must be identical to the pixel.
            var emulator = (TDVEmulatorBase)EmulatorFactory.CreateEmulator(terminal, 80, 25);
            byte[] shifts = { 0, (byte)'N', (byte)'O' };
            for (int k = 0; k < shifts.Length; k++)
            {
                for (int code = 0x21; code <= 0x7E; code++)
                {
                    emulator.Cursor.Row = (k * 4) + ((code - 0x20) / 32);
                    emulator.Cursor.Column = 2 * ((code - 0x20) % 32);
                    emulator.ProcessData(shifts[k] == 0 ? new[] { (byte)code } : new[] { (byte)0x1B, shifts[k], (byte)code });
                }
            }

            emulator.FontName = font;
            using RenderedScreenshot now = RenderedScreenshot.Capture(emulator);

            int marked = 0;
            for (int row = 0; row < emulator.Buffer.Height; row++)
            {
                for (int column = 0; column < emulator.Buffer.Width; column++)
                {
                    TerminalCell cell = emulator.Buffer.GetCell(row, column);
                    // Code 00 is left as it is: in the old form a codepoint of 0 is an empty cell,
                    // so no cell was ever stored that way. It exists since 9 December 2026, when
                    // the TDV 2200 began storing national positions as character-generator page 1
                    // codes and # in Norwegian became set 3 code 00 (Tdv2200NationalCharacters).
                    if (TdvCharacterGenerator.HasRomCode(cell))
                    {
                        marked++;
                    }

                    if (TdvCharacterGenerator.HasRomCode(cell) && TdvCharacterGenerator.RomCode(cell) != 0)
                    {
                        cell.Codepoint = TdvCharacterGenerator.RomCode(cell);
                        cell.CharacterSet = 0;
                        emulator.Buffer.SetCell(row, column, cell);
                    }
                }
            }

            emulator.PublishFrame();
            using RenderedScreenshot before = RenderedScreenshot.Capture(emulator);
            // The TDV 2200's ESC O writes only for 30h-6Fh (U93 28D1), 64 of the 94 codes.
            int expected = terminal == "TDV2200" ? (2 * 94) + 64 : 3 * 94;
            Assert.True(marked >= expected, "only " + marked + " cells carried a ROM code");
            // Name the cells that differ, so a failure says which codes changed.
            var differing = new StringBuilder();
            for (int row = 0; row < emulator.Buffer.Height; row++)
            {
                for (int column = 0; column < emulator.Buffer.Width; column++)
                {
                    if (now.InkPixelsInCell(row, column) != before.InkPixelsInCell(row, column))
                    {
                        TerminalCell cell = emulator.Buffer.GetCell(row, column);
                        differing.Append(" r" + row + "c" + column + " set " + cell.FontNumber + " code " + cell.Codepoint.ToString("X2"));
                    }
                }
            }

            Assert.True(now.FractionDifferentFrom(before, tolerance: 0) == 0.0, "differs at" + differing);
        }

        [AvaloniaFact]
        public void TrueTypeDrawsGreekAndBoxesNotTheAsciiLetters()
        {
            // TDV 2200 in the TrueType font: "A!g" plain on row 0, the same bytes in set 2
            // (Gamma, alpha, a corner) on row 2, and the rising bar E (no Unicode) on row 4.
            var emulator = (TDVEmulatorBase)EmulatorFactory.CreateEmulator("TDV2200", 80, 25);
            emulator.ProcessData(Encoding.ASCII.GetBytes("A!g\r\n\r\n\u001bnA!g\r\n\r\nE"));
            emulator.FontName = TerminalFontChoices.TrueType;
            // Whole-pixel cells, so the same glyph on two rows draws the same pixels.
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "tdv2200-truetype-set2", cellPixelWidth: 10, cellPixelHeight: 20);
            for (int column = 0; column < 3; column++)
            {
                Assert.True(shot.CellHasInk(2, column), "set 2 column " + column + " drew nothing: " + shot.SavedPath);
                Assert.True(CellsDiffer(shot, 0, column, 2, column), "set 2 column " + column + " drew the ASCII letter: " + shot.SavedPath);
            }

            // The bar has no Unicode character and is drawn from the ROM dots.
            Assert.True(shot.CellHasInk(4, 0), "the rising bar drew nothing: " + shot.SavedPath);
        }

        // True when two cells' pixels differ (any pixel beyond a small tolerance).
        private static bool CellsDiffer(RenderedScreenshot shot, int rowA, int columnA, int rowB, int columnB)
        {
            int width = (int)shot.CellWidth;
            int height = (int)shot.CellHeight;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var a = shot.PixelAt((int)(columnA * shot.CellWidth) + x, (int)(rowA * shot.CellHeight) + y);
                    var b = shot.PixelAt((int)(columnB * shot.CellWidth) + x, (int)(rowB * shot.CellHeight) + y);
                    if (!RenderedScreenshot.ApproximatelyEqual(a, b, 24))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Every line-25 symbol on row 27, 3 columns apart, each in a cell of line 25 (its
        // colours) carrying the picture's character set. Done after the canvas took the emulator,
        // because taking it repaints the screen from the 3270 buffer.
        private static void PlacePictures(Ibm3270Emulator emulator, Array pictures)
        {
            int placed = 0;
            for (int i = 0; i < pictures.Length; i++)
            {
                var picture = (OiaPicture)pictures.GetValue(i)!;
                if (picture == OiaPicture.None || picture == OiaPicture.Covered)
                {
                    continue;
                }

                TerminalCell cell = emulator.Buffer.GetCell(emulator.StatusRow, 79);
                cell.Codepoint = '?';
                cell.CharacterSet = OiaPictures.CharacterSetOf(picture);
                emulator.Buffer.SetCell(27, 8 + (placed * 3), cell);
                placed++;
            }

            // The canvas draws the last published frame, not the live buffer.
            emulator.PublishFrame();
        }

        private static string Slug(string font) => font.Replace(" ", "-", StringComparison.Ordinal).ToLowerInvariant();

        private static void AppendCell(StringBuilder table, string set, int code, TerminalBuffer buffer, int row, int column)
        {
            TerminalCell cell = buffer.GetCell(row, column);
            table.Append(set).Append('\t').Append(code.ToString("X2", CultureInfo.InvariantCulture)).Append('\t')
                .Append(row).Append('\t').Append(column).Append('\t')
                .Append("U+").Append(cell.Codepoint.ToString("X4", CultureInfo.InvariantCulture)).Append('\t');
            if (cell.Codepoint >= 0x20 && cell.Codepoint != 0x7F && cell.Codepoint <= 0x10FFFF)
            {
                table.Append(char.ConvertFromUtf32((int)cell.Codepoint));
            }

            table.Append('\t').Append(cell.CharacterSet).Append('\n');
        }

        // SBA to an address, then the byte (after a Graphic Escape order when apl is true).
        private static void AddAt(System.Collections.Generic.List<byte> data, int address, byte code, bool apl)
        {
            data.Add(Order3270.SetBufferAddress);
            data.Add(Address12(address >> 6));
            data.Add(Address12(address & 0x3F));
            if (apl)
            {
                data.Add(Order3270.GraphicEscape);
            }

            data.Add(code);
        }

        // The 12-bit address code of six bits (GA23-0059-4, Figure D-1).
        private static byte Address12(int sixBits)
        {
            ReadOnlySpan<byte> codes = new byte[]
            {
                0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
                0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
                0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
                0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
            };
            return codes[sixBits];
        }
    }
}
