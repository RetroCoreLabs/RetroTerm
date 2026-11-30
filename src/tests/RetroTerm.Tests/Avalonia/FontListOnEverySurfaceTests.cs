//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Every place a font is picked shows the same list: the connection window, Quick Connect and
/// the View, Font menu of a tab. Before 30 November 2026 Quick Connect and the menu showed only
/// the built-in fonts, while the connection window and the FONT command also took installed
/// monospaced fonts and loaded font files (commit dd1e3b9). The list now comes from one place,
/// <see cref="TerminalFontChoices.Listed"/>.
/// </summary>
/// <remarks>
/// A catalogue of the test's own is used, so the expected list does not depend on which fonts
/// this computer has installed. It is put back afterwards.
/// </remarks>
[Collection("Avalonia")]
public sealed class FontListOnEverySurfaceTests : IDisposable
{
    private readonly IInstalledFontCatalogue? _before = TerminalFontChoices.Catalogue;

    public FontListOnEverySurfaceTests()
    {
        TerminalFontChoices.Catalogue = new FixedCatalogue();
    }

    public void Dispose()
    {
        TerminalFontChoices.Catalogue = _before;
    }

    private static readonly string[] Expected3270 =
    {
        TerminalFontChoices.TrueType, TerminalFontChoices.Ibm3191, "file:mine.ttf", "Consolas", "Lucida Console",
    };

    private static readonly string[] ExpectedVt100 =
    {
        TerminalFontChoices.TrueType, "file:mine.ttf", "Consolas", "Lucida Console",
    };

    [AvaloniaFact]
    public void ListedPutsTheTerminalsOwnFontsFirstThenFilesThenInstalledFonts()
    {
        Assert.Equal(Expected3270, TerminalFontChoices.Listed("IBM-3278-2"));
        Assert.Equal(ExpectedVt100, TerminalFontChoices.Listed("VT100"));

        TerminalFontChoices.Catalogue = null;
        Assert.Equal(new[] { TerminalFontChoices.TrueType, TerminalFontChoices.Ibm3191 }, TerminalFontChoices.Listed("IBM-3278-2"));
    }

    [AvaloniaFact]
    public void QuickConnectListsInstalledFontsAndLoadedFiles()
    {
        QuickConnectWindow.ForgetLastUsed();
        var window = new QuickConnectWindow();
        window.FindControl<TextBox>("HostBox")!.Text = "vax.lab";
        var emulatorBox = window.FindControl<ComboBox>("EmulatorBox")!;
        var fontBox = window.FindControl<ComboBox>("FontBox")!;

        emulatorBox.SelectedItem = "VT100";

        Assert.Equal(ExpectedVt100, (string[])fontBox.ItemsSource!);
        Assert.True(fontBox.IsEnabled);

        // An installed font picked here reaches the connection.
        fontBox.SelectedItem = "Consolas";
        var parameters = window.BuildParameters(out string? error);
        Assert.True(parameters != null, error);
        Assert.Equal("Consolas", parameters!.Font);
    }

    [AvaloniaFact]
    public void TheFontMenuOfATabListsInstalledFontsAndLoadedFiles()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var tab = window.AddTabForTesting("localhost:23", "VT100");
            window.SelectTabForTesting(tab);

            Assert.Equal(ExpectedVt100, window.FontMenuForTesting().ToArray());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheConnectionWindowShowsTheSameListAndItsLoadEntry()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermFontList-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            window.ShowTerminalTabForTesting();
            window.Show();
            window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2" });

            var listed = (string[])Find(window, "FontCombo").ItemsSource!;

            // The shared list, then one entry of this window's own that loads a font file.
            Assert.Equal(Expected3270.Length + 1, listed.Length);
            for (int i = 0; i < Expected3270.Length; i++)
            {
                Assert.Equal(Expected3270[i], listed[i]);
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

    /// <summary>
    /// Two installed fonts and one loaded file, the same on every computer.
    /// </summary>
    private sealed class FixedCatalogue : IInstalledFontCatalogue
    {
        private static readonly string[] Families = { "Consolas", "Lucida Console" };
        private static readonly string[] Files = { "file:mine.ttf" };

        public IReadOnlyList<string> MonospacedFamilies => Families;

        public IReadOnlyList<string> LoadedFiles => Files;

        public string? CheckFont(string name, out string? canonical)
        {
            for (int i = 0; i < Families.Length; i++)
            {
                if (string.Equals(Families[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    canonical = Families[i];
                    return null;
                }
            }

            if (string.Equals(Files[0], name, StringComparison.OrdinalIgnoreCase))
            {
                canonical = Files[0];
                return null;
            }

            canonical = null;
            return "no font of that name";
        }
    }
}
