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
using Avalonia.VisualTree;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Transfer;
using RetroTerm.Desktop.ViewModels;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// The IND$FILE host type in the windows (Ronny, 30 November 2026): the IBM Host Files window
    /// and the Transfer dialog start at the connection's host type, offer the three, and the Host
    /// Files window shows only the record fields the chosen host takes. The connection window's
    /// view model keeps and saves the setting.
    /// </summary>
    [Collection("Avalonia")]
    public class HostFileTransferHostTypeWindowTests
    {
        private static T? Find<T>(Window window, string name) where T : Control
        {
            var all = new List<global::Avalonia.Visual>(window.GetVisualDescendants());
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
        public async Task TheHostFilesWindowStartsAtTheConnectionsHostAndShowsOnlyItsFields()
        {
            var (session, _, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            emulator.HostType = HostFileTransferHost.Cms;
            var window = new HostFilesWindow(session, "VM");
            window.Show();

            ComboBox host = Find<ComboBox>(window, "HostTypeBox")!;
            Assert.Equal(3, host.Items.Count);
            Assert.Equal(HostFileTransferHost.Cms, window.SelectedHost);
            Assert.Equal((true, true, false), window.RecordFieldsShown);
            Assert.Equal(HostFilesWindow.ReadyHint(HostFileTransferHost.Cms), window.StatusText);
            using (var shot = RenderedScreenshot.CaptureWindow(window, "host-files-window-cms"))
            {
                Assert.NotNull(shot);
            }

            window.Fill("SALES", false, "F", "80", "3120");
            window.ChooseHost(HostFileTransferHost.Cics);
            Assert.Equal((false, false, false), window.RecordFieldsShown);
            Assert.Equal(HostFilesWindow.DataSetLabel(HostFileTransferHost.Cics), FindLabel(window, HostFilesWindow.DataSetLabel(HostFileTransferHost.Cics)));
            using (var shot = RenderedScreenshot.CaptureWindow(window, "host-files-window-cics"))
            {
                Assert.NotNull(shot);
            }

            // A field hidden for CICS was emptied, so coming back to TSO shows nothing left over.
            window.ChooseHost(HostFileTransferHost.Tso);
            Assert.Equal((true, true, true), window.RecordFieldsShown);
            Assert.Equal(string.Empty, Find<TextBox>(window, "RecfmBox")!.Text);
            Assert.Equal(string.Empty, Find<TextBox>(window, "BlksizeBox")!.Text);
            window.Close();
        }

        [AvaloniaFact]
        public async Task TheHostFilesWindowRefusesWithTheChosenHostsWords()
        {
            // TSO's READY on screen, CICS chosen: a CICS transfer needs a cleared screen.
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            var window = new HostFilesWindow(session, "CICS");
            window.Show();
            window.ChooseHost(HostFileTransferHost.Cics);
            window.Fill("SALES", false, string.Empty, string.Empty, string.Empty);

            await window.ViewAsync();

            Assert.Equal(HostFileTransfer.CicsNotReadyMessage, window.StatusText);
            Assert.Empty(connection.GetSentData());
            window.Close();
        }

        [AvaloniaFact]
        public void TheTransferDialogPassesTheChosenHostOn()
        {
            var dialog = new HostFileTransferDialog(true, HostFileTransferHost.Cms);
            Assert.Equal(HostFileTransferHost.Cms, dialog.SelectedHost);
            dialog.Fill("C:\\temp\\hello.txt", "HELLO TEXT A", false, string.Empty);
            CommandArgs? args = dialog.ArgsFromFields();
            Assert.Equal("cms", args!.GetString(HostFileTransfer.HostArgument));

            dialog.ChooseHost(HostFileTransferHost.Cics);
            Assert.Equal("cics", dialog.ArgsFromFields()!.GetString(HostFileTransfer.HostArgument));

            // The old constructor is TSO, as before host types.
            Assert.Equal(HostFileTransferHost.Tso, new HostFileTransferDialog(false).SelectedHost);
        }

        [AvaloniaFact]
        public void TheConnectionKeepsAndSavesTheHostType()
        {
            var profile = new ConnectionProfileViewModel();
            profile.LoadFromConfiguration(new HostConfiguration { Name = "vm", Protocol = "TN3270", Host = "localhost", Port = 3270, Ibm3270FileTransferHost = "cms" });
            profile.MarkClean();
            Assert.Equal("cms", profile.Ibm3270FileTransferHost);
            Assert.False(profile.IsDirty);

            profile.Ibm3270FileTransferHost = "cics";
            Assert.True(profile.IsDirty);
            Assert.Equal("cics", profile.ToHostConfiguration().Ibm3270FileTransferHost);

            profile.Ibm3270FileTransferHost = null;
            Assert.Null(profile.ToHostConfiguration().Ibm3270FileTransferHost);
        }

        [AvaloniaFact]
        public void TheProtocolTabOffersTheHostTypeAndSavesIt()
        {
            // A configuration file of its own in %TEMP%, never the user's real one.
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermHostTypeWindow-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var window = new ManageConnectionsWindow(new ConfigurationManager(path));
                window.Show();
                window.LoadProfileForTesting(new HostConfiguration { Name = "vm", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2", Ibm3270FileTransferHost = "cms" });
                window.ShowProtocolTabForTesting();
                ComboBox combo = Find<ComboBox>(window, "FileTransferHostCombo")!;
                Assert.Equal(3, combo.Items.Count);
                Assert.Equal((int)HostFileTransferHost.Cms, combo.SelectedIndex);
                Assert.False(window.ProfileForTesting.IsDirty);

                combo.SelectedIndex = (int)HostFileTransferHost.Cics;
                Assert.Equal("cics", window.ProfileForTesting.ToHostConfiguration().Ibm3270FileTransferHost);
                combo.SelectedIndex = (int)HostFileTransferHost.Tso;
                Assert.Null(window.ProfileForTesting.ToHostConfiguration().Ibm3270FileTransferHost);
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

        private static string? FindLabel(Window window, string text)
        {
            var all = new List<global::Avalonia.Visual>(window.GetVisualDescendants());
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is TextBlock block && block.Text == text && block.IsVisible)
                {
                    return block.Text;
                }
            }

            return null;
        }
    }
}
