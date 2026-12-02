//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Keyboard capture, UI style guide section 12: while a terminal tab has the focus every key goes
/// to the host and the app's menu keys do nothing; Right Ctrl pressed and let go on its own gives
/// the keyboard back to RetroTerm, and the bottom row says which of the two has it.
/// </summary>
[Collection("Avalonia")]
public sealed class KeyboardCaptureTests
{
    [AvaloniaFact]
    public async Task AnAltLetterGoesToTheTerminalNotToTheMenu()
    {
        var (window, tab, _) = await OpenAsync();
        try
        {
            Press(window, PhysicalKey.F, RawInputModifiers.Alt);

            // Before the fix, Alt+F opened the File menu and took the focus off the terminal.
            Assert.True(tab.Control.IsKeyboardFocusWithin, "Alt+F took the focus off the terminal");
            Assert.True(window.IsKeyboardCaptured);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task AppShortcutsGoToTheHostWhileCaptured()
    {
        var (window, tab, connection) = await OpenAsync();
        try
        {
            int tabs = window.OpenTabCount;
            Press(window, PhysicalKey.T, RawInputModifiers.Control);
            await tab.Session.FlushAsync();
            Assert.Equal(tabs, window.OpenTabCount);
            Assert.Equal(new byte[] { 0x14 }, Sent(connection));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// RetroTerm's allowed exceptions (Ronny, 2 December 2026; UI style guide section 12): while
    /// the terminal has the keyboard, Ctrl+Shift+C, V, A, F and N and Ctrl+plus, minus and 0 stay
    /// with RetroTerm. Nothing of them reaches the host, and the keyboard stays captured.
    /// </summary>
    [AvaloniaFact]
    public async Task TheAllowedShortcutsStayWithRetroTermWhileCaptured()
    {
        var (window, tab, connection) = await OpenAsync();
        try
        {
            int zoom = tab.Control.ZoomPercent;
            Press(window, PhysicalKey.Equal, RawInputModifiers.Control);
            Assert.NotEqual(zoom, tab.Control.ZoomPercent);
            Press(window, PhysicalKey.Digit0, RawInputModifiers.Control);
            Assert.Equal(zoom, tab.Control.ZoomPercent);
            Press(window, PhysicalKey.Minus, RawInputModifiers.Control);
            Assert.NotEqual(zoom, tab.Control.ZoomPercent);
            Press(window, PhysicalKey.Digit0, RawInputModifiers.Control);

            Press(window, PhysicalKey.C, RawInputModifiers.Control | RawInputModifiers.Shift);
            Press(window, PhysicalKey.A, RawInputModifiers.Control | RawInputModifiers.Shift);
            Press(window, PhysicalKey.F, RawInputModifiers.Control | RawInputModifiers.Shift);
            Assert.True(window.IsSearchBarVisibleForTesting, "Ctrl+Shift+F did not open the find bar");

            await tab.Session.FlushAsync();
            Assert.Empty(Sent(connection));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RightCtrlAloneGivesTheKeyboardBackAndAClickTakesItAgain()
    {
        var (window, tab, _) = await OpenAsync();
        try
        {
            Assert.Equal("Keys: terminal (Right Ctrl releases)", CaptureText(window));

            window.KeyPressQwerty(PhysicalKey.ControlRight, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.ControlRight, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.False(window.IsKeyboardCaptured, "Right Ctrl on its own did not release the keyboard");
            Assert.Equal("Keys: RetroTerm", CaptureText(window));

            // Released, Ctrl+T is RetroTerm's again: it opens a tab.
            int tabs = window.OpenTabCount;
            Press(window, PhysicalKey.T, RawInputModifiers.Control);
            Assert.Equal(tabs + 1, window.OpenTabCount);

            window.SelectTabForTesting(tab);
            Assert.True(window.CaptureKeyboard());
            Assert.True(window.IsKeyboardCaptured);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RightCtrlUsedWithAnotherKeyDoesNotRelease()
    {
        var (window, tab, connection) = await OpenAsync();
        try
        {
            window.KeyPressQwerty(PhysicalKey.ControlRight, RawInputModifiers.Control);
            window.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.C, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.ControlRight, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            await tab.Session.FlushAsync();

            Assert.True(window.IsKeyboardCaptured, "Right Ctrl+C released the keyboard");
            Assert.Equal(new byte[] { 0x03 }, Sent(connection));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheReleaseKeyIsASetting()
    {
        KeyboardReleaseKey before = ThemeManager.Instance.KeyboardReleaseKey;
        var (window, _, _) = await OpenAsync();
        try
        {
            ThemeManager.Instance.KeyboardReleaseKey = KeyboardReleaseKey.ScrollLock;
            Assert.Equal("Keys: terminal (Scroll Lock releases)", CaptureText(window));

            window.KeyPressQwerty(PhysicalKey.ControlRight, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.ControlRight, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.IsKeyboardCaptured, "Right Ctrl released although Scroll Lock was chosen");

            Press(window, PhysicalKey.ScrollLock, RawInputModifiers.None);
            Assert.False(window.IsKeyboardCaptured, "Scroll Lock did not release");
        }
        finally
        {
            ThemeManager.Instance.KeyboardReleaseKey = before;
            window.Close();
        }
    }

    private static async Task<(MainWindow Window, TabSession Tab, InMemoryConnection Connection)> OpenAsync()
    {
        var window = new MainWindow();
        window.Show();
        var tab = window.AddTabForTesting("localhost:23");
        var connection = new InMemoryConnection();
        await tab.Session.ConnectAsync(connection);
        window.SelectTabForTesting(tab);
        tab.Control.Focus();
        Dispatcher.UIThread.RunJobs();
        connection.ClearSentData();
        Assert.True(window.IsKeyboardCaptured);
        return (window, tab, connection);
    }

    private static void Press(MainWindow window, PhysicalKey key, RawInputModifiers modifiers)
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static string? CaptureText(MainWindow window)
    {
        return window.FindControl<TextBlock>("KeyboardCaptureText")!.Text;
    }

    private static byte[] Sent(InMemoryConnection connection)
    {
        var all = new List<byte>();
        IReadOnlyList<byte[]> data = connection.GetSentData();
        for (int i = 0; i < data.Count; i++)
            all.AddRange(data[i]);
        return all.ToArray();
    }
}
