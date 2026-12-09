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

    // Tractor paper (continuous form paper with sprocket holes and pale bands): the board's copy is
    // drawn on it too, as on plain paper. Until 9 December 2026 the tractor sheet drew text only
    // and the picture was lost (docs\BUGS.md B66).
    [Fact]
    public void TheTractorPaperPreviewDrawsTheBox()
    {
        PrintJob job = HardCopyOfABox();
        var paper = new PdfPaperOptions(null, true, null);
        PrintPreview preview = PrintPreview.For(job, paper);

        using SKBitmap sheet = preview.Render(0, 1f);
        File.WriteAllBytes(Path.Combine(RenderedImages(), "hardcopy-preview-tractor.png"), preview.RenderPng(0, 1f));

        // 12 inches of picture do not fit the 9 1/2 inch sheet, so the wide 14 7/8 inch sheet is used.
        Assert.Equal((int)Math.Ceiling(TractorPaper.WideWidth), sheet.Width);
        Assert.True(DarkPixels(sheet) > 1000, "the box's four sides must be drawn on tractor paper");
    }

    // The dots are ink on the paper: where there is no dot the pale band shows through, it is not
    // painted over with white.
    [Fact]
    public void TheTractorPaperBandsShowThroughThePicture()
    {
        PrintJob job = HardCopyOfABox();
        PrintPreview preview = PrintPreview.For(job, new PdfPaperOptions(null, true, null));
        using SKBitmap sheet = preview.Render(0, 1f);

        // One band down from the top is the first pale band; the picture starts there too.
        int x = (int)(TractorPaper.TextLeft + 5);
        int y = (int)(TractorPaper.BandHeight + 2);
        Assert.Equal(TractorPaper.PaleBlue, sheet.GetPixel(x, y));
    }

    [Fact]
    public void TheTractorPaperPdfHasThePicture()
    {
        PrintJob job = HardCopyOfABox();
        string path = new PdfPrintJobOutput(_folder, new PdfPaperOptions(null, true, null), "TDV").Write(job, 1, new DateTime(2026, 12, 8, 9, 0, 0));
        var empty = new PrintJob(new List<List<string>> { new List<string>() }, 0);
        string emptyPath = new PdfPrintJobOutput(_folder, new PdfPaperOptions(null, true, null), "EMPTY").Write(empty, 2, new DateTime(2026, 12, 8, 9, 0, 0));

        long withPicture = new FileInfo(path).Length;
        long without = new FileInfo(emptyPath).Length;
        Assert.True(withPicture > without + 1000, "with picture " + withPicture + ", empty sheet " + without);
    }

    private static string RenderedImages()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Avalonia", "images", "rendered");
        Directory.CreateDirectory(folder);
        return folder;
    }
}
