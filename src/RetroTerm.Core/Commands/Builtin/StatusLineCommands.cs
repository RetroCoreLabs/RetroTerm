//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// STATUSLINE — the status line (the 3270's line 25) and whether the keyboard is locked.
/// </summary>
public sealed class StatusLineCommand : ISessionCommand
{
    public string Name => "STATUSLINE";
    public string Summary => "Read the status line: the 3270's line 25 with the keyboard lock, or the line a VT host writes";
    public string Example => "STATUSLINE";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = System.Array.Empty<CommandParameter>();

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not IStatusLineTerminal terminal)
        {
            // A stream terminal's status line is the one the host writes into (DEC DECSSDT).
            string hostLine = await session.RunOnSessionThreadAsync(() => session.Emulator.StatusLineText).ConfigureAwait(false);
            return CommandResult.Ok(hostLine);
        }

        (string line, string? reason) = await session.RunOnSessionThreadAsync(() => (terminal.DrawnStatusLine, terminal.KeyboardLockReason)).ConfigureAwait(false);

        // Line 25 is IBM's layout (RetroIO StatusLine3270, SY27-2512-6 figures 2-4 to 2-12): IBM's
        // letters and one stand-in character per picture, which reads as symbols, not words. So
        // the keyboard state is also named in words, from the emulator's state, never parsed back
        // out of line 25; and the cursor (and LU name), which IBM's line 25 does not show, come
        // from the window status bar text. MCP and scripts both run this command, so one rule.
        // The keyboard line stays last: scripts look for "keyboard: unlocked" at the end.
        string text = line.TrimEnd();
        if (session.Emulator is IWindowStatusTerminal window && window.WindowStatusText is { Length: > 0 } status)
        {
            text += "\nstatus bar: " + status;
        }

        return CommandResult.Ok(text + "\nkeyboard: " + (reason == null ? "unlocked" : "locked, " + reason));
    }
}

/// <summary>
/// FIELDS — every field on a 3270 screen: where it is, how long, what kind, its colour and text.
/// </summary>
public sealed class FieldsCommand : ISessionCommand
{
    public string Name => "FIELDS";
    public string Summary => "List the 3270 screen's fields: position, length, protected/input, numeric, hidden, bright, modified, colour and text (hidden fields never show their text)";
    public string Example => "FIELDS";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = System.Array.Empty<CommandParameter>();

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not IFieldScreen screen)
        {
            return CommandResult.Fail("this tab's terminal (" + session.Emulator.GetType().Name + ") has no fields");
        }

        string fields = await session.RunOnSessionThreadAsync(() => screen.DescribeFields()).ConfigureAwait(false);
        return CommandResult.Ok(fields);
    }
}

/// <summary>
/// SETFIELD — replace the text of one 3270 input field, numbered as FIELDS numbers them.
/// </summary>
public sealed class SetFieldCommand : ISessionCommand
{
    public string Name => "SETFIELD";
    public bool TypesIntoTheTab => true;
    public string Summary => "Put text into a 3270 input field by its FIELDS number (the field is emptied first; nothing is sent until a key like IBM.ENTER)";
    public string Example => "SETFIELD 2 HERC01";

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("field", CommandParameterType.Int, required: true, defaultValue: null,
            "The field number, as FIELDS lists it (from 1)"),
        new CommandParameter("text", CommandParameterType.String, required: true, defaultValue: null,
            "The text to type into it"),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not IFieldScreen screen)
        {
            return CommandResult.Fail("this tab's terminal (" + session.Emulator.GetType().Name + ") has no fields");
        }

        int number = args.GetInt("field", 0);
        string text = args.GetString("text") ?? string.Empty;
        string? problem = await session.RunOnSessionThreadAsync(() => screen.FillField(number, text)).ConfigureAwait(false);
        return problem == null ? CommandResult.Ok("field " + number + " set") : CommandResult.Fail(problem + " — nothing was changed after that");
    }
}

/// <summary>
/// CURSOR — move the 3270 cursor to a row and column.
/// </summary>
public sealed class CursorCommand : ISessionCommand
{
    public string Name => "CURSOR";
    public bool TypesIntoTheTab => true;
    public string Summary => "Move the 3270 cursor to a row and column (counted from 1)";
    public string Example => "CURSOR 10 20";

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("row", CommandParameterType.Int, required: true, defaultValue: null, "Row, from 1"),
        new CommandParameter("col", CommandParameterType.Int, required: true, defaultValue: null, "Column, from 1"),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not IFieldScreen screen)
        {
            return CommandResult.Fail("this tab's terminal (" + session.Emulator.GetType().Name + ") has no 3270 cursor to move");
        }

        int row = args.GetInt("row", 0);
        int col = args.GetInt("col", 0);
        string? problem = await session.RunOnSessionThreadAsync(() => screen.MoveCursorTo(row, col)).ConfigureAwait(false);
        return problem == null ? CommandResult.Ok("cursor at row " + row + " column " + col) : CommandResult.Fail(problem);
    }
}

