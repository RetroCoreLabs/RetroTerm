//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A printed screen of any terminal (PRINTSCREEN, the View menu, and a 3270 host's local copy
    /// asked for with the WCC Start Print bit) as a one-page <see cref="PrintJob"/>, so it goes out
    /// through the same text, PDF and system printer outputs as a printer job
    /// (<see cref="IPrintJobOutput"/>).
    /// </summary>
    /// <remarks>
    /// The page is a heading line, a blank line, then the screen's lines. The heading is RetroTerm's
    /// own addition (Ronny's PLAN item: "a date and time header"); a real local copy has none
    /// (GA23-0059-4 p. 8-3, for the 3270: "the resultant hard copy is a replica of the screen").
    /// </remarks>
    public static class ScreenPrint
    {
        /// <summary>
        /// The heading line: the heading text, two spaces, then the date and time as
        /// "yyyy-MM-dd HH:mm:ss".
        /// </summary>
        /// <param name="heading">
        /// The heading text, for example the tab's name and host; may be empty.
        /// </param>
        /// <param name="localTime">
        /// The time to print.
        /// </param>
        /// <returns>
        /// The line, with no trailing spaces.
        /// </returns>
        public static string HeadingLine(string? heading, DateTime localTime)
        {
            string time = localTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string text = heading?.Trim() ?? string.Empty;
            return text.Length == 0 ? time : text + "  " + time;
        }

        /// <summary>
        /// Builds the one-page job for a screen.
        /// </summary>
        /// <param name="heading">
        /// The heading text; the date and time are added (<see cref="HeadingLine"/>).
        /// </param>
        /// <param name="localTime">
        /// The time printed in the heading.
        /// </param>
        /// <param name="screenLines">
        /// The screen's lines, top to bottom, as they are to be printed. Trailing spaces are taken
        /// off, as every printed line is (<see cref="PrintJob"/>).
        /// </param>
        /// <returns>
        /// The job: one page.
        /// </returns>
        public static PrintJob BuildJob(string? heading, DateTime localTime, IReadOnlyList<string> screenLines)
            => BuildJob(heading, localTime, screenLines, null);

        /// <summary>
        /// Builds the one-page job for a screen that may carry a graphics picture.
        /// </summary>
        /// <param name="heading">
        /// The heading text; the date and time are added (<see cref="HeadingLine"/>).
        /// </param>
        /// <param name="localTime">
        /// The time printed in the heading.
        /// </param>
        /// <param name="screenLines">
        /// The screen's lines, top to bottom, as they are to be printed.
        /// </param>
        /// <param name="picture">
        /// The screen's graphics picture (TerminalEmulatorBase.PrintableScreenPicture), or null.
        /// The PDF puts it on the page above the lines; a text print writes it beside the text
        /// file as a PNG.
        /// </param>
        /// <returns>
        /// The job: one page.
        /// </returns>
        public static PrintJob BuildJob(string? heading, DateTime localTime, IReadOnlyList<string> screenLines, DotPicture? picture)
        {
            if (screenLines == null) throw new ArgumentNullException(nameof(screenLines));
            var page = new List<string>(screenLines.Count + 2)
            {
                HeadingLine(heading, localTime),
                string.Empty,
            };
            for (int i = 0; i < screenLines.Count; i++)
            {
                page.Add(screenLines[i].TrimEnd(' '));
            }

            return picture == null
                ? new PrintJob(new List<List<string>> { page }, 0, PrintJob.KindScreen)
                : new PrintJob(new List<List<string>> { page }, 0, PrintJob.KindScreen, new List<DotPicture?> { picture });
        }
    }
}
