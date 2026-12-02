//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The ISPF action-bar shortcut on a 3270 tab (Ronny, 1 December 2026): the chosen modifiers
/// with a letter look on the first row of the screen for that letter shown underlined, move the
/// cursor there and press Enter - tnz's Alt+letter (docs\spec\IBM3270\KEYBOARD.md section 7.1),
/// on other modifiers, because Alt+letter stays with the IBM keys (section 8.1, clash 1).
/// </summary>
/// <remarks>
/// The keys go through the real TerminalCanvas. The Preferences test points ThemeManager at a
/// preferences file of its own and saves the Appearance tab as
/// images\rendered\preferences-3270-ispf-menu-key.png to be looked at.
/// </remarks>
[Collection("Avalonia")]
public sealed class Ibm3270IspfMenuKeyTests : IDisposable
{
    private readonly string _prefsFile;
    private readonly Ibm3270IspfMenuKey _before;

    public Ibm3270IspfMenuKeyTests()
    {
        _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-ispfmenukey-" + Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        _before = ThemeManager.Instance.Ibm3270IspfMenuKey;
    }

    public void Dispose()
    {
        ThemeManager.Instance.SetIbm3270IspfMenuKey(_before, persist: false);
        ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
    }

    // An ISPF-like action bar on row 1: a protected field "Menu  Utilities  Help" with the M, U and
    // H underlined by Set Attribute highlight X'F4' (GA23-0059-4 p. 4-18); the e of "Menu" is in the
    // plain text, never underlined. Row 2 has an input field with the cursor.
    //   address 0 SF, 1 M, 2 e, 3 n, 4 u, 5 space, 6 U, 7..14 "tilities", 15 space, 16 H, 17 e, 18 l, 19 p
    private static readonly byte[] Screen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x60,
        Order3270.SetAttribute, 0x41, 0xF4, 0xD4, Order3270.SetAttribute, 0x41, 0x00, 0x85, 0x95, 0xA4, 0x40,
        Order3270.SetAttribute, 0x41, 0xF4, 0xE4, Order3270.SetAttribute, 0x41, 0x00, 0xA3, 0x89, 0x93, 0x89, 0xA3, 0x89, 0x85, 0xA2, 0x40,
        Order3270.SetAttribute, 0x41, 0xF4, 0xC8, Order3270.SetAttribute, 0x41, 0x00, 0x85, 0x93, 0x97,
        Order3270.SetBufferAddress, 0xC1, 0x50,
        Order3270.StartField, 0x40,
        Order3270.InsertCursor,
    };

    private static (Window Window, Ibm3270Emulator Emulator, List<byte[]> Records) Build(Ibm3270IspfMenuKey key)
    {
        var window = new Window { Width = 800, Height = 600 };
        var canvas = new TerminalCanvas();
        window.Content = canvas;
        window.Show();

        var emulator = new Ibm3270Emulator { IspfMenuKey = key };
        emulator.ProcessData(Screen);
        canvas.SetEmulator(emulator);
        canvas.Focus();

        var records = new List<byte[]>();
        emulator.DataToSend += records.Add;
        return (window, emulator, records);
    }

    [AvaloniaFact]
    public void AltShiftUMovesTheCursorToTheUnderlinedUAndPressesEnter()
    {
        var (window, emulator, records) = Build(Ibm3270IspfMenuKey.AltShift);

        window.KeyPressQwerty(PhysicalKey.U, RawInputModifiers.Alt | RawInputModifiers.Shift);

        Assert.Single(records);
        Assert.Equal(new byte[] { Aid.Enter, 0x40, 0xC6 }, records[0]);
        Assert.Equal(6, emulator.Display.CursorAddress);
        window.Close();
    }

    [AvaloniaFact]
    public void CtrlAltHFindsTheUnderlinedHWhenThatIsTheChoice()
    {
        var (window, emulator, records) = Build(Ibm3270IspfMenuKey.CtrlAlt);

        window.KeyPressQwerty(PhysicalKey.H, RawInputModifiers.Control | RawInputModifiers.Alt);

        Assert.Single(records);
        Assert.Equal(new byte[] { Aid.Enter, 0x40, 0x50 }, records[0]);
        Assert.Equal(16, emulator.Display.CursorAddress);
        window.Close();
    }

    [AvaloniaFact]
    public void ALetterNotUnderlinedOrNotOnRowOneSendsNothingAndTheStatusBarSaysWhy()
    {
        var (window, emulator, records) = Build(Ibm3270IspfMenuKey.AltShift);

        // E is on row 1 only in plain text; T is underlined nowhere; Q is not on the screen.
        window.KeyPressQwerty(PhysicalKey.E, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Contains("Alt+Shift+E: no underlined E on the first row, nothing sent", emulator.WindowStatusText, StringComparison.Ordinal);
        window.KeyPressQwerty(PhysicalKey.T, RawInputModifiers.Alt | RawInputModifiers.Shift);
        window.KeyPressQwerty(PhysicalKey.Q, RawInputModifiers.Alt | RawInputModifiers.Shift);

        Assert.Empty(records);
        Assert.Equal(81, emulator.Display.CursorAddress);
        window.Close();
    }

    [AvaloniaFact]
    public void OffTakesNoLetterAndAltShiftCStaysClearByTheShiftRule()
    {
        var (window, _, records) = Build(Ibm3270IspfMenuKey.Off);

        window.KeyPressQwerty(PhysicalKey.U, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Empty(records);
        window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Single(records);
        Assert.Equal(new byte[] { Aid.Clear }, records[0]);
        window.Close();
    }

    [AvaloniaFact]
    public void AltCStillSendsClearAndAltShiftBStaysAltCursor()
    {
        var (window, emulator, records) = Build(Ibm3270IspfMenuKey.AltShift);

        // Alt+Shift+B is ALT CURSR in the key map, which wins over the shortcut.
        var before = emulator.Cursor.Style;
        window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Empty(records);
        Assert.NotEqual(before, emulator.Cursor.Style);

        window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Alt);
        Assert.Single(records);
        Assert.Equal(new byte[] { Aid.Clear }, records[0]);
        window.Close();
    }

    [AvaloniaFact]
    public void AnAltGrCharacterStillTypes()
    {
        // On Windows AltGr arrives as Ctrl and Alt held (Avalonia 12.1.3 has no AltGr flag), and a
        // taken key press drops its typed character. Norwegian AltGr+2 is @: the key press must be
        // left untaken, and the character typed. Headless cannot drop the character itself, so the
        // key press is asked directly, then the text is typed as the layout would send it.
        var (window, emulator, records) = Build(Ibm3270IspfMenuKey.AltShift);

        Assert.False(emulator.HandleKey("D2", shift: false, control: true, alt: true));
        Assert.False(emulator.HandleKey("E", shift: false, control: true, alt: true));
        window.KeyTextInput("@");

        Assert.Equal('@', (char)emulator.Buffer.GetCell(1, 1).Codepoint);
        Assert.Empty(records);
        window.Close();
    }

    [Fact]
    public void TheDefaultIsAltShiftExceptOnAMac()
    {
        Ibm3270IspfMenuKey expected = OperatingSystem.IsMacOS() ? Ibm3270IspfMenuKey.CtrlAlt : Ibm3270IspfMenuKey.AltShift;
        Assert.Equal(expected, Ibm3270IspfMenuKeys.ForThisSystem());
        Assert.Equal(expected, new Ibm3270Emulator().IspfMenuKey);
    }

    [AvaloniaFact]
    public void ANewTabTakesTheChoiceFromPreferences()
    {
        ThemeManager.Instance.SetIbm3270IspfMenuKey(Ibm3270IspfMenuKey.Off, persist: false);
        var main = new MainWindow();
        try
        {
            main.Show();
            TabSession tab = main.AddTabForTesting("tk5", "IBM-3278-2");
            Assert.Equal(Ibm3270IspfMenuKey.Off, Assert.IsType<Ibm3270Emulator>(tab.Session.Emulator).IspfMenuKey);
        }
        finally
        {
            main.Close();
        }
    }

    [AvaloniaFact]
    public void EveryChoiceIsSavedAndReadBack()
    {
        var manager = ThemeManager.Instance;
        Ibm3270IspfMenuKey[] all = { Ibm3270IspfMenuKey.CtrlAlt, Ibm3270IspfMenuKey.Off, Ibm3270IspfMenuKey.AltShift };
        for (int i = 0; i < all.Length; i++)
        {
            manager.SetIbm3270IspfMenuKey(all[i]);
            manager.SetIbm3270IspfMenuKey(all[(i + 1) % all.Length], persist: false);
            manager.LoadPreferencesForTesting();
            Assert.Equal(all[i], manager.Ibm3270IspfMenuKey);
        }

        Assert.Contains("ibm3270-ispf-menu-key=AltShift", File.ReadAllText(_prefsFile), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ThePreferencesWindowShowsSetsAndSavesTheChoice()
    {
        var manager = ThemeManager.Instance;
        manager.SetIbm3270IspfMenuKey(Ibm3270IspfMenuKey.Off, persist: false);
        var (window, view) = SettingsTabHost.Open();
        try
        {
            var combo = view.FindControl<ComboBox>("Ibm3270IspfMenuKeyCombo")!;
            Assert.True(combo.IsEffectivelyVisible);
            Assert.Equal(3, combo.ItemCount);
            Assert.Equal("Alt+Shift+letter (Windows, Linux)", ((ComboBoxItem)combo.Items[0]!).Content);
            Assert.Equal("Ctrl+Alt+letter (Ctrl+Option on a Mac)", ((ComboBoxItem)combo.Items[1]!).Content);
            Assert.Equal("Off", ((ComboBoxItem)combo.Items[2]!).Content);
            Assert.Equal(2, combo.SelectedIndex);

            combo.SelectedIndex = 0;
            var shot = RenderedScreenshot.CaptureWindow(window, "preferences-3270-ispf-menu-key");
            Assert.NotNull(shot);
            shot!.Dispose();

            // Nothing applies until Save (UI style guide section 4).
            Assert.Equal(Ibm3270IspfMenuKey.Off, manager.Ibm3270IspfMenuKey);
            Assert.True(view.Save());
            Assert.Equal(Ibm3270IspfMenuKey.AltShift, manager.Ibm3270IspfMenuKey);
        }
        finally
        {
            window.Close();
        }

        manager.SetIbm3270IspfMenuKey(Ibm3270IspfMenuKey.Off, persist: false);
        manager.LoadPreferencesForTesting();
        Assert.Equal(Ibm3270IspfMenuKey.AltShift, manager.Ibm3270IspfMenuKey);
    }
}
