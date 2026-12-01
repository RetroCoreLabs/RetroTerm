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
/// The TLS ticks on the Protocol tab of Manage Connections (Ronny, 30 November 2026): "Use TLS"
/// and, under it, "Accept an invalid certificate", greyed out until TLS is ticked. They hold the
/// same two settings as CONNSAVE tls and tls_accept_invalid, and show on Telnet and TN3270
/// connections only.
/// </summary>
[Collection("Avalonia")]
public class TlsConnectionWindowTests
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
    public async Task TheTlsTicksRoundTripThroughCommandWindowAndFile()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTlsWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            // Saved by the command, as a script or an MCP call saves it.
            var manager = new ConfigurationManager(path);
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                .Set("name", "secure").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "992")
                .Set(Ibm3270ConnectionSettings.TlsArgument, "true"));
            Assert.True(saved.Success, saved.Error);

            // Read back by the window: TLS ticked, accepting not ticked but usable, and opening
            // is not a change.
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            var window = new ManageConnectionsWindow(reread);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(reread, "secure")!);
            window.ShowProtocolTabForTesting();
            window.Show();
            CheckBox useTls = FindNamed<CheckBox>(window, "UseTlsCheck")!;
            CheckBox acceptInvalid = FindNamed<CheckBox>(window, "TlsAcceptInvalidCheck")!;
            Assert.True(useTls.IsChecked);
            Assert.Equal(ManageConnectionsWindow.UseTlsText, useTls.Content);
            Assert.False(acceptInvalid.IsChecked);
            Assert.True(acceptInvalid.IsEnabled);
            Assert.Equal(ManageConnectionsWindow.TlsAcceptInvalidText, acceptInvalid.Content);
            Assert.True(!window.ProfileForTesting.IsDirty, ConnSave3270WindowTests.ChangedFields(window.ProfileForTesting));

            // Ticking "accept" is a change and is stored.
            acceptInvalid.IsChecked = true;
            Assert.True(window.ProfileForTesting.IsDirty);
            Assert.True(window.ProfileForTesting.TlsAcceptInvalidCertificate);

            // A picture of the Protocol tab, to look at (images\rendered).
            using (var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window))
            {
                string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(TlsConnectionWindowTests).Assembly.Location)!,
                    "..", "..", "..", "Avalonia", "images", "rendered");
                System.IO.Directory.CreateDirectory(folder);
                using var file = System.IO.File.Create(System.IO.Path.Combine(folder, "manage-connections-tls.png"));
                frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }

            await reread.UpdateAsync(window.ProfileForTesting.ToHostConfiguration());
            var again = new ConfigurationManager(path);
            await again.LoadAsync();
            Assert.True(ConnectionCommands.FindByName(again, "secure")!.TlsAcceptInvalidCertificate);

            // Unticking TLS greys out the second tick and stores no choice for TLS.
            useTls.IsChecked = false;
            Assert.False(acceptInvalid.IsEnabled);
            Assert.Null(window.ProfileForTesting.UseTls);

            // A connection built from the window with TLS off is plain, whatever the second tick says.
            Assert.False(window.ProfileForTesting.ToHostConfiguration().ToConnectionParameters().TlsAcceptInvalidCertificate);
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

    [AvaloniaFact]
    public async Task TheStartTlsTickRoundTripsThroughCommandWindowAndFile()
    {
        // tls=starttls (1 December 2026) is "Use TLS" with "Start with STARTTLS" under it.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermStartTlsWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var manager = new ConfigurationManager(path);
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                .Set("name", "secure").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "23")
                .Set(Ibm3270ConnectionSettings.TlsArgument, Ibm3270ConnectionSettings.TlsStartTls));
            Assert.True(saved.Success, saved.Error);

            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            var window = new ManageConnectionsWindow(reread);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(reread, "secure")!);
            window.ShowProtocolTabForTesting();
            window.Show();
            CheckBox useTls = FindNamed<CheckBox>(window, "UseTlsCheck")!;
            CheckBox startTls = FindNamed<CheckBox>(window, "TlsStartTlsCheck")!;
            Assert.True(useTls.IsChecked);
            Assert.True(startTls.IsChecked);
            Assert.True(startTls.IsEnabled);
            Assert.Equal(ManageConnectionsWindow.TlsStartTlsText, startTls.Content);
            Assert.True(!window.ProfileForTesting.IsDirty, ConnSave3270WindowTests.ChangedFields(window.ProfileForTesting));
            Assert.True(window.ProfileForTesting.ToHostConfiguration().ToConnectionParameters().TlsStartTls);

            // Unticking STARTTLS is TLS from the first byte, stored and read back.
            startTls.IsChecked = false;
            Assert.True(window.ProfileForTesting.IsDirty);
            Assert.Null(window.ProfileForTesting.TlsStartTls);
            await reread.UpdateAsync(window.ProfileForTesting.ToHostConfiguration());
            var again = new ConfigurationManager(path);
            await again.LoadAsync();
            HostConfiguration stored = ConnectionCommands.FindByName(again, "secure")!;
            Assert.True(stored.UseTls);
            Assert.Null(stored.TlsStartTls);

            // Ticked again, then TLS unticked: greyed out, and the connection is plain.
            startTls.IsChecked = true;
            Assert.True(window.ProfileForTesting.TlsStartTls);
            useTls.IsChecked = false;
            Assert.False(startTls.IsEnabled);
            Assert.False(window.ProfileForTesting.ToHostConfiguration().ToConnectionParameters().TlsStartTls);
            Assert.False(window.ProfileForTesting.ToHostConfiguration().ToConnectionParameters().UseTls);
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
    public async Task TheTlsTicksShowOnTelnetAndTn3270Only(string protocol, string emulator, bool shown)
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTlsWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "c", Protocol = protocol, EmulatorType = emulator, Host = "localhost", Port = 23 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "c")!);
            window.ShowProtocolTabForTesting();

            Assert.Equal(shown, FindNamed<CheckBox>(window, "UseTlsCheck") != null);
            Assert.Equal(shown, FindNamed<CheckBox>(window, "TlsAcceptInvalidCheck") != null);
            Assert.Equal(shown, FindNamed<CheckBox>(window, "TlsStartTlsCheck") != null);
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
