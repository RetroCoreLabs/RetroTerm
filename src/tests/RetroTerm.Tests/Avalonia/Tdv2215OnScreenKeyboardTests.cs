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
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The on-screen keyboard of a TDV 2215 is its own keyboard, the 4024 (Ronny, 20 December 2026):
/// drawn from Tdv4024KeyVisualLayout in the theme's colours, every press going to the 2215 key path,
/// and the TDV 2200's 4580 drawn exactly as before when the tab is a 2200.
/// </summary>
[Collection("Avalonia")]
public class Tdv2215OnScreenKeyboardTests
{
    private readonly ITestOutputHelper _output;

    public Tdv2215OnScreenKeyboardTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [AvaloniaFact]
    public void The4024IsDrawnInTheThemesColoursAndThe4580ComesBackOnWhite()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "tdv2215-keyboard-4024-dark", "tdv2215-keyboard-4024-light" };
        var panelColours = new SKColor[2];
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
                    Assert.True(panel.Draws4024Keyboard);
                    Assert.Equal("TDV 2215 Virtual Keyboard (4024)", window.Title);
                    Assert.Equal(128, panel.Keys4024ForTesting.Count);
                    Assert.Equal("CLEAR", CapText(panel.Keys4024ForTesting["G13"]));
                    Assert.Equal("LOCK", CapText(panel.Keys4024ForTesting["C0"]));

                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                    Assert.NotNull(shot);
                    _output.WriteLine("saved to " + shot.SavedPath);

                    Canvas canvas = panel.FindControl<Canvas>("KeyboardCanvas")!;

                    // Left of G0 (column 2, from 32 units): the canvas itself, the theme's panel colour.
                    SKColor background = PixelAt(shot, canvas, window, 12, 30);
                    Assert.True(RenderedScreenshot.ApproximatelyEqual(background, Theme("PanelBackgroundBrush"), 6),
                        "the 4024 canvas is " + background + ", not the theme's panel colour");
                    panelColours[t] = background;

                    // Near the corner inside G13 (CLEAR, not a typing key): the section colour.
                    TDVKeyVisualMetadata g13 = Find("G13");
                    SKColor clearFace = PixelAt(shot, canvas, window, g13.X + 6, g13.Y + 8);
                    Assert.True(RenderedScreenshot.ApproximatelyEqual(clearFace, Theme("SectionBackgroundBrush"), 6),
                        "CLEAR's cap is " + clearFace + ", not the theme's section colour");

                    // Inside C1 (A, a typing key): the control colour.
                    TDVKeyVisualMetadata c1 = Find("C1");
                    SKColor letterFace = PixelAt(shot, canvas, window, c1.X + 6, c1.Y + 8);
                    Assert.True(RenderedScreenshot.ApproximatelyEqual(letterFace, Theme("ControlBackgroundBrush"), 6),
                        "A's cap is " + letterFace + ", not the theme's control colour");

                    // Back to a TDV 2200: the 4580 on white, as before.
                    window.ShowKeyboardsFor(null, isTdv: true, isTdv2215: false);
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(panel.Draws4024Keyboard);
                    Assert.Empty(panel.Keys4024ForTesting);
                    Assert.Equal("TDV2200 Virtual Keyboard", window.Title);
                    Assert.Same(Brushes.White, canvas.Background);
                }
                finally
                {
                    window.Close();
                }
            }

            // The two themes really gave two different keyboards.
            Assert.False(RenderedScreenshot.ApproximatelyEqual(panelColours[0], panelColours[1], 20));
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }
    }

    [AvaloniaFact]
    public void APressGoesToTheTdv2215KeyPathWithTheHeldShift()
    {
        var window = new VirtualKeyboardWindow();
        try
        {
            window.ShowKeyboardsFor(null, isTdv: true, isTdv2215: true);
            window.Show();
            var pressed = new List<string>();
            var sent = new List<string>();
            window.PressTdv2215Key = (grid, shift, ctrl) =>
            {
                pressed.Add(grid + (shift ? "+Shift" : string.Empty) + (ctrl ? "+Ctrl" : string.Empty));
                return true;
            };
            window.InputReceived += (_, text) => sent.Add(text);

            VirtualKeyboardPanel panel = window.PanelForTesting!;
            var model = panel.ViewModelForTesting!;
            model.HandleKeyDown(Find("G13"));
            model.HandleKeyDown(Find("B99"));   // SHIFT, held on the on-screen keyboard
            model.HandleKeyDown(Find("G52"));   // PRINT with Shift
            model.HandleKeyDown(Find("C0"));    // LOCK goes through to the session too

            Assert.Equal(new[] { "G13", "G52+Shift", "C0" }, pressed.ToArray());

            // A 4024 press no 2215 session takes sends nothing through the TDV 2200's path.
            window.PressTdv2215Key = (grid, shift, ctrl) => false;
            model.HandleKeyDown(Find("G13"));   // ORD on the 4580: the 2200 path would send it
            Assert.Empty(sent);
        }
        finally
        {
            window.Close();
        }
    }

    // The text of a 4024 keycap: its lines, joined by a space.
    private static string CapText(Border cap)
    {
        var text = new List<string>();
        if (cap.Child is Canvas face)
        {
            for (int i = 0; i < face.Children.Count; i++)
            {
                if (face.Children[i] is TextBlock block && !string.IsNullOrEmpty(block.Text)) text.Add(block.Text!);
            }
        }

        return string.Join(" ", text);
    }

    private static TDVKeyVisualMetadata Find(string position)
    {
        TDVKeyVisualMetadata[] keys = Tdv4024KeyVisualLayout.GetAllKeys();
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i].GridPosition == position) return keys[i];
        }

        throw new Xunit.Sdk.XunitException(position + " is not drawn");
    }

    private static SKColor Theme(string key)
    {
        object? found = null;
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out found);
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(found);
        Color c = brush.Color;
        return new SKColor(c.R, c.G, c.B, c.A);
    }

    // A point of the keyboard canvas (layout units), through the Viewbox, as a pixel of the window.
    private static SKColor PixelAt(RenderedScreenshot shot, Canvas canvas, Window window, double x, double y)
    {
        Point? p = canvas.TranslatePoint(new Point(x, y), window);
        Assert.NotNull(p);
        return shot.PixelAt((int)p!.Value.X, (int)p.Value.Y);
    }
}
