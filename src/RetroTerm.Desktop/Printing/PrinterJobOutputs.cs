//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Printing;

using SkiaSharp;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// Writes each 3287 print job as a PDF: one file per job, one sheet per page, monospaced at 10
/// characters an inch and 6 lines an inch, through the same <see cref="PdfPrintSink"/> the VT
/// printer port uses.
/// </summary>
/// <remarks>
/// The plain sheet is US Letter and grows to fit a wider line, so a 132-column job is not cut
/// (PdfPrintSink, "The sheet grows rather than cropping"). The page breaks are the host's Form
/// Feeds, and with "Lines per page" set also every N lines (<see cref="PdfSheets"/>). With
/// "Tractor paper" on, each sheet is drawn as continuous form paper by <see cref="TractorPaper"/>.
/// </remarks>
public sealed class PdfPrintJobOutput : IPrintJobOutput
{
    private readonly string? _folder;
    private readonly PdfPaperOptions _paper;
    private readonly string? _source;

    /// <summary>
    /// Creates the output.
    /// </summary>
    /// <param name="folder">
    /// The output folder, or null for <see cref="PrintJobFiles.DefaultFolder"/>.
    /// </param>
    /// <param name="paper">
    /// Where the sheets break and how they look; null for <see cref="PdfPaperOptions.Plain"/>.
    /// </param>
    /// <param name="source">
    /// The connection name or host, for the file names; null for <see cref="PrintJobFiles.NoSource"/>.
    /// </param>
    public PdfPrintJobOutput(string? folder, PdfPaperOptions? paper = null, string? source = null)
    {
        _folder = folder;
        _paper = paper ?? PdfPaperOptions.Plain;
        _source = source;
    }

    /// <summary>
    /// Gets the sheet options this output writes with.
    /// </summary>
    public PdfPaperOptions Paper => _paper;

    /// <inheritdoc/>
    public string Description => "PDF files in " + (string.IsNullOrWhiteSpace(_folder) ? PrintJobFiles.DefaultFolder : _folder);

    /// <inheritdoc/>
    public string Write(PrintJob job, int number, DateTime localTime)
    {
        ArgumentNullException.ThrowIfNull(job);
        string path = PrintJobFiles.NewPath(_folder, _source, localTime, job.Kind, ".pdf", job.Incomplete);
        WritePdf(job, path, _paper);
        return path;
    }

    /// <summary>
    /// The dot picture on each of the job's sheets (Sheets), in the same order.
    /// </summary>
    /// <param name="job">
    /// The job.
    /// </param>
    /// <param name="linesPerPage">
    /// N, or null for Form Feeds only.
    /// </param>
    /// <returns>
    /// One picture or null per sheet, or null when the job has no picture.
    /// </returns>
    internal static List<DotPicture?>? SheetPictures(PrintJob job, int? linesPerPage)
    {
        if (!job.HasPictures) return null;

        // PdfSheets.Split cuts each page on its own, so a page's sheets follow one another; the
        // page's picture goes on its first sheet, above its lines.
        int n = linesPerPage ?? 0;
        var pictures = new List<DotPicture?>();
        for (int page = 0; page < job.PageCount; page++)
        {
            int lines = job.Page(page).Count;
            int sheets = n <= 0 || lines <= n ? 1 : (lines + n - 1) / n;
            pictures.Add(job.Picture(page));
            for (int i = 1; i < sheets; i++) pictures.Add(null);
        }

        return pictures;
    }

    /// <summary>
    /// The job's sheets: its pages split by the lines-per-page setting.
    /// </summary>
    /// <param name="job">
    /// The job.
    /// </param>
    /// <param name="linesPerPage">
    /// N, or null for Form Feeds only.
    /// </param>
    /// <returns>
    /// The sheets.
    /// </returns>
    internal static List<IReadOnlyList<string>> Sheets(PrintJob job, int? linesPerPage)
    {
        var pages = new List<IReadOnlyList<string>>(job.PageCount);
        for (int page = 0; page < job.PageCount; page++)
        {
            pages.Add(job.Page(page));
        }

        return PdfSheets.Split(pages, linesPerPage);
    }

