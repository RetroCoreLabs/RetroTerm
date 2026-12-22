//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.IO.Compression;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A sheet of printed dots: what a dot-matrix printer's pins put on the paper.
    /// </summary>
    /// <remarks>
    /// The dots are not square. A column is one step of the print head and a row is one pin, so the
    /// picture carries how many of each there are to the inch; whatever draws it scales by those, so
    /// a circle printed by the board comes out round on the PDF and the screen.
    /// </remarks>
    public sealed class DotPicture
    {
        private readonly bool[] _dots;

        // The colour of each dot, alpha in the high byte, or null for a one-colour picture (black
        // dots). Set only by the colour constructor: a terminal's colour graphics printed by Print
        // Screen (BUGS.md B78; Ronny chose "colour, as on screen", 22 December 2026).
        private readonly uint[]? _colours;

        /// <summary>
        /// Creates a picture from its dots, row by row.
        /// </summary>
        /// <param name="width">
        /// Columns.
        /// </param>
        /// <param name="height">
        /// Rows.
        /// </param>
        /// <param name="dots">
        /// The dots, row after row, true for a printed dot. Taken over, not copied.
        /// </param>
        /// <param name="columnsPerInch">
        /// How many columns make an inch across.
        /// </param>
        /// <param name="rowsPerInch">
        /// How many rows make an inch down.
        /// </param>
        public DotPicture(int width, int height, bool[] dots, int columnsPerInch, int rowsPerInch)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            if (dots == null) throw new ArgumentNullException(nameof(dots));
            if (dots.Length != width * height) throw new ArgumentException("one dot per column and row", nameof(dots));
            if (columnsPerInch <= 0) throw new ArgumentOutOfRangeException(nameof(columnsPerInch));
            if (rowsPerInch <= 0) throw new ArgumentOutOfRangeException(nameof(rowsPerInch));

            Width = width;
            Height = height;
            _dots = dots;
            ColumnsPerInch = columnsPerInch;
            RowsPerInch = rowsPerInch;
        }

        /// <summary>
        /// Creates a colour picture from its pixels, row by row: a pixel whose alpha byte is 0 is
        /// paper (left white); every other pixel is printed in its own colour.
        /// </summary>
        /// <param name="width">
        /// Columns.
        /// </param>
        /// <param name="height">
        /// Rows.
        /// </param>
        /// <param name="colours">
        /// The pixels, row after row, as 0xAARRGGBB. Taken over, not copied.
        /// </param>
        /// <param name="columnsPerInch">
        /// How many columns make an inch across.
        /// </param>
        /// <param name="rowsPerInch">
        /// How many rows make an inch down.
        /// </param>
        public DotPicture(int width, int height, uint[] colours, int columnsPerInch, int rowsPerInch)
            : this(width, height, PrintedDots(width, height, colours), columnsPerInch, rowsPerInch)
        {
            _colours = colours;
        }

        /// <summary>
        /// Gets a value indicating whether the picture carries colours; false for black dots.
        /// </summary>
        public bool HasColour => _colours != null;

        /// <summary>
        /// The colour a place is printed in, as 0xFFRRGGBB: white for paper or a place outside the
        /// picture, black for a dot of a one-colour picture, the pixel's own colour otherwise.
        /// </summary>
        /// <param name="x">
        /// The column, from 0 at the left.
        /// </param>
        /// <param name="y">
        /// The row, from 0 at the top.
        /// </param>
        /// <returns>
        /// The colour, always fully opaque.
        /// </returns>
        public uint ColourAt(int x, int y)
        {
            if (!IsPrinted(x, y)) return 0xFFFFFFFF;
            return _colours == null ? 0xFF000000 : (_colours[(y * Width) + x] | 0xFF000000);
        }

        /// <summary>
        /// Gets the number of columns.
        /// </summary>
        public int Width { get; }

        /// <summary>
        /// Gets the number of rows.
        /// </summary>
        public int Height { get; }

        /// <summary>
        /// Gets how many columns make an inch across.
        /// </summary>
        public int ColumnsPerInch { get; }

        /// <summary>
        /// Gets how many rows make an inch down.
        /// </summary>
        public int RowsPerInch { get; }

        /// <summary>
        /// Whether a dot was printed.
        /// </summary>
        /// <param name="x">
        /// The column, from 0 at the left.
        /// </param>
        /// <param name="y">
        /// The row, from 0 at the top.
        /// </param>
        /// <returns>
        /// True when the dot is printed; false for paper or a place outside the picture.
        /// </returns>
        public bool IsPrinted(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return false;
            return _dots[(y * Width) + x];
        }

        /// <summary>
        /// The picture as a PNG file: black dots (or, for a colour picture, each dot in its colour)
        /// on white paper, one pixel per dot, with the dot sizes written in the file so a viewer
        /// that reads them shows it in the right shape.
        /// </summary>
        /// <returns>
        /// The PNG file's bytes.
        /// </returns>
        public byte[] ToPng()
        {
            if (_colours != null) return ToColourPng();

            // 1-bit greyscale, 0 black, 1 white. Each row starts with filter byte 0 (none).
            int rowBytes = (Width + 7) / 8;
            var raw = new byte[(rowBytes + 1) * Height];
            for (int y = 0; y < Height; y++)
            {
                int start = y * (rowBytes + 1);
                raw[start] = 0;
                for (int x = 0; x < Width; x++)
                {
                    if (!_dots[(y * Width) + x])
                    {
                        raw[start + 1 + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                    }
                }

                // The unused bits at the end of a row are white too.
                for (int x = Width; x < rowBytes * 8; x++)
                {
                    raw[start + 1 + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                }
            }

            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);

            var header = new byte[13];
            WriteBigEndian(header, 0, (uint)Width);
            WriteBigEndian(header, 4, (uint)Height);
            header[8] = 1;    // bit depth
            header[9] = 0;    // greyscale
            WriteChunk(png, "IHDR", header);
            WritePhysicalAndData(png, raw);
            return png.ToArray();
        }

        // A colour picture's PNG: 8-bit RGB, paper white, filter byte 0 on each row.
        private byte[] ToColourPng()
        {
            int rowBytes = Width * 3;
            var raw = new byte[(rowBytes + 1) * Height];
            for (int y = 0; y < Height; y++)
            {
                int start = y * (rowBytes + 1);
                for (int x = 0; x < Width; x++)
                {
                    uint colour = ColourAt(x, y);
                    int at = start + 1 + (x * 3);
                    raw[at] = (byte)(colour >> 16);
                    raw[at + 1] = (byte)(colour >> 8);
                    raw[at + 2] = (byte)colour;
                }
            }

            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
            var header = new byte[13];
            WriteBigEndian(header, 0, (uint)Width);
            WriteBigEndian(header, 4, (uint)Height);
            header[8] = 8;    // bit depth
            header[9] = 2;    // truecolour (RGB)
            WriteChunk(png, "IHDR", header);
            WritePhysicalAndData(png, raw);
            return png.ToArray();
        }

        // The dot sizes and the picture data, then the end chunk: the part both PNG forms share.
        private void WritePhysicalAndData(MemoryStream png, byte[] raw)
        {
            // Dots per metre, rounded: an inch is 0.0254 m.
            var physical = new byte[9];
            WriteBigEndian(physical, 0, (uint)Math.Round(ColumnsPerInch / 0.0254));
            WriteBigEndian(physical, 4, (uint)Math.Round(RowsPerInch / 0.0254));
            physical[8] = 1;  // the unit is the metre
            WriteChunk(png, "pHYs", physical);

            WriteChunk(png, "IDAT", Zlib(raw));
            WriteChunk(png, "IEND", Array.Empty<byte>());
        }

        // The zlib wrapper PNG asks for around a deflate stream: two header bytes, the stream, and
        // the Adler-32 sum of the uncompressed bytes (RFC 1950). DeflateStream writes only the middle.
        private static byte[] Zlib(byte[] data)
        {
            using var output = new MemoryStream();
            output.WriteByte(0x78);
            output.WriteByte(0x9C);
            using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                deflate.Write(data, 0, data.Length);
            }

            uint a = 1, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                a = (a + data[i]) % 65521;
                b = (b + a) % 65521;
            }

            var sum = new byte[4];
            WriteBigEndian(sum, 0, (b << 16) | a);
            output.Write(sum, 0, 4);
            return output.ToArray();
        }

        private static void WriteChunk(Stream png, string type, byte[] data)
        {
            var length = new byte[4];
            WriteBigEndian(length, 0, (uint)data.Length);
            png.Write(length, 0, 4);

            var typeBytes = new byte[4];
            for (int i = 0; i < 4; i++) typeBytes[i] = (byte)type[i];
            png.Write(typeBytes, 0, 4);
            png.Write(data, 0, data.Length);

            uint crc = Crc32(typeBytes, 0xFFFFFFFFu);
            crc = Crc32(data, crc) ^ 0xFFFFFFFFu;
            var crcBytes = new byte[4];
            WriteBigEndian(crcBytes, 0, crc);
            png.Write(crcBytes, 0, 4);
        }

        private static uint Crc32(byte[] data, uint crc)
        {
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                }
            }

            return crc;
        }

        private static void WriteBigEndian(byte[] buffer, int at, uint value)
        {
            buffer[at] = (byte)(value >> 24);
            buffer[at + 1] = (byte)(value >> 16);
            buffer[at + 2] = (byte)(value >> 8);
            buffer[at + 3] = (byte)value;
        }
        // The printed dots of a colour picture: every pixel that is not fully transparent.
        private static bool[] PrintedDots(int width, int height, uint[] colours)
        {
            if (colours == null) throw new ArgumentNullException(nameof(colours));
            if (width <= 0 || height <= 0 || colours.Length != width * height)
            {
                throw new ArgumentException("one colour per column and row", nameof(colours));
            }

            var dots = new bool[colours.Length];
            for (int i = 0; i < colours.Length; i++)
            {
                dots[i] = (colours[i] >> 24) != 0;
            }

            return dots;
        }
    }
}
