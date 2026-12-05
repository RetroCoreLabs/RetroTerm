//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Emulators.Tektronix;
using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// The graphics picture is rebuilt once per chunk of host data, not once per vector byte.
/// </summary>
/// <remarks>
/// A rebuild per byte made NOTIS-BG's charts flicker while they were drawn (Ronny, 5 December
/// 2026): hundreds of full rebuilds per burst, and the renderer could be handed a picture in the
/// middle of one.
/// </remarks>
public class GraphicsCompositePerChunkTests
{
    /// <summary>
    /// A burst of vectors: GS, then a zig-zag of many points, then US.
    /// </summary>
    private static byte[] Burst()
    {
        var plot = new StringBuilder();
        plot.Append('\u001d');
        for (int i = 0; i < 100; i++)
        {
            int x = 100 + (i * 8);
            int y = (i % 2 == 0) ? 100 : 600;
            plot.Append((char)(0x20 | ((y >> 5) & 0x1F)));
            plot.Append((char)(0x60 | (y & 0x1F)));
            plot.Append((char)(0x20 | ((x >> 5) & 0x1F)));
            plot.Append((char)(0x40 | (x & 0x1F)));
        }

        plot.Append('\u001f');
        return Encoding.Latin1.GetBytes(plot.ToString());
    }

    [Fact]
    public void ATdv2200BurstIsCompositedOnce()
    {
        var emulator = new TDV2200Emulator(80, 25);
        int before = emulator.Graphics!.CompositeCount;

        emulator.ProcessData(Burst());

        Assert.Equal(1, emulator.Graphics.CompositeCount - before);
        Assert.True(emulator.Graphics.HasAnythingToDraw(), "the burst must still be drawn");
    }

    [Fact]
    public void ATek4014BurstIsCompositedOnce()
    {
        var emulator = new Tek4014Emulator();
        int before = emulator.Graphics!.CompositeCount;

        emulator.ProcessData(Burst());

        Assert.Equal(1, emulator.Graphics.CompositeCount - before);
    }
}
