//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Desktop.Themes;

/// <summary>
/// Which key, pressed and let go on its own, gives the keyboard back to RetroTerm from a terminal
/// that has captured it (UI style guide section 12). Right Alt is not offered: on many European
/// layouts, Norwegian among them, it is AltGr and types characters such as @ and {.
/// </summary>
public enum KeyboardReleaseKey
{
    /// <summary>
    /// Right Ctrl, the default in every Retro app.
    /// </summary>
    RightCtrl,

    /// <summary>
    /// Scroll Lock, for a host that needs Right Ctrl.
    /// </summary>
    ScrollLock,

    /// <summary>
    /// Pause.
    /// </summary>
    Pause,

    /// <summary>
    /// No key releases; clicking outside the terminal is the only way.
    /// </summary>
    None,
}