/// <summary>
/// WAITUNLOCK — wait until the host unlocks the keyboard: the 3270 way of knowing it answered.
/// </summary>
/// <remarks>
/// A 3270 host answers an Enter with a Write that restores the keyboard (GA23-0059-4 p. 3-3, WCC
/// bit 6). Waiting on the text is not enough: the screen can be drawn in several records and the
/// keyboard only unlocks on the last. An operator-error lock (typing on a protected field) is never
/// lifted by the host; it needs Reset, so the wait reports it at once instead of timing out.
/// </remarks>
public sealed class WaitUnlockCommand : ISessionCommand
{
    public string Name => "WAITUNLOCK";
    public string Summary => "Wait until the host unlocks the 3270 keyboard (it has answered)";
    public string Example => "WAITUNLOCK 10000   # give up after 10 s";
    public bool CanTimeOut => true;
    public bool RestartableWait => true;  // an on-screen trigger may stop it and start it again
    public string WaitTimeParameter => "timeout";  // a restart keeps the first start's deadline

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "30000",
            "Give up after this many milliseconds"),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not IStatusLineTerminal terminal)
        {
            return CommandResult.Fail("this tab's terminal (" + session.Emulator.GetType().Name + ") has no keyboard lock to wait for");
        }

        int timeoutMs = args.GetInt("timeout", 30_000);
        var clock = Stopwatch.StartNew();
        while (true)
        {
            string? reason = await session.RunOnSessionThreadAsync(() => terminal.KeyboardLockReason).ConfigureAwait(false);
            if (reason == null)
            {
                CommandResult ok = CommandResult.Ok("keyboard unlocked");
                ok.Elapsed = clock.Elapsed;
                return ok;
            }

            if (Ibm3270LockReasons.OnlyResetClears(reason))
            {
                return CommandResult.Fail("the keyboard is locked (" + reason + "), which only Reset clears (SENDKEY IBM.RESET)");
            }

            if (!session.IsConnected)
            {
                CommandResult lost = CommandResult.Fail("Connection lost while waiting");
                lost.ConnectionLost = true;
                return lost;
            }

            if (clock.ElapsedMilliseconds >= timeoutMs)
            {
                CommandResult late = CommandResult.Fail("the keyboard was still locked (" + reason + ") after " + timeoutMs + " ms");
                late.TimedOut = true;
                late.Elapsed = clock.Elapsed;
                return late;
            }

            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>
/// The lock reasons an <see cref="IStatusLineTerminal"/> reports, shared so the command can tell
/// a lock the host will lift from one only Reset lifts.
/// </summary>
public static class Ibm3270LockReasons
{
    /// <summary>
    /// The keyboard waits for the host after an attention key (X and the clock on line 25).
    /// </summary>
    public const string WaitingForHost = "waiting for the host";

    /// <summary>
    /// The host wrote without restoring the keyboard (X SYSTEM on line 25).
    /// </summary>
    public const string SystemLock = "System Lock";

    /// <summary>
    /// The operator did something not allowed (X, then the operator between two arrows on line 25,
    /// Go Elsewhere); Reset clears it.
    /// </summary>
    public const string OperatorError = "operator error";

    /// <summary>
    /// PWAIT: this partition sent to the host and waits for its answer, while there is more than
    /// one partition (X, a clock between two arrows; GA23-0059-4 p. 3-20). The host lifts it; the
    /// jump key leads to another partition, where typing is allowed.
    /// </summary>
    public const string PartitionWait = "this partition is waiting for the host";

    /// <summary>
    /// The host refused a trigger field (GA23-0059-4 p. 4-24, the invalid-field condition); Reset
    /// clears it.
    /// </summary>
    public const string InvalidField = "invalid field, the host refused it";

    /// <summary>
    /// Keys typed while the host checked a trigger field filled the queue (GA23-0059-4 p. 4-25
    /// note 4); Reset clears it.
    /// </summary>
    public const string KeystrokeQueueFull = "keystroke queue full";

    /// <summary>
    /// True for a lock only Reset clears, never the host: an operator error, an invalid field or
    /// a full keystroke queue (RetroIO's KeyboardLock remarks for each).
    /// </summary>
    /// <param name="reason">
    /// The reason as <see cref="IStatusLineTerminal.KeyboardLockReason"/> gives it.
    /// </param>
    /// <returns>
    /// True when waiting for the host cannot end it.
    /// </returns>
    public static bool OnlyResetClears(string? reason) =>
        reason == OperatorError || reason == InvalidField || reason == KeystrokeQueueFull;
}
