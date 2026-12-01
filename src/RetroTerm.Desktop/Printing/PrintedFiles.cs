//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// What a person can do with a print file: open it in the PDF viewer, send it to the printer, or
/// show it in its folder. One interface so the two print windows can be tested without a viewer,
/// a printer or Explorer ever starting.
/// </summary>
public interface IPrintedFileActions
{
    /// <summary>
    /// Opens the file in the program the system uses for it (the default PDF viewer).
    /// </summary>
    /// <param name="path">
    /// The file.
    /// </param>
    void Open(string path);

    /// <summary>
    /// Sends the file to the system printer.
    /// </summary>
    /// <param name="path">
    /// The file, a PDF.
    /// </param>
    /// <returns>
    /// A task that completes when the print command has finished; failures are logged.
    /// </returns>
    Task PrintAsync(string path);

    /// <summary>
    /// Shows the file selected in its folder.
    /// </summary>
    /// <param name="path">
    /// The file.
    /// </param>
    void ShowInFolder(string path);
}

/// <summary>
/// The system's own Open, Print and Show in folder for print files. The listing itself is
/// PrintedFileList in Core (moved there 1 December 2026, with the host, kind and time read from
/// each name).
/// </summary>
public sealed class PrintedFiles : IPrintedFileActions
{
    private readonly ISystemPrintCommand _print;

    /// <summary>
    /// Creates the actions.
    /// </summary>
    /// <param name="print">
    /// The print command; null for the system's own.
    /// </param>
    public PrintedFiles(ISystemPrintCommand? print = null)
    {
        _print = print ?? new SystemPrintCommand();
    }

    /// <summary>
    /// Sends a PDF to a print command and logs a failure, so a print that went wrong after the
    /// window closed is never lost.
    /// </summary>
    /// <param name="command">
    /// The print command.
    /// </param>
    /// <param name="path">
    /// The PDF.
    /// </param>
    /// <returns>
    /// Completes when the print command has finished or failed.
    /// </returns>
    public static async Task PrintAsync(ISystemPrintCommand command, string path)
    {
        ArgumentNullException.ThrowIfNull(command);
        try
        {
            await command.PrintAsync(path).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
        {
            ApplicationLogger.Log(LogCategory.General, LogLevel.Error, "Printing", "Printing " + path + " failed: " + ex.Message);
        }
    }

    /// <inheritdoc/>
    public void Open(string path)
    {
        // The shell picks the program registered for .pdf, as a double click in Explorer would.
        using Process? started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    /// <inheritdoc/>
    public Task PrintAsync(string path) => PrintAsync(_print, path);

    /// <inheritdoc/>
    public void ShowInFolder(string path)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var explorer = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            explorer.ArgumentList.Add("/select," + path);
            using Process? shown = Process.Start(explorer);
            return;
        }

        // Elsewhere there is no common "select this file": the folder is opened.
        string? folder = Path.GetDirectoryName(path);
        if (folder != null)
        {
            using Process? opened = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
    }
}
