//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroTerm - Terminal emulator for retro computers
//

using System;
using System.Threading.Tasks;

using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// RetroTerm's questions, confirmations and errors are RetroFrame's pop-ups (UI style guide
/// sections 7 and 14, 3 December 2026), with the callers' messages and button words, the main
/// action first, and the MCP commands ui.dialog.list and ui.dialog.press that press a button by
/// its words as a person would.
/// </summary>
[Collection("Avalonia")]
public class RetroTermPopupsTests
{
    [AvaloniaFact]
    public async Task TheSavePromptIsRetroFramesAndTheCommandsPressItsButtons()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            Assert.Equal("no pop-up is open", (await window.RunUiCommandAsync("ui.dialog.list")).Output);

            Task<string> answer = ErrorDialogHelper.ShowSavePromptAsync(window, "Save changes before connecting?");
            Dispatcher.UIThread.RunJobs();
            Assert.Single(Dialogs.Open);
            DialogWindow pop = Dialogs.Open[0];
            Assert.Equal("RetroTerm", pop.Title);
            Assert.Equal("Save changes before connecting?", pop.Heading);
            Assert.Equal(new[] { "Save", "Don't save", "Cancel" }, pop.ButtonWords);

            // The same question MCP sees, and what the command says it lacks.
            CommandResult list = await window.RunUiCommandAsync("ui.dialog.list");
            Assert.Equal("Save changes before connecting?: [Save] [Don't save] [Cancel]", list.Output);
            CommandResult wrong = await window.RunUiCommandAsync("ui.dialog.press", "words", "Maybe");
            Assert.False(wrong.Success);
            Assert.Contains("Save, Don't save, Cancel", wrong.Error, StringComparison.Ordinal);
            // A connection opened over MCP now is refused naming this question.
            Assert.Equal("Save changes before connecting?", window.OpenModalDialogTitle());

            // Pressed by its words, in any case.
            Assert.True((await window.RunUiCommandAsync("ui.dialog.press", "words", "don't save")).Success);
            Assert.Equal("discard", await answer);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(Dialogs.Open);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ConfirmAndErrorKeepTheirWordsAndAreDrawnInBothThemes()
    {
        var window = new MainWindow { Width = 800, Height = 600 };
        try
        {
            window.Show();
            string[] themes = { "dark", "light" };
            for (int i = 0; i < themes.Length; i++)
            {
                ThemeManager.Instance.ApplyTheme(i == 0 ? BuiltInThemes.Dark : BuiltInThemes.Light, persist: false);
                Dispatcher.UIThread.RunJobs();

                // A delete: the bin, the danger button first, Cancel last.
                Task<bool> delete = ErrorDialogHelper.ShowConfirmDialogAsync(window, "Confirm Delete", "Delete 'D100'?", "Delete", "Cancel", isDanger: true);
                Dispatcher.UIThread.RunJobs();
                DialogWindow pop = Dialogs.Open[Dialogs.Open.Count - 1];
                Assert.Equal(DialogKind.Delete, pop.Kind);
                Assert.Equal(new[] { "Delete", "Cancel" }, pop.ButtonWords);
                using (RenderedScreenshot.CaptureWindow(pop, "popup-delete-" + themes[i])) { }
                Assert.True(pop.Press("Cancel"));
                Assert.False(await delete);

                // An error: what failed, and Close.
                Task error = ErrorDialogHelper.ShowErrorDialogAsync(window, "Failed to save: the disk is full");
                Dispatcher.UIThread.RunJobs();
                pop = Dialogs.Open[Dialogs.Open.Count - 1];
                Assert.Equal(DialogKind.Error, pop.Kind);
                Assert.Equal("Failed to save: the disk is full", pop.Heading);
                using (RenderedScreenshot.CaptureWindow(pop, "popup-error-" + themes[i])) { }
                Assert.True(pop.Press("Close"));
                await error;

                // The question on closing with live connections: Close All first, danger style.
                Task<bool> close = window.ShowCloseConfirmationDialogForTesting(2);
                Dispatcher.UIThread.RunJobs();
                pop = Dialogs.Open[Dialogs.Open.Count - 1];
                Assert.Equal("Close all 2 active connections?", pop.Heading);
                Assert.Equal("All active sessions will be disconnected.", pop.Text);
                Assert.Equal(new[] { "Close All", "Cancel" }, pop.ButtonWords);
                using (RenderedScreenshot.CaptureWindow(pop, "popup-close-all-" + themes[i])) { }
                Assert.True(pop.Press("Close All"));
                Assert.True(await close);
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            window.Close();
        }
    }
}
