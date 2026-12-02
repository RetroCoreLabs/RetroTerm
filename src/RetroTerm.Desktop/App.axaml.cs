//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Initialize theme manager — loads saved theme and applies it
        ThemeManager.Instance.Initialize();

        // The installed monospaced fonts and the loaded font files a connection may draw in
        // (Ronny, 30 November 2026); the core asks here when a font is not one of its own.
        RetroTerm.Core.Configuration.TerminalFontChoices.Catalogue = RetroTerm.Desktop.Fonts.InstalledFonts.Default;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();

            // The real app (not a test window) docks again what was docked when it last closed.
            window.KeepDockedToolsAcrossRestarts();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
