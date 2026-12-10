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
}
