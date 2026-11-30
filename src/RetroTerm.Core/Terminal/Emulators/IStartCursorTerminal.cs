//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators
{
    /// <summary>
    /// How the cursor of a new 3270 tab starts: the global Preferences setting (Ronny,
    /// 30 November 2026). The CURSR BLINK and ALT CURSR keys still switch it while working, and
    /// what they switch to is never saved.
    /// </summary>
    /// <remarks>
    /// GA27-2890-4 p. 2-15: the normal cursor is an underline, the alternate cursor "is a reverse
    /// image of the character" (the block). The manual's 3278 starts steady; x3270 and web3270
    /// blink, so blinking underline is the default and the steady one stays a choice.
    /// </remarks>
    public enum Ibm3270StartCursor
    {
        /// <summary>
        /// The normal underline cursor, blinking. The default.
        /// </summary>
        BlinkingUnderline = 0,

        /// <summary>
        /// The alternate cursor, a reverse image of the character, blinking.
        /// </summary>
        BlinkingBlock = 1,

        /// <summary>
        /// The normal underline cursor, steady, as the IBM 3278 manual starts it.
        /// </summary>
        SteadyUnderline = 2,
    }

    /// <summary>
    /// A terminal whose starting cursor can be chosen (Ibm3270StartCursor). The app calls it once
    /// on each new tab, before the session runs.
    /// </summary>
    public interface IStartCursorTerminal
    {
        /// <summary>
        /// Sets the cursor shape and blink a new tab starts with. Call on the thread that made the
        /// terminal, before its session starts; the operator's keys switch it from there.
        /// </summary>
        /// <param name="start">
        /// The starting cursor.
        /// </param>
        void SetStartCursor(Ibm3270StartCursor start);
    }
}