    /// <summary>
    /// Writes a job as a PDF at a given path.
    /// </summary>
    /// <param name="job">
    /// The job.
    /// </param>
    /// <param name="path">
    /// Where the PDF goes; an existing file is replaced.
    /// </param>
    /// <param name="paper">
    /// Where the sheets break and how they look.
    /// </param>
    internal static void WritePdf(PrintJob job, string path, PdfPaperOptions paper)
    {
        List<IReadOnlyList<string>> sheets = Sheets(job, paper.LinesPerPage);

        // Kept for Preview in the Printed Files and after-print windows: the same sheets, drawn by
        // the same code into a bitmap (PrintPreview).
        List<DotPicture?>? pictures = SheetPictures(job, paper.LinesPerPage);
        PrintPreviews.Remember(path, new PrintPreview(sheets, paper, pictures));
        if (paper.TractorPaper)
        {
            WriteTractorPdf(sheets, pictures, path, paper.TractorColour);
            return;
        }

        using var sink = new PdfPrintSink(path);
        for (int sheet = 0; sheet < sheets.Count; sheet++)
        {
            if (sheet > 0)
            {
                sink.FormFeed();
            }

            var lines = sheets[sheet];
            DotPicture? picture = pictures != null ? pictures[sheet] : null;
            if (picture != null)
            {
                sink.WritePicture(picture);
                if (lines.Count == 0) continue;
            }

            // An empty page is a sheet the host ejected with nothing on it. PdfPrintSink skips a
            // page with nothing written, so it gets one empty line to keep the sheet, as the text
            // file does.
            if (lines.Count == 0)
            {
                sink.WriteLine(string.Empty);
                continue;
            }

            // Lines go in as Unicode text, not as Latin-1 bytes: until 30 November 2026 every
            // character above U+00FF, such as the code page 310 double bars ║ and ═ (docs\BUGS.md
            // B24), came out as '?'.
            for (int line = 0; line < lines.Count; line++)
            {
                sink.WriteLine(lines[line]);
            }
        }
    }

    // Tractor paper: one PDF page per sheet, drawn by TractorPaper.Draw, the same method the tests
    // render into a bitmap. The document is closed before the file (see PdfPrintSink, "It MUST be
    // disposed", for why both are disposed and in this order).
    // Each sheet's dot picture, if it has one, is drawn on the sheet above its lines (docs\BUGS.md
    // B66: until 9 December 2026 a tractor sheet drew its text only and the picture was lost).
    private static void WriteTractorPdf(List<IReadOnlyList<string>> sheets, List<DotPicture?>? pictures, string path, string? colour)
    {
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
        using (SKDocument document = SKDocument.CreatePdf(file))
        {
            for (int sheet = 0; sheet < sheets.Count; sheet++)
            {
                DotPicture? dots = pictures != null ? pictures[sheet] : null;
                using SKBitmap? picture = dots != null ? PdfPrintSink.ToBitmap(dots) : null;
                (float width, float height) = TractorPaper.SheetSize(sheets[sheet], picture);
                SKCanvas canvas = document.BeginPage(width, height);
                try
                {
                    TractorPaper.Draw(canvas, width, height, sheets[sheet], colour, picture);
                }
                finally
                {
                    document.EndPage();
                }
            }

            document.Close();
        }
    }
}

/// <summary>
/// Hands a file to the system's print command.
/// </summary>
public interface ISystemPrintCommand
{
    /// <summary>
    /// Starts printing a file.
    /// </summary>
    /// <param name="path">
    /// The file, a PDF.
    /// </param>
    /// <returns>
    /// A task that completes with true when the print command finished and the file may be
    /// deleted, or false when it cannot be known when the file is no longer needed.
    /// </returns>
    Task<bool> PrintAsync(string path);
}

/// <summary>
/// The print command of the system this runs on: the shell's "print" verb for the file on Windows
/// (the default printer, through whatever program is registered to print PDFs), and lp on Linux
/// and macOS (the default destination).
/// </summary>
/// <remarks>
/// NOT tested by printing: the unit tests use their own command so nothing ever reaches a real
/// printer. On Windows the print verb needs a program that registers "print" for .pdf; without one
/// Process.Start throws and the job is listed as failed with that message.
/// </remarks>
public sealed class SystemPrintCommand : ISystemPrintCommand
{
    /// <inheritdoc/>
    public async Task<bool> PrintAsync(string path)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var info = new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "print",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using Process? process = Process.Start(info);

