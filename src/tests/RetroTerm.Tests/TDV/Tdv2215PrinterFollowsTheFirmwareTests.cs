//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2215's print screen, Printer Mode (69), Printer Form-feed (72) and LOG, as its firmware
/// (PLAN.md Q1e).
/// </summary>
/// <remarks>
/// Read 24 December 2026 in the 2215 ROMs (U31/U32 listing, docs\spec\TDV1200\ROM\ghidra-command-lists.md
/// "TDV 2215"):
/// print_screen 3EF0 sends FF first if bit 0 of 5F2F, CR, rows 1-25 by the row loop 3F1C, FF last if
/// bit 1. The row loop: attribute 0Fh is a blank; codes below 21h and from 80h up are blanks (ESC N
/// and ESC O write every other-set character with bit 7 set, 2DC0 and 2DD2); every other code goes out
/// as it is; blanks are held back and sent as spaces only before the next printed byte (3F86); a
/// double-width cell (0Eh) prints its character and then a blank (3F49-3F65, the manual's "at double
/// spacing"); CR LF after the row. LOG (5F28 = 2): 36D1 prints the cursor row with that loop, no CR
/// first. LF (2AA1) calls it; CR with CRLF goes to LF (2ADC -> 2AA1); FF (2AC9) calls it and then
/// sends FF to the printer (2ACC-2AD3; the manual 7.4.3 says FF is never sent, the code sends it);
/// the end-of-line wrap (3647) calls it when End of Line Wrap is on, except on row 25 in Page mode
/// (3666). CSI i is ignored in LOG (358E). The set-up table 3E9A takes 69 (three choices) and 72
/// (four); CSI h steps up and stops at the last, CSI l sets 0 (34A5, 3512).
/// </remarks>
public class Tdv2215PrinterFollowsTheFirmwareTests
{
    private const int Rows = 25;
    private const int Columns = 80;

    private sealed class ByteStreamSink : IPrintSink
    {
        public readonly List<byte> Bytes = new();

        public void Write(ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++) Bytes.Add(data[i]);
        }

        public void FormFeed() => Bytes.Add(0x0C);

        public void EndJob()
        {
        }

