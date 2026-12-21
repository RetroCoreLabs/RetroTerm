//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The on-screen keyboard of a TDV 2215 is the same 4580 picture the TDV 2200 shows, and its presses
/// go the TDV 2200's way.
/// </summary>
/// <remarks>
/// From 20 December 2026 to 21 December 2026 a TDV 2215 tab drew the "4024" keyboard
/// (Tdv4024KeyVisualLayout) and sent every press to the 2215 key path. The 4024 had no photo or
/// manual behind it, photos of a TDV 2215 keyboard (the Tandberg hardware folder) show the 4580
/// shape, and Ronny had it unwired (BUGS.md B53). These tests asserted the 4024 until then; they
/// now assert the 4580. The panel can still draw the 4024 when told to; nothing tells it to.
/// </remarks>
[Collection("Avalonia")]
public class Tdv2215OnScreenKeyboardTests
{
    private readonly ITestOutputHelper _output;

    public Tdv2215OnScreenKeyboardTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [AvaloniaFact]
    public void TheTdv2215ShowsThe4580LikeTheTdv2200InBothThemes()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "tdv2215-keyboard-4580-dark", "tdv2215-keyboard-4580-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new VirtualKeyboardWindow { Width = 1400, Height = 480 };
                try
                {
                    window.ShowKeyboardsFor(null, isTdv: true, isTdv2215: true);
                    window.Width = 1640;
                    window.Height = 560;
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    VirtualKeyboardPanel panel = window.PanelForTesting!;
                    Assert.False(panel.Draws4024Keyboard);
                    Assert.Empty(panel.Keys4024ForTesting);
                    Assert.Equal("TDV2200 Virtual Keyboard", window.Title);

                    // The 4580 is drawn on white, as for a TDV 2200.
                    Canvas canvas = panel.FindControl<Canvas>("KeyboardCanvas")!;
                    Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(canvas.Background).Color);

                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                    Assert.NotNull(shot);
                    _output.WriteLine("saved to " + shot.SavedPath);

                    // The same as a TDV 2200 tab gives.
                    window.ShowKeyboardsFor(null, isTdv: true, isTdv2215: false);
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(panel.Draws4024Keyboard);
                    Assert.Equal("TDV2200 Virtual Keyboard", window.Title);
                    Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(canvas.Background).Color);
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

    [AvaloniaFact]
    public void ThePressOfThe4580EscKeyOnATdv2215SendsEscape()
    {
        // The window no longer hands the 2215 key path to the panel, so the press goes the TDV
        // 2200's way: G0 on the 4580 is ESC and sends 1B (on the 4024 table G0 was DEL, 7F).
        var window = new VirtualKeyboardWindow();
        try
        {
            window.ShowKeyboardsFor(null, isTdv: true, isTdv2215: true);
            window.Show();
            var sent = new List<string>();
            window.InputReceived += (_, text) => sent.Add(text);

            VirtualKeyboardPanel panel = window.PanelForTesting!;
            var model = panel.ViewModelForTesting!;
            model.HandleKeyDown(Find4580("G0"));

            Assert.Equal(new[] { "\u001b" }, sent.ToArray());
        }
        finally
        {
            window.Close();
        }
    }

    private static TDVKeyVisualMetadata Find4580(string position)
    {
        TDVKeyVisualMetadata[] keys = TDV2200KeyVisualRegistry.GetAllKeys();
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i].GridPosition == position) return keys[i];
        }

        throw new Xunit.Sdk.XunitException(position + " is not on the 4580");
    }
}
