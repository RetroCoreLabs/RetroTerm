//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Security.Cryptography;
using System.Text;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Fonts;

using Xunit;

namespace RetroTerm.Tests.Fonts
{
    /// <summary>
    /// The IBM 3191 character set extracted from ROM part 6456239 (docs\spec\IBM3270\ROM-3191.md).
    /// The ROM is not in the repository, so the table is pinned by its own checksum: a change to
    /// any dot, code or character turns <see cref="TheTableIsTheOneTheExtractionProduced"/> red.
    /// </summary>
    public class Ibm3191GlyphsTests
    {
        // What the extraction printed on 29 November 2026 (ROM-3191.md, "Extraction"), re-run the same day when X'4B' became the dotless i and the status pictures were named from the manuals.
        private const string ExtractedSha256 = "84da2340eee1cdcb26f578db08d29dc6ccfa806dc981d56b80fa28994b75c064";

        [Fact]
        public void TheTableIsTheOneTheExtractionProduced()
        {
            // The same sum the extraction script computes: per entry its code byte, its
            // character as UTF-16 little-endian, its 16 rows as ASCII.
            using var sha = SHA256.Create();
            var all = new System.Collections.Generic.List<byte>();
            for (int i = 0; i < Ibm3191Glyphs.All.Count; i++)
            {
                Ibm3191Glyph g = Ibm3191Glyphs.All[i];
                all.Add(g.Code);
                all.Add((byte)(g.Character & 0xFF));
                all.Add((byte)(g.Character >> 8));
                for (int r = 0; r < g.Rows.Length; r++)
                {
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
            Assert.Equal(ExtractedSha256, Ibm3191Glyphs.TableSha256);
            Assert.Equal(216, Ibm3191Glyphs.All.Count);
        }

        [Fact]
        public void EveryGlyphIsSixteenRowsOfEightDotsWithInkOnlyOnRowsOneToFourteen()
        {
            // Measured over the whole ROM character set: rows 0 and 15 are never lit.
            for (int i = 0; i < Ibm3191Glyphs.All.Count; i++)
            {
                Ibm3191Glyph g = Ibm3191Glyphs.All[i];
                Assert.Equal(16, g.Rows.Length);
                for (int r = 0; r < 16; r++)
                {
                    Assert.Equal(8, g.Rows[r].Length);
                    if (r == 0 || r == 15)
                    {
                        Assert.True(g.Rows[r] == "........", "X'" + g.Code.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + "' row " + r);
                    }
                }
            }
        }

        [Fact]
        public void TheNinthColumnIsStoredDotEightDrawnOnTheLeft()
        {
            // The System Operator box (X'FF') stores its right edge in dot 8 and no left edge;
            // with the 9th column on the left as a copy of dot 8 the box is closed on both sides,
            // and its top row is lit all 9 dots across.
            Ibm3191Glyph box = Ibm3191Glyphs.ByCode(0xFF)!;
            for (int c = 0; c < Ibm3191Glyphs.CellWidth; c++)
            {
                Assert.True(box.IsLit(1, c), "top of the box, column " + c);
            }

            Assert.True(box.IsLit(5, 0) && box.IsLit(5, 8), "the sides of the box");

            // The bold X is a mirror image across the 9 columns, row by row.
            Ibm3191Glyph x = Ibm3191Glyphs.ByCode(0xF6)!;
            for (int r = 0; r < 16; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    Assert.True(x.IsLit(r, c) == x.IsLit(r, 8 - c), "X row " + r + " column " + c);
                }
            }

            // A letter keeps a dark column on each side.
            Assert.True(Ibm3191Glyphs.TryGet('H', out Ibm3191Glyph? h));
            for (int r = 0; r < 16; r++)
            {
                Assert.False(h!.IsLit(r, 0));
                Assert.False(h.IsLit(r, 8));
            }
        }

        [Fact]
        public void EveryLine25PictureHasAGlyphInTheRom()
        {
            OiaPicture[] pictures =
            {
                OiaPicture.Ready4, OiaPicture.OnlineA, OiaPicture.OnlineB, OiaPicture.Unowned,
                OiaPicture.SystemOperator, OiaPicture.DoNotEnter, OiaPicture.ClockLeft, OiaPicture.ClockRight,
                OiaPicture.ArrowLeft, OiaPicture.ArrowRight, OiaPicture.Operator, OiaPicture.MoreThan,
                OiaPicture.Insert,
            };
            for (int i = 0; i < pictures.Length; i++)
            {
                int code = Ibm3191Glyphs.PictureCode(pictures[i]);
                Assert.True(code >= 0 && Ibm3191Glyphs.ByCode((byte)code) != null, pictures[i].ToString());
            }

            // The codes lowobservable/oec writes to a real 3278.
            Assert.Equal(0xF4, Ibm3191Glyphs.PictureCode(OiaPicture.ClockLeft));
            Assert.Equal(0xF5, Ibm3191Glyphs.PictureCode(OiaPicture.ClockRight));
            Assert.Equal(0xF6, Ibm3191Glyphs.PictureCode(OiaPicture.DoNotEnter));
            Assert.Equal(0xDB, Ibm3191Glyphs.PictureCode(OiaPicture.Operator));
            Assert.Equal(0xF8, Ibm3191Glyphs.PictureCode(OiaPicture.ArrowLeft));
            Assert.Equal(0xD8, Ibm3191Glyphs.PictureCode(OiaPicture.ArrowRight));
        }

        [Fact]
        public void TheRomHasEveryCodePage037CharacterButEleven()
        {
            // Code page 037, X'41' to X'FE': the ROM's character set has all of them except these,
            // which are drawn from the system font (ROM-3191.md, "What the ROM lacks").
            string[] lacking =
            {
                "41:00A0", "AF:00AE", "B4:00A9", "B7:00BC", "B9:00BE", "BF:00D7", "CA:00AD",
                "DA:00B9", "E1:00F7", "EA:00B2", "FA:00B3",
            };
            var found = new System.Collections.Generic.List<string>();
            for (int b = 0x41; b < 0xFF; b++)
            {
                char c = CodePage.Cp037.ToUnicode((byte)b);
                if (c == '\0' || Ibm3191Glyphs.TryGet(c, out _))
                {
                    continue;
                }

                found.Add(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + ":"
                    + ((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
            }

            Assert.Equal(string.Join(" ", lacking), string.Join(" ", found));
        }
    }
}
