//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The gateway's GW, RX, TX and PCAP items are status lights as the UI style guide says
/// (section 2): short labels, dim when off, the accent when on, amber for a warning, red for a
/// fault, all from the theme, and a tooltip that says the state in words.
/// </summary>
[Collection("Avalonia")]
public sealed class GatewayLightsTests
{
    [AvaloniaFact]
    public void TheLightsTakeTheThemesStatusColours()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "gateway-lights-dark", "gateway-lights-light" };
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new MainWindow { Width = 1100, Height = 300 };
                window.Show();
                try
                {
                    // The window's own 100 ms tick sets these lights from the real gateway; stop it,
                    // or a tick between setting a light and reading it undoes it (B57).
                    window.StopStatusLightTimerForTesting();
                    Dispatcher.UIThread.RunJobs();
                    window.FindControl<StackPanel>("GatewayStatus")!.IsVisible = true;
                    window.FindControl<StackPanel>("CaptureStatus")!.IsVisible = true;
                    TextBlock gw = window.FindControl<TextBlock>("GatewayLight")!;
                    TextBlock rx = window.FindControl<TextBlock>("GatewayRxLight")!;
                    TextBlock tx = window.FindControl<TextBlock>("GatewayTxLight")!;
                    TextBlock pcap = window.FindControl<TextBlock>("CaptureLight")!;
                    MainWindow.SetStatusLight(gw, "fault", "Gateway not listening");
                    MainWindow.SetStatusLight(rx, "on", "Receiving");
                    MainWindow.SetStatusLight(tx, null, "Nothing sent just now");
                    MainWindow.SetStatusLight(pcap, "warning", "Ethernet capture paused");
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(Colour(window, "UiFaultBrush"), Colour(gw));
                    Assert.Equal(Colour(window, "UiAccentBrush"), Colour(rx));
                    Assert.Equal(Colour(window, "UiDimBrush"), Colour(tx));
                    Assert.Equal(Colour(window, "UiWarningBrush"), Colour(pcap));
                    Assert.Equal("Gateway not listening", ToolTip.GetTip(gw));

                    // Back to off: no state class is left behind.
                    MainWindow.SetStatusLight(gw, null, "Gateway listening, no emulator");
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(Colour(window, "UiDimBrush"), Colour(gw));
                    MainWindow.SetStatusLight(gw, "fault", "Gateway not listening");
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

    private static Color Colour(TextBlock light) => Assert.IsAssignableFrom<ISolidColorBrush>(light.Foreground).Color;

    private static Color Colour(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value), key + " not found");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }
}
