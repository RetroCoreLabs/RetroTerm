//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// Print screen, the one print path every terminal shares (VISTA-TN3270-ANALYSIS.md section 2.8;
/// every terminal type, Ronny, 30 November 2026): the printed page is the screen with a heading,
/// the PRINTSCREEN command on a 3270, a VT and a TDV and its refusals, the 3270 host's WCC Start
/// Print bit (GA23-0059-4 p. 3-3, local copy p. 8-3) printing once, and the print file names.
/// </summary>
public class PrintScreenTests
{
    private static readonly DateTime When = new DateTime(2026, 11, 30, 14, 5, 9, DateTimeKind.Local);

    [Fact]
    public async Task A3270PageIsTheHeadingThenTheScreenWithoutAllNullLines()
    {
        var emulator = new Ibm3270Emulator(2);

        // Erase/Write fills the buffer with nulls; row 1 and row 3 get text, every other row
        // stays all nulls and is left out of the copy (GA23-0059-4 p. 8-3).
        var data = new List<byte> { Command3270.EraseWrite, 0xC3, Order3270.SetBufferAddress, 0x40, 0x40 };
        Ebcdic(data, "HELLO 3270");
        data.Add(Order3270.SetBufferAddress);
        data.Add(0xC2);
        data.Add(0x60); // address 160: row 3, column 1
        Ebcdic(data, "SECOND LINE");
        emulator.ProcessData(data.ToArray());
        using var session = new TerminalSession(emulator, "TK5");
        var output = new RecordingOutput();
        session.PrintOutputs = (word, byPerson) => word == "pdf" ? output : null;

        string where = await session.RunOnSessionThreadAsync(() => ScreenPrinter.Print(session, "pdf", false, When));

        Assert.Equal("written 1", where);
        PrintJob job = Assert.Single(output.Jobs);
        Assert.Equal(PrintJob.KindScreen, job.Kind);
        Assert.Equal(1, job.PageCount);
        IReadOnlyList<string> page = job.Page(0);
        Assert.Equal(4, page.Count);
        Assert.Equal("TK5  2026-11-30 14:05:09", page[0]);
        Assert.Equal(string.Empty, page[1]);
        Assert.Equal("HELLO 3270", page[2]);
        Assert.Equal("SECOND LINE", page[3]);
    }

    [Fact]
    public void AHeadingWithNoTextIsTheDateAndTimeAlone()
    {
        Assert.Equal("2026-11-30 14:05:09", ScreenPrint.HeadingLine("  ", When));
    }

