//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;
using RetroTerm.TestServer.App;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The three captured NOTIS-BG charts, played through the real emulator and the real renderer in
/// bursts as they arrive from the host, with the time of each step written to the test output.
/// </summary>
/// <remarks>
/// <para><b>What is measured</b></para>
/// For each burst: the emulator's ProcessData (parsing, drawing the vectors, one picture rebuild),
/// then one repaint of the real TerminalCanvas into a bitmap, the same Render call the window makes.
/// The bursts are 256 bytes; NOTIS-BG's real bursts were 140 to 280 bytes (median of the captured
/// runs, 5 December 2026).
///
/// <para><b>No speed is asserted</b></para>
/// A test that passes only because the machine is fast is a test that passes for the wrong reason.
/// The numbers are written out for a person to read; what is asserted is that each chart draws.
/// The final picture of each chart is saved as a PNG to compare with the screenshots ndinsight took
/// of RetroTerm's own window.
/// </remarks>
[Collection("Avalonia")]
public class NotisChartRenderSpeedTests
{
    private const int BurstSize = 256;

    private readonly ITestOutputHelper _output;

    public NotisChartRenderSpeedTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [AvaloniaFact]
    public void ARepaintAfterMoreVectorsShowsThemOnTheSameCanvas()
    {
        // The renderer skips copying the picture when it has not been rebuilt since the last
        // repaint. This proves the skip never keeps an old picture: one canvas, repainted, then a
        // line drawn in the empty right half and repainted again; the line must be there.
        var emulator = new TDV2200Emulator(80, 25);
        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        var size = new Size(1346, 698);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));
        using var target = new RenderTargetBitmap(new PixelSize(1346, 698), new Vector(96, 96));

        // A box in the left half (Tektronix 100..400 x 100..600), repainted twice.
        emulator.ProcessData(new byte[] { 0x1D, 0x23, 0x63, 0x23, 0x44, 0x23, 0x63, 0x2C, 0x50, 0x32, 0x78, 0x2C, 0x50, 0x1F });
        target.Render(canvas);
        canvas.InvalidateVisual();
        target.Render(canvas);
        int before = InkInRightHalf(target);

        // A long horizontal line across the right half (Tektronix 600..1000 at y 390).
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x66, 0x32, 0x58, 0x2C, 0x66, 0x3F, 0x48, 0x1F });
        canvas.InvalidateVisual();
        target.Render(canvas);
        int after = InkInRightHalf(target);

        Assert.True(after > before + 100, $"the new line must show: lit pixels in the right half {before} then {after}");
    }

    private static int InkInRightHalf(RenderTargetBitmap target)
    {
        using var stream = new System.IO.MemoryStream();
        target.Save(stream, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SkiaSharp.SKBitmap.Decode(stream);
        int lit = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = bitmap.Width * 5 / 8; x < bitmap.Width * 15 / 16; x++)
            {
                if (bitmap.GetPixel(x, y).Green > 128) lit++;
            }
        }

        return lit;
    }

    [AvaloniaTheory]
    [InlineData(TestServerApp.NotisChartResource, "notis-column")]
    [InlineData(TestServerApp.NotisPieResource, "notis-pie")]
    [InlineData(TestServerApp.NotisLineResource, "notis-line")]
    public void TheChartIsPlayedBurstByBurstAndTimed(string resource, string name)
    {
        byte[]? chart = TestServerApp.LoadNotisChart(resource);
        Assert.NotNull(chart);

        var emulator = new TDV2200Emulator(80, 25);
        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        var font = emulator.CreateFontRenderer();
        int width = (int)Math.Round(font.GetCharWidth() * 80);
        int height = (int)Math.Round(font.GetCharHeight() * 25);
        var size = new Size(width, height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));
        using var target = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));

        // One warm-up repaint, so the first measured one does not carry the setup.
        target.Render(canvas);

        var step = new Stopwatch();
        double processTotal = 0;
        double renderTotal = 0;
        double renderWorst = 0;
        int bursts = 0;
        for (int at = 0; at < chart!.Length; at += BurstSize)
        {
            int count = Math.Min(BurstSize, chart.Length - at);

            step.Restart();
            emulator.ProcessData(new ReadOnlySpan<byte>(chart, at, count));
            step.Stop();
            processTotal += step.Elapsed.TotalMilliseconds;

            step.Restart();
            target.Render(canvas);
            step.Stop();
            double ms = step.Elapsed.TotalMilliseconds;
            renderTotal += ms;
            if (ms > renderWorst) renderWorst = ms;
            bursts++;
        }

        _output.WriteLine(
            $"{name}: {chart.Length} bytes, {bursts} bursts, picture {width}x{height}; " +
            $"emulator {processTotal:F1} ms in all ({processTotal / bursts:F2} per burst); " +
            $"repaint {renderTotal / bursts:F2} ms per burst on average, worst {renderWorst:F2} ms; " +
            $"composites {emulator.Graphics!.CompositeCount}");

        Assert.True(emulator.Graphics.HasAnythingToDraw(), "the chart must draw");
        using var shot = RenderedScreenshot.Capture(emulator, name + "-chart");
    }
}
