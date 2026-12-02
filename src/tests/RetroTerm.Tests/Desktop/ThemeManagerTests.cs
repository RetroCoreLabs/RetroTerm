//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Desktop.Themes;
using Xunit;

namespace RetroTerm.Tests.Desktop;

public class ThemeManagerTests
{
    [Fact]
    public void BuiltInThemes_All_ContainsNine()
    {
        // Eight since Solarized Dark was carried over from RetroCommanderUI so the two apps
        // in the suite offer the same theme list; nine since Retro Dark, the UI style guide's
        // reference dark palette and RetroFrame's default dark theme (2 December 2026).
        Assert.Equal(9, BuiltInThemes.All.Length);
    }

    [Fact]
    public void BuiltInThemes_All_HaveUniqueIds()
    {
        var ids = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            Assert.True(ids.Add(BuiltInThemes.All[i].Id), $"Duplicate theme Id: {BuiltInThemes.All[i].Id}");
        }
    }

    [Fact]
    public void BuiltInThemes_All_HaveNonEmptyDisplayNames()
    {
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            Assert.False(string.IsNullOrWhiteSpace(BuiltInThemes.All[i].DisplayName),
                $"Theme at index {i} has empty DisplayName");
        }
    }

    [Fact]
    public void BuiltInThemes_All_HaveNonEmptyIds()
    {
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            Assert.False(string.IsNullOrWhiteSpace(BuiltInThemes.All[i].Id),
                $"Theme at index {i} has empty Id");
        }
    }

    [Fact]
    public void BuiltInThemes_Dark_HasExpectedColors()
    {
        var dark = BuiltInThemes.Dark;
        Assert.Equal("dark", dark.Id);
        Assert.Equal("Dark", dark.DisplayName);
        // RetroTerm's own Dark values. Since 2 December 2026 the colours SHOWN are RetroFrame's
        // (the shared package of the suite), applied over these when the theme is applied; see
        // ShownThemeColoursTests for the colours as shown. These stay the theme's own values.
        Assert.Equal(global::Avalonia.Media.Color.Parse("#1E1E1E"), dark.WindowBackground);
        Assert.Equal(global::Avalonia.Media.Color.Parse("#E8E8E8"), dark.PrimaryText);
        Assert.Equal(global::Avalonia.Media.Color.Parse("#0A84FF"), dark.Accent);
    }

    [Fact]
    public void BuiltInThemes_Light_HasBrightBackground()
    {
        var light = BuiltInThemes.Light;
        Assert.Equal("light", light.Id);
        // Light theme should have a bright window background
        Assert.True(light.WindowBackground.R > 200);
        Assert.True(light.WindowBackground.G > 200);
        Assert.True(light.WindowBackground.B > 200);
    }

    [Fact]
    public void BuiltInThemes_HighContrast_HasBlackBackground()
    {
        var hc = BuiltInThemes.HighContrast;
        Assert.Equal("high-contrast", hc.Id);
        Assert.Equal(global::Avalonia.Media.Color.Parse("#000000"), hc.WindowBackground);
        Assert.Equal(global::Avalonia.Media.Color.Parse("#FFFFFF"), hc.PrimaryText);
    }

    [Fact]
    public void BuiltInThemes_RetroGreen_HasGreenText()
    {
        var green = BuiltInThemes.RetroGreen;
        Assert.Equal("retro-green", green.Id);
        Assert.Equal(0, green.PrimaryText.R);
        Assert.Equal(255, green.PrimaryText.G);
        Assert.Equal(0, green.PrimaryText.B);
    }

    [Fact]
    public void BuiltInThemes_AmberCrt_HasAmberText()
    {
        var amber = BuiltInThemes.AmberCrt;
        Assert.Equal("amber-crt", amber.Id);
        // Amber is warm (R > G >> B)
        Assert.True(amber.PrimaryText.R > amber.PrimaryText.G);
        Assert.True(amber.PrimaryText.G > amber.PrimaryText.B);
    }

    [Fact]
    public void BuiltInThemes_Nord_HasExpectedBackground()
    {
        var nord = BuiltInThemes.Nord;
        Assert.Equal("nord", nord.Id);
        Assert.Equal(global::Avalonia.Media.Color.Parse("#2E3440"), nord.WindowBackground);
    }

    [Fact]
    public void BuiltInThemes_Synthwave_HasExpectedId()
    {
        var sw = BuiltInThemes.Synthwave;
        Assert.Equal("synthwave", sw.Id);
        Assert.Equal("Synthwave '84", sw.DisplayName);
    }

    [Fact]
    public void ThemeManager_GetThemeById_ReturnsCorrectTheme()
    {
        var manager = ThemeManager.Instance;
        for (int i = 0; i < BuiltInThemes.All.Length; i++)
        {
            var theme = manager.GetThemeById(BuiltInThemes.All[i].Id);
            Assert.Equal(BuiltInThemes.All[i].Id, theme.Id);
        }
    }

    [Fact]
    public void ThemeManager_GetThemeById_UnknownId_ReturnsDark()
    {
        var manager = ThemeManager.Instance;
        var theme = manager.GetThemeById("nonexistent-theme-id");
        Assert.Equal("dark", theme.Id);
    }

    [Fact]
    public void ThemeManager_GetThemeById_CaseInsensitive()
    {
        var manager = ThemeManager.Instance;
        var theme = manager.GetThemeById("DARK");
        Assert.Equal("dark", theme.Id);

        var nord = manager.GetThemeById("Nord");
        Assert.Equal("nord", nord.Id);
    }

}
