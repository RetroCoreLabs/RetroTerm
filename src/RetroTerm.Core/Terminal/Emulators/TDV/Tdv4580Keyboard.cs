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
    /// The modifier states the shared TDV 2200 spec measured for every key.
    /// </summary>
    /// <remarks>
    /// Only these six exist because only these six were measured. A combination that is not here
    /// (shift lock with Ctrl, say) has no measured answer, so it cannot be asked for.
    /// </remarks>
    public enum Tdv4580Modifiers
    {
        /// <summary>
        /// No modifier.
        /// </summary>
        Plain,

        /// <summary>
        /// Shift held.
        /// </summary>
        Shift,

        /// <summary>
        /// Ctrl held.
        /// </summary>
        Ctrl,

        /// <summary>
        /// Ctrl and Shift held. The keyboard sends the control code, as with Ctrl alone.
        /// </summary>
        CtrlShift,

        /// <summary>
        /// The keyboard's LOCK (shift lock) on. The keyboard sends its shift lock code.
        /// </summary>
        Lock,

        /// <summary>
        /// The terminal's CAPS on. The keyboard sends its normal code and the terminal changes it.
        /// </summary>
        Caps,
    }

    /// <summary>
    /// Turns a press on the TDV 2200's 4580 keyboard into the bytes the terminal sends the host.
    /// </summary>
    /// <remarks>
    /// <para><b>One function for every way a key is pressed</b></para>
    /// Ronny's decision, 7 December 2026: one core function, and the on-screen keyboard, the PC
    /// keyboard mapper and SENDKEY all use it. It is tested case by case against the shared TDV 2200
    /// spec's keys.json (1476 cases, measured on the real firmware), in
    /// <c>Tdv2200SpecKeyTests</c>.
    ///
    /// <para><b>The two steps the hardware takes</b></para>
    /// Step one is the keyboard: its ROM (965313) holds four codes per key position, for normal,
    /// shifted, shift lock and control, and the modifier picks one. Ctrl with Shift sends the control
    /// code. CAPS is not the keyboard's: with CAPS on it sends the normal code.
    ///
    /// Step two is the terminal: it turns the keyboard code into host bytes. The keyboard's codes are
    /// not ASCII (the "- _" key sends 2F, which the terminal sends on as 2D), codes from 80 up are
    /// function keys that send one control byte in set-up state A and <c>ESC [ nn _</c> in state B,
    /// and with CAPS on the terminal sends the upper-case form of a lower-case result.
    ///
    /// <para><b>What is measured and what is read</b></para>
    /// The keyboard step is read from the ROM (keys.json copies the ROM's tables). The terminal step is
    /// measured: <see cref="Tdv4580KeyboardTables"/> holds what the firmware sent for each code. The
    /// CAPS rule (61 to 7D become 41 to 5D) is the pattern every CAPS case in keys.json follows; the
    /// firmware routine that does it has not been read.
    /// </remarks>
    public static class Tdv4580Keyboard
    {
        /// <summary>
        /// Says whether a key position exists on the 4580 keyboard.
        /// </summary>
        /// <param name="position">
        /// The key position, as the spec names it (G0, F51, B1).
        /// </param>
        /// <returns>
        /// True when the position is a key.
        /// </returns>
        public static bool HasKey(string position)
        {
            return Tdv4580KeyboardTables.Rom.ContainsKey(position);
        }

        /// <summary>
        /// Gives the code the keyboard sends for a press, before the terminal sees it.
        /// </summary>
        /// <param name="position">
        /// The key position, as the spec names it.
        /// </param>
        /// <param name="modifiers">
        /// The modifier state.
        /// </param>
        /// <returns>
        /// The code, with a two-byte code as 0xFFxx, or -1 when the keyboard sends nothing.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        public static int KeyboardCode(string position, Tdv4580Modifiers modifiers)
        {
            if (!Tdv4580KeyboardTables.Rom.TryGetValue(position, out int[]? rom))
            {
                throw new ArgumentException("no 4580 key at position " + position, nameof(position));
            }

            switch (modifiers)
            {
                case Tdv4580Modifiers.Shift:
                    return rom[1];
                case Tdv4580Modifiers.Lock:
                    return rom[2];
                case Tdv4580Modifiers.Ctrl:
                case Tdv4580Modifiers.CtrlShift:
                    return rom[3];
                default:
                    // Plain, and Caps: CAPS belongs to the terminal, so the keyboard sends its normal code.
                    return rom[0];
            }
        }

        /// <summary>
        /// Gives the bytes the terminal sends the host for a key press.
        /// </summary>
        /// <param name="position">
        /// The key position, as the spec names it (G0, F51, B1).
        /// </param>
        /// <param name="modifiers">
        /// The modifier state.
        /// </param>
        /// <param name="extendedControl">
        /// True in set-up state B (Extended Control on, RetroTerm's default), false in state A.
        /// </param>
        /// <returns>
        /// The host bytes, empty when the press sends nothing.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="position"/> is not a key.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the keyboard code has no measured translation. Every code a 4580 key sends is in
        /// the tables, so this means the tables and the ROM codes disagree.
        /// </exception>
        public static byte[] Press(string position, Tdv4580Modifiers modifiers, bool extendedControl)
        {
            int code = KeyboardCode(position, modifiers);
            if (code < 0)
            {
                return Array.Empty<byte>();
            }

            var table = extendedControl ? Tdv4580KeyboardTables.StateB : Tdv4580KeyboardTables.StateA;
            if (!table.TryGetValue(code, out byte[]? host))
            {
                throw new InvalidOperationException(
                    "keyboard code " + code.ToString("X2") + " from " + position + " has no measured translation");
            }

            if (modifiers == Tdv4580Modifiers.Caps && host.Length == 1 && host[0] >= 0x61 && host[0] <= 0x7D)
            {
                return new[] { (byte)(host[0] - 0x20) };
            }

            // A copy, so a caller cannot change the table.
            return (byte[])host.Clone();
        }
    }
}
