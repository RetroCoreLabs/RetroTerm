//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The TD720 board's keyboard cross-hair, ESC SUB, read in board ROM 067141 (02E4, 1BF7-1E9E) on
/// 7 December 2026.
/// </summary>
/// <remarks>
/// The cross-hair starts at dot (360, 168) (0080, 0085). It is two bars drawn by inverting: x - 12
/// to x + 12 on its row and y - 9 to y + 9 in its column (1E73), so the middle dot is inverted twice
/// and stays as it was. The arrow keys move it (1DAB); a key below 7Fh is the pick, which goes to
/// the host followed by the position and the end bytes (1C88, 1D31). From the host, CR ends it,
/// ESC FF sends the end bytes and erases, ESC ENQ sends the position (1CE1).
///
/// The keys arrive as the keyboard's own codes, the way the main board passes them on while the
/// board holds the keyboard (main board U32 9794). The arrows are B1h up, B2h down, B3h right and
/// B4h left (keys.json C48, A48, B49, B47).
/// </remarks>
public class Tdv2200CrosshairTests
{
    private const byte Esc = 0x1B;
    private const byte Up = 0xB1;
    private const byte Down = 0xB2;
    private const byte Right = 0xB3;

    private static (TDV2200Emulator Emulator, NorskDataGraphicsModule Module, List<byte[]> Sent) Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var sent = new List<byte[]>();
        emulator.DataToSend += bytes => sent.Add(bytes);
        emulator.ProcessData(new byte[] { 0x1F, Esc, 0x0C });   // US ESC FF, as NOTIS-BG starts
        return (emulator, emulator.GraphicsModule!, sent);
    }

    private static void StartCrosshair(TDV2200Emulator emulator)
        => emulator.ProcessData(new byte[] { Esc, 0x1A });

    private static (int X, int Y) DecodeXy(byte[] reply, int at)
    {
        int x = ((reply[at] - 0x20) << 5) | (reply[at + 1] - 0x20);
        int y = ((reply[at + 2] - 0x20) << 5) | (reply[at + 3] - 0x20);
        return (x, y);
    }

    private static bool AnyDotLitNear(NorskDataGraphicsModule module, int x, int y)
    {
        for (int dy = -9; dy <= 9; dy++)
        {
            for (int dx = -12; dx <= 12; dx++)
            {
                int px = x + dx;
                int py = y + dy;
                if (px < 0 || py < 0 || px >= Td720Picture.Width || py >= Td720Picture.Height) continue;
                if (module.Picture.IsLit(px, py)) return true;
            }
        }

        return false;
    }

    [Fact]
    public void EscSubDrawsTheCrossWithItsMiddleDotUnchanged()
    {
        var (emulator, module, sent) = Build();

        StartCrosshair(emulator);

        Assert.True(module.BoardCrosshairActive);
        Assert.True(emulator.GraphicsBoardHasKeyboard);
        Assert.Equal((360, 168), module.CrosshairPosition);
        Assert.True(module.Picture.IsLit(348, 168));
        Assert.True(module.Picture.IsLit(372, 168));
        Assert.False(module.Picture.IsLit(373, 168));
        Assert.True(module.Picture.IsLit(360, 159));
        Assert.True(module.Picture.IsLit(360, 177));
        Assert.False(module.Picture.IsLit(360, 178));
        Assert.False(module.Picture.IsLit(360, 168));
        Assert.Empty(sent);
    }

    [Fact]
    public void TheSameArrowAgainStepsFurtherEachTime()
    {
        // 1C9A: the same key while F048 has not run out keeps the step; 1CB5: the step grows by 2.
        // No NMI ticks come here (BUGS.md B65), so F048 stays at 5 between the presses.
        var (emulator, module, _) = Build();
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey(Up);
        emulator.TakeGraphicsBoardKey(Up);
        emulator.TakeGraphicsBoardKey(Up);
        Assert.Equal((360, 168 + 1 + 3 + 5), module.CrosshairPosition);

        // Another key starts the step at 1 again.
        emulator.TakeGraphicsBoardKey(Right);
        Assert.Equal((361, 177), module.CrosshairPosition);
    }

    [Fact]
    public void TheStepStopsAtTwentyAndTheCrossStopsAtTheEdge()
    {
        // Steps 1, 3, ..., 19 come to 100, then 20 each (1CBD); the bottom is dot row 0 (1DEC).
        var (emulator, module, _) = Build();
        StartCrosshair(emulator);

        for (int i = 0; i < 13; i++) emulator.TakeGraphicsBoardKey(Down);
        Assert.Equal((360, 168 - 100 - 60), module.CrosshairPosition);

        for (int i = 0; i < 5; i++) emulator.TakeGraphicsBoardKey(Down);
        Assert.Equal((360, 0), module.CrosshairPosition);
    }

    [Fact]
    public void WithModeFifteenOffTheStepStaysOne()
    {
        // ESC " 15 ; 0 h clears F05E, so F05F = 0 and F048 is 0 at every press (1C2E, 1CDA).
        var (emulator, module, _) = Build();
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b\"15;0h"));
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey(Up);
        emulator.TakeGraphicsBoardKey(Up);
        emulator.TakeGraphicsBoardKey(Up);

        Assert.False(module.CrosshairStepGrows);
        Assert.Equal((360, 171), module.CrosshairPosition);
    }

    [Fact]
    public void APickKeyGoesToTheHostWithThePositionAndEndsIt()
    {
        // 0C6A sends the key, 1D31 the position scaled back to Tektronix units (0BB6:
        // 360 -> 512, 168 -> 391) and the end byte CR; F0A8 is FF after reset.
        var (emulator, module, sent) = Build();
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey((byte)'A');

        Assert.Single(sent);
        Assert.Equal(6, sent[0].Length);
        Assert.Equal((byte)'A', sent[0][0]);
        Assert.Equal((512, 391), DecodeXy(sent[0], 1));
        Assert.Equal(0x0D, sent[0][5]);
        Assert.False(module.BoardCrosshairActive);
        Assert.False(emulator.GraphicsBoardHasKeyboard);
        Assert.False(AnyDotLitNear(module, 360, 168));
        Assert.Equal(0, module.Picture.WritingMode);
    }

    [Fact]
    public void AKeyAboveSevenFHidesItAndSendsNothing()
    {
        // 1C95 takes it away; 1DAB returns without drawing it again for a code that is no arrow.
        var (emulator, module, sent) = Build();
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey(0x90);

        Assert.Empty(sent);
        Assert.True(module.BoardCrosshairActive);
        Assert.False(module.CrosshairShown);
        Assert.False(AnyDotLitNear(module, 360, 168));
    }

    [Fact]
    public void HostCrEndsItQuietly()
    {
        var (emulator, module, sent) = Build();
        StartCrosshair(emulator);

        emulator.ProcessData(new byte[] { 0x0D });

        Assert.Empty(sent);
        Assert.False(module.BoardCrosshairActive);
        Assert.False(AnyDotLitNear(module, 360, 168));
    }

    [Fact]
    public void HostEscEnqSendsThePositionAndEndsIt()
    {
        var (emulator, module, sent) = Build();
        StartCrosshair(emulator);
        emulator.TakeGraphicsBoardKey(Right);

        emulator.ProcessData(new byte[] { Esc, 0x05 });

        Assert.Single(sent);
        Assert.Equal(5, sent[0].Length);
        Assert.Equal((ScaleBack(361, 1023, 719), 391), DecodeXy(sent[0], 0));
        Assert.Equal(0x0D, sent[0][4]);
        Assert.False(module.BoardCrosshairActive);
    }

    [Fact]
    public void HostEscFfSendsTheEndBytesAndErases()
    {
        var (emulator, module, sent) = Build();
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x2C, 0x60, 0x3F, 0x5F, 0x1F });
        Assert.True(module.Picture.IsLit(100, 165));   // the line across at y 384 is there first
        StartCrosshair(emulator);

        emulator.ProcessData(new byte[] { Esc, 0x0C });

        Assert.Single(sent);
        Assert.Equal(new byte[] { 0x0D }, sent[0]);
        Assert.False(module.BoardCrosshairActive);
        for (int y = 0; y < Td720Picture.Height; y++)
        {
            for (int x = 0; x < Td720Picture.Width; x++)
            {
                Assert.False(module.Picture.IsLit(x, y));
            }
        }
    }

    [Fact]
    public void EscSlashFPutsItAtTheTextPoint()
    {
        // 0344: F035/F037 from F014/F016. Tektronix (0, 384) is dot (0, 165), and 165 goes back
        // to 384.
        var (emulator, module, sent) = Build();
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x1F, Esc, (byte)'/', (byte)'f' });
        StartCrosshair(emulator);

        Assert.Equal((0, 165), module.CrosshairPosition);

        emulator.ProcessData(new byte[] { Esc, 0x05 });
        Assert.Equal((0, 384), DecodeXy(sent[0], 0));
    }

    [Fact]
    public void WithModeSixteenTheMovesDrawALine()
    {
        // ESC " 16 ; 1 h sets F060: each move draws from the old point to the new one in the
        // writing mode kept from before ESC SUB (1DB0, 0811), here 0, which lights dots.
        var (emulator, module, _) = Build();
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b\"16;1h"));
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey(Right);
        emulator.TakeGraphicsBoardKey(Right);
        emulator.ProcessData(new byte[] { 0x0D });

        Assert.True(module.CrosshairDraws);
        Assert.Equal((364, 168), module.CrosshairPosition);
        for (int x = 360; x <= 364; x++) Assert.True(module.Picture.IsLit(x, 168), "dot " + x);
        Assert.False(module.Picture.IsLit(365, 168));
        Assert.False(module.Picture.IsLit(360, 169));
    }

    [Fact]
    public void WithoutModeSixteenTheMovesLeaveNothing()
    {
        var (emulator, module, _) = Build();
        StartCrosshair(emulator);

        emulator.TakeGraphicsBoardKey(Right);
        emulator.TakeGraphicsBoardKey(Right);
        emulator.ProcessData(new byte[] { 0x0D });

        Assert.False(AnyDotLitNear(module, 364, 168));
    }

    private static int ScaleBack(int v, int num, int den) => (v * num + den / 2) / den;
}
