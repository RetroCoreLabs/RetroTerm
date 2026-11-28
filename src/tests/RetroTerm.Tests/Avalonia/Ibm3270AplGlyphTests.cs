//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// RetroTerm's own drawings of the 50 code page 310 (APL) characters the 3270 screen font
    /// lacks (<see cref="AplGlyphs"/>; Ronny, 28 November 2026). Each is drawn by the real renderer
    /// and must put ink inside its own cell and nowhere else. The table picture
    /// images\rendered\ibm3270-apl-glyphs.png sorts them by GA27-2890-4 Figure 4-10, for Ronny to
    /// compare beside IBM's figure.
    /// </summary>
    [Collection("Avalonia")]
    public class Ibm3270AplGlyphTests
    {
        /// <summary>
        /// The two of the 50 that Figure 4-10 also shows in its Non-APL Mode columns (as the
        /// Upshift of ` and of 1): tilde and stile. On the keyboard those are the base code page's
        /// ~ and |; the code page 310 characters look the same.
        /// </summary>
        internal static readonly byte[] WithoutAplMode = { 0x80, 0xBF };

        /// <summary>
        /// The ones Figure 4-10 does not show at all, in either mode (the bar graphics X'83' and
        /// X'84' "cannot be entered from either the APL or the Text keyboard", GA27-2837-9 fig.
        /// 10-41 note 4; the rest are later APL2 additions).
        /// </summary>
        internal static readonly byte[] NotInFigure = { 0x70, 0x73, 0x74, 0x75, 0x76, 0x77, 0x83, 0x84, 0x9C, 0xA4, 0xCC, 0xCE, 0xEC };

        [Fact]
        public void ThereAreFiftyAndEachHasStrokes()
        {
            Assert.Equal(50, AplGlyphs.Count);
            for (int i = 0; i < AplGlyphs.Count; i++)
            {
                Assert.True(AplGlyphs.StrokesOf(AplGlyphs.CharacterAt(i)).Length > 0, AplGlyphs.NameAt(i));
            }
        }

        [AvaloniaFact]
        public void EachOfTheFiftyHasInkAndItsInkStaysInsideItsCell()
        {
            var faults = new StringBuilder();
            for (int i = 0; i < AplGlyphs.Count; i++)
            {
                byte code = AplGlyphs.CodeAt(i);
                Ibm3270Emulator emulator = Screen(code);
                emulator.Refresh();
                var cell = emulator.Buffer.GetCell(1, 1);
                if (cell.CharacterSet != TerminalEmulatorBase.AplGlyphCharacterSet)
                {
                    faults.Append(Hex(code)).Append(" is not marked as an APL drawing\n");
                    continue;
                }

                using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator);

                // Ink is what differs from the same screen with a blank in that cell: the cursor
                // and anything else the screen always draws are the same in both and drop out.
                using RenderedScreenshot blank = RenderedScreenshot.Capture(Screen(0x40));

                // Look over rows 0-2 and columns 0-2, so ink that spills out of row 1 column 1
                // is seen.
                int minY = int.MaxValue, maxY = -1, minX = int.MaxValue, maxX = -1;
                for (int y = 0; y < (int)(3 * shot.CellHeight); y++)
                {
                    for (int x = 0; x < (int)(3 * shot.CellWidth); x++)
                    {
                        if (!RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, y), blank.PixelAt(x, y), 24))
                        {
                            minY = Math.Min(minY, y);
                            maxY = Math.Max(maxY, y);
                            minX = Math.Min(minX, x);
                            maxX = Math.Max(maxX, x);
                        }
                    }
                }

                if (maxY < 0)
                {
                    faults.Append(Hex(code)).Append(' ').Append(AplGlyphs.CharacterAt(i)).Append(" has no ink\n");
                    continue;
                }

                // The cell's own pixel rows and columns; a pixel shared with the next cell on a
                // fractional edge counts as inside.
                int top = (int)Math.Floor(shot.CellHeight);
                int bottom = (int)Math.Ceiling(2 * shot.CellHeight) - 1;
                int left = (int)Math.Floor(shot.CellWidth);
                int right = (int)Math.Ceiling(2 * shot.CellWidth) - 1;
                if (minY < top || maxY > bottom || minX < left || maxX > right)
                {
                    faults.Append(Hex(code)).Append(' ').Append(AplGlyphs.CharacterAt(i))
                        .Append(" ink x ").Append(minX).Append('-').Append(maxX).Append(" y ").Append(minY).Append('-').Append(maxY)
                        .Append(" leaves the cell x ").Append(left).Append('-').Append(right).Append(" y ").Append(top).Append('-').Append(bottom).Append('\n');
                }
            }

            using (RenderedScreenshot table = RenderedScreenshot.Capture(Table(), "ibm3270-apl-glyphs"))
            {
                Assert.True(table.CellHasInk(2, 7), "the table drew nothing at its first character: " + table.SavedPath);
            }

            Assert.True(faults.Length == 0, faults.ToString());
        }

        [AvaloniaFact]
        public void TheSameByteOutsideAGraphicEscapeIsTheBaseCodePageNotTheDrawing()
        {
            // X'70' without Graphic Escape is a code page 37 character, drawn from the font.
            var emulator = new Ibm3270Emulator();
            emulator.ProcessData(new byte[] { Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0xC1, 0x70 });
            emulator.Refresh();
            Assert.NotEqual(TerminalEmulatorBase.AplGlyphCharacterSet, emulator.Buffer.GetCell(0, 1).CharacterSet);
        }

        private static string Hex(byte b) => "X'" + b.ToString("X2", CultureInfo.InvariantCulture) + "'";

        // A model 2 screen with one code page 310 byte, behind a Graphic Escape, at row 1 column 1.
        private static Ibm3270Emulator Screen(byte b)
        {
            var emulator = new Ibm3270Emulator();
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02,
                Order3270.SetBufferAddress, 0xC1, 0xD1, // address 81: row 1, column 1
                Order3270.GraphicEscape, b,
            });
            return emulator;
        }

        // The table: three groups, each a heading line and then entries "X'70' c", eight to a line.
        private static Ibm3270Emulator Table()
        {
            Assert.True(CodePage.TryGet(37, out CodePage? cp37));
            var data = new List<byte> { Command3270.EraseWrite, 0x02 };
            int row = 0;

            var withoutApl = new List<byte>(WithoutAplMode);
            var notInFigure = new List<byte>(NotInFigure);
            var aplOnly = new List<byte>();
            for (int i = 0; i < AplGlyphs.Count; i++)
            {
                byte code = AplGlyphs.CodeAt(i);
                if (!withoutApl.Contains(code) && !notInFigure.Contains(code))
                {
                    aplOnly.Add(code);
                }
            }

            row = Group(data, cp37!, row, "WITHOUT APL MODE - FIGURE 4-10 NON-APL COLUMNS", withoutApl);
            row = Group(data, cp37!, row, "APL MODE ONLY - FIGURE 4-10 APL COLUMNS", aplOnly);
            Group(data, cp37!, row, "NOT ON FIGURE 4-10", notInFigure);

            var emulator = new Ibm3270Emulator();
            emulator.ProcessData(data.ToArray());
            return emulator;
        }

        private static int Group(List<byte> data, CodePage cp37, int row, string heading, List<byte> codes)
        {
            Text(data, cp37, (row * 80) + 1, heading + " (" + codes.Count + ")");
            row += 2;
            Span<byte> two = stackalloc byte[2];
            for (int i = 0; i < codes.Count; i++)
            {
                int address = (row * 80) + ((i % 8) * 10);
                Text(data, cp37, address, Hex(codes[i]));
                BufferAddress.Encode(address + 7, 1920, two);
                data.Add(Order3270.SetBufferAddress);
                data.Add(two[0]);
                data.Add(two[1]);
                data.Add(Order3270.GraphicEscape);
                data.Add(codes[i]);
                if (i % 8 == 7 || i == codes.Count - 1)
                {
                    row += 2;
                }
            }

            return row;
        }

        private static void Text(List<byte> data, CodePage cp37, int address, string text)
        {
            Span<byte> two = stackalloc byte[2];
            BufferAddress.Encode(address, 1920, two);
            data.Add(Order3270.SetBufferAddress);
            data.Add(two[0]);
            data.Add(two[1]);
            for (int i = 0; i < text.Length; i++)
            {
                Assert.True(cp37.TryFromUnicode(text[i], out byte b), "no EBCDIC for '" + text[i] + "'");
                data.Add(b);
            }
        }
    }
}
