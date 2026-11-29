//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Logging;

/// <summary>
/// Each session traces through its own channel: its own decoder state, its name and number on
/// every entry, and the decoder its emulator chooses. Until 29 November 2026 every tab shared one
/// RX and one TX scanner in ProtocolTracer.
/// </summary>
[Collection("ProtocolTracer")]
public sealed class ProtocolTraceChannelTests : IDisposable
{
    public ProtocolTraceChannelTests()
    {
        ProtocolTracer.ResetForTesting();
        ProtocolTracer.Enabled = true;
        ProtocolTracer.CaptureRawBlocks = false;
    }

    public void Dispose()
    {
        ProtocolTracer.ResetForTesting();
    }

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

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

    [Fact]
    public void TwoSessionsDoNotShareHalfDecodedState()
    {
        var vtA = new VT100Emulator(80, 24);
        var vtB = new VT100Emulator(80, 24);
        var a = new ProtocolTraceChannel(() => "Tab A", () => vtA);
        var b = new ProtocolTraceChannel(() => "Tab B", () => vtB);

        // A's CSI is split across two reads, and B's bytes arrive in between. With one shared
        // scanner B's "1H" finished A's CSI as a cursor position, and A's "2J" became text.
        a.TraceIncoming(Ascii("\u001b["));
        b.TraceIncoming(Ascii("1H"));
        a.TraceIncoming(Ascii("2J"));

        List<ProtocolTraceEntry> fromA = EntriesOf(a.SessionId);
        ProtocolTraceEntry ed = Assert.Single(fromA);
        Assert.Equal("ED", ed.Mnemonic);
        Assert.Equal("Tab A", ed.Source);

        List<ProtocolTraceEntry> fromB = EntriesOf(b.SessionId);
        ProtocolTraceEntry text = Assert.Single(fromB);
        Assert.Equal(TraceKind.Text, text.Kind);
        Assert.Equal("Tab B", text.Source);
        Assert.NotEqual(a.SessionId, b.SessionId);
    }

    [Fact]
    public void ChangingTheEmulatorChangesTheDecoder()
    {
        TerminalEmulatorBase current = new VT100Emulator(80, 24);
        var channel = new ProtocolTraceChannel(() => "Tab", () => current);

        channel.TraceIncoming(new byte[] { 0x18 });
        current = new TDV2200Emulator(80, 24);
        channel.TraceIncoming(new byte[] { 0x18 });

        List<ProtocolTraceEntry> entries = EntriesOf(channel.SessionId);
        Assert.Equal(2, entries.Count);
        Assert.Equal(string.Empty, entries[0].Arguments);
        Assert.Equal("TDV: cursor right", entries[1].Arguments);
    }

    [Fact]
    public void ASessionsEntriesCarryItsTitle()
    {
        using var session = new TerminalSession(new Ibm3270Emulator(), "TK5 3270");
        session.ProtocolTrace.TraceIncoming(new byte[] { 0xF3, 0x00, 0x05, 0x01, 0xFF, 0x02 });

        List<ProtocolTraceEntry> entries = EntriesOf(session.ProtocolTrace.SessionId);
        ProtocolTraceEntry entry = Assert.Single(entries);
        Assert.Equal("TK5 3270", entry.Source);
        Assert.Equal(TraceKind.Record, entry.Kind);
        Assert.Contains("[TK5 3270]", entry.Format(false), StringComparison.Ordinal);
    }

    [Fact]
    public void ClearDropsWhatAChannelHadHalfDecoded()
    {
        var vt = new VT100Emulator(80, 24);
        var channel = new ProtocolTraceChannel(() => "Tab", () => vt);

        channel.TraceIncoming(Ascii("\u001b["));
        ProtocolTracer.Clear();
        channel.TraceIncoming(Ascii("2J"));

        ProtocolTraceEntry entry = Assert.Single(EntriesOf(channel.SessionId));
        Assert.Equal(TraceKind.Text, entry.Kind);
    }
}
