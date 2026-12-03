//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Every tab's close button is RetroFrame's shared one (UI style guide section 1, Ronny
/// 3 December 2026): a cross in a 24 square, tooltip "Close (Ctrl+W)", always shown on the active
/// tab and on the others only while hovered, keeping its space when hidden so tabs do not change
/// width. The terminal tabs and the Settings tab alike.
/// </summary>
[Collection("Avalonia")]
public class TabCloseButtonTests
{
    // Pictures to look at: the tab row with the close cross on the front tab only, and a popped-out
    // tab's window with the back icon, in the dark and the light theme.
    [AvaloniaFact]
    public void TheTabRowAndTheBackButtonAreDrawnInTheDarkAndTheLightTheme()
    {
        RetroTerm.Desktop.Themes.ThemeDefinition[] themes = { RetroTerm.Desktop.Themes.BuiltInThemes.Dark, RetroTerm.Desktop.Themes.BuiltInThemes.Light };
        string[] names = { "dark", "light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                RetroTerm.Desktop.Themes.ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1300, Height = 300 };
                window.Show();
                try
                {
                    window.AddTabForTesting("first:23");
                    TabSession second = window.AddTabForTesting("second:23");
                    TabSession third = window.AddTabForTesting("third:23");
                    window.SelectTabForTesting(second);
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, "tab-close-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(shot);

                    var popout = window.PopOutTabForTesting(third);
                    Dispatcher.UIThread.RunJobs();
                    using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(popout, "popout-back-" + names[t], saveZoom: 1)!)
                        Assert.NotNull(shot);
                    popout.Close();
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            RetroTerm.Desktop.Themes.ThemeManager.Instance.ApplyTheme(RetroTerm.Desktop.Themes.BuiltInThemes.Dark, persist: false);
        }
    }

    [AvaloniaFact]
    public async Task TerminalAndSettingsTabsUseRetroFramesCloseButton()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            TabSession first = window.AddTabForTesting("first:23");
            TabSession second = window.AddTabForTesting("second:23");
            window.SelectTabForTesting(second);
            Dispatcher.UIThread.RunJobs();

            TabCloseButton? front = window.TabCloseButtonForTesting(second);
            TabCloseButton? back = window.TabCloseButtonForTesting(first);
            Assert.NotNull(front);
            Assert.NotNull(back);
            Assert.Equal(TabCloseButton.Tip, ToolTip.GetTip(front!));
            // RetroFrame hands the title back with "Close" in front, for a screen reader.
            Assert.EndsWith(second.Title, front!.Title);

            // The panel directly holding each one is a tab-host; only the front one is chosen.
            Assert.Contains("tab-host", ((Control)front.Parent!).Classes);
            Assert.Contains("chosen", ((Control)front.Parent!).Classes);
            Assert.DoesNotContain("chosen", ((Control)back!.Parent!).Classes);

            // Shown on the front tab, hidden on the other but still taking its 24 wide space.
            Assert.True(front.Opacity > 0 && front.IsVisible, "the active tab's close button is hidden");
            Assert.True(back.Opacity == 0 || !back.IsHitTestVisible, "an inactive tab's close button shows without hover");
            Assert.True(back.IsVisible, "a hidden close button gave up its space");
            Assert.Equal(24, back.Bounds.Width);

            // Hovering the other tab shows its close button.
            global::Avalonia.Point onBack = global::Avalonia.VisualExtensions.TranslatePoint(back, new global::Avalonia.Point(-40, 12), window)!.Value;
            window.MouseMove(onBack, global::Avalonia.Input.RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(back.Opacity > 0, "hovering an inactive tab does not show its close button");

            // Clicking it closes that tab.
            int tabs = window.TabCountForTesting;
            front.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabs - 1, window.TabCountForTesting);

            // The Settings tab has the same button.
            CommandResult opened = await window.RunUiCommandAsync("ui.settings.open");
            Assert.True(opened.Success, opened.Error);
            Dispatcher.UIThread.RunJobs();
            TabCloseButton? settings = window.SettingsCloseButtonForTesting;
            Assert.NotNull(settings);
            Assert.Equal(TabCloseButton.Tip, ToolTip.GetTip(settings!));
            Assert.Contains("chosen", ((Control)settings!.Parent!).Classes);
            Assert.True(settings.Opacity > 0 && settings.IsVisible, "the Settings tab's close button is hidden");
        }
        finally
        {
            window.Close();
        }
    }
}
