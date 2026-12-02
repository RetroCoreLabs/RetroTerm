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

using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The print menu items, the PDF a printed screen becomes, the after-print setting (Ask, PDF only,
/// PDF and print), the after-print window and the Printed Files window (Ronny, 30 November 2026).
/// Every folder is a new one in %TEMP%; the real printer folder is never touched, and no viewer,
/// printer or Explorer is ever started (RecordingActions, RecordingPrintCommand).
/// </summary>
[Collection("Avalonia")]
public sealed class PrintScreenMenuTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintScreen." + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [AvaloniaFact]
    public async Task TheItemsAreThereAndPrintTheActiveTabWhateverItsTerminal()
    {
        var window = new MainWindow();
        try
        {
            MenuItem? pdfItem = window.FindControl<MenuItem>("PrintScreenToPdfMenuItem");
            MenuItem? printerItem = window.FindControl<MenuItem>("PrintScreenToPrinterMenuItem");
            MenuItem? filesItem = window.FindControl<MenuItem>("PrintedFilesMenuItem");
            Assert.NotNull(pdfItem);
            Assert.NotNull(printerItem);
            Assert.NotNull(filesItem);
            Assert.Equal("Print Screen to P_DF", pdfItem.Header);
            Assert.Equal("Print Screen to Printe_r", printerItem.Header);
            Assert.Equal("Printed Fil_es...", filesItem.Header);

            // The window opens on a VT tab. Its prints go to this test's folder, PDF only, so
            // the click writes one file and asks nothing.
            var tab = window.ActiveTabForTesting;
            Assert.NotNull(tab);
            var parameters = new ConnectionFactory.ConnectionParameters { PrinterFolder = _folder, Host = "vt.example", PrintAction = ConnectionFactory.PrintActions.PdfOnly };
            tab.Session.PrintOutputs = (word, byPerson) => PrinterJobOutputFactory.ForScreenPrint(word, parameters, byPerson);
            await tab.Session.RunOnSessionThreadAsync(() => tab.Session.Emulator.ProcessData(Encoding.ASCII.GetBytes("menu print")));

            pdfItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenPrintForTesting;
            // The bottom row's one status text, which is RetroFrame's AppFrame.StatusText.
            string? status = window.StatusTextForTesting;
            Assert.NotNull(status);
            Assert.StartsWith("screen printed to ", status, StringComparison.Ordinal);
            string pdf = Assert.Single(Directory.GetFiles(_folder));
            Assert.StartsWith("vt.example-", Path.GetFileName(pdf), StringComparison.Ordinal);
            Assert.EndsWith("-screen.pdf", pdf, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public async Task A3270ScreenPrintedToPdfIsOnePdfNamedAfterTheConnection()
    {
        var parameters = new ConnectionFactory.ConnectionParameters
        {
            PrinterFolder = _folder,
            ConnectionName = "TK5",
            Host = "localhost",
            PrintAction = ConnectionFactory.PrintActions.PdfOnly,
        };
        var emulator = new Ibm3270Emulator(2);
        var data = new List<byte> { Command3270.EraseWrite, 0xC3 };
        string text = "PRINT SCREEN TO PDF                                             RETROTERM 3270  "
            + "                                                                                "
            + "  USERID   ===> HERC01                                                          ";
        for (int i = 0; i < text.Length; i++)
        {
            Assert.True(CodePage.Cp037.TryFromUnicode(text[i], out byte b));
            data.Add(b);
        }

        emulator.ProcessData(data.ToArray());
        using var session = new TerminalSession(emulator, "TK5");
        session.PrintOutputs = (word, byPerson) => PrinterJobOutputFactory.ForScreenPrint(word, parameters, byPerson);
        string path = await session.RunOnSessionThreadAsync(() => ScreenPrinter.Print(session, "pdf", true, new DateTime(2026, 11, 30, 17, 12, 9, DateTimeKind.Local)));

        Assert.Equal(Path.GetFullPath(_folder), Path.GetDirectoryName(path));
        Assert.Equal("TK5-2026-11-30-1712-screen.pdf", Path.GetFileName(path));
        byte[] pdf = File.ReadAllBytes(path);
        Assert.StartsWith("%PDF", Encoding.Latin1.GetString(pdf, 0, 4), StringComparison.Ordinal);

        // Kept next to the rendered PNGs (images\rendered, not in git) so a person can open the
        // page and look at it; the assertions cannot say how it looks.
        Directory.CreateDirectory(RenderedScreenshot.ImagesFolder);
        File.Copy(path, Path.Combine(RenderedScreenshot.ImagesFolder, "print-screen-sample.pdf"), true);

        // The other two words reach their own classes; nothing else does.
        Assert.IsType<SystemPrinterJobOutput>(PrinterJobOutputFactory.ForScreenPrint("printer", parameters));
        Assert.IsType<TextPrintJobOutput>(PrinterJobOutputFactory.ForScreenPrint("text", parameters));
        Assert.Null(PrinterJobOutputFactory.ForScreenPrint("fax", parameters));
    }

    [Theory]
    [InlineData(null, true, 1, 0)]                                       // Ask is the default: the window, no print
    [InlineData(ConnectionFactory.PrintActions.Ask, true, 1, 0)]
    [InlineData(ConnectionFactory.PrintActions.Ask, false, 0, 0)]        // a script or MCP run never asks
    [InlineData(ConnectionFactory.PrintActions.PdfOnly, true, 0, 0)]
    [InlineData(ConnectionFactory.PrintActions.PdfAndPrint, true, 0, 1)]
    [InlineData(ConnectionFactory.PrintActions.PdfAndPrint, false, 0, 1)] // the setting says print, so a script prints too
    public async Task EachPrintSettingDoesWhatItSays(string? action, bool byPerson, int windows, int prints)
    {
        var parameters = new ConnectionFactory.ConnectionParameters { PrinterFolder = _folder, Host = "h", PrintAction = action };
        var asked = new List<string>();
        var command = new RecordingPrintCommand();
        var output = Assert.IsType<AfterPdfOutput>(PrinterJobOutputFactory.ForScreenPrint("pdf", parameters, byPerson, asked.Add, command));

        string where = output.Write(ScreenPrint.BuildJob("h", DateTime.Now, new[] { "a line" }), 1, DateTime.Now);
        await output.LastPrint;

        Assert.Equal(windows, asked.Count);
        Assert.Equal(prints, command.Printed.Count);
        string pdf = Assert.Single(Directory.GetFiles(_folder));
        Assert.StartsWith(pdf, where, StringComparison.Ordinal);
        if (windows == 1)
        {
            Assert.Equal(pdf, asked[0]);
        }
    }

    [Fact]
    public void APrinterConnectionsPdfJobsTakeTheSettingToo()
    {
        var parameters = new ConnectionFactory.ConnectionParameters
        {
            PrinterFolder = _folder,
            Host = "tk5",
            PrinterOutput = ConnectionFactory.PrinterOutputs.Pdf,
            PrintAction = ConnectionFactory.PrintActions.PdfAndPrint,
        };
        var output = Assert.IsType<AfterPdfOutput>(PrinterJobOutputFactory.Create(parameters, new RecordingPrintCommand()));
        Assert.Equal(ConnectionFactory.PrintActions.PdfAndPrint, output.Action);

        // Text and the printer output do what their word says; the setting is for a PDF.
        parameters.PrinterOutput = ConnectionFactory.PrinterOutputs.Text;
        Assert.IsType<TextPrintJobOutput>(PrinterJobOutputFactory.Create(parameters));
    }

    [AvaloniaFact]
    public async Task TheAfterPrintWindowOpensPrintsOrCancels()
    {
        Directory.CreateDirectory(_folder);
        string pdf = Path.Combine(_folder, "TK5-2026-11-30-1712-screen.pdf");
        File.WriteAllText(pdf, "%PDF-1.4");
        var actions = new RecordingActions();

        var window = new PrintedPdfWindow(pdf, actions);
        window.Show();
        Assert.Contains("TK5-2026-11-30-1712-screen.pdf", window.FindControl<TextBlock>("PrintedText")!.Text, StringComparison.Ordinal);
        Assert.True(File.Exists(SaveWindow(window, "printed-pdf-window")));

        window.FindControl<Button>("OpenButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(new[] { "open " + pdf }, actions.Done);
        Assert.False(window.IsVisible);

        var second = new PrintedPdfWindow(pdf, actions);
        second.Show();
        second.FindControl<Button>("PrintButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await second.LastPrintForTesting;
        Assert.Equal("print " + pdf, actions.Done[1]);

        var third = new PrintedPdfWindow(pdf, actions);
        third.Show();
        third.FindControl<Button>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(2, actions.Done.Count);
        Assert.False(third.IsVisible);
        Assert.True(File.Exists(pdf));
    }

    [AvaloniaFact]
    public async Task ThePrintedFilesWindowListsNewestFirstAndDeletesOnlyWhenTold()
    {
        Directory.CreateDirectory(_folder);
        string older = Path.Combine(_folder, "TK5-2026-11-29-0900-job.pdf");
        string newer = Path.Combine(_folder, "unix-2026-11-30-1712-screen.pdf");
        File.WriteAllText(older, "%PDF-older");
        File.WriteAllText(newer, "%PDF-newer, a little longer");
        File.WriteAllText(Path.Combine(_folder, "not-a-pdf.txt"), "text");
        File.SetLastWriteTime(older, new DateTime(2026, 11, 29, 9, 0, 0));
        File.SetLastWriteTime(newer, new DateTime(2026, 11, 30, 17, 12, 0));
        var actions = new RecordingActions();

        var window = new PrintedFilesWindow(_folder, actions);
        window.Show();
        try
        {
            Assert.Equal(2, window.Files.Count);
            Assert.Equal(newer, window.Files[0].Path);
            Assert.Equal("unix", window.Files[0].Source);
            Assert.Equal("TK5", window.Files[1].Source);
            Assert.True(File.Exists(SaveWindow(window, "printed-files-window")));

            // Each heading starts at the same x as the text of its column in the rows. Until
            // 1 December 2026 the headings sat 6 px left of the rows (the header's margin was a
            // guess; the theme's ListBoxItem padding was 12). Since the grid (1 December 2026) the
            // File column starts with a PDF icon, so its heading lines up with the icon, not
            // with the name; Host and Printed still start with their text.
            AssertSameLeft(window, "Host", "unix");
            AssertSameLeft(window, "Printed", "2026-11-30 17:12");

            window.SelectForTesting(1);
            window.FindControl<Button>("OpenButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.FindControl<Button>("PrintButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await window.LastPrintForTesting;
            window.FindControl<Button>("ShowInFolderButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(new[] { "open " + older, "print " + older, "show " + older }, actions.Done);

            // Delete asks first; Keep keeps it.
            window.FindControl<Button>("DeleteButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(window.FindControl<Border>("ConfirmPanel")!.IsVisible);
            Assert.True(File.Exists(older));
            window.FindControl<Button>("KeepButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(File.Exists(older));

            // Delete, then Delete in the question: gone, and the list is read again.
            window.FindControl<Button>("DeleteButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.FindControl<Button>("ConfirmDeleteButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(File.Exists(older));
            Assert.Single(window.Files);
            Assert.True(File.Exists(newer));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void SizesAreInPlainWords()
    {
        Assert.Equal("900 bytes", PrintedFileList.SizeText(900));
        Assert.Equal("12 KB", PrintedFileList.SizeText(12 * 1024));
        Assert.Equal("2.5 MB", PrintedFileList.SizeText(5 * 512 * 1024));
    }

    // The left edge, in window pixels, of the drawn text block showing exactly this text.
    private static double LeftOf(Window window, string text)
    {
        var all = new List<global::Avalonia.Visual>();
        all.Add(window);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is TextBlock block && block.Text == text)
            {
                global::Avalonia.Point? at = global::Avalonia.VisualExtensions.TranslatePoint(block, new global::Avalonia.Point(0, 0), window);
                Assert.NotNull(at);
                return at.Value.X;
            }

            var children = global::Avalonia.VisualTree.VisualExtensions.GetVisualChildren(all[i]);
            all.AddRange(children);
        }

        Assert.Fail("No text block shows '" + text + "'.");
        return 0;
    }

    private static void AssertSameLeft(Window window, string heading, string rowText)
    {
        Assert.Equal(LeftOf(window, heading), LeftOf(window, rowText), 1);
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
