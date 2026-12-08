//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// The TD720 board's line patterns, checked against the steps of its ROM (Td720LinePatterns has
/// the addresses): the per-dot walk, ESC / a b c, and ESC ` a-d x y z.
/// </summary>
public class Td720LinePatternsTests
{
    private const byte Esc = 0x1B;

    /// <summary>
    /// Writes a walk as a string of 1 and 0, so a failure shows the dashes.
    /// </summary>
    private static string Walk(Td720LinePatterns patterns, int dots)
    {
        Span<byte> ink = stackalloc byte[dots];
        patterns.Walk(ink);
        var text = new StringBuilder(dots);
        for (int i = 0; i < dots; i++) text.Append(ink[i] != 0 ? '1' : '0');
        return text.ToString();
    }

    [Fact]
    public void RomPatternOneIsFourOnThenRunsOfFive()
    {
        // 0F4E: 09 88. 09 is 4 on, 88 is 4 off and the last byte. The first run is 4 dots, every
        // later run one more, from the order of the decrement and the reload in 08BD-08D6.
        var patterns = new Td720LinePatterns();
        Assert.True(patterns.TrySelect('a'));

        Assert.Equal("1111" + "00000" + "11111" + "00000" + "1", Walk(patterns, 20));
    }

    [Fact]
    public void NotisBgGridPatternIsOneOnThenFiveOffThenTwoOn()
    {
        // NOTIS-BG sends ESC /1;4a before every chart and ESC x before its grid lines.
        var patterns = new Td720LinePatterns();
        Assert.True(patterns.TryDefine('a', new[] { 1, 4 }));
        Assert.True(patterns.TrySelect('x'));

        Assert.Equal("1" + "00000" + "11" + "00000" + "11" + "00000", Walk(patterns, 20));
    }

    [Fact]
    public void BAndCBothDefineThePatternEscYDraws()
    {
        // 02FC sends b and c both to 031D, F2C9. Nothing writes F2D3, so ESC z stays solid.
        var patterns = new Td720LinePatterns();
        patterns.TryDefine('c', new[] { 2, 2 });

        patterns.TrySelect('y');
        Assert.Equal("11" + "000" + "111" + "000", Walk(patterns, 11));

        patterns.TrySelect('z');
        Assert.Equal(new string('1', 11), Walk(patterns, 11));
    }

    [Fact]
    public void EscHThroughLAndPThroughTPickTheRomPatternsToo()
    {
        // 0290-0296 send every ESC 60h-7Ah to 03BC, which keeps final AND 7 when it is below 5.
        var patterns = new Td720LinePatterns();
        Assert.True(patterns.TrySelect('i'));
        Assert.Equal(1, patterns.Selected);
        Assert.True(patterns.TrySelect('t'));
        Assert.Equal(4, patterns.Selected);
        Assert.False(patterns.TrySelect('n'));
        Assert.Equal(4, patterns.Selected);
    }

    [Fact]
    public void UserPatternsStartSolid()
    {
        var patterns = new Td720LinePatterns();
        patterns.TrySelect('x');
        Assert.Equal(new string('1', 200), Walk(patterns, 200));
    }

    [Fact]
    public void TheFinalsEThroughGAreIgnored()
    {
        // 03C7: final AND 7 must be below 5, so e, f and g fall out and the choice stays.
        var patterns = new Td720LinePatterns();
        patterns.TrySelect('c');
        Assert.False(patterns.TrySelect('e'));
        Assert.False(patterns.TrySelect('g'));
        Assert.Equal(3, patterns.Selected);
    }

    [Fact]
    public void NotisBgGridLineIsDottedOnTheScreen()
    {
        // NOTIS-BG's own bytes, as in the captured line chart: the pattern defined with ESC /1;4a,
        // a move, ESC x, then a horizontal line across the whole width. Before the board's
        // patterns were drawn ESC x was ignored and this line was solid (BUGS.md B59).
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { 0x1F, Esc, (byte)'/', (byte)'1', (byte)';', (byte)'4', (byte)'a' });
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x60, 0x20, 0x40 });  // GS, move to (0, 384)   // US first, as NOTIS-BG sends it: the main board drops ESC / otherwise (U93 2718)
        emulator.ProcessData(new byte[] { Esc, (byte)'x' });
        emulator.ProcessData(new byte[] { 0x2C, 0x60, 0x3F, 0x5F, 0x1F });  // draw to (1023, 384), US

        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        int best = 0;
        for (int y = 0; y < surface.Height; y++)
        {
            int lit = 0;
            for (int x = 0; x < surface.Width; x++)
            {
                if (!surface.GetPixel(x, y).IsTransparent) lit++;
            }

            if (lit > best) best = lit;
        }

        // On the board this line is 720 dots: 1 on, then 5 off and 2 on over and over, so 2 dots
        // in every 7 are lit. Spread over 1024 pixels that is about 290.
        Assert.True(best > 250 && best < 340, "the grid line must be dotted, 2 of every 7 lit; lit " + best + " of 1024");
    }
}
