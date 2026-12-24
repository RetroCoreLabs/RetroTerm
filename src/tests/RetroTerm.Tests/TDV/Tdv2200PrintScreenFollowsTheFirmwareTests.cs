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
/// The TDV 2200's print screen (CSI i, CSI 0 i) sends what the 9 S firmware sends (PLAN.md T-B2a).
/// </summary>
/// <remarks>
/// Read in U32 on 23 December 2026 (docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md):
/// 992C a form feed when bit 0 of Printer Form-feed (5F2F) is set; CR; every row (994F-999F) with
/// CR LF after it; 993E a form feed when bit 1 is set. A cell is blank when its attribute top bits
/// are 2 or 3 or its low six bits are 0Fh, or (top bits 0) when its byte is below 21h or from 80h
/// up; blanks are sent as spaces only before the next printed byte (99A7), so a row ends with no
/// spaces; a page 1 cell goes through the printer table (99E6, 9A16). A fresh terminal has Printer
/// Form-feed None (5F2F = 00, measured in RetroCore, Tdv2200DefaultSetupTests). Mode 72 steps it:
/// RESET None, each SET one choice on (None, Before, After, Both), as table 91BA does for 61 and 62.
/// </remarks>
public class Tdv2200PrintScreenFollowsTheFirmwareTests
{
    private const int Rows = 25;
    private const int Columns = 80;

    /// <summary>
    /// A printer that writes a form feed into the byte stream as 0Ch, so a test can compare the
    /// exact bytes the terminal sent.
    /// </summary>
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

    private static (TDV2200Emulator Emulator, ByteStreamSink Sink) Make()
    {
        var emulator = new TDV2200Emulator(Columns, Rows);
        var sink = new ByteStreamSink();
        emulator.PrintSink = sink;
        return (emulator, sink);
    }

    private static void Host(TDV2200Emulator emulator, string text)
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
    public void PrintScreenSendsCrThenEveryRowWithCrLf_BlanksOnlyBeforeAPrintedByte()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[1;1HAB\u001b[3;4HC  D   ");

        Host(emulator, "\u001b[0i");

        string expected = "\r" + "AB\r\n" + "\r\n" + "   C  D\r\n" + EmptyRows(Rows - 3);
        Assert.Equal(expected, sink.Text());
    }

    [Theory]
    [InlineData(0, "", "")]                 // None, as a fresh terminal (5F2F = 00)
    [InlineData(1, "\f", "")]               // Before
    [InlineData(2, "", "\f")]               // After
    [InlineData(3, "\f", "\f")]             // Both
    [InlineData(4, "\f", "\f")]             // a fourth SET stays at Both
    public void Mode72StepsThePrinterFormFeed(int sets, string before, string after)
    {
        var (emulator, sink) = Make();
        for (int i = 0; i < sets; i++) Host(emulator, "\u001b[72h");
        Host(emulator, "\u001b[1;1HX\u001b[i");

        Assert.Equal(before + "\r" + "X\r\n" + EmptyRows(Rows - 1) + after, sink.Text());
    }

    [Fact]
    public void Mode72ResetGoesBackToNone()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[72h\u001b[72h\u001b[72h\u001b[72l\u001b[1;1HX\u001b[i");

        Assert.Equal("\r" + "X\r\n" + EmptyRows(Rows - 1), sink.Text());
    }

    [Fact]
    public void ANationalPositionOnPageOneGoesThroughThePrinterTable()
    {
        // B-high-DB (host-sequences.json): DB in state B is stored as 02h on page 1. Table 9A16 row
        // 02h, national column 0 (Norwegian): 5Bh.
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[1;1HA\u00dbB\u001b[i");

        Assert.Equal("\r" + "A[B\r\n" + EmptyRows(Rows - 1), sink.Text());
    }
}
