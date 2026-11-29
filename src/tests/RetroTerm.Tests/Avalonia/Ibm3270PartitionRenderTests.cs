//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Ibm3270;
using RetroTerm.Tests.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// What the real renderer draws for 3270 partitions and programmed symbols (RetroIO
    /// 0.1.0-alpha.4). The pictures are written to <c>images\rendered\ibm3270-partitions.png</c>
    /// and <c>images\rendered\ibm3270-programmed-symbol.png</c>.
    /// </summary>
    [Collection("Avalonia")]
    public class Ibm3270PartitionRenderTests
    {
        [AvaloniaFact]
        public void TwoPartitionsAreDrawnEachAtItsViewport()
        {
            // Partition 1 at screen row 0, partition 2 at screen row 10, each 5 rows (p. 5-11),
            // each written with its own text (p. 5-40). Ink on row 0 and row 10, none between.
            var emulator = new Ibm3270Emulator(2);
            emulator.ProcessData(CreatePartition(1, 0));
            emulator.ProcessData(CreatePartition(2, 10));
            emulator.ProcessData(Outbound(1, 0xC1, 0xC2, 0xC3));    // ABC
            emulator.ProcessData(Outbound(2, 0xC4, 0xC5, 0xC6));    // DEF
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-partitions");

            // Column 1 (B): column 0 holds the block cursor, which since the 3191 cell (9 x 16,
            // 29 November 2026) covers its cell exactly, so the cell has one colour and no ink.
            Assert.True(shot.CellHasInk(0, 1), shot.SavedPath);
            Assert.True(shot.CellHasInk(10, 0), shot.SavedPath);
            Assert.False(shot.CellHasInk(5, 0), shot.SavedPath);
        }

        [AvaloniaFact]
        public void AProgrammedSymbolIsDrawnFromItsDotsInThePlaneColours()
        {
            // The symbol of Ibm3270PartitionScreenTests: top 8 dot rows red (COLOR X'F2'), bottom
            // 8 green (X'F4'), the 9 x 16 slot scaled to the cell. SBA X'40D1' is address 17, so
            // the symbol is drawn at row 0, columns 17 to 19: three cells side by side, two bands
            // with no seam between the cells (every dot of the slot is lit).
            var emulator = new Ibm3270Emulator(2);
            emulator.ProcessData(Ibm3270PartitionScreenTests.LoadPs(0x42, 0xC1, 0xF2, top: true));
            emulator.ProcessData(Ibm3270PartitionScreenTests.LoadPs(0x42, 0xC1, 0xF4, top: false));
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0xD1,
                Order3270.SetAttribute, 0x43, 0x42, 0xC1, 0xC1, 0xC1,
            });
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-programmed-symbol");

            var red = new SKColor(0xFF, 0x00, 0x00);
            var green = new SKColor(0x32, 0xCD, 0x32);
            int topY = (int)(0.25 * shot.CellHeight);
            int bottomY = (int)(0.75 * shot.CellHeight);
            SKColor top = shot.PixelAt((int)(17.5 * shot.CellWidth), topY);
            SKColor bottom = shot.PixelAt((int)(17.5 * shot.CellWidth), bottomY);
            Assert.True(RenderedScreenshot.ApproximatelyEqual(top, red, 24), "top half " + top + " " + shot.SavedPath);
            Assert.True(RenderedScreenshot.ApproximatelyEqual(bottom, green, 24), "bottom half " + bottom + " " + shot.SavedPath);

            // Across all three cells every pixel of both bands is lit: no seam where cells meet.
            for (int x = (int)Math.Ceiling(17 * shot.CellWidth) + 1; x < (int)(20 * shot.CellWidth) - 1; x++)
            {
                Assert.True(RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, topY), red, 24), "seam in the red band at x " + x + " " + shot.SavedPath);
                Assert.True(RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, bottomY), green, 24), "seam in the green band at x " + x + " " + shot.SavedPath);
            }
        }

        // Create Partition (p. 5-11): 5 rows by 80 at screen row rv, RS 1.
        private static byte[] CreatePartition(byte pid, int rv) => new byte[]
        {
            Command3270.WriteStructuredField, 0x00, 0x18, 0x0C, pid, 0x00, 0x00,
            0x00, 5, 0x00, 80, 0x00, (byte)rv, 0x00, 0x00, 0x00, 5, 0x00, 80,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
        };

        // Outbound 3270DS (p. 5-40): Erase/Write, WCC X'02', then the text from address 0.
        private static byte[] Outbound(byte pid, params byte[] text)
        {
            var b = new List<byte> { Command3270.WriteStructuredField, 0x00, 0x00, 0x40, pid, Command3270.EraseWrite, 0x02 };
            b.AddRange(text);
            int length = b.Count - 1;
            b[1] = (byte)(length >> 8);
            b[2] = (byte)length;
            return b.ToArray();
        }
    }
}
