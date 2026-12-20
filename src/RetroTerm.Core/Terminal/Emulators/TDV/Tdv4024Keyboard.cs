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
        /// The code, or -1 when the key is not used with these modifiers.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        /// <remarks>
        /// Lock and Caps off. Ctrl with Shift sends the Ctrl code (the ROM tests Ctrl first; see
        /// <see cref="KeyboardCode(string, bool, bool, bool, bool)"/>).
        /// </remarks>
        public static int KeyboardCode(string position, bool shift, bool ctrl)
        {
            return KeyboardCode(position, shift, ctrl, lockOn: false, capsOn: false);
        }

        /// <summary>
        /// Gives the code the keyboard sends for a press, with the keyboard's Lock and Caps state.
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
        /// <param name="lockOn">
        /// True when LOCK is latched (<see cref="Tdv4024KeyboardState.LockOn"/>).
        /// </param>
        /// <param name="capsOn">
        /// True when CAPS is on (<see cref="Tdv4024KeyboardState.CapsOn"/>).
        /// </param>
        /// <returns>
        /// The code, or -1 when the key sends nothing with these modifiers.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        /// <remarks>
        /// <para><b>Read in the ROM, not in the layout file</b></para>
        /// The layout file has no Lock or Ctrl+Shift column, so this follows the keyboard ROM's own
        /// code, 961292 2.asm, routine ProccessKey (lines 267-273) and the paths after it. The ROM
        /// tests the modifier bits in this order: Ctrl, then Shift, then Lock, then Caps.
        ///  - Ctrl (lines 342-358): only the Ctrl table is read; a key without the "use with Ctrl"
        ///    flag (bit 3) sends nothing. Shift held as well makes no difference.
        ///  - Shift or Lock (lines 304-330): a key flagged "use with Shift/Caps/Lock" (bit 1) sends
        ///    its Shift code. A key flagged "Shift, but not Caps/Lock" (bit 2 without bit 1) sends
        ///    its Shift code only when Shift itself is held (L0145 tests the held-Shift bit again),
        ///    so under Lock alone it sends nothing. Anything else sends nothing.
        ///  - Caps alone (lines 368-374): a key flagged "treat Caps as Normal" (bit 4) goes the
        ///    Normal way; any other key goes the Shift way above, where bit 2 keys send nothing
        ///    because Shift is not held.
        ///  - Nothing held (lines 275-287): the Normal code when the key has the Normal flag (bit 0).
        /// </remarks>
        public static int KeyboardCode(string position, bool shift, bool ctrl, bool lockOn, bool capsOn)
        {
            int row = FirstRow(position);
            if (row < 0)
            {
                throw new ArgumentException("no 4024 key at position " + position, nameof(position));
            }

            Tdv4024Key key = Tdv4024KeyboardTables.Keys[row];
            int code = CodeFromFlags(key, shift, ctrl, lockOn, capsOn);

            // A second row for the same position that gives another code: no answer is made up.
            // Since the ROM settled G53 (20 December 2026) the table has no position twice, so this
            // is a guard for a later edit of the table.
            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            for (int i = row + 1; i < keys.Length; i++)
            {
                if (!string.Equals(keys[i].Position, position, StringComparison.Ordinal)) continue;
                int other = CodeFromFlags(keys[i], shift, ctrl, lockOn, capsOn);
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
        /// Every row for the position is looked at, so a position held twice would have to agree on
        /// FBh. Ctrl with Shift is read the ROM's way: the Ctrl code, and no key has FBh there. Lock
        /// and Caps make no difference to G13 (flags 37h: used with Shift, Caps and Lock alike).
        /// </remarks>
        public static bool IsClearKey(string position, bool shift, bool ctrl)
        {
            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            bool found = false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!string.Equals(keys[i].Position, position, StringComparison.Ordinal)) continue;
                int code = CodeFromFlags(keys[i], shift, ctrl, lockOn: false, capsOn: false);
                if (code != ClearCode) return false;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// Says whether a position is one of the 4024's special keys, the ones the ROM reads as
        /// switches and not through the key table: SHIFT (B99, B11), LOCK (C0), CTRL (D0), CAPS (E0).
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <returns>
        /// True for the five special key positions.
        /// </returns>
        /// <remarks>
        /// The layout file's "Special keys" list (B99 SHIFT, B11 SHIFT, C0 LOCK, D0 CTRL, E0 CAPS,
        /// G54 BREAK). BREAK is left out here: it also has a row in the key table (line 154), and
        /// which of its two ROM paths the key is wired to is not known (BUGS.md B53).
        /// </remarks>
        public static bool IsSpecialKey(string position)
        {
            return SpecialKeyLegend(position) != null;
        }

        /// <summary>
        /// Gives the legend of a special key (SHIFT, LOCK, CTRL, CAPS), as the layout file's
        /// "Special keys" list names it.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <returns>
        /// The legend, or null when the position is not a special key.
        /// </returns>
        public static string? SpecialKeyLegend(string position)
        {
            switch (position)
            {
                case "B99":
                case "B11":
                    return "SHIFT";
                case "C0":
                    return "LOCK";
                case "D0":
                    return "CTRL";
                case "E0":
                    return "CAPS";
                default:
                    return null;
            }
        }

        /// <summary>
        /// Finds a 4024 key by a name: its legend in the layout file (CLEAR, MODE, ESC, TABLeft), a
        /// special key's name (SHIFT, LOCK, CTRL, CAPS), or its position (G53).
        /// </summary>
        /// <param name="name">
        /// The name, in any case.
        /// </param>
        /// <param name="position">
        /// The key's position when found; otherwise null.
        /// </param>
        /// <returns>
        /// True when exactly one key answers to the name. A legend the file gives several keys
        /// ("---") or none ("") is not a name.
        /// </returns>
        /// <remarks>
        /// SENDKEY on a 2215 asks here first: the 4580's names put some keys elsewhere (ESC is G0 on
        /// the 4580 and DEL on the 4024), so the 4580 table would press the wrong key.
        /// </remarks>
        public static bool TryFindPosition(string name, out string? position)
        {
            position = null;
            if (string.IsNullOrWhiteSpace(name)) return false;

            if (HasKey(name) || IsSpecialKey(name))
            {
                position = name;
                return true;
            }

            switch (name.ToUpperInvariant())
            {
                case "SHIFT": position = "B99"; return true;
                case "LOCK": position = "C0"; return true;
                case "CTRL": position = "D0"; return true;
                case "CAPS": position = "E0"; return true;
            }

            Tdv4024Key[] keys = Tdv4024KeyboardTables.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                string legend = keys[i].Legend;
                if (legend.Length == 0 || legend == "---") continue;
                if (!string.Equals(legend, name, StringComparison.OrdinalIgnoreCase)) continue;
                if (position != null && position != keys[i].Position)
                {
                    position = null;
                    return false;
                }

                position = keys[i].Position;
            }

            return position != null;
        }

        // The ROM's choice of table (961292 2.asm, ProccessKey lines 267-273 and the paths after it),
        // worked from the row's flag byte. Flag bits, from the layout file's header: bit 0 used with
        // Normal, bit 1 used with Shift/Caps/Lock, bit 2 used with Shift but not Caps/Lock, bit 3
        // used with Ctrl, bit 4 Caps treated as Normal. The codes come from the row's columns, which
        // agree with the flags (checked when the table was made).
        private static int CodeFromFlags(Tdv4024Key key, bool shift, bool ctrl, bool lockOn, bool capsOn)
        {
            int flags = key.Flags;

            // jb0 ProcessKeyWithCTRL: Ctrl is tested first. L015C: jb3, else IgnoreKey.
            if (ctrl)
            {
                return (flags & 0x08) != 0 ? key.Ctrl : -1;
            }

            // jb1 / jb2 ProcessKeyWithSHIFT: a held Shift and a latched Lock take the same path.
            if (shift || lockOn)
            {
                return ShiftPath(key, flags, shiftHeld: shift);
            }

            // jb3 ProcessKeyWithCAPS, L017A: jb4 goes the Normal way (L0110), else the Shift way
            // (L0132) with Shift not held.
            if (capsOn && (flags & 0x10) == 0)
            {
                return ShiftPath(key, flags, shiftHeld: false);
            }

            // L0110: jb0 sends the Normal code (L0116), else IgnoreKey.
            return (flags & 0x01) != 0 ? key.Normal : -1;
        }

        // L0132: jb1 sends the Shift code (L0138 -> L013A). jb2 goes to L0145, which tests the
        // HELD-Shift bit of r4 (bit 1) again and sends the Shift code only when it is set; otherwise
        // KeyDone, nothing sent. Neither flag: IgnoreKey.
        private static int ShiftPath(Tdv4024Key key, int flags, bool shiftHeld)
        {
            if ((flags & 0x02) != 0) return key.Shift;
            if ((flags & 0x04) != 0) return shiftHeld ? key.Shift : -1;
            return -1;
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
