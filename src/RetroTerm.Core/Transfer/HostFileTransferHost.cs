//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Transfer
{
    /// <summary>
    /// The kind of host an IND$FILE transfer talks to. It decides how the command is written, which
    /// screen counts as ready for it, and what is pressed after it (Ronny, 30 November 2026;
    /// docs\WEB3270-FILE-TRANSFER-OPTIONS.md section 1.4).
    /// </summary>
    /// <remarks>
    /// The source for each is the FTTERM manual, "IBM PC/Host File Transfer and Terminal Emulator"
    /// (docs\spec\IBM3270\IBM-manuals\PC_HOST_File_Transfer_and_Terminal_Emulator_Sep86.pdf),
    /// chapter 4, "Host Considerations". Only TSO has been tried on a real host (TK5); CMS and
    /// CICS are built from the manual and tested on constructed screens only.
    /// </remarks>
    public enum HostFileTransferHost
    {
        /// <summary>
        /// MVS/TSO: options straight after the data set name, keyword(value); ready is READY as the
        /// last thing on the screen (FTTERM p.4-43). Measured on TK5.
        /// </summary>
        Tso = 0,

        /// <summary>
        /// VM/CMS: a file id of "fn ft fm", options after an opening bracket; ready is the CMS
        /// ready message "R;" as the last thing on the screen (FTTERM p.4-41 and p.4-42).
        /// </summary>
        Cms = 1,

        /// <summary>
        /// CICS: a file name of up to 8 characters, options after an opening bracket, BINARY
        /// written out; ready is a cleared screen (FTTERM p.4-46 and p.4-47).
        /// </summary>
        Cics = 2,
    }

    /// <summary>
    /// The names of <see cref="HostFileTransferHost"/>, in one place for the connection window,
    /// CONNECT, CONNSAVE, terminal_open, HOSTSEND, HOSTRECEIVE and the two transfer windows.
    /// </summary>
    public static class HostFileTransferHosts
    {
        /// <summary>
        /// The words a command argument takes, in the order of the enum: tso, cms, cics.
        /// </summary>
        public static readonly IReadOnlyList<string> Names = new[] { "tso", "cms", "cics" };

        /// <summary>
        /// What a person reads for each, in the order of the enum.
        /// </summary>
        public static readonly IReadOnlyList<string> DisplayNames = new[] { "TSO (MVS)", "VM/CMS", "CICS" };

        /// <summary>
        /// The word for a host type.
        /// </summary>
        /// <param name="host">
        /// The host type.
        /// </param>
        /// <returns>
        /// "tso", "cms" or "cics".
        /// </returns>
        public static string Name(HostFileTransferHost host)
        {
            int i = (int)host;
            return i >= 0 && i < Names.Count ? Names[i] : Names[0];
        }

        /// <summary>
        /// Reads a host type word, in any case. "vm" is taken for cms too, the word x3270 uses.
        /// </summary>
        /// <param name="text">
        /// The word.
        /// </param>
        /// <param name="host">
        /// The host type; TSO when the word is not known.
        /// </param>
        /// <returns>
        /// True when the word is known.
        /// </returns>
        public static bool TryParse(string? text, out HostFileTransferHost host)
        {
            string word = (text ?? string.Empty).Trim();
            for (int i = 0; i < Names.Count; i++)
            {
                if (string.Equals(word, Names[i], StringComparison.OrdinalIgnoreCase))
                {
                    host = (HostFileTransferHost)i;
                    return true;
                }
            }

            if (string.Equals(word, "vm", StringComparison.OrdinalIgnoreCase))
            {
                host = HostFileTransferHost.Cms;
                return true;
            }

            host = HostFileTransferHost.Tso;
            return false;
        }

        /// <summary>
        /// The host type a stored setting means: null, empty or an unknown word is TSO, what
        /// RetroTerm always used before it was a setting.
        /// </summary>
        /// <param name="stored">
        /// The stored word (HostConfiguration.Ibm3270FileTransferHost).
        /// </param>
        /// <returns>
        /// The host type.
        /// </returns>
        public static HostFileTransferHost FromStored(string? stored)
        {
            TryParse(stored, out HostFileTransferHost host);
            return host;
        }

        /// <summary>
        /// What a refused host type word is told.
        /// </summary>
        /// <param name="given">
        /// The word given.
        /// </param>
        /// <returns>
        /// The sentence.
        /// </returns>
        public static string Refusal(string? given)
        {
            return "The file transfer host type must be tso, cms or cics, not '" + given + "'.";
        }
    }
}
