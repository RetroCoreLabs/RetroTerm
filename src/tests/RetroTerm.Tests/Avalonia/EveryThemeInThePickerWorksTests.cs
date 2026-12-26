//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;

using SkiaSharp;

using Xunit;

using FrameTheme = RetroFrame.Avalonia.Themes.ThemeDefinition;
using FrameThemeManager = RetroFrame.Avalonia.Themes.ThemeManager;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Every theme the theme picker offers can be chosen and is really drawn. The picker lists
/// RetroFrame's themes, not RetroTerm's: when RetroFrame got new ones (Workbench Blue and twelve
/// more) RetroTerm still knew only its own nine, and a click on a new one gave a red strip saying
/// "RetroTerm has no theme WorkbenchBlue". So the list tested here is always RetroFrame's, read
/// when the test runs, and a theme added there later is tested without anybody adding it here.
/// A picture of the main window in each theme is written to images\rendered\theme-*.png.
/// </summary>
[Collection("Avalonia")]
public sealed class EveryThemeInThePickerWorksTests : IDisposable
{
    private readonly string _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-everytheme-" + Guid.NewGuid().ToString("N") + ".txt");

    public EveryThemeInThePickerWorksTests()
    {
        // A picked theme is saved, so the choice goes to a file of the test's own.
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
    }

