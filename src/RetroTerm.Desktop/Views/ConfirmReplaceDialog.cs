//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Desktop.Helpers;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The question asked before a host file transfer replaces something: a PC file that is already
/// there, or a data set that may already be on the host. Replace or Cancel; closing the pop-up is
/// Cancel. For a download over a PC file it also offers Append (Ronny, 30 November 2026), the
/// pop-up's side of HOSTRECEIVE's exists=replace/append/refuse.
/// </summary>
/// <remarks>
/// <para>
/// The sentence it shows comes from HostFileTransfer.WhatWouldBeReplaced in RetroTerm.Core, the
/// rule a script or MCP meets as overwrite=yes, so the pop-up and the commands ask about the same
/// things in the same words. Built 28 November 2026 as a window of its own.
/// </para>
/// <para>
/// Since 3 December 2026 it is RetroFrame's pop-up (UI style guide section 7), so it looks like
/// every other question and an MCP client can press its buttons by their words. Enter presses
/// Cancel, not Replace (DialogRequest.EnterButton): replacing a file must not happen by
/// accident, which is how the own window had it too. Replace is a danger button: it overwrites.
/// </para>
/// </remarks>
public static class ConfirmReplaceDialog
{
    /// <summary>
    /// The words of the replacing button.
    /// </summary>
    public const string ReplaceWords = "Replace";

    /// <summary>
    /// The words of the appending button (a download over a PC file only).
    /// </summary>
    public const string AppendWords = "Append";

    /// <summary>
    /// The words of the way out, which Enter and Esc both press.
    /// </summary>
    public const string CancelWords = "Cancel";

    /// <summary>
    /// The question as RetroFrame's pop-up asks it.
    /// </summary>
    /// <param name="question">
    /// What would be replaced, in a sentence.
    /// </param>
    /// <param name="offerAppend">
    /// True to offer Append as well: a download over a PC file that is already there.
    /// </param>
    /// <returns>
    /// The request: Replace (and Append), Cancel last, Enter on Cancel.
    /// </returns>
    internal static DialogRequest Request(string question, bool offerAppend)
    {
        return new DialogRequest
        {
            AppName = ErrorDialogHelper.AppName,
            Kind = DialogKind.Question,
            Heading = question,
            Buttons = offerAppend ? new[] { ReplaceWords, AppendWords } : new[] { ReplaceWords },
            Cancel = CancelWords,
            EnterButton = CancelWords,
            Danger = true,
        };
    }

    /// <summary>
    /// Shows the question over a window and waits for the answer.
    /// </summary>
    /// <param name="owner">
    /// The window it belongs to.
    /// </param>
    /// <param name="question">
    /// What would be replaced.
    /// </param>
    /// <returns>
    /// True when the user chose Replace.
    /// </returns>
    public static async Task<bool> AskAsync(Window owner, string question)
    {
        string? answer = await Dialogs.AskAsync(owner, Request(question, offerAppend: false)).ConfigureAwait(true);
        return answer == ReplaceWords;
    }

    /// <summary>
    /// Asks what to do with a PC file that is already there - Replace, Append or Cancel - and
    /// waits for the answer.
    /// </summary>
    /// <param name="owner">
    /// The window it belongs to.
    /// </param>
    /// <param name="question">
    /// What is already there, in a sentence.
    /// </param>
    /// <returns>
    /// The choice; Refuse for Cancel or a closed pop-up.
    /// </returns>
    public static async Task<ExistingPcFile> AskExistingAsync(Window owner, string question)
    {
        string? answer = await Dialogs.AskAsync(owner, Request(question, offerAppend: true)).ConfigureAwait(true);
        if (answer == ReplaceWords) return ExistingPcFile.Replace;
        return answer == AppendWords ? ExistingPcFile.Append : ExistingPcFile.Refuse;
    }
}
