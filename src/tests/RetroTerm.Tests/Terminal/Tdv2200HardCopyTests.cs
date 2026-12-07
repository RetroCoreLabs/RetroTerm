//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The TDV 2200's hard copy commands reach the terminal's printer: ESC ETB (board 2737) and
/// ESC " 14 ; y1 ; y2 h (2749), with the layout from ESC " p1 ; p2 n (03F8).
/// </summary>
public class Tdv2200HardCopyTests
{
    private const int LineLength = 5 + 720;

    private static (TDV2200Emulator Emulator, MemoryPrintSink Printer) Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var printer = new MemoryPrintSink();
        emulator.PrintSink = printer;
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });   // US ESC FF
        return (emulator, printer);
    }

    [Fact]
    public void EscEtbPrintsTheWholePictureAsOneJob()
    {
        var (emulator, printer) = Build();

        emulator.ProcessData(new byte[] { 0x1B, 0x17 });

        Assert.Single(printer.Pages);
        byte[] job = printer.Pages[0];
        Assert.Equal(3 + (42 * LineLength) + 2, job.Length);
        Assert.Equal(0x1B, job[0]);
        Assert.Equal(0x41, job[1]);
        Assert.Equal(0x08, job[2]);
    }

    [Fact]
    public void EscQuoteFourteenPrintsABand()
    {
        var (emulator, printer) = Build();

        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b\"14;15;0h"));

        Assert.Single(printer.Pages);
        Assert.Equal(3 + (2 * LineLength) + 2, printer.Pages[0].Length);
    }

    [Fact]
    public void EscQuoteNTurnsTheCopy()
    {
        // p1 = 1: turned. Rows 7..0 are 8 columns per line, 90 lines across the 720 dots.
        var (emulator, printer) = Build();

        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b\"1;0n\u001b\"14;7;0h"));

        Assert.Equal(3 + (90 * (5 + 8)) + 2, printer.Pages[0].Length);
    }

    [Fact]
    public void ADrawnDotIsInTheCopy()
    {
        // GS from Tektronix (0, 779) to (5, 779): dot row 335 from column 0, the first column of line one.
        var (emulator, printer) = Build();
        emulator.ProcessData(new byte[] { 0x1D, 0x38, 0x6B, 0x20, 0x40, 0x38, 0x6B, 0x20, 0x45, 0x1F });
        Assert.True(emulator.GraphicsModule!.Picture.IsLit(0, 335));

        emulator.ProcessData(new byte[] { 0x1B, 0x17 });

        Assert.Equal(0x80, printer.Pages[0][8]);
    }
}
