//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.TestServer.App;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The test server's TDV 2200 drawing demo, each page drawn through the real emulator and renderer.
/// </summary>
/// <remarks>
/// Pixels are read from the 1024 x 780 graphics plane (surface row 0 is Tektronix y 779). Each test
/// also saves a rendered PNG, which was looked at.
/// </remarks>
[Collection("Avalonia")]
public class Tdv2200DrawingDemoTests
{
    private static TDV2200Emulator Draw(string picture, string shotName)
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(Encoding.Latin1.GetBytes(picture));
        emulator.Graphics!.Composite();
        using var shot = RenderedScreenshot.Capture(emulator, shotName);
        return emulator;
    }

    private static bool Ink(TDV2200Emulator emulator, int tekX, int tekY)
        => emulator.Graphics!.Output.GetPixel(tekX, 779 - tekY).A != 0;

    [AvaloniaFact]
    public void TheLineStylesPageDrawsSolidAndDashedLines()
    {
        var emulator = Draw(TestServerApp.DemoLineStyles(), "tdv-demo-1-line-styles");

        // The solid line at y 700 has ink everywhere along it; the dotted line at y 590 has gaps.
        int solidGaps = 0;
        int dottedGaps = 0;
        for (int x = 120; x < 900; x++)
        {
            if (!Ink(emulator, x, 700)) solidGaps++;
            if (!Ink(emulator, x, 590)) dottedGaps++;
        }

        Assert.Equal(0, solidGaps);
        Assert.True(dottedGaps > 100, "the dotted line must have gaps, had " + dottedGaps);
    }

    [AvaloniaFact]
    public void TheFilledBoxesPageFillsTheBars()
    {
        var emulator = Draw(TestServerApp.DemoFilledBars(), "tdv-demo-2-filled-boxes");

        // Inside the tallest bar (x 820-910, y 80-720) and in the gap beside it.
        Assert.True(Ink(emulator, 865, 400), "the bar must be filled");
        Assert.False(Ink(emulator, 940, 400), "the gap between the bars must be empty");

        // EVERY bar, not only the last one. Found driving the real window on 10 December 2026:
        // the first ESC " 8 came before any US or GS, the TDV 2200 drops ESC " in its own text
        // (U93 2718), so the first bar stayed empty and "8;120;80;210;260h" was printed as text.
        // Bar i spans x 120 + 140i to 210 + 140i, y 80 to 80 + its height; its middle at y 150
        // is inside every bar.
        for (int i = 0; i < 6; i++)
        {
            Assert.True(Ink(emulator, 165 + (i * 140), 150), "bar " + (i + 1) + " must be filled");
        }

        // And none of the commands may land on the text screen as characters.
        for (int row = 0; row < 25; row++)
        {
            for (int col = 0; col < 80; col++)
            {
                uint code = emulator.Buffer.GetCell(row, col).Codepoint;
                Assert.True(code == 0 || code == ' ', "text screen row " + row + " column " + col + " holds '" + (char)code + "'");
            }
        }
    }

    [AvaloniaFact]
    public void TheBoardDotsPageTouchesAllFourEdges()
    {
        var emulator = Draw(TestServerApp.DemoBoardDots(), "tdv-demo-3-board-dots");

        // Dot (719, 335) is Tektronix (1023, 779): the border reaches the plane's corners.
        Assert.True(Ink(emulator, 1023, 779), "top-right corner");
        Assert.True(Ink(emulator, 0, 0), "bottom-left corner");
        Assert.True(Ink(emulator, 1023, 400), "right edge");
        Assert.True(Ink(emulator, 512, 779), "top edge");
    }

    [AvaloniaFact]
    public void TheCurvePageDrawsTheFigureInsideItsFrame()
    {
        var emulator = Draw(TestServerApp.DemoLissajous(), "tdv-demo-4-curve");

        // t = 0 starts at (892, 390) on the figure; the frame's corner is drawn; the far corner of
        // the plane outside the frame is empty.
        Assert.True(Ink(emulator, 892, 390), "the curve's start");
        Assert.True(Ink(emulator, 112, 40), "the frame");
        Assert.False(Ink(emulator, 1000, 760), "outside the frame");
    }
}
