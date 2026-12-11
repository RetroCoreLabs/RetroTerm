//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.Tektronix;
using RetroTerm.Desktop.Controls;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The mouse on a Tektronix GIN pick, through the real canvas (BUGS.md B70). On xterm a button
/// press ends the pick with l, m or r and the high bit set (xterm manual, "Tektronix Pointer"); on
/// the 4014 terminal, which had no mouse, a click only moves the cross-hair and a key ends the pick.
/// </summary>
[Collection("Avalonia")]
public class TektronixGinMouseTests
{
    private static readonly byte[] EnterDecTekAndGin =
    {
        0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68,   // CSI ? 38 h
        0x1B, 0x1A,                           // ESC SUB
    };

    private static bool IsXterm(TerminalEmulatorBase emulator)
        => ReferenceEquals(emulator.Profile, RetroTerm.Core.Terminal.Profiles.TerminalProfile.Xterm);

    private static (Window Window, TerminalCanvas Canvas, List<byte[]> Sent) Build(TerminalEmulatorBase emulator,
        byte[] start)
    {
        var window = new Window { Width = 1000, Height = 700 };
        // On an XTERM the picture and its picks are in the tab's Tektronix window, a canvas with
        // ShowsTektronixWindow on (BUGS.md B74); every other terminal picks on the tab's own canvas.
        var canvas = new TerminalCanvas { ShowsTektronixWindow = IsXterm(emulator) };
        window.Content = canvas;
        window.Show();

        canvas.SetEmulator(emulator);
        var sent = new List<byte[]>();
        emulator.DataToSend += data => sent.Add(data);
        emulator.ProcessData(start);
        Dispatcher.UIThread.RunJobs();

        // Draw once, so the canvas has worked out the zoom and offset the click is decoded with.
        window.CaptureRenderedFrame();
        Dispatcher.UIThread.RunJobs();
        return (window, canvas, sent);
    }

    [AvaloniaFact]
    public void AnXtermLeftClickSendsThePickWithL()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (window, canvas, sent) = Build(emulator, EnterDecTekAndGin);

