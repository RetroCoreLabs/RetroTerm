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
using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Desktop;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// ui.printers.list, ui.printers.switch and ui.printers.address: the Printers window's work, done
/// by a script or over MCP (PLAN.md Q5c, every 3270 feature reachable over MCP, 26 December 2026).
/// Driven only through the commands, the way MCP drives them; no Printers window is opened.
/// </summary>
[Collection("Avalonia")]
public sealed class PrinterUiCommandsTests : IDisposable
{
    // As PrintersWindowTests: a printer switched on writes to the print folder, so each test has
    // one of its own and the user's setting is put back.
    private readonly string _printFolder = Path.Combine(Path.GetTempPath(), "RetroTermPrinterCommands-" + Guid.NewGuid().ToString("N"));
    private readonly string _printFolderBefore = RetroTerm.Desktop.Themes.ThemeManager.Instance.PrintFolder;

    public PrinterUiCommandsTests()
    {
        Directory.CreateDirectory(_printFolder);
        RetroTerm.Desktop.Themes.ThemeManager.Instance.SetPrintFolder(_printFolder, persist: false);
    }

    public void Dispose()
    {
        RetroTerm.Desktop.Themes.ThemeManager.Instance.SetPrintFolder(_printFolderBefore, persist: false);
        if (Directory.Exists(_printFolder)) Directory.Delete(_printFolder, recursive: true);
    }

    private static async Task<string> SavedPrintersFileAsync(int linePrinterPort)
    {
        string path = Path.Combine(Path.GetTempPath(), "RetroTermPrinterCommands-" + Guid.NewGuid().ToString("N") + ".json");
        var configs = new ConfigurationManager(path);
        await configs.AddAsync(new HostConfiguration { Name = "1403", Host = "127.0.0.1", Port = linePrinterPort, Protocol = "LinePrinter", EmulatorType = "IBM-1403" });
        await configs.AddAsync(new HostConfiguration { Name = "3287", Host = "127.0.0.1", Port = 1, Protocol = "TN3270", EmulatorType = "IBM-3287-1" });
        await configs.AddAsync(new HostConfiguration { Name = "D100", Host = "d100", Port = 9010, Protocol = "Telnet" });
        return path;
    }

    // A ui command with several arguments, through the window's own registry as MCP runs it.
    private static Task<CommandResult> Run(MainWindow window, string name, params string[] pairs)
    {
        var args = new CommandArgs();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            args.Set(pairs[i], pairs[i + 1]);
        }

        return window.RunUiCommandAsync(name, args);
    }

    [AvaloniaFact]
    public async Task ListSwitchAndAddressWorkWithoutThePrintersWindow()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string path = await SavedPrintersFileAsync(1);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();

            // Only the two printers, both off; the terminal is not one.
            CommandResult list = await window.RunUiCommandAsync("ui.printers.list");
            Assert.True(list.Success, list.Error);
            Assert.Equal("1403: off, Off, 127.0.0.1:1\n3287: off, Off, 127.0.0.1:1", list.Output);

            // A name that is no printer is refused, naming the ones there are.
            CommandResult unknown = await Run(window, "ui.printers.switch", "name", "D100", "on", "true");
            Assert.False(unknown.Success);
            Assert.Equal("there is no printer D100; there are 1403, 3287", unknown.Error);

            // A bad port is refused with the window's own words; a good address is saved.
            CommandResult badPort = await Run(window, "ui.printers.address", "name", "1403", "host", "127.0.0.1", "port", "70000");
            Assert.False(badPort.Success);
            Assert.Equal("the port must be a number from 1 to 65535", badPort.Error);
            CommandResult address = await Run(window, "ui.printers.address",
                "name", "1403", "host", "127.0.0.1", "port", port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.True(address.Success, address.Error);

            // On connects it (case does not matter in the name) and is saved; off disconnects.
            Task<TcpClient> accept = listener.AcceptTcpClientAsync();
            CommandResult on = await Run(window, "ui.printers.switch", "name", "1403", "on", "true");
            Assert.True(on.Success, on.Error);
            using (TcpClient host = await accept.WaitAsync(TimeSpan.FromSeconds(5)))
            {
                Dispatcher.UIThread.RunJobs();
                CommandResult connected = await window.RunUiCommandAsync("ui.printers.list");
                // The reason a connected printer gives is where it is connected (the Printers
                // window shows the same).
                Assert.Equal("1403: on, Connected (127.0.0.1:" + port + "), 127.0.0.1:" + port + "\n3287: off, Off, 127.0.0.1:1",
                    connected.Output);
            }

            CommandResult off = await Run(window, "ui.printers.switch", "name", "1403", "on", "false");
            Assert.True(off.Success, off.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.StartsWith("1403: off, Off, ", (await window.RunUiCommandAsync("ui.printers.list")).Output);
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            int savedPort = -1;
            for (int i = 0; i < reread.Configurations.Count; i++)
            {
                if (reread.Configurations[i].Name == "1403") savedPort = reread.Configurations[i].Port;
            }
            Assert.Equal(port, savedPort);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task TheJobLogIsListedNewestFirstAsTheWindowShowsIt()
    {
        // Two jobs in the log of the print folder every printer here uses (none names its own).
        RetroTerm.Core.Terminal.Printing.PrinterJobLog.Append(_printFolder, "1403",
            new RetroTerm.Core.Terminal.Printing.PrinterJobRecord(1, new DateTime(2026, 12, 26, 10, 0, 0), 3, "quiet time", false, "saved"));
        RetroTerm.Core.Terminal.Printing.PrinterJobLog.Append(_printFolder, "3287",
            new RetroTerm.Core.Terminal.Printing.PrinterJobRecord(2, new DateTime(2026, 12, 26, 11, 30, 0), 1, "the host", true, "no printer"));

        string path = await SavedPrintersFileAsync(1);
        string? before = MainWindow.ConfigPathForTesting;
        MainWindow.ConfigPathForTesting = path;
        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await window.LoadSavedConnectionsForTesting();

            CommandResult jobs = await window.RunUiCommandAsync("ui.printers.jobs");
            Assert.True(jobs.Success, jobs.Error);
            Assert.Equal(
                "2026-12-26 11:30:00 3287 job 2, 1 page, ended by the host, FAILED: no printer\n"
                + "2026-12-26 10:00:00 1403 job 1, 3 pages, ended by quiet time: saved",
                jobs.Output);

            // The window's Job log page reads the same place and shows the same two, in the same order.
            Assert.True((await window.RunUiCommandAsync("ui.tool.open", "tool", "printers")).Success);
            Dispatcher.UIThread.RunJobs();
            var rows = window.LastPrintersWindowForTesting!.JobRows;
            Assert.Equal(2, rows.Count);
            Assert.Equal(new DateTime(2026, 12, 26, 11, 30, 0), rows[0].Time);
            Assert.Equal(new DateTime(2026, 12, 26, 10, 0, 0), rows[1].Time);
        }
        finally
        {
            window.Close();
            MainWindow.ConfigPathForTesting = before;
            File.Delete(path);
        }
    }
}
