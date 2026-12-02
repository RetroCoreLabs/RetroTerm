//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.IO;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// A window opens where it was left (UI style guide, Ronny 2 December 2026): its size and place
/// are written to the preferences file when it closes and put back when it opens again.
/// </summary>
[Collection("Avalonia")]
public sealed class WindowPlacementTests
{
    [AvaloniaFact]
    public void AWindowComesBackWithTheSizeAndPlaceItWasClosedAt()
    {
        string file = Path.Combine(Path.GetTempPath(), "RetroTermPlacement-" + System.Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = file;
        try
        {
            var first = new Window { Width = 500, Height = 300 };
            MainWindow.RememberPlacement(first, "placement-test");
            first.Show();
            Dispatcher.UIThread.RunJobs();
            first.Position = new PixelPoint(40, 60);
            first.Width = 640;
            first.Height = 410;
            Dispatcher.UIThread.RunJobs();
            first.Close();

            // The file has the line, in the invariant format, and reads back into the placement.
            string saved = File.ReadAllText(file);
            Assert.Contains("window-placement-test=40;60;640;410;False", saved, System.StringComparison.Ordinal);
            var kept = ThemeManager.Instance.PlacementFor("placement-test");
            kept.X = null;
            kept.Width = 0;
            ThemeManager.Instance.LoadPreferencesForTesting();
            Assert.Equal(40, kept.X);
            Assert.Equal(640, kept.Width);

            var second = new Window { Width = 500, Height = 300 };
            MainWindow.RememberPlacement(second, "placement-test");
            Assert.Equal(640, second.Width);
            Assert.Equal(410, second.Height);
            second.Show();
            Dispatcher.UIThread.RunJobs();
            second.Close();
        }
        finally
        {
            ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
            File.Delete(file);
        }
    }
}
