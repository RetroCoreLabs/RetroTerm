//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Font box in Manage Connections and in Quick Connect (Ronny, 29 November 2026): it lists
/// the fonts the chosen terminal offers (TerminalFontChoices), its default first, and what is
/// picked is saved with the connection and handed to the tab it opens.
/// </summary>
[Collection("Avalonia")]
public class FontBoxTests
{
    [AvaloniaFact]
    public void ManageConnectionsOffersTheTerminalsFontsAndSavesTheChoice()
    {
        WithWindow(window =>
        {
            window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2" });
            ComboBox box = Find(window, "FontCombo");
            var listed = (string[])box.ItemsSource!;
            // The terminal's own fonts come first; installed monospaced fonts follow them.
            Assert.Equal(TerminalFontChoices.TrueType, listed[0]);
            Assert.Equal(TerminalFontChoices.Ibm3191, listed[1]);
            Assert.Equal(TerminalFontChoices.TrueType, box.SelectedItem);
            Assert.False(window.ProfileForTesting.IsDirty);

            box.SelectedItem = TerminalFontChoices.Ibm3191;
            HostConfiguration saved = window.ProfileForTesting.ToHostConfiguration();
            Assert.Equal(TerminalFontChoices.Ibm3191, saved.Font);
            Assert.Equal(TerminalFontChoices.Ibm3191, window.ProfileForTesting.ToConnectionParameters().Font);

            // The default is stored as no choice, as every other box stores its first entry.
            box.SelectedItem = TerminalFontChoices.TrueType;
            Assert.Null(window.ProfileForTesting.ToHostConfiguration().Font);
        });
    }

    [AvaloniaFact]
    public void ASavedConnectionsFontIsShownAndATdvDefaultsToItsRom()
    {
        WithWindow(window =>
        {
            window.LoadProfileForTesting(new HostConfiguration { Name = "old", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2", Font = TerminalFontChoices.Ibm3191 });
            Assert.Equal(TerminalFontChoices.Ibm3191, Find(window, "FontCombo").SelectedItem);
            Assert.False(window.ProfileForTesting.IsDirty);

            window.LoadProfileForTesting(new HostConfiguration { Name = "nd", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "TDV2200", Width = 80, Height = 25 });
            ComboBox box = Find(window, "FontCombo");
            var listed = (string[])box.ItemsSource!;
            Assert.Equal(TerminalFontChoices.Tdv2200Rom, listed[0]);
            Assert.Equal(TerminalFontChoices.TrueType, listed[1]);
            Assert.DoesNotContain(TerminalFontChoices.Ibm3191, listed);
            Assert.Equal(TerminalFontChoices.Tdv2200Rom, box.SelectedItem);
        });
    }

    [AvaloniaFact]
    public void QuickConnectOffersTheChosenEmulatorsFontsAndHandsThePickToTheConnection()
    {
        QuickConnectWindow.ForgetLastUsed();
        var window = new QuickConnectWindow();
        window.FindControl<TextBox>("HostBox")!.Text = "nd.lab";
        var emulatorBox = window.FindControl<ComboBox>("EmulatorBox")!;
        var fontBox = window.FindControl<ComboBox>("FontBox")!;

        emulatorBox.SelectedItem = "TDV2215";
        // The shared list (TerminalFontChoices.Listed): the terminal's own fonts first, then the
        // loaded files and installed fonts. FontListOnEverySurfaceTests checks the order.
        Assert.Equal(TerminalFontChoices.Listed("TDV2215"), (string[])fontBox.ItemsSource!);
        Assert.Equal(TerminalFontChoices.Tdv2215Rom, ((string[])fontBox.ItemsSource!)[0]);
        Assert.Equal(TerminalFontChoices.Tdv2215Rom, fontBox.SelectedItem);
        Assert.Null(window.BuildParameters(out _)!.Font);

        fontBox.SelectedItem = TerminalFontChoices.TrueType;
        ConnectionFactory.ConnectionParameters? parameters = window.BuildParameters(out string? error);
        Assert.True(parameters != null, error);
        Assert.Equal(TerminalFontChoices.TrueType, parameters!.Font);

        emulatorBox.SelectedItem = "VT100";
        Assert.Equal(TerminalFontChoices.Listed("VT100"), (string[])fontBox.ItemsSource!);
        Assert.Equal(TerminalFontChoices.TrueType, ((string[])fontBox.ItemsSource!)[0]);
    }

    private static void WithWindow(System.Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermFontBox-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            window.ShowTerminalTabForTesting();
            window.Show();
            test(window);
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

    private static ComboBox Find(ManageConnectionsWindow window, string name)
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is ComboBox combo && combo.Name == name)
            {
                return combo;
            }
        }

        throw new Xunit.Sdk.XunitException("no ComboBox named " + name);
    }
}
