//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// One finished print job, as a printer reports it: its number in the session, when it ended,
    /// how many pages, what ended it, and whether it was written (and where) or why not.
    /// </summary>
    public sealed class PrinterJobRecord
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PrinterJobRecord"/> class.
        /// </summary>
        /// <param name="number">
        /// The job's number in its printer session, from 1.
        /// </param>
        /// <param name="localTime">
        /// When it ended, local time.
        /// </param>
        /// <param name="pages">
        /// How many pages.
        /// </param>
        /// <param name="endedBy">
        /// What ended it, in words.
        /// </param>
        /// <param name="failed">
        /// True when it could not be written.
        /// </param>
        /// <param name="result">
        /// Where it went, or why it was not written.
        /// </param>
        public PrinterJobRecord(int number, DateTime localTime, int pages, string endedBy, bool failed, string result)
        {
            Number = number;
            LocalTime = localTime;
            Pages = pages;
            EndedBy = endedBy ?? string.Empty;
            Failed = failed;
            Result = result ?? string.Empty;
        }

        /// <summary>Gets the job's number in its printer session.</summary>
        public int Number { get; }

        /// <summary>Gets when it ended, local time.</summary>
        public DateTime LocalTime { get; }

        /// <summary>Gets how many pages.</summary>
        public int Pages { get; }

        /// <summary>Gets what ended it.</summary>
        public string EndedBy { get; }

        /// <summary>Gets a value indicating whether it could not be written.</summary>
        public bool Failed { get; }

        /// <summary>Gets where it went, or why not.</summary>
        public string Result { get; }
    }

    /// <summary>
    /// One line of a job log: the printer it came from and the job.
    /// </summary>
    public sealed class PrinterJobLogLine
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PrinterJobLogLine"/> class.
        /// </summary>
        /// <param name="printer">
        /// The printer's name.
        /// </param>
        /// <param name="job">
        /// The job.
        /// </param>
        public PrinterJobLogLine(string printer, PrinterJobRecord job)
        {
            Printer = printer ?? string.Empty;
            Job = job ?? throw new ArgumentNullException(nameof(job));
        }

        /// <summary>Gets the printer's name.</summary>
        public string Printer { get; }

        /// <summary>Gets the job.</summary>
        public PrinterJobRecord Job { get; }
    }

    /// <summary>
    /// The job log (Ronny, 13 December 2026): one line per finished print job, appended to
    /// <see cref="FileName"/> in the folder the printer writes its jobs to, so the history is next
    /// to the files and survives a restart.
    /// </summary>
    /// <remarks>
    /// A line is tab-separated: time (yyyy-MM-dd HH:mm:ss, local), printer, job number, pages,
    /// OK or FAILED, what ended the job, and where it went or why not. Tabs and line breaks inside a
    /// field are written as spaces, so one job is always one line.
    /// </remarks>
    public static class PrinterJobLog
    {
        /// <summary>The log's file name in the printer folder.</summary>
        public const string FileName = "print-jobs.log";

        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

        private static readonly object FileLock = new object();

        /// <summary>
        /// The folder a printer's jobs (and its log) go to: its own printer folder, else the
        /// RetroTerm print folder (<see cref="PrintJobFiles.DefaultFolder"/>).
        /// </summary>
        /// <param name="connectionFolder">
        /// The connection's own printer folder, or null.
        /// </param>
        /// <returns>
        /// The folder.
        /// </returns>
        public static string FolderFor(string? connectionFolder)
            => string.IsNullOrWhiteSpace(connectionFolder) ? PrintJobFiles.DefaultFolder : connectionFolder!.Trim();

        /// <summary>
        /// Append one job to the log in a folder. The folder is made when missing. Any thread.
        /// </summary>
        /// <param name="folder">
        /// The printer folder.
        /// </param>
        /// <param name="printer">
        /// The printer's name.
        /// </param>
        /// <param name="job">
        /// The job.
        /// </param>
        public static void Append(string folder, string printer, PrinterJobRecord job)
        {
            if (folder == null) throw new ArgumentNullException(nameof(folder));
            if (job == null) throw new ArgumentNullException(nameof(job));
            var sb = new StringBuilder(160);
            sb.Append(job.LocalTime.ToString(TimeFormat, CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(OneLine(printer)).Append('\t');
            sb.Append(job.Number.ToString(CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(job.Pages.ToString(CultureInfo.InvariantCulture)).Append('\t');
            sb.Append(job.Failed ? "FAILED" : "OK").Append('\t');
            sb.Append(OneLine(job.EndedBy)).Append('\t');
            sb.Append(OneLine(job.Result)).Append('\n');
            Directory.CreateDirectory(folder);
            lock (FileLock)
            {
                File.AppendAllText(Path.Combine(folder, FileName), sb.ToString(), Encoding.UTF8);
            }
        }

        /// <summary>
        /// Read the log of a folder, oldest first. A line that is not a job line is skipped. No log
        /// file means no lines.
        /// </summary>
        /// <param name="folder">
        /// The printer folder.
        /// </param>
        /// <returns>
        /// The lines.
        /// </returns>
        public static List<PrinterJobLogLine> Read(string folder)
        {
            if (folder == null) throw new ArgumentNullException(nameof(folder));
            var lines = new List<PrinterJobLogLine>();
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return lines;
            string[] text;
            lock (FileLock)
            {
                text = File.ReadAllLines(path, Encoding.UTF8);
            }

            for (int i = 0; i < text.Length; i++)
            {
                string[] f = text[i].Split('\t');
                if (f.Length != 7
                    || !DateTime.TryParseExact(f[0], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time)
                    || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                    || !int.TryParse(f[3], NumberStyles.None, CultureInfo.InvariantCulture, out int pages))
                {
                    continue;
                }

                lines.Add(new PrinterJobLogLine(f[1], new PrinterJobRecord(number, time, pages, f[5], f[4] == "FAILED", f[6])));
            }

            return lines;
        }

        private static string OneLine(string? text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text!.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                sb.Append(c == '\t' || c == '\r' || c == '\n' ? ' ' : c);
            }

            return sb.ToString();
        }
    }
}
