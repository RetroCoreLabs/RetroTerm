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
        /// The picture as a PNG file: black dots on white paper, one pixel per dot, with the dot
        /// sizes written in the file so a viewer that reads them shows it in the right shape.
        /// </summary>
        /// <returns>
        /// The PNG file's bytes.
        /// </returns>
        public byte[] ToPng()
        {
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

            // Dots per metre, rounded: an inch is 0.0254 m.
            var physical = new byte[9];
            WriteBigEndian(physical, 0, (uint)Math.Round(ColumnsPerInch / 0.0254));
            WriteBigEndian(physical, 4, (uint)Math.Round(RowsPerInch / 0.0254));
            physical[8] = 1;  // the unit is the metre
            WriteChunk(png, "pHYs", physical);

            WriteChunk(png, "IDAT", Zlib(raw));
            WriteChunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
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
    }
}
