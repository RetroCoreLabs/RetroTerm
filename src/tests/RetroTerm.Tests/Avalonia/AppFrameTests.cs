//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The main window sits in RetroFrame's frame (UI style guide section 2, Ronny 2 December 2026):
/// the bottom row starts with the Settings gear and the theme picker, then one status text, and
/// ends with the live status, MCP and the version.
/// </summary>
[Collection("Avalonia")]
public sealed class AppFrameTests
{
    [AvaloniaFact]
    public void TheBottomRowHasTheGearThePickerTheStatusAndTheVersion()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Button gear = Assert.IsType<Button>(TitleRowTests.FindNamed(window, "SettingsButton"));
            Assert.True(gear.IsVisible, "the Settings gear is not shown");
            Assert.NotNull(TitleRowTests.FindNamed(window, "ThemePicker"));
            // The status text says something (Ready, or why the MCP server did not start when another RetroTerm holds its port).
            Assert.False(string.IsNullOrEmpty(window.StatusTextForTesting), "the bottom row has no status text");
            Assert.StartsWith("v", window.FindControl<TextBlock>("VersionText")!.Text, System.StringComparison.Ordinal);
            Assert.NotNull(window.FindControl<TextBlock>("McpStatusText")!.Text);

            // The gear runs ui.settings.open: the Settings tab opens.
            Assert.False(window.IsSettingsShownForTesting);
            gear.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.IsSettingsShownForTesting, "the gear did not open Settings");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AFailureGoesToTheRedStripNotTheBottomRow()
    {
        var window = new MainWindow { Width = 1000, Height = 500 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            // Start from an empty strip: when another RetroTerm holds the MCP port, that failure is already shown.
            window.ShowError(null!);
            string? before = window.StatusTextForTesting;
            Assert.Null(window.ErrorTextForTesting);

            // Save on a Settings tab that is not open: refused, as a click would be.
            RetroTerm.Core.Commands.CommandResult result = await window.RunUiCommandShowingErrorAsync("ui.settings.save");
            Dispatcher.UIThread.RunJobs();
            Assert.False(result.Success);
            Assert.Equal(result.Error, window.ErrorTextForTesting);
            Assert.Equal(before, window.StatusTextForTesting);

            // The strip is shown in the frame, and Dismiss takes it away.
            Button dismiss = Assert.IsType<Button>(TitleRowTests.FindNamed(window, "DismissError"));
            Assert.True(TitleRowTests.FindNamed(window, "ErrorStrip")!.IsVisible);
            using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, "error-strip", saveZoom: 1)!)
                Assert.NotNull(shot);
            dismiss.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.False(TitleRowTests.FindNamed(window, "ErrorStrip")!.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheFrameIsDrawnInTheDarkAndTheLightTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "app-frame-dark", "app-frame-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1100, Height = 500 };
                window.Show();
                try
                {
                    TabSession tab = window.AddTabForTesting("d100:9010", "TDV2200");
                    await tab.Session.ConnectAsync(new InMemoryConnection());
                    window.SelectTabForTesting(tab);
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
}
