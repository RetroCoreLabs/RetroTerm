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

    private static (Window Window, TerminalCanvas Canvas, List<byte[]> Sent) Build(TerminalEmulatorBase emulator,
        byte[] start)
    {
        var window = new Window { Width = 1000, Height = 700 };
        var canvas = new TerminalCanvas();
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
        var output = emulator.Graphics!.Output!;
        emulator.MoveTektronixCrosshair(output.Width / 2, output.Height / 2);

        var shot = RenderedScreenshot.Capture(emulator, "dectek-gin-crosshair");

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
        var shot = RenderedScreenshot.Capture(emulator, "dectek-text-four-sizes");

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
