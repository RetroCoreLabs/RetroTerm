//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators
{
    /// <summary>
    /// Which modifiers, held with a letter, pick an ISPF action-bar choice on a 3270 tab: the
    /// letter is looked for, underlined, on the first row of the screen, the cursor goes there and
    /// Enter is pressed (the shortcut tnz has on Alt; docs\spec\IBM3270\KEYBOARD.md section 7.1).
    /// A Preferences setting (Ronny, 1 December 2026).
    /// </summary>
    /// <remarks>
    /// Alt+letter itself stays with the IBM keys (Alt+C Clear, Alt+R Reset and the others), so the
    /// shortcut needs other modifiers. No single pair is free on all three systems
    /// (KEYBOARD.md section 8.1, clash 1): on Windows Ctrl+Alt is how the AltGr key arrives, and
    /// AltGr+letter types characters on many layouts; on a Mac Option is Alt, and Option+Shift+letter
    /// types characters. So the default depends on the system (<see cref="Ibm3270IspfMenuKeys.ForThisSystem"/>).
    /// The numbers are the order of the choices in the Preferences box.
    /// </remarks>
    public enum Ibm3270IspfMenuKey
    {
        /// <summary>
        /// Alt+Shift+letter. The default on Windows and Linux.
        /// </summary>
        AltShift = 0,

        /// <summary>
        /// Ctrl+Alt+letter, which is Ctrl+Option on a Mac. The default on a Mac. On Windows it is
        /// also the AltGr key, so a letter the keyboard layout types with AltGr is taken instead.
        /// </summary>
        CtrlAlt = 1,

        /// <summary>
        /// No ISPF shortcut.
        /// </summary>
        Off = 2,
    }

    /// <summary>
    /// The default of <see cref="Ibm3270IspfMenuKey"/> for the system RetroTerm runs on, and the
    /// test of a key press against a choice.
    /// </summary>
    public static class Ibm3270IspfMenuKeys
    {
        /// <summary>
        /// The default for this system: Ctrl+Option on a Mac, Alt+Shift everywhere else.
        /// </summary>
        /// <returns>
        /// The default choice.
        /// </returns>
        public static Ibm3270IspfMenuKey ForThisSystem()
            => System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX) ? Ibm3270IspfMenuKey.CtrlAlt : Ibm3270IspfMenuKey.AltShift;

        /// <summary>
        /// Whether a key press is the ISPF shortcut under a choice: a letter A to Z with exactly
        /// the chosen modifiers held, no more and no fewer.
        /// </summary>
        /// <param name="choice">
        /// The chosen modifiers.
        /// </param>
        /// <param name="keyName">
        /// The Avalonia key name ("A" to "Z" for the letters).
        /// </param>
        /// <param name="shift">
        /// Shift held.
        /// </param>
        /// <param name="control">
        /// Ctrl held.
        /// </param>
        /// <param name="alt">
        /// Alt (Option on a Mac) held.
        /// </param>
        /// <param name="letter">
        /// The letter, in capitals, when it is the shortcut.
        /// </param>
        /// <returns>
        /// True when the press is the shortcut.
        /// </returns>
        public static bool IsShortcut(Ibm3270IspfMenuKey choice, string? keyName, bool shift, bool control, bool alt, out char letter)
        {
            letter = '\0';
            if (keyName == null || keyName.Length != 1 || keyName[0] < 'A' || keyName[0] > 'Z')
            {
                return false;
            }

            bool held = choice switch
            {
                Ibm3270IspfMenuKey.AltShift => alt && shift && !control,
                Ibm3270IspfMenuKey.CtrlAlt => alt && control && !shift,
                _ => false,
            };

            if (held)
            {
                letter = keyName[0];
            }

            return held;
        }

        /// <summary>
        /// How a choice is written for a person: "Alt+Shift", "Ctrl+Alt" (with "Ctrl+Option" on a
        /// Mac), or "Off".
        /// </summary>
        /// <param name="choice">
        /// The choice.
        /// </param>
        /// <returns>
        /// The modifiers in words.
        /// </returns>
        public static string Describe(Ibm3270IspfMenuKey choice) => choice switch
        {
            Ibm3270IspfMenuKey.AltShift => "Alt+Shift",
            Ibm3270IspfMenuKey.CtrlAlt => System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX) ? "Ctrl+Option" : "Ctrl+Alt",
            _ => "Off",
        };
    }

    /// <summary>
    /// A terminal with the ISPF action-bar shortcut (<see cref="Ibm3270IspfMenuKey"/>). The app sets
    /// it once on each new tab from Preferences.
    /// </summary>
    public interface IIspfMenuKeyTerminal
    {
        /// <summary>
        /// Gets or sets which modifiers, held with a letter, pick an ISPF action-bar choice. Read
        /// at every key press.
        /// </summary>
        Ibm3270IspfMenuKey IspfMenuKey { get; set; }
    }
}
