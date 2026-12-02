//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Views;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Opens the Settings tab the way the Edit menu does: in a real main window. Preferences was a
/// window of its own until 2 December 2026; it is a tab of the main window now (UI style guide
/// section 4), so the tests that looked at the window look at the tab.
/// </summary>
internal static class SettingsTabHost
{
    /// <summary>
    /// A shown main window with the Settings tab open and in front. Closing the window answers
    /// "Don't save" to the unsaved-changes question, so a test that leaves changes unsaved does
    /// not wait on a dialog.
    /// </summary>
    /// <returns>The window and the tab's content.</returns>
    public static (MainWindow Window, PreferencesView View) Open()
    {
        var window = new MainWindow();
        window.SavePromptForTesting = _ => Task.FromResult("discard");
        window.Show();
        window.OpenSettingsTab();
        Dispatcher.UIThread.RunJobs();
        return (window, window.SettingsViewForTesting!);
    }

    /// <summary>
    /// A main window, not yet shown, with the Settings tab open and in front: for the tests that
    /// take a whole window and show it themselves (sizes, cut-off text, rendered pictures).
    /// </summary>
    /// <returns>The window.</returns>
    public static MainWindow MainWindowWithSettings()
    {
        var window = new MainWindow();
        window.SavePromptForTesting = _ => Task.FromResult("discard");
        window.OpenSettingsTab();
        return window;
    }
}
