//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Input
{
    /// <summary>
    /// A terminal that can print its screen (the IBM 3270 local copy), which the PRINTSCREEN
    /// command and the View menu's print items use.
    /// </summary>
    /// <remarks>
    /// Called on the session's pump thread (SessionPump.cs, the thread rule), so the screen read is
    /// the one the host last wrote.
    /// </remarks>
    public interface IScreenPrintTerminal
    {
        /// <summary>
        /// Prints the screen as one page: a heading line with the date and time, a blank line, then
        /// the screen's lines.
        /// </summary>
        /// <param name="output">
        /// Where it goes: pdf, printer or text (PrintScreenCommand.Outputs).
        /// </param>
        /// <param name="heading">
        /// The heading text, for example the tab's name and host; the date and time are added.
        /// </param>
        /// <param name="localTime">
        /// The time printed in the heading and used in the file name.
        /// </param>
        /// <returns>
        /// What happened, normally the full path of the file written.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The output cannot be used here (its message says why in plain words).
        /// </exception>
        string PrintScreen(string output, string heading, DateTime localTime);
    }
}