            // The registered program may hand the file to one that is already running and give
            // back no process; then there is no way to know when it has read the file.
            if (process == null)
            {
                return false;
            }

            await process.WaitForExitAsync().ConfigureAwait(false);
            return true;
        }

        var lp = new ProcessStartInfo("lp") { UseShellExecute = false };
        lp.ArgumentList.Add("--");
        lp.ArgumentList.Add(path);
        using Process started = Process.Start(lp) ?? throw new InvalidOperationException("lp could not be started.");
        await started.WaitForExitAsync().ConfigureAwait(false);
        if (started.ExitCode != 0)
        {
            throw new InvalidOperationException("lp ended with exit code " + started.ExitCode + ".");
        }

        // lp has passed the file to the print spooler by the time it exits.
        return true;
    }
}

/// <summary>
/// Makes the PDF of each job and hands it to the system's print command; with "Delete the PDF
/// after printing" ticked, the PDF is deleted once the print command has finished with it.
/// </summary>
public sealed class SystemPrinterJobOutput : IPrintJobOutput
{
    private readonly string? _folder;
    private readonly ISystemPrintCommand _command;
    private readonly bool _deletePdf;
    private readonly PdfPaperOptions _paper;
    private readonly string? _source;

    /// <summary>
    /// Creates the output.
    /// </summary>
    /// <param name="folder">
    /// The folder for the PDFs, or null for <see cref="PrintJobFiles.DefaultFolder"/>.
    /// </param>
    /// <param name="command">
    /// The print command.
    /// </param>
    /// <param name="deletePdf">
    /// True to delete each PDF after printing.
    /// </param>
    /// <param name="paper">
    /// Where the sheets break and how they look; null for <see cref="PdfPaperOptions.Plain"/>.
    /// </param>
    /// <param name="source">
    /// The connection name or host, for the file names; null for <see cref="PrintJobFiles.NoSource"/>.
    /// </param>
    public SystemPrinterJobOutput(string? folder, ISystemPrintCommand command, bool deletePdf, PdfPaperOptions? paper = null, string? source = null)
    {
        _paper = paper ?? PdfPaperOptions.Plain;
        _source = source;
        _folder = folder;
        _command = command ?? throw new ArgumentNullException(nameof(command));
        _deletePdf = deletePdf;
    }

    /// <summary>
    /// Gets the task of the last job's print command and deletion, for the tests.
    /// </summary>
    internal Task LastPrint { get; private set; } = Task.CompletedTask;

    /// <inheritdoc/>
    public string Description => "the system printer, PDF kept in " + (string.IsNullOrWhiteSpace(_folder) ? PrintJobFiles.DefaultFolder : _folder)
        + (_deletePdf ? " until printed" : string.Empty);

    /// <inheritdoc/>
    public string Write(PrintJob job, int number, DateTime localTime)
    {
        ArgumentNullException.ThrowIfNull(job);
        string path = PrintJobFiles.NewPath(_folder, _source, localTime, job.Kind, ".pdf", job.Incomplete);
        PdfPrintJobOutput.WritePdf(job, path, _paper);

        // Started here so a missing print program fails this job, where the status screen lists it.
        Task<bool> printing = _command.PrintAsync(path);
        LastPrint = FinishAsync(printing, path);
        return path + (_deletePdf ? " (sent to the printer; deleted when printed)" : " (sent to the printer)");
    }

