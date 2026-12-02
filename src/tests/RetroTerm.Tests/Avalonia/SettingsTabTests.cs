//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Preferences as the Settings tab of the main window (UI style guide section 4). Until
/// 2 December 2026 it was a window that wrote each change the moment it was made; now nothing
/// applies until Save, Cancel throws the changes away, closing with unsaved changes asks, a
/// failed Save keeps the tab open with a red strip, and the theme list goes through ui.theme.set.
/// </summary>
[Collection("Avalonia")]
public sealed class SettingsTabTests : IDisposable
{
    private readonly string _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-settingstab-" + Guid.NewGuid().ToString("N") + ".txt");

    public SettingsTabTests()
    {
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        ThemeManager.Instance.SetIbm3270StartCursor(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.BlinkingUnderline, persist: false);
    }

    public void Dispose()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        ThemeManager.Instance.SetIbm3270StartCursor(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.BlinkingUnderline, persist: false);
        ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
        if (Directory.Exists(_prefsFile)) Directory.Delete(_prefsFile);
    }

    /// <summary>
    /// ui.settings.open, ui.settings.save and ui.settings.cancel (UI style guide section 13: every
    /// UI action is a command). The Save and Cancel buttons and the Edit, Preferences menu item run
    /// these same commands.
    /// </summary>
    [AvaloniaFact]
    public async Task TheSettingsTabOpensSavesAndCancelsByCommand()
    {
        var window = new MainWindow();
        window.SavePromptForTesting = _ => Task.FromResult("discard");
        window.Show();
        try
        {
            CommandResult notOpen = await window.RunUiCommandAsync("ui.settings.save");
            Assert.False(notOpen.Success);

            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Assert.True(window.IsSettingsShownForTesting);

            StartCursorCombo(window.SettingsViewForTesting!).SelectedIndex = 1;
            CommandResult cancelled = await window.RunUiCommandAsync("ui.settings.cancel");
            Assert.True(cancelled.Success, cancelled.Error);
            Assert.Null(window.SettingsViewForTesting);
            Assert.False(File.Exists(_prefsFile));

            await window.RunUiCommandAsync("ui.settings.open");
            StartCursorCombo(window.SettingsViewForTesting!).SelectedIndex = 1;
            CommandResult saved = await window.RunUiCommandAsync("ui.settings.save");
            Assert.True(saved.Success, saved.Error);
            Assert.Null(window.SettingsViewForTesting);
            Assert.True(File.Exists(_prefsFile));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PreferencesOpensOneTabAndCancelThrowsTheChangesAway()
    {
        var (window, view) = SettingsTabHost.Open();
        try
        {
            Assert.True(window.IsSettingsShownForTesting);

            // Opening it again brings the same tab to the front; there is one header for it.
            window.OpenSettingsTab();
            Assert.Same(view, window.SettingsViewForTesting);
            Assert.Equal(1, CountSettingsHeaders(window));

            StartCursorCombo(view).SelectedIndex = 1;
            Assert.True(view.HasUnsavedChanges);
            Assert.Equal(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.BlinkingUnderline, ThemeManager.Instance.Ibm3270StartCursor);

            view.Cancel();
            Dispatcher.UIThread.RunJobs();
            Assert.Null(window.SettingsViewForTesting);
            Assert.False(window.IsSettingsShownForTesting);
            Assert.Equal(0, CountSettingsHeaders(window));
            Assert.Equal(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.BlinkingUnderline, ThemeManager.Instance.Ibm3270StartCursor);
            Assert.False(File.Exists(_prefsFile));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ClosingTheTabWithUnsavedChangesAsks()
    {
        var (window, view) = SettingsTabHost.Open();
        var questions = new List<string>();
        string answer = "cancel";
        window.SavePromptForTesting = message =>
        {
            questions.Add(message);
            return Task.FromResult(answer);
        };
        try
        {
            StartCursorCombo(view).SelectedIndex = 2;

            // Cancel: the tab stays, with the change.
            Assert.False(await window.RequestCloseSettingsTabAsync());
            Assert.Single(questions);
            Assert.Same(view, window.SettingsViewForTesting);
            Assert.True(view.HasUnsavedChanges);

            // Save: written, and the tab goes.
            answer = "save";
            Assert.True(await window.RequestCloseSettingsTabAsync());
            Assert.Null(window.SettingsViewForTesting);
            Assert.Equal(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.SteadyUnderline, ThemeManager.Instance.Ibm3270StartCursor);
            Assert.Contains("ibm3270-start-cursor=SteadyUnderline", File.ReadAllText(_prefsFile), StringComparison.Ordinal);

            // Nothing changed: no question at all.
            window.OpenSettingsTab();
            Assert.True(await window.RequestCloseSettingsTabAsync());
            Assert.Equal(2, questions.Count);
        }
        finally
        {
            window.SavePromptForTesting = _ => Task.FromResult("discard");
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ClosingTheAppWithUnsavedSettingsAsksAndCancelKeepsItOpen()
    {
        var (window, view) = SettingsTabHost.Open();
        int asked = 0;
        window.SavePromptForTesting = _ =>
        {
            asked++;
            return Task.FromResult("cancel");
        };

        StartCursorCombo(view).SelectedIndex = 1;
        window.Close();
        await window.CloseRequestHandledForTesting;
        Assert.Equal(1, asked);
        Assert.True(window.IsVisible);
        Assert.Same(view, window.SettingsViewForTesting);

        window.SavePromptForTesting = _ => Task.FromResult("discard");
        window.Close();
        await window.CloseRequestHandledForTesting;
        Assert.Equal(RetroTerm.Core.Terminal.Emulators.Ibm3270StartCursor.BlinkingUnderline, ThemeManager.Instance.Ibm3270StartCursor);
    }

    [AvaloniaFact]
    public void AFailedSaveKeepsTheTabOpenWithARedStrip()
    {
        // A folder where the preferences file should be: the write fails.
        Directory.CreateDirectory(_prefsFile);
        var (window, view) = SettingsTabHost.Open();
        try
        {
            StartCursorCombo(view).SelectedIndex = 1;
            Assert.False(view.Save());

            Border strip = view.FindControl<Border>("SaveErrorStrip")!;
            Assert.True(strip.IsVisible);
            Assert.Contains("could not be written", view.FindControl<TextBlock>("SaveErrorText")!.Text, StringComparison.Ordinal);
            Assert.Same(view, window.SettingsViewForTesting);
            Assert.True(view.HasUnsavedChanges);
            Assert.Equal(view.FindResource("ErrorBrush"), strip.Background);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheThemeListGoesThroughUiThemeSet()
    {
        // In the main window: the theme applies at once and saves itself, outside Save/Cancel.
        var (window, view) = SettingsTabHost.Open();
        try
        {
            ThemeCombo(view).SelectedItem = BuiltInThemes.Light;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(BuiltInThemes.Light.Id, ThemeManager.Instance.CurrentTheme.Id);
            Assert.Contains("theme=" + BuiltInThemes.Light.Id, File.ReadAllText(_prefsFile), StringComparison.Ordinal);

            // A theme changed elsewhere (the command, as the MCP server would) moves the list.
            await window.RunUiCommandAsync("ui.theme.set", "theme", BuiltInThemes.Nord.DisplayName);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(BuiltInThemes.Nord, ThemeCombo(view).SelectedItem);
        }
        finally
        {
            window.Close();
        }

        // Without the command the list cannot change the theme by itself, and it says why.
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        var lone = new Window { Content = new PreferencesView() };
        try
        {
            lone.Show();
            var loneView = (PreferencesView)lone.Content!;
            ThemeCombo(loneView).SelectedItem = BuiltInThemes.Light;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(BuiltInThemes.Dark.Id, ThemeManager.Instance.CurrentTheme.Id);
            Assert.True(loneView.FindControl<Border>("SaveErrorStrip")!.IsVisible);
        }
        finally
        {
            lone.Close();
        }
    }

    [AvaloniaFact]
    public void TheTabIsDrawnInTheDarkAndTheLightTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "settings-tab-dark", "settings-tab-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            var (window, view) = SettingsTabHost.Open();
            try
            {
                Button save = view.FindControl<Button>("SaveButton")!;
                Assert.True(save.IsEffectivelyVisible);
                Assert.Equal(view.FindResource("ControlBackgroundBrush"), view.Background);
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                Assert.NotNull(shot);
            }
            finally
            {
                window.Close();
            }
        }
    }

    /// <summary>
    /// About is the LAST section of Settings, with the version, the commit and the build date as
    /// the Welcome page shows them (UI style guide, Ronny 2 December 2026). Pictures:
    /// settings-about-dark.png and settings-about-light.png.
    /// </summary>
    [AvaloniaFact]
    public void AboutIsTheLastSectionAndHoldsTheBuildStamp()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "settings-about-dark", "settings-about-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var (window, view) = SettingsTabHost.Open();
                try
                {
                    TabControl sections = view.FindControl<TabControl>("SectionTabs")!;
                    TabItem last = Assert.IsType<TabItem>(sections.Items[sections.ItemCount - 1]);
                    Assert.Equal("About", last.Header);

                    Assert.Equal("Version " + RetroTerm.Desktop.BuildInfo.Version, view.FindControl<TextBlock>("AboutVersionText")!.Text);
                    Assert.StartsWith("Commit " + RetroTerm.Core.BuildIdentity.Commit, view.FindControl<TextBlock>("AboutCommitText")!.Text, System.StringComparison.Ordinal);
                    Assert.Equal("Build: " + RetroTerm.Desktop.BuildInfo.BuildDateTimeString, view.FindControl<TextBlock>("AboutBuildText")!.Text);
                    Assert.Equal(RetroTerm.Desktop.BuildInfo.Copyright, view.FindControl<TextBlock>("AboutCopyrightText")!.Text);

                    sections.SelectedItem = last;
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

    /// <summary>
    /// B41, fixed 2 December 2026: the main window's tab headers had fixed dark colours, so in the
    /// light theme the tab strip stayed dark. They take the theme's colours now and follow a theme
    /// changed while the window is open. Pictures: tab-headers-light.png and tab-headers-dark.png.
    /// </summary>
    [AvaloniaFact]
    public async Task TheTabHeadersFollowTheTheme()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            TabSession first = window.AddTabForTesting("alpha:23");
            TabSession second = window.AddTabForTesting("beta:23");
            window.SelectTabForTesting(second);

            string[] themes = { "Light", "Dark" };
            string[] pictures = { "tab-headers-light", "tab-headers-dark" };
            for (int i = 0; i < themes.Length; i++)
            {
                CommandResult set = await window.RunUiCommandAsync("ui.theme.set", "theme", themes[i]);
                Assert.True(set.Success, set.Error);
                Dispatcher.UIThread.RunJobs();

                Border active = window.TabHeaderForTesting(second)!;
                Border inactive = window.TabHeaderForTesting(first)!;
                // As RetroFrame's page tabs (2 December 2026): the tab in front filled with the panel
                // colour, the others without a fill, on the page (window) colour of the strip.
                Assert.Same(window.FindResource("PanelBackgroundBrush"), active.Background);
                Assert.Same(window.FindResource("AccentBrush"), active.BorderBrush);
                Assert.Equal(global::Avalonia.Media.Brushes.Transparent, inactive.Background);

                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, pictures[i], saveZoom: 1)!;
                Assert.NotNull(shot);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static ComboBox StartCursorCombo(PreferencesView view) => view.FindControl<ComboBox>("Ibm3270StartCursorCombo")!;

    private static ComboBox ThemeCombo(PreferencesView view) => view.FindControl<ComboBox>("ThemeCombo")!;

    private static int CountSettingsHeaders(Window window)
    {
        int count = 0;
        var pending = new List<Visual> { window };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is Border { Tag: "settings" }) count++;
            pending.AddRange(global::Avalonia.VisualTree.VisualExtensions.GetVisualChildren(pending[i]));
        }

        return count;
    }
}
