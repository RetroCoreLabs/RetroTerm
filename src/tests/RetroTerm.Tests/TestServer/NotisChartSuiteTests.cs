//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.TestServer.App;
using Xunit;

namespace RetroTerm.Tests.TestServer;

/// <summary>
/// The test server's TDV 2200 graphics entries: the captured NOTIS-BG chart is in the build and
/// draws, and the replies the query entry tells the user to expect are what the emulator sends.
/// </summary>
public class NotisChartSuiteTests
{
    [Fact]
    public void TheCapturedChartIsInTheBuild()
    {
        byte[]? chart = TestServerApp.LoadNotisChart();

        Assert.NotNull(chart);
        Assert.Equal(8871, chart!.Length);

        // NOTIS-BG's first bytes after SHIFT+PRINT (US ESC "5;1h) and its last (US CAN).
        Assert.Equal(new byte[] { 0x1F, 0x1B, 0x22, 0x35, 0x3B, 0x31, 0x68 }, chart[..7]);
        Assert.Equal(new byte[] { 0x1F, 0x18 }, chart[^2..]);
    }

    [Fact]
    public void TheChartDrawsAndTheWayBackErasesIt()
    {
        var emulator = new TDV2200Emulator(80, 25);

        emulator.ProcessData(TestServerApp.LoadNotisChart()!);
        Assert.True(emulator.Graphics!.HasAnythingToDraw());

        // What the entry sends after the key, as NOTIS-BG does.
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C, 0x18, 0x1F, 0x1B, 0x22, 0x35, 0x3B, 0x30, 0x68, 0x18 });
        emulator.Graphics.Composite();
        Assert.False(emulator.Graphics.HasAnythingToDraw());
    }

    [Fact]
    public void TheCursorReplyIsTheOneTheMenuTellsYouToExpect()
    {
        // The query entry moves to Tektronix (512, 390), then sends ESC ENQ, and prints
        // "35 30 20 2C 27 0D" as the expected answer.
        var emulator = new TDV2200Emulator(80, 25);
        var sent = new List<byte[]>();
        emulator.DataToSend += bytes => sent.Add(bytes);

        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x66, 0x30, 0x40, 0x1F });
        emulator.ProcessData(new byte[] { 0x1B, 0x05 });

        Assert.Equal(new byte[] { 0x35, 0x30, 0x20, 0x2C, 0x27, 0x0D }, sent[^1]);
    }
}
