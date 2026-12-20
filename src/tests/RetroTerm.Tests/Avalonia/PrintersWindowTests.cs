//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The printer setup, View, Printers (Ronny, 13 December 2026): every saved printer that connects
/// out, with on/off, host address and port, and a status that says whether it is connected.
/// Driven against a real TCP listener on this computer.
/// </summary>
[Collection("Avalonia")]
public sealed class PrintersWindowTests : IDisposable
{
    // The printers these tests switch on write their jobs (and print-jobs.log) to the printer
    // folder in Preferences. Until 20 December 2026 that was the user's REAL folder: every run of
    // the suite left a "1403-...-job-incomplete.txt" there, written when the host drop test closed
    // its line printer (found by matching the file's write time to this class's test times).
    // So each test gets a folder of its own, and the setting is put back afterwards.
    private readonly string _printFolder = Path.Combine(Path.GetTempPath(), "RetroTermPrintersWindow-" + Guid.NewGuid().ToString("N"));
    private readonly string _printFolderBefore = RetroTerm.Desktop.Themes.ThemeManager.Instance.PrintFolder;

    public PrintersWindowTests()
    {
        Directory.CreateDirectory(_printFolder);
        RetroTerm.Desktop.Themes.ThemeManager.Instance.SetPrintFolder(_printFolder, persist: false);
    }

    public void Dispose()
    {
        RetroTerm.Desktop.Themes.ThemeManager.Instance.SetPrintFolder(_printFolderBefore, persist: false);
        if (Directory.Exists(_printFolder)) Directory.Delete(_printFolder, recursive: true);
    }

    // A saved-connections file of the test's own: one line printer at the port given, one IBM 3287
    // and one terminal (which must not be listed). Every printer starts off.
    private static async Task<string> SavedPrintersFileAsync(int linePrinterPort)
    {
        string path = Path.Combine(Path.GetTempPath(), "RetroTermPrinters-" + Guid.NewGuid().ToString("N") + ".json");
        var configs = new ConfigurationManager(path);
        await configs.AddAsync(new HostConfiguration { Name = "1403", Host = "127.0.0.1", Port = linePrinterPort, Protocol = "LinePrinter", EmulatorType = "IBM-1403" });
        await configs.AddAsync(new HostConfiguration { Name = "3287", Host = "127.0.0.1", Port = 1, Protocol = "TN3270", EmulatorType = "IBM-3287-1" });
        await configs.AddAsync(new HostConfiguration { Name = "D100", Host = "d100", Port = 9010, Protocol = "Telnet" });
        return path;
    }