    [Fact]
    public async Task PrintScreenPrintsEveryTerminalTypeAndRefusesWhatItCannotDo()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);

        // A 3270.
        var ibm = new Ibm3270Emulator(2);
        var data = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Ebcdic(data, "COMMAND SCREEN");
        ibm.ProcessData(data.ToArray());
        using var session = new TerminalSession(ibm, "MVS");

        // No window has given the session a PDF writer: pdf is refused in plain words.
        var noWindow = await registry.ExecuteAsync("PRINTSCREEN", session, new CommandArgs(new Dictionary<string, string>()), CancellationToken.None);
        Assert.False(noWindow.Success);
        Assert.Contains("needs the RetroTerm window", noWindow.Error, StringComparison.Ordinal);

        // A script or MCP run passes byPerson false, so no window may follow it.
        var output = new RecordingOutput();
        bool? askedByPerson = null;
        session.PrintOutputs = (word, byPerson) =>
        {
            askedByPerson = byPerson;
            return word == "printer" ? output : null;
        };
        var printed = await registry.ExecuteAsync("PRINTSCREEN", session,
            new CommandArgs(new Dictionary<string, string> { ["output"] = "printer" }), CancellationToken.None);
        Assert.True(printed.Success, printed.Error);
        Assert.Equal("screen printed to written 1", printed.Output);
        Assert.False(askedByPerson);
        Assert.StartsWith("MVS  ", output.Jobs[0].Page(0)[0], StringComparison.Ordinal);
        Assert.Equal("COMMAND SCREEN", output.Jobs[0].Page(0)[2]);

        // The menu's call passes byPerson true.
        var fromMenu = await PrintScreenCommand.PrintAsync(session, "printer", true);
        Assert.True(fromMenu.Success, fromMenu.Error);
        Assert.True(askedByPerson);

        // A word that is not an output is refused by name, by the dispatch check and by the
        // method the menu calls; nothing is printed.
        var refused = await registry.ExecuteAsync("PRINTSCREEN", session,
            new CommandArgs(new Dictionary<string, string> { ["output"] = "fax" }), CancellationToken.None);
        Assert.False(refused.Success);
        Assert.Contains("fax", refused.Error, StringComparison.Ordinal);
        var direct = await PrintScreenCommand.PrintAsync(session, "fax");
        Assert.False(direct.Success);
        Assert.Contains("'fax'", direct.Error, StringComparison.Ordinal);
        Assert.Equal(2, output.Jobs.Count);

        // A VT prints its screen text through the same path.
        var vt = new VT100Emulator(80, 24);
        vt.ProcessData(Encoding.ASCII.GetBytes("VT SCREEN\r\nLINE TWO"));
        using var vtSession = new TerminalSession(vt, "unix");
        var vtOutput = new RecordingOutput();
        vtSession.PrintOutputs = (word, byPerson) => vtOutput;
        var vtPrinted = await PrintScreenCommand.PrintAsync(vtSession, "pdf");
        Assert.True(vtPrinted.Success, vtPrinted.Error);
        IReadOnlyList<string> vtPage = Assert.Single(vtOutput.Jobs).Page(0);
        Assert.Equal("VT SCREEN", vtPage[2]);
        Assert.Equal("LINE TWO", vtPage[3]);
        Assert.Equal(2 + 24, vtPage.Count);

        // And a TDV.
        var tdv = new TDV2200Emulator(80, 24);
        tdv.ProcessData(Encoding.ASCII.GetBytes("SINTRAN III"));
        using var tdvSession = new TerminalSession(tdv, "ND-100");
        var tdvOutput = new RecordingOutput();
        tdvSession.PrintOutputs = (word, byPerson) => tdvOutput;
        var tdvPrinted = await PrintScreenCommand.PrintAsync(tdvSession, "pdf");
        Assert.True(tdvPrinted.Success, tdvPrinted.Error);
        Assert.Equal("SINTRAN III", Assert.Single(tdvOutput.Jobs).Page(0)[2]);
        Assert.StartsWith("ND-100  ", tdvOutput.Jobs[0].Page(0)[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheHostsStartPrintBitPrintsTheUpdatedScreenOnceToAPdf()
    {
        var emulator = new Ibm3270Emulator(2);
        using var session = new TerminalSession(emulator, "local copy test");
        var output = new RecordingOutput();
        var asked = new List<string>();
        session.PrintOutputs = (word, byPerson) =>
        {
            asked.Add(word + (byPerson ? " by a person" : " by a script"));
            return word == "pdf" ? output : null;
        };
        var errors = new List<string>();
        emulator.ProtocolError += errors.Add;

        // No Start Print: nothing is printed.
        var plain = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Ebcdic(plain, "BEFORE");
        await session.RunOnSessionThreadAsync(() => emulator.ProcessData(plain.ToArray()));
        Assert.Empty(output.Jobs);

        // A Write with WCC X'48' (Start Print, bit 4): one print, of the screen after the write
        // ("the screen will be updated prior to print execution", p. 8-3), to a PDF, as a print
        // a person sees (the after-print setting may ask).
        var write = new List<byte> { Command3270.Write, 0x48, Order3270.SetBufferAddress, 0x40, 0x40 };
        Ebcdic(write, "AFTER!");
        await session.RunOnSessionThreadAsync(() => emulator.ProcessData(write.ToArray()));
        PrintJob job = Assert.Single(output.Jobs);
        Assert.StartsWith("local copy test  ", job.Page(0)[0], StringComparison.Ordinal);
        Assert.Equal("AFTER!", job.Page(0)[2]);
        Assert.Equal(new[] { "pdf by a person" }, asked);

        // The same bit in an Outbound 3270DS structured field (L L X'40' PID, command, WCC;
        // p. 5-46) on an unpartitioned screen: one more print.
        var wsf = new List<byte> { Command3270.WriteStructuredField, 0x00, 0x00, 0x40, 0x00, Command3270.Write, 0x48 };
        Ebcdic(wsf, "WSF");
        wsf[2] = (byte)(wsf.Count - 1);
        await session.RunOnSessionThreadAsync(() => emulator.ProcessData(wsf.ToArray()));
        Assert.Equal(2, output.Jobs.Count);
        Assert.Equal("WSF", output.Jobs[1].Page(0)[2].Substring(0, 3));
        Assert.Empty(errors);
    }

    [Fact]
    public void AStartPrintWithNoSessionIsSaidNotDropped()
    {
        var emulator = new Ibm3270Emulator(2);
        var errors = new List<string>();
        emulator.ProtocolError += errors.Add;
        emulator.ProcessData(new byte[] { Command3270.EraseWrite, 0x48 });
        Assert.Contains("not in a session that can print", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void StartPrintIsFoundOnlyWhereTheManualPutsIt()
    {
        Assert.True(Ibm3270Emulator.AsksForLocalCopy(new byte[] { Command3270.EraseWriteAlternate, 0x08 }));
        Assert.False(Ibm3270Emulator.AsksForLocalCopy(new byte[] { Command3270.EraseWrite, 0xC3 }));

        // Erase All Unprotected has no WCC: its next byte is not one.
        Assert.False(Ibm3270Emulator.AsksForLocalCopy(new byte[] { Command3270.EraseAllUnprotected, 0x08 }));

        // A structured field that is not Outbound 3270DS, then one that is without the bit.
        Assert.False(Ibm3270Emulator.AsksForLocalCopy(new byte[] { Command3270.WriteStructuredField, 0x00, 0x05, 0x01, 0xFF, 0x08, 0x00, 0x06, 0x40, 0x00, Command3270.Write, 0xC3 }));
    }

    [Fact]
    public void PrintFileNamesSayTheHostTheTimeAndTheKind()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintNames." + Guid.NewGuid().ToString("N"));
        try
        {
            var at = new DateTime(2026, 11, 30, 17, 12, 44);
            string screen = PrintJobFiles.NewPath(folder, "TK5", at, PrintJob.KindScreen, ".pdf", false);
            Assert.Equal("TK5-2026-11-30-1712-screen.pdf", Path.GetFileName(screen));

            // A name already taken in the same minute gets _2, never overwrites, and sorts after the first.
            File.WriteAllText(screen, "x");
            Assert.Equal("TK5-2026-11-30-1712-screen_2.pdf", Path.GetFileName(PrintJobFiles.NewPath(folder, "TK5", at, PrintJob.KindScreen, ".pdf", false)));

            // A cut-short job keeps its mark; an awkward host name is made safe.
            Assert.Equal("my-host.example_1-2026-11-30-1712-job-incomplete.txt",
                Path.GetFileName(PrintJobFiles.NewPath(folder, " my host.example_1 :23 ", at, PrintJob.KindJob, ".txt", true)).Replace("-23-", "-", StringComparison.Ordinal));
            Assert.Equal("TK5-local", PrintJobFiles.SafeSource("TK5 (local)"));
            Assert.Equal("print", PrintJobFiles.SafeSource("  "));
            Assert.Equal("print", PrintJobFiles.SafeSource("()"));

            // The Printed Files window reads the host back from the name.
            Assert.Equal("TK5", PrintJobFiles.SourceOf(screen));
            Assert.Equal("TK5-local", PrintJobFiles.SourceOf("TK5-local-2026-11-30-1712-job-incomplete.pdf"));
            Assert.Equal(string.Empty, PrintJobFiles.SourceOf("print-20261123-164001-001.pdf"));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    private static void Ebcdic(List<byte> data, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            Assert.True(CodePage.Cp037.TryFromUnicode(text[i], out byte b));
            data.Add(b);
        }
    }

    // Keeps every job it is given and writes nothing to disc.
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
