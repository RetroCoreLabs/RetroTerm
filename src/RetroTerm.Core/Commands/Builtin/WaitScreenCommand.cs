//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Transfer;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// WAITSCREEN - waits until the 3270 tab shows a named host screen, as
/// <see cref="HostScreenRecogniser"/> names it.
/// </summary>
/// <remarks>
/// Ronny's decision, 30 November 2026: this is how a script (and an MCP client) states the screen
/// it expects. The screen names are declared on the parameter (AllowedValues), so the script
/// parser refuses an unknown name at parse time and MCP lists the same names, from one list.
/// A wait that runs out says which screen was showing instead, so the script's log tells what
/// went wrong without a screenshot.
/// </remarks>
public sealed class WaitScreenCommand : ISessionCommand
{
    /// <summary>
    /// The words WAITSCREEN accepts, in the order of <see cref="ScreensByWord"/>.
    /// </summary>
    public static readonly IReadOnlyList<string> ScreenWords = new[]
    {
        "READY", "MORE", "LOGON", "PASSWORD", "ISPF", "RFE", "RPF", "BLANK",
    };

    // The screen each word of ScreenWords stands for, same order.
    private static readonly HostScreen[] ScreensByWord =
    {
        HostScreen.Ready, HostScreen.MoreOutput, HostScreen.Logon, HostScreen.Password,
        HostScreen.Ispf, HostScreen.Rfe, HostScreen.Rpf, HostScreen.Blank,
    };

    public string Name => "WAITSCREEN";
    public string Summary => "Wait until a 3270 tab shows the named host screen (READY, MORE for ***, LOGON, PASSWORD, ISPF, RFE, RPF, BLANK)";
    public string Example => "WAITSCREEN READY timeout=30000   # timeout is in MILLISECONDS: 30000 = 30 s";
    public bool CanTimeOut => true;       // enables ontimeout=label
    public bool RestartableWait => true;  // an on-screen trigger may stop it and start it again
    public string WaitTimeParameter => "timeout";  // a restart keeps the first start's deadline
    public bool ProducesCapture => true;  // into=var stores the screen's name

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("screen", CommandParameterType.String, required: true, defaultValue: null,
            "The screen to wait for: READY (TSO waiting for a command), MORE (TSO's *** prompt), LOGON (the logon panel), PASSWORD (TSO asking for it), ISPF, RFE, RPF or BLANK",
            allowedValues: ScreenWords),
        new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "30000",
            "Give up after this many milliseconds; the failure names the screen that was showing"),
    };

    /// <summary>
    /// The word for a screen, as WAITSCREEN takes it and as its messages say it.
    /// </summary>
    /// <param name="screen">
    /// The screen.
    /// </param>
    /// <returns>
    /// The word, or UNKNOWN for <see cref="HostScreen.Unknown"/>.
    /// </returns>
    public static string WordFor(HostScreen screen)
    {
        for (int i = 0; i < ScreensByWord.Length; i++)
        {
            if (ScreensByWord[i] == screen)
            {
                return ScreenWords[i];
            }
        }

        return "UNKNOWN";
    }

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        string word = args.GetString("screen")!;
        HostScreen wanted = HostScreen.Unknown;
        for (int i = 0; i < ScreenWords.Count; i++)
        {
            if (string.Equals(ScreenWords[i], word, StringComparison.OrdinalIgnoreCase))
            {
                wanted = ScreensByWord[i];
            }
        }

        if (wanted == HostScreen.Unknown)
        {
            // The dispatch-time check refuses this first; kept so the command never waits for nothing.
            return CommandResult.Fail("WAITSCREEN: '" + word + "' is not a screen RetroTerm knows. Use one of " + string.Join(", ", ScreenWords));
        }

        if (session.Emulator is not IStatusLineTerminal || session.Emulator is not IHostFileTransfer)
        {
            return CommandResult.Fail("WAITSCREEN needs an IBM 3270 tab; this tab's terminal (" + session.Emulator.GetType().Name + ") has no host screens to name.");
        }

        HostScreen seen = HostScreen.Unknown;
        var options = new ScreenWaitOptions
        {
            // Runs on the session pump each time the display changes.
            Condition = () =>
            {
                seen = RecogniseOnSessionThread(session);
                return seen == wanted;
            },
            TimeoutMs = args.GetInt("timeout", 30_000),
        };

        ScreenWaitResult result = await session.WaitForScreenAsync(options, cancellationToken).ConfigureAwait(false);

        CommandResult outcome;
        if (result.Matched)
        {
            outcome = CommandResult.Ok(result.Screen.Text);
            outcome.CaptureValue = ScreenWords[IndexOf(wanted)];
        }
        else if (result.Disconnected)
        {
            outcome = CommandResult.Fail("Connection lost while waiting for the " + ScreenWords[IndexOf(wanted)] + " screen", result.Screen.Text);
            outcome.ConnectionLost = true;
        }
        else
        {
            outcome = CommandResult.Fail(
                "Timeout after " + (int)result.Elapsed.TotalMilliseconds + " ms waiting for the " + ScreenWords[IndexOf(wanted)]
                + " screen; the screen showing is " + WordFor(seen) + ".",
                result.Screen.Text);
            outcome.TimedOut = true; // lets scripts branch with ontimeout=label
        }

        outcome.Elapsed = result.Elapsed;
        return outcome;
    }

    /// <summary>
    /// Names the screen the tab shows now. MUST run on the session pump: it reads the buffer.
    /// </summary>
    /// <param name="session">
    /// A session whose emulator is a 3270 (an <see cref="IStatusLineTerminal"/>).
    /// </param>
    /// <returns>
    /// The screen's name.
    /// </returns>
    private static HostScreen RecogniseOnSessionThread(TerminalSession session)
    {
        TerminalBuffer buffer = session.Emulator.GetBuffer();

        // The status line (the 3270's line 25) and the rows below it are the terminal's, not the
        // host's: its "X SYSTEM" or clock must not count as a line of text.
        int count = buffer.Height;
        if (session.Emulator is IStatusLineTerminal status && status.StatusRow >= 0 && status.StatusRow < count)
        {
            count = status.StatusRow;
        }

        var rows = new string[count];
        for (int r = 0; r < count; r++)
        {
            rows[r] = ScreenReader.GetRowText(buffer, r, stripTrailing: false);
        }

        return HostScreenRecogniser.Recognise(rows, session.Emulator.GetCursor().Row);
    }

    private static int IndexOf(HostScreen screen)
    {
        for (int i = 0; i < ScreensByWord.Length; i++)
        {
            if (ScreensByWord[i] == screen)
            {
                return i;
            }
        }

        return -1;
    }
}
