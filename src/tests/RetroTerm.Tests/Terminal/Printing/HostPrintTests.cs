//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Terminal.Printing;

/// <summary>
/// A VT or TDV host printing through the terminal's printer port, and each print reaching the
/// shared print path as one job (<see cref="HostPrintCollector"/>, <see cref="ScreenPrinter.PrintHostJob"/>).
/// </summary>
/// <remarks>
/// VT: ECMA-48 MC and DEC's private forms (see MediaCopyTests for the sources). TDV: TDV 2215
/// Functional Specifications sections 7.4 and 8.7, and ND-12054-1 section 5.35 pages 80 and 81
/// for the ND Display Terminal 1200.
/// </remarks>
public class HostPrintTests
{
    private static TerminalEmulatorBase Build(string type, out List<PrintJob> jobs)
    {
        var emulator = EmulatorFactory.CreateEmulator(type, 80, 24, 100);
        var printed = new List<PrintJob>();
        emulator.PrintSink = new HostPrintCollector(printed.Add);
        jobs = printed;
        return emulator;
    }

    private static void Feed(TerminalEmulatorBase emulator, string data)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(data));

    private static string RowText(TerminalEmulatorBase emulator, int row)
    {
        var text = new StringBuilder();
        for (int col = 0; col < emulator.Width; col++)
        {
            emulator.GetBuffer().TryGetCell(row, col, out var cell);
            text.Append(cell.Codepoint == 0 ? ' ' : (char)cell.Codepoint);
        }

        return text.ToString().TrimEnd();
    }

    // ─────────────────────────────────────────────────────────────
    // VT
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void VtPrinterControllerModeIsOneJobThatEndsAtCsi4i()
    {
        var emulator = Build("VT220", out var jobs);

        Feed(emulator, "\x1b[5iLINE ONE\r\nLINE TWO\r\n\fPAGE TWO");
        Assert.Empty(jobs);                      // still printing

        Feed(emulator, "\x1b[4iSCREEN");

        PrintJob job = Assert.Single(jobs);
        Assert.Equal(PrintJob.KindJob, job.Kind);
        Assert.Equal(2, job.PageCount);
        Assert.Equal(new[] { "LINE ONE", "LINE TWO" }, job.Page(0));
        Assert.Equal(new[] { "PAGE TWO" }, job.Page(1));
        Assert.Equal("SCREEN", RowText(emulator, 0));
    }

    [Fact]
    public void VtScreenPrintIsOneJobPerCommand()
    {
        var emulator = Build("VT220", out var jobs);
        Feed(emulator, "HELLO\r\nWORLD");

        Feed(emulator, "\x1b[i");
        Feed(emulator, "\x1b[0i");

        Assert.Equal(2, jobs.Count);
        Assert.Equal("HELLO", jobs[0].Page(0)[0]);
        Assert.Equal("WORLD", jobs[0].Page(0)[1]);
        Assert.Equal(24, jobs[1].Page(0).Count);
    }

    [Fact]
    public void VtCursorLinePrintWithoutAutoprintIsAJobOfItsOwn()
    {
        var emulator = Build("VT220", out var jobs);
        Feed(emulator, "FIRST\r\nSECOND");

        Feed(emulator, "\x1b[?1i");

        PrintJob job = Assert.Single(jobs);
        Assert.Equal(new[] { "SECOND" }, job.Page(0));
    }

    [Fact]
    public void VtAutoprintLinesAreOneJobThatEndsWhenAutoprintGoesOff()
    {
        var emulator = Build("VT220", out var jobs);

        Feed(emulator, "\x1b[?5iONE\r\nTWO\r\n");
        Assert.Empty(jobs);

        Feed(emulator, "\x1b[?4i");

        PrintJob job = Assert.Single(jobs);
        Assert.Equal(new[] { "ONE", "TWO" }, job.Page(0));
    }

    [Fact]
    public void AScreenPrintWithDecpffLeavesNoEmptyLastPage()
    {
        var emulator = Build("VT220", out var jobs);
        Feed(emulator, "TEXT\x1b[?18h");

        Feed(emulator, "\x1b[i");

        Assert.Equal(1, Assert.Single(jobs).PageCount);
    }

    // ─────────────────────────────────────────────────────────────
    // TDV
    // ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("TDV2215")]
    [InlineData("TDV2200")]
    [InlineData("TDV1200")]
    public void TdvRelayPrintingGoesToThePrinterNotTheScreen(string type)
    {
        // TDV 2215 section 7.4.2: "all data received from the line will be transferred directly to
        // the printer without affecting the screen contents. The only exception is MC(4)".
        var emulator = Build(type, out var jobs);

        Feed(emulator, "\x1b[5iRELAYED\r\n\x1b[4iSHOWN");

        PrintJob job = Assert.Single(jobs);
        Assert.Equal(new[] { "RELAYED" }, job.Page(0));
        Assert.Equal("SHOWN", RowText(emulator, 0));
        Assert.False(emulator.PrinterControllerMode);
    }

    [Fact]
    public void TdvRelayPassesADleThatWouldOtherwiseMoveTheCursor()
    {
        // DLE row col is a TDV cursor address. During relay it is print data like any other byte
        // and the cursor stays where it is.
        var emulator = Build("TDV2215", out var jobs);

        emulator.ProcessData(new byte[] { 0x1B, (byte)'[', (byte)'5', (byte)'i', 0x10, 0x85, 0x85, (byte)'A', 0x1B, (byte)'[', (byte)'4', (byte)'i' });

        Assert.Single(jobs);
        Assert.Equal(0, emulator.GetCursor().Row);
        Assert.Equal(0, emulator.GetCursor().Column);
    }

    [Fact]
    public void TdvHardCopyPrintsTheScreen()
    {
        // MC 0, the default: "Initiate a hard copy" (TDV 2215 section 8.7). Since 24 December 2026
        // the bytes follow the 2215 firmware (print_screen 3EF0): a CR first, then each row with CR
        // LF. The paper is a printer with no line feed after CR (Ronny, 24 December 2026), so the
        // first CR only returns the head and the screen's first row is the first line.
        var emulator = Build("TDV2215", out var jobs);
        Feed(emulator, "ON SCREEN");

        Feed(emulator, "\x1b[i");

        var page = Assert.Single(jobs).Page(0);
        Assert.Equal("ON SCREEN", page[0]);
    }

    [Fact]
    public void TdvIgnoresTheDecAutoprintForms()
    {
        // The TDV manuals have no CSI ? Ps i; "parameters other than 0, 5 and default will cause
        // the command to be ignored" (TDV 2215 section 8.7).
        var emulator = Build("TDV2215", out var jobs);

        Feed(emulator, "\x1b[?5iONE\r\n\x1b[?4i\x1b[?1i\x1b[2i");

        Assert.Empty(jobs);
        Assert.False(emulator.AutoPrintMode);
    }

    [Fact]
    public void Tdv1200LogModeSendsEachFinishedLineAndEndsWhenTurnedOff()
    {
        // ND-12054-1 section 5.35 page 81: CSI > 5 i "Turn LOG print-mode on", > 4 i off.
        var emulator = Build("TDV1200", out var jobs);

        Feed(emulator, "\x1b[>5iLOGGED\r\n");
        Assert.True(emulator.AutoPrintMode);

        Feed(emulator, "\x1b[>4i");

        Assert.False(emulator.AutoPrintMode);
        Assert.Equal(new[] { "LOGGED" }, Assert.Single(jobs).Page(0));
    }

    [Fact]
    public void Tdv2215HasNoLogModeSequence()
    {
        // The > forms are the 1200's own; the 2215 manual sets LOG through its PM switch only.
        var emulator = Build("TDV2215", out _);

        Feed(emulator, "\x1b[>5i");

        Assert.False(emulator.AutoPrintMode);
    }

    // ─────────────────────────────────────────────────────────────
    // The collector
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void TheCollectorLeavesOutPrinterEscapesAndControlsAndExpandsTabs()
    {
        var jobs = new List<PrintJob>();
        var collector = new HostPrintCollector(jobs.Add);

        collector.Write(Encoding.ASCII.GetBytes("\x1b[1mBOLD\x1b[0m\tX\x07\rLONE CR\nLF  \n"));
        collector.EndJob();

        // No line feed after CR (Ronny, 24 December 2026): the lone CR returns the head, so
        // "LONE CR" is struck over "BOLD    X" and the X past its end stays.
        Assert.Equal(new[] { "LONE CR X", "LF" }, Assert.Single(jobs).Page(0));
    }

    [Fact]
    public void ACrOnlyReturnsTheHeadAndTheLineEndsAtLf()
    {
        var jobs = new List<PrintJob>();
        var collector = new HostPrintCollector(jobs.Add);

        collector.Write(Encoding.ASCII.GetBytes("\rROW ONE\r\nABCDEF\rxy\r\n\r\r\nLAST\n"));
        collector.EndJob();

        Assert.Equal(new[] { "ROW ONE", "xyCDEF", "", "LAST" }, Assert.Single(jobs).Page(0));
    }

    [Fact]
    public void EndingAJobWithNothingPrintedMakesNoJob()
    {
        var jobs = new List<PrintJob>();
        var collector = new HostPrintCollector(jobs.Add);

        collector.EndJob();
        collector.PrintCommandFinished();

        Assert.Empty(jobs);
    }

    // ─────────────────────────────────────────────────────────────
    // The session wiring
    // ─────────────────────────────────────────────────────────────

    private sealed class CapturingOutput : IPrintJobOutput
    {
        public List<PrintJob> Jobs { get; } = new List<PrintJob>();

        public string Description => "test";

        public string Write(PrintJob job, int number, DateTime localTime)
        {
            Jobs.Add(job);
            return "written";
        }
    }

    [Fact]
    public async Task ASessionSendsAHostPrintToItsPdfOutputAsAPrintAPersonSees()
    {
        var output = new CapturingOutput();
        string? askedWord = null;
        bool? askedByPerson = null;
        var session = new TerminalSession(EmulatorFactory.CreateEmulator("VT220", 80, 24, 100), "Test");
        session.PrintOutputs = (word, byPerson) =>
        {
            askedWord = word;
            askedByPerson = byPerson;
            return output;
        };
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        connection.SimulateReceive(Encoding.ASCII.GetBytes("\x1b[5iFROM THE HOST\x1b[4i"));
        await session.FlushAsync();

        Assert.Equal(new[] { "FROM THE HOST" }, Assert.Single(output.Jobs).Page(0));
        Assert.Equal("pdf", askedWord);
        Assert.True(askedByPerson);
    }

    [Fact]
    public async Task ASessionWithNowhereToPrintSaysSo()
    {
        var session = new TerminalSession(EmulatorFactory.CreateEmulator("TDV2215", 80, 24, 100), "Test");
        var errors = new List<Exception>();
        session.ErrorOccurred += errors.Add;
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        connection.SimulateReceive(Encoding.ASCII.GetBytes("\x1b[5iLOST?\x1b[4i"));
        await session.FlushAsync();

        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
    }

    [Fact]
    public void ASessionKeepsAPrinterSomeoneAlreadyAttached()
    {
        var emulator = EmulatorFactory.CreateEmulator("VT220", 80, 24, 100);
        var sink = new MemoryPrintSink();
        emulator.PrintSink = sink;

        var session = new TerminalSession(emulator, "Test");

        Assert.Same(sink, session.Emulator.PrintSink);
    }
}
