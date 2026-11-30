//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A terminal whose HOST can ask it to print its screen. Today only the IBM 3270 display (the
    /// WCC Start Print bit, GA23-0059-4 p. 3-3); whether VT or TDV hosts can do the same is not
    /// known here (PLAN.md), so nothing else implements it.
    /// </summary>
    /// <remarks>
    /// The session gives the terminal <see cref="LocalCopyPrinter"/>, which prints through the one
    /// shared path (<see cref="ScreenPrinter"/>), so a host's print and the user's print are the
    /// same print. The terminal calls it on the session thread; it returns where the print went,
    /// or throws with the reason in plain words.
    /// </remarks>
    public interface ILocalCopyTerminal
    {
        /// <summary>
        /// Gets or sets what prints the screen when the host asks; null when no session has given
        /// one, and then the terminal says the print could not be made.
        /// </summary>
        Func<string>? LocalCopyPrinter { get; set; }
    }
}
