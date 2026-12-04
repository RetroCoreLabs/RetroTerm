//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using Avalonia;
using Avalonia.Controls;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop.Helpers;

namespace RetroTerm.Desktop;

/// <summary>
/// The virtual keyboard's own window snapped under the main window (Ronny, 3 December 2026).
/// </summary>
/// <remarks>
/// <para>
/// Undocked, the keyboard is a window of its own whose top edge sits on the main window's bottom
/// edge, centred under it (<see cref="KeyboardSnap.Place"/>). It moves with the main window and
/// follows a resize; nothing resizes the main window or the terminal. Near the bottom of the
/// screen it goes up over the main window's lower part rather than off the screen.
/// </para>
/// <para>
/// Dragged away by the user, it unsnaps and stays where it was put; dropped again within
/// <see cref="KeyboardSnap.SnapDistance"/> pixels of the snapped spot, it snaps back. Docked
/// (ui.tool.dock), it is inside the main window as before and none of this applies; undocked
/// again, it is put back in the snapped spot when it was snapped.
/// </para>
/// </remarks>
public partial class MainWindow
{
    // True while the keyboard follows the main window; false after the user dragged it away.
    private bool _keyboardSnapped = true;

    // True while this code itself moves the keyboard, so that move is not taken for a drag.
    private bool _placingKeyboard;

    private bool _keyboardSnapWired;

    /// <summary>
    /// The screen's working area to keep the keyboard inside, in place of the real screen's. For
    /// tests; null uses the screen the main window is on.
    /// </summary>
    internal PixelRect? WorkingAreaForTesting { get; set; }

    /// <summary>
    /// Whether the keyboard follows the main window now. For tests.
    /// </summary>
    internal bool KeyboardSnappedForTesting => _keyboardSnapped;

    // Wires the main window's moves and resizes, and the keyboard window's own moves, once.
    private void WireKeyboardSnap(Window keyboard)
    {
        if (_keyboardSnapWired) return;
        _keyboardSnapWired = true;
        // Placed by this code, not centred on the main window when it opens: the platform's own
        // centring moved it away from the snapped spot and was taken for a drag that unsnapped it.
        keyboard.WindowStartupLocation = WindowStartupLocation.Manual;
        PositionChanged += (_, _) => FollowWithKeyboard();
        Resized += (_, _) => FollowWithKeyboard();
        keyboard.PositionChanged += (_, _) => OnKeyboardMoved(keyboard);
        keyboard.Resized += (_, _) => FollowWithKeyboard();
        if (keyboard is Views.VirtualKeyboardWindow vk)
            vk.AttachRequested += () => RunUiCommand("ui.keyboard.attach");
    }

    // The main window moved or changed size: the snapped keyboard comes along.
    private void FollowWithKeyboard()
    {
        if (_keyboardSnapped) PlaceKeyboard();
    }

    // Puts the keyboard window in the snapped spot, when it is showing on its own (or, with
    // beforeShow, just before it is shown, so it opens there).
    private void PlaceKeyboard(bool beforeShow = false)
    {
        Window? keyboard = _virtualKeyboardWindow;
        if (keyboard == null || (!beforeShow && !keyboard.IsVisible) || IsToolDocked("virtual-keyboard")) return;
        PixelPoint spot = KeyboardSpot(keyboard);
        if (keyboard.Position == spot) return;
        _placingKeyboard = true;
        try
        {
            keyboard.Position = spot;
        }
        finally
        {
            _placingKeyboard = false;
        }
    }

    // The keyboard moved. Not by this code: the user dragged it, so it snaps when it was dropped
    // near the snapped spot and unsnaps otherwise.
    private void OnKeyboardMoved(Window keyboard)
    {
        if (_placingKeyboard || !keyboard.IsVisible || IsToolDocked("virtual-keyboard")) return;
        bool near = KeyboardSnap.IsNearEdge(OuterPixels(keyboard), KeyboardSpot(keyboard), OuterPixels(this));
        _keyboardSnapped = near;
        if (near) PlaceKeyboard();
        SyncKeyboardAttach();
    }

    /// <summary>
    /// What ui.keyboard.attach does, and the keyboard window's attach button: hooks the keyboard
    /// back on under the main window.
    /// </summary>
    /// <returns>
    /// Ok when it is hooked on; a failure when it is not open or is docked inside the main window.
    /// </returns>
    internal CommandResult AttachKeyboard()
    {
        if (_virtualKeyboardWindow == null || !_virtualKeyboardWindow.IsVisible)
            return CommandResult.Fail("the virtual keyboard is not open (ui.tool.open tool=virtual-keyboard)");
        if (IsToolDocked("virtual-keyboard"))
            return CommandResult.Fail("the virtual keyboard is docked inside the main window");
        _keyboardSnapped = true;
        PlaceKeyboard();
        SyncKeyboardAttach();
        return CommandResult.Ok("virtual keyboard: hooked on under the main window");
    }

    // The keyboard window's attach button is usable only while it is unhooked.
    private void SyncKeyboardAttach()
    {
        _virtualKeyboardWindow?.SetAttached(_keyboardSnapped);
    }

    private PixelPoint KeyboardSpot(Window keyboard)
    {
        PixelRect? area = WorkingAreaForTesting ?? Screens?.ScreenFromWindow(this)?.WorkingArea;
        return KeyboardSnap.Place(OuterPixels(this), OuterPixels(keyboard).Size, area);
    }

    // A window's outer edges in screen pixels: its position and its frame size (the client size
    // where the platform gives no frame size, as the headless test platform does).
    private static PixelRect OuterPixels(Window window)
    {
        Size size = window.FrameSize ?? window.ClientSize;
        double scale = window.RenderScaling;
        return new PixelRect(window.Position, new PixelSize((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale)));
    }
}
