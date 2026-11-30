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
using RetroTerm.Desktop;
using RetroTerm.Desktop.Printing;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// View, Print Screen to PDF and Print Screen to Printer (VISTA-TN3270-ANALYSIS.md section 2.8),
/// and the PDF a printed 3270 screen becomes through the 3287's own PDF writer.
/// </summary>
[Collection("Avalonia")]
public class PrintScreenMenuTests
{
    [AvaloniaFact]
    public async Task BothItemsAreThereAndSayWhyATabThatIsNotA3270CannotPrint()
    {
        var window = new MainWindow();
        try
        {
            MenuItem? pdfItem = window.FindControl<MenuItem>("PrintScreenToPdfMenuItem");
            MenuItem? printerItem = window.FindControl<MenuItem>("PrintScreenToPrinterMenuItem");
            Assert.NotNull(pdfItem);
            Assert.NotNull(printerItem);
            Assert.Equal("Print Screen to PDF", pdfItem.Header);
            Assert.Equal("Print Screen to Printer", printerItem.Header);

            // The window opens on a tab that is not a 3270, so the click goes through
            // PRINTSCREEN's own code and comes back refused, on the status bar.
            pdfItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenPrintForTesting;
            TextBlock? status = window.FindControl<TextBlock>("StatusText");
            Assert.NotNull(status);
            Assert.StartsWith("Screen not printed: ", status.Text, StringComparison.Ordinal);
            Assert.Contains("cannot print its screen", status.Text, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void AScreenPrintedToPdfIsOnePdfInThePrinterFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintScreen." + Guid.NewGuid().ToString("N"));
        try
        {
            var parameters = new ConnectionFactory.ConnectionParameters { PrinterFolder = folder };
            var emulator = new Ibm3270Emulator(2);
            emulator.ScreenPrintOutputs = word => PrinterJobOutputFactory.ForScreenPrint(word, parameters);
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
            string path = emulator.PrintScreen("pdf", "TK5", new DateTime(2026, 11, 30, 14, 5, 9, DateTimeKind.Local));

            Assert.Equal(folder, Path.GetDirectoryName(path));
            Assert.EndsWith(".pdf", path, StringComparison.Ordinal);
            byte[] pdf = File.ReadAllBytes(path);
            Assert.StartsWith("%PDF", Encoding.Latin1.GetString(pdf, 0, 4), StringComparison.Ordinal);

            // Kept next to the rendered PNGs (images\rendered, not in git) so a person can open
            // the page and look at it; the assertions cannot say how it looks.
            Directory.CreateDirectory(RenderedScreenshot.ImagesFolder);
            File.Copy(path, Path.Combine(RenderedScreenshot.ImagesFolder, "print-screen-sample.pdf"), true);

            // The other two words reach their own classes; nothing else does.
            Assert.IsType<SystemPrinterJobOutput>(PrinterJobOutputFactory.ForScreenPrint("printer", parameters));
            Assert.IsType<TextPrintJobOutput>(PrinterJobOutputFactory.ForScreenPrint("text", parameters));
            Assert.Null(PrinterJobOutputFactory.ForScreenPrint("fax", parameters));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
