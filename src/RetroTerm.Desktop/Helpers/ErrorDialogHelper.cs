//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using RetroFrame.Avalonia.Controls;

namespace RetroTerm.Desktop.Helpers;

/// <summary>
/// RetroTerm's error, confirmation and save-before-closing questions, shown by RetroFrame's
/// <see cref="Dialogs"/> (UI style guide sections 7 and 14: one helper for every app, no
/// hand-built message windows).
/// </summary>
/// <remarks>
/// <para><b>The look is RetroFrame's</b></para>
/// Until 3 December 2026 this class built its own windows. Those had the theme's brushes and the
/// shared Primary, Secondary and Danger button classes (until 27 September 2026 they carried hex
/// brushes on the buttons themselves, and the Fluent Button theme took the fill away under the
/// mouse - the defect Ronny reported on the Close RetroTerm dialog). RetroFrame's
/// <see cref="DialogWindow"/> is the approved pop-up: 460 wide, a 32 icon in the warning or fault
/// colour, the question and one sentence, the buttons at the bottom right with the main action
/// first, Enter presses the main button and Esc is the way out. Its title is the app name. The
/// MCP server can press its buttons by their words (<see cref="Dialogs.Open"/>).
/// The messages and the button words are the callers', unchanged; an error's button says "Close"
/// (RetroFrame's word) where it said "OK".
/// </remarks>
public static class ErrorDialogHelper
{
    /// <summary>
    /// The title of every pop-up: the app's name (UI style guide section 7).
    /// </summary>
    public const string AppName = "RetroTerm";

    /// <summary>
    /// Shows an error: what failed, and a Close button.
    /// </summary>
    /// <param name="parent">
    /// The window the dialog is centred on and blocks.
    /// </param>
    /// <param name="message">
    /// The error text.
    /// </param>
    /// <returns>
    /// A task that completes when the dialog closes.
    /// </returns>
    public static Task ShowErrorDialogAsync(Window parent, string message)
    {
        return Dialogs.ShowErrorAsync(parent, AppName, message, null);
    }

    /// <summary>
    /// Asks before something is done: the confirming button first, the dismissing one last.
    /// </summary>
    /// <param name="parent">
    /// The window the dialog is centred on and blocks.
    /// </param>
    /// <param name="title">
    /// What the question is about ("Confirm Delete"). The window's title is the app's name now,
    /// so this is said only when the question alone would not say it; every caller's question
    /// does, so it is not shown.
    /// </param>
    /// <param name="message">
    /// The question to put to the user.
    /// </param>
    /// <param name="confirmText">
    /// Text on the confirming button.
    /// </param>
    /// <param name="cancelText">
    /// Text on the dismissing button.
    /// </param>
    /// <param name="isDanger">
    /// True when confirming destroys something: the bin in the fault colour and a danger button.
    /// </param>
    /// <returns>
    /// True when the user confirmed, false when they cancelled or closed the window.
    /// </returns>
    public static Task<bool> ShowConfirmDialogAsync(Window parent, string title, string message,
        string confirmText = "OK", string cancelText = "Cancel", bool isDanger = false)
    {
        _ = title;
        return Dialogs.ConfirmAsync(parent, new DialogRequest
        {
            AppName = AppName,
            Kind = isDanger ? DialogKind.Delete : DialogKind.Question,
            Heading = message,
            Buttons = new[] { confirmText },
            Cancel = cancelText,
            Danger = isDanger,
        });
    }

    /// <summary>
    /// Asks whether to save before going on: <c>[Save] [Don't save] [Cancel]</c> (UI style guide
    /// sections 4 and 6), Enter saves and Esc cancels.
    /// </summary>
    /// <param name="parent">
    /// The window the dialog is centred on and blocks.
    /// </param>
    /// <param name="message">
    /// What is unsaved and what is about to happen.
    /// </param>
    /// <returns>
    /// "save", "discard" or "cancel".
    /// </returns>
    public static async Task<string> ShowSavePromptAsync(Window parent, string message)
    {
        string? answer = await Dialogs.AskAsync(parent, new DialogRequest
        {
            AppName = AppName,
            Kind = DialogKind.Question,
            Heading = message,
            Buttons = new[] { "Save", "Don't save" },
            Cancel = "Cancel",
        });
        if (answer == "Save") return "save";
        return answer == "Don't save" ? "discard" : "cancel";
    }
}
