//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// The protocol analyser gets everything the 3270 side knows about a record: every character of
/// every text run, every byte of what is not decoded, the 3270 parser's own messages right after
/// the record they are about, and keyboard output as 3270 inbound records, never as VT keys.
/// </summary>
/// <remarks>
/// <para>
/// In the ProtocolTracer collection: these tests switch the static tracer on and read it.
/// </para>
/// </remarks>
[Collection("ProtocolTracer")]
public sealed class Ibm3270ProtocolAnalyserTests : IDisposable
{
    public Ibm3270ProtocolAnalyserTests()
    {
        ProtocolTracer.ResetForTesting();
        ProtocolTracer.Enabled = true;
        ProtocolTracer.CaptureRawBlocks = false;
    }

    public void Dispose()
    {
        ProtocolTracer.ResetForTesting();
    }

    private static List<ProtocolTraceEntry> EntriesOf(long sessionId)
    {
        ProtocolTraceEntry[] all = ProtocolTracer.GetEntries();
        var mine = new List<ProtocolTraceEntry>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].SessionId == sessionId)
            {
                mine.Add(all[i]);
            }
        }

        return mine;
    }

    private static bool AnyDetailContains(ProtocolTraceEntry entry, string part)
    {
        for (int i = 0; i < entry.Details.Length; i++)
        {
            if (entry.Details[i].Contains(part, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void ALongTextRunIsShownWhole()
    {
        // Erase/Write, WCC X'C3', then 100 EBCDIC 'A' (X'C1'). Until 7 December 2026 only the
        // first 80 were shown.
        var entries = new List<ProtocolTraceEntry>();
        var decoder = new Ibm3270TraceDecoder(TraceDirection.Rx, entries.Add, new FixedIbm3270TraceScreen(80));
        byte[] record = new byte[102];
        record[0] = 0xF5;
        record[1] = 0xC3;
        for (int i = 2; i < record.Length; i++)
        {
            record[i] = 0xC1;
        }

        decoder.Feed(record);

        Assert.Single(entries);
        string expected = "text \"" + new string('A', 100) + "\" (100 chars)";
        Assert.Contains(expected, entries[0].Details);
    }

    [Fact]
    public void BytesThatAreNotDecodedAreShownWhole()
    {
        // Read Buffer carries nothing after it (GA23-0059-4 p. 3-11); 40 bytes follow it here,
        // and every one of them must be in the trace, the last one X'27' included.
        var entries = new List<ProtocolTraceEntry>();
        var decoder = new Ibm3270TraceDecoder(TraceDirection.Rx, entries.Add, new FixedIbm3270TraceScreen(80));
        byte[] record = new byte[41];
        record[0] = 0xF2;
        for (int i = 1; i < record.Length; i++)
        {
            record[i] = (byte)i;
        }

        decoder.Feed(record);

        Assert.Single(entries);
        Assert.True(AnyDetailContains(entries[0], "40 more bytes after the command, not decoded: 01 02 03"), string.Join("\n", entries[0].Details));
        Assert.True(AnyDetailContains(entries[0], " 26 27"), string.Join("\n", entries[0].Details));
        Assert.False(AnyDetailContains(entries[0], "..."), string.Join("\n", entries[0].Details));
    }

    [Fact]
    public void TheParserMessageComesRightAfterItsRecord()
    {
        // X'99' is not a 3270 command (GA23-0059-4 p. 3-1), so the 3270 model raises a protocol
        // error. The session traces the record first and then hands it to the emulator, as
        // TerminalSession does.
        var emulator = new Ibm3270Emulator();
        var raised = new List<string>();
        emulator.ProtocolError += raised.Add;
        var channel = new ProtocolTraceChannel(() => "TK5", () => emulator);
        byte[] record = { 0x99, 0xC3 };

        channel.TraceIncoming(record);
        emulator.ProcessData(record);

        Assert.Single(raised);
        List<ProtocolTraceEntry> entries = EntriesOf(channel.SessionId);
        Assert.Equal(2, entries.Count);
        Assert.Equal(TraceKind.Record, entries[0].Kind);
        Assert.Equal("PARSER", entries[1].Mnemonic);
        Assert.Equal(TraceDirection.Rx, entries[1].Direction);
        Assert.False(entries[1].IsKnown);
        Assert.Equal(raised[0], entries[1].Arguments);
        Assert.Equal("TK5", entries[1].Source);
    }

    [Fact]
    public void NoParserMessageGoesInWhileTheTraceIsOff()
    {
        var emulator = new Ibm3270Emulator();
        var channel = new ProtocolTraceChannel(() => "TK5", () => emulator);
        channel.TraceIncoming(new byte[] { 0x99, 0xC3 });
        ProtocolTracer.Enabled = false;

        emulator.ProcessData(new byte[] { 0x99, 0xC3 });

        List<ProtocolTraceEntry> entries = EntriesOf(channel.SessionId);
        Assert.Single(entries);
        Assert.Equal(TraceKind.Record, entries[0].Kind);
    }

    [Fact]
    public void KeyboardOutputIsAn3270InboundRecordNotAVtKey()
    {
        // What the 3270 emulator sends for Enter after typing "HI" in a field at address 6
        // (Ibm3270EmulatorTests): AID Enter, cursor 40 C8, SBA 40 C6, "hi".
        var emulator = new Ibm3270Emulator();
        var channel = new ProtocolTraceChannel(() => "TK5", () => emulator);

        channel.TraceOutgoing(new byte[] { 0x7D, 0x40, 0xC8, 0x11, 0x40, 0xC6, 0x88, 0x89 });

        List<ProtocolTraceEntry> entries = EntriesOf(channel.SessionId);
        Assert.Single(entries);
        Assert.Equal(TraceKind.Record, entries[0].Kind);
        Assert.Equal(TraceDirection.Tx, entries[0].Direction);
        Assert.Equal("AID", entries[0].Mnemonic);
        Assert.Equal("Enter", entries[0].Name);
        Assert.True(AnyDetailContains(entries[0], "cursor 40 C8: address 8 (row 1 col 9)"), string.Join("\n", entries[0].Details));
        Assert.True(AnyDetailContains(entries[0], "SBA 40 C6: address 6 (row 1 col 7)"), string.Join("\n", entries[0].Details));
        Assert.True(AnyDetailContains(entries[0], "text \"hi\" (2 chars)"), string.Join("\n", entries[0].Details));
    }

    [Fact]
    public async Task TraceReadWithHexShowsEveryByteOfARecord()
    {
        // A 70-byte Erase/Write: the hex column of the line stops after 24 bytes, so with hex on
        // the MCP trace read must also give the whole record, 32 bytes a line with the offset.
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var emulator = new Ibm3270Emulator();
        using var session = new TerminalSession(emulator, "TK5");
        var channel = new ProtocolTraceChannel(() => "TK5", () => emulator);
        byte[] record = new byte[70];
        record[0] = 0xF5;
        record[1] = 0xC3;
        for (int i = 2; i < record.Length; i++)
        {
            record[i] = (byte)(0xC0 + (i % 10));
        }

        channel.TraceIncoming(record);
        CommandResult result = await registry.ExecuteAsync("TRACEREAD", session,
            new CommandArgs().Set("sinceid", "0").Set("hex", "true"), TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Contains("0000  F5 C3 C2 C3", result.Output, StringComparison.Ordinal);
        Assert.Contains("0020  C2 C3", result.Output, StringComparison.Ordinal);
        Assert.Contains("0040  C4 C5 C6 C7 C8 C9", result.Output, StringComparison.Ordinal);
    }
}