        public string Text()
        {
            var sb = new StringBuilder(Bytes.Count);
            for (int i = 0; i < Bytes.Count; i++) sb.Append((char)Bytes[i]);
            return sb.ToString();
        }
    }

    // Extended Control on (CSI 66 h), so the host CSI sequences are obeyed.
    private static (TDV2215Emulator Emulator, ByteStreamSink Sink) Make()
    {
        var emulator = new TDV2215Emulator(Columns, Rows, 100);
        var sink = new ByteStreamSink();
        emulator.PrintSink = sink;
        Host(emulator, "\u001b[66h");
        return (emulator, sink);
    }

    private static void Host(TDV2215Emulator emulator, string text)
    {
        var bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++) bytes[i] = (byte)text[i];
        emulator.ProcessData(bytes);
    }

    private static string EmptyRows(int count)
    {
        var sb = new StringBuilder(count * 2);
        for (int i = 0; i < count; i++) sb.Append("\r\n");
        return sb.ToString();
    }

    [Fact]
    public void PrintScreenSendsCrThenEveryRowWithBlanksHeldBack()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[1;1HAB\u001b[1;5HC");

        Host(emulator, "\u001b[0i");

        Assert.Equal("\rAB  C\r\n" + EmptyRows(Rows - 1), sink.Text());
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, false, true)]
    [InlineData(3, true, true)]
    [InlineData(4, true, true)]
    public void PrinterFormFeedStepsNoneBeforeAfterBoth(int sets, bool before, bool after)
    {
        var (emulator, sink) = Make();
        for (int i = 0; i < sets; i++) Host(emulator, "\u001b[72h");

        Host(emulator, "\u001b[0i");

        string body = "\r" + EmptyRows(Rows);
        Assert.Equal((before ? "\f" : "") + body + (after ? "\f" : ""), sink.Text());
    }

    [Fact]
    public void AHiddenCellAndACharacterFromAnotherSetPrintAsBlanks()
    {
        var (emulator, sink) = Make();
        // GRM to SGR (two SETs: Attr., Underline, SGR), then a hidden X at column 1 and Y at 2.
        Host(emulator, "\u001b[62h\u001b[62h");
        Host(emulator, "\u001b[1;2HY\u001b[1;1H\u001b[8mX\u001b[0m");
        // ESC N A: A from G2, then B from G0.
        Host(emulator, "\u001b[2;1H\u001bNAB");

        Host(emulator, "\u001b[0i");

        Assert.Equal("\r Y\r\n B\r\n" + EmptyRows(Rows - 2), sink.Text());
    }

    [Fact]
    public void ADoubleWidthRowPrintsEachCharacterThenABlank()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[62h\u001b[62h");
        Host(emulator, "\u001b[1;1HAB\u001b#6");

        Host(emulator, "\u001b[0i");

        Assert.Equal("\rA B\r\n" + EmptyRows(Rows - 1), sink.Text());
    }

    [Fact]
    public void LogPrintsTheRowBeforeLfAndCrWithCrlf()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[69h\u001b[69h");
        Assert.Equal(2, emulator.PrinterModeSwitch);

        Host(emulator, "\u001b[1;1HAB\n");
        Assert.Equal("AB\r\n", sink.Text());

        sink.Bytes.Clear();
        Host(emulator, "\r");
        Assert.Equal("", sink.Text());

        Host(emulator, "\u001b[32h\u001b[5;1HEF\r");
        Assert.Equal("EF\r\n", sink.Text());
    }

    [Fact]
    public void LogPrintsTheRowOnFfAndThenSendsAFormFeed()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[69h\u001b[69h\u001b[3;1HCD\f");

        Assert.Equal("CD\r\n\f", sink.Text());
    }

    [Fact]
    public void LogPrintsTheRowWhenTheEndOfLineWrapMovesOn()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[69h\u001b[69h\u001b[36h\u001b[1;1H");
        Host(emulator, new string('W', Columns) + "Z");

        Assert.Equal(new string('W', Columns) + "\r\n", sink.Text());
        Assert.Equal(1, emulator.Cursor.Row);
    }

    [Fact]
    public void EveryMediaCopyIsIgnoredInLog()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[69h\u001b[69h\u001b[1;1HAB\u001b[0i\u001b[5iXY\u001b[4i");

        Assert.Equal("", sink.Text());
        Assert.Equal((uint)'X', emulator.Buffer[0, 2].Codepoint);
    }

    [Fact]
    public void ModeSixtyNineDrivesThePrinterModeTheConnectionAlsoSets()
    {
        var (emulator, _) = Make();
        Assert.Equal(Tdv2215PrinterMode.LocalRemote, emulator.PrinterMode);

        Host(emulator, "\u001b[69h");
        Assert.Equal(Tdv2215PrinterMode.Remote, emulator.PrinterMode);
        Host(emulator, "\u001b[69h\u001b[69h");
        Assert.Equal(Tdv2215PrinterMode.Log, emulator.PrinterMode);
        Host(emulator, "\u001b[69l");
        Assert.Equal(Tdv2215PrinterMode.LocalRemote, emulator.PrinterMode);
    }

    [Fact]
    public void TheConnectionsPrinterModeIsWhatAResetComesBackTo()
    {
        var emulator = new TDV2215Emulator(Columns, Rows, 100);
        emulator.PrinterMode = Tdv2215PrinterMode.Log;
        Assert.Equal(2, emulator.PrinterModeSwitch);

        Host(emulator, "\u001b[66h\u001b[69l");
        Assert.Equal(Tdv2215PrinterMode.LocalRemote, emulator.PrinterMode);

        emulator.ResetToInitialState();
        Assert.Equal(Tdv2215PrinterMode.Log, emulator.PrinterMode);
    }
}
