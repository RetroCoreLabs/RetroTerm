//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop;

/// <summary>
/// View, Print Screen to PDF and Print Screen to Printer: the menu side of PRINTSCREEN
/// (VISTA-TN3270-ANALYSIS.md section 2.8).
/// </summary>
/// <remarks>
/// The printing is PrintScreenCommand.PrintAsync in Core, the same code a script's or an MCP
/// client's PRINTSCREEN runs. This file only says on the status bar what happened.
/// </remarks>
public partial class MainWindow
{
    /// <summary>
    /// Gets the print the last menu click started, so a test can wait for it instead of sleeping.
    /// </summary>
    internal Task LastScreenPrintForTesting { get; private set; } = Task.CompletedTask;

    private void OnPrintScreenToPdfClick(object? sender, RoutedEventArgs e)
        => LastScreenPrintForTesting = PrintScreenAsync("pdf");

    private void OnPrintScreenToPrinterClick(object? sender, RoutedEventArgs e)
        => LastScreenPrintForTesting = PrintScreenAsync("printer");

    /// <summary>
    /// Gets the preview window the last Print Screen Preview click opened, for the tests.
    /// </summary>
    internal Views.PrintPreviewWindow? LastScreenPreviewForTesting { get; private set; }

    /// <summary>
    /// Gets the task of the last Print Screen Preview click, which ends once the window is shown.
    /// </summary>
    internal Task LastScreenPreviewTaskForTesting { get; private set; } = Task.CompletedTask;

    private void OnPrintScreenPreviewClick(object? sender, RoutedEventArgs e)
        => LastScreenPreviewTaskForTesting = PreviewScreenAsync();

    // View, Print Screen Preview: the active tab's screen as the printer will get it, the same
    // one-page job PRINTSCREEN prints (heading, then the screen), on plain paper as every printed
    // screen is (PrinterJobOutputFactory.ForScreenPrint). Print sends THAT job to the system
    // printer through the tab's own outputs, so what prints is what was shown, even if the host
    // has written to the screen since.
    private async Task PreviewScreenAsync()
    {
        var tab = _activeTab;
        if (tab == null) return;

        var session = tab.Session;
        DateTime now = DateTime.Now;
        PrintJob job = await session.RunOnSessionThreadAsync(
            () => ScreenPrint.BuildJob(ScreenPrinter.HeadingFor(session), now, session.Emulator.PrintableScreenLines()));
        var window = new Views.PrintPreviewWindow("the screen", Printing.PrintPreview.For(job, Printing.PdfPaperOptions.Plain), async () =>
        {
            string said;
            try
            {
                said = await session.RunOnSessionThreadAsync(() =>
                {
                    IPrintJobOutput output = session.PrintOutputs?.Invoke("printer", true)
                        ?? throw new InvalidOperationException("this tab has no printer output");
                    return output.Write(job, 1, now);
                });
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                // A failure goes to the red error strip (UI style guide section 7).
                ShowError("Screen not printed: " + ex.Message);
                return;
            }

            if (_frame != null)
            {
                _frame.StatusText = said;
            }
        });
        LastScreenPreviewForTesting = window;
        window.Show(this);
    }

    /// <summary>
    /// Gets the Printed Files window the last menu click opened, for the tests.
    /// </summary>
    internal Views.PrintedFilesWindow? LastPrintedFilesWindowForTesting { get; private set; }

    // View, Printed Files: the PDFs in the RetroTerm print folder (Preferences, Printing) and in
    // every connection's own printer folder that exists - the saved connections' and the active
    // tab's (Ronny, 1 December 2026; until then only the active tab's one folder was listed).
    private void OnPrintedFilesClick(object? sender, RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "printed-files");

    // What ui.tool.open tool=printed-files does.
    private void OpenPrintedFiles()
    {
        IReadOnlyList<Core.Configuration.HostConfiguration> saved = _configManager.Configurations;
        var connectionFolders = new List<string?>(saved.Count + 1) { _activeTab?.LastConnectionParameters?.PrinterFolder };
        for (int i = 0; i < saved.Count; i++)
        {
            connectionFolders.Add(saved[i].PrinterFolder);
        }

        // One Printed Files window: a second click brings the open one to the front.
        ShowToolWindow("printed-files", () =>
        {
            var window = new Views.PrintedFilesWindow(Core.Terminal.Printing.PrintedFileList.FoldersToList(connectionFolders), new Printing.PrintedFiles());
            LastPrintedFilesWindowForTesting = window;
            return window;
        });
    }

    /// <summary>
    /// Prints the active tab's screen and says on the status bar where it went, or why not.
    /// </summary>
    /// <param name="output">
    /// pdf or printer.
    /// </param>
    /// <returns>
    /// Completes when the print is written or refused.
    /// </returns>
    private async Task PrintScreenAsync(string output)
    {
        var tab = _activeTab;
        if (tab == null) return;

        var result = await PrintScreenCommand.PrintAsync(tab.Session, output, true);
        if (_frame != null)
        {
            // A failure goes to the red error strip (UI style guide section 7), a success to the status text.
            if (result.Success) _frame.StatusText = result.Output;
            else ShowError("Screen not printed: " + result.Error);
        }
    }
}
