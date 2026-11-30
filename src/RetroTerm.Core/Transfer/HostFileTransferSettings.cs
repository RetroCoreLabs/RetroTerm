//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Globalization;

namespace RetroTerm.Core.Transfer
{
    /// <summary>
    /// A terminal whose host file transfer takes per-connection settings: the IBM 3270's IND$FILE
    /// (HostConfiguration.Ibm3270TransferBufferSize, set by Ibm3270ConnectionSettings.ApplyToSession).
    /// </summary>
    public interface IHostFileTransferSettings
    {
        /// <summary>
        /// Gets or sets the transfer buffer size in bytes: the largest file transfer structured
        /// field the terminal offers the host, both ways (the LIMIN and LIMOUT of the DDM Query
        /// Reply, GA23-0059-4 p.6-37). Checked by <see cref="HostFileTransferSettings.CheckBufferSize"/>
        /// before it is set. The host reads it when it queries the terminal, which TK5 does when
        /// IND$FILE starts (IND-FILE-TRANSFER.md section 1.4).
        /// </summary>
        int TransferBufferSize { get; set; }

        /// <summary>
        /// Gets or sets the kind of host IND$FILE runs on: TSO, VM/CMS or CICS
        /// (HostConfiguration.Ibm3270FileTransferHost). It decides how HostFileTransfer writes the
        /// command, which screen counts as ready, and what is pressed after a transfer. Read by
        /// HOSTSEND, HOSTRECEIVE and the two transfer windows as their default.
        /// </summary>
        HostFileTransferHost HostType { get; set; }
    }

    /// <summary>
    /// The limits of the per-connection host file transfer settings, in one place for the
    /// connection window, CONNECT, CONNSAVE and terminal_open.
    /// </summary>
    public static class HostFileTransferSettings
    {
        /// <summary>
        /// The buffer size used when a connection sets none: what RetroTerm always used before it
        /// was a setting, and what TK5 was measured with (IND-FILE-TRANSFER.md section 4).
        /// </summary>
        public const int DefaultBufferSize = 16384;

        /// <summary>
        /// The smallest buffer size taken. IBM: "DFT attachment type supports buffer sizes ranging
        /// from 2K to 32K" (SS-HCS12-1372-00 "IND$FILE Datastream Description" p.24).
        /// </summary>
        public const int MinimumBufferSize = 2048;

        /// <summary>
        /// The largest buffer size taken. IBM's 32K would allow 32767 in the two-byte field, but
        /// measured on TK5 on 24 November 2026, 32767 lost an upload block with no error on either
        /// side while 32639 worked (IND-FILE-TRANSFER.md section 4 and Open question 2).
        /// </summary>
        public const int MaximumBufferSize = 32639;

        /// <summary>
        /// Checks a buffer size.
        /// </summary>
        /// <param name="size">
        /// The size in bytes.
        /// </param>
        /// <returns>
        /// Null when it can be used; otherwise what is wrong, in a sentence.
        /// </returns>
        public static string? CheckBufferSize(int size)
        {
            if (size < MinimumBufferSize || size > MaximumBufferSize)
            {
                return "The transfer buffer size must be from " + MinimumBufferSize.ToString(CultureInfo.InvariantCulture)
                    + " to " + MaximumBufferSize.ToString(CultureInfo.InvariantCulture) + " bytes, not "
                    + size.ToString(CultureInfo.InvariantCulture)
                    + " (IBM gives 2K to 32K; TK5 lost data at 32767).";
            }

            return null;
        }
    }
}
