//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Terminal;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The global Preferences setting for how a new 3270 tab's cursor starts: blinking underline (the
/// default), blinking block or steady underline as on the IBM 3278 (Ronny, 30 November 2026).
/// </summary>
/// <remarks>
/// <para>
/// GA27-2890-4 p. 2-15: the normal cursor is an underline, the alternate one "a reverse image of
/// the character" (the block). p. 3-36: CURSR BLINK (Alt+B) starts and stops the blinking, ALT
/// CURSR (Alt+Shift+B) switches the shape. The setting decides only where a new tab starts; the
/// keys still switch from there and are not saved.
/// </para>
/// <para>
/// Every test points ThemeManager at a preferences file of its own
/// (ThemeManager.PreferencesPathForTesting) and puts the setting back, so the user's real
/// preferences.txt is never written. The Appearance tab is saved as
/// images\rendered\preferences-3270-start-cursor.png to be looked at.
/// </para>
/// </remarks>
[Collection("Avalonia")]
public sealed class Ibm3270StartCursorPreferenceTests : IDisposable
{
    private readonly string _prefsFile;
    private readonly Ibm3270StartCursor _before;

    public Ibm3270StartCursorPreferenceTests()
    {
        _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-startcursor-" + Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        _before = ThemeManager.Instance.Ibm3270StartCursor;
    }

    public void Dispose()
    {
        ThemeManager.Instance.SetIbm3270StartCursor(_before, persist: false);
        ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
    }

    // A new 3270 tab made the way the app makes one (MainWindow.CreateTab), with the setting given.
    private static CursorStyle StartStyleOfANewTab(Ibm3270StartCursor start, out Ibm3270Emulator emulator)
    {
        ThemeManager.Instance.SetIbm3270StartCursor(start, persist: false);
        var main = new MainWindow();
        try
        {
            main.Show();
            TabSession tab = main.AddTabForTesting("tk5", "IBM-3278-2");
            emulator = Assert.IsType<Ibm3270Emulator>(tab.Session.Emulator);
            emulator.Refresh();
            return emulator.Cursor.Style;
        }
        finally
        {
            main.Close();
        }
    }

    [Fact]
    public void TheDefaultIsBlinkingUnderline()
    {
        Assert.Equal(Ibm3270StartCursor.BlinkingUnderline, default(Ibm3270StartCursor));
    }

    [AvaloniaFact]
    public void BlinkingUnderlineStartsANewTabBlinkingWithTheUnderline()
    {
        Assert.Equal(CursorStyle.BlinkingUnderline, StartStyleOfANewTab(Ibm3270StartCursor.BlinkingUnderline, out _));
    }

    [AvaloniaFact]
    public void BlinkingBlockStartsANewTabBlinkingWithTheReverseImage()
    {
        Assert.Equal(CursorStyle.BlinkingReverseImage, StartStyleOfANewTab(Ibm3270StartCursor.BlinkingBlock, out _));
    }

    [AvaloniaFact]
    public void SteadyUnderlineStartsANewTabAsTheIbm3278Does()
    {
        Assert.Equal(CursorStyle.Underline, StartStyleOfANewTab(Ibm3270StartCursor.SteadyUnderline, out _));
    }

    // A new 3270 tab left open, so a key pressed on it runs on its session thread
    // (Ibm3270Emulator.Local) as it does in the app.
    private static (MainWindow Main, TabSession Tab, Ibm3270Emulator Emulator) OpenTab(Ibm3270StartCursor start)
    {
        ThemeManager.Instance.SetIbm3270StartCursor(start, persist: false);
        var main = new MainWindow();
        main.Show();
        TabSession tab = main.AddTabForTesting("tk5", "IBM-3278-2");
        return (main, tab, Assert.IsType<Ibm3270Emulator>(tab.Session.Emulator));
    }

