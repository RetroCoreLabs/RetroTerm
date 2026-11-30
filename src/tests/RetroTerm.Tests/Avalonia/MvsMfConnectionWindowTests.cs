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
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.Protocols;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// mvsMF on a TN3270 connection, in Manage Connections: the tick, the address, the user ID and
/// the Find button (PLAN.md, Ronny's decisions of 28 November 2026). The Find button is pointed at
/// an in-process HTTP host that answers as the measured mvsMF container does.
/// </summary>
[Collection("Avalonia")]
public class MvsMfConnectionWindowTests
{
    private static T FindNamed<T>(Window window, string name) where T : Control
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

    private static string NewPath() =>
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermMvsMf-" + System.Guid.NewGuid().ToString("N") + ".json");

    [AvaloniaFact]
    public async Task TheTickAddressAndUserRoundTripThroughWindowAndFile()
    {
        string path = NewPath();
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "tk5", Protocol = "TN3270", EmulatorType = "IBM-3278-2", Host = "localhost", Port = 3270 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "tk5")!);
            window.ShowProtocolTabForTesting();
            window.Show();

            CheckBox tick = FindNamed<CheckBox>(window, "MvsMfCheck");
            TextBox url = FindNamed<TextBox>(window, "MvsMfUrlBox");
            TextBox user = FindNamed<TextBox>(window, "MvsMfUserBox");
            Assert.False(tick.IsChecked == true);
            Assert.Equal("", url.Text);
            Assert.False(window.ProfileForTesting.IsDirty, ConnSave3270WindowTests.ChangedFields(window.ProfileForTesting));

            tick.IsChecked = true;
            url.Text = " http://localhost:28080 ";
            user.Text = "HERC01";
            Assert.True(window.ProfileForTesting.IsDirty);
            await manager.UpdateAsync(window.ProfileForTesting.ToHostConfiguration());
            window.Close();

            var again = new ConfigurationManager(path);
            await again.LoadAsync();
            HostConfiguration stored = ConnectionCommands.FindByName(again, "tk5")!;
            Assert.True(stored.MvsMfEnabled);
            Assert.Equal("http://localhost:28080", stored.MvsMfUrl);
            Assert.Equal("HERC01", stored.MvsMfUser);

            // Opened again, the boxes show what was stored and nothing reads as changed.
            var window2 = new ManageConnectionsWindow(again);
            window2.LoadProfileForTesting(stored);
            window2.ShowProtocolTabForTesting();
            window2.Show();
            Assert.True(FindNamed<CheckBox>(window2, "MvsMfCheck").IsChecked == true);
            Assert.Equal("http://localhost:28080", FindNamed<TextBox>(window2, "MvsMfUrlBox").Text);
            Assert.Equal("HERC01", FindNamed<TextBox>(window2, "MvsMfUserBox").Text);
            Assert.False(window2.ProfileForTesting.IsDirty, ConnSave3270WindowTests.ChangedFields(window2.ProfileForTesting));
            window2.Close();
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
    public async Task TheFindButtonFillsTheAddressAndTicksTheBoxWhenMvsMfAnswers()
    {
        string path = NewPath();
        using var host = new FakeHttpHost(MvsMfDiscoveryTests.MvsMfUnauthorized);
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "tk5", Protocol = "TN3270", EmulatorType = "IBM-3278-2", Host = "127.0.0.1", Port = 3270 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "tk5")!);
            window.ShowProtocolTabForTesting();
            window.SetMvsMfDiscoveryPortsForTesting(new[] { host.Port });
            window.Show();

            Button find = FindNamed<Button>(window, "MvsMfFindButton");
            find.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await window.MvsMfDiscoveryForTesting;

            string expected = "http://127.0.0.1:" + host.Port;
            Assert.Equal(expected, FindNamed<TextBox>(window, "MvsMfUrlBox").Text);
            Assert.True(FindNamed<CheckBox>(window, "MvsMfCheck").IsChecked == true);
            Assert.Equal(expected, window.ProfileForTesting.MvsMfUrl);
            Assert.True(window.ProfileForTesting.MvsMfEnabled);
            TextBlock result = FindNamed<TextBlock>(window, "MvsMfFindResult");
            Assert.True(result.IsVisible);
            Assert.StartsWith("Found mvsMF at " + expected, result.Text, System.StringComparison.Ordinal);
            Assert.Equal("GET /zosmf/info HTTP/1.1", host.FirstRequestLine);

            using (var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window))
            {
                string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(MvsMfConnectionWindowTests).Assembly.Location)!,
                    "..", "..", "..", "Avalonia", "images", "rendered");
                System.IO.Directory.CreateDirectory(folder);
                using var file = System.IO.File.Create(System.IO.Path.Combine(folder, "manage-connections-3270-mvsmf.png"));
                frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }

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
    public async Task TheFindButtonSaysSoWhenNothingAnswersAndLeavesTheBoxesAlone()
    {
        string path = NewPath();
        using var host = new FakeHttpHost("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "tk5", Protocol = "TN3270", EmulatorType = "IBM-3278-2", Host = "127.0.0.1", Port = 3270 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "tk5")!);
            window.ShowProtocolTabForTesting();
            window.SetMvsMfDiscoveryPortsForTesting(new[] { host.Port });
            window.Show();

            FindNamed<Button>(window, "MvsMfFindButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await window.MvsMfDiscoveryForTesting;

            Assert.Equal("", FindNamed<TextBox>(window, "MvsMfUrlBox").Text);
            Assert.False(FindNamed<CheckBox>(window, "MvsMfCheck").IsChecked == true);
            string text = FindNamed<TextBlock>(window, "MvsMfFindResult").Text ?? "";
            Assert.StartsWith("No mvsMF found on 127.0.0.1.", text, System.StringComparison.Ordinal);
            Assert.Contains("port " + host.Port + ": 404, not mvsMF", text, System.StringComparison.Ordinal);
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
    public async Task ATelnetConnectionHasNoMvsMfTick()
    {
        string path = NewPath();
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.AddAsync(new HostConfiguration { Name = "vt", Protocol = "Telnet", EmulatorType = "VT100", Host = "localhost", Port = 23 });
            var window = new ManageConnectionsWindow(manager);
            window.LoadProfileForTesting(ConnectionCommands.FindByName(manager, "vt")!);
            window.ShowProtocolTabForTesting();
            var all = new List<ILogical>(window.GetLogicalDescendants());
            for (int i = 0; i < all.Count; i++)
            {
                Assert.False(all[i] is CheckBox box && box.Name == "MvsMfCheck", "a Telnet connection shows the mvsMF tick");
            }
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
