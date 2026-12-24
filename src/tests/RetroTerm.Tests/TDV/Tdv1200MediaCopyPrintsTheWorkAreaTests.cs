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
/// ND Display Terminal 1200, MC 0 with the Origin Mode switch set prints only the work area
/// (PLAN.md Q1e).
/// </summary>
/// <remarks>
/// ND-12054-1 5.35 (page 80), MC parameter 0: "The contents of the screen are transferred to the
/// printer. If the 'Origin Mode' switch is set, only the work area is printed." 5.41 NDWA: "l1, c1
/// and l2, c2 specifies the coordinates of the upper left and lower right corner of the rectangle";
/// the default work area is the entire screen. 5.64: private mode 6 is Origin mode, OFF / ON.
/// </remarks>
public class Tdv1200MediaCopyPrintsTheWorkAreaTests
{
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

    private static (TDV1200Emulator Emulator, ByteStreamSink Sink) Make()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        var sink = new ByteStreamSink();
        emulator.PrintSink = sink;
        // Rows 1 to 4 hold ABCDEFGH.
        Host(emulator, "\u001b[1;1HABCDEFGH\u001b[2;1HABCDEFGH\u001b[3;1HABCDEFGH\u001b[4;1HABCDEFGH");
        return (emulator, sink);
    }

    private static void Host(TDV1200Emulator emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [Fact]
    public void WithOriginModeSetOnlyTheWorkAreaIsPrinted()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[2;3;3;5~\u001b[?6h\u001b[0i");

        Assert.Equal("CDE\r\nCDE\r\n", sink.Text());
    }

    [Fact]
    public void WithOriginModeResetTheWholeScreenIsPrintedWhateverTheWorkArea()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[2;3;3;5~\u001b[0i");

        string text = sink.Text();
        Assert.StartsWith("ABCDEFGH\r\nABCDEFGH\r\nABCDEFGH\r\nABCDEFGH\r\n\r\n", text);
    }

    [Fact]
    public void WithOriginModeSetAndNoWorkAreaTheWholeScreenIsTheWorkArea()
    {
        var (emulator, sink) = Make();
        Host(emulator, "\u001b[?6h\u001b[0i");

        Assert.StartsWith("ABCDEFGH\r\nABCDEFGH\r\nABCDEFGH\r\nABCDEFGH\r\n\r\n", sink.Text());
    }
}
