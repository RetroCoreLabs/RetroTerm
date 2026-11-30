//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using RetroTerm.Core.Commands.Builtin;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The question asked before a host file transfer replaces something: a PC file that is already
/// there, or a data set that may already be on the host. Replace or Cancel; closing the window
/// is Cancel. For a download over a PC file it also offers Append (Ronny, 30 November 2026), the
/// window's side of HOSTRECEIVE's exists=replace/append/refuse.
/// </summary>
/// <remarks>
/// The sentence it shows comes from HostFileTransfer.WhatWouldBeReplaced in RetroTerm.Core, the
/// rule a script or MCP meets as overwrite=yes, so the window and the commands ask about the
/// same things in the same words. Built 28 November 2026.
/// </remarks>
public sealed class ConfirmReplaceDialog : Window
{
    private readonly TaskCompletionSource<ExistingPcFile> _answer = new TaskCompletionSource<ExistingPcFile>();

    /// <summary>
    /// Builds the dialog with Replace and Cancel.
    /// </summary>
    /// <param name="question">
    /// What would be replaced, in a sentence.
    /// </param>
    public ConfirmReplaceDialog(string question)
        : this(question, offerAppend: false)
    {
    }

    /// <summary>
    /// Builds the dialog.
    /// </summary>
    /// <param name="question">
    /// What would be replaced, in a sentence.
    /// </param>
    /// <param name="offerAppend">
    /// True to offer Append as well: a download over a PC file that is already there.
    /// </param>
    public ConfirmReplaceDialog(string question, bool offerAppend)
    {
        Title = "Replace?";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(20) };
        var text = new TextBlock { Name = "QuestionText", Text = question, TextWrapping = TextWrapping.Wrap };
        text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        panel.Children.Add(text);

        var replace = new Button { Content = "Replace", Name = "ReplaceButton", Classes = { "dialog-primary" } };
        replace.Click += (_, _) => Choose(ExistingPcFile.Replace);
        var cancel = new Button { Content = "Cancel", Name = "CancelButton", Classes = { "dialog-secondary" }, IsDefault = true };
        cancel.Click += (_, _) => Choose(ExistingPcFile.Refuse);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        if (offerAppend)
        {
            var append = new Button { Content = "Append", Name = "AppendButton", Classes = { "dialog-secondary" } };
            append.Click += (_, _) => Choose(ExistingPcFile.Append);
            buttons.Children.Add(append);
        }

        buttons.Children.Add(replace);
        panel.Children.Add(buttons);
        Content = panel;

        // Closed without a button: the answer is no.
        Closed += (_, _) => _answer.TrySetResult(ExistingPcFile.Refuse);
    }

    /// <summary>
    /// Gets the question shown.
    /// </summary>
    public string Question => ((TextBlock)((StackPanel)Content!).Children[0]).Text ?? string.Empty;

    /// <summary>
    /// Gets the answer: true for Replace, false for Cancel or a closed window.
    /// </summary>
    public async Task<bool> Answer() => await _answer.Task.ConfigureAwait(true) == ExistingPcFile.Replace;

    /// <summary>
    /// Gets the answer as a choice: Replace, Append, or Refuse for Cancel or a closed window.
    /// </summary>
    /// <returns>
    /// The choice.
    /// </returns>
    public Task<ExistingPcFile> Choice() => _answer.Task;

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
        var dialog = new ConfirmReplaceDialog(question);
        _ = dialog.ShowDialog(owner);
        return await dialog.Answer().ConfigureAwait(true);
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
    /// The choice; Refuse for Cancel or a closed window.
    /// </returns>
    public static async Task<ExistingPcFile> AskExistingAsync(Window owner, string question)
    {
        var dialog = new ConfirmReplaceDialog(question, offerAppend: true);
        _ = dialog.ShowDialog(owner);
        return await dialog.Choice().ConfigureAwait(true);
    }

    private void Choose(ExistingPcFile choice)
    {
        _answer.TrySetResult(choice);
        Close();
    }
}
