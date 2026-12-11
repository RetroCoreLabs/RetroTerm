//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Tektronix window of an XTERM tab (BUGS.md B74). A real xterm shows the Tektronix screen in a
/// window of its own (xterm manual, DESCRIPTION: "each have their own window"); a VT340 has one
/// bitmap for text and picture. Ronny chose the separate window on 11 December 2026.
/// </summary>
[Collection("Avalonia")]
public class TektronixWindowTests
{
    private static readonly byte[] EnterDecTek = { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68 };   // CSI ? 38 h

    // A box round most of the picture, in graph mode, then back to alpha with US.
    private static byte[] Box()
    {
        var o = new List<byte>(EnterDecTek) { 0x1D };
        int[] xs = { 100, 900, 900, 100, 100 };
        int[] ys = { 100, 100, 680, 680, 100 };
        for (int i = 0; i < xs.Length; i++)
        {
            o.Add((byte)(0x20 | (ys[i] >> 5)));
            o.Add((byte)(0x60 | (ys[i] & 31)));
            o.Add((byte)(0x20 | (xs[i] >> 5)));
            o.Add((byte)(0x40 | (xs[i] & 31)));
        }

        o.Add(0x1F);
        return o.ToArray();
    }

    [AvaloniaFact]
    public void AnXtermDrawsTektronixOnAPictureOfItsOwnAndAVt340OnItsScreen()
    {
        var xterm = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        xterm.ProcessData(EnterDecTek);
        Assert.True(xterm.TektronixHasOwnWindow);

        var vt340 = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        vt340.ProcessData(EnterDecTek);
        Assert.False(vt340.TektronixHasOwnWindow);
        Assert.Same(vt340.Graphics, vt340.TektronixGraphics);
    }

    [AvaloniaFact]
    public void EscFfOnAnXtermErasesTheTektronixWindowAndLeavesTheText()
    {
        // xterm: PAGE erases the Tektronix window; the VT window is another window.
        var xterm = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        xterm.ProcessData(System.Text.Encoding.ASCII.GetBytes("HELLO"));
        xterm.ProcessData(EnterDecTek);
        xterm.ProcessData(new byte[] { 0x1B, 0x0C });
        Assert.Equal((uint)'H', xterm.GetBuffer().GetCell(0, 0).Codepoint);

        // VT340: one screen, so the page takes the text too.
        var vt340 = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        vt340.ProcessData(System.Text.Encoding.ASCII.GetBytes("HELLO"));
        vt340.ProcessData(EnterDecTek);
        vt340.ProcessData(new byte[] { 0x1B, 0x0C });
        Assert.NotEqual((uint)'H', vt340.GetBuffer().GetCell(0, 0).Codepoint);
    }

    [AvaloniaFact]
    public void TheXtermTabLeavesThePictureOutAndTheTektronixWindowShowsIt()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        emulator.ProcessData(Box());

        var tab = RenderedScreenshot.Capture(emulator, "xterm-tek-tab-without-picture");
        var window = RenderedScreenshot.Capture(emulator, "xterm-tek-window",
            configureCanvas: c => c.ShowsTektronixWindow = true);

        // The box's top runs along row 3, from about column 15 to 64 (xterm-tek-window.png: the
        // picture keeps the Tektronix shape and is centred, so it does not reach the sides).
        bool windowHasBox = false;
        bool tabHasBox = false;
        for (int row = 2; row < 5; row++)
        {
            for (int col = 30; col < 50; col++)
            {
                windowHasBox |= window.CellHasInk(row, col);
                tabHasBox |= tab.CellHasInk(row, col);
            }
        }