    private static async Task<PrintersWindow> OpenAsync(MainWindow window)
    {
        window.Show();
        await window.LoadSavedConnectionsForTesting();
        Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "printers")).Success);
        Dispatcher.UIThread.RunJobs();
        return window.LastPrintersWindowForTesting!;
    }

    [AvaloniaFact]
    public async Task OnlyPrintersAreListedAndAllStartOff()
    {
        string path = await SavedPrintersFileAsync(1);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            PrintersWindow printers = await OpenAsync(window);
            Assert.Equal(2, printers.Rows.Count);
            Assert.Equal("1403", printers.Rows[0].Name);
            Assert.Equal("Line printer (TCP)", printers.Rows[0].Kind);
            Assert.Equal("IBM 3287 (TN3270)", printers.Rows[1].Kind);
            Assert.False(printers.Rows[0].IsOn);
            Assert.Equal("Off", printers.Rows[0].StateText);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task OnConnectsAHostDropIsRetriedAndOffDisconnects()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string path = await SavedPrintersFileAsync(port);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            PrintersWindow printers = await OpenAsync(window);
            PrinterRow row = printers.Rows[0];

            Task<TcpClient> accept = listener.AcceptTcpClientAsync();
            await printers.SwitchAsync(row, true);
            using (TcpClient host = await accept.WaitAsync(TimeSpan.FromSeconds(5)))
            {
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Connected", row.StateText);
                Assert.True(row.Config.PrinterEnabled, "on is saved");

                // The host drops the printer: the status says so and a retry waits.
                host.Close();
                await WaitForAsync(() => window.PrinterWaitsToRetry(row.Config.Id));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Trying", row.StateText);
                Assert.Contains("dropped", row.Reason, StringComparison.Ordinal);
            }

            // The retry connects again.
            accept = listener.AcceptTcpClientAsync();
            await window.RetryPrintersNowAsync();
            using TcpClient again = await accept.WaitAsync(TimeSpan.FromSeconds(5));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Connected", row.StateText);

            // Off disconnects it and closes its tab.
            await printers.SwitchAsync(row, false);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Off", row.StateText);
            Assert.Null(window.PrinterTabOf(row.Config.Id));
            Assert.False(row.Config.PrinterEnabled);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task AFailedConnectSaysWhyAndANewAddressIsSaved()
    {
        // A port nothing listens on: take one, then let it go.
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int deadPort = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        string path = await SavedPrintersFileAsync(deadPort);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            PrintersWindow printers = await OpenAsync(window);
            PrinterRow row = printers.Rows[0];
            await printers.SwitchAsync(row, true);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Failed", row.StateText);
            Assert.True(row.Reason.Length > 0, "a failure gives its reason");
            Assert.True(window.PrinterWaitsToRetry(row.Config.Id));

            // A bad port is refused by name; a good one is saved.
            row.PortText = "70000";
            Assert.Equal("the port must be a number from 1 to 65535", await printers.ApplyAddressAsync(row));

            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task<TcpClient> accept = listener.AcceptTcpClientAsync();
            row.PortText = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(row.IsEdited);
            Assert.Null(await printers.ApplyAddressAsync(row));
            using TcpClient host = await accept.WaitAsync(TimeSpan.FromSeconds(5));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(port, row.Config.Port);
            Assert.False(row.IsEdited);
            Assert.Equal("Connected", row.StateText);
            await printers.SwitchAsync(row, false);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task TheWindowIsDrawnInTheDarkAndTheLightTheme()
    {
        string path = await SavedPrintersFileAsync(1);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "printers-dark", "printers-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1000, Height = 600 };
                try
                {
                    PrintersWindow printers = await OpenAsync(window);
                    window.Printers.SetStatus(printers.Rows[1].Config.Id, new PrinterStatus(PrinterState.Failed, "connection refused; trying again in 5 s"));
                    Dispatcher.UIThread.RunJobs();
                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(printers, names[t], saveZoom: 1)!;
                    Assert.NotNull(shot);
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task TrafficIsKeptOnlyWhileRecordingAndEveryJobIsLogged()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string folder = Path.Combine(Path.GetTempPath(), "RetroTermPrintersJobs-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(Path.GetTempPath(), "RetroTermPrinters-" + Guid.NewGuid().ToString("N") + ".json");
        var configs = new ConfigurationManager(path);
        await configs.AddAsync(new HostConfiguration
        {
            Name = "1403",
            Host = "127.0.0.1",
            Port = port,
            Protocol = "LinePrinter",
            EmulatorType = "IBM-1403",
            PrinterFolder = folder,
            PrinterQuietSeconds = 1,
        });
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            PrintersWindow printers = await OpenAsync(window);
            PrinterRow row = printers.Rows[0];
            Task<TcpClient> accept = listener.AcceptTcpClientAsync();
            await printers.SwitchAsync(row, true);
            using TcpClient host = await accept.WaitAsync(TimeSpan.FromSeconds(5));
            NetworkStream wire = host.GetStream();

            // Nothing is kept before Record is on.
            await wire.WriteAsync(System.Text.Encoding.ASCII.GetBytes("BEFORE\n"));
            await window.PrinterTabOf(row.Config.Id)!.Session.FlushAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(printers.TrafficRows);

            // The tracer stays on after Record stops when something else (the Protocol Monitor) had it
            // on: only Record decides what this page keeps.
            RetroTerm.Core.Logging.ProtocolTracer.Enabled = true;
            printers.Record(window.PrinterTabOf(row.Config.Id), true);
            await wire.WriteAsync(System.Text.Encoding.ASCII.GetBytes("HELLO PRINTER\n\f"));
            await WaitForAsync(() => printers.TrafficRows.Count > 0);
            Assert.Equal("IN", printers.TrafficRows[0].Way);
            ((global::Avalonia.Controls.TabControl)TitleRowTests.FindNamed(printers, "Pages")!).SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(printers, "printers-traffic-recorded", saveZoom: 1)!)
            {
                Assert.NotNull(shot);
            }
            Assert.Contains("48 45 4C 4C 4F", JoinHex(printers), StringComparison.Ordinal);

            // Stopped: later bytes are not kept; Save writes what was kept into the printer's folder.
            printers.Record(null, false);
            int kept = printers.TrafficRows.Count;
            await wire.WriteAsync(System.Text.Encoding.ASCII.GetBytes("AFTER\n"));
            await window.PrinterTabOf(row.Config.Id)!.Session.FlushAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.True(RetroTerm.Core.Logging.ProtocolTracer.Enabled, "stopping Record switched off a capture it did not start");
            Assert.Equal(kept, printers.TrafficRows.Count);
            string? saved = printers.SaveTraffic();
            Assert.NotNull(saved);
            Assert.StartsWith(folder, saved, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(saved));

            // One second with no data ends the job; it is one line in print-jobs.log in the
            // printer's folder, and the Job log page lists it.
            await WaitForAsync(() => PrinterJobLogHasLines(folder), seconds: 10);
            printers.LoadJobLog();
            Assert.Single(printers.JobRows);
            Assert.Equal("1403", printers.JobRows[0].Printer);
            Assert.Equal("OK", printers.JobRows[0].ResultWord);
            await printers.SwitchAsync(row, false);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            RetroTerm.Core.Logging.ProtocolTracer.Enabled = false;
            File.Delete(path);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [AvaloniaFact]
    public async Task TheTrafficAndJobLogPagesAreDrawnInTheDarkAndTheLightTheme()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroTermPrintersRender-" + Guid.NewGuid().ToString("N"));
        RetroTerm.Core.Terminal.Printing.PrinterJobLog.Append(folder, "TK5 1403",
            new RetroTerm.Core.Terminal.Printing.PrinterJobRecord(1, new DateTime(2026, 12, 13, 10, 0, 5), 7, "5 seconds with no data", false, Path.Combine(folder, "TK5-1403-job1.pdf")));
        RetroTerm.Core.Terminal.Printing.PrinterJobLog.Append(folder, "TK5 1403",
            new RetroTerm.Core.Terminal.Printing.PrinterJobRecord(2, new DateTime(2026, 12, 13, 10, 4, 0), 1, "the connection closed, job incomplete", true, "the folder is not writable"));
        string path = Path.Combine(Path.GetTempPath(), "RetroTermPrinters-" + Guid.NewGuid().ToString("N") + ".json");
        var configs = new ConfigurationManager(path);
        await configs.AddAsync(new HostConfiguration { Name = "TK5 1403", Host = "127.0.0.1", Port = 1403, Protocol = "LinePrinter", EmulatorType = "IBM-1403", PrinterFolder = folder });
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "dark", "light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1000, Height = 600 };
                try
                {
                    PrintersWindow printers = await OpenAsync(window);
                    var pages = (global::Avalonia.Controls.TabControl)TitleRowTests.FindNamed(printers, "Pages")!;
                    pages.SelectedIndex = 1;
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(printers, "printers-traffic-" + names[t], saveZoom: 1)!)
                    {
                        Assert.NotNull(shot);
                    }

                    pages.SelectedIndex = 2;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(2, printers.JobRows.Count);
                    Assert.Equal(2, printers.JobRows[0].Number);
                    using RenderedScreenshot jobs = RenderedScreenshot.CaptureWindow(printers, "printers-jobs-" + names[t], saveZoom: 1)!;
                    Assert.NotNull(jobs);
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static string JoinHex(PrintersWindow printers)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < printers.TrafficRows.Count; i++) sb.Append(' ').Append(printers.TrafficRows[i].Hex);
        return sb.ToString();
    }

    private static bool PrinterJobLogHasLines(string folder)
        => RetroTerm.Core.Terminal.Printing.PrinterJobLog.Read(folder).Count > 0;

    // Wait, up to 5 seconds, for a condition the session pump sets on another thread.
    private static async Task WaitForAsync(Func<bool> condition, int seconds = 5)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(condition(), "the condition was not met within " + seconds + " seconds");
    }
}