    private async Task FinishAsync(Task<bool> printing, string path)
    {
        try
        {
            bool done = await printing.ConfigureAwait(false);
            if (!_deletePdf)
            {
                return;
            }

            if (!done)
            {
                ApplicationLogger.Log(LogCategory.General, LogLevel.Warn, "Ibm3287Printer",
                    "The print program gave no way to tell when it had read " + path + ", so the PDF was kept.");
                return;
            }

            File.Delete(path);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
        {
            // Printing has already been reported as started; this is what happened after. Logged,
            // never dropped.
            ApplicationLogger.Log(LogCategory.General, LogLevel.Error, "Ibm3287Printer", "Printing " + path + " failed: " + ex.Message);
        }
    }
}

/// <summary>
/// After a PDF is made: nothing more, send it to the system printer, or ask (Ronny, 30 November
/// 2026). Wraps the PDF output of every kind of print - a printer job, a printed screen, a 3270
/// host's Start Print - so the setting means the same thing for all of them.
/// </summary>
/// <remarks>
/// Write runs on the session thread and never waits for a person or a printer: "ask" hands the
/// path to <paramref name="ask"/>, which the window posts to the UI thread, and "print" starts the
/// print command and lets it finish on its own. A print that was not asked for by a person here
/// (a script or MCP run) never asks: for it Ask is PDF only.
/// </remarks>
/// <param name="inner">
/// The PDF output.
/// </param>
/// <param name="action">
/// ConnectionFactory.PrintActions: Ask, PdfOnly or PdfAndPrint.
/// </param>
/// <param name="byPerson">
/// True when a person asked for this print or is watching its tab; false for scripts and MCP.
/// </param>
/// <param name="ask">
/// Shows the after-print window for a path; null when there is no window (then Ask is PDF only).
/// </param>
/// <param name="command">
/// The system print command, for PdfAndPrint.
/// </param>
public sealed class AfterPdfOutput(IPrintJobOutput inner, string action, bool byPerson, Action<string>? ask, ISystemPrintCommand command) : IPrintJobOutput
{
    /// <summary>
    /// Gets the PDF output this one wraps.
    /// </summary>
    public IPrintJobOutput Inner { get; } = inner;

    /// <summary>
    /// Gets the action this output takes: Ask, PdfOnly or PdfAndPrint.
    /// </summary>
    public string Action { get; } = ConnectionFactory.PrintActions.Normalise(action);

    /// <summary>
    /// Gets the task of the last print command, for the tests.
    /// </summary>
    internal Task LastPrint { get; private set; } = Task.CompletedTask;

    /// <inheritdoc/>
    public string Description => Inner.Description + Action switch
    {
        ConnectionFactory.PrintActions.PdfAndPrint => ", each sent to the system printer",
        ConnectionFactory.PrintActions.PdfOnly => string.Empty,
        _ => ", then asks: Open, Print or Cancel",
    };

    /// <inheritdoc/>
    public string Write(PrintJob job, int number, DateTime localTime)
    {
        string path = Inner.Write(job, number, localTime);
        if (Action == ConnectionFactory.PrintActions.PdfAndPrint)
        {
            LastPrint = PrintedFiles.PrintAsync(command, path);
            return path + " (sent to the printer)";
        }

        if (Action == ConnectionFactory.PrintActions.Ask && byPerson && ask != null)
        {
            ask(path);
        }

        return path;
    }
}

/// <summary>
/// Picks the output a printer connection asked for, and the outputs of a printed screen.
/// </summary>
public static class PrinterJobOutputFactory
{
    /// <summary>
    /// The source word for a connection's print file names: its stored name, else its host
    /// (PrintJobFiles.SafeSource makes it safe).
    /// </summary>
    /// <param name="parameters">
    /// The connection, or null.
    /// </param>
    /// <returns>
    /// The name or host, or null when there is neither.
    /// </returns>
    public static string? SourceFor(ConnectionFactory.ConnectionParameters? parameters)
        => ConnectionPrintSettings.SourceFor(parameters);

    /// <summary>
    /// The output for a printer connection's jobs (a 3287 or a line printer).
    /// </summary>
    /// <param name="parameters">
    /// The connection.
    /// </param>
    /// <param name="command">
    /// The print command for printer output; null for the system's own.
    /// </param>
    /// <param name="ask">
    /// Shows the after-print window; null for none. A job's PDF counts as seen by a person: the
    /// host prints on a tab someone opened.
    /// </param>
    /// <returns>
    /// The output.
    /// </returns>
    public static IPrintJobOutput Create(ConnectionFactory.ConnectionParameters parameters, ISystemPrintCommand? command = null, Action<string>? ask = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        string? folder = string.IsNullOrWhiteSpace(parameters.PrinterFolder) ? null : parameters.PrinterFolder;
        string? source = SourceFor(parameters);
        ISystemPrintCommand print = command ?? new SystemPrintCommand();
        return ConnectionFactory.PrinterOutputs.Normalise(parameters.PrinterOutput) switch
        {
            ConnectionFactory.PrinterOutputs.Pdf => new AfterPdfOutput(new PdfPrintJobOutput(folder, PdfPaperOptions.From(parameters), source),
                parameters.PrintAction ?? ConnectionFactory.PrintActions.Ask, true, ask, print),
            ConnectionFactory.PrinterOutputs.Printer => new SystemPrinterJobOutput(folder, print, parameters.PrinterDeletePdf == true, PdfPaperOptions.From(parameters), source),
            _ => new TextPrintJobOutput(folder, source),
        };
    }

