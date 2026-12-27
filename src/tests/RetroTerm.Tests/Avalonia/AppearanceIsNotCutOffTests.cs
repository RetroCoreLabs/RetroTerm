//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;

using RetroTerm.Desktop;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Nothing in Settings, Appearance is cut off at the right edge of its card, at the main window's
/// smallest size and at its default size, with the side panel open. Found 3 December 2026 (it was
/// BUGS.md B44): RetroFrame's theme picker had a fixed width of 396, the card beside the section
/// list had about 250, and the dark theme names, the Active badge and the note line were cut off.
/// RetroFrame 6a0cf5d stacks the two theme columns when the card is narrower, and e480031 wraps
/// the row of three mode buttons, which was cut off at 640 by 420 (it was BUGS.md B45).
/// </summary>
[Collection("Avalonia")]
public class AppearanceIsNotCutOffTests
{
    [AvaloniaTheory]
    [InlineData(640, 420, "smallest")]
    [InlineData(800, 600, "default")]
    public void NothingInAppearanceIsCutOffAtTheRightEdge(double width, double height, string name)
    {
        // The app loads the user themes at start (App.axaml.cs), and RetroFrame's theme editor shows
        // only after that. Loaded here too, or the editor was in the page only when another test
        // had loaded them first, and its cut-off list box went red on GitHub and green here
        // (BUGS.md B93, 27 December 2026).
        string themes = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "retroterm-cutoff-themes-" + System.Guid.NewGuid().ToString("N"));
        RetroFrame.Avalonia.Themes.ThemeManager.Instance.LoadUserThemes(themes);
        MainWindow window = SettingsTabHost.MainWindowWithSettings();
        window.Width = width;
        window.Height = height;
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var view = window.SettingsViewForTesting!;
            view.SettingsPage.SelectedSection = "Appearance";
            Dispatcher.UIThread.RunJobs();

            // The card: the bordered box around the section title and the section shown.
            Control title = view.PartForTesting<TextBlock>("SettingsTitle")!;
            Border? card = null;
            Visual? up = title.GetVisualParent();
            while (up != null && card == null)
            {
                if (up is Border b && b.Classes.Contains("card")) card = b;
                up = up.GetVisualParent();
            }

            Assert.NotNull(card);
            using (RenderedScreenshot.CaptureWindow(window, "settings-appearance-" + name)) { }

            // Every text, button and badge shown inside the card ends inside it: inside its padding,
            // where the card cuts its content off (its border and padding are not content).
            double inner = card!.Bounds.Width - card.Padding.Right - card.BorderThickness.Right;
            var cut = new StringBuilder();
            int looked = 0;
            var pending = new List<Visual> { card! };
            for (int i = 0; i < pending.Count; i++)
            {
                Visual v = pending[i];
                if (v is Control c && !c.IsEffectivelyVisible) continue;
                if (v is TextBlock || v is Button || (v is Border badge && badge.Classes.Contains("accent-badge")))
                {
                    looked++;
                    Point? right = v.TranslatePoint(new Point(v.Bounds.Width, 0), card!);
                    if (right == null || right.Value.X > inner + 0.5)
                    {
                        string what = v is TextBlock t ? "\"" + t.Text + "\"" : v.GetType().Name + " " + ((v as Control)?.Name ?? string.Empty);
                        cut.Append("\n  " + what + " ends at " + (right?.X.ToString("0.#") ?? "?") + ", the card's content ends at " + inner.ToString("0.#"));
                    }
                }

                // A one-line text narrower than it asks for is cut off inside its own box.
                if (v is TextBlock line && line.TextWrapping == global::Avalonia.Media.TextWrapping.NoWrap
                    && line.DesiredSize.Width > line.Bounds.Width + 0.5 && !string.IsNullOrEmpty(line.Text))
                {
                    cut.Append("\n  \"" + line.Text + "\" needs " + line.DesiredSize.Width.ToString("0.#") + " and has " + line.Bounds.Width.ToString("0.#"));
                }

                pending.AddRange(v.GetVisualChildren());
            }

            Assert.True(looked > 20, "only " + looked + " parts looked at");
            Assert.True(cut.Length == 0, "Cut off in Appearance at " + width + " by " + height + ":" + cut);
        }
        finally
        {
            window.Close();
            if (System.IO.Directory.Exists(themes)) System.IO.Directory.Delete(themes, recursive: true);
        }
    }
}
