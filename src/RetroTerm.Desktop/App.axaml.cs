//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Storage;
using RetroTerm.Desktop.Storage;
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
        IClassicDesktopStyleApplicationLifetime? desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        AppFolders? folders = AppStorage.Folders;

        // The data root is not there (data-root.json names a drive that is unplugged): ask, before
        // the theme and the main window read anything from it (UI style guide section 17). The
        // question is a window of its own, so the app must not end when it closes; the main window
        // takes over as the reason to keep running once it exists.
        if (desktop != null && folders != null && folders.State == HomeState.Missing)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = AskForHomeThenStartAsync(desktop, folders);
            base.OnFrameworkInitializationCompleted();
            return;
        }

        StartApp(desktop);
        base.OnFrameworkInitializationCompleted();
    }

    private async Task AskForHomeThenStartAsync(IClassicDesktopStyleApplicationLifetime desktop, AppFolders folders)
    {
        if (!await HomeFolderCheck.ResolveMissingHomeAsync(folders))
        {
            // The user chose Quit.
            desktop.Shutdown();
            return;
        }

        StartApp(desktop);
        if (desktop.MainWindow != null)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.MainWindow.Show();
        }
    }

    private static void StartApp(IClassicDesktopStyleApplicationLifetime? desktop)
    {
        // The data root is there now: make the folders and copy the old files in once, before the
        // first setting is read (Storage/AppStorage.cs). Folders is null only where Program.Main did
        // not run, such as the designer.
        if (AppStorage.Folders != null)
        {
            AppStorage.Start();
        }

        // The user's own themes, from the data root's Themes folder (RetroFrame AppFolders),
        // before the first window and before the saved choice is applied: a saved theme that is one
        // of the user's own is only found once it is loaded. A file that could not be read is
        // logged with the reason.
        if (AppStorage.Folders is { } folders)
        {
            System.Collections.Generic.IReadOnlyList<string> skipped =
                RetroFrame.Avalonia.Themes.ThemeManager.Instance.LoadUserThemes(folders.Themes);
            for (int i = 0; i < skipped.Count; i++)
            {
                RetroTerm.Core.Logging.ApplicationLogger.Log(RetroTerm.Core.Logging.LogCategory.Session,
                    RetroTerm.Core.Logging.LogLevel.Warn, "Themes", "User theme skipped: " + skipped[i]);
            }
        }

        // Initialize theme manager — loads saved theme and applies it
        ThemeManager.Instance.Initialize();

        // The installed monospaced fonts and the loaded font files a connection may draw in
        // (Ronny, 30 November 2026); the core asks here when a font is not one of its own.
        RetroTerm.Core.Configuration.TerminalFontChoices.Catalogue = RetroTerm.Desktop.Fonts.InstalledFonts.Default;

        if (desktop != null)
        {
            var window = new MainWindow();

            // The real app (not a test window) docks again what was docked when it last closed.
            window.KeepDockedToolsAcrossRestarts();
            desktop.MainWindow = window;
        }
    }
}
