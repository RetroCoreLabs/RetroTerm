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

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using Xunit;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Hercules line printer's desktop side: its rendered status tab, the Line printer protocol in
/// Manage Connections, and a job through the PDF output.
/// </summary>
[Collection("Avalonia")]
public sealed class LinePrinterUiTests : IDisposable
{
    // A folder of its own in %TEMP%, removed afterwards; never the user's Documents.
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.LinePrinter." + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [AvaloniaFact]
    public void TheLinePrinterTabShowsItsStateAndItsJobs()
    {
        DateTime now = new DateTime(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);
        var printer = new LinePrinterEmulator(() => now);
        printer.Configure(new TextPrintJobOutput(_folder), null);
        printer.ConnectionStatusChanged(ConnectionStatus.Connected);
        printer.ProcessData(Encoding.ASCII.GetBytes("\fJOB 1 LINE\n\fJOB 1 PAGE 2\n"));
        now = now.AddSeconds(10);
        Assert.True(printer.CheckQuietTime(now));
        printer.ProcessData(Encoding.ASCII.GetBytes("\fJOB 2 STARTING\n"));

        using var shot = RenderedScreenshot.Capture(printer, "line-printer-status");

        // The title, the state line and the job line carry ink; the empty row between does not.
        Assert.True(shot.CellHasInk(0, 0));
        Assert.True(shot.CellHasInk(3, 0));
        Assert.True(shot.CellHasInk(10, 3));
        Assert.False(shot.CellHasInk(1, 0));
        Assert.False(shot.CellHasInk(11, 3));
        Assert.Equal(2, Assert.Single(printer.Jobs).Pages);
    }

    [AvaloniaFact]
    public void ALinePrinterJobBecomesAPdfWithOneSheetPerPage()
    {
        var paper = new LinePrinterPaper();
        paper.Write(Encoding.ASCII.GetBytes("\fFIRST SHEET\n\fSECOND SHEET\n\f"));
        PrintJob? job = paper.TakeJob();
        Assert.NotNull(job);

        string path = new PdfPrintJobOutput(_folder).Write(job, 1, new DateTime(2026, 11, 29, 15, 0, 0));

        string pdf = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        int sheets = 0;
        for (int at = pdf.IndexOf("/Type /Page", StringComparison.Ordinal); at >= 0; at = pdf.IndexOf("/Type /Page", at + 1, StringComparison.Ordinal))
        {
            if (at + 11 >= pdf.Length || pdf[at + 11] != 's')
            {
                sheets++;
            }
        }

        Assert.Equal(2, sheets);
    }

    [AvaloniaFact]
    public void AConnectionSavedAsALinePrinterShowsHostPortAndTheHerculesLineButNoCardReader()
    {
        WithWindow(window =>
        {
            // Not offered for a connection of another protocol (Ronny, 14 December 2026); one
            // saved with it earlier still opens as what it is and can be edited.
            RadioButton radio = Find<RadioButton>(window, "LinePrinterRadio");
            Assert.False(radio.IsVisible);
            window.LoadProfileForTesting(new HostConfiguration
            {
                Name = "tk5 line printer",
                Protocol = "LinePrinter",
                Host = "localhost",
                Port = 1403,
                EmulatorType = ConnectionFactory.LinePrinterTerminal,
            });
            Assert.True(radio.IsVisible);
            Assert.True(radio.IsChecked);
            using (RenderedScreenshot.CaptureWindow(window, "manage-connections-line-printer-general"))
            {
                // Every protocol button fits inside its row: the last one was cut off at the
                // window edge when the row could not wrap.
                Control row = Find<Control>(window, "ProtocolRadioPanel");
                RadioButton last = Find<RadioButton>(window, "OpcomSimRadio");
                Assert.True(last.Bounds.Right <= row.Bounds.Width, "OPCOM Sim ends at " + last.Bounds.Right + ", the row is " + row.Bounds.Width + " wide");
            }

            window.ShowProtocolTabForTesting();

            HostConfiguration saved = window.ProfileForTesting.ToHostConfiguration();
            Assert.Equal("LinePrinter", saved.Protocol);
            Assert.Equal(ConnectionFactory.LinePrinterTerminal, saved.EmulatorType);
            Assert.Equal(1403, saved.Port);

            TextBlock help = Find<TextBlock>(window, "LinePrinterHelp");
            Assert.Contains("sockdev", help.Text, StringComparison.Ordinal);
            Assert.False(Has<TextBox>(window, "CardReaderPortBox"));

            using var shot = RenderedScreenshot.CaptureWindow(window, "manage-connections-line-printer");

            // The Printer tab's settings are the line printer's too.
            window.ShowPrinterTabForTesting();
            Find<TextBox>(window, "PrinterQuietBox").Text = "8";
            Assert.Equal(8, window.ProfileForTesting.ToHostConfiguration().PrinterQuietSeconds);
            Assert.False(Find<StackPanel>(window, "PrinterAssociatePanel").IsVisible);
        });
    }

    private static void WithWindow(Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = Path.Combine(Path.GetTempPath(), "RetroTermLinePrinter-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            window.Show();
            test(window);
            window.Close();
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static bool Has<T>(ManageConnectionsWindow window, string name)
        where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name)
            {
                return true;
            }
        }

        return false;
    }

    private static T Find<T>(ManageConnectionsWindow window, string name)
        where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name)
            {
                return control;
            }
        }

        throw new Xunit.Sdk.XunitException("no " + typeof(T).Name + " named " + name);
    }
}
