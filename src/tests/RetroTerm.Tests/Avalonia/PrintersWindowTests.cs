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
public sealed class PrintersWindowTests
{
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

    // Wait, up to 5 seconds, for a condition the session pump sets on another thread.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(condition(), "the condition was not met within 5 seconds");
    }
}
