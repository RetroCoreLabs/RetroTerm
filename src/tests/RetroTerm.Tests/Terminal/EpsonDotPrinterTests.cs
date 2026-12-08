//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The 9-pin Epson printer model that draws the TDV 2200 graphics board's hard copy (EPSON ESC/P
/// Reference Manual: ESC K C-183, ESC A C-58; top dot worth 128, R-68).
/// </summary>
public class EpsonDotPrinterTests
{
    [Fact]
    public void EscKStrikesOneColumnPerByteWithTheTopDotInTheHighBit()
    {
        var printer = new EpsonDotPrinter();
        printer.Write(new byte[] { 0x1B, (byte)'K', 2, 0, 0x80, 0x01 });

        DotPicture? sheet = printer.TakeSheet();

        Assert.NotNull(sheet);
        Assert.Equal(2, sheet!.Width);
        Assert.Equal(8, sheet.Height);
        Assert.True(sheet.IsPrinted(0, 0));
        Assert.False(sheet.IsPrinted(0, 7));
        Assert.True(sheet.IsPrinted(1, 7));
        Assert.False(sheet.IsPrinted(1, 0));
        Assert.Equal(60, sheet.ColumnsPerInch);
        Assert.Equal(72, sheet.RowsPerInch);
    }

    [Fact]
    public void WithEscAEightTheBandsMeetWithNoGap()
    {
        // ESC A 8 is 8/72 inch, one band of 8 pins: the second band's top dot is row 8.
        var printer = new EpsonDotPrinter();
        printer.Write(new byte[] { 0x1B, (byte)'A', 8, 0x1B, (byte)'K', 1, 0, 0x01, 0x0D, 0x0A, 0x1B, (byte)'K', 1, 0, 0x80 });

        DotPicture sheet = printer.TakeSheet()!;

        Assert.True(sheet.IsPrinted(0, 7));
        Assert.True(sheet.IsPrinted(0, 8));
        Assert.Equal(16, sheet.Height);
    }

    [Fact]
    public void TheDefaultLineSpacingIsASixthOfAnInch()
    {
        // 12/72 inch: the second band starts at row 12.
        var printer = new EpsonDotPrinter();
        printer.Write(new byte[] { 0x1B, (byte)'K', 1, 0, 0x00, 0x0A, 0x1B, (byte)'K', 1, 0, 0x80 });

        DotPicture sheet = printer.TakeSheet()!;

        Assert.True(sheet.IsPrinted(0, 12));
        Assert.False(sheet.IsPrinted(0, 8));
    }

    [Fact]
    public void TextAloneMakesNoPicture()
    {
        var printer = new EpsonDotPrinter();
        printer.Write(System.Text.Encoding.ASCII.GetBytes("HELLO\r\n"));

        Assert.Null(printer.TakeSheet());
    }

    [Fact]
    public void TheBoardsHardCopyBecomesAPictureAndNoText()
    {
        // A line along the board's top dot row (335), copied with ESC ETB (board 2737). The board
        // sends LF before every band (0F5C, LF ESC K), so the paper moves 8/72 inch before the first
        // band and the line is sheet row 8; the sheet is 8 + 42 x 8 = 344 rows.
        var emulator = new TDV2200Emulator(80, 25);
        var jobs = new List<PrintJob>();
        emulator.PrintSink = new HostPrintCollector(jobs.Add);
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });
        emulator.ProcessData(new byte[] { 0x1D, 0x38, 0x6B, 0x20, 0x40, 0x38, 0x6B, 0x20, 0x45, 0x1F });

        emulator.ProcessData(new byte[] { 0x1B, 0x17 });

        Assert.Single(jobs);
        PrintJob job = jobs[0];
        Assert.Equal(1, job.PageCount);
        Assert.Empty(job.Page(0));
        DotPicture? picture = job.Picture(0);
        Assert.NotNull(picture);
        Assert.Equal(720, picture!.Width);
        Assert.Equal(344, picture.Height);
        Assert.False(picture.IsPrinted(0, 7));
        Assert.True(picture.IsPrinted(0, 8));
        Assert.False(picture.IsPrinted(0, 9));
    }
}
