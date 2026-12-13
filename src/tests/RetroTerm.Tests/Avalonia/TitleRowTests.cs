//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The app name is shown once (UI style guide section 12, Ronny 2 December 2026): the Windows
/// title bar says "RetroTerm - tab". RetroTerm's own title row holds only the side-panel button and
/// the menu: no connection box (the bottom status bar has that, Ronny 13 December 2026).
/// </summary>
[Collection("Avalonia")]
public sealed class TitleRowTests
{
    [AvaloniaFact]
    public async Task TheTitleRowShowsNeitherTheConnectionNorTheAppName()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(TitleRowSays(window, "No connection"), "the title row repeats the bottom bar's No connection");
            Assert.Equal("RetroTerm", window.Title);

            TabSession tab = window.AddTabForTesting("d100:9010", "TDV2200");
            var connection = new InMemoryConnection();
            await tab.Session.ConnectAsync(connection);
            window.SelectTabForTesting(tab);
            Dispatcher.UIThread.RunJobs();

            Assert.False(TitleRowSays(window, tab.Title), "the title row repeats the connection the bottom bar shows");
            Assert.Equal("RetroTerm - " + tab.Title, window.Title);
            Assert.False(TitleRowSays(window, "RetroTerm"), "the title row repeats the app name");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheTitleRowIsDrawnInTheDarkAndTheLightTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "title-row-dark", "title-row-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 900, Height = 300 };
                window.Show();
                try
                {
                    TabSession tab = window.AddTabForTesting("d100:9010", "TDV2200");
                    await tab.Session.ConnectAsync(new InMemoryConnection());
                    window.SelectTabForTesting(tab);
                    Dispatcher.UIThread.RunJobs();
                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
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
        }
    }

    // Whether any text in the title row (the menu headers) contains the words.
    private static bool TitleRowSays(Window window, string words)
    {
        // The title row is RetroFrame's (AppFrame builds it in code, named TitleRow), so it is
        // found in the visual tree rather than by the window's own names.
        global::Avalonia.Visual row = FindNamed(window, "TitleRow")!;
        Assert.NotNull(row);
        using IEnumerator<global::Avalonia.Visual> all = global::Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(row).GetEnumerator();
        while (all.MoveNext())
        {
            if (all.Current is TextBlock text && text.Text != null && text.Text.Contains(words, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    // The first control under the window with the name, searching the whole visual tree.
    internal static Control? FindNamed(global::Avalonia.Visual root, string name)
    {
        using IEnumerator<global::Avalonia.Visual> all = global::Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).GetEnumerator();
        while (all.MoveNext())
        {
            if (all.Current is Control control && control.Name == name)
                return control;
        }

        return null;
    }
}
