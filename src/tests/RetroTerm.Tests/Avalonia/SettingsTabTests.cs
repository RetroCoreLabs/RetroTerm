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

            // RetroFrame's red strip (SettingsTab's ErrorMessage), drawn by its error-strip style.
            Border strip = view.PartForTesting<Border>("SettingsError")!;
            Assert.True(strip.IsVisible);
            Assert.Contains("error-strip", strip.Classes);
            Assert.Contains("could not be written", view.SaveError, StringComparison.Ordinal);
            Assert.Same(view, window.SettingsViewForTesting);
            Assert.True(view.HasUnsavedChanges);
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
        // The theme list is RetroFrame's picker in SettingsTab's Appearance section; a click
        // runs ui.theme.set, and a mode button ui.theme.mode (UI style guide section 13).
        var (window, view) = SettingsTabHost.Open();
        try
        {
            // The picker shows one list at a time, light or dark (RetroFrame 58c54f2); the app starts
            // dark, so open the light list before choosing a light theme.
            Click(view.PartForTesting<Button>("LightThemes")!);
            Dispatcher.UIThread.RunJobs();
            Click(view.PartForTesting<Button>("Theme_" + BuiltInThemes.Light.FrameId)!);
            Assert.Equal(BuiltInThemes.Light.Id, ThemeManager.Instance.CurrentTheme.Id);
            Assert.Contains("theme=" + BuiltInThemes.Light.Id, File.ReadAllText(_prefsFile), StringComparison.Ordinal);

            // A theme changed elsewhere (the command, as the MCP server would) moves the list.
            await window.RunUiCommandAsync("ui.theme.set", "theme", BuiltInThemes.Nord.DisplayName);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains("chosen", view.PartForTesting<Button>("Theme_" + BuiltInThemes.Nord.FrameId)!.Classes);

            // A mode button goes through ui.theme.mode.
            Click(view.PartForTesting<Button>("ModeLight")!);
            Assert.Equal(RetroFrame.Avalonia.Themes.ThemeMode.Light, RetroFrame.Avalonia.Themes.ThemeManager.Instance.Mode);
            Assert.True((await window.RunUiCommandAsync("ui.theme.mode", "mode", "dark")).Success);
            Assert.Equal(RetroFrame.Avalonia.Themes.ThemeMode.Dark, RetroFrame.Avalonia.Themes.ThemeManager.Instance.Mode);
            Assert.False((await window.RunUiCommandAsync("ui.theme.mode", "mode", "sideways")).Success);

            // The bottom-left picker runs the same commands: it is wired, and a click in it changes the theme.
            RetroFrame.Avalonia.Controls.ThemeChoices bottom = window.ThemePickerForTesting!.Choices;
            Assert.NotNull(bottom.PickTheme);
            Assert.NotNull(bottom.PickMode);
            Click(FindByName<Button>(bottom, "Theme_" + BuiltInThemes.Dark.FrameId)!);
            Assert.Equal(BuiltInThemes.Dark.Id, ThemeManager.Instance.CurrentTheme.Id);
        }
        finally
        {
            window.Close();
        }

        // Without the command the picker cannot change the theme by itself, and it says why.
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        var lone = new Window { Content = new PreferencesView() };
        try
        {
            lone.Show();
            var loneView = (PreferencesView)lone.Content!;
            Click(loneView.PartForTesting<Button>("LightThemes")!);
            Dispatcher.UIThread.RunJobs();
            Click(loneView.PartForTesting<Button>("Theme_" + BuiltInThemes.Light.FrameId)!);
            Assert.Equal(BuiltInThemes.Dark.Id, ThemeManager.Instance.CurrentTheme.Id);
            Assert.True(loneView.PartForTesting<Border>("SettingsError")!.IsVisible);
            Assert.Contains("ui.theme.set", loneView.SaveError, StringComparison.Ordinal);
        }
        finally
        {
            lone.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheColouredIconsBoxGoesThroughUiIconsColoured()
    {
        // The Coloured icons box in Appearance runs ui.icons.coloured (UI style guide section 13),
        // like the theme list: it applies at once and saves itself, outside Save/Cancel.
        var frame = RetroFrame.Avalonia.Themes.ThemeManager.Instance;
        frame.SetColouredIcons(true, persist: false);
        var (window, view) = SettingsTabHost.Open();
        try
        {
            var box = view.SettingsPage.ColouredIconsBox;
            Assert.NotNull(box.PickColouredIcons);
            Assert.True(box.IsChecked);

            box.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(frame.ColouredIcons);
            Assert.False(box.IsChecked);
            Assert.False(view.HasUnsavedChanges);

            // The command itself, as an MCP client or a script would run it, moves the box.
            Assert.True((await window.RunUiCommandAsync("ui.icons.coloured", "on", "true")).Success);
            Dispatcher.UIThread.RunJobs();
            Assert.True(frame.ColouredIcons);
            Assert.True(box.IsChecked);
        }
        finally
        {
            window.Close();
            frame.SetColouredIcons(true, persist: false);
        }

        // Without the command the box cannot change the setting by itself, and it says why.
        var lone = new Window { Content = new PreferencesView() };
        try
        {
            lone.Show();
            var loneView = (PreferencesView)lone.Content!;
            loneView.SettingsPage.ColouredIconsBox.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.True(frame.ColouredIcons);
            Assert.True(loneView.SettingsPage.ColouredIconsBox.IsChecked);
            Assert.Contains("ui.icons.coloured", loneView.SaveError, StringComparison.Ordinal);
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
                Button save = view.PartForTesting<Button>("SettingsSave")!;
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
                    // SettingsTab's list: Appearance first, RetroTerm's sections, About last.
                    ListBox sections = view.PartForTesting<ListBox>("SettingsSections")!;
                    var all = (System.Collections.Generic.IList<RetroFrame.Avalonia.Controls.SettingsSection>)sections.ItemsSource!;
                    Assert.Equal("Appearance", all[0].Title);
                    Assert.Equal("Kermit", all[1].Title);
                    Assert.Equal("Emulators", all[all.Count - 2].Title);
                    Assert.Equal("About", all[all.Count - 1].Title);

                    // Only the chosen section is on screen, so About is shown before it is read.
                    sections.SelectedItem = all[all.Count - 1];
                    Dispatcher.UIThread.RunJobs();
                    string about = view.PartForTesting<SelectableTextBlock>("SettingsAbout")!.Text!;
                    Assert.Contains("RetroTerm " + RetroTerm.Desktop.BuildInfo.Version, about, System.StringComparison.Ordinal);
                    Assert.Contains("Commit " + RetroTerm.Core.BuildIdentity.Commit, about, System.StringComparison.Ordinal);
                    Assert.Contains("Built " + RetroTerm.Desktop.BuildInfo.BuildDateTimeString, about, System.StringComparison.Ordinal);
                    Assert.Contains(RetroTerm.Desktop.BuildInfo.Copyright, about, System.StringComparison.Ordinal);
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
                // RetroFrame's PageTabs (4 December 2026): the tab in front is a card filled with the
                // panel colour and underlined in the accent, the others have no fill of their own.
                Assert.Contains("chosen", active.Classes);
                Assert.DoesNotContain("chosen", inactive.Classes);
                // The strip's brushes are looked up from the strip itself, where its styles find them.
                Assert.True(global::Avalonia.Application.Current!.TryGetResource("UiPanelBrush", window.ActualThemeVariant, out object? panel), "no UiPanelBrush");
                Assert.Same(panel, active.Background);
                Button activeTitle = window.FindControlForTesting<Button>("TabTitle_" + MainWindow.PageTabKey(second))!;
                Assert.True(global::Avalonia.Application.Current!.TryGetResource("UiAccentBrush", window.ActualThemeVariant, out object? accent), "no UiAccentBrush");
                Assert.Same(accent, activeTitle.BorderBrush);
                Assert.Null(inactive.Background);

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

    // A click, and the UI work it starts.
    private static void Click(Button button)
    {
        button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    // A control by name in a part's logical tree (the bottom picker's choices are not in a page).
    private static T? FindByName<T>(global::Avalonia.LogicalTree.ILogical parent, string name) where T : Control
    {
        var children = parent.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is T control && control.Name == name) return control;
            T? deeper = FindByName<T>(children[i], name);
            if (deeper != null) return deeper;
        }

        return null;
    }

    private static int CountSettingsHeaders(Window window)
    {
        int count = 0;
        var pending = new List<Visual> { window };
        for (int i = 0; i < pending.Count; i++)
        {
            // The Settings tab's frame in the strip (RetroFrame PageTabs names it Tab_ and its key).
            if (pending[i] is Border { Name: "Tab_" + MainWindow.SettingsTabKey }) count++;
            pending.AddRange(global::Avalonia.VisualTree.VisualExtensions.GetVisualChildren(pending[i]));
        }

        return count;
    }
}
