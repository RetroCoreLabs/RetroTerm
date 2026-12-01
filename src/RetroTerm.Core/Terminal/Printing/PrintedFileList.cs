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
using System.Runtime.InteropServices;

namespace RetroTerm.Core.Terminal.Printing
{
    /// <summary>
    /// What a print file is, read from its name (<see cref="PrintJobFiles.NewPath"/>).
    /// </summary>
    public enum PrintedFileKind
    {
        /// <summary>
        /// The name does not say: an older name, or a file put there by hand.
        /// </summary>
        Other,

        /// <summary>
        /// A printed screen ("-screen").
        /// </summary>
        Screen,

        /// <summary>
        /// A job the host sent to a printer ("-job").
        /// </summary>
        Job,

        /// <summary>
        /// A print the connection cut short ("-incomplete").
        /// </summary>
        Incomplete,
    }

    /// <summary>
    /// One print file in the Printed Files window.
    /// </summary>
    public sealed class PrintedFile
    {
        /// <summary>
        /// Creates the description of one print file.
        /// </summary>
        /// <param name="path">
        /// The full path.
        /// </param>
        /// <param name="source">
        /// The connection or host it came from, read from its name (PrintJobFiles.SourceOf); empty
        /// when the name does not say.
        /// </param>
        /// <param name="written">
        /// When it was printed: the minute in its name, or the time the file was last written when
        /// the name does not say. Local time.
        /// </param>
        /// <param name="bytes">
        /// Its size.
        /// </param>
        /// <param name="kind">
        /// What it is, from its name.
        /// </param>
        /// <param name="pages">
        /// The number of pages, counted in the PDF; null when it could not be counted.
        /// </param>
        /// <param name="fileTime">
        /// When the file was last written, local time; orders prints made in the same minute.
        /// </param>
        public PrintedFile(string path, string source, DateTime written, long bytes, PrintedFileKind kind = PrintedFileKind.Other, int? pages = null, DateTime fileTime = default)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Source = source ?? string.Empty;
            Written = written;
            Bytes = bytes;
            Kind = kind;
            Pages = pages;
            FileTime = fileTime;
        }

        /// <summary>
        /// Gets the full path.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Gets the connection or host it came from; empty when the name does not say.
        /// </summary>
        public string Source { get; }

        /// <summary>
        /// Gets when it was printed, local time.
        /// </summary>
        public DateTime Written { get; }

        /// <summary>
        /// Gets its size in bytes.
        /// </summary>
        public long Bytes { get; }

        /// <summary>
        /// Gets what it is.
        /// </summary>
        public PrintedFileKind Kind { get; }

        /// <summary>
        /// Gets the number of pages; null when not known.
        /// </summary>
        public int? Pages { get; }

        /// <summary>
        /// Gets when the file was last written, local time.
        /// </summary>
        public DateTime FileTime { get; }

        /// <summary>
        /// Gets the file name without its folder.
        /// </summary>
        public string Name => System.IO.Path.GetFileName(Path);

        /// <summary>
        /// Gets the kind in one word for the window: "screen", "job", "incomplete" or "other".
        /// </summary>
        public string KindText => PrintedFileList.KindWord(Kind);

        /// <summary>
        /// Gets the date and time printed as the window shows it, "yyyy-MM-dd HH:mm".
        /// </summary>
        public string WrittenText => Written.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        /// <summary>
        /// Gets the size in plain words (<see cref="PrintedFileList.SizeText"/>).
        /// </summary>
        public string SizeText => PrintedFileList.SizeText(Bytes);

        /// <summary>
        /// Gets the page count as text, or empty when it is not known.
        /// </summary>
        public string PagesText => Pages.HasValue ? Pages.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

