//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;

using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Controls;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The bytes a real key press sends from a TDV 2200 window, measured at the window and not at the
/// key mapper: the window has its own Backspace switch ahead of the mapper, and a test of the
/// mapper alone stayed green while the window sent 08 for Backspace.
/// </summary>
/// <remarks>
/// The rule is the shared PC key map (spec pc-keymap.json 1.1.0, decided 11 December 2026), the
/// same in ndterm, the RetroCore TDV 2200 emulator and RetroTerm: PC Backspace is the TDV DEL key
/// E14 and sends 7F, which SINTRAN erases on; PC Left is the left arrow B47 and sends 08, which
/// only moves the cursor. Ronny, 17 December 2026: "pc backspace is the DELETE character key and
/// left-arrow is left arrow, not delete."
/// </remarks>
[Collection("Avalonia")]
public class TdvBackspaceKeyTests
{
    // Presses one key in a fresh TDV 2200 window and returns what the window sent, as hex.
    private static string Press(PhysicalKey key)
    {
        var window = new Window { Width = 800, Height = 600 };
        var canvas = new TerminalCanvas();
        window.Content = canvas;
        window.Show();
        canvas.SetEmulator(new TDV2200Emulator());
        canvas.Focus();

        var sent = new StringBuilder();
        canvas.InputReceived += text => sent.Append(text);
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.Close();

        var hex = new StringBuilder();
        string text = sent.ToString();
        for (int i = 0; i < text.Length; i++)
        {
            if (i > 0) hex.Append(' ');
            hex.Append(((int)text[i]).ToString("X2"));
        }

        return hex.ToString();
    }

    [AvaloniaFact]
    public void BackspaceIsTheDelKeyAndSends7F()
    {
        Assert.Equal("7F", Press(PhysicalKey.Backspace));
    }

    [AvaloniaFact]
    public void LeftIsTheLeftArrowAndSends08()
    {
        Assert.Equal("08", Press(PhysicalKey.ArrowLeft));
    }

    [AvaloniaFact]
    public void DeleteIsAlsoTheDelKeyAndSends7F()
    {
        Assert.Equal("7F", Press(PhysicalKey.Delete));
    }
}
