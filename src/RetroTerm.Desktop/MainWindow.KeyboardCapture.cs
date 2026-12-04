//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop;

/// <summary>
/// Keyboard capture (UI style guide section 12). While the active tab's terminal has the focus it
/// has captured the keyboard: every key goes to the host, and the app's own shortcuts and menu
/// keys do nothing. Pressing and letting go of the release key on its own (Right Ctrl unless
/// Preferences says otherwise) gives the keyboard back to RetroTerm; clicking the terminal
/// captures it again. The bottom row always says which of the two it is.
/// </summary>
/// <remarks>
/// RetroTerm's allowed exceptions (Ronny, 2 December 2026; guide section 12): Ctrl+Shift+C, V, A,
/// F and N and Ctrl+plus, minus and 0 stay with RetroTerm while captured. TerminalCanvas handles
/// zoom and copy/paste itself and lets the other three bubble to OnWindowKeyDown.
/// KeyboardCaptureTests.TheAllowedShortcutsStayWithRetroTermWhileCaptured pins them.
/// </remarks>
/// <remarks>
/// Measured 2 December 2026 before this was written, with a connected VT100 tab focused: F10,
/// F11, Ctrl+T, Ctrl+W, Ctrl+Tab, Esc and Tab already reached the host, because the terminal's
/// key mapper turns them into bytes and marks them handled before the window's shortcuts see
/// them. Alt+F did not: the mapper has nothing for it, so it went on to the menu's access keys
/// and opened the File menu. TerminalCanvas now keeps every Alt key it has the focus for.
/// </remarks>
public partial class MainWindow
{
    // The release key went down with no other key since; letting it go now releases.
    private bool _releaseKeyAlone;

    /// <summary>Whether the find bar is open. For tests.</summary>
    internal bool IsSearchBarVisibleForTesting => _searchBarVisible;

    /// <summary>
    /// Gets a value indicating whether the active tab's terminal has captured the keyboard.
    /// </summary>
    internal bool IsKeyboardCaptured => _activeTab != null && _activeTab.Control.IsKeyboardFocusWithin;

    /// <summary>
    /// Wires capture up: the release key is watched ahead of the terminal (tunnel routing), and
    /// the bottom row follows every focus change.
    /// </summary>
    private void InitialiseKeyboardCapture()
    {
        AddHandler(KeyDownEvent, OnCaptureKeyDownTunnel, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyUpEvent, OnCaptureKeyUpTunnel, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(GotFocusEvent, (_, _) => UpdateKeyboardCaptureText(), RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(LostFocusEvent, (_, _) => UpdateKeyboardCaptureText(), RoutingStrategies.Bubble, handledEventsToo: true);
        ThemeManager.Instance.KeyboardReleaseKeyChanged += UpdateKeyboardCaptureText;
        Closed += (_, _) => ThemeManager.Instance.KeyboardReleaseKeyChanged -= UpdateKeyboardCaptureText;
        UpdateKeyboardCaptureText();
    }

    /// <summary>
    /// Gives the keyboard back to RetroTerm: the focus moves off the terminal to the tab bar,
    /// so the menu keys and app shortcuts work again.
    /// </summary>
    internal void ReleaseKeyboard()
    {
        // The all-sessions button at the end of the tab strip (in PageTabs' Tools since
        // 4 December 2026, MainWindow.PageTabs.cs).
        _tabListButton?.Focus(NavigationMethod.Tab);
        UpdateKeyboardCaptureText();
    }

    /// <summary>
    /// Gives the keyboard to the active tab's terminal, as clicking it does.
    /// </summary>
    /// <returns>
    /// False when there is no tab to give it to.
    /// </returns>
    internal bool CaptureKeyboard()
    {
        if (_activeTab == null)
            return false;

        _activeTab.Control.Focus();
        UpdateKeyboardCaptureText();
        return true;
    }

    private void OnCaptureKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        Key release = ReleaseKeyFor(ThemeManager.Instance.KeyboardReleaseKey);
        if (!IsKeyboardCaptured || release == Key.None)
        {
            _releaseKeyAlone = false;
            return;
        }

        if (e.Key == release)
        {
            // Pressed on its own; Right Ctrl held down repeats KeyDown, which changes nothing.
            if (!_releaseKeyAlone && (e.KeyModifiers & ~ModifiersOf(release)) == KeyModifiers.None)
                _releaseKeyAlone = true;
            return;
        }

        // Any other key while it is held makes it a modifier (Right Ctrl+C goes to the host).
        _releaseKeyAlone = false;
    }

    private void OnCaptureKeyUpTunnel(object? sender, KeyEventArgs e)
    {
        Key release = ReleaseKeyFor(ThemeManager.Instance.KeyboardReleaseKey);
        if (e.Key != release || !_releaseKeyAlone)
            return;

        _releaseKeyAlone = false;
        if (IsKeyboardCaptured)
        {
            ReleaseKeyboard();
            e.Handled = true;
        }
    }

    private void UpdateKeyboardCaptureText()
    {
        TextBlock? text = this.FindControl<TextBlock>("KeyboardCaptureText");
        if (text == null)
            return;

        KeyboardReleaseKey choice = ThemeManager.Instance.KeyboardReleaseKey;
        if (IsKeyboardCaptured)
        {
            text.Text = choice == KeyboardReleaseKey.None
                ? "Keys: terminal"
                : "Keys: terminal (" + NameOf(choice) + " releases)";
            ToolTip.SetTip(text, "Every key goes to the host, Esc and Alt included. "
                + (choice == KeyboardReleaseKey.None
                    ? "Click outside the terminal to use RetroTerm's own keys."
                    : "Press and let go of " + NameOf(choice) + " on its own to use RetroTerm's own keys."));
        }
        else
        {
            text.Text = "Keys: RetroTerm";
            ToolTip.SetTip(text, "The menu keys and shortcuts work. Click the terminal to send keys to the host again.");
        }
    }

    /// <summary>
    /// The key a release choice stands for.
    /// </summary>
    /// <param name="choice">
    /// The choice from Preferences.
    /// </param>
    /// <returns>
    /// The key, or Key.None when releasing by key is switched off.
    /// </returns>
    internal static Key ReleaseKeyFor(KeyboardReleaseKey choice)
    {
        return choice switch
        {
            KeyboardReleaseKey.RightCtrl => Key.RightCtrl,
            KeyboardReleaseKey.ScrollLock => Key.Scroll,
            KeyboardReleaseKey.Pause => Key.Pause,
            _ => Key.None,
        };
    }

    /// <summary>
    /// The words for a release choice, as the bottom row and Preferences show them.
    /// </summary>
    /// <param name="choice">
    /// The choice.
    /// </param>
    /// <returns>
    /// Its name.
    /// </returns>
    internal static string NameOf(KeyboardReleaseKey choice)
    {
        return choice switch
        {
            KeyboardReleaseKey.RightCtrl => "Right Ctrl",
            KeyboardReleaseKey.ScrollLock => "Scroll Lock",
            KeyboardReleaseKey.Pause => "Pause",
            _ => "none",
        };
    }

    // Right Ctrl going down reports itself as a held Ctrl; the other two carry no modifier.
    private static KeyModifiers ModifiersOf(Key key)
    {
        return key == Key.RightCtrl ? KeyModifiers.Control : KeyModifiers.None;
    }
}
