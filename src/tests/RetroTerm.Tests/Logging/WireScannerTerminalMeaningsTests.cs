//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Logging;

/// <summary>
/// The TDV meanings of CAN, GS, FS, BS, VT and DLE belong on TDV sessions only. Until
/// 29 November 2026 the one shared scanner gave them to every session, so a 3270 stream read
/// "CAN - TDV: cursor right" and "DLE TDV Cursor Address". The emulator now chooses its decoder.
/// </summary>
public class WireScannerTerminalMeaningsTests
{
    // CAN, GS, FS, BS, VT, then DLE with two coordinate bytes.
    private static readonly byte[] Stream = { 0x18, 0x1D, 0x1C, 0x08, 0x0B, 0x10, 0x41, 0x42 };

    private static List<ProtocolTraceEntry> Trace(TerminalEmulatorBase emulator)
    {
        var emitted = new List<ProtocolTraceEntry>();
        IProtocolTraceDecoder decoder = emulator.CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.Terminal, emitted.Add);
        decoder.Feed(Stream);
        return emitted;
    }

    private static string All(List<ProtocolTraceEntry> entries)
    {
        var lines = new string[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            lines[i] = entries[i].Format(true);
        }

        return string.Join("\n", lines);
    }

    [Fact]
    public void AVtSessionShowsThePlainAsciiNamesOnly()
    {
        List<ProtocolTraceEntry> entries = Trace(new VT100Emulator(80, 24));

        string all = All(entries);
        Assert.DoesNotContain("TDV", all, StringComparison.Ordinal);
        Assert.Equal("CAN", entries[0].Mnemonic);
        Assert.Equal(string.Empty, entries[0].Arguments);
        Assert.Equal("GS", entries[1].Mnemonic);
        Assert.Equal(string.Empty, entries[1].Arguments);

        // DLE is a plain control here, and the two bytes after it are text, not coordinates.
        Assert.Equal("DLE", entries[5].Mnemonic);
        Assert.Equal(TraceKind.Control, entries[5].Kind);
        Assert.Equal(TraceKind.Text, entries[6].Kind);
    }

    [Fact]
    public void AVtSessionDoesNotNameTheTdvPrivateCsiFinals()
    {
        var emitted = new List<ProtocolTraceEntry>();
        IProtocolTraceDecoder decoder = new VT100Emulator(80, 24).CreateTraceDecoder(TraceDirection.Rx, TraceStreamKind.Terminal, emitted.Add);
        decoder.Feed(new byte[] { 0x1B, (byte)'[', (byte)'1', (byte)';', (byte)'1', (byte)';', (byte)'2', (byte)';', (byte)'2', (byte)'z' });

        ProtocolTraceEntry entry = Assert.Single(emitted);
        Assert.False(entry.IsKnown);
        Assert.NotEqual("NDSAR", entry.Mnemonic);
    }

    [Theory]
    [InlineData("1200")]
    [InlineData("2200")]
    [InlineData("2215")]
    public void ATdvSessionKeepsTheTdvMeanings(string model)
    {
        TerminalEmulatorBase emulator = model == "1200" ? new TDV1200Emulator(80, 24)
            : model == "2200" ? new TDV2200Emulator(80, 24)
            : new TDV2215Emulator(80, 24);
        List<ProtocolTraceEntry> entries = Trace(emulator);

        Assert.Equal("TDV: cursor right", entries[0].Arguments);
        Assert.Equal("TDV: home", entries[1].Arguments);
        Assert.Equal("TDV: cursor up", entries[2].Arguments);
        Assert.Equal("TDV: cursor left", entries[3].Arguments);
        Assert.Equal("TDV: cursor down", entries[4].Arguments);
        Assert.Equal("TDV Cursor Address", entries[5].Name);
        Assert.Equal(6, entries.Count);
    }
}
