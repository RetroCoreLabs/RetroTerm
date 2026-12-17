//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The IBM 1403 line printer as a setting of a saved TN3270 display connection (Ronny, 14 December
/// 2026: "this must be a property on the managed 3270 connection, only 3270 protocol"): what it is,
/// setting it in Manage Connections and with CONNSAVE, and the main window opening it.
/// </summary>
[Collection("Avalonia")]
public sealed class LinePrinterOf3270Tests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "RetroTermLinePrinterOf3270-" + Guid.NewGuid().ToString("N") + ".json");

    public void Dispose()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }

    private static HostConfiguration Tk5(int? printerPort) => new HostConfiguration
    {
        Name = "TK5",
        Protocol = "TN3270",
        EmulatorType = "IBM-3278-2",
        Host = "127.0.0.1",
        Port = 3270,
        LinePrinterPort = printerPort,
    };

    [Fact]
    public void Only3270DisplaysHaveOneAndItTakesTheConnectionsSettings()
    {
        HostConfiguration tk5 = Tk5(1403);
        tk5.PrinterOutput = "PDF";
        tk5.PrinterLinesPerPage = 56;

        HostConfiguration printer = Assert.Single(PrinterConnections.Printers(new[] { tk5 }));
        Assert.Equal("TK5 1403", printer.Name);
        Assert.Equal("LinePrinter", printer.Protocol);
        Assert.Equal("127.0.0.1", printer.Host);
        Assert.Equal(1403, printer.Port);
        Assert.Equal("PDF", printer.PrinterOutput);
        Assert.Equal(56, printer.PrinterLinesPerPage);
        Assert.False(PrinterConnections.IsOn(printer));
        Assert.Same(tk5, PrinterConnections.OwnerOf(printer, new[] { tk5 }));

        tk5.LinePrinterHost = "prt.lab";
        Assert.Equal("prt.lab", PrinterConnections.LinePrinterOf(tk5)!.Host);
        Assert.Equal(1403, tk5.Clone().LinePrinterPort);
        Assert.Equal("prt.lab", tk5.Clone().LinePrinterHost);

        Assert.Null(PrinterConnections.LinePrinterOf(Tk5(null)));
        HostConfiguration telnet = Tk5(1403);
        telnet.Protocol = "Telnet";
        Assert.Null(PrinterConnections.LinePrinterOf(telnet));
        HostConfiguration printer3287 = Tk5(1403);
        printer3287.EmulatorType = ConnectionFactory.Ibm3287;
        Assert.Null(PrinterConnections.LinePrinterOf(printer3287));
    }

    [Fact]
    public async Task ConnSaveSetsItShowsItAndRefusesItElsewhere()
    {
        var manager = new ConfigurationManager(_path);
        var registry = new CommandRegistry();
        ConnectionCommands.RegisterAll(registry, manager);
        using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");

        async Task<CommandResult> Save(params string[] pairs)
        {
            var args = new CommandArgs();
            for (int i = 0; i < pairs.Length; i += 2) args.Set(pairs[i], pairs[i + 1]);
            return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
        }

        CommandResult noPort = await Save("name", "tk5", "protocol", "tn3270", "host", "tk5.lab", "line_printer", "true");
        Assert.Equal("'line_printer' needs the printer's port: give line_printer_port", noPort.Error);
        CommandResult telnet = await Save("name", "vax", "host", "vax.lab", "line_printer_port", "1403");
        Assert.Contains("is for a 3270 display connection", telnet.Error!, StringComparison.Ordinal);
        CommandResult badPort = await Save("name", "tk5", "protocol", "tn3270", "host", "tk5.lab", "line_printer_port", "70000");
        Assert.Equal("'line_printer_port' must be 1 to 65535, or 0 for no line printer, got 70000", badPort.Error);

        CommandResult saved = await Save("name", "tk5", "protocol", "tn3270", "host", "tk5.lab", "port", "3270",
            "line_printer_port", "1403", "line_printer", "true", "printer_output", "PDF");
        Assert.True(saved.Success, saved.Error);

        var reread = new ConfigurationManager(_path);
        await reread.LoadAsync();
        HostConfiguration stored = ConnectionCommands.FindByName(reread, "tk5")!;
        Assert.Equal(1403, stored.LinePrinterPort);
        Assert.True(stored.PrinterEnabled);
        Assert.Equal("PDF", stored.PrinterOutput);

        CommandResult shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "tk5"), TestContext.Current.CancellationToken);
        Assert.Contains("IBM 1403 line printer: tk5.lab:1403 (on)", shown.Output, StringComparison.Ordinal);

        // A printer setting alone is taken once the connection has a line printer.
        Assert.True((await Save("name", "tk5", "printer_lines_per_page", "56")).Success);
        Assert.True((await Save("name", "tk5", "line_printer_port", "0")).Success);
        Assert.Null(ConnectionCommands.FindByName(manager, "tk5")!.LinePrinterPort);
    }

    [AvaloniaFact]
    public void ManageConnectionsHasItOnThePrinterTabOfA3270DisplayOnly()
    {
        var window = new ManageConnectionsWindow(new ConfigurationManager(_path));
        window.Show();
        window.LoadProfileForTesting(Tk5(null));
        window.ShowPrinterTabForTesting();
        StackPanel panel = Find<StackPanel>(window, "LinePrinterPanel");
        Assert.True(panel.IsVisible);
        Assert.False(window.ProfileForTesting.IsDirty);

        // Ticking it fills the usual port in; both are saved with the 3270 connection.
        Find<CheckBox>(window, "LinePrinterCheck").IsChecked = true;
        Assert.True(window.ProfileForTesting.IsDirty);
        HostConfiguration saved = window.ProfileForTesting.ToHostConfiguration();
        Assert.Equal("TN3270", saved.Protocol);
        Assert.True(saved.PrinterEnabled);
        Assert.Equal(1403, saved.LinePrinterPort);
        Assert.Null(saved.LinePrinterHost);

        using (RenderedScreenshot.CaptureWindow(window, "manage-connections-3270-line-printer"))
        {
            // A port that is not one is said, and the stored one stays.
            TextBox port = Find<TextBox>(window, "LinePrinterPortBox");
            TextBlock problem = Find<TextBlock>(window, "LinePrinterProblem");
            Assert.False(problem.IsVisible);
            port.Text = "99999";
            Assert.True(problem.IsVisible);
            Assert.Equal(1403, window.ProfileForTesting.LinePrinterPort);
            port.Text = "1404";
            Assert.False(problem.IsVisible);
            Assert.Equal(1404, window.ProfileForTesting.LinePrinterPort);
        }

        // Opened again it shows what was saved, unchanged.
        window.LoadProfileForTesting(saved);
        Assert.Equal("1403", Find<TextBox>(window, "LinePrinterPortBox").Text);
        Assert.True(Find<CheckBox>(window, "LinePrinterCheck").IsChecked);
        Assert.False(window.ProfileForTesting.IsDirty);

        window.LoadProfileForTesting(new HostConfiguration { Name = "vax", Protocol = "Telnet", EmulatorType = "VT100", Host = "vax.lab", Port = 23 });
        Assert.False(panel.IsVisible);
        window.LoadProfileForTesting(new HostConfiguration { Name = "prt", Protocol = "TN3270", EmulatorType = ConnectionFactory.Ibm3287, Host = "tk5.lab", Port = 3270 });
        Assert.False(panel.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void ManageConnectionsFollowsAPortPluggedInWithoutOpeningTheWindowAgain()
    {
        string[] present = { "COM3" };
        SerialPortList.SourceForTesting = () => present;
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(_path));
            window.Show();
            window.LoadProfileForTesting(new HostConfiguration { Name = "nexys", Protocol = "Serial", EmulatorType = "VT100", PortName = "COM3" });
            window.ShowProtocolTabForTesting();
            ComboBox ports = Find<ComboBox>(window, "SerialPortCombo");
            Assert.Equal(new[] { "COM3" }, ports.ItemsSource);

            present = new[] { "COM11", "COM3" };
            SerialPortList.CheckNow();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(new[] { "COM3", "COM11" }, ports.ItemsSource);
            Assert.Equal("COM3", ports.SelectedItem);
            Assert.Equal("COM3", window.ProfileForTesting.ToHostConfiguration().PortName);
            window.Close();
        }
        finally
        {
            SerialPortList.SourceForTesting = null;
        }
    }

    [AvaloniaFact]
    public void ANewSerialConnectionIsSavedWithThePortTheBoxShows()
    {
        SerialPortList.SourceForTesting = () => new[] { "COM11", "COM3" };
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(_path));
            window.Show();
            window.LoadProfileForTesting(new HostConfiguration { Name = "nexys", Protocol = "Telnet", EmulatorType = "VT100", Host = "x", Port = 23 });
            var all = new List<ILogical>(window.GetLogicalDescendants());
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is RadioButton radio && radio.Content as string == "Serial") radio.IsChecked = true;
            }

            window.ShowProtocolTabForTesting();

            ComboBox ports = Find<ComboBox>(window, "SerialPortCombo");
            Assert.Equal(new[] { "COM3", "COM11" }, ports.ItemsSource);
            Assert.Equal("COM3", ports.SelectedItem);
            Assert.Equal("COM3", window.ProfileForTesting.ToHostConfiguration().PortName);
            window.Close();
        }
        finally
        {
            SerialPortList.SourceForTesting = null;
        }
    }

    [AvaloniaFact]
    public async Task TheMainWindowOpensItWhenItIsSavedOnAndClosesItWhenItIsTakenAway()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await new ConfigurationManager(_path).AddAsync(Tk5(null));

        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = _path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();
            Dispatcher.UIThread.RunJobs();
            await WaitForAsync(() => window.PrintersReadAtStartForTesting);

            // Saved with the printer on, as Manage Connections and CONNSAVE save it.
            ConfigurationManager saved = window.ConfigurationsForTesting;
            HostConfiguration tk5 = ConnectionCommands.FindByName(saved, "TK5")!;
            tk5.LinePrinterPort = port;
            tk5.PrinterEnabled = true;
            string printerId = PrinterConnections.LinePrinterOf(tk5)!.Id;
            Task<TcpClient> accept = listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken).AsTask();
            await saved.UpdateAsync(tk5);
            await WaitForAsync(() => window.PrinterTabOf(printerId)?.IsConnected == true);
            using TcpClient host = await accept.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            // A save that changes nothing about the printer leaves its tab alone.
            object? tab = window.PrinterTabOf(printerId);
            await saved.UpdateAsync(tk5);
            await window.FollowSavedPrintersAsync();
            Assert.Same(tab, window.PrinterTabOf(printerId));

            // The Printers window lists it, and its switch and address are the 3270 connection's.
            Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "printers")).Success);
            PrintersWindow printers = window.LastPrintersWindowForTesting!;
            PrinterRow row = Assert.Single(printers.Rows);
            Assert.Equal("TK5 1403", row.Name);
            Assert.Equal("Connected", row.StateText);
            await printers.SwitchAsync(row, false);
            Assert.Null(window.PrinterTabOf(printerId));
            Assert.False(ConnectionCommands.FindByName(saved, "TK5")!.PrinterEnabled);
            row.Host = "prt.lab";
            row.PortText = "1404";
            Assert.Null(await printers.ApplyAddressAsync(row));
            Assert.Equal("prt.lab", ConnectionCommands.FindByName(saved, "TK5")!.LinePrinterHost);
            Assert.Equal(1404, ConnectionCommands.FindByName(saved, "TK5")!.LinePrinterPort);
            Assert.Equal(3270, ConnectionCommands.FindByName(saved, "TK5")!.Port);

            // On again, then the 3270 connection deleted: its printer goes with it.
            tk5 = ConnectionCommands.FindByName(saved, "TK5")!;
            tk5.LinePrinterHost = null;
            tk5.LinePrinterPort = port;
            tk5.PrinterEnabled = true;
            await saved.UpdateAsync(tk5);
            await WaitForAsync(() => window.PrinterTabOf(printerId)?.IsConnected == true);
            await saved.RemoveAsync(tk5.Id);
            await WaitForAsync(() => window.PrinterTabOf(printerId) == null);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
        }
    }

    // Runs the window's queued work until the condition holds, at most 5 seconds.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition()) return;
            if (DateTime.UtcNow >= end) Assert.Fail("the condition did not hold within 5 seconds");
            await Task.Delay(10);
        }
    }

    private static T Find<T>(ManageConnectionsWindow window, string name)
        where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name) return control;
        }

        throw new Xunit.Sdk.XunitException("no " + typeof(T).Name + " named " + name);
    }
}
