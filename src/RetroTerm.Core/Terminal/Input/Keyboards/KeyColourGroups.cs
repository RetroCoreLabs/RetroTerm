//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Input.Keyboards
{
    /// <summary>
    /// How the on-screen IBM keyboards (IBM 3278 and KB 3270 Plus) colour their keys. Chosen in
    /// Preferences and on the keyboard window (Ronny, 1 December 2026).
    /// </summary>
    public enum IbmKeyboardColourStyle
    {
        /// <summary>
        /// Keys coloured by what they do, to guide the user: PF keys light blue, keys that talk
        /// to the host amber, Enter green, editing keys teal, cursor keys grey, typing keys
        /// off-white. The default (Ronny's choice).
        /// </summary>
        ColourGuide,

        /// <summary>
        /// The colours of the real keyboards: white and charcoal on the 3278, off-white and grey
        /// on the KB 3270 Plus (with its PF1 to PF12 light blue when Preferences say so).
        /// </summary>
        IbmOriginal,
    }

    /// <summary>
    /// What a key does, for the Colour guide style.
    /// </summary>
    public enum KeyColourGroup
    {
        /// <summary>
        /// A key that types a character (letters, digits, the number pad, the space bar).
        /// </summary>
        Typing,

        /// <summary>
        /// A program function key, PF1 to PF24.
        /// </summary>
        ProgramFunction,

        /// <summary>
        /// A key that talks to the host without being Enter or a PF key: PA1 to PA3, Clear,
        /// Attn, Sys Req and Cursor Select.
        /// </summary>
        Host,

        /// <summary>
        /// Enter.
        /// </summary>
        Enter,

        /// <summary>
        /// A key that changes the screen locally: Reset, Erase EOF, Erase Input, Insert, Delete,
        /// Dup and Field Mark.
        /// </summary>
        Editing,

        /// <summary>
        /// A key that moves the cursor or changes how it looks: arrows, Tab, Back Tab, New Line,
        /// Home, Backspace, Cursor Blink, Alt Cursor.
        /// </summary>
        Cursor,

        /// <summary>
        /// Shift, Alt and the locks.
        /// </summary>
        Modifier,

        /// <summary>
        /// A key that does nothing here (a key a 3270 has no use for, such as the KB 3270 Plus
        /// Help or Esc).
        /// </summary>
        Unused,
    }

    /// <summary>
    /// Sorts keys into <see cref="KeyColourGroup"/>s. One place, so the drawing and the tests
    /// agree on which key is which.
    /// </summary>
    public static class KeyColourGroups
    {
        /// <summary>
        /// The group of one key.
        /// </summary>
        /// <param name="cap">
        /// The key.
        /// </param>
        /// <returns>
        /// What the key does, by its plain press. A key whose only function is its Alt press (the
        /// blank 3278 key with ERASE INPUT on its front) is sorted by that.
        /// </returns>
        public static KeyColourGroup Of(KeyCap cap)
        {
            if (cap.Latch != KeyLatch.None || cap.Role == KeyRole.Modifier)
            {
                return KeyColourGroup.Modifier;
            }

            string? press = cap.Press;
            if (press == null && cap.Role != KeyRole.Character)
            {
                press = cap.AltPress;
            }

            if (press == null)
            {
                // Typing keys type text; a non-character key with no press is unused here.
                return cap.Types != null || cap.Role == KeyRole.Character ? KeyColourGroup.Typing : KeyColourGroup.Unused;
            }

            if (press.Length > 2 && press[0] == 'P' && press[1] == 'F')
            {
                return KeyColourGroup.ProgramFunction;
            }

            switch (press)
            {
                case "ENTER":
                    return KeyColourGroup.Enter;
                case "PA1":
                case "PA2":
                case "PA3":
                case "CLEAR":
                case "ATTN":
                case "SYSREQ":
                case "CURSORSELECT":
                    return KeyColourGroup.Host;
                case "RESET":
                case "ERASEEOF":
                case "ERASEINPUT":
                case "INSERT":
                case "DELETE":
                case "DUP":
                case "FIELDMARK":
                    return KeyColourGroup.Editing;
                default:
                    return KeyColourGroup.Cursor;
            }
        }
    }
}
