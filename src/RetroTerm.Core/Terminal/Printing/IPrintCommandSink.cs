//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A printer port that makes one file per host print, so it needs to know where one host
    /// print command ends.
    /// </summary>
    /// <remarks>
    /// <para><b>Why this is not <see cref="IPrintSink.EndJob"/></b></para>
    /// A real printer has continuous paper. A screen print with DECPFF reset leaves the page open,
    /// and the next print goes on the same sheet; <c>MediaCopyTests.WithoutDecpffThePageStaysOpen</c>
    /// pins that, and the PDF sink keeps the sheet open the same way. A port that writes one PDF
    /// per print (<see cref="HostPrintCollector"/>) still has to know when a print is over, or the
    /// file would never be written. So the emulator says it here, after each host print command
    /// that is complete in itself (a screen print, a cursor line print with autoprint off, and
    /// autoprint being turned off), and a continuous-paper sink simply does not implement this.
    /// </remarks>
    public interface IPrintCommandSink
    {
        /// <summary>
        /// One host print command has finished; what it printed is a whole print.
        /// </summary>
        void PrintCommandFinished();
    }
}
