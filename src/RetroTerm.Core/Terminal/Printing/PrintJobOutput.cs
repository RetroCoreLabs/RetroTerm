//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// Where a finished print goes: one file per job or printed screen, for every terminal type (Ronny, 23 and 30 November 2026).
    /// </summary>
    public interface IPrintJobOutput
    {
        /// <summary>
        /// Gets a short description for the printer's status screen, such as "text files in C:\Print".
        /// </summary>
        string Description { get; }

        /// <summary>
        /// Writes one job.
        /// </summary>
        /// <param name="job">
        /// The job.
        /// </param>
        /// <param name="number">
        /// The job's number in this session, from 1.
        /// </param>
        /// <param name="localTime">
        /// When the job ended, local time; it goes into the file name.
        /// </param>
        /// <returns>
        /// What happened, for the status screen: normally the full path of the file written.
        /// </returns>
        string Write(PrintJob job, int number, DateTime localTime);
    }

    /// <summary>
    /// The file names of print files: where they came from, when, and what they are, such as
    /// "TK5-2026-11-30-1712-screen.pdf" or "TK5-2026-11-30-1712-job-incomplete.txt" (Ronny, 30
    /// November 2026).
    /// </summary>
    /// <remarks>
    /// Until 30 November 2026 a job was "print-20261123-164001-001.txt", which did not say which
    /// host it came from. The source is the connection's name, or its host when it has none, made
    /// safe for a file name (<see cref="SafeSource"/>); "print" when there is neither.
    /// </remarks>
    public static class PrintJobFiles
    {
        /// <summary>
        /// The source word used when a print has no connection name or host.
        /// </summary>
        public const string NoSource = "print";

        // The print folder chosen in Preferences, Printing (Ronny, 1 December 2026); null or
        // empty for StandardFolder. Volatile: the window thread sets it, session threads read it.
        private static volatile string? s_globalFolder;

        /// <summary>
        /// The print folder RetroTerm uses when nothing else is chosen: Documents\RetroTerm\Printer,
        /// from the system's Documents folder (Environment.SpecialFolder.MyDocuments), so it is
        /// right on Windows, Linux and macOS alike.
        /// </summary>
        /// <remarks>
        /// THE DEFAULT RULE for printed jobs, decided by Ronny on 27 December 2026: they stay in
        /// Documents, outside the data folder (%USERPROFILE%\RetroTerm) that the RetroCore UI rule
        /// (section 17) uses for everything else, because a print job is the user's own document.
        /// It is only the default: Preferences, Printing sets any folder the user wants.
        /// </remarks>
        public static string StandardFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RetroTerm", "Printer");

        /// <summary>
        /// Gets or sets the RetroTerm print folder set in Preferences; null or empty means
        /// <see cref="StandardFolder"/>. The desktop sets it from preferences.txt (print-folder)
        /// at start and whenever Preferences changes it.
        /// </summary>
        public static string? GlobalFolder
        {
            get => s_globalFolder;
            set => s_globalFolder = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>
        /// THE one place that decides the folder used when a connection names none: the RetroTerm
        /// print folder from Preferences (<see cref="GlobalFolder"/>), else
        /// <see cref="StandardFolder"/>. A connection's own printer folder still wins over it.
        /// Until 1 December 2026 this was always Documents\RetroTerm\Printer.
        /// </summary>
        public static string DefaultFolder => s_globalFolder ?? StandardFolder;

        /// <summary>
        /// The words CONNSHOW and the connection dialogs use for the folder a connection gets when
        /// it names none: "the RetroTerm print folder (path)".
        /// </summary>
        public static string DefaultFolderWords => "the RetroTerm print folder (" + DefaultFolder + ")";

        /// <summary>
        /// A source name made safe for a file name: letters, digits, '.' and '_' are kept, every
        /// other run of characters becomes one '-', and leading and trailing '-' are taken off.
        /// "TK5 (local)" becomes "TK5-local"; null, empty or nothing usable becomes
        /// <see cref="NoSource"/>.
        /// </summary>
        /// <param name="source">
        /// The connection name or host.
        /// </param>
        /// <returns>
        /// The safe name.
        /// </returns>
        public static string SafeSource(string? source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return NoSource;
            }

            var safe = new StringBuilder(source.Length);
            bool dash = false;
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                if (((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) || c == '.' || c == '_')
                {
                    if (dash && safe.Length > 0)
                    {
                        safe.Append('-');
                    }

                    dash = false;
                    safe.Append(c);
                }
                else
                {
                    dash = true;
                }
            }

            return safe.Length == 0 ? NoSource : safe.ToString();
        }

        /// <summary>
        /// A new file path for a print, in a folder that exists afterwards:
        /// "source-yyyy-MM-dd-HHmm-kind[-incomplete].ext". A name already taken (two prints in the
        /// same minute) gets "_2", "_3" and so on before the extension, so no print ever
        /// overwrites another. An underscore and not a dash: '_' sorts after '.', so sorted by name
        /// the second print comes after the first, and "-2" would have put it before.
        /// </summary>
        /// <param name="folder">
        /// The output folder, or null or empty for <see cref="DefaultFolder"/>.
        /// </param>
        /// <param name="source">
        /// The connection name or host; made safe by <see cref="SafeSource"/>.
        /// </param>
        /// <param name="localTime">
        /// When the print was made.
        /// </param>
        /// <param name="kind">
        /// What it is: <see cref="PrintJob.KindJob"/> or <see cref="PrintJob.KindScreen"/>.
        /// </param>
        /// <param name="extension">
        /// The file extension with its dot, for example ".pdf".
        /// </param>
        /// <param name="incomplete">
        /// True for a job the connection cut short (<see cref="PrintJob.Incomplete"/>).
        /// </param>
        /// <returns>
        /// The full path; no file exists there yet.
        /// </returns>
        public static string NewPath(string? folder, string? source, DateTime localTime, string kind, string extension, bool incomplete)
        {
            string directory = string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder;
            Directory.CreateDirectory(directory);
            string stem = SafeSource(source) + "-" + localTime.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)
                + "-" + kind + (incomplete ? "-incomplete" : string.Empty);
            string path = Path.Combine(directory, stem + extension);
            for (int n = 2; File.Exists(path); n++)
            {
                path = Path.Combine(directory, stem + "_" + n.ToString(CultureInfo.InvariantCulture) + extension);
            }

            return Path.GetFullPath(path);
        }

        /// <summary>
        /// The source part of a print file's name as <see cref="NewPath"/> writes it: everything
        /// before the "-yyyy-MM-dd-HHmm-" that follows it. A name not written that way (an older
        /// "print-20261123-164001-001.pdf", or a file put there by hand) gives an empty string.
        /// </summary>
        /// <param name="fileName">
        /// The file name, with or without its folder.
        /// </param>
        /// <returns>
        /// The source, or empty.
        /// </returns>
        public static string SourceOf(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);

            // "-yyyy-MM-dd-HHmm-" is 17 characters: a dash, 4 digits, dash, 2, dash, 2, dash, 4, dash.
            const string Shape = "-9999-99-99-9999-";
            for (int start = 1; start + Shape.Length <= name.Length; start++)
            {
                bool match = true;
                for (int i = 0; i < Shape.Length && match; i++)
                {
                    char c = name[start + i];
                    match = Shape[i] == '9' ? (c >= '0' && c <= '9') : c == '-';
                }

                if (match)
                {
                    return name.Substring(0, start);
                }
            }

            return string.Empty;
        }
    }

    /// <summary>
    /// Writes each job as a UTF-8 text file: the lines, and a Form Feed character between pages.
    /// </summary>
    public sealed class TextPrintJobOutput : IPrintJobOutput
    {
        private readonly string? _folder;
        private readonly string? _source;

        /// <summary>
        /// Creates the output.
        /// </summary>
        /// <param name="folder">
        /// The output folder, or null for <see cref="PrintJobFiles.DefaultFolder"/>.
        /// </param>
        /// <param name="source">
        /// The connection name or host, for the file names; null for <see cref="PrintJobFiles.NoSource"/>.
        /// </param>
        public TextPrintJobOutput(string? folder, string? source = null)
        {
            _folder = folder;
            _source = source;
        }

        /// <inheritdoc/>
        public string Description => "text files in " + (string.IsNullOrWhiteSpace(_folder) ? PrintJobFiles.DefaultFolder : _folder);

        /// <inheritdoc/>
        public string Write(PrintJob job, int number, DateTime localTime)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));
            string path = PrintJobFiles.NewPath(_folder, _source, localTime, job.Kind, ".txt", job.Incomplete);
            File.WriteAllText(path, job.ToText(Environment.NewLine), new UTF8Encoding(false));

            // A page a printer drew dots on (the TDV 2200 board's hard copy) cannot be text, so its
            // picture goes beside the text file as a PNG of the same name: "-page2" and on for the
            // later pages.
            string stem = path.Substring(0, path.Length - ".txt".Length);
            for (int page = 0; page < job.PageCount; page++)
            {
                DotPicture? picture = job.Picture(page);
                if (picture == null) continue;
                string picturePath = page == 0 ? stem + ".png" : stem + "-page" + (page + 1) + ".png";
                File.WriteAllBytes(picturePath, picture.ToPng());
            }

            return path;
        }
    }
}
