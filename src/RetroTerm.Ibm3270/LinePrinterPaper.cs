//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// The paper of a Hercules 1403, 3211 or 3203 line printer whose output is a TCP socket
    /// ("sockdev"): it turns the bytes Hercules sends into pages of lines.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>What Hercules sends, read from its source</b> (SDL Hyperion printer.c, commit e4b3c8b8 of
    /// 14 November 2026). Hercules does the carriage control itself and sends plain text:
    /// </para>
    /// <para>
    /// A print line is the line's characters, already turned from EBCDIC into the host code page,
    /// with trailing blanks removed (WriteLine). The carriage moves after it: space 1, 2 or 3 lines
    /// sends that many X'0A' (SpaceLines, "\n\n\n"); space 0 lines - write without spacing, the
    /// next line prints over this one - sends one X'0D' (SpaceLines, "\r"). A skip to a channel
    /// that is at or above the current line sends one X'0C' and then X'0A' down to the channel's
    /// line; a skip further down the same page sends only X'0A' (SkipToChannel). So a new sheet is
    /// exactly an X'0C'.
    /// </para>
    /// <para>
    /// The "crlf" option (an X'0D' after every line) is refused together with sockdev
    /// ("option sockdev/crlf is incompatible", printer_init_handler), so a socket printer never
    /// sends it. Hercules reads and throws away anything the client sends (spthread).
    /// </para>
    /// <para>
    /// <b>The characters.</b> Hercules translates with its CODEPAGE setting; with none set, and
    /// none is set in TK5's tk5.cnf, it uses its "default" table (codepage.c, set_codepage: no
    /// HERCULES_CP symbol means "default"), whose ASCII half is the IBM PC code page 437 (for
    /// example EBCDIC X'42' a-circumflex becomes X'83', the 437 a-circumflex). This class reads
    /// the bytes as code page 437. A Hercules set to another CODEPAGE (819/xxx, 1252/xxx) differs
    /// only above X'7F'; see docs\spec\IBM3270\LINE-PRINTER.md.
    /// </para>
    /// <para>
    /// <b>Overprinting.</b> Paper shows both passes of an overprinted line; a text line can hold
    /// one character per column. A later pass fills the columns the line had blank and leaves the
    /// columns that already have ink alone, so bold (the same text twice) stays the text and an
    /// underline pass fills only the gaps. The number of overprinted lines is counted
    /// (<see cref="OverprintedLines"/>) so the status screen can say it happened.
    /// </para>
    /// </remarks>
    public sealed class LinePrinterPaper
    {
        // Code page 437, X'80' to X'FF', from Windows' own code page 437 table
        // (System.Text.Encoding.GetEncoding(437), read 29 November 2026). X'00' to X'7F' is ASCII.
        private const string Cp437High =
            "ÇüéâäàåçêëèïîìÄÅ"
            + "ÉæÆôöòûùÿÖÜ¢£¥₧ƒ"
            + "áíóúñÑªº¿⌐¬½¼¡«»"
            + "░▒▓│┤╡╢╖╕╣║╗╝╜╛┐"
            + "└┴┬├─┼╞╟╚╔╩╦╠═╬╧"
            + "╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀"
            + "αßΓπΣσµτΦΘΩδ∞φε∩"
            + "≡±≥≤⌠⌡÷≈°∙·√ⁿ²■ ";

        private const byte LineFeed = 0x0A;
        private const byte CarriageReturn = 0x0D;
        private const byte FormFeed = 0x0C;

        private List<List<string>> _pages = new List<List<string>>();
        private List<string> _page = new List<string>();

        // The line the print head is on, not finished yet (no X'0A' or X'0C' after it).
        private readonly StringBuilder _line = new StringBuilder();

        // The column the next character lands in: after an X'0D' it is 0 again, over the same line.
        private int _column;

        // True once a character has landed on a column the line already had: a real overprint.
        // An X'0D' alone is not one. Measured on the TK5 container, 29 November 2026: IEBGENER's
        // last line "PROCESSING ENDED AT EOD" is followed by X'0D' and then X'0C', a write without
        // spacing and a skip, with nothing printed over the line.
        private bool _lineOverprinted;
        private long _bytes;
        private bool _hasOutput;

        /// <summary>
        /// Gets a value indicating whether the job in progress has anything on it (a character or a
        /// line or page movement).
        /// </summary>
        public bool HasOutput => _hasOutput;

        /// <summary>
        /// Gets how many bytes the job in progress has received.
        /// </summary>
        public long PendingBytes => _bytes;

        /// <summary>
        /// Gets how many lines of the job in progress were printed over (write without spacing).
        /// </summary>
        public int OverprintedLines { get; private set; }

        /// <summary>
        /// Gets how many control bytes other than X'0A', X'0C' and X'0D' were received in this
        /// session and printed as blanks. Hercules sends a byte below X'20' only when the guest
        /// itself put an EBCDIC control character into a print line.
        /// </summary>
        public long OtherControlBytes { get; private set; }

        /// <summary>
        /// Takes bytes as they arrive from the socket; they may be split anywhere.
        /// </summary>
        /// <param name="data">
        /// The bytes.
        /// </param>
        public void Write(ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                byte b = data[i];
                _bytes++;
                _hasOutput = true;
                switch (b)
                {
                    case LineFeed:
                        EndLine();
                        break;

                    case CarriageReturn:
                        // Write without spacing: the head goes back to column 0 of the same line.
                        _column = 0;
                        break;

                    case FormFeed:
                        NewSheet();
                        break;

                    default:
                        Put(Character(b));
                        break;
                }
            }
        }

        /// <summary>
        /// Hands over the job printed so far and starts a new one on a fresh sheet.
        /// </summary>
        /// <returns>
        /// The job, or null when nothing arrived since the last one.
        /// </returns>
        public PrintJob? TakeJob()
        {
            if (!_hasOutput)
            {
                return null;
            }

            // A line the head is still on is on the paper.
            if (_line.Length > 0)
            {
                EndLine();
            }

            if (_page.Count > 0 || _pages.Count == 0)
            {
                _pages.Add(_page);
            }

            var job = new PrintJob(_pages, _bytes);
            _pages = new List<List<string>>();
            _page = new List<string>();
            _hasOutput = false;
            _bytes = 0;
            OverprintedLines = 0;
            return job;
        }

        private void Put(char c)
        {
            if (_column < _line.Length)
            {
                // Over a line already printed: ink goes where the line was blank (see remarks).
                _lineOverprinted = true;
                if (_line[_column] == ' ')
                {
                    _line[_column] = c;
                }
            }
            else
            {
                _line.Append(c);
            }

            _column++;
        }

        private void EndLine()
        {
            if (_lineOverprinted)
            {
                OverprintedLines++;
            }

            _lineOverprinted = false;

            _page.Add(_line.ToString().TrimEnd(' '));
            _line.Clear();
            _column = 0;
        }

        private void NewSheet()
        {
            if (_line.Length > 0)
            {
                EndLine();
            }

            // The first X'0C' of a job is the skip to the top of a sheet that the job starts with
            // (JES2 and most programs skip to channel 1 before their first line); a job is put on
            // a fresh sheet anyway, so it starts no empty page. Any later X'0C' ends a sheet, even
            // an empty one: a real printer feeds a blank sheet for two skips in a row.
            if (_pages.Count == 0 && _page.Count == 0)
            {
                _column = 0;
                return;
            }

            _pages.Add(_page);
            _page = new List<string>();
            _column = 0;
        }

        private char Character(byte b)
        {
            if (b >= 0x80)
            {
                return Cp437High[b - 0x80];
            }

            if (b < 0x20 || b == 0x7F)
            {
                // Only the three bytes above move the paper (printer.c); any other control byte
                // came from inside the guest's print line and prints as nothing, a blank column.
                OtherControlBytes++;
                return ' ';
            }

            return (char)b;
        }
    }
}