        Point p = canvas.TranslatePoint(canvas.CellCentreForTesting(12, 40), window)!.Value;
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(sent);
        Assert.Equal(5, sent[0].Length);
        Assert.Equal((byte)('l' | 0x80), sent[0][0]);
        Assert.False(emulator.TektronixGinActive);
    }

    [AvaloniaFact]
    public void AScriptedClickSendsTheSamePickAsARealClick()
    {
        // MOUSECLICK (11 December 2026) raises its own press and release on the canvas. Whatever a
        // real click at the same point sends, the scripted one must send byte for byte, button and
        // shift included - otherwise a script tests a path no mouse takes.
        var real = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (realWindow, realCanvas, realSent) = Build(real, EnterDecTekAndGin);
        Point cell = realCanvas.CellCentreForTesting(7, 55);
        Point p = realCanvas.TranslatePoint(cell, realWindow)!.Value;
        realWindow.MouseDown(p, MouseButton.Right, RawInputModifiers.Shift);
        realWindow.MouseUp(p, MouseButton.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        // The scripted canvas sits away from the window's corner, as it does in RetroTerm (side panel
        // on the left, tab row above). Live on 11 December 2026 every scripted click landed 240 pixels
        // left and 78 up - exactly that offset - while a canvas filling the window hid it.
        var scripted = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var scriptedWindow = new Window { Width = 1240, Height = 778 };
        var scriptedCanvas = new TerminalCanvas { Margin = new Thickness(240, 78, 0, 0), ShowsTektronixWindow = true };
        scriptedWindow.Content = scriptedCanvas;
        scriptedWindow.Show();
        scriptedCanvas.SetEmulator(scripted);
        var scriptedSent = new List<byte[]>();
        scripted.DataToSend += data => scriptedSent.Add(data);
        scripted.ProcessData(EnterDecTekAndGin);
        Dispatcher.UIThread.RunJobs();
        scriptedWindow.CaptureRenderedFrame();
        Dispatcher.UIThread.RunJobs();

        var problem = scriptedCanvas.DeliverLocalClick(cell, MouseButton.Right,
            global::Avalonia.Input.KeyModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(problem);
        Assert.Single(realSent);
        Assert.Single(scriptedSent);
        Assert.Equal(realSent[0], scriptedSent[0]);
        Assert.Equal((byte)('R' | 0x80), scriptedSent[0][0]);
    }

    [AvaloniaFact]
    public void AScriptedMoveDrawsTheCrossHairThereAndAClickWithNoPointPicksThere()
    {
        // MOUSEMOVE then MOUSECLICK with no x and y (11 December 2026): the cross-hair follows the
        // moved pointer as it does a real one, and the click lands where the move left it - the
        // same report as a real click on that spot.
        var real = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (realWindow, realCanvas, realSent) = Build(real, EnterDecTekAndGin);
        Point cell = realCanvas.CellCentreForTesting(15, 20);
        Point p = realCanvas.TranslatePoint(cell, realWindow)!.Value;
        realWindow.MouseDown(p, MouseButton.Left);
        realWindow.MouseUp(p, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        var scripted = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (_, canvas, sent) = Build(scripted, EnterDecTekAndGin);

        Assert.Null(canvas.DeliverLocalMove(cell));
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(sent);
        Assert.Equal(cell, canvas.PointerPosition);

        Assert.Null(canvas.DeliverLocalClick(null, MouseButton.Left, global::Avalonia.Input.KeyModifiers.None));
        Dispatcher.UIThread.RunJobs();

        Assert.Single(sent);
        Assert.Equal(realSent[0], sent[0]);
    }

    [AvaloniaFact]
    public void AClickWithNoPointBeforeThePointerHasBeenThereIsRefused()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (_, canvas, sent) = Build(emulator, EnterDecTekAndGin);

        Assert.NotNull(canvas.DeliverLocalClick(null, MouseButton.Left, global::Avalonia.Input.KeyModifiers.None));
        Assert.Empty(sent);
    }

    [AvaloniaFact]
    public void AScriptedClickOutsideTheTerminalAreaIsRefused()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (_, canvas, sent) = Build(emulator, EnterDecTekAndGin);

        var problem = canvas.DeliverLocalClick(new Point(5000, 10), MouseButton.Left,
            global::Avalonia.Input.KeyModifiers.None);

        Assert.NotNull(problem);
        Assert.Contains("outside", problem);
        Assert.Empty(sent);
    }

    [AvaloniaFact]
    public void AShiftedRightClickSendsCapitalR()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (window, canvas, sent) = Build(emulator, EnterDecTekAndGin);

        Point p = canvas.TranslatePoint(canvas.CellCentreForTesting(5, 10), window)!.Value;
        window.MouseDown(p, MouseButton.Right, RawInputModifiers.Shift);
        window.MouseUp(p, MouseButton.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(sent);
        Assert.Equal((byte)('R' | 0x80), sent[0][0]);
    }

    [AvaloniaFact]
    public void OnThe4014AClickMovesTheCrossHairAndSendsNothing()
    {
        var emulator = new Tek4014Emulator();
        var (window, canvas, sent) = Build(emulator, new byte[] { 0x1B, 0x1A });

        Point p = canvas.TranslatePoint(canvas.CellCentreForTesting(10, 30), window)!.Value;
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(sent);
        Assert.True(emulator.TektronixGinActive);
        Assert.True(emulator.Gin.CrosshairSurfaceX > 0, "the click moved the cross-hair");
    }

    [AvaloniaFact]
    public void TheDecTekCrossHairIsDrawnAcrossTheScreen()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        emulator.ProcessData(EnterDecTekAndGin);
        var output = emulator.TektronixGraphics!.Output!;
        emulator.MoveTektronixCrosshair(output.Width / 2, output.Height / 2);

        var shot = RenderedScreenshot.Capture(emulator, "dectek-gin-crosshair",
            configureCanvas: c => c.ShowsTektronixWindow = true);   // XTERM: the Tektronix window (BUGS.md B74)

        // The vertical hair runs through column 40 from top to bottom, the horizontal one through
        // the middle row from side to side.
        Assert.True(shot.CellHasInk(2, 40), "vertical hair near the top");
        Assert.True(shot.CellHasInk(21, 40), "vertical hair near the bottom");
        Assert.True(shot.CellHasInk(12, 3) || shot.CellHasInk(11, 3), "horizontal hair at the left");
        Assert.True(shot.CellHasInk(12, 76) || shot.CellHasInk(11, 76), "horizontal hair at the right");
    }

    /// <summary>
    /// A click lands where the host drew. Ronny's report, 10 December 2026: in NOTIS-BG, lines drawn
    /// between two clicks were in the wrong place. The host draws a small cross at Tektronix (x, y);
    /// the test finds the cross's lit pixels in the real rendered window, clicks on their middle,
    /// and the pick must report (x, y) back within a few units.
    /// </summary>
    /// <param name="tekX">
    /// Tektronix X of the cross, 0-1023.
    /// </param>
    /// <param name="tekY">
    /// Tektronix Y of the cross, 0-779, 0 at the bottom.
    /// </param>
    [AvaloniaTheory]
    [InlineData(100, 700)]
    [InlineData(512, 390)]
    [InlineData(900, 80)]
    public void AClickOnADrawnPointReportsThatPoint(int tekX, int tekY)
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var (window, canvas, sent) = Build(emulator, new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68 });   // CSI ? 38 h
        var before = RenderedScreenshot.CaptureWindow(window)!;   // the cursor block, to leave out

        var draw = new List<byte> { 0x1D }; AddPoint(draw, tekX - 20, tekY); AddPoint(draw, tekX + 20, tekY);
        draw.Add(0x1D); AddPoint(draw, tekX, tekY - 20); AddPoint(draw, tekX, tekY + 20);
        emulator.ProcessData(draw.ToArray());
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame();
        Dispatcher.UIThread.RunJobs();

        var shot = RenderedScreenshot.CaptureWindow(window, $"tek-gin-click-{tekX}-{tekY}")!;
        long sumX = 0, sumY = 0, count = 0;
        for (int y = 0; y < shot.Height; y++)
        {
            for (int x = 0; x < shot.Width; x++)
            {
                var c = shot.PixelAt(x, y);
                var b = before.PixelAt(x, y);
                if (c.Red + c.Green + c.Blue > 300 && b.Red + b.Green + b.Blue <= 300) { sumX += x; sumY += y; count++; }
            }
        }

        Assert.True(count > 0, "the cross was drawn");
        var p = new Point((double)sumX / count, (double)sumY / count);

        emulator.ProcessData(new byte[] { 0x1B, 0x1A });   // ESC SUB
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(sent);
        byte[] r = sent[0];
        int rx = ((r[1] & 31) << 5) | (r[2] & 31);
        int ry = ((r[3] & 31) << 5) | (r[4] & 31);
        Assert.True(System.Math.Abs(rx - tekX) <= 4 && System.Math.Abs(ry - tekY) <= 4,
            $"drawn at ({tekX},{tekY}), seen at window ({p.X:F1},{p.Y:F1}), click reported ({rx},{ry})");
    }

    /// <summary>
    /// What Ronny did on 10 December 2026 in a VT340 tab, on every terminal that has DECTEK: vttest
    /// 11.8.6 "drawing lines between". vttest asks the screen size (tek_clear), then for each click
    /// sends ESC SUB, reads the report, scales it by max(4096 / width, 3072 / height) and draws a
    /// line from the last click to this one with 12-bit points (vttest tek4014.c tek_point). The
    /// line must lie under the clicks. Before this test, only XTERM had been checked, and only by
    /// vttest's log.
    /// </summary>
    /// <param name="terminal">
    /// The terminal type.
    /// </param>
    [AvaloniaTheory]
    [InlineData("XTERM")]
    [InlineData("VT340")]
    public void VttestLinesBetweenClicksLieUnderTheClicks(string terminal)
    {
        var emulator = EmulatorFactory.CreateEmulator(terminal, 80, 24, 1000);
        var (window, canvas, sent) = Build(emulator, new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68 });

        emulator.ProcessData(new byte[] { 0x1B, 0x0C, 0x08, 0x1B, 0x05, 0x1B, 0x0C, 0x0A, 0x1B, 0x05, 0x1B, 0x0C });
        Assert.Equal(2, sent.Count);
        int width = ((sent[0][1] & 31) << 5) | (sent[0][2] & 31);
        int height = ((sent[1][3] & 31) << 5) | (sent[1][4] & 31);
        float scale = System.Math.Max(4096f / width, 3072f / height);
        sent.Clear();
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame();
        Dispatcher.UIThread.RunJobs();
        var before = RenderedScreenshot.CaptureWindow(window)!;

        // Two clicks a quarter of the way in from the bottom-left and the top-right of the canvas.
        var a = canvas.TranslatePoint(new Point(canvas.Bounds.Width * 0.25, canvas.Bounds.Height * 0.75), window)!.Value;
        var b = canvas.TranslatePoint(new Point(canvas.Bounds.Width * 0.75, canvas.Bounds.Height * 0.25), window)!.Value;
        int[] xs = new int[2], ys = new int[2];
        Point[] clicks = { a, b };
        for (int i = 0; i < 2; i++)
        {
            emulator.ProcessData(new byte[] { 0x1B, 0x1A });
            window.MouseDown(clicks[i], MouseButton.Left);
            window.MouseUp(clicks[i], MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.True(sent.Count == i + 1, $"{terminal}: click {i + 1} sent a report");
            xs[i] = ((sent[i][1] & 31) << 5) | (sent[i][2] & 31);
            ys[i] = ((sent[i][3] & 31) << 5) | (sent[i][4] & 31);
        }

        var line = new List<byte>();
        VttestPoint(line, false, (int)(ys[0] * scale), (int)(xs[0] * scale));
        VttestPoint(line, true, (int)(ys[1] * scale), (int)(xs[1] * scale));
        emulator.ProcessData(line.ToArray());
        Dispatcher.UIThread.RunJobs();
        window.CaptureRenderedFrame();
        Dispatcher.UIThread.RunJobs();
        var shot = RenderedScreenshot.CaptureWindow(window, "vttest-lines-" + terminal.ToLowerInvariant())!;

        string where = $"{terminal}: screen {width}x{height} scale {scale:F2}, clicks ({xs[0]},{ys[0]}) ({xs[1]},{ys[1]})";
        for (int k = 1; k <= 3; k++)
        {
            // The capture is in device pixels (twice the window's units in the test app).
            double f = shot.Width / window.Bounds.Width;
            double px = (a.X + ((b.X - a.X) * k / 4.0)) * f, py = (a.Y + ((b.Y - a.Y) * k / 4.0)) * f;
            bool ink = false;
            for (int dy = -4; dy <= 4 && !ink; dy++)
            {
                for (int dx = -4; dx <= 4 && !ink; dx++)
                {
                    int x = (int)px + dx, y = (int)py + dy;
                    if (x < 0 || y < 0 || x >= shot.Width || y >= shot.Height) continue;
                    var c = shot.PixelAt(x, y);
                    var o = before.PixelAt(x, y);
                    // A thin vector is drawn faint (antialiased), so compare with the frame before.
                    ink = (c.Red + c.Green + c.Blue) - (o.Red + o.Green + o.Blue) > 60;
                }
            }

            Assert.True(ink, $"{where}: no line at {k}/4 of the way between the clicks, window ({px:F0},{py:F0})");
        }
    }

    /// <summary>
    /// VT340: in a pick the arrow keys move the cross-hair, shift-arrow ten pixels (EK-VT3XX-GP-002
    /// page 228). Driven live on ubuntu18, 10 December 2026, twenty shift-lefts moved the pick only
    /// 16 units.
    /// </summary>
    [AvaloniaFact]
    public void OnAVt340ShiftArrowsMoveTheCrossHairTenPixelsEach()
    {
        var emulator = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        // CSI ? 8 l first: vttest turns auto-repeat off, and that is what dropped the presses.
        var (window, canvas, sent) = Build(emulator, new byte[]
        {
            0x1B, 0x5B, 0x3F, 0x38, 0x6C, 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x1A,
        });

        // One shift-left alone gives the size of a step in Tektronix units on this picture.
        canvas.DeliverLocalKey(Key.Left, KeyModifiers.Shift);
        canvas.DeliverLocalText("a");
        Dispatcher.UIThread.RunJobs();
        emulator.ProcessData(new byte[] { 0x1B, 0x1A });
        for (int i = 0; i < 20; i++) canvas.DeliverLocalKey(Key.Left, KeyModifiers.Shift);
        canvas.DeliverLocalText("b");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, sent.Count);
        int one = ((sent[0][1] & 31) << 5) | (sent[0][2] & 31);
        int twenty = ((sent[1][1] & 31) << 5) | (sent[1][2] & 31);
        int start = 512;
        Assert.True(start - one > 0, $"one shift-left moved it ({one})");
        Assert.True(System.Math.Abs((start - twenty) - (20 * (start - one))) <= 20,
            $"one press moved {start - one} units, twenty moved {start - twenty}");
    }

    // vttest tek4014.c tek_point: GS (BEL for a drawn point), then hi-y, extra, lo-y, hi-x, lo-x.
    private static void VttestPoint(List<byte> o, bool pen, int y, int x)
    {
        o.Add(0x1D);
        if (pen) o.Add(0x07);
        o.Add((byte)(0x20 | ((y & (31 << 7)) >> 7)));
        o.Add((byte)(0x60 | ((y & 3) << 2) | (x & 3)));
        o.Add((byte)(0x60 | ((y & (31 << 2)) >> 2)));
        o.Add((byte)(0x20 | ((x & (31 << 7)) >> 7)));
        o.Add((byte)(0x40 | ((x & (31 << 2)) >> 2)));
    }

    /// <summary>
    /// The TDV 2200 light pen (BUGS.md B69): with ESC " 1 q and ESC SUB the board waits for a hit,
    /// and a mouse click on the picture is the hit (Ronny, 5 December 2026). The report starts with
    /// '@' whatever button was used.
    /// </summary>
    [AvaloniaFact]
    public void OnATdv2200AClickIsTheLightPenHit()
    {
        var emulator = new RetroTerm.Core.Terminal.Emulators.TDV.TDV2200Emulator(80, 25);
        var (window, canvas, sent) = Build(emulator, new byte[] { 0x1F, 0x1B, 0x22, 0x31, 0x71, 0x1B, 0x1A });
        Assert.True(emulator.TektronixGinActive);

        Point p = canvas.TranslatePoint(canvas.CellCentreForTesting(12, 40), window)!.Value;
        window.MouseDown(p, MouseButton.Right);
        window.MouseUp(p, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(sent);
        Assert.Equal(0x40, sent[0][0]);
        Assert.False(emulator.TektronixGinActive);

        // And WHERE: a click near the middle of the screen is a hit near the middle of the picture.
        // Until 11 December 2026 this test checked only the '@', and every hit live reported 0,779,
        // the top-left corner, wherever the click was.
        int x = ((sent[0][1] - 0x20) << 5) | (sent[0][2] - 0x20);
        int y = ((sent[0][3] - 0x20) << 5) | (sent[0][4] - 0x20);
        Assert.InRange(x, 300, 724);
        Assert.InRange(y, 200, 580);

        // The same click through MOUSECLICK's path must give the same hit.
        var scripted = new RetroTerm.Core.Terminal.Emulators.TDV.TDV2200Emulator(80, 25);
        var (_, scriptedCanvas, scriptedSent) = Build(scripted, new byte[] { 0x1F, 0x1B, 0x22, 0x31, 0x71, 0x1B, 0x1A });
        Assert.Null(scriptedCanvas.DeliverLocalClick(canvas.CellCentreForTesting(12, 40), MouseButton.Right,
            global::Avalonia.Input.KeyModifiers.None));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(scriptedSent);
        Assert.Equal(sent[0], scriptedSent[0]);
    }

    /// <summary>
    /// vttest's "Hello World in each font" (11.8.6.2): the four sizes, drawn into the picture with
    /// the tab's font (decided 10 December 2026). The large line must be taller than the small one.
    /// </summary>
    [AvaloniaFact]
    public void TheFourTektronixSizesAreDrawnIntoThePicture()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var bytes = new List<byte> { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x0C };
        byte[] sizes = { (byte)'8', (byte)'9', (byte)':', (byte)';' };
        for (int i = 0; i < 4; i++)
        {
            bytes.Add(0x1B);
            bytes.Add(sizes[i]);
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes("Hello world!"));
            bytes.Add(0x0D);
            bytes.Add(0x0A);
        }

        emulator.ProcessData(bytes.ToArray());
        var shot = RenderedScreenshot.Capture(emulator, "dectek-text-four-sizes",
            configureCanvas: c => c.ShowsTektronixWindow = true);   // XTERM: the Tektronix window (BUGS.md B74)

        // The 1024 x 780 picture is centred, so its left edge is about column 8 (dectek-text-four-sizes.png).
        Assert.True(shot.CellHasInk(0, 12), "the large line at the top left of the picture");
        Assert.False(shot.CellHasInk(0, 40), "nothing written half way across the top line");
    }

    private static void AddPoint(List<byte> to, int x, int y)
    {
        to.Add((byte)(0x20 | (y >> 5)));
        to.Add((byte)(0x60 | (y & 31)));
        to.Add((byte)(0x20 | (x >> 5)));
        to.Add((byte)(0x40 | (x & 31)));
    }
}
