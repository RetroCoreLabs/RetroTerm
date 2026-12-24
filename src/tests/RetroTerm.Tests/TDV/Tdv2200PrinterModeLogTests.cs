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
/// TDV 2200 Printer Mode (5F28) and its LOG choice, as the 9 S firmware (PLAN.md T-B2b).
/// </summary>
/// <remarks>
/// Read in the ROM, 23 and 24 December 2026 (docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md):
/// U32 9587 prints the cursor's row, by print screen's row loop (9918 -> 994F: no CR first, CR LF
/// after), when 5F28 = 2 (LOG). The LF routine (U93 257F) calls it first; so do CR with the CRLF
/// set-up (25A8 -> 257F) and a bare FF (259A). The end-of-line wrap (U32 94E3) calls it when End of
/// Line Wrap is on, except on the bottom row in Page mode (9502 returns first). Media copy (3BAC)
/// ignores every CSI i in LOG. A fresh terminal is Local/Rem. (5F28 = 00, measured in RetroCore);
/// mode 69 steps it (RESET Local/Rem., each SET one on: Remote, Log), as table 91BA does.
/// </remarks>
public class Tdv2200PrinterModeLogTests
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

    private static (TDV2200Emulator Emulator, ByteStreamSink Sink) Make(int printerModeSets)
    {
        var emulator = new TDV2200Emulator(Columns, Rows);
        var sink = new ByteStreamSink();
        emulator.PrintSink = sink;
        for (int i = 0; i < printerModeSets; i++) Host(emulator, "\u001b[69h");
        return (emulator, sink);
    }

    private static void Host(TDV2200Emulator emulator, string text)
    {
        var bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++) bytes[i] = (byte)text[i];
        emulator.ProcessData(bytes);
    }

    [Fact]
    public void ALineFeedInLogPrintsTheCursorRowFirst_AndAFormFeedToo()
    {
        var (emulator, sink) = Make(2);
        Host(emulator, "\u001b[1;1HAB\n");
        Assert.Equal("AB\r\n", sink.Text());

        // LF keeps the column, so CD lands at column 3 of row 2.
        Host(emulator, "CD\f");
        Assert.Equal("AB\r\n" + "  CD\r\n", sink.Text());
    }

    [Fact]
    public void ACarriageReturnWithTheCrlfSetupPrintsTheRowInLog()
    {
        var (emulator, sink) = Make(2);
        Host(emulator, "\u001b[32h\u001b[1;1HEF\r");
        Assert.Equal("EF\r\n", sink.Text());
    }

    [Fact]
    public void APlainCarriageReturnPrintsNothing()
    {
        var (emulator, sink) = Make(2);
        Host(emulator, "\u001b[32l\u001b[1;1HEF\r");
        Assert.Equal("", sink.Text());
    }

    [Fact]
    public void TheEndOfLineWrapPrintsTheRowInLog()
    {
        var (emulator, sink) = Make(2);
        var line = new StringBuilder(Columns + 1);
        for (int i = 0; i < Columns; i++) line.Append((char)('A' + (i % 26)));
        Host(emulator, "\u001b[36h\u001b[1;1H" + line + "Z");

        Assert.Equal(line + "\r\n", sink.Text());
        Assert.Equal(1, emulator.Cursor.Row);
    }

    [Fact]
    public void EveryMediaCopyIsIgnoredInLog()
    {
        var (emulator, sink) = Make(2);
        Host(emulator, "\u001b[1;1HX\u001b[i\u001b[0i\u001b[5iY");

        Assert.Equal("", sink.Text());
        emulator.Buffer.TryGetCell(0, 0, out var first);
        emulator.Buffer.TryGetCell(0, 1, out var second);
        Assert.Equal((uint)'X', first.Codepoint);
        Assert.Equal((uint)'Y', second.Codepoint);
    }

    [Theory]
    [InlineData(0)]   // Local/Rem., a fresh terminal (5F28 = 00)
    [InlineData(1)]   // Remote
    public void OutsideLogALineFeedPrintsNothing(int sets)
    {
        var (emulator, sink) = Make(sets);
        Host(emulator, "\u001b[1;1HAB\n");
        Assert.Equal("", sink.Text());
    }

    [Fact]
    public void Mode69ResetGoesBackToLocalRemote()
    {
        var (emulator, sink) = Make(3);
        Host(emulator, "\u001b[69l\u001b[1;1HAB\n");
        Assert.Equal("", sink.Text());
    }
}
