//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Welcome page fits the window RetroTerm first opens with (Ronny, 2 December 2026: its lines
/// wrapped once the side panel took width): every line of the welcome text, the RETROTERM banner and
/// the Terminal Emulation lines included, stands on one row of the screen.
/// </summary>
[Collection("Avalonia")]
public sealed class WelcomeFitsTests
{
    [AvaloniaFact]
    public async System.Threading.Tasks.Task NoWelcomeLineWrapsAtTheFirstWindowSize()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "welcome-first-size-dark", "welcome-first-size-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);

                // No size given: the window's own first size, as on a first run.
                var window = new MainWindow();
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    window.FitTheWelcomePageForTesting();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(SidePanelState.Open, window.FrameForTesting!.SidePanelState);

                    List<string> shown = await window.ActiveScreenLinesForTestingAsync();
                    string[] lines = MainWindow.WelcomeText().Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].TrimEnd();
                        if (line.Length == 0 || line.Contains("Build:", StringComparison.Ordinal)) continue;
                        bool found = false;
                        for (int r = 0; r < shown.Count && !found; r++)
                        {
                            found = shown[r].TrimEnd() == line;
                        }

                        if (!found)
                        {
                            // Say what the screen has where the line should start, to see why.
                            string near = string.Empty;
                            string start = line.Substring(0, Math.Min(12, line.Length));
                            for (int r = 0; r < shown.Count; r++)
                            {
                                if (shown[r].Contains(start, StringComparison.Ordinal)) near = shown[r];
                            }

                            Assert.Fail("this Welcome line wraps or is cut: [" + line + "] (" + line.Length + "); the screen has [" + near + "] (" + near.Length + ")");
                        }
                    }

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
