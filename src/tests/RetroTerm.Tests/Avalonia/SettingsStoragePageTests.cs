//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroFrame.Storage;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Storage;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Settings, Storage (UI style guide section 17): RetroFrame's StorageSettings showing RetroTerm's
/// folders, and above it in the warning colour each file still used from the old place because it
/// did not fit. Renders settings-storage-dark.png and settings-storage-light.png to look at.
/// All folders are temporary; the real ones are never touched.
/// </summary>
[Collection("Avalonia")]
public class SettingsStoragePageTests
{
    [AvaloniaFact]
    public void TheStoragePageShowsTheFoldersAndWhatDidNotFit()
    {
        string root = Path.Combine(Path.GetTempPath(), "retroterm-storagepage-" + Guid.NewGuid().ToString("N"));
        string old = Path.Combine(root, "Roaming", "RetroTerm");
        Directory.CreateDirectory(old);
        File.WriteAllText(Path.Combine(old, "fonts"), new string('f', 4000));
        MainWindow? window = null;
        try
        {
            var folders = new AppFolders("RetroTerm", Path.Combine(root, "User"), Path.Combine(root, "Local"),
                Path.Combine(root, "Roaming"), _ => 10);
            AppStorage.Start(folders);

            window = SettingsTabHost.MainWindowWithSettings();
            window.Width = 900;
            window.Height = 640;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var view = window.SettingsViewForTesting!;
            Assert.NotNull(view.FindSectionTitle(PreferencesView.StorageTitle));
            view.SettingsPage.SelectedSection = PreferencesView.StorageTitle;
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(view.StorageSettingsForTesting);
            Assert.Same(folders, view.StorageSettingsForTesting!.Folders);
            Assert.NotNull(view.NotMovedTextForTesting);
            Assert.Contains("fonts", view.NotMovedTextForTesting!.Text);
            Assert.Contains("free", view.NotMovedTextForTesting.Text);

            string[] names = { "dark", "light" };
            for (int t = 0; t < names.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(t == 0 ? BuiltInThemes.Dark : BuiltInThemes.Light, persist: false);
                Dispatcher.UIThread.RunJobs();
                using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(window, "settings-storage-" + names[t], saveZoom: 1))
                {
                    Assert.NotNull(shot);
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            window?.Close();
            AppStorage.ResetForTesting();
            Directory.Delete(root, recursive: true);
        }
    }

    [AvaloniaFact]
    public void ThereIsNoStoragePageWhenTheFoldersWereNeverChosen()
    {
        AppStorage.ResetForTesting();
        var view = new PreferencesView();
        Assert.Null(view.FindSectionTitle(PreferencesView.StorageTitle));
        Assert.Null(view.StorageSettingsForTesting);
    }
}
