//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using RetroTerm.Core.Logging;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// Each 3270 record says what kind it is, for the Protocol Monitor's 3270 filters, and every
/// record can be dumped whole, 32 bytes a line with the offset.
/// </summary>
public sealed class Ibm3270TraceRecordClassTests
{
    private static ProtocolTraceEntry Decode(TraceDirection direction, params byte[] record)
    {
        var entries = new List<ProtocolTraceEntry>();
        var decoder = new Ibm3270TraceDecoder(direction, entries.Add, new FixedIbm3270TraceScreen(80));
        decoder.Feed(record);
        Assert.Single(entries);
        return entries[0];
    }

    [Fact]
    public void EachRecordSaysWhatKindItIs()
    {
        // Commands: GA23-0059-4 p. 3-2. AIDs: p. 3-9.
        Assert.Equal(TraceRecordClass.Write, Decode(TraceDirection.Rx, 0xF5, 0xC3).RecordClass);
        Assert.Equal(TraceRecordClass.Write, Decode(TraceDirection.Rx, 0x6F).RecordClass);
        Assert.Equal(TraceRecordClass.Read, Decode(TraceDirection.Rx, 0xF2).RecordClass);
        Assert.Equal(TraceRecordClass.Read, Decode(TraceDirection.Rx, 0xF6).RecordClass);
        Assert.Equal(TraceRecordClass.StructuredField, Decode(TraceDirection.Rx, 0xF3, 0x00, 0x05, 0x01, 0xFF, 0x02).RecordClass);
        Assert.Equal(TraceRecordClass.None, Decode(TraceDirection.Rx, 0x99).RecordClass);
        Assert.Equal(TraceRecordClass.Aid, Decode(TraceDirection.Tx, 0x7D, 0x40, 0x40).RecordClass);
        Assert.Equal(TraceRecordClass.StructuredField, Decode(TraceDirection.Tx, 0x88, 0x00, 0x04, 0x81, 0xFF).RecordClass);
    }

    [Fact]
    public void AnScsRecordIsAnScsRecord()
    {
        var entries = new List<ProtocolTraceEntry>();
        var decoder = new ScsTraceDecoder(TraceDirection.Rx, entries.Add, () => RetroIO.Protocols.Tn3270.CodePage.Cp037);
        decoder.Feed(new byte[] { 0xC1, 0x15 });
        Assert.Single(entries);
        Assert.Equal(TraceRecordClass.Scs, entries[0].RecordClass);
    }

    [Fact]
    public void TheHexDumpHoldsEveryByte()
    {
        byte[] bytes = new byte[70];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)i;
        }

        var entry = new ProtocolTraceEntry { Bytes = bytes };
        string[] lines = entry.HexDumpLines();

        Assert.Equal(3, lines.Length);
        Assert.StartsWith("0000  00 01 02", lines[0]);
        Assert.EndsWith(" 1E 1F", lines[0]);
        Assert.StartsWith("0020  20 21", lines[1]);
        Assert.Equal("0040  40 41 42 43 44 45", lines[2]);
        Assert.Empty(new ProtocolTraceEntry().HexDumpLines());
    }
}
