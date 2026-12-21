//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The keepalive box on the Protocol tab of Manage Connections: seconds between telnet NOPs,
/// the same setting as CONNSAVE keepalive, shown on Telnet and TN3270 connections only. Empty
/// is off; a number outside 10 to 3600 is said under the box and not stored.
/// </summary>
[Collection("Avalonia")]
public class KeepaliveConnectionWindowTests
{
    private static T? FindNamed<T>(Window window, string name) where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name)
            {
                return control;
            }
        }

        return null;
    }

    [AvaloniaFact]
    public async Task TheKeepaliveBoxRoundTripsThroughCommandWindowAndFile()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermKeepaliveWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            // Saved by the command, as a script or an MCP call saves it.
            var manager = new ConfigurationManager(path);
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                .Set("name", "mvs").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                .Set(Ibm3270ConnectionSettings.KeepaliveArgument, "240"));
            Assert.True(saved.Success, saved.Error);

            // Read back by the window: the box shows 240, and opening is not a change.
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            var window = new ManageConnectionsWindow(reread);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(reread, "mvs")!);
            window.ShowProtocolTabForTesting();
            window.Show();
            TextBox box = FindNamed<TextBox>(window, "KeepaliveBox")!;
            TextBlock problem = FindNamed<TextBlock>(window, "KeepaliveProblem")!;
            Assert.Equal("240", box.Text);
            Assert.False(problem.IsVisible);
            Assert.True(!window.ProfileForTesting.IsDirty, ConnSave3270WindowTests.ChangedFields(window.ProfileForTesting));

            // Too short: said under the box, and the setting stays 240.
            box.Text = "5";
            Assert.True(problem.IsVisible);
            Assert.Equal("keepalive must be 0 (off) or from 10 to 3600 seconds, not 5", problem.Text);
            Assert.Equal(240, window.ProfileForTesting.KeepaliveSeconds);

            // Not a number: said too.
            box.Text = "often";
            Assert.Equal("The keepalive must be a number of seconds, not often.", problem.Text);

            // A good value is stored and is a change.
            box.Text = "60";
            Assert.False(problem.IsVisible);
            Assert.Equal(60, window.ProfileForTesting.KeepaliveSeconds);
            Assert.True(window.ProfileForTesting.IsDirty);

            // A picture of the Protocol tab, to look at (images\rendered).
            using (var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window))
            {
                string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(KeepaliveConnectionWindowTests).Assembly.Location)!,
                    "..", "..", "..", "Avalonia", "images", "rendered");
                System.IO.Directory.CreateDirectory(folder);
                using var file = System.IO.File.Create(System.IO.Path.Combine(folder, "manage-connections-keepalive.png"));
                frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }

            await reread.UpdateAsync(window.ProfileForTesting.ToHostConfiguration());
            var again = new ConfigurationManager(path);
            await again.LoadAsync();
            Assert.Equal(60, ConnectionCommands.FindByName(again, "mvs")!.KeepaliveSeconds);

            // Emptied: no choice, which since Ronny's decision of 21 December 2026 is the default
            // of off (it was 240 seconds from 30 November).
            box.Text = "";
            Assert.Null(window.ProfileForTesting.KeepaliveSeconds);
            Assert.Equal(RetroTerm.Core.Protocols.TelnetKeepalive.Off, window.ProfileForTesting.ToHostConfiguration().ToConnectionParameters().KeepaliveSeconds);

            // 0: off, stored as 0 so it is still off after a save and a load.
            box.Text = "0";
            Assert.False(problem.IsVisible);
            Assert.Equal(0, window.ProfileForTesting.KeepaliveSeconds);
            await reread.UpdateAsync(window.ProfileForTesting.ToHostConfiguration());
            var offAgain = new ConfigurationManager(path);
            await offAgain.LoadAsync();
            HostConfiguration offStored = ConnectionCommands.FindByName(offAgain, "mvs")!;
            Assert.Equal(0, offStored.KeepaliveSeconds);
            Assert.Equal(0, offStored.ToConnectionParameters().KeepaliveSeconds);
            window.Close();
        }
        finally
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }

    [AvaloniaTheory]
    [InlineData("Telnet", "VT100", true)]
    [InlineData("TN3270", "IBM-3287-1", true)]
    [InlineData("SSH", "VT100", false)]
    [InlineData("LinePrinter", "IBM-1403", false)]
    public async Task TheKeepaliveBoxShowsOnTelnetAndTn3270Only(string protocol, string emulator, bool shown)
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermKeepaliveWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "c", Protocol = protocol, EmulatorType = emulator, Host = "localhost", Port = 23 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "c")!);
            window.ShowProtocolTabForTesting();

            Assert.Equal(shown, FindNamed<TextBox>(window, "KeepaliveBox") != null);
        }
        finally
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }
}
