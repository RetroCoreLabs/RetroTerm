//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// CSI 5 i on the TDV 2200, relay to the printer: the same case as ndterm's test_printer_relay
/// (RetroTermWeb c/tests/test_tdv.c), so both programs are held to one answer (PLAN T-B1d, T-B2).
/// </summary>
/// <remarks>
/// TDV 2215 manual 8.7, MC (the same words as the TDV 2115 manual): "Start relay to printer (data
/// received from line transfers directly to printer without affecting screen)", parameter 4 stops
/// it. The 9 S firmware findings: "5 printer relay until exactly ESC [ 4 i". The ESC [ 4 i itself is
/// not printed, and bytes that began to match it and then did not are printed (2215 firmware,
/// printer_passthrough_byte 35AE).
/// </remarks>
public class Tdv2200PrinterRelayTests
{
    [Fact]
    public void EveryByteGoesToThePrinter_UntilEsc4i_AndNoneReachTheScreen()
    {
        var emulator = new TDV2200Emulator(80, 24);
        var sink = new MemoryPrintSink();
        emulator.PrintSink = sink;
        byte before = (byte)emulator.GetBuffer()[0, 1].Codepoint;

        emulator.ProcessData(Encoding.ASCII.GetBytes("\x1b[5iAB\x1b[1;5H\x1b[x\x1b[4iC"));

        Assert.Equal("AB\x1b[1;5H\x1b[x", sink.ToText());
        Assert.Equal((uint)'C', emulator.GetBuffer()[0, 0].Codepoint);
        Assert.Equal(before, (byte)emulator.GetBuffer()[0, 1].Codepoint);
        Assert.Equal(before, (byte)emulator.GetBuffer()[0, 4].Codepoint);
        Assert.False(emulator.PrinterControllerMode);
    }
}
