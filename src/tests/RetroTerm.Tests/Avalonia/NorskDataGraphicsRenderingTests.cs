//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// ND graphics end to end: bytes from a host reach real pixels on the real renderer.
///
/// Everything before this was headless Core work — surfaces, a transform, planes, a compositor, a
/// protocol module — none of which put anything on a screen. This is the first test that drives the
/// whole path: <c>ESC "</c> arrives, the parser's ND ground mode tokenises it, the module draws on
/// its plane, the compositor flattens, and TerminalRenderer blits the result over the text it drew.
///
/// It is also the first place the wiring can be wrong in ways Core tests cannot see: a profile that
/// never switched the ground mode on, an emulator that never composited, a renderer that never
/// looked.
/// </summary>
[Collection("Avalonia")]
public class NorskDataGraphicsRenderingTests
{
    private static void Feed(TDV2200Emulator emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    [AvaloniaFact]
    public void ATdv2200HasGraphicsAndAVt100DoesNot()
    {
        // Null for every text-only profile, which is most of them. The renderer checks and skips
        // the whole blit, so a VT100 pays nothing for a plane it will never use.
        var nd = new TDV2200Emulator(20, 4);
        var vt = new RetroTerm.Core.Terminal.Emulators.VT100Emulator(20, 4);

        Assert.NotNull(nd.Graphics);
        Assert.NotNull(nd.GraphicsModule);
        Assert.Null(vt.Graphics);
    }

    [AvaloniaFact]
    public void TheGroundModeIsOnForATdv2200()
    {
        // A TDV2200 IS the ND graphic terminal, so ESC " must tokenise as an ND sequence here even
        // though the parser's default - correctly - reads it as an ordinary escape.
        var emulator = new TDV2200Emulator(20, 4);

        Feed(emulator, "\u001b\"17h");

        Assert.True(emulator.GraphicsModule!.GraphicsDisplayed);
    }

    [AvaloniaFact]
    public void NothingIsDrawnUntilAHostAsksForIt()
    {
        // The guard that matters for every existing session: a terminal that has never seen a
        // graphics command must look exactly as it did before graphics existed.
        var emulator = new TDV2200Emulator(20, 4);
        Feed(emulator, "TEXT");

        Assert.False(emulator.Graphics!.HasAnythingToDraw());

        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-text-only");
        Assert.True(shot.CellHasInk(0, 0), "the text must still be drawn");
    }

    [AvaloniaFact]
    public void ARectangleFromTheHostReachesTheScreen()
    {
        // THE end-to-end test. ESC "17h shows the plane, ESC "8;...h fills a rectangle across the
        // bottom-left of the terminal's own space, and it has to appear on screen.
        var emulator = new TDV2200Emulator(20, 4);
        // US first, as an ND host sends it: without it the main board keeps the text and drops
        // ESC " (main board ROM U93 2718).
        Feed(emulator, "\u001f\u001b\"17h");
        Feed(emulator, "\u001b\"8;0;0;511;389h");

        Assert.True(emulator.Graphics!.HasAnythingToDraw());

        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-rectangle");

        // The rectangle covers the left half and bottom half of the ND space. The Y flip means
        // "bottom" of that space is the BOTTOM of the screen.
        int width = shot.Width;
        int height = shot.Height;

        var insideRectangle = shot.PixelAt(width / 4, height * 3 / 4);
        var outsideRectangle = shot.PixelAt(width * 3 / 4, height / 4);

        Assert.False(insideRectangle == outsideRectangle,
            "the filled rectangle must not look the same as the empty part of the screen");
    }

    [AvaloniaFact]
    public void ADrawingShowsWithoutModeSeventeenAndStaysAfter17l()
    {
        // The TD720 board's picture is always on screen; ESC "17l only sets the report end bytes
        // (ROM 03EB). Ronny, 5 December 2026: ESC "17h only answers.
        // One emulator per picture: a capture shows the last published frame, so taking several
        // from one emulator can show a stale picture.
        var drawnEmulator = new TDV2200Emulator(20, 4);
        Feed(drawnEmulator, "\u001f\u001b\"8;0;0;511;389h");   // US first (U93 2718)
        using var drawn = RenderedScreenshot.Capture(drawnEmulator, "nd-graphics-always-shown");

        // Inside the rectangle (bottom-left) and outside it (top-right), as in the rectangle test.
        Assert.False(drawn.PixelAt(drawn.Width / 4, drawn.Height * 3 / 4)
                == drawn.PixelAt(drawn.Width * 3 / 4, drawn.Height / 4),
            "a drawing must show without any mode 17");

        var afterEmulator = new TDV2200Emulator(20, 4);
        Feed(afterEmulator, "\u001f\u001b\"8;0;0;511;389h");
        Feed(afterEmulator, "\u001b\"17l");
        using var after = RenderedScreenshot.Capture(afterEmulator, null);

        Assert.Equal(0.0, after.FractionDifferentFrom(drawn));
    }

    [AvaloniaFact]
    public void TextAndPictureAreShownTogether()
    {
        // Ronny, 5 December 2026: text and graphics are overlaid on the TDV 2200. A rectangle in the
        // top-right of the ND space, nowhere near the text in the top-left cell: both must show.
        var emulator = new TDV2200Emulator(20, 4);
        Feed(emulator, "TEXT");
        Feed(emulator, "\u001f\u001b\"8;600;500;1023;779h\u0018");   // US first, CAN after (U93 2718)
        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-text-overlaid");
        Assert.True(shot.CellHasInk(0, 0), "the text must show beside the picture");
        Assert.True(emulator.Graphics!.HasAnythingToDraw());
    }

    [AvaloniaFact]
    public void EscFfErasesTheTextScreenAndThePicture()
    {
        // Shared case A with RetroCore: the board's 84h makes the main board home the cursor and
        // erase the whole text screen (U32 9754), and the board erases its picture (07A6).
        var emulator = new TDV2200Emulator(20, 4);
        Feed(emulator, "FORM\u000d\u000aMORE");
        Feed(emulator, "\u001b\"8;600;500;1023;779h");
        Feed(emulator, "\u001f\u001b\u000c");
        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-esc-ff-erases-both");
        Assert.False(shot.CellHasInk(0, 0), "row 0 must be erased");
        Assert.False(shot.CellHasInk(1, 0), "row 1 must be erased");
        Assert.False(emulator.Graphics!.HasAnythingToDraw(), "the picture must be erased");
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(0, emulator.Cursor.Column);
    }

    [AvaloniaFact]
    public void TextWrittenAfterTheEraseShowsOverTheChart()
    {
        // Shared case B: after US ESC FF, a vector, then text: both are shown.
        var emulator = new TDV2200Emulator(20, 4);
        Feed(emulator, "\u001f\u001b\u000c");
        Feed(emulator, "\u001d,p @,p?H\u001f\u0018");
        Feed(emulator, "\u001b[HLABEL");
        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-label-over-chart");
        Assert.True(emulator.Graphics!.HasAnythingToDraw(), "the line must be drawn");
        Assert.True(shot.CellHasInk(0, 0), "the label must show");
    }

    [AvaloniaFact]
    public void ClearingGraphicMemoryLeavesTheTextAlone()
    {
        var emulator = new TDV2200Emulator(20, 4);
        Feed(emulator, "TEXT");
        Feed(emulator, "\u001b\"17h");
        Feed(emulator, "\u001b\"8;0;0;1023;779h");
        Feed(emulator, "\u001b\"9h");

        Assert.False(emulator.Graphics!.HasAnythingToDraw());

        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-cleared");
        Assert.True(shot.CellHasInk(0, 0), "clearing graphic memory must not erase the text");
    }

    [AvaloniaFact]
    public void TheLiveDrawingFromTheReleaseTestHasNoDarkStripe()
    {
        // The bytes a test host sent to the published build on 5 December 2026: a box outline,
        // a filled square, ESC "17l, then text. The live window showed a dark stripe across the
        // filled square and a gap in the box's left side.
        var emulator = new TDV2200Emulator(80, 25);
        Feed(emulator, "\u001b\"17h\u001b\u0005\u001b\"13;10l\u001b\u0005");
        Feed(emulator, BoxOutline());
        Feed(emulator, "\u001b\"8;200;200;400;400h\u001b\"17lTEXT UNDER GRAPHICS\u001b\u0005");

        using var shot = RenderedScreenshot.Capture(emulator, "nd-graphics-live-drawing");

        // The cause: the renderer cut the hole for the text in row 21 with the 800 x 480 plane's
        // 10 x 19 cell, so on this 1024 x 780 picture it landed at x 70-260, y 361-380 (ND units).
        // Both points below sit in that wrong hole and are drawn: one inside the filled square,
        // one on the box's left side.
        Assert.Equal(PixelAtNd(shot, 300, 300), PixelAtNd(shot, 220, 372));
        Assert.Equal(PixelAtNd(shot, 100, 300), PixelAtNd(shot, 100, 372));
        Assert.NotEqual(PixelAtNd(shot, 600, 372), PixelAtNd(shot, 220, 372));

        // The second defect from the same live test: the picture (1024 x 780) is shown smaller
        // than it is (640 x 350 here), and sampling dropped whole rows of dots, so the box's
        // bottom edge (one dot thick at y 100) vanished. Every edge of the box must show.
        Assert.True(RowHasInk(shot, 100, 500), "the box's bottom edge (y 100) must be on screen");
        Assert.True(RowHasInk(shot, 600, 500), "the box's top edge (y 600) must be on screen");
        Assert.True(ColumnHasInk(shot, 100, 450), "the box's left edge (x 100) must be on screen");
        Assert.True(ColumnHasInk(shot, 900, 450), "the box's right edge (x 900) must be on screen");

        // Text and graphics are two pictures overlaid on the TDV 2200 (Ronny, 5 December 2026):
        // the text printed over the bottom edge must not cut it away. x 200 is under "TEXT".
        Assert.True(RowHasInk(shot, 100, 200), "the bottom edge must show under the printed text");
    }

    // A point in the terminal's own space (1024 x 780, y up) as a pixel of the rendered picture.
    private static SkiaSharp.SKColor PixelAtNd(RenderedScreenshot shot, int x, int y)
        => shot.PixelAt(x * shot.Width / 1024, (779 - y) * shot.Height / 780);

    // True when the rendered picture has the line's colour within two screen pixels of ND row y,
    // at ND column x. A one-dot line lands on one screen row, which one depends on rounding.
    private static bool RowHasInk(RenderedScreenshot shot, int y, int x)
    {
        var background = PixelAtNd(shot, 600, 700);
        int px = x * shot.Width / 1024;
        int py = (779 - y) * shot.Height / 780;
        for (int dy = -2; dy <= 2; dy++)
        {
            int yy = py + dy;
            if (yy < 0 || yy >= shot.Height) continue;
            if (shot.PixelAt(px, yy) != background) return true;
        }

        return false;
    }

    private static bool ColumnHasInk(RenderedScreenshot shot, int x, int y)
    {
        var background = PixelAtNd(shot, 600, 700);
        int px = x * shot.Width / 1024;
        int py = (779 - y) * shot.Height / 780;
        for (int dx = -2; dx <= 2; dx++)
        {
            int xx = px + dx;
            if (xx < 0 || xx >= shot.Width) continue;
            if (shot.PixelAt(xx, py) != background) return true;
        }

        return false;
    }

    private static string BoxOutline()
    {
        int[] xs = { 100, 900, 900, 100, 100 };
        int[] ys = { 100, 100, 600, 600, 100 };
        var sb = new StringBuilder();
        sb.Append('\u001d');
        for (int i = 0; i < xs.Length; i++)
        {
            sb.Append((char)(0x20 | (ys[i] >> 5)));
            sb.Append((char)(0x60 | (ys[i] & 31)));
            sb.Append((char)(0x20 | (xs[i] >> 5)));
            sb.Append((char)(0x40 | (xs[i] & 31)));
        }
        sb.Append('\u001f');
        return sb.ToString();
    }
}