    // Presses a named key and waits for the session thread to have run it (FlushAsync), never a sleep.
    private static async Task PressAsync(TabSession tab, Ibm3270Emulator emulator, string name)
    {
        Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey(name, out _));
        await tab.Session.FlushAsync();
    }

    [AvaloniaFact]
    public async Task AltBAndAltShiftBStillSwitchFromTheChosenStart()
    {
        var (main, tab, emulator) = OpenTab(Ibm3270StartCursor.BlinkingUnderline);
        try
        {
            Assert.Equal(CursorStyle.BlinkingUnderline, emulator.Cursor.Style);
            await PressAsync(tab, emulator, "CURSORBLINK");
            Assert.Equal(CursorStyle.Underline, emulator.Cursor.Style);
            await PressAsync(tab, emulator, "ALTCURSOR");
            Assert.Equal(CursorStyle.ReverseImage, emulator.Cursor.Style);
        }
        finally
        {
            main.Close();
        }

        (main, tab, emulator) = OpenTab(Ibm3270StartCursor.BlinkingBlock);
        try
        {
            Assert.Equal(CursorStyle.BlinkingReverseImage, emulator.Cursor.Style);
            await PressAsync(tab, emulator, "ALTCURSOR");
            Assert.Equal(CursorStyle.BlinkingUnderline, emulator.Cursor.Style);
        }
        finally
        {
            main.Close();
        }

        // The keys change the tab, never the setting.
        Assert.Equal(Ibm3270StartCursor.BlinkingBlock, ThemeManager.Instance.Ibm3270StartCursor);
    }

    [AvaloniaFact]
    public void AnOpenTabKeepsItsCursorWhenTheSettingChanges()
    {
        StartStyleOfANewTab(Ibm3270StartCursor.SteadyUnderline, out Ibm3270Emulator emulator);
        ThemeManager.Instance.SetIbm3270StartCursor(Ibm3270StartCursor.BlinkingBlock, persist: false);
        emulator.Refresh();
        Assert.Equal(CursorStyle.Underline, emulator.Cursor.Style);
    }

    [AvaloniaFact]
    public void AVtTabIsNotTouched()
    {
        ThemeManager.Instance.SetIbm3270StartCursor(Ibm3270StartCursor.BlinkingBlock, persist: false);
        var main = new MainWindow();
        try
        {
            main.Show();
            TabSession tab = main.AddTabForTesting("vt-host");
            Assert.IsNotAssignableFrom<IStartCursorTerminal>(tab.Session.Emulator);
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
        Ibm3270StartCursor[] all = { Ibm3270StartCursor.BlinkingBlock, Ibm3270StartCursor.SteadyUnderline, Ibm3270StartCursor.BlinkingUnderline };
        for (int i = 0; i < all.Length; i++)
        {
            manager.SetIbm3270StartCursor(all[i]);
            manager.SetIbm3270StartCursor(all[(i + 1) % all.Length], persist: false);
            manager.LoadPreferencesForTesting();
            Assert.Equal(all[i], manager.Ibm3270StartCursor);
        }

        Assert.Contains("ibm3270-start-cursor=BlinkingUnderline", File.ReadAllText(_prefsFile), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void ThePreferencesWindowShowsSetsAndSavesTheChoice()
    {
        var manager = ThemeManager.Instance;
        manager.SetIbm3270StartCursor(Ibm3270StartCursor.SteadyUnderline, persist: false);
        var (window, view) = SettingsTabHost.Open();
        try
        {
            var combo = view.FindControl<ComboBox>("Ibm3270StartCursorCombo")!;
            Assert.True(combo.IsEffectivelyVisible);
            Assert.Equal(3, combo.ItemCount);
            Assert.Equal("Blinking underline", ((ComboBoxItem)combo.Items[0]!).Content);
            Assert.Equal("Blinking block", ((ComboBoxItem)combo.Items[1]!).Content);
            Assert.Equal("Steady underline (IBM 3278)", ((ComboBoxItem)combo.Items[2]!).Content);
            Assert.Equal(2, combo.SelectedIndex);

            combo.SelectedIndex = 1;
            var shot = RenderedScreenshot.CaptureWindow(window, "preferences-3270-start-cursor");
            Assert.NotNull(shot);
            shot!.Dispose();

            // Nothing applies until Save (UI style guide section 4).
            Assert.Equal(Ibm3270StartCursor.SteadyUnderline, manager.Ibm3270StartCursor);
            Assert.True(view.Save());
            Assert.Equal(Ibm3270StartCursor.BlinkingBlock, manager.Ibm3270StartCursor);
        }
        finally
        {
            window.Close();
        }

        // Read back from the file the window wrote.
        manager.SetIbm3270StartCursor(Ibm3270StartCursor.BlinkingUnderline, persist: false);
        manager.LoadPreferencesForTesting();
        Assert.Equal(Ibm3270StartCursor.BlinkingBlock, manager.Ibm3270StartCursor);
    }
}
