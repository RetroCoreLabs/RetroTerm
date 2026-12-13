//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// The finished jobs of one printer tab and where they go: the list the status screen shows,
    /// the writing of each job to its output, and the "not ready" state when a job cannot be
    /// written. One copy for every printer RetroTerm has (the 3287 and the 1403/3211 line
    /// printer), so the two cannot come to treat a failed write differently.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Not ready.</b> A job that cannot be written (the folder is not writable, the disk is
    /// full, the print command fails) is kept, not lost, and written again every
    /// <see cref="NotReadyRetrySeconds"/> seconds; jobs that end meanwhile wait behind it in order.
    /// When every waiting job is written the queue is ready again and raises
    /// <see cref="ReadyAgain"/>. Taken out of Ibm3287PrinterEmulator on 29 November 2026 without a
    /// change in behaviour; the 3287's reasons (GA23-0061-2 p. 2-50) are in that class.
    /// </para>
    /// </remarks>
    public sealed class PrintJobQueue
    {
        /// <summary>
        /// How often a printer that is not ready tries its waiting job again: 10 seconds. Our
        /// choice, not from any manual: often enough that a fixed folder is noticed soon, seldom
        /// enough that a failing print command is not started every second.
        /// </summary>
        public const int NotReadyRetrySeconds = 10;

        private readonly Func<DateTime> _utcNow;
        private readonly List<PrintedJob> _jobs = new List<PrintedJob>();

        // The jobs that could not be written yet, oldest first, each with its index in _jobs
        // (where it is listed as FAILED until it is written). Empty means ready.
        private readonly List<HeldJob> _held = new List<HeldJob>();
        private DateTime _nextRetryUtc;
        private string? _notReadyReason;
        private int _jobNumber;

        /// <summary>
        /// Creates an empty queue writing text files to the default folder.
        /// </summary>
        /// <param name="utcNow">
        /// Answers the current time in UTC; a test passes its own clock.
        /// </param>
        public PrintJobQueue(Func<DateTime> utcNow)
        {
            ArgumentNullException.ThrowIfNull(utcNow);
            _utcNow = utcNow;
        }

        /// <summary>
        /// Raised with a message when a job could not be written (the printer is then not ready).
        /// </summary>
        public event PrinterMessage? WriteFailed;

        /// <summary>
        /// Raised when the last waiting job has been written after the queue was not ready.
        /// </summary>
        public event Action? ReadyAgain;

        /// <summary>
        /// Raised when a job has been written, or its write failed, with the job as listed then. For
        /// the job log (View, Printers and Jobs, Ronny 13 December 2026). On the session thread.
        /// </summary>
        public event Action<PrintedJob>? JobFinished;

        /// <summary>
        /// Gets or sets where each finished job is written.
        /// </summary>
        public IPrintJobOutput Output { get; set; } = new TextPrintJobOutput(null);

        /// <summary>
        /// Gets the jobs of this session, oldest first.
        /// </summary>
        public IReadOnlyList<PrintedJob> Jobs => _jobs;

        /// <summary>
        /// Gets how many jobs wait to be written.
        /// </summary>
        public int HeldCount => _held.Count;

        /// <summary>
        /// Gets a value indicating whether the printer is ready: no job is waiting to be written.
        /// </summary>
        public bool IsReady => _held.Count == 0;

        /// <summary>
        /// Gets why the printer is not ready (the last write failure), or null when it is ready.
        /// </summary>
        public string? NotReadyReason => _notReadyReason;

        /// <summary>
        /// Lists a finished job and writes it, or keeps it waiting behind earlier jobs that could
        /// not be written yet.
        /// </summary>
        /// <param name="job">
        /// The job.
        /// </param>
        /// <param name="endedBy">
        /// What ended it, in words, for the list.
        /// </param>
        public void Add(PrintJob job, string endedBy)
        {
            ArgumentNullException.ThrowIfNull(job);
            ArgumentNullException.ThrowIfNull(endedBy);
            _jobNumber++;
            DateTime local = _utcNow().ToLocalTime();
            _jobs.Add(new PrintedJob(_jobNumber, local, job.PageCount, "waiting", false, endedBy));
            _held.Add(new HeldJob(job, _jobs.Count - 1));

            // A job that ends while others wait goes behind them, so the files keep their order.
            if (_held.Count == 1)
            {
                WriteHeldJobs();
            }
            else
            {
                _jobs[_jobs.Count - 1] = _jobs[_jobs.Count - 1] with { Result = "waiting: the printer is not ready", Failed = true };
            }
        }

        /// <summary>
        /// A printer that is not ready tries its waiting jobs again, at most every
        /// <see cref="NotReadyRetrySeconds"/> seconds.
        /// </summary>
        /// <param name="utcNow">
        /// The time now, UTC.
        /// </param>
        /// <returns>
        /// True when the printer became ready.
        /// </returns>
        public bool RetryWhenNotReady(DateTime utcNow)
        {
            if (_held.Count == 0 || utcNow < _nextRetryUtc)
            {
                return false;
            }

            return WriteHeldJobs();
        }

        // Writes the waiting jobs in order and stops at the first that fails; that failure makes
        // (or keeps) the printer not ready. True when the printer is ready afterwards.
        private bool WriteHeldJobs()
        {
            bool wasNotReady = _notReadyReason != null;
            while (_held.Count > 0)
            {
                HeldJob held = _held[0];
                PrintedJob listed = _jobs[held.ListIndex];
                try
                {
                    string result = Output.Write(held.Job, listed.Number, listed.LocalTime);
                    _jobs[held.ListIndex] = listed with { Result = result, Failed = false };
                    _held.RemoveAt(0);
                    JobFinished?.Invoke(_jobs[held.ListIndex]);
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException
                    || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is ArgumentException)
                {
                    // Not swallowed: the job is listed as failed with the reason, the reason goes
                    // to WriteFailed (the screen's "last problem" and the log), and the printer is
                    // not ready until the job is written.
                    _jobs[held.ListIndex] = listed with { Result = ex.Message, Failed = true };
                    JobFinished?.Invoke(_jobs[held.ListIndex]);
                    _notReadyReason = "job " + listed.Number.ToString(CultureInfo.InvariantCulture) + " was not written: " + ex.Message;
                    _nextRetryUtc = _utcNow() + TimeSpan.FromSeconds(NotReadyRetrySeconds);
                    WriteFailed?.Invoke(_notReadyReason + " (printer not ready; tried again every "
                        + NotReadyRetrySeconds.ToString(CultureInfo.InvariantCulture) + " s)");
                    return false;
                }
            }

            _notReadyReason = null;
            if (wasNotReady)
            {
                ReadyAgain?.Invoke();
            }

            return true;
        }

        /// <summary>
        /// One job line of a printer status screen: number, time, pages, and where it went.
        /// </summary>
        /// <param name="job">
        /// The job.
        /// </param>
        /// <param name="width">
        /// The screen width; a long path keeps its end.
        /// </param>
        /// <returns>
        /// The line.
        /// </returns>
        public static string ListLine(PrintedJob job, int width)
        {
            ArgumentNullException.ThrowIfNull(job);
            string head = job.Number.ToString(CultureInfo.InvariantCulture).PadLeft(4) + "  "
                + job.LocalTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  "
                + job.Pages.ToString(CultureInfo.InvariantCulture).PadLeft(3) + (job.Pages == 1 ? " page   " : " pages  ")
                + (job.Failed ? "FAILED: " : string.Empty);
            return head + KeepEnd(job.Result, width - head.Length);
        }

        /// <summary>
        /// A long text (a path) cut to a width, keeping its end (the file name) with "..." in front.
        /// </summary>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <param name="width">
        /// The room there is.
        /// </param>
        /// <returns>
        /// The text, or its end.
        /// </returns>
        public static string KeepEnd(string text, int width)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (width <= 3 || text.Length <= width)
            {
                return text;
            }

            return "..." + text.Substring(text.Length - (width - 3));
        }

        // A job not written yet, and where it is listed in _jobs.
        private readonly record struct HeldJob(PrintJob Job, int ListIndex);
    }
}
