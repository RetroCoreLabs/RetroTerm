//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;

using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Views;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Print preview (Ronny, 1 December 2026): the sheets drawn by the same code as the PDF, the
/// preview window with Print and Cancel, and the three ways to it (View, Print Screen Preview;
/// Preview in the Printed Files window; Preview in the after-print window). Every folder is a new
/// one in %TEMP%; no viewer and no printer is ever started.
/// </summary>
[Collection("Avalonia")]
public sealed class PrintPreviewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintPreview." + Guid.NewGuid().ToString("N"));

    public PrintPreviewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public void APlainSheetIsLetterSizeWithTheTextInkedWhereThePdfPutsIt()
    {
        PrintJob job = ScreenPrint.BuildJob("TK5", new DateTime(2026, 12, 1, 9, 0, 0), new[] { "READY", "IEF236I ALLOC. FOR HERC01" });
        PrintPreview preview = PrintPreview.For(job, PdfPaperOptions.Plain);

        Assert.Equal(1, preview.SheetCount);
        Assert.Equal((PdfPrintSink.DefaultPageWidth, PdfPrintSink.DefaultPageHeight), preview.SheetSize(0));
        using SKBitmap sheet = preview.Render(0, 1f);
        Assert.Equal(612, sheet.Width);
        Assert.Equal(792, sheet.Height);

        // The first line's text sits on the first baseline the PDF uses: half an inch of margin,
        // then one 12-point line down. Ink in the band above that baseline, none in the margin.
        Assert.True(HasInk(sheet, 36, 37, 300, 48), "the heading line has no ink");
        Assert.False(HasInk(sheet, 0, 0, 612, 30), "ink in the top margin");
    }

    [Fact]
    public void LinesPerPageAndTractorPaperGiveTheSheetsThePdfGets()
    {
        var lines = new List<string>();
        for (int i = 0; i < 70; i++)
        {
            lines.Add("LINE " + i);
        }

        var job = new PrintJob(new List<List<string>> { lines }, 0);
        var paper = new PdfPaperOptions(56, true, ConnectionFactory.TractorPaperColours.Choices[0]);
        PrintPreview preview = PrintPreview.For(job, paper);

        Assert.Equal(2, preview.SheetCount);
        Assert.Equal(TractorPaper.SheetSize(preview.Lines(0)), preview.SheetSize(0));
        using SKBitmap sheet = preview.Render(0, 1f);
        Assert.Equal((int)Math.Ceiling(TractorPaper.SheetSize(preview.Lines(0)).Width), sheet.Width);
    }

    [AvaloniaFact]
    public async Task ThePrintedFilesWindowPreviewsAFilePrintedInThisRunAndPrintsIt()
    {
        var output = new PdfPrintJobOutput(_folder, PdfPaperOptions.Plain, "TK5");
        string pdf = output.Write(ScreenPrint.BuildJob("TK5", new DateTime(2026, 12, 1, 9, 0, 0), new[] { "PREVIEW ME" }), 1, new DateTime(2026, 12, 1, 9, 0, 0));
        string older = Path.Combine(_folder, "old-2026-01-01-0000-job.pdf");
        File.WriteAllText(older, "%PDF-from-an-earlier-run");
        File.SetLastWriteTime(older, new DateTime(2026, 1, 1));
        var actions = new RecordingActions();

        var files = new PrintedFilesWindow(_folder, actions);
        files.Show();
        try
        {
            Assert.Equal(pdf, files.Files[0].Path);
            files.SelectForTesting(0);
            files.FindControl<Button>("PreviewButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PrintPreviewWindow preview = Assert.IsType<PrintPreviewWindow>(files.LastPreviewForTesting);
            Assert.Equal(1, preview.SheetsShown);
            Assert.True(File.Exists(SaveWindow(preview, "print-preview-window")));

            preview.FindControl<Button>("PrintButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await preview.LastPrintForTesting;
            Assert.Equal(new[] { "print " + pdf }, actions.Done);
            Assert.False(preview.IsVisible);

            // A PDF from an earlier run has no preview, and the window says so in words.
            files.SelectForTesting(1);
            files.FindControl<Button>("PreviewButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PrintPreviewWindow none = Assert.IsType<PrintPreviewWindow>(files.LastPreviewForTesting);
            Assert.Equal(0, none.SheetsShown);
            Assert.StartsWith("No preview for old-2026-01-01-0000-job.pdf", none.FindControl<TextBlock>("PreviewText")!.Text, StringComparison.Ordinal);
            Assert.True(File.Exists(SaveWindow(none, "print-preview-none-window")));

            // Cancel prints nothing.
            none.FindControl<Button>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Single(actions.Done);
            Assert.False(none.IsVisible);
        }
        finally
        {
            files.Close();
        }
    }

    [AvaloniaFact]
    public void TheAfterPrintWindowsPreviewOpensThePreviewAndClosesItself()
    {
        var output = new PdfPrintJobOutput(_folder, PdfPaperOptions.Plain, "TK5");
        string pdf = output.Write(ScreenPrint.BuildJob("TK5", DateTime.Now, new[] { "AFTER PRINT" }), 1, DateTime.Now);
        var actions = new RecordingActions();

        var window = new PrintedPdfWindow(pdf, actions);
        window.Show();
        Assert.True(File.Exists(SaveWindow(window, "printed-pdf-window-with-preview")));
        window.FindControl<Button>("PreviewButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        PrintPreviewWindow preview = Assert.IsType<PrintPreviewWindow>(window.LastPreviewForTesting);
        Assert.False(window.IsVisible);
        Assert.Equal(1, preview.SheetsShown);
        preview.Close();
        Assert.Empty(actions.Done);
    }

    [AvaloniaFact]
    public async Task ViewPrintScreenPreviewShowsTheScreenAndPrintsThatPage()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            MenuItem? item = window.FindControl<MenuItem>("PrintScreenPreviewMenuItem");
            Assert.NotNull(item);
            Assert.Equal("Print Screen Previe_w...", item.Header);

            var tab = window.ActiveTabForTesting;
            Assert.NotNull(tab);
            var command = new RecordingPrintCommand();
            var parameters = new ConnectionFactory.ConnectionParameters { PrinterFolder = _folder, Host = "vt.example" };
            tab.Session.PrintOutputs = (word, byPerson) => PrinterJobOutputFactory.ForScreenPrint(word, parameters, byPerson, null, command);
            await tab.Session.RunOnSessionThreadAsync(() => tab.Session.Emulator.ProcessData(Encoding.ASCII.GetBytes("preview this screen")));

            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenPreviewTaskForTesting;
            PrintPreviewWindow preview = Assert.IsType<PrintPreviewWindow>(window.LastScreenPreviewForTesting);
            Assert.Equal(1, preview.SheetsShown);
            Assert.True(File.Exists(SaveWindow(preview, "print-screen-preview-window")));

            // The host writes more after the preview is shown: Print still prints the page shown.
            await tab.Session.RunOnSessionThreadAsync(() => tab.Session.Emulator.ProcessData(Encoding.ASCII.GetBytes("\r\nwritten later")));
            preview.FindControl<Button>("PrintButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await preview.LastPrintForTesting;

            string pdf = Assert.Single(Directory.GetFiles(_folder));
            Assert.StartsWith("vt.example-", Path.GetFileName(pdf), StringComparison.Ordinal);
            Assert.Equal(new[] { pdf }, command.Printed);
            PrintPreview? kept = PrintPreviews.Find(pdf);
            Assert.NotNull(kept);
            bool shown = false;
            bool later = false;
            IReadOnlyList<string> lines = kept.Lines(0);
            for (int i = 0; i < lines.Count; i++)
            {
                shown |= lines[i].Contains("preview this screen", StringComparison.Ordinal);
                later |= lines[i].Contains("written later", StringComparison.Ordinal);
            }

            Assert.True(shown);
            Assert.False(later);
        }
        finally
        {
            window.Close();
        }
    }

    // True when any pixel in the rectangle is darker than mid grey.
    private static bool HasInk(SKBitmap bitmap, int left, int top, int right, int bottom)
    {
        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++)
            {
                SKColor c = bitmap.GetPixel(x, y);
                if (c.Red + c.Green + c.Blue < 3 * 128)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // The window as drawn, saved next to the rendered PNGs for a person to look at.
    private static string SaveWindow(Window window, string name)
    {
        Directory.CreateDirectory(RenderedScreenshot.ImagesFolder);
        string path = Path.Combine(RenderedScreenshot.ImagesFolder, name + ".png");
        using (var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window))
        using (var file = File.Create(path))
        {
            frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }

        return path;
    }

    // Records what the windows asked for; starts nothing.
    private sealed class RecordingActions : IPrintedFileActions
    {
        public List<string> Done { get; } = new List<string>();

        public void Open(string path) => Done.Add("open " + path);

        public Task PrintAsync(string path)
        {
            Done.Add("print " + path);
            return Task.CompletedTask;
        }

        public void ShowInFolder(string path) => Done.Add("show " + path);
    }

    // Records each file handed to it; never reaches a printer.
    private sealed class RecordingPrintCommand : ISystemPrintCommand
    {
        public List<string> Printed { get; } = new List<string>();

        public Task<bool> PrintAsync(string path)
        {
            Printed.Add(path);
            return Task.FromResult(true);
        }
    }
}
