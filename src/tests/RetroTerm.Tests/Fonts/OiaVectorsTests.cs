//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Text;

using RetroTerm.Core.Fonts;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Fonts
{
    /// <summary>
    /// The line-25 pictures drawn from shapes at the cell's real size (Ronny, 28 November 2026),
    /// checked against the 9 x 16 dot patterns, which stay the reference.
    /// </summary>
    public class OiaVectorsTests
    {
        private static readonly OiaPicture[] Pictures =
        {
            OiaPicture.Ready4, OiaPicture.OnlineA, OiaPicture.OnlineB, OiaPicture.Unowned,
            OiaPicture.SystemOperator, OiaPicture.DoNotEnter, OiaPicture.ClockLeft, OiaPicture.ClockRight,
            OiaPicture.ArrowLeft, OiaPicture.ArrowRight, OiaPicture.Operator, OiaPicture.MoreThan,
            OiaPicture.Insert,
        };

        [Fact]
        public void OnANineBySixteenCellTheShapesAreExactlyTheDotPattern()
        {
            var failures = new StringBuilder();
            for (int i = 0; i < Pictures.Length; i++)
            {
                ReadOnlySpan<string> rows = OiaPictures.RowsOf(Pictures[i]);
                bool[] lit = OiaVectors.Pixels(Pictures[i], OiaPictures.Width, OiaPictures.Height);
                Assert.Equal(OiaPictures.Width * OiaPictures.Height, lit.Length);
                for (int y = 0; y < OiaPictures.Height; y++)
                {
                    for (int x = 0; x < OiaPictures.Width; x++)
                    {
                        bool dot = rows[y][x] == '#';
                        if (dot != lit[(y * OiaPictures.Width) + x])
                        {
                            failures.Append(Pictures[i]).Append(" dot ").Append(x).Append(',').Append(y)
                                .Append(dot ? " is lit in the pattern but not drawn" : " is drawn but dark in the pattern").Append('\n');
                        }
                    }
                }
            }

            Assert.True(failures.Length == 0, failures.ToString());
        }

        [Fact]
        public void AtThreeTimesTheSizeEveryLitPixelIsOnOrNextToALitDotAndLinesAreThicker()
        {
            const int W = 27;
            const int H = 48;
            var failures = new StringBuilder();
            for (int i = 0; i < Pictures.Length; i++)
            {
                ReadOnlySpan<string> rows = OiaPictures.RowsOf(Pictures[i]);
                bool[] lit = OiaVectors.Pixels(Pictures[i], W, H);
                for (int py = 0; py < H; py++)
                {
                    for (int px = 0; px < W; px++)
                    {
                        if (!lit[(py * W) + px])
                        {
                            continue;
                        }

                        // The dot the pixel is in, and its neighbours: a smooth line between two
                        // dots may cross a corner of the dot beside them, never further.
                        int dx = px * OiaPictures.Width / W;
                        int dy = py * OiaPictures.Height / H;
                        bool near = false;
                        for (int ny = Math.Max(0, dy - 1); ny <= Math.Min(OiaPictures.Height - 1, dy + 1); ny++)
                        {
                            for (int nx = Math.Max(0, dx - 1); nx <= Math.Min(OiaPictures.Width - 1, dx + 1); nx++)
                            {
                                near |= rows[ny][nx] == '#';
                            }
                        }

                        if (!near)
                        {
                            failures.Append(Pictures[i]).Append(" pixel ").Append(px).Append(',').Append(py).Append(" is far from every lit dot\n");
                        }
                    }
                }
            }

            Assert.True(failures.Length == 0, failures.ToString());

            // The A's left upright (dot column 2, rows 3 to 9) is three pixels wide at three times
            // the size, not one: the line grows with the cell.
            bool[] a = OiaVectors.Pixels(OiaPicture.OnlineA, W, H);
            int row = (4 * 3) + 1;   // dot row 4, below the apex and above the crossbar
            int width = 0;
            for (int px = 0; px < 12; px++)
            {
                width += a[(row * W) + px] ? 1 : 0;
            }

            Assert.Equal(3, width);
        }

        [Fact]
        public void InACellNarrowerThanNineThe4StaysCutOutAndTheHeadsStayHollow()
        {
            // 7 x 15 is about Consolas at the usual size. The scaled dots of the first version
            // closed these up (ibm3270-line25-wait.png, 28 November 2026).
            bool[] ready = OiaVectors.Pixels(OiaPicture.Ready4, 7, 15);
            int dark = 0;
            for (int py = 2; py < 12; py++)
            {
                for (int px = 1; px < 6; px++)
                {
                    dark += ready[(py * 7) + px] ? 0 : 1;
                }
            }

            Assert.True(dark >= 8, "the 4 is closed up: " + dark + " dark pixels");

            // The head's middle (dot 4.5, 2.5 for the operator) is dark.
            bool[] op = OiaVectors.Pixels(OiaPicture.Operator, 7, 15);
            int hx = (int)(4.5 * 7 / 9.0);
            int hy = (int)(2.5 * 15 / 16.0);
            Assert.False(op[(hy * 7) + hx], "the operator's head is filled in");
        }

        [Fact]
        public void AComparisonSheetOfDotsAgainstShapesIsWritten()
        {
            // Not a check: a picture to look at. Each picture at three cell sizes, the scaled dots
            // (as drawn until 28 November 2026, OiaPictures.PixelsOfDot) on the left and the shapes
            // on the right. Saved beside the other rendered images.
            int[][] sizes = { new[] { 9, 16 }, new[] { 18, 32 }, new[] { 33, 60 } };
            const int Pad = 8;
            int pairWidth = 0;
            for (int s = 0; s < sizes.Length; s++)
            {
                pairWidth += (sizes[s][0] * 2) + (Pad * 3);
            }

            int rowHeight = sizes[sizes.Length - 1][1] + Pad;
            using var bitmap = new SKBitmap(pairWidth + Pad, (rowHeight * Pictures.Length) + Pad);
            bitmap.Erase(new SKColor(0x10, 0x10, 0x10));
            var ink = new SKColor(0xF0, 0xF0, 0xF0);
            var cell = new SKColor(0x30, 0x30, 0x30);
            for (int i = 0; i < Pictures.Length; i++)
            {
                int x = Pad;
                int y = Pad + (i * rowHeight);
                ReadOnlySpan<string> rows = OiaPictures.RowsOf(Pictures[i]);
                for (int s = 0; s < sizes.Length; s++)
                {
                    int w = sizes[s][0];
                    int h = sizes[s][1];

                    // Left: the scaled dots.
                    var dots = new bool[w * h];
                    for (int r = 0; r < OiaPictures.Height; r++)
                    {
                        OiaPictures.PixelsOfDot(r, OiaPictures.Height, h, out int y0, out int tall);
                        for (int c = 0; c < OiaPictures.Width; c++)
                        {
                            if (rows[r][c] != '#')
                            {
                                continue;
                            }

                            OiaPictures.PixelsOfDot(c, OiaPictures.Width, w, out int x0, out int wide);
                            for (int yy = y0; yy < y0 + tall; yy++)
                            {
                                for (int xx = x0; xx < x0 + wide; xx++)
                                {
                                    dots[(yy * w) + xx] = true;
                                }
                            }
                        }
                    }

                    Paint(bitmap, x, y, w, h, dots, ink, cell);
                    x += w + Pad;
                    Paint(bitmap, x, y, w, h, OiaVectors.Pixels(Pictures[i], w, h), ink, cell);
                    x += w + (Pad * 2);
                }
            }

            string folder = Path.Combine(Path.GetDirectoryName(typeof(OiaVectorsTests).Assembly.Location)!,
                "..", "..", "..", "Avalonia", "images", "rendered");
            Directory.CreateDirectory(folder);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using var file = File.Create(Path.Combine(folder, "ibm3270-line25-dots-against-shapes.png"));
            data.SaveTo(file);
        }

        private static void Paint(SKBitmap bitmap, int left, int top, int w, int h, bool[] lit, SKColor ink, SKColor cell)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bitmap.SetPixel(left + x, top + y, lit[(y * w) + x] ? ink : cell);
                }
            }
        }
    }
}
