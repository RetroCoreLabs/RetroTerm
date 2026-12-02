//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

using Avalonia.Headless.XUnit;
using Avalonia.Media;

using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The colours of every theme AS SHOWN. Since 2 December 2026 the window colours come from
/// RetroFrame when a theme is applied (BuiltInThemes.WithFrameColours), so these checks apply
/// each theme and read the theme in use. They were plain tests of the theme list in
/// ThemeManagerTests until then; the list alone no longer holds the colours a user sees.
/// </summary>
[Collection("Avalonia")]
public sealed class ShownThemeColoursTests
{
    [AvaloniaFact]
    public void NoShownThemeLeavesAColourUnset()
    {
        // No colour left at default(Color), transparent black.
        Color unset = default;
        try
        {
            for (int i = 0; i < BuiltInThemes.All.Length; i++)
            {
                ThemeDefinition t = Shown(BuiltInThemes.All[i]);
                Assert.NotEqual(unset, t.WindowBackground);
                Assert.NotEqual(unset, t.PanelBackground);
                Assert.NotEqual(unset, t.SectionBackground);
                Assert.NotEqual(unset, t.PrimaryText);
                Assert.NotEqual(unset, t.SecondaryText);
                Assert.NotEqual(unset, t.Accent);
                Assert.NotEqual(unset, t.AccentHover);
                Assert.NotEqual(unset, t.Border);
                Assert.NotEqual(unset, t.Error);
                Assert.NotEqual(unset, t.Success);
                Assert.NotEqual(unset, t.Warning);
                Assert.NotEqual(unset, t.SectionHeader1);
                Assert.NotEqual(unset, t.SectionHeader2);
                Assert.NotEqual(unset, t.SectionHeader3);
                Assert.NotEqual(unset, t.SectionHeader4);
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }
    }

    [AvaloniaFact]
    public void EveryShownThemesTextStandsOutFromItsWindow()
    {
        try
        {
            for (int i = 0; i < BuiltInThemes.All.Length; i++)
            {
                ThemeDefinition t = Shown(BuiltInThemes.All[i]);
                int background = t.WindowBackground.R + t.WindowBackground.G + t.WindowBackground.B;
                int text = t.PrimaryText.R + t.PrimaryText.G + t.PrimaryText.B;
                int difference = Math.Abs(background - text);
                Assert.True(difference > 100,
                    $"Theme '{t.Id}' text does not stand out from its window: window={background}, text={text}, difference={difference}");
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }
    }

    // Applies a theme (not saved) and returns it as it is now in use.
    private static ThemeDefinition Shown(ThemeDefinition theme)
    {
        ThemeManager.Instance.ApplyTheme(theme, persist: false);
        ThemeDefinition shown = ThemeManager.Instance.CurrentTheme;
        Assert.Equal(theme.Id, shown.Id);
        return shown;
    }
}
