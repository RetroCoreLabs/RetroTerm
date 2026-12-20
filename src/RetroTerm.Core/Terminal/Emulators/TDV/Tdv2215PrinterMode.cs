//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// The TDV 2215's Printer Mode switch (PM): how the printer is controlled, and what the PRINT
    /// key does.
    /// </summary>
    /// <remarks>
    /// TDV 2215 Functional Specifications 4.2.14 (docs/spec/TDV2215/TDV2215.md): "It has three
    /// settings: LOCAL/REM, REMOTE and LOG", and "The default setting is LOCAL/REM." The order is the
    /// manual's, and the same as switch 69 in the 8.7 table (LOC/REM, REM, LOG).
    /// </remarks>
    public enum Tdv2215PrinterMode
    {
        /// <summary>
        /// LOCAL/REM, the default: the PRINT key prints the screen on the terminal's own printer
        /// and sends nothing; MC codes from the host still work.
        /// </summary>
        LocalRemote,

        /// <summary>
        /// REMOTE: only the host starts a printout; "The PRINT key generates the code MC and no
        /// action is taken locally."
        /// </summary>
        Remote,

        /// <summary>
        /// LOG: lines go to the printer as the cursor leaves them; "The PRINT key will be ignored in
        /// this mode."
        /// </summary>
        Log,
    }

    /// <summary>
    /// The words for <see cref="Tdv2215PrinterMode"/> in a saved connection, in CONNSAVE and in the
    /// connection window: one list, so every surface reads the same.
    /// </summary>
    public static class Tdv2215PrinterModes
    {
        /// <summary>
        /// The stored and typed words, in the enum's order: local, remote, log.
        /// </summary>
        public static readonly string[] Names = { "local", "remote", "log" };

        /// <summary>
        /// The words shown in the connection window, in the enum's order.
        /// </summary>
        public static readonly IReadOnlyList<string> DisplayNames = new[]
        {
            "Local/Remote (the default: PRINT prints the screen here, nothing is sent)",
            "Remote (PRINT sends the host CSI i; Shift+Ctrl PRINT sends CSI 4 i)",
            "Log (PRINT is ignored)",
        };

        /// <summary>
        /// Reads a word (local, remote, log, any case; "loc/rem" and "rem" as the manual writes them).
        /// </summary>
        /// <param name="word">
        /// The word.
        /// </param>
        /// <param name="mode">
        /// The mode, when the word is one.
        /// </param>
        /// <returns>
        /// True when the word names a mode.
        /// </returns>
        public static bool TryParse(string? word, out Tdv2215PrinterMode mode)
        {
            mode = Tdv2215PrinterMode.LocalRemote;
            if (string.IsNullOrWhiteSpace(word)) return false;

            switch (word.Trim().ToUpperInvariant())
            {
                case "LOCAL":
                case "LOC/REM":
                case "LOCAL/REMOTE":
                case "LOCAL/REM":
                    mode = Tdv2215PrinterMode.LocalRemote;
                    return true;
                case "REMOTE":
                case "REM":
                    mode = Tdv2215PrinterMode.Remote;
                    return true;
                case "LOG":
                    mode = Tdv2215PrinterMode.Log;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The stored word for a mode.
        /// </summary>
        /// <param name="mode">
        /// The mode.
        /// </param>
        /// <returns>
        /// local, remote or log.
        /// </returns>
        public static string Name(Tdv2215PrinterMode mode) => Names[(int)mode];

        /// <summary>
        /// Reads a stored value: null, empty or a word that is not a mode is the default, LOCAL/REM.
        /// </summary>
        /// <param name="stored">
        /// The stored word, or null.
        /// </param>
        /// <returns>
        /// The mode.
        /// </returns>
        public static Tdv2215PrinterMode FromStored(string? stored)
        {
            return TryParse(stored, out Tdv2215PrinterMode mode) ? mode : Tdv2215PrinterMode.LocalRemote;
        }

        /// <summary>
        /// The words a refusal lists.
        /// </summary>
        /// <param name="word">
        /// The word that was given.
        /// </param>
        /// <returns>
        /// A sentence naming the word and the three that are allowed.
        /// </returns>
        public static string Refusal(string? word)
        {
            return "'" + (word ?? string.Empty) + "' is not a TDV 2215 printer mode: use " + String.Join(", ", Names);
        }
    }
}
