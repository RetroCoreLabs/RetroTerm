//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;

using Xunit;

namespace RetroTerm.Tests.Terminal.Printing;

/// <summary>
/// BUGS.md B78: Print Screen on a TDV 2200 must carry the TD720 board's picture. Until
/// 22 December 2026 a NOTIS-BG chart printed as a page with only the heading on it.
/// </summary>
public class ScreenPrintPictureTests
{
    private static readonly DateTime When = new DateTime(2026, 12, 22, 0, 50, 23, DateTimeKind.Local);

    // GS from Tektronix (0, 779) to (5, 779): board dots (0..5, 335), the top row of the picture
    // (the same line Tdv2200HardCopyTests.ADrawnDotIsInTheCopy draws).
    private static readonly byte[] TopLine = { 0x1D, 0x38, 0x6B, 0x20, 0x40, 0x38, 0x6B, 0x20, 0x45, 0x1F };

    private static TDV2200Emulator Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });   // US ESC FF: an empty picture
        return emulator;
    }

    [Fact]
    public async Task APrintedTdv2200ScreenCarriesTheDrawnPicture()
    {
        TDV2200Emulator emulator = Build();
        emulator.ProcessData(TopLine);
        Assert.True(emulator.GraphicsModule!.Picture.IsLit(0, 335));

        using var session = new TerminalSession(emulator, "ND-100");
        var output = new RecordingOutput();
        session.PrintOutputs = (word, byPerson) => output;

        string where = await session.RunOnSessionThreadAsync(() => ScreenPrinter.Print(session, "pdf", false, When));

        Assert.Equal("written 1", where);
        PrintJob job = Assert.Single(output.Jobs);
        Assert.True(job.HasPictures);
        DotPicture picture = Assert.IsType<DotPicture>(job.Picture(0));
        Assert.Equal(720, picture.Width);
        Assert.Equal(336, picture.Height);

        // Board y 335 is the top row of the printed picture, and every printed dot is the board's.
        Assert.True(picture.IsPrinted(0, 0));
        Assert.False(picture.IsPrinted(0, 335));
        int printed = 0;
        for (int row = 0; row < 336; row++)
        {
            for (int x = 0; x < 720; x++)
            {
                bool lit = emulator.GraphicsModule.Picture.IsLit(x, 335 - row);
                Assert.Equal(lit, picture.IsPrinted(x, row));
                if (lit) printed++;
            }
        }

        Assert.True(printed > 0);
        Assert.Equal(picture.ColumnsPerInch, picture.RowsPerInch);
    }

    [Fact]
    public async Task AnEmptyPictureIsNotPrinted()
    {
        using var session = new TerminalSession(Build(), "ND-100");
        var output = new RecordingOutput();
        session.PrintOutputs = (word, byPerson) => output;

        await session.RunOnSessionThreadAsync(() => ScreenPrinter.Print(session, "pdf", false, When));

        Assert.False(Assert.Single(output.Jobs).HasPictures);
    }

    private sealed class RecordingOutput : IPrintJobOutput
    {
        public List<PrintJob> Jobs { get; } = new List<PrintJob>();

        public string Description => "a list in the test";

        public string Write(PrintJob job, int number, DateTime localTime)
        {
            Jobs.Add(job);
            return "written " + Jobs.Count;
        }
    }
}
