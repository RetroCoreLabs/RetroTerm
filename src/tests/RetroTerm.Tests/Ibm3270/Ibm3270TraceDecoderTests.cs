//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Logging;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The Protocol Monitor's 3270 record decoder, on the records Ronny traced against TK5 on
    /// 29 November 2026: until then the monitor read them with the TDV meanings ("CAN - TDV:
    /// cursor right", "GS - TDV: home"), UNKNOWN for X'01' to X'06', and EBCDIC text as dots.
    /// Addresses are on a model 2 screen, 80 columns.
    /// </summary>
    public class Ibm3270TraceDecoderTests
    {
        private readonly List<ProtocolTraceEntry> _emitted = new();

        private ProtocolTraceEntry Decode(TraceDirection direction, byte[] record, int columns = 80)
        {
            _emitted.Clear();
            var decoder = new Ibm3270TraceDecoder(direction, _emitted.Add, new FixedIbm3270TraceScreen(columns));
            decoder.Feed(record);
            Assert.Single(_emitted);
            return _emitted[0];
        }

        private static byte[] Join(params byte[][] parts)
        {
            var all = new List<byte>();
            for (int i = 0; i < parts.Length; i++)
            {
                all.AddRange(parts[i]);
            }

            return all.ToArray();
        }

        private static byte[] B(params int[] values)
        {
            var result = new byte[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = (byte)values[i];
            }

            return result;
        }

        private static void HasDetail(ProtocolTraceEntry entry, string expected)
        {
            for (int i = 0; i < entry.Details.Length; i++)
            {
                if (entry.Details[i] == expected)
                {
                    return;
                }
            }

            Assert.Fail("no detail line \"" + expected + "\" in:\n" + string.Join("\n", entry.Details));
        }

        private static void NoTdvMeanings(ProtocolTraceEntry entry)
        {
            Assert.DoesNotContain("TDV", entry.Format(true), StringComparison.Ordinal);
            for (int i = 0; i < entry.Details.Length; i++)
            {
                Assert.DoesNotContain("TDV", entry.Details[i], StringComparison.Ordinal);
            }
        }

        [Fact]
        public void TheEraseWriteFromTk5IsOneRecordWithEveryOrderInWords()
        {
            // RX F5 C3 11 40 40 13 11 C3 6F 1D 60 "INPUT NOT RECOGNIZED" 3C C5 E8 00 1D 40
            byte[] record = Join(
                B(0xF5, 0xC3, 0x11, 0x40, 0x40, 0x13, 0x11, 0xC3, 0x6F, 0x1D, 0x60),
                HostFileTransferFaultTests.Ebcdic("INPUT NOT RECOGNIZED"),
                B(0x3C, 0xC5, 0xE8, 0x00, 0x1D, 0x40));

            ProtocolTraceEntry entry = Decode(TraceDirection.Rx, record);

            Assert.Equal(TraceKind.Record, entry.Kind);
            Assert.True(entry.IsKnown);
            Assert.Equal("EW", entry.Mnemonic);
            Assert.Equal("Erase/Write", entry.Name);
            Assert.Equal(record, entry.Bytes);
            Assert.Equal(new[]
            {
                "WCC X'C3': reset, keyboard restore, reset MDT",
                "SBA 40 40: address 0 (row 1 col 1)",
                "IC: the cursor goes here",
                "SBA C3 6F: address 239 (row 3 col 80)",
                "SF X'60': protected, alphanumeric, normal, MDT off",
                "text \"INPUT NOT RECOGNIZED\" (20 chars)",
                "RA C5 E8: repeat X'00' (null) up to address 360 (row 5 col 41)",
                "SF X'40': unprotected, alphanumeric, normal, MDT off",
            }, entry.Details);
            NoTdvMeanings(entry);
        }

        [Fact]
        public void EnterWithOnlyTheCursorNamesTheAidAndTheCursor()
        {
            // TX 7D C6 E9
            ProtocolTraceEntry entry = Decode(TraceDirection.Tx, B(0x7D, 0xC6, 0xE9));

            Assert.True(entry.IsKnown);
            Assert.Equal("AID", entry.Mnemonic);
            Assert.Equal("Enter", entry.Name);
            Assert.Equal(new[] { "cursor C6 E9: address 425 (row 6 col 26)" }, entry.Details);
        }

        [Fact]
        public void EnterWithAFieldShowsTheSbaAndTheTextInEbcdic()
        {
            // TX 7D 40 C6 11 C5 E9 88 85 99 83 F0 F1: Enter, cursor row 1 col 7, SBA row 5
            // col 42 (the first data position of the field the EW above starts at 360), "herc01".
            ProtocolTraceEntry entry = Decode(TraceDirection.Tx, B(0x7D, 0x40, 0xC6, 0x11, 0xC5, 0xE9, 0x88, 0x85, 0x99, 0x83, 0xF0, 0xF1));

            Assert.True(entry.IsKnown);
            Assert.Equal("Enter", entry.Name);
            Assert.Equal(new[]
            {
                "cursor 40 C6: address 6 (row 1 col 7)",
                "SBA C5 E9: address 361 (row 5 col 42)",
                "text \"herc01\" (6 chars)",
            }, entry.Details);
        }

        [Fact]
        public void TheReadPartitionQueryIsNamed()
        {
            // RX F3 00 05 01 FF 02
            ProtocolTraceEntry entry = Decode(TraceDirection.Rx, B(0xF3, 0x00, 0x05, 0x01, 0xFF, 0x02));

            Assert.True(entry.IsKnown);
            Assert.Equal("WSF", entry.Mnemonic);
            Assert.Equal("Read Partition (Query)", entry.Arguments);
            Assert.Equal(new[]
            {
                "SF Read Partition (X'01'), 5 bytes",
                "    PID X'FF' (query), Query: send every supported reply",
            }, entry.Details);
        }

        [Fact]
        public void TheQueryRepliesAreSplitByLengthAndNamedByQcode()
        {
            // TX 88, then Summary (00 0F 81 80 ...), Usable Area (00 17 81 81 ...), Color
            // (00 16 81 86 ...), as RetroTerm answered TK5's query. The parameters of the last
            // two are not decoded, so their bytes here are zeros.
            byte[] summary = B(0x00, 0x0F, 0x81, 0x80, 0x80, 0x81, 0x84, 0x85, 0x86, 0x87, 0x88, 0x8A, 0x8C, 0x95, 0xA6);
            byte[] usableArea = new byte[0x17];
            usableArea[1] = 0x17;
            usableArea[2] = 0x81;
            usableArea[3] = 0x81;
            byte[] color = new byte[0x16];
            color[1] = 0x16;
            color[2] = 0x81;
            color[3] = 0x86;

            ProtocolTraceEntry entry = Decode(TraceDirection.Tx, Join(B(0x88), summary, usableArea, color));

            Assert.True(entry.IsKnown);
            Assert.Equal("Structured Field", entry.Name);
            Assert.Equal("Query Reply Summary, Query Reply Usable Area, Query Reply Color", entry.Arguments);
            HasDetail(entry, "SF Query Reply (X'81'), 15 bytes");
            HasDetail(entry, "    replies supported: Summary, Usable Area, Alphanumeric Partitions, Character Sets, Color, Highlighting, Reply Modes, Field Validation, Field Outlining, DDM, Implicit Partition");
            HasDetail(entry, "SF Query Reply (X'81'), 23 bytes");
            HasDetail(entry, "    QCODE X'81' Usable Area");
            HasDetail(entry, "    QCODE X'86' Color");
        }

        [Fact]
        public void ACodeTheManualDoesNotListIsHexAndNotDecoded()
        {
            // X'0E' as a command: x3270 reads it as Read Modified All, no manual here does.
            ProtocolTraceEntry entry = Decode(TraceDirection.Rx, B(0x0E));

            Assert.False(entry.IsKnown);
            Assert.Contains("X'0E'", entry.Details[0], StringComparison.Ordinal);
            Assert.Contains("not decoded", entry.Details[0], StringComparison.Ordinal);
        }

        [Fact]
        public void AnExtendedFieldGetsItsAttributesInWords()
        {
            // W, WCC X'02' (keyboard restore), SFE with field attribute X'E8' (protected,
            // intensified) and foreground colour red, then a short read of PA2 inbound.
            ProtocolTraceEntry entry = Decode(TraceDirection.Rx, B(0xF1, 0x02, 0x29, 0x02, 0xC0, 0xE8, 0x42, 0xF2));

            Assert.True(entry.IsKnown);
            Assert.Equal(new[]
            {
                "WCC X'02': keyboard restore",
                "SFE 2 pairs: field attribute X'E8' (protected, alphanumeric, intensified, pen-detectable, MDT off); foreground colour X'F2' (red)",
            }, entry.Details);

            ProtocolTraceEntry pa2 = Decode(TraceDirection.Tx, B(0x6E));
            Assert.Equal("PA2 (Cncl)", pa2.Name);
            Assert.Equal("short read, the AID alone (p. 3-13)", pa2.Arguments);
        }

        [Fact]
        public void TextIsReadWithTheSessionsCodePage()
        {
            // X'7B' is '#' in CP 037 and 'Æ' in CP 277 (Danish/Norwegian).
            _emitted.Clear();
            var decoder = new Ibm3270TraceDecoder(TraceDirection.Rx, _emitted.Add, new FixedIbm3270TraceScreen(80, CodePage.Cp277));
            decoder.Feed(B(0xF1, 0x00, 0x7B));

            Assert.Equal("text \"" + CodePage.Cp277.ToUnicode(0x7B) + "\" (1 char)", _emitted[0].Details[1]);
            Assert.NotEqual('#', CodePage.Cp277.ToUnicode(0x7B));
        }

        [Fact]
        public void TheEmulatorHandsOutTheRecordDecoders()
        {
            var emulator = new Ibm3270Emulator();
            Assert.IsType<Ibm3270TraceDecoder>(emulator.CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.Terminal, _ => { }));
            Assert.IsType<ScsTraceDecoder>(emulator.CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.ScsPrint, _ => { }));

            var printer = new Ibm3287PrinterEmulator();
            Assert.IsType<Ibm3270TraceDecoder>(printer.CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.Terminal, _ => { }));
            Assert.IsType<ScsTraceDecoder>(printer.CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.ScsPrint, _ => { }));
        }

        [Fact]
        public void AnScsRecordNamesItsControls()
        {
            // "AB" NL FF, then SHF with two parameter bytes (count 3 includes itself), then X'07'
            // which is not in the SCS list.
            _emitted.Clear();
            var decoder = new ScsTraceDecoder(TraceDirection.Rx, _emitted.Add, () => CodePage.Cp037);
            decoder.Feed(B(0xC1, 0xC2, 0x15, 0x0C, 0x2B, 0xC1, 0x03, 0x01, 0x50, 0x07));

            ProtocolTraceEntry entry = Assert.Single(_emitted);
            Assert.Equal(TraceKind.Record, entry.Kind);
            Assert.Equal("SCS", entry.Mnemonic);
            Assert.False(entry.IsKnown);
            Assert.Equal(new[]
            {
                "text \"AB\" (2 chars)",
                "NL New Line",
                "FF Forms Feed",
                "SHF Set Horizontal Format, parameters 01 50",
                "X'07' is not in the SCS code list (GA23-0061-2 p. 2-25), not decoded",
            }, entry.Details);
        }
    }
}
