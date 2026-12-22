//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// Where a session's print goes, for one output word.
    /// </summary>
    /// <param name="output">
    /// pdf, printer or text (<see cref="ScreenPrinter.Outputs"/>).
    /// </param>
    /// <param name="byPerson">
    /// True when a person asked for it here and now (the View menu, a host's print on a tab they
    /// are looking at); false for a script or MCP run, which must never open a window.
    /// </param>
    /// <returns>
    /// The output, or null when this session has none for that word.
    /// </returns>
    public delegate IPrintJobOutput? PrintOutputChooser(string output, bool byPerson);

    /// <summary>
    /// THE print path for a screen, shared by every terminal type (Ronny, 30 November 2026): the
    /// screen's lines as the terminal prints them (<see cref="Terminal.Emulators.TerminalEmulatorBase.PrintableScreenLines"/>),
    /// a heading with the tab's name, the host and the date and time (<see cref="ScreenPrint"/>),
    /// and the session's own outputs (<see cref="TerminalSession.PrintOutputs"/>, set by the
    /// window from the connection's printer settings).
    /// </summary>
    /// <remarks>
    /// PRINTSCREEN, the View menu items and a 3270 host's Start Print all come here. Nothing in it
    /// is about one terminal type.
    /// </remarks>
    public static class ScreenPrinter
    {
        /// <summary>
        /// The output a host's print goes to: a PDF, so a host never reaches a real printer unless
        /// the user's print setting says so (Ronny confirmed, 30 November 2026).
        /// </summary>
        public const string HostPrintOutput = "pdf";

        /// <summary>
        /// The output words, declared once: PRINTSCREEN's parameter lists them, so the script
        /// parser and MCP refuse any other word by name.
        /// </summary>
        public static readonly IReadOnlyList<string> Outputs = new[] { "pdf", "printer", "text" };

        // Every screen printed in this program, for the number IPrintJobOutput.Write is given.
        private static int s_printed;

        /// <summary>
        /// The heading text for a session's printed screen: the tab's title, and the connection
        /// when it says something the title does not.
        /// </summary>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <returns>
        /// The heading, without the date and time.
        /// </returns>
        public static string HeadingFor(TerminalSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            string title = session.Title ?? string.Empty;
            string? host = session.Connection?.Description;
            if (string.IsNullOrWhiteSpace(host) || title.Contains(host, StringComparison.OrdinalIgnoreCase))
            {
                return title;
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                return host;
            }

            return title + " - " + host;
        }

        /// <summary>
        /// The output word as listed in <see cref="Outputs"/>, or null for any other word.
        /// </summary>
        /// <param name="output">
        /// The word; case does not matter.
        /// </param>
        /// <returns>
        /// The listed word, or null.
        /// </returns>
        public static string? Normalise(string? output)
        {
            for (int i = 0; i < Outputs.Count; i++)
            {
                if (string.Equals(Outputs[i], output, StringComparison.OrdinalIgnoreCase))
                {
                    return Outputs[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Prints a session's screen as one page. Call it on the session thread
        /// (TerminalSession.RunOnSessionThreadAsync, or from the emulator while it handles data),
        /// so the lines are the ones the host last wrote.
        /// </summary>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <param name="output">
        /// pdf, printer or text.
        /// </param>
        /// <param name="byPerson">
        /// True when a person asked for it; false for a script or MCP run.
        /// </param>
        /// <param name="localTime">
        /// The time in the heading and the file name.
        /// </param>
        /// <returns>
        /// What the output wrote, normally the full path of the file.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The word is not an output, or there is no output for it here (pdf and printer need the
        /// window).
        /// </exception>
        public static string Print(TerminalSession session, string output, bool byPerson, DateTime localTime)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            string word = Normalise(output) ?? throw new InvalidOperationException("output '" + output + "' is not valid — use pdf, printer or text");
            IPrintJobOutput? target = session.PrintOutputs?.Invoke(word, byPerson);
            if (target == null)
            {
                if (word != "text")
                {
                    throw new InvalidOperationException("printing to " + word + " needs the RetroTerm window; this session can print the screen only to text");
                }

                target = new TextPrintJobOutput(null, session.Title);
            }

            // The graphics picture goes with the lines (BUGS.md B78: until 22 December 2026 a TDV
            // 2200 chart printed as a page with only the heading on it).
            PrintJob job = ScreenPrint.BuildJob(HeadingFor(session), localTime, session.Emulator.PrintableScreenLines(), session.Emulator.PrintableScreenPicture());
            return target.Write(job, Interlocked.Increment(ref s_printed), localTime);
        }

        /// <summary>
        /// Writes a job a VT or TDV host printed through the terminal's printer port
        /// (<see cref="HostPrintCollector"/>: media copy, printer controller or relay mode,
        /// autoprint) to the session's PDF output, as a print a person sees happen on their tab:
        /// the same file name, print setting and Printed Files list as every other print.
        /// </summary>
        /// <remarks>
        /// No heading is added: the host decided every line of the job, as a real printer on the
        /// terminal's port would have printed it.
        /// </remarks>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <param name="job">
        /// The job.
        /// </param>
        /// <param name="localTime">
        /// The time in the file name.
        /// </param>
        /// <returns>
        /// What the output wrote, normally the full path of the file.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The session has no PDF output (it is not in the RetroTerm window).
        /// </exception>
        public static string PrintHostJob(TerminalSession session, PrintJob job, DateTime localTime)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (job == null) throw new ArgumentNullException(nameof(job));
            IPrintJobOutput target = session.PrintOutputs?.Invoke(HostPrintOutput, true)
                ?? throw new InvalidOperationException("the host printed through the terminal's printer port; printing to " + HostPrintOutput + " needs the RetroTerm window, so nothing was printed");
            return target.Write(job, Interlocked.Increment(ref s_printed), localTime);
        }
    }
}
