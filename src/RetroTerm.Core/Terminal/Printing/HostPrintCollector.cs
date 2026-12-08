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
    /// The printer port of a VT or TDV terminal in a session: it gathers what the host prints
    /// (media copy, printer controller or relay mode, autoprint or LOG mode) into a
    /// <see cref="PrintJob"/>, and hands each finished job to the session, which writes it through
    /// the one shared print path (<see cref="ScreenPrinter.PrintHostJob"/>): the same PDF naming,
    /// the same print setting (Ask, PDF only, PDF and print) and the same Printed Files list as
    /// every other print.
    /// </summary>
    /// <remarks>
    /// <para><b>Where a job ends</b></para>
    ///  - Printer controller mode (VT <c>CSI 5 i</c>) and relay printing (TDV MC 5) end at
    ///    <c>CSI 4 i</c>: the terminal calls <see cref="EndJob"/>.
    ///  - A screen print, a cursor line print with autoprint off, and autoprint or LOG mode being
    ///    turned off end through <see cref="PrintCommandFinished"/>.
    ///
    /// <para><b>Text, not a printer language</b></para>
    /// The bytes become lines of text. A line ends at CR, LF or CR LF; a Form Feed (X'0C', or
    /// <see cref="FormFeed"/>) starts a new page; a TAB goes to the next multiple of eight
    /// columns; an escape sequence for the printer (ESC [ ... final, or ESC and one byte) and every
    /// other control byte is left out, because a PDF has no printer to obey it. A sixel picture
    /// sent in printer controller mode therefore does not appear (docs\PLAN.md). Bytes are read as
    /// UTF-8, which is what the terminal's own screen print writes (TerminalEmulatorBase.PrintRows)
    /// and is ASCII for an ASCII host.
    ///
    /// <para><b>Dot pictures</b></para>
    /// Every byte also goes to a 9-pin Epson printer model (<see cref="EpsonDotPrinter"/>), which
    /// is what draws the TDV 2200 graphics board's hard copy (ESC A 8, then ESC K bands). Bytes of
    /// an ESC command, bit-image columns included, are left out of the text, and a page on which
    /// the printer struck dots carries that picture (<see cref="PrintJob.Picture"/>) and drops its
    /// empty lines, which were only the paper feeds between the bands. Added 8 December 2026 (Ronny:
    /// "print should support to file, pdf and screen/window"); until then the hard copy came out as
    /// a page of unreadable characters.
    /// </remarks>
    public sealed class HostPrintCollector : IPrintSink, IPrintCommandSink
    {
        private readonly Action<PrintJob> _printed;
        private List<List<string>> _pages = new List<List<string>>();
        private List<string> _page = new List<string>();
        private List<DotPicture?> _pictures = new List<DotPicture?>();
        private readonly EpsonDotPrinter _dotPrinter = new EpsonDotPrinter();
        private byte[] _line = new byte[256];
        private int _lineLength;
        private bool _lastWasCr;
        private long _bytes;
        private bool _anything;

        /// <summary>
        /// Creates the port.
        /// </summary>
        /// <param name="printed">
        /// Called with each finished job, on the thread that fed the port (the session thread).
        /// </param>
        public HostPrintCollector(Action<PrintJob> printed)
        {
            _printed = printed ?? throw new ArgumentNullException(nameof(printed));
        }

        /// <summary>
        /// Gets a value indicating whether part of a job has arrived and is not printed yet.
        /// </summary>
        public bool HasPendingJob => _anything;

        /// <inheritdoc/>
        public void Write(ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                byte b = data[i];
                _bytes++;
                _anything = true;

                // A byte of a printer command, bit-image columns included, is the printer's and
                // not text.
                if (_dotPrinter.TakeByte(b))
                {
                    continue;
                }

                if (b == 0x0A)
                {
                    // LF straight after CR is the same line end, not a blank line.
                    if (!_lastWasCr) EndLine();
                    _lastWasCr = false;
                    continue;
                }

                _lastWasCr = false;
                if (b == 0x0D)
                {
                    EndLine();
                    _lastWasCr = true;
                    continue;
                }

                if (b == 0x0C)
                {
                    BreakPage();
                    continue;
                }

                if (_lineLength == _line.Length)
                {
                    Array.Resize(ref _line, _line.Length * 2);
                }

                _line[_lineLength++] = b;
            }
        }

        /// <inheritdoc/>
        public void FormFeed()
        {
            _anything = true;
            _lastWasCr = false;
            BreakPage();
        }

        /// <inheritdoc/>
        public void EndJob() => Finish();

        /// <inheritdoc/>
        public void PrintCommandFinished() => Finish();

        /// <summary>
        /// Builds the job from what has arrived and hands it on; nothing happens when nothing came.
        /// </summary>
        private void Finish()
        {
            if (!_anything)
            {
                return;
            }

            if (_lineLength != 0)
            {
                EndLine();
            }

            // A Form Feed at the very end (DECPFF after a screen print) leaves an empty page that is
            // not a sheet the host filled; it is left out. An empty page between two pages is kept:
            // the host ejected a blank sheet.
            if (_page.Count != 0 || _pages.Count == 0 || _dotPrinter.HasPicture)
            {
                ClosePage();
            }

            var job = new PrintJob(_pages, _bytes, PrintJob.KindJob, _pictures);
            _pages = new List<List<string>>();
            _pictures = new List<DotPicture?>();
            _page = new List<string>();
            _lineLength = 0;
            _lastWasCr = false;
            _bytes = 0;
            _anything = false;
            _printed(job);
        }

        /// <summary>
        /// Ends the page being written and starts the next.
        /// </summary>
        private void BreakPage()
        {
            if (_lineLength != 0)
            {
                EndLine();
            }

            ClosePage();
            _page = new List<string>();
        }

        // Adds the page being written to the job, with the printer's sheet when it struck dots. The
        // empty lines of such a page are the LFs between the picture's bands, not blank text lines.
        private void ClosePage()
        {
            DotPicture? picture = _dotPrinter.TakeSheet();
            if (picture != null)
            {
                for (int i = _page.Count - 1; i >= 0; i--)
                {
                    if (_page[i].Length == 0) _page.RemoveAt(i);
                }
            }

            _pages.Add(_page);
            _pictures.Add(picture);
        }

        /// <summary>
        /// Turns the bytes of the line being written into its printed text and adds it to the page.
        /// </summary>
        private void EndLine()
        {
            string raw = Encoding.UTF8.GetString(_line, 0, _lineLength);
            _lineLength = 0;

            var text = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '\x1b')
                {
                    // ESC [ parameters final: skip to the final byte (0x40 to 0x7E).
                    if (i + 1 < raw.Length && raw[i + 1] == '[')
                    {
                        i += 2;
                        while (i < raw.Length && (raw[i] < '\x40' || raw[i] > '\x7e'))
                        {
                            i++;
                        }

                        continue;
                    }

                    i++;   // ESC and the one byte that follows it
                    continue;
                }

                if (c == '\t')
                {
                    text.Append(' ');
                    while (text.Length % 8 != 0)
                    {
                        text.Append(' ');
                    }

                    continue;
                }

                if (c < ' ' || c == '\x7f')
                {
                    continue;
                }

                text.Append(c);
            }

            int end = text.Length;
            while (end > 0 && text[end - 1] == ' ')
            {
                end--;
            }

            text.Length = end;
            _page.Add(text.ToString());
        }
    }
}
