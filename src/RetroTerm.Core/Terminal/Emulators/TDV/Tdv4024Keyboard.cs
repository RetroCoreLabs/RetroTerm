//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// The TDV 2215's own keyboard, Tandberg keyboard 4024: the code its ROM sends for each key.
    /// </summary>
    /// <remarks>
    /// <para><b>Why a class of its own, beside the 4580</b></para>
    /// Ronny's decision, 20 December 2026: the TDV 2215 gets its real keyboard instead of borrowing
    /// the TDV 2200's NOTIS 4580. The two keyboards use the same position names (the grid in the
    /// Tandberg "Keyboards Technical Info" text) but put different keys there: G13 is ORD on the
    /// 4580 and CLEAR on the 4024. <see cref="Tdv4580Keyboard"/> and its tables are measured against
    /// the 2200's firmware and are left exactly as they are; this class is the smallest addition that
    /// leaves them untouched.
    ///
    /// <para><b>What it covers, and what it does not</b></para>
    /// Only the keyboard step: the code the keyboard sends the terminal, read from the layout file
    /// (<see cref="Tdv4024KeyboardTables"/>). The terminal step, turning a code into host bytes, is in
    /// the 2215's own firmware, read 20 December 2026 and written as <see cref="Tdv2215KeyCodes"/>;
    /// TerminalSession.PressTdv2215KeyAsync puts the two together. CLEAR is used as well on its own:
    /// the 2215 waits for code FBh after a privacy message, and on the 4024 that is G13 (layout file
    /// line 156).
    /// </remarks>
    public static class Tdv4024Keyboard
    {
        /// <summary>
        /// The keyboard code of CLEAR (G13 on the 4024).
        /// </summary>
        public const int ClearCode = 0xFB;

        /// <summary>
        /// Says whether a key position exists on the 4024 keyboard.
        /// </summary>
        /// <param name="position">
        /// The key position, as the layout file names it (G13, B1).
        /// </param>
        /// <returns>
        /// True when the position has a row in the layout file.
        /// </returns>
        public static bool HasKey(string position)
        {
            return FirstRow(position) >= 0;
        }

        /// <summary>
        /// Gives the key's name as the layout file writes it.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <returns>
        /// The name from the first row for the position ("---" for a key the file gives no name).
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        public static string Legend(string position)
        {
            int row = FirstRow(position);
            if (row < 0)
            {
                throw new ArgumentException("no 4024 key at position " + position, nameof(position));
            }

            return Tdv4024KeyboardTables.Keys[row].Legend;
        }

        /// <summary>
        /// Gives the code the keyboard sends for a press, before the terminal sees it.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <param name="shift">
        /// True when Shift is held.
        /// </param>
        /// <param name="ctrl">
        /// True when Ctrl is held.
        /// </param>
        /// <returns>
        /// The code, or -1 when the layout file says the key is not used with these modifiers.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        /// <exception cref="NotSupportedException">
        /// Thrown for Ctrl and Shift together (the file has no column for it), and for G53 with Shift
        /// (the file has two rows for G53 that disagree, lines 103 and 153).
        /// </exception>
        public static int KeyboardCode(string position, bool shift, bool ctrl)
        {
            int row = FirstRow(position);
            if (row < 0)
            {
                throw new ArgumentException("no 4024 key at position " + position, nameof(position));
            }

            if (shift && ctrl)
            {
                throw new NotSupportedException(
                    "the 4024 layout file has no Ctrl+Shift column, so the code for " + position + " is not known");
            }

            Tdv4024Key key = Tdv4024KeyboardTables.Keys[row];
            int code = ctrl ? key.Ctrl : shift ? key.Shift : key.Normal;

            // A second row for the same position that gives another code: the file does not say
            // which is in the ROM, so no answer is made up.
            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            for (int i = row + 1; i < keys.Length; i++)
            {
                if (!string.Equals(keys[i].Position, position, StringComparison.Ordinal)) continue;
                int other = ctrl ? keys[i].Ctrl : shift ? keys[i].Shift : keys[i].Normal;
                if (other != code)
                {
                    throw new NotSupportedException(
                        "the 4024 layout file has two rows for " + position + " (lines " + key.Line + " and "
                        + keys[i].Line + ") that disagree");
                }
            }

            return code;
        }

        /// <summary>
        /// Whether a key press is CLEAR on the 4024: the keyboard sends code FBh for it.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <param name="shift">
        /// True when Shift is held.
        /// </param>
        /// <param name="ctrl">
        /// True when Ctrl is held.
        /// </param>
        /// <returns>
        /// True when the keyboard sends FBh for this press.
        /// </returns>
        /// <remarks>
        /// Every row for the position is looked at, so the two G53 rows (93h and F8h with Shift) both
        /// answer "not CLEAR" without one of them having to be picked. Ctrl with Shift has no column in
        /// the file; such a press is not taken as CLEAR (BUGS.md B53).
        /// </remarks>
        public static bool IsClearKey(string position, bool shift, bool ctrl)
        {
            if (shift && ctrl) return false;

            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            bool found = false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!string.Equals(keys[i].Position, position, StringComparison.Ordinal)) continue;
                int code = ctrl ? keys[i].Ctrl : shift ? keys[i].Shift : keys[i].Normal;
                if (code != ClearCode) return false;
                found = true;
            }

            return found;
        }

        private static int FirstRow(string position)
        {
            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                if (string.Equals(keys[i].Position, position, StringComparison.Ordinal)) return i;
            }

            return -1;
        }
    }
}
