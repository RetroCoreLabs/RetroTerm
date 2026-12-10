//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using RetroTerm.Core.Logging;

using Xunit;

namespace RetroTerm.Tests.Logging;

/// <summary>
/// The protocol monitor reads ESC sequences by their Tektronix meaning between CSI ? 38 h and
/// CSI ? 38 l or ESC ETX. Found in vttest's "Hello World in each font" log, 10 December 2026: ESC 8
/// (a character size) was shown as "Restore Cursor (DECRC)" and ESC 9, ESC : and ESC ; as
/// unrecognised.
/// </summary>
public class WireScannerTektronixTests
{
    private static List<ProtocolTraceEntry> Scan(byte[] bytes)
    {
        var emitted = new List<ProtocolTraceEntry>();
        var scanner = new WireScanner(TraceDirection.Rx, emitted.Add);
        scanner.Feed(bytes);
        return emitted;
    }

    private static ProtocolTraceEntry Named(List<ProtocolTraceEntry> entries, int index)
    {
        // Sequences only; the CSI ? 38 h itself is entry 0.
        int seen = -1;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Kind == TraceKind.Sequence && ++seen == index) return entries[i];
        }

        throw new Xunit.Sdk.XunitException("no sequence " + index);
    }

    [Fact]
    public void InTektronixModeEsc8IsACharacterSizeAndEscEnqAStatusRequest()
    {
        var e = Scan(new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x38, 0x1B, 0x05, 0x1B, 0x63 });
        Assert.Equal("Character Size", Named(e, 1).Name);
        Assert.Equal("Request Terminal Status", Named(e, 2).Name);
        Assert.Equal("Vector Pattern", Named(e, 3).Name);
    }

    [Fact]
    public void AfterEscEtxEsc8IsRestoreCursorAgain()
    {
        var e = Scan(new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x03, 0x1B, 0x38 });
        Assert.Equal("Leave Tektronix mode", Named(e, 1).Name);
        Assert.Equal("DECRC", Named(e, 2).Mnemonic);
    }
}
