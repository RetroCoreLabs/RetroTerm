//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// 3270 field outlining, the field attribute type X'C2' (GA23-0059-4 p. 4-19, 4-20): which
    /// cell edges carry a line, and that the real renderer draws them.
    /// </summary>
    /// <remarks>
    /// The rules being checked, from the manual: the left line is drawn in the field attribute
    /// position, the right line in the next field attribute position, the horizontal lines run from
    /// the left line to the right line, the underline lies between this row and the next, the
    /// overline between the previous row and this one, and a field's underline and the overline
    /// of a field on the next row are the same line (p. 6-49: the overline is drawn where the
    /// row above draws its underline).
    /// </remarks>
    [Collection("Avalonia")]
    public class Ibm3270FieldOutliningTests
    {
        // Row 2, column 10 on a 24 x 80 screen, and the field after it at column 14: a field of
        // three characters, ABC, at columns 11 to 13.
        private const int Row = 2;
        private const int First = 10;
        private const int Next = 14;

        // EW, WCC, SBA row 2 column 10, SFE (basic attribute protected, outlining as given), ABC,
        // SFE at column 14 with no outlining.
        private static Ibm3270Emulator Screen(byte outlining)
        {
            var emulator = new Ibm3270Emulator();
            Span<byte> at = stackalloc byte[2];
            BufferAddress.Encode((Row * 80) + First, 1920, at);
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02,
                Order3270.SetBufferAddress, at[0], at[1],
                Order3270.StartFieldExtended, 2, 0xC0, 0x60, 0xC2, outlining,
                0xC1, 0xC2, 0xC3,
                Order3270.StartFieldExtended, 1, 0xC0, 0x60,
            });
            return emulator;
        }

        [Fact]
        public void ARectangleMarksTheEdgesTheManualNames()
        {
            Ibm3270Emulator emulator = Screen(FieldOutlining.Left | FieldOutlining.Right | FieldOutlining.Overline | FieldOutlining.Underline);
            var faults = new StringBuilder();
            for (int column = 0; column < 80; column++)
            {
                bool inField = column >= First && column < Next;

                // The row of the field: the left line on the attribute position, the right line on
                // the left edge of the next attribute position, the underline under every cell
                // from the one to the other.
                byte expected = 0;
                if (column == First || column == Next)
                {
                    expected |= TerminalCell.OutlineLeftEdge;
                }

                if (inField)
                {
                    expected |= TerminalCell.OutlineBottomEdge;
                }

                Check(faults, emulator, Row, column, expected);

                // The overline lies on the bottom edge of the row above.
                Check(faults, emulator, Row - 1, column, inField ? TerminalCell.OutlineBottomEdge : (byte)0);
                Check(faults, emulator, Row + 1, column, 0);
            }

            Assert.True(faults.Length == 0, faults.ToString());
        }

        [Fact]
        public void NoOutliningDrawsNoLines()
        {
            Ibm3270Emulator emulator = Screen(0);
            for (int row = 0; row < 24; row++)
            {
                for (int column = 0; column < 80; column++)
                {
                    Assert.Equal(0, emulator.Buffer.GetCell(row, column).OutlineEdges);
                }
            }
        }

        [Fact]
        public void TheRightLineAloneIsOnTheNextAttributePosition()
        {
            Ibm3270Emulator emulator = Screen(FieldOutlining.Right);
            Assert.Equal(0, emulator.Buffer.GetCell(Row, First).OutlineEdges);
            Assert.Equal(TerminalCell.OutlineLeftEdge, emulator.Buffer.GetCell(Row, Next).OutlineEdges);
        }

        [Fact]
        public void AnOverlineOnTheTopRowStaysOnItsOwnTopEdge()
        {
            var emulator = new Ibm3270Emulator();
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02,
                Order3270.SetBufferAddress, 0x40, 0x40,
                Order3270.StartFieldExtended, 2, 0xC0, 0x60, 0xC2, FieldOutlining.Overline,
                0xC1,
                Order3270.StartFieldExtended, 1, 0xC0, 0x60,
            });
            Assert.Equal(TerminalCell.OutlineTopEdge, emulator.Buffer.GetCell(0, 0).OutlineEdges);
            Assert.Equal(TerminalCell.OutlineTopEdge, emulator.Buffer.GetCell(0, 1).OutlineEdges);
            Assert.Equal(0, emulator.Buffer.GetCell(0, 2).OutlineEdges);
        }

        [AvaloniaFact]
        public void TheRendererDrawsTheRectangleOnTheCellEdges()
        {
            Ibm3270Emulator emulator = Screen(FieldOutlining.Left | FieldOutlining.Right | FieldOutlining.Overline | FieldOutlining.Underline);
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-field-outlining-rectangle");
            SKColor background = shot.PixelAt(0, (int)(12.5 * shot.CellHeight));

            int left = (int)Math.Round(First * shot.CellWidth);
            int right = (int)Math.Round(Next * shot.CellWidth);
            int top = (int)Math.Round(Row * shot.CellHeight) - 1;
            int bottom = (int)Math.Round((Row + 1) * shot.CellHeight) - 1;
            var faults = new StringBuilder();

            // The two horizontal lines, along their whole length.
            for (int x = left; x < right; x++)
            {
                if (RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, top), background, 24))
                {
                    faults.Append("overline dark at x ").Append(x).Append('\n');
                }

                if (RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, bottom), background, 24))
                {
                    faults.Append("underline dark at x ").Append(x).Append('\n');
                }
            }

            // The two vertical lines, from the overline to the underline, corners included: a
            // complete and solid rectangle (p. 4-19).
            for (int y = top; y <= bottom; y++)
            {
                if (RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(left, y), background, 24))
                {
                    faults.Append("left line dark at y ").Append(y).Append('\n');
                }

                if (RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(right, y), background, 24))
                {
                    faults.Append("right line dark at y ").Append(y).Append('\n');
                }
            }

            // Nothing outside the box: the row below the field and the cells to either side.
            int below = (int)Math.Round((Row + 1.5) * shot.CellHeight);
            for (int x = left; x < right; x++)
            {
                if (!RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(x, below), background, 24))
                {
                    faults.Append("lit below the field at x ").Append(x).Append('\n');
                }
            }

            Assert.True(faults.Length == 0, shot.SavedPath + "\n" + faults);
        }

        private static void Check(StringBuilder faults, Ibm3270Emulator emulator, int row, int column, byte expected)
        {
            byte actual = emulator.Buffer.GetCell(row, column).OutlineEdges;
            if (actual != expected)
            {
                faults.Append("row ").Append(row).Append(" column ").Append(column)
                    .Append(": ").Append(actual).Append(", expected ").Append(expected).Append('\n');
            }
        }
    }
}
