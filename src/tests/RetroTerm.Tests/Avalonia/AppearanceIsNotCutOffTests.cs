//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroTerm - Terminal emulator for retro computers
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
/// RetroFrame 6a0cf5d stacks the two theme columns when the card is narrower. Red at 640 by 420 on
/// purpose: RetroFrame's row of three mode buttons is wider than the card there (BUGS.md B45).
/// </summary>
[Collection("Avalonia")]
public class AppearanceIsNotCutOffTests
{
    [AvaloniaTheory]
    [InlineData(640, 420, "smallest")]
    [InlineData(800, 600, "default")]
    public void NothingInAppearanceIsCutOffAtTheRightEdge(double width, double height, string name)
    {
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
        }
    }
}
