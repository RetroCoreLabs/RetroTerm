//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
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
    /// IBM's APL dots from the 3274 firmware (docs\spec\IBM3270\FIRMWARE-FONTS.md), drawn on a 3270
    /// tab instead of RetroTerm's own drawings for every character IBM's font has.
    /// </summary>
    [Collection("Avalonia")]
    public class IbmAplGlyphTests
    {
        // What the extraction printed on 29 November 2026.
        private const string ExtractedSha256 = "fd491ffec025ada47aac64ef35fb3008e5ab9dc8b8bab7bb26effc5a4973eaa3";

        // The 11 of RetroTerm's 50 drawings IBM's firmware font has no glyph for: APL2-only
        // characters (blackened on the GA27-3831-02 chart) and the two bar graphics that sit on
        // the cell edge.
        private static readonly byte[] KeptOurs = { 0x70, 0x73, 0x74, 0x75, 0x76, 0x77, 0x83, 0x84, 0xCC, 0xCE, 0xEC };

        [Fact]
        public void TheTableIsTheOneTheExtractionProduced()
        {
            using var sha = SHA256.Create();
            var all = new List<byte>();
            for (int i = 0; i < IbmAplGlyphs.All.Count; i++)
            {
                IbmAplGlyph g = IbmAplGlyphs.All[i];
                all.Add(g.Code);
                all.Add((byte)(g.Character & 0xFF));
                all.Add((byte)(g.Character >> 8));
                for (int r = 0; r < g.Rows.Length; r++)
                {
                    Assert.Equal(9, g.Rows[r].Length);
                    all.AddRange(Encoding.ASCII.GetBytes(g.Rows[r]));
                }
            }

            byte[] hash = sha.ComputeHash(all.ToArray());
            var hex = new StringBuilder();
            for (int i = 0; i < hash.Length; i++)
            {
                hex.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            }

            Assert.Equal(ExtractedSha256, hex.ToString());
            Assert.Equal(ExtractedSha256, IbmAplGlyphs.TableSha256);
        }

        [Fact]
        public void EveryOneOfTheFiftyIsEitherIbmsOrInTheKeptList()
        {
            // Same code, same character as RetroTerm's own table, and together they are all 50.
            int ibm = 0;
            for (int i = 0; i < AplGlyphs.Count; i++)
            {
                byte code = AplGlyphs.CodeAt(i);
                char c = AplGlyphs.CharacterAt(i);
                bool kept = Array.IndexOf(KeptOurs, code) >= 0;
                bool has = IbmAplGlyphs.TryGet(c, out IbmAplGlyph? g);
                Assert.True(kept != has, "X'" + code.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + "' " + c);
                if (has)
                {
                    Assert.Equal(code, g!.Code);
                    ibm++;
                }
            }

            Assert.Equal(39, ibm);
            Assert.Equal(39, IbmAplGlyphs.All.Count);
        }

        [AvaloniaFact]
        public void EachIbmGlyphIsDrawnDotForDot()
        {
            var faults = new StringBuilder();
            for (int i = 0; i < IbmAplGlyphs.All.Count; i++)
            {
                IbmAplGlyph g = IbmAplGlyphs.All[i];
                // The IBM 3191 font: IBM's APL dots are drawn in the ROM's cell (TrueType draws
                // RetroTerm's own APL shapes instead).
                var emulator = new Ibm3270Emulator { FontName = TerminalFontChoices.Ibm3191 };
                emulator.ProcessData(new byte[]
                {
                    Command3270.EraseWrite, 0x02,
                    Order3270.SetBufferAddress, 0xC1, 0xD1, // address 81: row 1, column 1
                    Order3270.GraphicEscape, g.Code,
                });
                emulator.Refresh();
                using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator);
                for (int r = 0; r < 16; r++)
                {
                    for (int c = 0; c < 9; c++)
                    {
                        var p = shot.PixelAt((int)(shot.CellWidth + c + 0.5), (int)(shot.CellHeight + r + 0.5));
                        bool lit = Math.Max(p.Red, Math.Max(p.Green, p.Blue)) > 80;
                        if (lit != (g.Rows[r][c] == '#'))
                        {
                            faults.Append(g.Name).Append(' ').Append(c).Append(',').Append(r).Append(lit ? "+" : "-").Append('\n');
                        }
                    }
                }
            }

            Assert.True(faults.Length == 0, faults.ToString());
        }
    }
}
