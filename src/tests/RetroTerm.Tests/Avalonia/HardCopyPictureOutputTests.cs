//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Printing;
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The TDV 2200 graphics board's hard copy as a picture on the screen preview, in the PDF and in a
/// PNG file (Ronny, 8 December 2026: "print should support to file, pdf and screen/window").
/// </summary>
public sealed class HardCopyPictureOutputTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retroterm-hardcopy-" + Guid.NewGuid().ToString("N"));

    public HardCopyPictureOutputTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    // A box drawn on the board, copied with ESC ETB through the session's print collector.
    private static PrintJob HardCopyOfABox()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var jobs = new List<PrintJob>();
        emulator.PrintSink = new HostPrintCollector(jobs.Add);
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });
        emulator.ProcessData(Box(200, 200, 800, 600));
        emulator.ProcessData(new byte[] { 0x1B, 0x17 });
        Assert.Single(jobs);
        return jobs[0];
    }

    private static byte[] Box(int x0, int y0, int x1, int y1)
    {
        var bytes = new List<byte> { 0x1D };
        Point(bytes, x0, y0);
        Point(bytes, x1, y0);
        Point(bytes, x1, y1);
        Point(bytes, x0, y1);
        Point(bytes, x0, y0);
        bytes.Add(0x1F);
        return bytes.ToArray();
    }

    private static void Point(List<byte> bytes, int x, int y)
    {
        bytes.Add((byte)(0x20 | (y >> 5)));
        bytes.Add((byte)(0x60 | (y & 31)));
        bytes.Add((byte)(0x20 | (x >> 5)));
        bytes.Add((byte)(0x40 | (x & 31)));
    }

    private static int DarkPixels(SKBitmap bitmap)
    {
        int dark = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Red < 128) dark++;
            }
        }

        return dark;
    }

    [Fact]
    public void ThePreviewWindowDrawsTheBox()
    {
        PrintJob job = HardCopyOfABox();
        PrintPreview preview = PrintPreview.For(job, PdfPaperOptions.Plain);

        using SKBitmap sheet = preview.Render(0, 1f);
        File.WriteAllBytes(Path.Combine(RenderedImages(), "hardcopy-preview.png"), preview.RenderPng(0, 1f));

        // The sheet grows to the picture: 720 dots at 60 dpi is 12 inches, 864 points, plus margins.
        Assert.True(sheet.Width > 864, "width " + sheet.Width);
        Assert.True(DarkPixels(sheet) > 1000, "the box's four sides must be drawn");
    }

    [Fact]
    public void TheTextFileOutputWritesThePictureAsAPng()
    {
        PrintJob job = HardCopyOfABox();
        string path = new TextPrintJobOutput(_folder, "TDV").Write(job, 1, new DateTime(2026, 12, 8, 9, 0, 0));

        string png = path.Substring(0, path.Length - 4) + ".png";
        Assert.True(File.Exists(png), png);
        using SKBitmap bitmap = SKBitmap.Decode(png);
        Assert.Equal(720, bitmap.Width);
        Assert.Equal(344, bitmap.Height);   // 8 rows of feed before the first band, then 336
        Assert.True(DarkPixels(bitmap) > 500);
    }

    [Fact]
    public void ThePdfOutputHasThePicturePage()
    {
        PrintJob job = HardCopyOfABox();
        string path = new PdfPrintJobOutput(_folder, PdfPaperOptions.Plain, "TDV").Write(job, 1, new DateTime(2026, 12, 8, 9, 0, 0));

        // A PDF with an image is far bigger than one with an empty page.
        Assert.True(new FileInfo(path).Length > 2000, "size " + new FileInfo(path).Length);
        Assert.NotNull(PrintPreviews.Find(path));
    }

    private static string RenderedImages()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Avalonia", "images", "rendered");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
