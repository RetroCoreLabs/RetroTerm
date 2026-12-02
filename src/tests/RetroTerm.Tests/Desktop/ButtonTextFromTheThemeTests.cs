//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using Avalonia.Media;

using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Desktop;

/// <summary>
/// The text on the main (accent), danger and Save buttons comes from the theme, each theme
/// defining it (Ronny, 2 December 2026); until then it was fixed white, which on Nord's light
/// blue accent read at 2:1. Every theme's choice must reach 4.5:1 on its fill (UI style guide
/// section 9), and no button style may write a fixed white again.
/// </summary>
public class ButtonTextFromTheThemeTests
{
    [Fact]
    public void EveryThemesButtonTextReadsOnItsFill()
    {
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            ThemeDefinition t = BuiltInThemes.All[i];
            AssertReads(t.DisplayName, "accent", t.OnAccent, t.Accent);
            AssertReads(t.DisplayName, "fault", t.OnError, t.Error);
            AssertReads(t.DisplayName, "success", t.OnSuccess, t.Success);
        }
    }

    [Fact]
    public void NoButtonStyleWritesAFixedWhite()
    {
        string styles = Path.Combine(RepoRoot(), "src", "RetroTerm.Desktop", "Styles");
        string[] files = Directory.GetFiles(styles, "*.axaml");
        Assert.True(files.Length >= 2);
        for (int i = 0; i < files.Length; i++)
        {
            string text = File.ReadAllText(files[i]);
            Assert.False(text.Contains("Value=\"White\"", StringComparison.Ordinal),
                Path.GetFileName(files[i]) + " sets a fixed white; use OnAccentBrush, OnErrorBrush or OnSuccessBrush");
        }
    }

    private static void AssertReads(string theme, string fill, Color text, Color background)
    {
        double ratio = Contrast(text, background);
        Assert.True(ratio >= 4.5, theme + ": text on the " + fill + " colour reads at " + ratio.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ":1, below 4.5:1");
    }

    // WCAG 2 contrast ratio.
    private static double Contrast(Color a, Color b)
    {
        double la = Luminance(a);
        double lb = Luminance(b);
        double hi = Math.Max(la, lb);
        double lo = Math.Min(la, lb);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double Luminance(Color c)
    {
        return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
    }

    private static double Channel(byte v)
    {
        double s = v / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "src", "RetroTerm.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return dir;
    }
}