    public void Dispose()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        ThemeManager.PreferencesPathForTesting = TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
    }

    /// <summary>
    /// Clicks each theme's tile in the picker at the bottom left of the main window and checks the
    /// window that is then drawn.
    /// </summary>
    [AvaloniaFact]
    public void EveryTileInTheBottomPickerPutsItsThemeOnScreen()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            var tab = window.AddTabForTesting("d100:9010", "VT100");
            window.SelectTabForTesting(tab);
            ThemeChoices choices = window.ThemePickerForTesting!.Choices;
            var problems = new StringBuilder();
            IReadOnlyList<FrameTheme> themes = FrameThemeManager.Instance.Themes;
            for (int i = 0; i < themes.Count; i++)
            {
                FrameTheme theme = themes[i];
                window.ShowError(string.Empty);
                ClickTile(choices, theme);

                if (!string.IsNullOrEmpty(window.ErrorTextForTesting))
                {
                    problems.AppendLine(theme.DisplayName + ": the window says \"" + window.ErrorTextForTesting + "\"");
                    continue;
                }

                CheckInUse(theme, problems);
                CheckPicture(window, theme, problems);
            }

            Assert.True(problems.Length == 0, problems.ToString());
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The same for the picker in Settings, Appearance, which has a handler and an error strip of
    /// its own.
    /// </summary>
    [AvaloniaFact]
    public void EveryTileInTheSettingsPickerPutsItsThemeOnScreen()
    {
        var (window, view) = SettingsTabHost.Open();
        try
        {
            var problems = new StringBuilder();
            IReadOnlyList<FrameTheme> themes = FrameThemeManager.Instance.Themes;
            for (int i = 0; i < themes.Count; i++)
            {
                view.SettingsPage.ErrorMessage = null;
                ClickTile(view.SettingsPage.ThemeChoices, themes[i]);
                if (!string.IsNullOrEmpty(view.SettingsPage.ErrorMessage))
                    problems.AppendLine(themes[i].DisplayName + ": Settings says \"" + view.SettingsPage.ErrorMessage + "\"");
                else
                    CheckInUse(themes[i], problems);
            }

            Assert.True(problems.Length == 0, problems.ToString());
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// A theme the user made is offered in the picker too: it can be picked and named in
    /// ui.theme.set, and a colour changed while it is in use is drawn at once.
    /// </summary>
    [AvaloniaFact]
    public async Task AThemeTheUserMadeWorksAndFollowsItsChanges()
    {
        FrameThemeManager frame = FrameThemeManager.Instance;
        string folder = Path.Combine(Path.GetTempPath(), "retroterm-userthemes-" + Guid.NewGuid().ToString("N"));
        string? id = null;
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            frame.LoadUserThemes(folder);
            id = frame.CreateUserTheme("Test Purple", "WorkbenchBlue", dark: true);
            Dispatcher.UIThread.RunJobs();
            var problems = new StringBuilder();
            ClickTile(window.ThemePickerForTesting!.Choices, frame.Find(id)!);
            Assert.True(string.IsNullOrEmpty(window.ErrorTextForTesting), window.ErrorTextForTesting);
            CheckInUse(frame.Find(id)!, problems);

            frame.SetUserColour(id, "Window", "#402060");
            CheckInUse(frame.Find(id)!, problems);
            CheckPicture(window, frame.Find(id)!, problems);
            Assert.True(problems.Length == 0, problems.ToString());

            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            CommandResult set = await window.RunUiCommandAsync("ui.theme.set", "theme", "Test Purple");
            Assert.True(set.Success, set.Error);
            Assert.Equal(id, ThemeManager.Instance.CurrentTheme.FrameId);
        }
        finally
        {
            window.Close();
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            if (id != null) frame.DeleteUserTheme(id);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    // Opens the list the theme is in (light or dark) and clicks its tile, as a person does.
    private static void ClickTile(ThemeChoices choices, FrameTheme theme)
    {
        // From Follow Windows, the mode of a first run: RetroFrame's own SetTheme then only keeps a
        // theme of the other kind for later and shows nothing (without a display Windows counts as
        // light, so every dark theme). A click in RetroTerm must show the theme whatever the mode.
        FrameThemeManager.Instance.SetMode(RetroFrame.Avalonia.Themes.ThemeMode.FollowWindows, persist: false);

        // Through the other list first: the tiles are made again when the list changes, and a closed
        // picker does not yet have the tile of a theme made since it was last filled.
        choices.LightShown = !theme.IsLight;
        choices.LightShown = theme.IsLight;
        Dispatcher.UIThread.RunJobs();
        Button? tile = FindByName(choices, "Theme_" + theme.Id);
        Assert.True(tile != null, "the picker has no tile for " + theme.DisplayName);
        tile!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    // RetroFrame and RetroTerm both use the theme, with RetroFrame's colours for it, and the text
    // of the window and of a terminal can be read.
    private static void CheckInUse(FrameTheme theme, StringBuilder problems)
    {
        if (FrameThemeManager.Instance.ActiveThemeId != theme.Id)
            problems.AppendLine(theme.DisplayName + ": RetroFrame uses " + FrameThemeManager.Instance.ActiveThemeId);

        ThemeDefinition shown = ThemeManager.Instance.CurrentTheme;
        if (shown.FrameId != theme.Id || shown.DisplayName != theme.DisplayName)
            problems.AppendLine(theme.DisplayName + ": RetroTerm uses " + shown.DisplayName);
        CheckColour(theme, "window", theme.Palette.Window, shown.WindowBackground, problems);
        CheckColour(theme, "panel", theme.Palette.Panel, shown.PanelBackground, problems);
        CheckColour(theme, "text", theme.Palette.Text, shown.PrimaryText, problems);
        CheckColour(theme, "accent", theme.Palette.Accent, shown.Accent, problems);

        // 4.5 to 1 is the UI style guide's limit for text (section 9).
        CheckReadable(theme, "window text", shown.PrimaryText, shown.WindowBackground, problems);
        CheckReadable(theme, "terminal text", shown.TerminalForeground, shown.TerminalBackground, problems);
    }

    // The drawn window: the theme's window, panel and terminal colours are all really there.
    private static void CheckPicture(MainWindow window, FrameTheme theme, StringBuilder problems)
    {
        // A user theme's id is new in every run, so its picture has a name of its own.
        string name = FrameThemeManager.Instance.IsUserTheme(theme.Id) ? "theme-user-made" : "theme-" + theme.Id;
        using RenderedScreenshot picture = RenderedScreenshot.CaptureWindow(window, name, saveZoom: 1)!;
        ThemeDefinition shown = ThemeManager.Instance.CurrentTheme;
        CheckDrawn(picture, theme, "window", shown.WindowBackground, problems);
        CheckDrawn(picture, theme, "panel", shown.PanelBackground, problems);
        CheckDrawn(picture, theme, "terminal", shown.TerminalBackground, problems);
    }

    private static void CheckColour(FrameTheme theme, string what, string expected, Color actual, StringBuilder problems)
    {
        if (Color.Parse(expected) != actual)
            problems.AppendLine(theme.DisplayName + ": the " + what + " colour is " + actual + ", RetroFrame's is " + expected);
    }

    private static void CheckReadable(FrameTheme theme, string what, Color text, Color background, StringBuilder problems)
    {
        double ratio = RetroFrame.Avalonia.Themes.Contrast.Ratio(text, background);
        if (ratio < 4.5)
            problems.AppendLine(theme.DisplayName + ": " + what + " " + text + " on " + background + " is only " + ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to 1");
    }

    // At least 1 in 200 of the window's pixels: an area, not a stray line in the same colour.
    private static void CheckDrawn(RenderedScreenshot picture, FrameTheme theme, string what, Color colour, StringBuilder problems)
    {
        var wanted = new SKColor(colour.R, colour.G, colour.B);
        int count = 0;
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (picture.PixelAt(x, y) == wanted) count++;
            }
        }

        if (count < picture.Width * picture.Height / 200)
            problems.AppendLine(theme.DisplayName + ": the " + what + " colour " + colour + " covers only " + count + " pixels of the window");
    }

    private static Button? FindByName(ILogical parent, string name)
    {
        var children = parent.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is Button button && button.Name == name) return button;
            Button? deeper = FindByName(children[i], name);
            if (deeper != null) return deeper;
        }

        return null;
    }
}