    /// <summary>
    /// The output for a printed screen of any terminal (PRINTSCREEN, the View menu and a 3270
    /// host's Start Print): the same classes a printer job goes through, into the connection's
    /// printer folder, named after the connection.
    /// </summary>
    /// <remarks>
    /// Always plain sheets: a screen is one page, and the connection's lines-per-page and tractor
    /// paper settings describe a printer's paper, not a copy of the screen. A pdf goes through
    /// the after-print setting; printer and text do what their word says and nothing more.
    /// </remarks>
    /// <param name="output">
    /// pdf, printer or text.
    /// </param>
    /// <param name="parameters">
    /// The connection, for its printer folder, name and after-print setting; null for the
    /// defaults.
    /// </param>
    /// <param name="byPerson">
    /// True when a person asked for it; false for a script or MCP run, which never asks.
    /// </param>
    /// <param name="ask">
    /// Shows the after-print window; null for none.
    /// </param>
    /// <param name="command">
    /// The print command; null for the system's own.
    /// </param>
    /// <returns>
    /// The output, or null for a word that is not one of the three.
    /// </returns>
    public static IPrintJobOutput? ForScreenPrint(string output, ConnectionFactory.ConnectionParameters? parameters, bool byPerson = false,
        Action<string>? ask = null, ISystemPrintCommand? command = null)
    {
        string? folder = string.IsNullOrWhiteSpace(parameters?.PrinterFolder) ? null : parameters!.PrinterFolder;
        string? source = SourceFor(parameters);
        ISystemPrintCommand print = command ?? new SystemPrintCommand();
        if (string.Equals(output, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            return new AfterPdfOutput(new PdfPrintJobOutput(folder, PdfPaperOptions.Plain, source),
                parameters?.PrintAction ?? ConnectionFactory.PrintActions.Ask, byPerson, ask, print);
        }

        if (string.Equals(output, "printer", StringComparison.OrdinalIgnoreCase))
        {
            return new SystemPrinterJobOutput(folder, print, parameters?.PrinterDeletePdf == true, PdfPaperOptions.Plain, source);
        }

        if (string.Equals(output, "text", StringComparison.OrdinalIgnoreCase))
        {
            return new TextPrintJobOutput(folder, source);
        }

        return null;
    }
}

/// <summary>
/// The desktop's print outputs for <see cref="ConnectionPrintSettings.Apply"/>: PDFs, the system
/// printer and text, by <see cref="PrinterJobOutputFactory"/>. Used by the desktop tab and by a
/// headless session host given it, so both build a print job's output from the same settings
/// in one place (Ronny, 1 December 2026).
/// </summary>
/// <param name="ask">
/// Shows the after-print window for a PDF; null where there is no window (then Ask is PDF only).
/// </param>
/// <param name="command">
/// The system print command; null for the system's own.
/// </param>
public sealed class DesktopPrintOutputs(Action<string>? ask = null, ISystemPrintCommand? command = null) : IPrintOutputFactory
{
    /// <inheritdoc/>
    public IPrintJobOutput ForJobs(ConnectionFactory.ConnectionParameters parameters)
        => PrinterJobOutputFactory.Create(parameters, command, ask);

    /// <inheritdoc/>
    public IPrintJobOutput? ForScreen(string output, ConnectionFactory.ConnectionParameters? parameters, bool byPerson)
        => PrinterJobOutputFactory.ForScreenPrint(output, parameters, byPerson, ask, command);
}
