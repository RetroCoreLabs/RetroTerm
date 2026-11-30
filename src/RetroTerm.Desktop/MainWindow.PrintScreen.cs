//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using RetroTerm.Core.Commands.Builtin;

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
    /// Gets the Printed Files window the last menu click opened, for the tests.
    /// </summary>
    internal Views.PrintedFilesWindow? LastPrintedFilesWindowForTesting { get; private set; }

    // View, Printed Files: the PDFs in the active tab's printer folder (the default folder when
    // the tab's connection names none).
    private void OnPrintedFilesClick(object? sender, RoutedEventArgs e)
    {
        string? folder = _activeTab?.LastConnectionParameters?.PrinterFolder;
        var window = new Views.PrintedFilesWindow(string.IsNullOrWhiteSpace(folder) ? null : folder, new Printing.PrintedFiles());
        LastPrintedFilesWindowForTesting = window;
        window.Show(this);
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
        if (_statusText != null)
        {
            _statusText.Text = result.Success ? result.Output : "Screen not printed: " + result.Error;
        }
    }
}
