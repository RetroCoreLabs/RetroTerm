//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using RetroTerm.Core.Commands.Builtin;

namespace RetroTerm.Desktop;

/// <summary>
/// View, Save Screen as Text and Save Screen as HTML: the menu side of SNAPSHOT
/// (VISTA-TN3270-ANALYSIS.md section 2.9).
/// </summary>
/// <remarks>
/// The saving itself is SnapshotCommand.SaveAsync in Core, the same code a script's or an MCP
/// client's SNAPSHOT runs, so the three can never save differently. This file only asks where.
/// </remarks>
public partial class MainWindow
{
    /// <summary>
    /// Gets or sets what chooses the file, so a test can give a path instead of a picker opening.
    /// It is given the format ("text" or "html") and returns the path, or null when cancelled.
    /// Null shows the save picker.
    /// </summary>
    internal Func<string, Task<string?>>? ChooseScreenSaveFileForTesting { get; set; }

    /// <summary>
    /// Gets the save the last menu click started, so a test can wait for it to finish instead of
    /// sleeping.
    /// </summary>
    internal Task LastScreenSaveForTesting { get; private set; } = Task.CompletedTask;

    private void OnSaveScreenAsTextClick(object? sender, RoutedEventArgs e)
        => LastScreenSaveForTesting = SaveScreenAsync("text");

    private void OnSaveScreenAsHtmlClick(object? sender, RoutedEventArgs e)
        => LastScreenSaveForTesting = SaveScreenAsync("html");

    /// <summary>
    /// Asks where, then saves the active tab's screen in the format given, and says on the status
    /// bar what happened.
    /// </summary>
    /// <param name="format">
    /// text or html.
    /// </param>
    /// <returns>
    /// Completes when the file is written, the picker was cancelled, or it failed.
    /// </returns>
    private async Task SaveScreenAsync(string format)
    {
        var tab = _activeTab;
        if (tab == null) return;

        try
        {
            string? path = ChooseScreenSaveFileForTesting != null
                ? await ChooseScreenSaveFileForTesting(format)
                : await PickScreenSaveFileAsync(format);
            if (string.IsNullOrEmpty(path)) return;

            var result = await SnapshotCommand.SaveAsync(tab.Session, path, format);
            if (_frame != null)
            {
                // A failure goes to the red error strip (UI style guide section 7), a success to the status text.
                if (result.Success) _frame.StatusText = result.Output;
                else ShowError("Screen not saved: " + result.Error);
            }
        }
        catch (Exception ex)
        {
            // A file that cannot be written (no permission, disc full) is said on the status bar;
            // nothing else depends on it.
            if (_frame != null)
            {
                ShowError("Screen not saved: " + ex.Message);
            }
        }
    }

    private async Task<string?> PickScreenSaveFileAsync(string format)
    {
        var storageProvider = StorageProvider;
        if (storageProvider == null) return null;

        bool html = format == "html";
        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = html ? "Save Screen as HTML" : "Save Screen as Text",
            ShowOverwritePrompt = true,
            SuggestedFileName = html ? "screen.html" : "screen.txt",
            DefaultExtension = html ? "html" : "txt",
            FileTypeChoices = new[]
            {
                html
                    ? new FilePickerFileType("HTML page") { Patterns = new[] { "*.html", "*.htm" } }
                    : new FilePickerFileType("Text") { Patterns = new[] { "*.txt" } },
                new FilePickerFileType("All files") { Patterns = new[] { "*" } }
            }
        });

        return file?.Path.LocalPath;
    }
}
