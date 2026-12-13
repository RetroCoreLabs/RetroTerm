//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// A terminal that is a printer (the 3287 and the Hercules line printer): its jobs go to an
    /// output, and a job ends after a quiet time.
    /// </summary>
    public interface IPrinterTerminal
    {
        /// <summary>
        /// Raised when a job has been written, or its write failed. For the job log (View, Printers
        /// and Jobs, Ronny 13 December 2026). On the session thread.
        /// </summary>
        event Action<PrinterJobRecord>? JobFinished;

        /// <summary>
        /// Sets where the jobs go and when a job ends. Call on the session thread.
        /// </summary>
        /// <param name="output">
        /// Where each job goes.
        /// </param>
        /// <param name="quietSeconds">
        /// Seconds without data that end a job; null for the terminal's default, 0 for never.
        /// </param>
        void Configure(IPrintJobOutput output, int? quietSeconds);

        /// <summary>
        /// Tries the waiting jobs of a printer that was not ready again. Call on the session thread.
        /// </summary>
        /// <param name="utcNow">
        /// The time now.
        /// </param>
        /// <returns>
        /// True when the printer became ready.
        /// </returns>
        bool RetryWhenNotReady(DateTime utcNow);

        /// <summary>
        /// Ends the open job when no data has come for the quiet time. Call on the session thread.
        /// </summary>
        /// <param name="utcNow">
        /// The time now.
        /// </param>
        /// <returns>
        /// True when a job was ended.
        /// </returns>
        bool CheckQuietTime(DateTime utcNow);
    }

    /// <summary>
    /// Makes the outputs a connection's printer settings ask for. The desktop's makes PDFs and
    /// talks to the system printer (PrinterJobOutputFactory in RetroTerm.Desktop); Core has no PDF
    /// writer, so <see cref="TextOnlyPrintOutputs"/> refuses those by name.
    /// </summary>
    public interface IPrintOutputFactory
    {
        /// <summary>
        /// The output for a printer connection's jobs (a 3287 or a line printer).
        /// </summary>
        /// <param name="parameters">
        /// The connection.
        /// </param>
        /// <returns>
        /// The output.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The connection asks for an output this factory cannot make.
        /// </exception>
        IPrintJobOutput ForJobs(ConnectionFactory.ConnectionParameters parameters);

        /// <summary>
        /// The output for a printed screen.
        /// </summary>
        /// <param name="output">
        /// pdf, printer or text.
        /// </param>
        /// <param name="parameters">
        /// The connection, or null for the defaults.
        /// </param>
        /// <param name="byPerson">
        /// True when a person asked for it; false for a script or MCP run.
        /// </param>
        /// <returns>
        /// The output, or null when there is none for that word here.
        /// </returns>
        IPrintJobOutput? ForScreen(string output, ConnectionFactory.ConnectionParameters? parameters, bool byPerson);
    }

    /// <summary>
    /// The outputs Core can make by itself: text files. A connection set to PDF or the system
    /// printer is refused by name, never quietly written as text.
    /// </summary>
    public sealed class TextOnlyPrintOutputs : IPrintOutputFactory
    {
        /// <summary>
        /// The one instance.
        /// </summary>
        public static readonly TextOnlyPrintOutputs Instance = new TextOnlyPrintOutputs();

        /// <inheritdoc/>
        public IPrintJobOutput ForJobs(ConnectionFactory.ConnectionParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            string output = ConnectionFactory.PrinterOutputs.Normalise(parameters.PrinterOutput);
            if (output != ConnectionFactory.PrinterOutputs.Text)
            {
                throw new InvalidOperationException("printer output " + output + " needs the RetroTerm window, which writes PDFs; this session host writes text only");
            }

            return new TextPrintJobOutput(ConnectionPrintSettings.FolderOf(parameters), ConnectionPrintSettings.SourceFor(parameters));
        }

        /// <inheritdoc/>
        public IPrintJobOutput? ForScreen(string output, ConnectionFactory.ConnectionParameters? parameters, bool byPerson)
        {
            return string.Equals(output, "text", StringComparison.OrdinalIgnoreCase)
                ? new TextPrintJobOutput(ConnectionPrintSettings.FolderOf(parameters), ConnectionPrintSettings.SourceFor(parameters))
                : null;
        }
    }

    /// <summary>
    /// THE one place a connection's print settings reach a session, for every host that opens one
    /// (the desktop tab, the headless session host): where a printed screen goes, and for a printer
    /// terminal where its jobs go and when a job ends (Ronny, 1 December 2026).
    /// </summary>
    /// <remarks>
    /// Until 1 December 2026 only the desktop tab (TabSession) did this, so a 3287 opened by
    /// terminal_open on the headless session host kept the default output and ignored the
    /// connection's folder, output and quiet time.
    /// </remarks>
    public static class ConnectionPrintSettings
    {
        /// <summary>
        /// The connection's printer folder, or null for the default.
        /// </summary>
        /// <param name="parameters">
        /// The connection, or null.
        /// </param>
        /// <returns>
        /// The folder, or null.
        /// </returns>
        public static string? FolderOf(ConnectionFactory.ConnectionParameters? parameters)
            => string.IsNullOrWhiteSpace(parameters?.PrinterFolder) ? null : parameters!.PrinterFolder;

        /// <summary>
        /// The source word for a connection's print file names: its stored name, else its host,
        /// else its serial port (PrintJobFiles.SafeSource makes it safe).
        /// </summary>
        /// <param name="parameters">
        /// The connection, or null.
        /// </param>
        /// <returns>
        /// The word, or null when there is none.
        /// </returns>
        public static string? SourceFor(ConnectionFactory.ConnectionParameters? parameters)
        {
            if (parameters == null) return null;
            if (!string.IsNullOrWhiteSpace(parameters.ConnectionName)) return parameters.ConnectionName;
            if (!string.IsNullOrWhiteSpace(parameters.Host)) return parameters.Host;
            return string.IsNullOrWhiteSpace(parameters.PortName) ? null : parameters.PortName;
        }

        /// <summary>
        /// Applies a connection's print settings to a session.
        /// </summary>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <param name="parameters">
        /// The connection; null for the defaults (screen prints to the default folder, a printer
        /// terminal left as it is).
        /// </param>
        /// <param name="outputs">
        /// What makes the outputs.
        /// </param>
        /// <returns>
        /// For a printer terminal, the timer that checks the quiet time once a second; the caller
        /// owns it and disposes it when the session ends. Null for any other terminal.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// A printer connection asks for an output <paramref name="outputs"/> cannot make.
        /// </exception>
        public static IDisposable? Apply(TerminalSession session, ConnectionFactory.ConnectionParameters? parameters, IPrintOutputFactory outputs)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (outputs == null) throw new ArgumentNullException(nameof(outputs));

            // Every terminal: where a printed screen goes (PRINTSCREEN, the View menu, a 3270
            // host's Start Print), into the connection's printer folder, named after the
            // connection, with its after-print setting.
            session.PrintOutputs = (word, byPerson) => outputs.ForScreen(word, parameters, byPerson);

            if (parameters == null || session.Emulator is not IPrinterTerminal printer)
            {
                return null;
            }

            // A printer: where its jobs go and when a job ends, from the connection's Printer
            // tab, applied on the session thread (SessionPump.cs, the thread rule).
            IPrintJobOutput output = outputs.ForJobs(parameters);
            int? quietSeconds = parameters.PrinterQuietSeconds;
            _ = session.RunOnSessionThreadAsync(() => printer.Configure(output, quietSeconds));

            // The job log (Ronny, 13 December 2026): every finished job is one line in
            // print-jobs.log in the folder the jobs go to. A log that cannot be written is said in
            // the application log, and the job itself is not affected.
            string logFolder = PrinterJobLog.FolderFor(parameters.PrinterFolder);
            string printerName = SourceFor(parameters) ?? "printer";
            Action<PrinterJobRecord> logJob = job =>
            {
                try
                {
                    PrinterJobLog.Append(logFolder, printerName, job);
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
                {
                    RetroTerm.Core.Logging.ApplicationLogger.Log("Job log " + logFolder + ": not written: " + ex.Message);
                }
            };
            printer.JobFinished += logJob;

            // Ticks once a second, so a job ends after the quiet time. A thread-pool timer: it only
            // posts the check to the session thread, which does the work.
            var timer = new Timer(
                _ => _ = session.RunOnSessionThreadAsync(() =>
                {
                    // A not-ready printer tries its waiting jobs again first, so a job the quiet
                    // time ends now goes behind them.
                    printer.RetryWhenNotReady(DateTime.UtcNow);
                    printer.CheckQuietTime(DateTime.UtcNow);
                }),
                null,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1));
            return new PrinterHooks(timer, () => printer.JobFinished -= logJob);
        }

        // The quiet-time timer and the job log hook of one printer session, ended together.
        private sealed class PrinterHooks : IDisposable
        {
            private readonly Timer _timer;
            private Action? _unhook;

            public PrinterHooks(Timer timer, Action unhook)
            {
                _timer = timer;
                _unhook = unhook;
            }

            public void Dispose()
            {
                _timer.Dispose();
                _unhook?.Invoke();
                _unhook = null;
            }
        }
    }
}
