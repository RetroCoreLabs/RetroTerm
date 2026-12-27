//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The window a script asks for a password in (SENDSECRET ask=): the typed text is hidden, OK gives
/// it, Cancel gives nothing, and it takes its colours from the theme.
/// </summary>
[Collection("Avalonia")]
public sealed class PasswordPromptWindowTests
{
    [AvaloniaFact]
    public void OkGivesWhatWasTypedHiddenAndCancelGivesNothing()
    {
        var window = new PasswordPromptWindow("Password for TSO");
        window.Show();
        TextBox box = window.SecretBoxForTesting;
        Assert.Equal('\u2022', box.PasswordChar);
        window.AnswerForTesting("pw");
        Assert.Equal("pw", window.Secret);

        var cancelled = new PasswordPromptWindow("Password for TSO");
        cancelled.Show();
        cancelled.Close();
        Assert.Null(cancelled.Secret);
    }

    [AvaloniaFact]
    public void TheWindowIsColouredByTheTheme()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "password-prompt-dark", "password-prompt-light" };
        var corner = new SKColor[2];
        try
        {
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new PasswordPromptWindow("Password 1 of this script (8 characters were typed when it was recorded)");
                window.Show();
                window.SecretBoxForTesting.Text = "secret12";
                Dispatcher.UIThread.RunJobs();
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                corner[t] = shot.PixelAt(3, 3);
                window.Close();
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        }

        Assert.NotEqual(corner[0], corner[1]);
    }
}
