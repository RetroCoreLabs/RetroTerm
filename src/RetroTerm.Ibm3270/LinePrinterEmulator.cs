//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Core.Terminal.Profiles;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// A Hercules line printer (1403, 3211 or 3203) whose output is a TCP socket: the tab of a
    /// line printer connection. Like the 3287 printer tab it shows the printer's own state and the
    /// jobs printed, and each job becomes one file (text, PDF, or a PDF sent to the system printer).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The bytes become pages in <see cref="LinePrinterPaper"/>, whose remarks give what Hercules
    /// sends and where in its source that was read.
    /// </para>
    /// <para>
    /// <b>What ends a job.</b> Nothing in the stream marks one: Hercules sends the lines and the
    /// paper movements and nothing else, and a JES2 separator page is ordinary printed text. So a
    /// job ends after a quiet time with no data (5 seconds unless the connection says otherwise,
    /// the same setting and default as the 3287) and when the connection closes. A second job that
    /// follows the first within the quiet time goes into the same file.
    /// </para>
    /// <para>
    /// The printer sends nothing to Hercules: a line printer has no keyboard. Hercules reads and
    /// throws away anything a client sends (printer.c spthread), and the connection does not send
    /// it in the first place (Core.Protocols.Net.LinePrinterConnection).
    /// </para>
    /// </remarks>
    public sealed class LinePrinterEmulator : TerminalEmulatorBase, IConnectionStatusAware, IPrinterTerminal
    {
        /// <summary>
        /// The terminal name of a line printer connection. Not sent anywhere: a socket printer has
        /// no telnet and no terminal type; it names the tab's terminal in a stored connection.
        /// </summary>
        public const string TerminalType = ConnectionFactory.LinePrinterTerminal;

        /// <summary>
        /// The quiet time when the connection does not set one: 5 seconds, the 3287's.
        /// </summary>
        public const int DefaultQuietSeconds = Ibm3287PrinterEmulator.DefaultQuietSeconds;

        private const int ScreenColumns = 80;
        private const int ScreenRows = 24;

        // The rows above the job list: title, blank, connection, state, output, job end, blank,
        // problem, blank, "Jobs printed" heading.
        private const int JobListRow = 10;

        private static readonly TerminalColor Ink = TerminalColor.FromRgb(0xE0, 0xE0, 0xE0);
        private static readonly TerminalColor Paper = TerminalColor.FromRgb(0x10, 0x10, 0x10);

        private readonly TerminalProfile _profile;
        private readonly LinePrinterPaper _paper = new LinePrinterPaper();
        private readonly PrintJobQueue _queue;
        private readonly Func<DateTime> _utcNow;

        private int _quietSeconds = DefaultQuietSeconds;
        private ConnectionStatus _connection = ConnectionStatus.Disconnected;
        private DateTime _lastDataUtc;
        private string? _lastProblem;
        private int _overprintedLines;

        /// <summary>
        /// Creates a line printer on the system clock.
        /// </summary>
        public LinePrinterEmulator()
            : this(() => DateTime.UtcNow)
        {
        }

        /// <summary>
        /// Creates a line printer on a given clock, so a test can move time instead of waiting.
        /// </summary>
        /// <param name="utcNow">
        /// Answers the current time in UTC.
        /// </param>
        public LinePrinterEmulator(Func<DateTime> utcNow)
            : base(ScreenColumns, ScreenRows, maxScrollback: 0)
        {
            ArgumentNullException.ThrowIfNull(utcNow);
            _utcNow = utcNow;
            _queue = new PrintJobQueue(utcNow);
            _queue.WriteFailed += OnProblem;
            _queue.JobFinished += j => JobFinished?.Invoke(new PrinterJobRecord(j.Number, j.LocalTime, j.Pages, j.EndedBy, j.Failed, j.Result));
            _queue.ReadyAgain += OnReadyAgain;
            _profile = new TerminalProfile(
                name: TerminalType,
                primaryDeviceAttributes: Array.Empty<byte>(),
                secondaryDeviceAttributes: Array.Empty<byte>(),
                features: TerminalFeatures.None,
                recognisedPrivateModes: Array.Empty<int>(),
                keyboardLayout: "IBM3270",
                transportEncoding: TransportEncoding.EightBit,
                columns: ScreenColumns,
                rows: ScreenRows);
            Cursor.Visible = false;
            Paint();
        }

        /// <summary>
        /// The status screen: 80 by 24.
        /// </summary>
        public override TerminalProfile Profile => _profile;

        /// <summary>
        /// Gets the jobs printed in this session, oldest first.
        /// </summary>
        public IReadOnlyList<PrintedJob> Jobs => _queue.Jobs;

        /// <inheritdoc/>
        public event Action<PrinterJobRecord>? JobFinished;

        /// <summary>
        /// Gets the paper the bytes are printed on, for tests and tools.
        /// </summary>
        public LinePrinterPaper PaperModel => _paper;

        /// <summary>
        /// Gets the quiet time in seconds that ends a job; 0 when the timer is off.
        /// </summary>
        public int QuietSeconds => _quietSeconds;

        /// <summary>
        /// Gets the output the jobs go to.
        /// </summary>
        public IPrintJobOutput Output => _queue.Output;

        /// <summary>
        /// Gets a value indicating whether every finished job has been written.
        /// </summary>
        public bool IsReady => _queue.IsReady;

        /// <summary>
        /// Gets the last thing that went wrong (a file that could not be written), or null.
        /// </summary>
        public string? LastProblem => _lastProblem;

        /// <summary>
        /// Sets where jobs go and the quiet time. Call on the session thread.
        /// </summary>
        /// <param name="output">
        /// Where each finished job is written.
        /// </param>
        /// <param name="quietSeconds">
        /// Seconds without data that end a job; null for <see cref="DefaultQuietSeconds"/>, 0 for never.
        /// </param>
        public void Configure(IPrintJobOutput output, int? quietSeconds)
        {
            ArgumentNullException.ThrowIfNull(output);
            _queue.Output = output;
            _quietSeconds = quietSeconds is int seconds && seconds >= 0 ? seconds : DefaultQuietSeconds;
            Repaint();
        }

        /// <summary>
        /// Prints bytes from the socket, split wherever the network split them.
        /// </summary>
        /// <param name="data">
        /// The bytes.
        /// </param>
        public override void ProcessData(ReadOnlySpan<byte> data)
        {
            _lastDataUtc = _utcNow();
            _paper.Write(data);
            Repaint();
        }

        /// <summary>
        /// Shows the connection state; a closed connection ends the job in progress.
        /// </summary>
        /// <param name="status">
        /// The new state.
        /// </param>
        public void ConnectionStatusChanged(ConnectionStatus status)
        {
            _connection = status;
            if (status == ConnectionStatus.Disconnected || status == ConnectionStatus.Error)
            {
                // A job still arriving when the connection closes was cut short: the host may not
                // have sent all of it. It is marked (PrintJob.MarkIncomplete, Ronny 30 November 2026).
                EndJob("the connection closed, job incomplete", incomplete: true);
            }

            Repaint();
        }

        /// <summary>
        /// Ends the job in progress when no data has come for the quiet time. The app calls this
        /// about once a second on the session thread; a test calls it with the time it wants.
        /// </summary>
        /// <param name="utcNow">
        /// The time now, UTC.
        /// </param>
        /// <returns>
        /// True when a job was ended.
        /// </returns>
        public bool CheckQuietTime(DateTime utcNow)
        {
            if (_quietSeconds <= 0 || !_paper.HasOutput)
            {
                return false;
            }

            if (utcNow - _lastDataUtc < TimeSpan.FromSeconds(_quietSeconds))
            {
                return false;
            }

            EndJob(_quietSeconds.ToString(CultureInfo.InvariantCulture) + " seconds with no data");
            Repaint();
            return true;
        }

        /// <summary>
        /// A printer that is not ready tries its waiting jobs again, at most every
        /// <see cref="PrintJobQueue.NotReadyRetrySeconds"/> seconds.
        /// </summary>
        /// <param name="utcNow">
        /// The time now, UTC.
        /// </param>
        /// <returns>
        /// True when the printer became ready.
        /// </returns>
        public bool RetryWhenNotReady(DateTime utcNow)
        {
            if (_queue.IsReady)
            {
                return false;
            }

            bool ready = _queue.RetryWhenNotReady(utcNow);
            Repaint();
            return ready;
        }

        private void EndJob(string endedBy, bool incomplete = false)
        {
            int overprinted = _paper.OverprintedLines;
            PrintJob? job = _paper.TakeJob();
            if (job == null)
            {
                return;
            }

            if (incomplete)
            {
                job.MarkIncomplete();
            }

            _overprintedLines += overprinted;
            _queue.Add(job, endedBy);
        }

        private void OnProblem(string message)
        {
            _lastProblem = message;
            ApplicationLogger.Log(LogCategory.Network, LogLevel.Error, "LinePrinter", message);
        }

        private void OnReadyAgain()
        {
            _lastProblem = null;
            ApplicationLogger.Log(LogCategory.Network, LogLevel.Info, "LinePrinter", "printer ready again: every waiting job is written");
        }

        private void Repaint()
        {
            BeginBatch();
            try
            {
                Paint();
                OnInvalidated();
            }
            finally
            {
                EndBatch();
            }
        }

        private void Paint()
        {
            for (int row = 0; row < ScreenRows; row++)
            {
                PutLine(row, string.Empty);
            }

            PutLine(0, "Line printer (Hercules 1403 / 3211 / 3203 on a socket)");
            PutLine(2, "Connection: " + ConnectionText(_connection));
            PutLine(3, "State:      " + StateText());
            PutLine(4, "Output:     " + PrintJobQueue.KeepEnd(_queue.Output.Description, ScreenColumns - 12));
            PutLine(5, "Job end:    the connection closing" + (_quietSeconds > 0
                ? ", or " + _quietSeconds.ToString(CultureInfo.InvariantCulture) + " s with no data"
                : " (no quiet time)"));

            string problem = _lastProblem ?? "none";
            if (_lastProblem == null && _overprintedLines > 0)
            {
                problem = "none (" + _overprintedLines.ToString(CultureInfo.InvariantCulture)
                    + " overprinted lines merged into one line each in the files)";
            }

            PutLine(7, "Problem:    " + problem);

            IReadOnlyList<PrintedJob> jobs = _queue.Jobs;
            PutLine(9, "Jobs printed: " + jobs.Count.ToString(CultureInfo.InvariantCulture));

            // The newest jobs that fit, oldest of them at the top.
            int room = ScreenRows - JobListRow;
            int first = jobs.Count > room ? jobs.Count - room : 0;
            for (int i = first; i < jobs.Count; i++)
            {
                PutLine(JobListRow + i - first, PrintJobQueue.ListLine(jobs[i], ScreenColumns));
            }
        }

        private string StateText()
        {
            int held = _queue.HeldCount;
            if (held > 0)
            {
                return "NOT READY, " + held.ToString(CultureInfo.InvariantCulture) + (held == 1 ? " job" : " jobs")
                    + " waiting; tried again every " + PrintJobQueue.NotReadyRetrySeconds.ToString(CultureInfo.InvariantCulture) + " s";
            }

            if (_connection != ConnectionStatus.Connected)
            {
                return "not printing";
            }

            if (_paper.HasOutput)
            {
                return "printing a job (" + _paper.PendingBytes.ToString(CultureInfo.InvariantCulture) + " bytes so far)";
            }

            return "waiting for print data";
        }

        private static string ConnectionText(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connected => "connected",
            ConnectionStatus.Connecting => "connecting",
            ConnectionStatus.Error => "failed",
            _ => "not connected",
        };

        private void PutLine(int row, string text)
        {
            for (int column = 0; column < ScreenColumns; column++)
            {
                char c = column < text.Length ? text[column] : ' ';
                Buffer.SetCell(row, column, new TerminalCell(c, CharacterAttributes.None, Ink, Paper));
            }
        }
    }
}
