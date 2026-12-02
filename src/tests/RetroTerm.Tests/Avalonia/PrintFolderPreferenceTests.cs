//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Preferences, Printing, Print folder (Ronny, 1 December 2026): one folder for every print whose
/// connection names none, saved in preferences.txt as print-folder, handed to Core
/// (PrintJobFiles.GlobalFolder). Uses a preferences file of its own in %TEMP%, never the real one.
/// </summary>
[Collection("Avalonia")]
public sealed class PrintFolderPreferenceTests : IDisposable
{
    private readonly string _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-printfolder-" + Guid.NewGuid().ToString("N") + ".txt");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintFolder." + Guid.NewGuid().ToString("N"));

    public PrintFolderPreferenceTests()
    {
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        ThemeManager.Instance.SetPrintFolder(null, persist: false);
    }

    public void Dispose()
    {
        ThemeManager.Instance.SetPrintFolder(null, persist: false);
        ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [AvaloniaFact]
    public void TheFolderIsSavedReadBackAndHandedToCore()
    {
        var manager = ThemeManager.Instance;
        manager.SetPrintFolder(_folder);
        Assert.Equal(_folder, PrintJobFiles.DefaultFolder);
        Assert.Contains("print-folder=" + _folder, File.ReadAllText(_prefsFile), StringComparison.Ordinal);

        // Forgotten in memory, then read back from the file.
        manager.SetPrintFolder(null, persist: false);
        Assert.Equal(PrintJobFiles.StandardFolder, PrintJobFiles.DefaultFolder);
        manager.LoadPreferencesForTesting();
        Assert.Equal(_folder, manager.PrintFolder);
        Assert.Equal(_folder, PrintJobFiles.DefaultFolder);

        // Empty is the standard folder, saved as empty.
        manager.SetPrintFolder("  ");
        Assert.Equal(string.Empty, manager.PrintFolder);
        Assert.Equal(PrintJobFiles.StandardFolder, PrintJobFiles.DefaultFolder);
        Assert.Contains("print-folder=" + Environment.NewLine, File.ReadAllText(_prefsFile), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ThePreferencesWindowShowsAndSavesTheFolder()
    {
        ThemeManager.Instance.SetPrintFolder(_folder, persist: false);
        var (window, view) = SettingsTabHost.Open();
        try
        {
            TextBox box = view.FindControl<TextBox>("PrintFolderBox")!;
            Assert.Equal(_folder, box.Text);
            Assert.Equal("empty: " + PrintJobFiles.StandardFolder, box.PlaceholderText);
            Assert.NotNull(view.FindControl<Button>("PrintFolderBrowseButton"));

            // Typed (or set by Browse, which sets Text the same way): nothing applies until Save
            // (UI style guide section 4).
            string other = Path.Combine(_folder, "other");
            box.Text = other;
            Assert.Equal(_folder, ThemeManager.Instance.PrintFolder);

            // Show the Printing tab and look at it.
            TabControl tabs = FindTabs(view);
            for (int i = 0; i < tabs.ItemCount; i++)
            {
                if (tabs.Items[i] is TabItem tab && (string?)tab.Header == "Printing") tabs.SelectedIndex = i;
            }

            Dispatcher.UIThread.RunJobs();
            Assert.True(box.IsEffectivelyVisible);
            using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, "preferences-print-folder")!;

            // Save: written and handed to Core.
            Assert.True(view.Save());
            Assert.Equal(other, ThemeManager.Instance.PrintFolder);
            Assert.Equal(other, PrintJobFiles.DefaultFolder);
            Assert.Contains("print-folder=" + other, File.ReadAllText(_prefsFile), StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    private static TabControl FindTabs(Control window)
    {
        var pending = new System.Collections.Generic.List<global::Avalonia.Visual> { window };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is TabControl tabs) return tabs;
            pending.AddRange(global::Avalonia.VisualTree.VisualExtensions.GetVisualChildren(pending[i]));
        }

        Assert.Fail("No tabs in Preferences.");
        return null!;
    }
}
