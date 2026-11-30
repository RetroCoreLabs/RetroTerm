//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// Print screen for a 3270 display (VISTA-TN3270-ANALYSIS.md section 2.8): the printed page is
/// the screen with a heading, the PRINTSCREEN command and its refusals, and the host's WCC Start
/// Print bit (GA23-0059-4 p. 3-3, local copy p. 8-3) printing the screen once.
/// </summary>
public class PrintScreenTests
{
    private static readonly DateTime When = new DateTime(2026, 11, 30, 14, 5, 9, DateTimeKind.Local);

    [Fact]
    public void ThePrintedPageIsTheHeadingThenTheScreenWithoutAllNullLines()
    {
        var emulator = new Ibm3270Emulator(2);
        var output = new RecordingOutput();
        emulator.ScreenPrintOutputs = word => word == "pdf" ? output : null;

        // Erase/Write fills the buffer with nulls; row 1 and row 3 get text, every other row
        // stays all nulls and is left out of the copy (GA23-0059-4 p. 8-3).
        var data = new List<byte> { Command3270.EraseWrite, 0xC3, Order3270.SetBufferAddress, 0x40, 0x40 };
        Ebcdic(data, "HELLO 3270");
        data.Add(Order3270.SetBufferAddress);
        data.Add(0xC2);
        data.Add(0x60); // address 160: row 3, column 1
        Ebcdic(data, "SECOND LINE");
        emulator.ProcessData(data.ToArray());

        string where = emulator.PrintScreen("pdf", "TK5 - localhost", When);

        Assert.Equal("written 1", where);
        PrintJob job = Assert.Single(output.Jobs);
        Assert.Equal(1, job.PageCount);
        IReadOnlyList<string> page = job.Page(0);
        Assert.Equal(4, page.Count);
        Assert.Equal("TK5 - localhost  2026-11-30 14:05:09", page[0]);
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
    public async Task PrintScreenPrintsTheTabAndRefusesWhatItCannotDo()
    {
        var emulator = new Ibm3270Emulator(2);
        var data = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Ebcdic(data, "COMMAND SCREEN");
        emulator.ProcessData(data.ToArray());
        using var session = new TerminalSession(emulator, "MVS");
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);

        // No window has given the display a PDF writer: pdf is refused in plain words, text works.
        var noWindow = await registry.ExecuteAsync("PRINTSCREEN", session, new CommandArgs(new Dictionary<string, string>()), CancellationToken.None);
        Assert.False(noWindow.Success);
        Assert.Contains("needs the RetroTerm window", noWindow.Error, StringComparison.Ordinal);

        var output = new RecordingOutput();
        emulator.ScreenPrintOutputs = word => word == "printer" ? output : null;
        var printed = await registry.ExecuteAsync("PRINTSCREEN", session,
            new CommandArgs(new Dictionary<string, string> { ["output"] = "printer" }), CancellationToken.None);
        Assert.True(printed.Success, printed.Error);
        Assert.Equal("screen printed to written 1", printed.Output);
        PrintJob job = Assert.Single(output.Jobs);
        Assert.StartsWith("MVS  ", job.Page(0)[0], StringComparison.Ordinal);
        Assert.Equal("COMMAND SCREEN", job.Page(0)[2]);

        // A word that is not an output is refused by name, by the dispatch check and by the
        // method the menu calls; nothing is printed.
        var refused = await registry.ExecuteAsync("PRINTSCREEN", session,
            new CommandArgs(new Dictionary<string, string> { ["output"] = "fax" }), CancellationToken.None);
        Assert.False(refused.Success);
        Assert.Contains("fax", refused.Error, StringComparison.Ordinal);
        var direct = await PrintScreenCommand.PrintAsync(session, "fax");
        Assert.False(direct.Success);
        Assert.Contains("'fax'", direct.Error, StringComparison.Ordinal);
        Assert.Single(output.Jobs);

        // A terminal that is not a 3270 display says so.
        using var vt = new TerminalSession(new VT100Emulator(80, 24), "VT");
        var notA3270 = await PrintScreenCommand.PrintAsync(vt, "pdf");
        Assert.False(notA3270.Success);
        Assert.Contains("cannot print its screen", notA3270.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHostsStartPrintBitPrintsTheUpdatedScreenOnce()
    {
        var emulator = new Ibm3270Emulator(2);
        var output = new RecordingOutput();
        emulator.ScreenPrintOutputs = word => word == "pdf" ? output : null;
        emulator.ScreenPrintHeading = () => "local copy test";
        var errors = new List<string>();
        emulator.ProtocolError += errors.Add;

        // No Start Print: nothing is printed.
        var plain = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Ebcdic(plain, "BEFORE");
        emulator.ProcessData(plain.ToArray());
        Assert.Empty(output.Jobs);

        // A Write with WCC X'48' (Start Print, bit 4): one print, of the screen after the write
        // ("the screen will be updated prior to print execution", p. 8-3).
        var write = new List<byte> { Command3270.Write, 0x48, Order3270.SetBufferAddress, 0x40, 0x40 };
        Ebcdic(write, "AFTER!");
        emulator.ProcessData(write.ToArray());
        PrintJob job = Assert.Single(output.Jobs);
        Assert.StartsWith("local copy test  ", job.Page(0)[0], StringComparison.Ordinal);
        Assert.Equal("AFTER!", job.Page(0)[2]);

        // The same bit in an Outbound 3270DS structured field (L L X'40' PID, command, WCC;
        // p. 5-46) on an unpartitioned screen: one more print.
        var wsf = new List<byte> { Command3270.WriteStructuredField, 0x00, 0x00, 0x40, 0x00, Command3270.Write, 0x48 };
        Ebcdic(wsf, "WSF");
        wsf[2] = (byte)(wsf.Count - 1);
        emulator.ProcessData(wsf.ToArray());
        Assert.Equal(2, output.Jobs.Count);
        Assert.Equal("WSF", output.Jobs[1].Page(0)[2].Substring(0, 3));
        Assert.Empty(errors);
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
