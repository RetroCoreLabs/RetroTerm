//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Themes;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The TDV 2215 privacy message drawn through the real renderer, in the dark and the light
/// theme (Functional Specifications 8.5: "The string will be displayed on the last line of the
/// screen"). Writes tdv2215-privacy-message-dark.png and -light.png to look at.
/// </summary>
[Collection("Avalonia")]
public class Tdv2215PrivacyMessageRenderTests
{
    [AvaloniaFact]
    public void ThePrivacyMessageIsDrawnOnTheLastLineAndClearBringsTheLineBack()
    {
        string[] names = { "dark", "light" };
        try
        {
            for (int t = 0; t < names.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(t == 0 ? BuiltInThemes.Dark : BuiltInThemes.Light, persist: false);
                Dispatcher.UIThread.RunJobs();

                var emulator = new TDV2215Emulator(80, 25, 100);
                emulator.ProcessData(Encoding.ASCII.GetBytes(
                    "\u001b[1;1HTop line of the screen\u001b[25;1HTHE BOTTOM LINE BEFORE THE MESSAGE"));
                emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b^PRIVACY: ENTER PASSWORD\u001b\\"));

                using (RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "tdv2215-privacy-message-" + names[t], saveZoom: 1))
                {
                    Assert.True(shot.CellHasInk(24, 0), "the message's first letter is drawn on the last line");
                    Assert.False(shot.CellHasInk(24, 30), "the old bottom line is gone past the end of the message");
                }

                emulator.PressClearKey();

                using (RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "tdv2215-privacy-message-cleared-" + names[t], saveZoom: 1))
                {
                    Assert.True(shot.CellHasInk(24, 30), "CLEAR brings the old bottom line back");
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }
    }
}
