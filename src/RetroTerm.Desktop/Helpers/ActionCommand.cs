//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroTerm - Terminal emulator for retro computers
//

using System;

namespace RetroTerm.Desktop.Helpers;

/// <summary>
/// An ICommand that runs one action and can always run: for RetroFrame parts that take a command,
/// such as the Settings tab's Save and Cancel buttons and a side panel row's StartCommand.
/// </summary>
internal sealed class ActionCommand : System.Windows.Input.ICommand
{
    private readonly Action _run;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActionCommand"/> class.
    /// </summary>
    /// <param name="run">
    /// What the command does.
    /// </param>
    public ActionCommand(Action run) => _run = run;

    /// <summary>
    /// Never raised: the command can always run.
    /// </summary>
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => true;

    /// <inheritdoc/>
    public void Execute(object? parameter) => _run();
}