        /// <summary>
        /// Gets the host as the window shows it: the source, or a dash when the name does not say.
        /// </summary>
        public string SourceText => Source.Length == 0 ? "-" : Source;
    }

    /// <summary>
    /// The listing behind View, Printed Files (Ronny, 1 December 2026): which folders to read, the
    /// print files in them with the host, kind and time read from each name, and the filter. Kept
    /// here in Core so the window only shows what this decides.
    /// </summary>
    public static class PrintedFileList
    {
        /// <summary>
        /// The folders the window lists: the RetroTerm print folder (PrintJobFiles.DefaultFolder),
        /// then every connection's own printer folder that exists, each once.
        /// </summary>
        /// <param name="connectionFolders">
        /// The connections' printer folders; null or empty entries are skipped.
        /// </param>
        /// <returns>
        /// The folders, the print folder first. The print folder is always there, even when it
        /// does not exist yet.
        /// </returns>
        public static List<string> FoldersToList(IReadOnlyList<string?>? connectionFolders)
        {
            var folders = new List<string> { Normalise(PrintJobFiles.DefaultFolder) };
            if (connectionFolders == null)
            {
                return folders;
            }

            for (int i = 0; i < connectionFolders.Count; i++)
            {
                string? folder = connectionFolders[i];
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    continue;
                }

                string full = Normalise(folder);
                if (IndexOfFolder(folders, full) < 0)
                {
                    folders.Add(full);
                }
            }

            return folders;
        }

        /// <summary>
        /// Lists the PDFs in the folders, newest first. A folder that is not there adds nothing.
        /// </summary>
        /// <param name="folders">
        /// The folders.
        /// </param>
        /// <returns>
        /// The files.
        /// </returns>
        public static List<PrintedFile> List(IReadOnlyList<string> folders)
        {
            if (folders == null) throw new ArgumentNullException(nameof(folders));
            var files = new List<PrintedFile>();
            for (int f = 0; f < folders.Count; f++)
            {
                if (!Directory.Exists(folders[f]))
                {
                    continue;
                }

                string[] paths = Directory.GetFiles(folders[f], "*.pdf");
                for (int i = 0; i < paths.Length; i++)
                {
                    files.Add(Describe(new FileInfo(paths[i])));
                }
            }

            // Newest first; the same minute falls back to the file's own time, then the name, so
            // the order never depends on the order the system happened to list them in.
            files.Sort((a, b) =>
            {
                int byTime = b.Written.CompareTo(a.Written);
                if (byTime != 0) return byTime;
                int byFile = b.FileTime.CompareTo(a.FileTime);
                return byFile != 0 ? byFile : string.CompareOrdinal(a.Name, b.Name);
            });
            return files;
        }

        /// <summary>
        /// One file as the window shows it: the host, kind and minute from its name, the page
        /// count from its contents.
        /// </summary>
        /// <param name="info">
        /// The file.
        /// </param>
        /// <returns>
        /// The description.
        /// </returns>
        public static PrintedFile Describe(FileInfo info)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            DateTime fileTime = info.LastWriteTime;
            DateTime? named = TimeOf(info.Name);
            return new PrintedFile(info.FullName, PrintJobFiles.SourceOf(info.Name), named ?? fileTime, info.Length, KindOf(info.Name), CountPdfPages(info.FullName), fileTime);
        }

        /// <summary>
        /// The kind a print file's name says, as <see cref="PrintJobFiles.NewPath"/> writes it:
        /// "-incomplete" wins, then "-screen" or "-job" right after the minute.
        /// </summary>
        /// <param name="fileName">
        /// The file name, with or without its folder.
        /// </param>
        /// <returns>
        /// The kind; <see cref="PrintedFileKind.Other"/> when the name does not say.
        /// </returns>
        public static PrintedFileKind KindOf(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            string source = PrintJobFiles.SourceOf(name);
            if (source.Length == 0)
            {
                return PrintedFileKind.Other;
            }

            // After the source: "-yyyy-MM-dd-HHmm-" (17 characters), then the kind.
            string rest = name.Substring(source.Length + 17);

            // "_2", "_3" and so on is added when the same minute already had a file.
            int underscore = rest.LastIndexOf('_');
            if (underscore > 0)
            {
                rest = rest.Substring(0, underscore);
            }

            if (rest.EndsWith("-incomplete", StringComparison.Ordinal))
            {
                return PrintedFileKind.Incomplete;
            }

            if (rest == PrintJob.KindScreen) return PrintedFileKind.Screen;
            if (rest == PrintJob.KindJob) return PrintedFileKind.Job;
            return PrintedFileKind.Other;
        }

        /// <summary>
        /// The minute a print file's name says it was made, "-yyyy-MM-dd-HHmm-" after the source.
        /// </summary>
        /// <param name="fileName">
        /// The file name, with or without its folder.
        /// </param>
        /// <returns>
        /// The local time, or null when the name does not say or the date is not a real one.
        /// </returns>
        public static DateTime? TimeOf(string fileName)
        {
            string name = Path.GetFileNameWithoutExtension(fileName);
            string source = PrintJobFiles.SourceOf(name);
            if (source.Length == 0)
            {
                return null;
            }

            string stamp = name.Substring(source.Length + 1, 15);
            return DateTime.TryParseExact(stamp, "yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime when)
                ? when
                : null;
        }

        /// <summary>
        /// The kind in one word: "screen", "job", "incomplete" or "other".
        /// </summary>
        /// <param name="kind">
        /// The kind.
        /// </param>
        /// <returns>
        /// The word.
        /// </returns>
        public static string KindWord(PrintedFileKind kind) => kind switch
        {
            PrintedFileKind.Screen => "screen",
            PrintedFileKind.Job => "job",
            PrintedFileKind.Incomplete => "incomplete",
            _ => "other",
        };

        /// <summary>
        /// Counts the pages of a PDF: each "/Type /Page" object that is not "/Pages". Null when the
        /// file cannot be read, is not a PDF, or has none (a broken or unfinished file).
        /// </summary>
        /// <param name="path">
        /// The file.
        /// </param>
        /// <returns>
        /// The count, or null.
        /// </returns>
        public static int? CountPdfPages(string path)
        {
            byte[] data;
            try
            {
                // Print PDFs are small (a few kilobytes a page); a huge file is not read whole.
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > 64L * 1024 * 1024) return null;
                data = File.ReadAllBytes(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }

            if (data.Length < 5 || data[0] != (byte)'%' || data[1] != (byte)'P' || data[2] != (byte)'D' || data[3] != (byte)'F')
            {
                return null;
            }

            ReadOnlySpan<byte> bytes = data;
            int count = 0;
            for (int i = 0; i + 5 <= bytes.Length; i++)
            {
                // "/Type", then any spaces, then "/Page" not followed by 's'.
                if (bytes[i] != (byte)'/' || !bytes.Slice(i, 5).SequenceEqual("/Type"u8)) continue;
                int j = i + 5;
                while (j < bytes.Length && (bytes[j] == (byte)' ' || bytes[j] == (byte)'\r' || bytes[j] == (byte)'\n' || bytes[j] == (byte)'\t')) j++;
                if (j + 5 <= bytes.Length && bytes.Slice(j, 5).SequenceEqual("/Page"u8) && (j + 5 == bytes.Length || bytes[j + 5] != (byte)'s'))
                {
                    count++;
                }
            }

            return count == 0 ? null : count;
        }

        /// <summary>
        /// Whether a file passes the window's filter: the host chosen in the dropdown (null or empty
        /// for every host) and the text typed, found in the host, the file name or the kind, any case.
        /// </summary>
        /// <param name="file">
        /// The file.
        /// </param>
        /// <param name="text">
        /// The text typed; null or blank matches every file.
        /// </param>
        /// <param name="host">
        /// The host chosen; null or empty for every host.
        /// </param>
        /// <returns>
        /// True when it is shown.
        /// </returns>
        public static bool Matches(PrintedFile file, string? text, string? host)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (!string.IsNullOrEmpty(host) && !string.Equals(file.Source, host, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            string t = text.Trim();
            return file.Source.Contains(t, StringComparison.OrdinalIgnoreCase)
                || file.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                || file.KindText.Contains(t, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The hosts the files came from, each once, sorted, for the host dropdown. Files whose
        /// name does not say are left out.
        /// </summary>
        /// <param name="files">
        /// The files.
        /// </param>
        /// <returns>
        /// The hosts.
        /// </returns>
        public static List<string> HostsOf(IReadOnlyList<PrintedFile> files)
        {
            if (files == null) throw new ArgumentNullException(nameof(files));
            var hosts = new List<string>();
            for (int i = 0; i < files.Count; i++)
            {
                string source = files[i].Source;
                if (source.Length == 0) continue;
                bool seen = false;
                for (int h = 0; h < hosts.Count && !seen; h++)
                {
                    seen = string.Equals(hosts[h], source, StringComparison.OrdinalIgnoreCase);
                }

                if (!seen) hosts.Add(source);
            }

            hosts.Sort(StringComparer.OrdinalIgnoreCase);
            return hosts;
        }

        /// <summary>
        /// A size in plain words: bytes below 1 KB, KB below 1 MB, then MB.
        /// </summary>
        /// <param name="bytes">
        /// The size.
        /// </param>
        /// <returns>
        /// For example "12 KB".
        /// </returns>
        public static string SizeText(long bytes)
        {
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
            if (bytes < 1024 * 1024) return ((bytes + 512) / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        // A folder as a full path without a trailing separator, so two spellings compare equal.
        private static string Normalise(string folder)
        {
            string full = Path.GetFullPath(folder);
            string? root = Path.GetPathRoot(full);
            while (full.Length > (root?.Length ?? 0)
                && (full[full.Length - 1] == Path.DirectorySeparatorChar || full[full.Length - 1] == Path.AltDirectorySeparatorChar))
            {
                full = full.Substring(0, full.Length - 1);
            }

            return full;
        }

        // Folder names compare without case on Windows and macOS, whose file systems ignore it.
        private static int IndexOfFolder(List<string> folders, string folder)
        {
            StringComparison comparison = RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            for (int i = 0; i < folders.Count; i++)
            {
                if (string.Equals(folders[i], folder, comparison)) return i;
            }

            return -1;
        }
    }
}
