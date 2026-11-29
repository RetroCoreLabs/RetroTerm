//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Input
{
    /// <summary>
    /// A terminal with something to show in RetroTerm's own window status bar that its screen does
    /// not show: on a 3270, the LU name and the cursor position, which IBM's line 25 has no place
    /// for (SY27-2512-6 p. 2-3, figures 2-4 and 2-5).
    /// </summary>
    /// <remarks>
    /// Unlike the other terminal interfaces this one is read on the UI thread. The text is a
    /// snapshot the emulator writes on the session's pump thread each time it paints (one string
    /// reference, written and read whole), so reading it touches no emulator state
    /// (SessionPump.cs, the thread rule).
    /// </remarks>
    public interface IWindowStatusTerminal
    {
        /// <summary>
        /// Gets the text for the window status bar, such as "LU TCP00042 | 012/034", or null when
        /// there is nothing to show.
        /// </summary>
        string? WindowStatusText { get; }
    }
}