        Assert.True(windowHasBox, "the Tektronix window does not show the box");
        Assert.False(tabHasBox, "the XTERM tab still draws the Tektronix picture under its text");
    }

    [AvaloniaFact]
    public void ATektronixWindowFollowsItsTabAndSendsItsKeysToTheSession()
    {
        var emulator = (TerminalEmulatorBase)EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        using var session = new TerminalSession(emulator, "TektronixWindowTest");
        var control = new TerminalControl();
        control.SetEmulator(emulator);
        var tab = new TabSession(session, control);

        var window = new TektronixWindow(tab);
        var typed = new List<string>();
        window.InputReceived += typed.Add;
        window.Show();
        emulator.ProcessData(Box());
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.Canvas.ShowsTektronixWindow);
        Assert.Contains("Tektronix", window.Title);

        // A key in the window goes to the host like a key in the tab.
        window.Canvas.Focus();
        window.KeyTextInput("a");
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("a", typed);

        window.Close();
        tab.Dispose();
    }

    [AvaloniaFact]
    public void AnXtermTabAsksForItsTektronixWindowOnceWhenItEntersTektronixMode()
    {
        var emulator = EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        int asked = 0;
        canvas.TektronixWindowWanted += () => asked++;

        emulator.ProcessData(Box());
        Dispatcher.UIThread.RunJobs();
        emulator.ProcessData(Box());   // still in the mode: no second ask
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, asked);

        // A VT340 draws on its own screen and never asks.
        var vt340 = EmulatorFactory.CreateEmulator("VT340", 80, 24, 1000);
        var vtCanvas = new TerminalCanvas();
        vtCanvas.SetEmulator(vt340);
        int vtAsked = 0;
        vtCanvas.TektronixWindowWanted += () => vtAsked++;
        vt340.ProcessData(Box());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, vtAsked);
    }

    [AvaloniaFact]
    public void TheTektronixWindowTakesTheTabsColoursWhenTheyChange()
    {
        var emulator = (TerminalEmulatorBase)EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        using var session = new TerminalSession(emulator, "TektronixWindowTheme");
        var control = new TerminalControl();
        control.SetEmulator(emulator);
        var tab = new TabSession(session, control);
        var window = new TektronixWindow(tab) { Width = 900, Height = 700 };
        window.Show();
        emulator.ProcessData(Box());

        // Amber on black, the second theme the rule asks for.
        control.SetTheme(RetroTerm.Desktop.MainWindow.BuildTerminalTheme("#FFB000", "#000000", true, "Amber", null));
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(TektronixWindowTests).Assembly.Location)!,
            "..", "..", "..", "Avalonia", "images", "rendered");
        System.IO.Directory.CreateDirectory(folder);
        using (var file = System.IO.File.Create(System.IO.Path.Combine(folder, "xterm-tek-window-amber.png")))
        {
            frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }

        // The box's lines are amber: red well above blue.
        int w = frame!.PixelSize.Width;
        int h = frame.PixelSize.Height;
        var pixels = new byte[w * h * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new global::Avalonia.PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), pixels.Length, w * 4);
        }
        finally
        {
            handle.Free();
        }

        // Read the channels by the frame's own format: the headless capture is Rgba8888 (measured,
        // 11 December 2026), where byte 0 is red; a Bgra8888 frame has blue first.
        bool rgba = frame.Format == global::Avalonia.Platform.PixelFormat.Rgba8888;
        int red = rgba ? 0 : 2;
        int blue = rgba ? 2 : 0;
        bool amber = false;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            // The line is thin and scaled down, so it is dim (xterm-tek-window-amber.png): test the hue.
            if (pixels[i + red] > 60 && pixels[i + red] > 3 * (pixels[i + blue] + 1))
            {
                amber = true;
                break;
            }
        }

        int best = 0; for (int i = 0; i < pixels.Length; i += 4) { if (pixels[i] + pixels[i + 1] + pixels[i + 2] > pixels[best] + pixels[best + 1] + pixels[best + 2]) { best = i; } }
        Assert.True(amber, $"the Tektronix window did not take the amber theme; brightest {pixels[best]},{pixels[best + 1]},{pixels[best + 2]},{pixels[best + 3]} format {frame.Format}");
        window.Close();
        tab.Dispose();
    }
}
