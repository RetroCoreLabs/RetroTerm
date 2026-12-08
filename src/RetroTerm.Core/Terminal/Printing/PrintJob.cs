//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// One finished print, from a printer the host writes to (a 3287, a line printer) or a printed screen: its pages, each a list of printed lines. A page ends where
    /// the host sent a Form Feed.
    /// </summary>
    /// <remarks>
    /// Lines carry no trailing spaces. The paper does not show them, and pr3287 drops them as well
    /// (x3270 Common\pr3287\ctlr.c, dump_formatted: "trailing spaces and nulls suppressed").
    /// </remarks>
    public sealed class PrintJob
    {
        private readonly List<List<string>> _pages;
        private readonly List<DotPicture?>? _pictures;

        /// <summary>
        /// Creates a job from its pages.
        /// </summary>
        /// <param name="pages">
        /// The pages, in print order. The list is taken over, not copied.
        /// </param>
        /// <param name="bytesReceived">
        /// How many record bytes the host sent for this job.
        /// </param>
        public PrintJob(List<List<string>> pages, long bytesReceived)
            : this(pages, bytesReceived, KindJob)
        {
        }

        /// <summary>
        /// Creates a print of a given kind from its pages.
        /// </summary>
        /// <param name="pages">
        /// The pages, in print order. The list is taken over, not copied.
        /// </param>
        /// <param name="bytesReceived">
        /// How many record bytes the host sent for this job; 0 for a printed screen.
        /// </param>
        /// <param name="kind">
        /// <see cref="KindJob"/> or <see cref="KindScreen"/>; it goes into the file name.
        /// </param>
        public PrintJob(List<List<string>> pages, long bytesReceived, string kind)
            : this(pages, bytesReceived, kind, null)
        {
        }

        /// <summary>
        /// Creates a print whose pages may carry a dot picture as well as their lines.
        /// </summary>
        /// <param name="pages">
        /// The pages, in print order. The list is taken over, not copied.
        /// </param>
        /// <param name="bytesReceived">
        /// How many bytes the host sent for this job.
        /// </param>
        /// <param name="kind">
        /// <see cref="KindJob"/> or <see cref="KindScreen"/>.
        /// </param>
        /// <param name="pictures">
        /// One entry per page, null where a page has no picture; or null when no page has one.
        /// </param>
        public PrintJob(List<List<string>> pages, long bytesReceived, string kind, List<DotPicture?>? pictures)
        {
            _pages = pages;
            _pictures = pictures;
            BytesReceived = bytesReceived;
            Kind = kind ?? KindJob;
        }

        /// <summary>
        /// The kind of a print job the host sent to a printer (a 3287 or a line printer).
        /// </summary>
        public const string KindJob = "job";

        /// <summary>
        /// The kind of a printed screen (PRINTSCREEN, the View menu, a host's local copy).
        /// </summary>
        public const string KindScreen = "screen";

        /// <summary>
        /// Gets what this print is, <see cref="KindJob"/> or <see cref="KindScreen"/>, for the file
        /// name.
        /// </summary>
        public string Kind { get; }

        /// <summary>
        /// The last line of a job the connection cut short, as it is printed on the paper (text
        /// and PDF alike). Ronny's wording, 30 November 2026.
        /// </summary>
        public const string IncompleteLine = "*** connection closed, job incomplete ***";

        /// <summary>
        /// Gets a value indicating whether the connection closed while this job was still
        /// arriving, so the host may not have sent all of it. Its file name then carries
        /// "-incomplete" (<see cref="PrintJobFiles.NewPath"/>)
        /// and its last line is <see cref="IncompleteLine"/>.
        /// </summary>
        /// <remarks>
        /// Only a closed connection marks a job. The quiet time does not: on TK5 and on every
        /// Hercules line printer it IS the normal end of a job, because Hercules sends no
        /// end-of-job mark, so marking it would mark every job (Ronny, 30 November 2026).
        /// </remarks>
        public bool Incomplete { get; private set; }

        /// <summary>
        /// Marks this job as cut short by the connection closing: <see cref="Incomplete"/> becomes
        /// true and <see cref="IncompleteLine"/> is added as the last line of the last page.
        /// </summary>
        public void MarkIncomplete()
        {
            if (Incomplete)
            {
                return;
            }

            Incomplete = true;
            if (_pages.Count == 0)
            {
                _pages.Add(new List<string>());
            }

            _pages[_pages.Count - 1].Add(IncompleteLine);
        }

        /// <summary>
        /// Gets the number of pages.
        /// </summary>
        public int PageCount => _pages.Count;

        /// <summary>
        /// Gets how many 3270 record bytes the host sent while this job was being built.
        /// </summary>
        public long BytesReceived { get; }

        /// <summary>
        /// Gets the lines of one page.
        /// </summary>
        /// <param name="page">
        /// The page, from 0.
        /// </param>
        /// <returns>
        /// The page's lines, top to bottom.
        /// </returns>
        public IReadOnlyList<string> Page(int page) => _pages[page];

        /// <summary>
        /// Gets the dot picture a printer struck on one page, drawn above the page's lines.
        /// </summary>
        /// <param name="page">
        /// The page, from 0.
        /// </param>
        /// <returns>
        /// The picture, or null when the page has none.
        /// </returns>
        public DotPicture? Picture(int page)
            => _pictures != null && page < _pictures.Count ? _pictures[page] : null;

        /// <summary>
        /// Gets a value indicating whether any page carries a dot picture.
        /// </summary>
        public bool HasPictures
        {
            get
            {
                if (_pictures == null) return false;
                for (int i = 0; i < _pictures.Count; i++)
                {
                    if (_pictures[i] != null) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// The job as plain text: every line ends with <paramref name="newLine"/>, and a Form Feed
        /// character (X'0C') stands between two pages, the way pr3287 writes a job to a file.
        /// </summary>
        /// <param name="newLine">
        /// The line end to write, for example "\r\n" on Windows.
        /// </param>
        /// <returns>
        /// The text of the whole job.
        /// </returns>
        public string ToText(string newLine)
        {
            if (newLine == null) throw new ArgumentNullException(nameof(newLine));
            var text = new StringBuilder();
            for (int page = 0; page < _pages.Count; page++)
            {
                if (page > 0)
                {
                    text.Append('\f');
                }

                List<string> lines = _pages[page];
                for (int line = 0; line < lines.Count; line++)
                {
                    text.Append(lines[line]).Append(newLine);
                }
            }

            return text.ToString();
        }
    }
}
