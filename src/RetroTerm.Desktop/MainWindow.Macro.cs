//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The Record Keys as Script item of the View menu (PLAN.md Q5a, 26 December 2026): records what is typed into
/// the tab in front as a script in the library, through the MACRO command, so the menu records
/// exactly what a script or an MCP call would. This file only asks for the name and shows the
/// answer; MacroCommand and MacroRecorder do the recording.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// The item's text while the tab in front is not recording.
    /// </summary>
    internal const string RecordMacroHeader = "Record Ke_ys as Script...";

    /// <summary>
    /// The item's text while the tab in front is recording.
    /// </summary>
    internal const string StopMacroHeader = "Stop Recording Ke_ys";

    private MenuItem? _recordMacroMenuItem;

    // Hooks the item's label to its menu opening, as the Font item is refilled (BuildFontSubmenu):
    // the label then always says what a click does for the tab in front.
    private void BuildRecordMacroItem()
    {
        _recordMacroMenuItem = this.FindControl<MenuItem>("RecordMacroMenuItem");
        if (_recordMacroMenuItem?.Parent is MenuItem menu)
        {
            menu.SubmenuOpened += async (_, _) => await RefreshRecordMacroItemAsync();
        }
    }

    /// <summary>
    /// Sets the item's text and whether it can be used, from the tab in front: only a 3270 tab can
    /// record (MACRO says so for any other).
    /// </summary>
    /// <returns>
    /// A task that completes when the item is set.
    /// </returns>
    internal async Task RefreshRecordMacroItemAsync()
    {
        if (_recordMacroMenuItem == null)
        {
            return;
        }

        TabSession? tab = _activeTab;
        bool canRecord = tab != null && tab.Session.Emulator is Core.Terminal.Input.ITypedInputTerminal;
        _recordMacroMenuItem.IsEnabled = canRecord;
        _recordMacroMenuItem.Header = canRecord && await IsRecordingMacroAsync(tab!) ? StopMacroHeader : RecordMacroHeader;
    }

    private async Task<bool> IsRecordingMacroAsync(TabSession tab)
    {
        CommandResult status = await RunSessionCommandAsync(tab, "MACRO", "action", "status");
        return status.Success && (status.Output ?? string.Empty).StartsWith("recording ", System.StringComparison.Ordinal);
    }

    private async Task<bool> PasswordWasTypedAsync(TabSession tab)
    {
        CommandResult status = await RunSessionCommandAsync(tab, "MACRO", "action", "status");
        return status.Success && (status.Output ?? string.Empty).Contains(Core.Commands.Builtin.MacroCommand.PasswordCharactersMarker, System.StringComparison.Ordinal);
    }

    private async void OnRecordMacroClick(object? sender, RoutedEventArgs e)
    {
        TabSession? tab = _activeTab;
        if (tab == null)
        {
            return;
        }

        CommandResult result;
        if (await IsRecordingMacroAsync(tab))
        {
            // Ronny's rule of 27 December 2026 (ScriptSecret): a password is kept with Windows Data
            // Protection on Windows; anywhere else the user is warned and decides.
            var stop = new CommandArgs().Set("action", "stop");
            if (!Core.Scripting.ScriptSecret.HasWindowsProtection && await PasswordWasTypedAsync(tab))
            {
                bool allow = await ErrorDialogHelper.ShowConfirmDialogAsync(this, "A password was typed",
                    "A password was typed into this recording. On this system it can only be kept in an unsafe way"
                    + " (XOR 127 and base64): anyone who has the script can read it. Keep it that way? If not, the"
                    + " password is left out and the script asks for it each time it runs.",
                    "Keep it, unsafe", "Leave it out", isDanger: true);
                stop.Set("unsafepassword", allow ? "allow" : "refuse");
            }

            result = await GetOrCreateCommandRegistry().ExecuteAsync("MACRO", tab.Session, stop);
            if (result.Success)
            {
                await ErrorDialogHelper.ShowConfirmDialogAsync(this, "Macro saved", "Macro " + result.Output + ".", "OK", "Close");
            }
        }
        else
        {
            string? name = await RetroFrame.Avalonia.Controls.Dialogs.AskTextAsync(this, new RetroFrame.Avalonia.Controls.DialogRequest
            {
                AppName = ErrorDialogHelper.AppName,
                Kind = RetroFrame.Avalonia.Controls.DialogKind.Information,
                Heading = "Record a macro: what you type into this tab is saved as a script",
                Text = "The script's name, a plain file name. Choose the item again to stop and save.",
                Input = string.Empty,
                Buttons = new[] { "Record" },
                Cancel = "Cancel",
            });
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var args = new CommandArgs().Set("action", "start").Set("name", name.Trim());
            if (Core.Scripting.ScriptLibrary.CreateDefault().Exists(name.Trim()))
            {
                if (!await ErrorDialogHelper.ShowConfirmDialogAsync(this, "Replace",
                    "There is already a script " + name.Trim() + ". Record over it?", "Replace", "Cancel", isDanger: true))
                {
                    return;
                }

                args.Set("replace", "true");
            }

            result = await GetOrCreateCommandRegistry().ExecuteAsync("MACRO", tab.Session, args);
        }

        if (!result.Success)
        {
            await ErrorDialogHelper.ShowErrorDialogAsync(this, result.Error ?? "The macro could not be recorded.");
        }

        await RefreshRecordMacroItemAsync();
    }
}
