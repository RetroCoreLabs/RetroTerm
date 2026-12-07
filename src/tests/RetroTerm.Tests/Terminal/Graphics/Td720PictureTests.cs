//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// The TD720 board's own 720 x 336 dot picture, kept by RetroTerm since 7 December 2026 (docs\PLAN.md
/// T7, Ronny's decision): the three dot writers, the board's line walk and the invert writing mode.
/// Every expectation is read in board ROM 067141 (see Td720Picture and TektronixPlotter).
/// </summary>
public class Td720PictureTests
{
    private const int TekWidth = 1024;
    private const int TekHeight = 780;

    private static (NorskDataGraphicsModule Module, GraphicsCompositor Compositor) Build()
    {
        var compositor = new GraphicsCompositor(TekWidth, TekHeight);
        var viewport = new GraphicsViewport(TekWidth, TekHeight, TekWidth, TekHeight,
            logicalYIncreasesUpward: true, preserveAspectRatio: false);
        return (new NorskDataGraphicsModule(compositor, viewport), compositor);
    }

    /// <summary>
    /// Sends GS and then each point as the four Tektronix address bytes: a polyline from the first.
    /// </summary>
    private static void Polyline(NorskDataGraphicsModule module, params int[] xy)
    {
        module.ConsumeVectorByte(0x1D);
        for (int i = 0; i + 1 < xy.Length; i += 2)
        {
            int x = xy[i];
            int y = xy[i + 1];
            module.ConsumeVectorByte((byte)(0x20 | (y >> 5)));
            module.ConsumeVectorByte((byte)(0x60 | (y & 31)));
            module.ConsumeVectorByte((byte)(0x20 | (x >> 5)));
            module.ConsumeVectorByte((byte)(0x40 | (x & 31)));
        }

        module.ConsumeVectorByte(0x1F);
    }

    private static int CountLit(Td720Picture picture)
    {
        int lit = 0;
        for (int y = 0; y < Td720Picture.Height; y++)
        {
            for (int x = 0; x < Td720Picture.Width; x++)
            {
                if (picture.IsLit(x, y)) lit++;
            }
        }

        return lit;
    }

    private static void AssertExactly(Td720Picture picture, params int[] xy)
    {
        for (int i = 0; i < xy.Length; i += 2)
        {
            Assert.True(picture.IsLit(xy[i], xy[i + 1]), "dot " + xy[i] + "," + xy[i + 1] + " is off");
        }

        Assert.Equal(xy.Length / 2, CountLit(picture));
    }

    [Fact]
    public void TheThreeDotWritersDrawEraseAndInvert()
    {
        // 08DD: mode 0 OR (08EC), mode 1 AND with the inverted dot (08E7), mode 2 XOR (08E3).
        var picture = new Td720Picture();
        picture.WriteDot(5, 5);
        Assert.True(picture.IsLit(5, 5));

        picture.SetWritingMode(1);
        picture.WriteDot(5, 5);
        Assert.False(picture.IsLit(5, 5));
        picture.WriteDot(5, 5);
        Assert.False(picture.IsLit(5, 5));

        picture.SetWritingMode(2);
        picture.WriteDot(5, 5);
        Assert.True(picture.IsLit(5, 5));
        picture.WriteDot(5, 5);
        Assert.False(picture.IsLit(5, 5));
    }

    [Fact]
    public void AWritingModeOfThreeOrMoreIsIgnored()
    {
        // 07E9: CP 3; RET NC.
        var picture = new Td720Picture();
        picture.SetWritingMode(2);
        Assert.False(picture.SetWritingMode(3));
        Assert.Equal(2, picture.WritingMode);
    }

    [Fact]
    public void ALineLightsTheDotsTheBoardsWalkLights()
    {
        // 0,0 to 4,2 in dots (ESC "5;1h): x is the longer side, the error starts at 2*2-4 = 0, and
        // an error of 0 steps both ways (08EF tests only the sign), so the second dot is 1,1.
        var (module, _) = Build();
        module.HandleSequence(new[] { 5, 1 }, 'h');
        Polyline(module, 0, 0, 4, 2);

        AssertExactly(module.Picture, 0, 0, 1, 1, 2, 1, 3, 2, 4, 2);
    }

    [Fact]
    public void ALineDrawnRightToLeftLightsTheSameDots()
    {
        // 0811 swaps the ends when the second x is smaller, so the walk always starts at the left.
        var (module, _) = Build();
        module.HandleSequence(new[] { 5, 1 }, 'h');
        Polyline(module, 4, 2, 0, 0);

        AssertExactly(module.Picture, 0, 0, 1, 1, 2, 1, 3, 2, 4, 2);
    }

    [Fact]
    public void ASteepLineWalksAlongY()
    {
        // 0863: y is the longer side when dy is not smaller than dx. 0,0 to 2,5: error 2*2-5 = -1.
        var (module, _) = Build();
        module.HandleSequence(new[] { 5, 1 }, 'h');
        Polyline(module, 0, 0, 2, 5);

        // -1: y only, error 3; 3: both, error -3; -3: y only, error 1; 1: both, error -5; -5: y only.
        AssertExactly(module.Picture, 0, 0, 0, 1, 1, 2, 1, 3, 2, 4, 2, 5);
    }

    [Fact]
    public void InvertTakesALineAwayWhenItIsDrawnAgain()
    {
        // ESC / 2 d: each dot goes through XOR, so the second pass puts every dot back as it was.
        var (module, compositor) = Build();
        module.HandleSlashSequence(new[] { 2 }, 'd');
        Polyline(module, 100, 100, 600, 400);
        Assert.True(CountLit(module.Picture) > 0);

        Polyline(module, 100, 100, 600, 400);
        Assert.Equal(0, CountLit(module.Picture));

        compositor.Composite();
        Assert.False(compositor.HasAnythingToDraw());
    }

    [Fact]
    public void InvertIsNoLongerCountedAsUnhandled()
    {
        var (module, _) = Build();
        module.HandleSlashSequence(new[] { 2 }, 'd');
        Assert.Equal(2, module.Picture.WritingMode);
        Assert.Empty(module.UnhandledSequences);
    }

    [Fact]
    public void AnInvertedFillTurnsADrawnLineOff()
    {
        // The fill (191F) writes through the same dot writer, so in mode 2 it inverts.
        var (module, _) = Build();
        module.HandleSequence(new[] { 5, 1 }, 'h');
        Polyline(module, 10, 20, 20, 20);
        module.HandleSlashSequence(new[] { 2 }, 'd');
        module.HandleSequence(new[] { 8, 10, 19, 20, 21 }, 'h');

        // The 11 line dots went off, the other 22 dots of the 11 x 3 block came on.
        Assert.False(module.Picture.IsLit(15, 20));
        Assert.True(module.Picture.IsLit(15, 19));
        Assert.True(module.Picture.IsLit(15, 21));
        Assert.Equal(22, CountLit(module.Picture));
    }

    [Fact]
    public void ANewColourRepaintsWhatIsAlreadyDrawn()
    {
        // One beam: an amber screen draws amber, including what was drawn before the change.
        var (module, compositor) = Build();
        module.HandleSequence(new[] { 8, 100, 100, 300, 300 }, 'h');
        var amber = new GraphicsColor(255, 176, 0);
        module.DrawColour = amber;

        compositor.Composite();
        GraphicsColor seen = compositor.Output.GetPixel(200, 779 - 200);
        Assert.Equal(amber.R, seen.R);
        Assert.Equal(amber.G, seen.G);
        Assert.Equal(amber.B, seen.B);
    }
}
