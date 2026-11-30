//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Transfer;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// HOSTSEND and HOSTRECEIVE: one file to or from an IBM host with IND$FILE, the program on TSO
/// that moves files over the 3270 screen connection itself (docs/spec/IBM3270/IND-FILE-TRANSFER.md).
/// </summary>
/// <remarks>
/// <para>
/// The command types "IND$FILE PUT name ..." or "IND$FILE GET name ..." into the input field and
/// presses Enter, the way x3270's Transfer() does, so TSO must be at READY (not in ISPF: guide 08
/// common problems, "IND$FILE does nothing"). It ends on the host's closing message: TRANS03 or
/// TRANS04 is success, anything else is the error to show (section 3.13).
/// </para>
/// <para>
/// ASCII mode adds ASCII and CRLF to the host command; the host translates and adds the line
/// ends (section 2.4 and 6.1). The PC's own side of the line ends is HostTextLineEnds: CR LF on
/// the way up, this computer's line end on the way down. Binary mode adds nothing and moves the
/// bytes unchanged.
/// </para>
/// </remarks>
public static class HostFileTransfer
{
    /// <summary>
    /// The host command for one transfer.
    /// </summary>
    /// <param name="upload">
    /// True for PUT, false for GET.
    /// </param>
    /// <param name="dataSet">
    /// The host data set, as TSO takes it: without quotes the user id goes in front.
    /// </param>
    /// <param name="mode">
    /// "ascii" or "binary".
    /// </param>
    /// <param name="options">
    /// More host options typed after the mode, for example "RECFM(F) LRECL(80)"; may be empty.
    /// </param>
    /// <returns>
    /// The command, for example "IND$FILE PUT HELLO.TEXT ASCII CRLF".
    /// </returns>
    public static string Command(bool upload, string dataSet, string mode, string options)
    {
        return Command(HostFileTransferHost.Tso, upload, dataSet, mode, options);
    }

    /// <summary>
    /// The host command for one transfer, written the way the host type takes it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TSO: "IND$FILE PUT name ASCII CRLF RECFM(F) ...", options straight after the name. Binary
    /// writes no word: "Binary data is assumed by other hosts when you do not specify the ASCII
    /// option" (FTTERM p.4-52, BINARY). Measured on TK5.
    /// </para>
    /// <para>
    /// VM/CMS: "IND$FILE PUT fn ft fm (ASCII CRLF RECFM F LRECL 80", the options after an opening
    /// bracket with no closing one (FTTERM p.4-42: "fn ft fm (options"), the values after a blank
    /// (FTTERM p.4-56 LRECL and p.4-59 RECFM). Binary again writes no word (p.4-52), and with no
    /// options at all no bracket is written either. Not tried on a host.
    /// </para>
    /// <para>
    /// CICS: "IND$FILE PUT name (ASCII CRLF" or "(BINARY NOCRLF". FTTERM gives only its own SEND
    /// and RECEIVE forms for CICS ("fn (options", p.4-46), and no IBM manual held here gives the
    /// IND$FILE command for CICS, so the reference for the command is x3270's Common/ft.c,
    /// function ft_go: for a host other than TSO it writes "(" after the name, and for CICS it
    /// writes BINARY when the transfer is not ASCII and NOCRLF when it is not CRLF. That agrees
    /// with FTTERM: on CICS ASCII is the default and "BINARY ... is valid for CICS and IWS only"
    /// (p.4-52), BINARY implies NOCRLF (p.4-52) and NOCRLF is CICS only (p.4-56). Not tried on a
    /// host.
    /// </para>
    /// </remarks>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <param name="upload">
    /// True for PUT, false for GET.
    /// </param>
    /// <param name="name">
    /// The host file, already checked by <see cref="CheckHostFileName"/>.
    /// </param>
    /// <param name="mode">
    /// "ascii" or "binary".
    /// </param>
    /// <param name="options">
    /// More host options, already written the host's way; may be empty.
    /// </param>
    /// <returns>
    /// The command.
    /// </returns>
    public static string Command(HostFileTransferHost host, bool upload, string name, string mode, string options)
    {
        string command = "IND$FILE " + (upload ? "PUT " : "GET ") + name;
        bool ascii = mode == "ascii";
        if (host == HostFileTransferHost.Tso)
        {
            if (ascii)
            {
                command += " ASCII CRLF";
            }

            return options.Length > 0 ? command + " " + options : command;
        }

        if (host == HostFileTransferHost.Cics)
        {
            command += ascii ? " (ASCII CRLF" : " (BINARY NOCRLF";
            return options.Length > 0 ? command + " " + options : command;
        }

        // VM/CMS.
        if (ascii)
        {
            command += " (ASCII CRLF";
            return options.Length > 0 ? command + " " + options : command;
        }

        return options.Length > 0 ? command + " (" + options : command;
    }

    /// <summary>
    /// The kind of host a session's connection says IND$FILE runs on
    /// (IHostFileTransferSettings.HostType); TSO for a terminal that has no such setting.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <returns>
    /// The host type.
    /// </returns>
    public static HostFileTransferHost HostOf(TerminalSession session)
    {
        return session.Emulator is IHostFileTransferSettings settings ? settings.HostType : HostFileTransferHost.Tso;
    }

    /// <summary>
    /// Checks the mode parameter.
    /// </summary>
    /// <param name="mode">
    /// The mode as given.
    /// </param>
    /// <returns>
    /// "ascii" or "binary", or null when it is neither.
    /// </returns>
    public static string? Mode(string? mode)
    {
        string m = (mode ?? "ascii").Trim().ToLowerInvariant();
        return m == "ascii" || m == "binary" ? m : null;
    }

    /// <summary>
    /// Starts the transfer on the session thread and waits for the host's closing message.
    /// </summary>
    /// <param name="session">
    /// The session whose terminal does the transfer.
    /// </param>
    /// <param name="upload">
    /// True to send the file.
    /// </param>
    /// <param name="file">
    /// The open file. Closed here when the transfer ends, also after a timeout (then later, when
    /// the host's message comes), because the host may still be using it.
    /// </param>
    /// <param name="command">
    /// The host command.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the wait.
    /// </param>
    /// <returns>
    /// Null and the host's message on success; otherwise the reason.
    /// </returns>
    public static Task<(bool Success, string Message, bool TimedOut)> RunAsync(TerminalSession session, bool upload, Stream file, string command, int timeoutMs, CancellationToken cancellationToken)
    {
        return RunAsync(session, upload, file, command, timeoutMs, cancellationToken, null);
    }

    // RunAsync with a callback run on the session thread once the transfer has ended and the
    // file is closed, also when that is long after a timeout: ReceiveFileAsync deletes its .part
    // file there.
    private static async Task<(bool Success, string Message, bool TimedOut)> RunAsync(TerminalSession session, bool upload, Stream file, string command, int timeoutMs, CancellationToken cancellationToken, Action? afterFileClosed)
    {
        if (session.Emulator is not IHostFileTransfer terminal)
        {
            file.Dispose();
            afterFileClosed?.Invoke();
            return (false, "this tab's terminal (" + session.Emulator.GetType().Name + ") has no host file transfer", false);
        }

        // The tab belongs to the transfer from here until the host's message (or the end of
        // the connection): nothing else may type into it (TerminalSession.IsHostFileTransferRunning).
        if (!session.BeginHostFileTransfer())
        {
            file.Dispose();
            afterFileClosed?.Invoke();
            return (false, TerminalSession.HostFileTransferRunningMessage, false);
        }

        var done = new TaskCompletionSource<(bool, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        HostFileTransferFinished? onFinished = null;
        Action<long> onProgress = session.ReportHostFileTransferProgress;
        onFinished = (success, message) =>
        {
            terminal.HostFileTransferFinished -= onFinished;
            terminal.HostFileTransferProgress -= onProgress;
            file.Dispose();
            afterFileClosed?.Invoke();
            session.EndHostFileTransfer();
            done.TrySetResult((success, message));
        };

        string? refused = await session.RunOnSessionThreadAsync(() =>
        {
            terminal.HostFileTransferFinished += onFinished;
            terminal.HostFileTransferProgress += onProgress;
            string? problem = terminal.StartHostFileTransfer(upload, file, command);
            if (problem != null)
            {
                terminal.HostFileTransferFinished -= onFinished;
                terminal.HostFileTransferProgress -= onProgress;
            }

            return problem;
        }).ConfigureAwait(false);

        if (refused != null)
        {
            file.Dispose();
            afterFileClosed?.Invoke();
            session.EndHostFileTransfer();
            return (false, refused, false);
        }

        Task finished = done.Task;
        Task late = session.TransferTimeout(timeoutMs, cancellationToken);
        if (await Task.WhenAny(finished, late).ConfigureAwait(false) != finished)
        {
            // Not started yet: give up cleanly. Started: the host's message still ends it, and
            // the file is closed then.
            await session.RunOnSessionThreadAsync(() => terminal.CancelHostFileTransfer()).ConfigureAwait(false);
            if (!done.Task.IsCompleted)
            {
                return (false, "the host had not finished the transfer after " + timeoutMs + " ms (" + session.HostFileTransferBytes + " bytes had moved)", true);
            }
        }

        (bool ok, string text) = await done.Task.ConfigureAwait(false);
        return (ok, text, false);
    }

    /// <summary>
    /// How long a transfer waits for the host's closing message unless told otherwise: the
    /// default of HOSTSEND and HOSTRECEIVE, and what the IBM Host Files window uses.
    /// </summary>
    public const int DefaultTimeoutMs = 120_000;

    /// <summary>
    /// What the IBM Host Files window says when the terminal is not at TSO's READY prompt.
    /// </summary>
    public const string NotAtReadyMessage = "Go to the READY prompt first (press F3 until you see READY), then try again.";

    /// <summary>
    /// What a VM/CMS transfer says when the screen is not at the CMS ready message.
    /// </summary>
    public const string CmsNotReadyMessage = "Go to the CMS ready message first: R; must be the last thing on the screen (on a blank screen press Enter, on HOLDING press Clear), then try again.";

    /// <summary>
    /// What a CICS transfer says when the screen is not cleared.
    /// </summary>
    public const string CicsNotReadyMessage = "Press Clear first: CICS takes a file transfer only on a cleared screen. Then try again.";

    /// <summary>
    /// What a transfer says when the screen is not ready for the host type.
    /// </summary>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <returns>
    /// The sentence.
    /// </returns>
    public static string NotAtReadyMessageFor(HostFileTransferHost host)
    {
        return host == HostFileTransferHost.Cms ? CmsNotReadyMessage : host == HostFileTransferHost.Cics ? CicsNotReadyMessage : NotAtReadyMessage;
    }

    // How long the window's flows wait for TSO's READY after a transfer, and for the host's
    // answer to the Clear pressed then.
    // TK5 answered at once when measured on 23 November 2026; this is only a deadline.
    private const int ClearAnswerTimeoutMs = 10_000;

    /// <summary>
    /// Whether a screen is TSO waiting for a command at READY, so that typing an IND$FILE command
    /// there runs it and damages nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two screens count, both measured on TK5 on 23 November 2026:
    /// </para>
    /// <para>
    /// 1. READY: the last line with anything on it, above the cursor's row, reads READY. TSO
    /// writes READY on one line and puts the cursor at the start of the next (after F3 from ISPF:
    /// READY on row 0, cursor on row 1, column 0). Text the user has typed on the cursor's row
    /// does not matter: the transfer empties that field before it types (Ibm3270Emulator,
    /// StartHostFileTransfer).
    /// </para>
    /// <para>
    /// 2. A blank screen: what TSO shows after Clear at READY (cursor at row 0, column 0, nothing
    /// written). TSO is still at READY then, and the guide 08 live test types IND$FILE on exactly
    /// that screen (Scenario08FileTransferTests). The window presses Clear after every transfer,
    /// so without this the second transfer would be refused.
    /// </para>
    /// <para>
    /// In both cases the keyboard must be unlocked: locked, the host is still busy or the user
    /// made an error that only Reset clears. ISPF and other full-screen programs never show READY
    /// last above the cursor, and they repaint themselves after Clear, so they are refused.
    /// </para>
    /// </remarks>
    /// <param name="rows">
    /// The host's rows, top first, without the status line.
    /// </param>
    /// <param name="cursorRow">
    /// The cursor's row, counted from 0.
    /// </param>
    /// <param name="keyboardLocked">
    /// True when the keyboard is locked.
    /// </param>
    /// <returns>
    /// True when an IND$FILE command may be typed.
    /// </returns>
    public static bool IsAtReady(IReadOnlyList<string> rows, int cursorRow, bool keyboardLocked)
    {
        return IsAtReady(rows, cursorRow, keyboardLocked, acceptBlank: true);
    }

    /// <summary>
    /// Whether a screen is ready for an IND$FILE command on the given kind of host.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TSO: <see cref="IsAtReady(IReadOnlyList{string}, int, bool)"/>, measured on TK5.
    /// </para>
    /// <para>
    /// VM/CMS: "make sure that the CMS ready message is the last thing on the screen: R; (other
    /// data)" (FTTERM p.4-41). So the last line with text above the cursor's row must start with
    /// "R;". The same page says a blank screen is NOT ready ("If the screen is blank, press the
    /// Enter key until RUNNING appears"), so a blank screen is refused here. Only the short form
    /// "R;" is taken, because it is the only one the manual shows. Built from the manual alone:
    /// where a real CMS screen puts its last line and the cursor has not been measured (the
    /// VM/370 test host item in docs\PLAN.md).
    /// </para>
    /// <para>
    /// CICS: "After you log on to the CICS or IWS host or finish with a host transaction, clear
    /// the screen by pressing the PC equivalent to the CLEAR key ... The CICS or IWS host is now
    /// ready for file transfers" (FTTERM p.4-46). So only a blank screen is ready. Not measured.
    /// </para>
    /// <para>
    /// On every host the keyboard must be unlocked.
    /// </para>
    /// </remarks>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <param name="rows">
    /// The host's rows, top first, without the status line.
    /// </param>
    /// <param name="cursorRow">
    /// The cursor's row, counted from 0.
    /// </param>
    /// <param name="keyboardLocked">
    /// True when the keyboard is locked.
    /// </param>
    /// <returns>
    /// True when an IND$FILE command may be typed.
    /// </returns>
    public static bool IsAtReady(HostFileTransferHost host, IReadOnlyList<string> rows, int cursorRow, bool keyboardLocked)
    {
        return IsAtReady(host, rows, cursorRow, keyboardLocked, acceptBlank: true);
    }

    // The per-host rule. acceptBlank false is the check after a transfer on TSO (see below); it
    // changes nothing for CMS, where blank is never ready, nor for CICS, which is not checked
    // that way after a transfer (AtReadyAsync).
    private static bool IsAtReady(HostFileTransferHost host, IReadOnlyList<string> rows, int cursorRow, bool keyboardLocked, bool acceptBlank)
    {
        if (host == HostFileTransferHost.Tso)
        {
            return IsAtReady(rows, cursorRow, keyboardLocked, acceptBlank);
        }

        if (keyboardLocked)
        {
            return false;
        }

        if (host == HostFileTransferHost.Cics)
        {
            for (int r = 0; r < rows.Count; r++)
            {
                if (rows[r].Trim().Length > 0)
                {
                    return false;
                }
            }

            return true;
        }

        // VM/CMS: the last line with text above the cursor starts with the ready message.
        int last = cursorRow > rows.Count ? rows.Count : cursorRow;
        for (int r = last - 1; r >= 0; r--)
        {
            string line = rows[r].Trim();
            if (line.Length > 0)
            {
                return line.StartsWith("R;", StringComparison.Ordinal);
            }
        }

        return false;
    }

    // acceptBlank false: only a screen that shows READY. That is what ends a transfer: TK5
    // erases the screen when the transfer starts (its first record is an Erase/Write with
    // nothing in it) and writes READY after the TRANS message, so in between the screen is
    // blank and the keyboard unlocked, and a blank screen there does NOT mean TSO is back.
    private static bool IsAtReady(IReadOnlyList<string> rows, int cursorRow, bool keyboardLocked, bool acceptBlank)
    {
        if (keyboardLocked)
        {
            return false;
        }

        bool blank = true;
        for (int r = 0; r < rows.Count; r++)
        {
            if (rows[r].Trim().Length > 0)
            {
                blank = false;
                break;
            }
        }

        if (blank)
        {
            return acceptBlank;
        }

        int last = cursorRow > rows.Count ? rows.Count : cursorRow;
        for (int r = last - 1; r >= 0; r--)
        {
            string line = rows[r].Trim();
            if (line.Length > 0)
            {
                return line == "READY";
            }
        }

        return false;
    }

    /// <summary>
    /// Reads the session's screen and keyboard on the session thread and applies
    /// <see cref="IsAtReady(IReadOnlyList{string}, int, bool)"/>.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <returns>
    /// True when the terminal is a 3270 at TSO's READY prompt.
    /// </returns>
    public static Task<bool> IsAtReadyAsync(TerminalSession session)
    {
        return IsAtReadyAsync(session, HostOf(session), acceptBlank: true);
    }

    /// <summary>
    /// Reads the session's screen and keyboard and applies
    /// <see cref="IsAtReady(HostFileTransferHost, IReadOnlyList{string}, int, bool)"/>.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <returns>
    /// True when the terminal is a 3270 ready for an IND$FILE command on that host.
    /// </returns>
    public static Task<bool> IsAtReadyAsync(TerminalSession session, HostFileTransferHost host)
    {
        return IsAtReadyAsync(session, host, acceptBlank: true);
    }

    /// <summary>
    /// The one check every surface makes before an IND$FILE command is typed: the IBM Host Files
    /// window, HOSTSEND and HOSTRECEIVE in a script, and the same two over MCP.
    /// </summary>
    /// <remarks>
    /// Until 28 November 2026 only the window checked; HOSTSEND and HOSTRECEIVE typed IND$FILE
    /// into whatever screen was there, an ISPF panel included, where it is a wrong command at
    /// best (guide 08, common problems, "IND$FILE does nothing").
    /// </remarks>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <returns>
    /// Null when an IND$FILE command may be typed now; otherwise the plain reason:
    /// <see cref="NotAtReadyMessage"/>, a locked keyboard, or a terminal that has no host file
    /// transfer.
    /// </returns>
    public static Task<string?> CheckReadyAsync(TerminalSession session)
    {
        return CheckReadyAsync(session, HostOf(session));
    }

    /// <summary>
    /// <see cref="CheckReadyAsync(TerminalSession)"/> for a given kind of host, for a transfer
    /// whose host type was chosen in a window or given as an argument.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <returns>
    /// Null when an IND$FILE command may be typed now; otherwise the plain reason.
    /// </returns>
    public static async Task<string?> CheckReadyAsync(TerminalSession session, HostFileTransferHost host)
    {
        if (session.Emulator is not IHostFileTransfer)
        {
            return "This tab's terminal (" + session.Emulator.GetType().Name + ") has no host file transfer; it needs an IBM 3270 tab.";
        }

        (bool ready, string? lockReason, HostScreen screen) = await ReadyStateAsync(session, host, acceptBlank: true).ConfigureAwait(false);
        if (ready)
        {
            return null;
        }

        if (lockReason != null)
        {
            return "The keyboard is locked (" + lockReason + "). Wait for the host, or press Reset, then try again.";
        }

        // A screen RetroTerm cannot name stops the command with its own message (docs\PLAN.md,
        // "Unknown state stops script and MCP host commands", 30 November 2026). A screen it can
        // name but that is not READY keeps the advice to go to READY. The recogniser knows only
        // TSO's screens (TK5), so on CMS and CICS the advice for that host is given instead.
        if (host != HostFileTransferHost.Tso)
        {
            return NotAtReadyMessageFor(host);
        }

        return screen == HostScreen.Unknown ? UnknownScreenMessage : NotAtReadyMessage;
    }

    /// <summary>
    /// What a host command says when RetroTerm does not recognise the screen
    /// (<see cref="HostScreen.Unknown"/>).
    /// </summary>
    public const string UnknownScreenMessage = "RetroTerm does not recognise this screen, so it typed nothing. Go to the READY prompt (press F3 until you see READY), then try again.";

    private static async Task<bool> IsAtReadyAsync(TerminalSession session, HostFileTransferHost host, bool acceptBlank)
    {
        (bool ready, _, _) = await ReadyStateAsync(session, host, acceptBlank).ConfigureAwait(false);
        return ready;
    }

    // Whether the screen is at READY, the keyboard lock's reason when it is locked, and what the
    // screen is (HostScreenRecogniser).
    private static async Task<(bool Ready, string? LockReason, HostScreen Screen)> ReadyStateAsync(TerminalSession session, HostFileTransferHost host, bool acceptBlank)
    {
        if (session.Emulator is not IHostFileTransfer || session.Emulator is not IStatusLineTerminal terminal)
        {
            return (false, null, HostScreen.Unknown);
        }

        ScreenSnapshot snapshot = await session.ReadScreenAsync(stripTrailingBlanks: false).ConfigureAwait(false);
        (string? lockReason, int statusRow) = await session.RunOnSessionThreadAsync(() =>
            (terminal.KeyboardLockReason, session.Emulator is IRuledRowTerminal ruled ? ruled.RuleAboveRow : -1)).ConfigureAwait(false);
        bool locked = lockReason != null;

        // The status line (the 3270's line 25) is in the buffer below the host's rows; it is not
        // the host's, and its "X SYSTEM" or clock must not count as a line of text.
        string[] all = snapshot.Text.Split('\n');
        int count = statusRow >= 0 && statusRow < all.Length ? statusRow : all.Length;
        var rows = new List<string>(count);
        for (int r = 0; r < count; r++)
        {
            rows.Add(all[r]);
        }

        return (IsAtReady(host, rows, snapshot.CursorRow, locked, acceptBlank), lockReason, HostScreenRecogniser.Recognise(rows, snapshot.CursorRow));
    }

    /// <summary>
    /// The one rule, on every surface, for a transfer that could replace something.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Download: a PC file already at the path would be replaced. That can be seen, so only then
    /// is consent needed.
    /// </para>
    /// <para>
    /// Upload: IND$FILE PUT replaces a data set or member that is already on the host (APPEND
    /// adds to it instead; IND-FILE-TRANSFER.md section 2.1). Whether one is there cannot be
    /// told beforehand without guessing: the obvious way, LISTDS at READY, has not been measured
    /// on TK5 for a member or for a data set that is missing (its output and paging are an open
    /// research item in docs\PLAN.md), so a reading of it would be a guess. So every upload
    /// without APPEND needs consent: the window asks each time, a script or MCP says
    /// overwrite=yes.
    /// </para>
    /// <para>
    /// Built 28 November 2026; until then an upload replaced a data set and HOSTRECEIVE a PC
    /// file without a word.
    /// </para>
    /// </remarks>
    /// <param name="upload">
    /// True for PUT.
    /// </param>
    /// <param name="dataSet">
    /// The host data set.
    /// </param>
    /// <param name="path">
    /// The PC file.
    /// </param>
    /// <param name="options">
    /// The other IND$FILE options, which may hold APPEND.
    /// </param>
    /// <returns>
    /// Null when nothing can be replaced; otherwise what would be, in a sentence for the
    /// window's question.
    /// </returns>
    public static string? WhatWouldBeReplaced(bool upload, string dataSet, string path, string options)
    {
        if (upload)
        {
            return HasOption(options, "APPEND")
                ? null
                : "Sending to " + dataSet + " replaces it if it is already on the host. RetroTerm cannot check that first.";
        }

        return File.Exists(path) ? "The PC file " + path + " is already there and would be replaced." : null;
    }

    /// <summary>
    /// What a script or MCP is told when a transfer could replace something and overwrite=yes
    /// was not given.
    /// </summary>
    /// <param name="replaced">
    /// What <see cref="WhatWouldBeReplaced"/> said.
    /// </param>
    /// <returns>
    /// The refusal.
    /// </returns>
    public static string OverwriteRefusal(string replaced)
    {
        return replaced + " Nothing was sent. Give overwrite=yes to go ahead.";
    }

    /// <summary>
    /// The words HOSTRECEIVE's exists argument takes: what to do with a PC file that is already
    /// at the path.
    /// </summary>
    public static readonly IReadOnlyList<string> ExistsChoices = new[] { "replace", "append", "refuse" };

    /// <summary>
    /// The one rule, for script, MCP and window alike, for a download whose PC file may already be
    /// there: replace it, append to it, or refuse (Ronny's decision of 30 November 2026).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The choice comes from exists=replace, exists=append or exists=refuse. The older ways to say
    /// it still mean the same: overwrite=yes is replace, and APPEND in the options is append (bug
    /// B3 in docs\WEB3270-FILE-TRANSFER-OPTIONS.md: until 30 November 2026 APPEND went to the host
    /// and the PC file was replaced anyway). Two ways that disagree are refused.
    /// </para>
    /// <para>
    /// When the file is there and nothing says what to do, the transfer is refused with a plain
    /// message; nothing is typed. When it is not there, append and replace both just write it.
    /// </para>
    /// </remarks>
    /// <param name="path">
    /// The PC file.
    /// </param>
    /// <param name="exists">
    /// replace, append, refuse, or null when not given.
    /// </param>
    /// <param name="overwrite">
    /// True when overwrite=yes was given.
    /// </param>
    /// <param name="options">
    /// The other IND$FILE options, which may hold APPEND.
    /// </param>
    /// <param name="choice">
    /// What to do with the file once the transfer is complete.
    /// </param>
    /// <returns>
    /// Null when the download may go ahead; otherwise why not.
    /// </returns>
    public static string? ExistingPcFileChoice(string path, string? exists, bool overwrite, string options, out ExistingPcFile choice)
    {
        choice = ExistingPcFile.Replace;
        ExistingPcFile? said = null;
        if (exists != null)
        {
            string word = exists.Trim().ToLowerInvariant();
            said = word == "replace" ? ExistingPcFile.Replace : word == "append" ? ExistingPcFile.Append : word == "refuse" ? ExistingPcFile.Refuse : (ExistingPcFile?)null;
            if (said == null)
            {
                return "exists must be replace, append or refuse, not '" + exists + "'.";
            }
        }

        if (overwrite)
        {
            if (said != null && said != ExistingPcFile.Replace)
            {
                return "overwrite=yes means replace, but exists=" + exists!.Trim().ToLowerInvariant() + " was given too. Give only one.";
            }

            said = ExistingPcFile.Replace;
        }

        if (HasOption(options, "APPEND"))
        {
            if (said != null && said != ExistingPcFile.Append)
            {
                return "APPEND in the options means append, which disagrees with the other choice given. Give only one.";
            }

            said = ExistingPcFile.Append;
        }

        if (!File.Exists(path))
        {
            choice = said == ExistingPcFile.Append ? ExistingPcFile.Append : ExistingPcFile.Replace;
            return null;
        }

        if (said == null)
        {
            return "The PC file " + path + " is already there. Nothing was sent. Say what to do with it: exists=replace, exists=append or exists=refuse.";
        }

        if (said == ExistingPcFile.Refuse)
        {
            return "The PC file " + path + " is already there and exists=refuse was given. Nothing was sent.";
        }

        choice = said.Value;
        return null;
    }

    /// <summary>
    /// The options of a GET as they go to the host: without APPEND, which the PC does itself.
    /// </summary>
    /// <remarks>
    /// In DFT the PC writes the downloaded file, so appending to it is the PC's job (FTTERM p.4-51:
    /// APPEND attaches "the file being transferred to the end of an existing destination file",
    /// and on a RECEIVE the destination is the PC file). What TK5's IND$FILE does with APPEND on a
    /// GET has not been measured; x3270 never sends it on a receive (Common/ft.c, ft_go), and
    /// RetroTerm follows that rather than send a word whose effect on the host is unknown.
    /// </remarks>
    /// <param name="options">
    /// The options as given.
    /// </param>
    /// <returns>
    /// The options without the word APPEND.
    /// </returns>
    public static string GetOptionsForHost(string options)
    {
        string[] words = options.Split(' ');
        var kept = new StringBuilder();
        for (int i = 0; i < words.Length; i++)
        {
            if (words[i].Length == 0 || string.Equals(words[i], "APPEND", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (kept.Length > 0)
            {
                kept.Append(' ');
            }

            kept.Append(words[i]);
        }

        return kept.ToString();
    }

    /// <summary>
    /// Whether an option list holds APPEND, in any case.
    /// </summary>
    /// <param name="options">
    /// The IND$FILE options, separated by blanks.
    /// </param>
    /// <returns>
    /// True when APPEND is one of them.
    /// </returns>
    public static bool HasAppend(string options)
    {
        return HasOption(options, "APPEND");
    }

    // Whether a blank-separated IND$FILE option list holds one option, in any case.
    private static bool HasOption(string options, string option)
    {
        string[] words = options.Split(' ');
        for (int i = 0; i < words.Length; i++)
        {
            if (string.Equals(words[i], option, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a data set name names a member of a partitioned data set: "LIB(MEMBER)" or
    /// "'HERC01.DEMO.CNTL(HELLO)'".
    /// </summary>
    /// <param name="dataSet">
    /// The name as typed.
    /// </param>
    /// <returns>
    /// True when it has a member in brackets.
    /// </returns>
    public static bool IsMember(string dataSet)
    {
        return dataSet.IndexOf('(') >= 0;
    }

    /// <summary>
    /// Checks a data set name typed by a person, quoted or not.
    /// </summary>
    /// <param name="dataSet">
    /// The name as typed.
    /// </param>
    /// <param name="name">
    /// The name without surrounding blanks, as it goes into the command.
    /// </param>
    /// <returns>
    /// Null when it can be used, otherwise what is wrong.
    /// </returns>
    public static string? CheckDataSetName(string? dataSet, out string name)
    {
        name = (dataSet ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return "Give the host data set name.";
        }

        // A blank would end the name on the host and make the rest IND$FILE options.
        if (name.IndexOf(' ') >= 0)
        {
            return "A data set name has no blanks in it: " + name;
        }

        return null;
    }

    /// <summary>
    /// Checks a host file name typed by a person, the way the host type names its files.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TSO: <see cref="CheckDataSetName"/>.
    /// </para>
    /// <para>
    /// VM/CMS: a file id "fn ft fm": the CMS filename and filetype, "8 characters maximum" each,
    /// and the filemode, "2 characters maximum, default is A1" (FTTERM p.4-43). So two or three
    /// words; the words are put back with one blank between them. A bracket is refused: on CMS
    /// it starts the options.
    /// </para>
    /// <para>
    /// CICS: "The name of the CICS file (8 characters maximum; the first character must be a
    /// letter" (FTTERM p.4-47). So one word of 1 to 8 characters starting with a letter A to Z.
    /// </para>
    /// </remarks>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <param name="typed">
    /// The name as typed.
    /// </param>
    /// <param name="name">
    /// The name as it goes into the command.
    /// </param>
    /// <returns>
    /// Null when it can be used, otherwise what is wrong.
    /// </returns>
    public static string? CheckHostFileName(HostFileTransferHost host, string? typed, out string name)
    {
        if (host == HostFileTransferHost.Tso)
        {
            return CheckDataSetName(typed, out name);
        }

        string text = (typed ?? string.Empty).Trim();
        name = text;
        if (host == HostFileTransferHost.Cics)
        {
            if (text.Length == 0)
            {
                return "Give the CICS file name.";
            }

            char first = text[0];
            bool letter = (first >= 'A' && first <= 'Z') || (first >= 'a' && first <= 'z');
            if (text.Length > 8 || !letter || text.IndexOf(' ') >= 0 || text.IndexOf('(') >= 0)
            {
                return "A CICS file name is one word of up to 8 characters, starting with a letter: " + text;
            }

            return null;
        }

        // VM/CMS: fn ft [fm].
        string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "Give the CMS file id: file name, file type and (if not A1) file mode, for example PROFILE EXEC A.";
        }

        bool fits = parts.Length >= 2 && parts.Length <= 3 && parts[0].Length <= 8 && parts[1].Length <= 8
            && (parts.Length < 3 || parts[2].Length <= 2) && text.IndexOf('(') < 0 && text.IndexOf(')') < 0;
        if (!fits)
        {
            return "A CMS file id is a file name and a file type of up to 8 characters each, and a file mode of up to 2, for example PROFILE EXEC A: " + text;
        }

        name = string.Join(" ", parts);
        return null;
    }

    /// <summary>
    /// Checks the free IND$FILE options against what the host type allows: on CICS, APPEND is
    /// refused on an upload. "CICS and IWS users only: APPEND is not available as a SEND command
    /// option" (FTTERM p.4-52).
    /// </summary>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <param name="upload">
    /// True for PUT.
    /// </param>
    /// <param name="options">
    /// The options as given.
    /// </param>
    /// <returns>
    /// Null when they can be sent, otherwise what is wrong.
    /// </returns>
    public static string? CheckOptions(HostFileTransferHost host, bool upload, string options)
    {
        if (host == HostFileTransferHost.Cics && upload && HasOption(options, "APPEND"))
        {
            return "CICS has no APPEND on an upload (FTTERM p.4-52). Nothing was sent.";
        }

        return null;
    }

    /// <summary>
    /// The record options of an upload, from the three fields of the IBM Host Files window.
    /// </summary>
    /// <remarks>
    /// RECFM, LRECL and BLKSIZE are PUT options only, and a PDS member takes none of them: only
    /// ASCII and CRLF are valid for a member (IND-FILE-TRANSFER.md section 2.1). An empty field
    /// leaves the choice to the host. The numbers are checked against 1 to 32760, the largest
    /// MVS record and block (an MVS limit, not from the IND$FILE manual; the manual's 1 to 132
    /// for LRECL is contradicted by TK5, which made LRECL 255 itself, section 2.1).
    /// </remarks>
    /// <param name="dataSet">
    /// The data set name, to see whether it is a member.
    /// </param>
    /// <param name="recfm">
    /// F, V or U, or empty.
    /// </param>
    /// <param name="lrecl">
    /// The record length, or empty.
    /// </param>
    /// <param name="blksize">
    /// The block size, or empty.
    /// </param>
    /// <param name="options">
    /// The options for <see cref="Command"/>, for example "RECFM(F) LRECL(80) BLKSIZE(3120)".
    /// </param>
    /// <returns>
    /// Null when they can be used, otherwise what is wrong.
    /// </returns>
    public static string? PutOptions(string dataSet, string? recfm, string? lrecl, string? blksize, out string options)
    {
        return PutOptions(HostFileTransferHost.Tso, dataSet, recfm, lrecl, blksize, out options);
    }

    /// <summary>
    /// The record options of an upload for the given kind of host.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TSO: <see cref="PutOptions(string, string?, string?, string?, out string)"/>.
    /// </para>
    /// <para>
    /// VM/CMS: RECFM F or V and LRECL n, n from 1 to 256, written "RECFM F LRECL 80" (FTTERM
    /// p.4-56 LRECL, p.4-59 RECFM; RECFM U is "valid for MVS/TSO only"). BLKSIZE is refused: it
    /// is "for SEND on MVS/TSO only" (p.4-53).
    /// </para>
    /// <para>
    /// CICS: none of the three; LRECL and RECFM are "for SEND on VM/CMS and MVS/TSO only"
    /// (p.4-56, p.4-59) and BLKSIZE TSO only (p.4-53).
    /// </para>
    /// </remarks>
    /// <param name="host">
    /// The kind of host.
    /// </param>
    /// <param name="name">
    /// The host file name, to see whether it is a TSO member.
    /// </param>
    /// <param name="recfm">
    /// F, V or U, or empty.
    /// </param>
    /// <param name="lrecl">
    /// The record length, or empty.
    /// </param>
    /// <param name="blksize">
    /// The block size, or empty.
    /// </param>
    /// <param name="options">
    /// The options for <see cref="Command(HostFileTransferHost, bool, string, string, string)"/>.
    /// </param>
    /// <returns>
    /// Null when they can be used, otherwise what is wrong.
    /// </returns>
    public static string? PutOptions(HostFileTransferHost host, string name, string? recfm, string? lrecl, string? blksize, out string options)
    {
        if (host == HostFileTransferHost.Tso)
        {
            return TsoPutOptions(name, recfm, lrecl, blksize, out options);
        }

        options = string.Empty;
        string f = (recfm ?? string.Empty).Trim().ToUpperInvariant();
        string l = (lrecl ?? string.Empty).Trim();
        string b = (blksize ?? string.Empty).Trim();
        if (f.Length == 0 && l.Length == 0 && b.Length == 0)
        {
            return null;
        }

        if (host == HostFileTransferHost.Cics)
        {
            return "CICS takes no RECFM, LRECL or BLKSIZE; leave them empty.";
        }

        if (b.Length > 0)
        {
            return "BLKSIZE is for TSO only; leave it empty on VM/CMS.";
        }

        if (f.Length > 0 && f != "F" && f != "V")
        {
            return "RECFM must be F or V on VM/CMS, not " + f + ".";
        }

        string? bad = CheckNumber("LRECL", l, 256);
        if (bad != null)
        {
            return bad;
        }

        if (f.Length > 0)
        {
            options = "RECFM " + f;
        }

        if (l.Length > 0)
        {
            options += (options.Length > 0 ? " " : string.Empty) + "LRECL " + l;
        }

        return null;
    }

    // TSO's record options, the rule that was PutOptions until host types came (30 November 2026).
    private static string? TsoPutOptions(string dataSet, string? recfm, string? lrecl, string? blksize, out string options)
    {
        options = string.Empty;
        string f = (recfm ?? string.Empty).Trim().ToUpperInvariant();
        string l = (lrecl ?? string.Empty).Trim();
        string b = (blksize ?? string.Empty).Trim();
        if (f.Length == 0 && l.Length == 0 && b.Length == 0)
        {
            return null;
        }

        if (IsMember(dataSet))
        {
            return "A member takes no RECFM, LRECL or BLKSIZE; leave them empty.";
        }

        if (f.Length > 0 && f != "F" && f != "V" && f != "U")
        {
            return "RECFM must be F, V or U, not " + f + ".";
        }

        string? bad = CheckNumber("LRECL", l, 32760) ?? CheckNumber("BLKSIZE", b, 32760);
        if (bad != null)
        {
            return bad;
        }

        if (f.Length > 0)
        {
            options = "RECFM(" + f + ")";
        }

        if (l.Length > 0)
        {
            options += (options.Length > 0 ? " " : string.Empty) + "LRECL(" + l + ")";
        }

        if (b.Length > 0)
        {
            options += (options.Length > 0 ? " " : string.Empty) + "BLKSIZE(" + b + ")";
        }

        return null;
    }

    /// <summary>
    /// Sends a PC file: opens it and runs <see cref="RunAsync"/>. HOSTSEND and the IBM Host
    /// Files window both come here.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="path">
    /// The PC file; it must exist.
    /// </param>
    /// <param name="command">
    /// The host command, from <see cref="Command"/>.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the wait.
    /// </param>
    /// <param name="text">
    /// True for a text (ASCII) transfer: every line end is sent as CR LF
    /// (<see cref="HostTextLineEnds.ToHost"/>). False sends the bytes unchanged.
    /// </param>
    /// <returns>
    /// What <see cref="RunAsync"/> returned.
    /// </returns>
    public static Task<(bool Success, string Message, bool TimedOut)> SendFileAsync(TerminalSession session, string path, string command, int timeoutMs, CancellationToken cancellationToken, bool text)
    {
        // Text: the whole file is read and its line ends made CR LF before the host sees a byte
        // (bug B1 in docs\WEB3270-FILE-TRANSFER-OPTIONS.md). Until 30 November 2026 the bytes went
        // up as they were, so a file with LF-only line ends reached the host with no record ends.
        Stream file = text ? new MemoryStream(HostTextLineEnds.ToHost(File.ReadAllBytes(path)), writable: false) : File.OpenRead(path);
        return RunAsync(session, true, file, command, timeoutMs, cancellationToken);
    }

    /// <summary>
    /// Receives into a PC file. HOSTRECEIVE and the IBM Host Files window both come here.
    /// </summary>
    /// <remarks>
    /// The bytes go to a ".part" file next to the target, which becomes the target only when the
    /// host says the transfer is complete; a failed transfer never leaves half a file under the
    /// real name, nor touches a file that was already there. After a timeout the host may still
    /// be writing the .part file, so it is deleted when the transfer really ends: the host's late
    /// message, a reset of the terminal, or the end of the connection. Until 28 November 2026 the
    /// method returned on a timeout before it got to the delete, and the .part file stayed for
    /// good.
    /// </remarks>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="path">
    /// The PC file to write; its folder must exist.
    /// </param>
    /// <param name="command">
    /// The host command, from <see cref="Command"/>.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the wait.
    /// </param>
    /// <param name="text">
    /// True for a text (ASCII) transfer: the file is written with this computer's own line ends
    /// and without a trailing end-of-file byte (<see cref="HostTextLineEnds.ToPc"/>). False writes
    /// the bytes unchanged.
    /// </param>
    /// <param name="append">
    /// True to add the received bytes to the end of the PC file (creating it when it is not
    /// there), false to replace it.
    /// </param>
    /// <returns>
    /// What <see cref="RunAsync"/> returned.
    /// </returns>
    public static async Task<(bool Success, string Message, bool TimedOut)> ReceiveFileAsync(TerminalSession session, string path, string command, int timeoutMs, CancellationToken cancellationToken, bool text, bool append)
    {
        string part = path + ".part";
        Stream file = new FileStream(part, FileMode.Create, FileAccess.Write);

        // The file can close before RunAsync returns (the usual case) or long after a timeout.
        // Whichever comes second deletes the .part file of a transfer that was given up.
        var gate = new object();
        bool closed = false;
        bool gaveUp = false;
        void AfterFileClosed()
        {
            lock (gate)
            {
                closed = true;
                if (!gaveUp)
                {
                    return;
                }
            }

            File.Delete(part);
        }

        var outcome = await RunAsync(session, false, file, command, timeoutMs, cancellationToken, AfterFileClosed).ConfigureAwait(false);
        if (outcome.TimedOut)
        {
            bool deleteNow;
            lock (gate)
            {
                gaveUp = true;
                deleteNow = closed;
            }

            if (deleteNow)
            {
                File.Delete(part);
            }

            return outcome;
        }

        if (outcome.Success)
        {
            // Bug B2 in docs\WEB3270-FILE-TRANSFER-OPTIONS.md: the host ends each record with
            // CR LF (FTTERM p.4-53), which is right on Windows only. Until 30 November 2026 the
            // file was written as the host sent it.
            byte[] received = File.ReadAllBytes(part);
            if (text)
            {
                received = HostTextLineEnds.ToPc(received, Environment.NewLine);
            }

            // Bug B3: append adds to the PC file; until 30 November 2026 it was always replaced.
            using (var target = new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write))
            {
                target.Write(received, 0, received.Length);
            }
        }

        File.Delete(part);
        return outcome;
    }

    /// <summary>
    /// IBM Host Files window, View: receives a data set as text and returns it.
    /// </summary>
    /// <remarks>
    /// Always ASCII CRLF, whatever the window's Text/Binary choice: View shows text. The bytes
    /// are received into memory, not into a temporary file, so nothing is left on the PC when
    /// the host fails or stops. They are read as ISO 8859-1, one character per byte, so no byte
    /// is lost or replaced.
    /// </remarks>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="dataSet">
    /// The data set name as typed.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome; on success its Text holds the data set.
    /// </returns>
    public static Task<HostFilesOutcome> ViewAsync(TerminalSession session, string? dataSet, int timeoutMs, CancellationToken cancellationToken)
    {
        return ViewAsync(session, HostOf(session), dataSet, timeoutMs, cancellationToken);
    }

    /// <summary>
    /// View for a given kind of host: <see cref="ViewAsync(TerminalSession, string?, int, CancellationToken)"/>
    /// with the command, the ready check and the end written for that host.
    /// </summary>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="host">
    /// The kind of host IND$FILE runs on.
    /// </param>
    /// <param name="dataSet">
    /// The host file name as typed.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome; on success its Text holds the file.
    /// </returns>
    public static async Task<HostFilesOutcome> ViewAsync(TerminalSession session, HostFileTransferHost host, string? dataSet, int timeoutMs, CancellationToken cancellationToken)
    {
        string? problem = CheckHostFileName(host, dataSet, out string name);
        if (problem != null)
        {
            return new HostFilesOutcome(false, problem, null);
        }

        var memory = new MemoryStream();
        string command = Command(host, false, name, "ascii", string.Empty);
        HostFilesOutcome outcome = await AtReadyAsync(session, host, () => RunAsync(session, false, memory, command, timeoutMs, cancellationToken), cancellationToken).ConfigureAwait(false);
        if (!outcome.Success)
        {
            return outcome;
        }

        // ToArray still works after RunAsync has closed the stream.
        string text = Encoding.GetEncoding(28591).GetString(memory.ToArray());
        return new HostFilesOutcome(true, outcome.Message, text);
    }

    /// <summary>
    /// IBM Host Files window, Download: receives a data set into a PC file.
    /// </summary>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="dataSet">
    /// The data set name as typed.
    /// </param>
    /// <param name="binary">
    /// True for bytes unchanged, false for text.
    /// </param>
    /// <param name="path">
    /// The PC file, replaced only when the transfer is complete.
    /// </param>
    /// <param name="ifExists">
    /// What the user chose to do with a PC file already at the path; Refuse refuses when one is
    /// there (ExistingPcFileChoice).
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome.
    /// </returns>
    public static Task<HostFilesOutcome> DownloadAsync(TerminalSession session, string? dataSet, bool binary, string path, ExistingPcFile ifExists, int timeoutMs, CancellationToken cancellationToken)
    {
        return DownloadAsync(session, HostOf(session), dataSet, binary, path, ifExists, timeoutMs, cancellationToken);
    }

    /// <summary>
    /// Download for a given kind of host.
    /// </summary>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="host">
    /// The kind of host IND$FILE runs on.
    /// </param>
    /// <param name="dataSet">
    /// The host file name as typed.
    /// </param>
    /// <param name="binary">
    /// True for bytes unchanged, false for text.
    /// </param>
    /// <param name="path">
    /// The PC file, replaced only when the transfer is complete.
    /// </param>
    /// <param name="ifExists">
    /// What the user chose to do with a PC file already at the path.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome.
    /// </returns>
    public static Task<HostFilesOutcome> DownloadAsync(TerminalSession session, HostFileTransferHost host, string? dataSet, bool binary, string path, ExistingPcFile ifExists, int timeoutMs, CancellationToken cancellationToken)
    {
        string? problem = CheckHostFileName(host, dataSet, out string name) ?? MemberMode(host, name, binary);
        // The same rule and words as HOSTRECEIVE: Refuse here is "nobody chose", which with a
        // file there is the refusal a script without exists= gets.
        string? exists = ifExists == ExistingPcFile.Refuse ? null : ifExists == ExistingPcFile.Append ? "append" : "replace";
        problem ??= ExistingPcFileChoice(path, exists, false, string.Empty, out _);

        if (problem != null)
        {
            return Task.FromResult(new HostFilesOutcome(false, problem, null));
        }

        string command = Command(host, false, name, binary ? "binary" : "ascii", string.Empty);
        return AtReadyAsync(session, host, () => ReceiveFileAsync(session, path, command, timeoutMs, cancellationToken, !binary, ifExists == ExistingPcFile.Append), cancellationToken);
    }

    /// <summary>
    /// IBM Host Files window, Upload: sends a PC file to a data set.
    /// </summary>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="dataSet">
    /// The data set name as typed.
    /// </param>
    /// <param name="binary">
    /// True for bytes unchanged, false for text.
    /// </param>
    /// <param name="path">
    /// The PC file to send.
    /// </param>
    /// <param name="recfm">
    /// F, V or U, or empty for the host's choice.
    /// </param>
    /// <param name="lrecl">
    /// The record length, or empty.
    /// </param>
    /// <param name="blksize">
    /// The block size, or empty.
    /// </param>
    /// <param name="overwrite">
    /// True when the user agreed that a data set already on the host may be replaced
    /// (WhatWouldBeReplaced); false refuses every upload without APPEND.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome.
    /// </returns>
    public static Task<HostFilesOutcome> UploadAsync(TerminalSession session, string? dataSet, bool binary, string path, string? recfm, string? lrecl, string? blksize, bool overwrite, int timeoutMs, CancellationToken cancellationToken)
    {
        return UploadAsync(session, HostOf(session), dataSet, binary, path, recfm, lrecl, blksize, overwrite, timeoutMs, cancellationToken);
    }

    /// <summary>
    /// Upload for a given kind of host.
    /// </summary>
    /// <param name="session">
    /// The 3270 tab's session.
    /// </param>
    /// <param name="host">
    /// The kind of host IND$FILE runs on.
    /// </param>
    /// <param name="dataSet">
    /// The host file name as typed.
    /// </param>
    /// <param name="binary">
    /// True for bytes unchanged, false for text.
    /// </param>
    /// <param name="path">
    /// The PC file to send.
    /// </param>
    /// <param name="recfm">
    /// The record format, or empty for the host's choice.
    /// </param>
    /// <param name="lrecl">
    /// The record length, or empty.
    /// </param>
    /// <param name="blksize">
    /// The block size (TSO only), or empty.
    /// </param>
    /// <param name="overwrite">
    /// True when the user agreed that a host file already there may be replaced.
    /// </param>
    /// <param name="timeoutMs">
    /// How long to wait for the host's message.
    /// </param>
    /// <param name="cancellationToken">
    /// The window's Cancel.
    /// </param>
    /// <returns>
    /// The outcome.
    /// </returns>
    public static Task<HostFilesOutcome> UploadAsync(TerminalSession session, HostFileTransferHost host, string? dataSet, bool binary, string path, string? recfm, string? lrecl, string? blksize, bool overwrite, int timeoutMs, CancellationToken cancellationToken)
    {
        string? problem = CheckHostFileName(host, dataSet, out string name) ?? MemberMode(host, name, binary);
        string options = string.Empty;
        problem ??= PutOptions(host, name, recfm, lrecl, blksize, out options);
        if (problem == null && !File.Exists(path))
        {
            problem = "File not found: " + path;
        }

        string? replaced = WhatWouldBeReplaced(true, name, path, options);
        if (problem == null && replaced != null && !overwrite)
        {
            problem = OverwriteRefusal(replaced);
        }

        if (problem != null)
        {
            return Task.FromResult(new HostFilesOutcome(false, problem, null));
        }

        string command = Command(host, true, name, binary ? "binary" : "ascii", options);
        return AtReadyAsync(session, host, () => SendFileAsync(session, path, command, timeoutMs, cancellationToken, !binary), cancellationToken);
    }

    // A member takes only ASCII and CRLF (IND-FILE-TRANSFER.md section 2.1). Members are TSO's;
    // CMS and CICS names cannot hold a bracket (CheckHostFileName).
    private static string? MemberMode(HostFileTransferHost host, string name, bool binary)
    {
        return host == HostFileTransferHost.Tso && binary && IsMember(name) ? "A member can only be moved as Text." : null;
    }

    private static string? CheckNumber(string what, string value, int largest)
    {
        if (value.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] < '0' || value[i] > '9')
            {
                return what + " must be a number, not " + value + ".";
            }
        }

        int number = value.Length > 5 ? int.MaxValue : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        if (number < 1 || number > largest)
        {
            return what + " must be from 1 to " + largest.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", not " + value + ".";
        }

        return null;
    }

    // The window's rule around every transfer: refuse unless at READY, run it, wait for TSO's
    // READY, then press Clear so the user gets an empty READY back (the blank screen IsAtReady
    // accepts), and wait for the host to answer the Clear so the next check sees an unlocked
    // keyboard. After a timeout
    // nothing is pressed: the host may still be moving the file.
    //
    // Per host type (Ronny, 30 November 2026):
    // - TSO: as above, measured on TK5.
    // - VM/CMS: wait for the CMS ready message "R;" again and press nothing. FTTERM says to have
    //   R; as the last thing on the screen before a transfer and that a blank screen is not ready
    //   (p.4-41), so a Clear here would leave a screen the next transfer refuses. Not measured.
    // - CICS: wait for the keyboard to unlock, then press Clear: the transfer is a CICS
    //   transaction, and "After you ... finish with a host transaction, clear the screen by
    //   pressing ... the CLEAR key. The CICS or IWS host is now ready for file transfers"
    //   (p.4-46). Then wait for the host to answer the Clear. Not measured.
    private static async Task<HostFilesOutcome> AtReadyAsync(TerminalSession session, HostFileTransferHost host, Func<Task<(bool Success, string Message, bool TimedOut)>> transfer, CancellationToken cancellationToken)
    {
        string? notReady = await CheckReadyAsync(session, host).ConfigureAwait(false);
        if (notReady != null)
        {
            return new HostFilesOutcome(false, notReady, null);
        }

        // Cancelled while the READY check ran: nothing has been typed yet, so nothing is. Until
        // 23 November 2026 the command went out anyway and the transfer was given up only after.
        if (cancellationToken.IsCancellationRequested)
        {
            return new HostFilesOutcome(false, "Cancelled. Nothing was sent to the host.", null);
        }

        (bool success, string message, bool timedOut) = await transfer().ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
        {
            message = "Cancelled. " + message;
        }

        if (timedOut)
        {
            return new HostFilesOutcome(false, message, null);
        }

        // Clear only once TSO has shown READY again. The host's TRANS03 message comes inside
        // the transfer and TSO writes READY after it; on TK5 (23 November 2026) a Clear sent
        // straight after the message went out BEFORE that READY, which then landed on top of the
        // cleared screen. Waiting for a screen that shows READY - not a blank one, which is what
        // the transfer itself leaves - with the keyboard unlocked (a 3270 takes no attention key
        // while it is locked) puts the Clear after it, every time.
        if (host == HostFileTransferHost.Cms)
        {
            if (!await WaitForAsync(session, () => IsAtReadyAsync(session, host, acceptBlank: false)).ConfigureAwait(false))
            {
                message += " (CMS did not show its ready message R; again)";
            }

            return new HostFilesOutcome(success, message, null);
        }

        Func<Task<bool>> readyForClear = host == HostFileTransferHost.Cics
            ? () => session.RunOnSessionThreadAsync(() => session.Emulator is IStatusLineTerminal t && t.KeyboardLockReason == null)
            : () => IsAtReadyAsync(session, host, acceptBlank: false);
        if (!await WaitForAsync(session, readyForClear).ConfigureAwait(false))
        {
            message += host == HostFileTransferHost.Cics
                ? " (the keyboard stayed locked, so Clear was not pressed)"
                : " (TSO did not show READY again, so Clear was not pressed)";
        }
        else if (session.Emulator is INamedKeyTerminal keys && keys.PressNamedKey("CLEAR", out _) == NamedKeyResult.Pressed)
        {
            await session.FlushAsync().ConfigureAwait(false);
            if (!await WaitForAsync(session, () => session.RunOnSessionThreadAsync(() => session.Emulator is IStatusLineTerminal t && t.KeyboardLockReason == null)).ConfigureAwait(false))
            {
                message += " (the host did not answer Clear within " + ClearAnswerTimeoutMs + " ms)";
            }
        }

        return new HostFilesOutcome(success, message, null);
    }

    // Polls a condition on the session until it holds, with a deadline: a poll on the thing
    // waited for, never a sleep and hope. False when it still does not hold at the end.
    private static async Task<bool> WaitForAsync(TerminalSession session, Func<Task<bool>> condition)
    {
        var clock = Stopwatch.StartNew();
        while (!await condition().ConfigureAwait(false))
        {
            if (clock.ElapsedMilliseconds > ClearAnswerTimeoutMs || !session.IsConnected)
            {
                return false;
            }

            await Task.Delay(50).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// The name of HOSTSEND's and HOSTRECEIVE's host type argument.
    /// </summary>
    public const string HostArgument = "host";

    /// <summary>
    /// HOSTSEND's and HOSTRECEIVE's host type argument, declared once so the script parser and
    /// MCP offer the same three words.
    /// </summary>
    /// <returns>
    /// The parameter.
    /// </returns>
    public static CommandParameter HostParameter()
    {
        return new CommandParameter(HostArgument, CommandParameterType.String, required: false, defaultValue: null,
            "The kind of host IND$FILE runs on: tso, cms (VM/CMS) or cics. It decides how the command is written and which screen counts as ready. Without it, the connection's file transfer host type (tso unless set)",
            allowedValues: HostFileTransferHosts.Names);
    }

    /// <summary>
    /// The host type for HOSTSEND or HOSTRECEIVE: the host argument when given, otherwise the
    /// connection's setting (<see cref="HostOf"/>).
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="args">
    /// The command's arguments.
    /// </param>
    /// <param name="host">
    /// The host type.
    /// </param>
    /// <returns>
    /// Null when it is known, otherwise the refusal.
    /// </returns>
    public static string? HostFromArgs(TerminalSession session, CommandArgs args, out HostFileTransferHost host)
    {
        string? given = args.GetString(HostArgument);
        if (given == null || given.Trim().Length == 0)
        {
            host = HostOf(session);
            return null;
        }

        return HostFileTransferHosts.TryParse(given, out host) ? null : HostFileTransferHosts.Refusal(given);
    }

    /// <summary>
    /// Turns the outcome into a command result.
    /// </summary>
    /// <param name="outcome">
    /// What <see cref="RunAsync"/> returned.
    /// </param>
    /// <param name="clock">
    /// Started when the command started.
    /// </param>
    /// <returns>
    /// The result.
    /// </returns>
    public static CommandResult Result((bool Success, string Message, bool TimedOut) outcome, Stopwatch clock)
    {
        CommandResult result = outcome.Success ? CommandResult.Ok(outcome.Message) : CommandResult.Fail(outcome.Message);
        result.TimedOut = outcome.TimedOut;
        result.Elapsed = clock.Elapsed;
        return result;
    }
}

/// <summary>
/// What a download does with a PC file that is already at its path.
/// </summary>
public enum ExistingPcFile
{
    /// <summary>
    /// Nothing is sent; the file stays as it is.
    /// </summary>
    Refuse,

    /// <summary>
    /// The file is replaced once the host says the transfer is complete.
    /// </summary>
    Replace,

    /// <summary>
    /// The received bytes are added to the end of the file once the host says the transfer is
    /// complete.
    /// </summary>
    Append,
}

/// <summary>
/// The PC's side of the line ends in a text (ASCII CRLF) transfer.
/// </summary>
/// <remarks>
/// <para>
/// With CRLF, on a SEND "carriage return/line feed characters [are] regarded as the ends of
/// logical records at the host", and on a RECEIVE they are "inserted at the ends of logical
/// records" (IBM PC/HOST File Transfer and Terminal Emulator Program User's Guide, September
/// 1986, p.4-53). So the host needs CR LF going up, and it sends CR LF coming down.
/// </para>
/// <para>
/// A PC file may end its lines with LF only (Linux, macOS, many editors) or CR only (old Mac
/// files). Until 30 November 2026 such a file reached the host with no record ends at all (bug B1
/// in docs\WEB3270-FILE-TRANSFER-OPTIONS.md). x3270 adds the CR on its side too (its Cr option,
/// "add", Common/ft_dft.c); that is one other emulator agreeing, not the authority. IBM's text
/// above is.
/// </para>
/// <para>
/// Coming down, each CR LF becomes the line end of the computer RetroTerm runs on, and 0x1A
/// bytes at the very end, the old PC end-of-file mark, are dropped (bug B2, Ronny's decision of 30
/// November 2026). IBM's DFT documents do not mention 0x1A; whether TK5 ever sends one has not
/// been measured.
/// </para>
/// </remarks>
public static class HostTextLineEnds
{
    private const byte Cr = 0x0D;
    private const byte Lf = 0x0A;
    private const byte EndOfFile = 0x1A;

    /// <summary>
    /// Makes every line end CR LF: an LF with no CR before it gets one, and a CR with no LF after
    /// it gets one. A CR LF stays as it is.
    /// </summary>
    /// <param name="data">
    /// The PC file's bytes.
    /// </param>
    /// <returns>
    /// The bytes to send; the same array when nothing had to change.
    /// </returns>
    public static byte[] ToHost(byte[] data)
    {
        int extra = 0;
        for (int i = 0; i < data.Length; i++)
        {
            if (IsLoneLf(data, i) || IsLoneCr(data, i))
            {
                extra++;
            }
        }

        if (extra == 0)
        {
            return data;
        }

        byte[] result = new byte[data.Length + extra];
        int o = 0;
        for (int i = 0; i < data.Length; i++)
        {
            if (IsLoneLf(data, i) || IsLoneCr(data, i))
            {
                result[o++] = Cr;
                result[o++] = Lf;
            }
            else
            {
                result[o++] = data[i];
            }
        }

        return result;
    }

    /// <summary>
    /// Turns the host's CR LF line ends into <paramref name="newLine"/> and drops the 0x1A bytes
    /// at the very end. A CR or an LF on its own is data and stays.
    /// </summary>
    /// <param name="data">
    /// The bytes the host sent.
    /// </param>
    /// <param name="newLine">
    /// This computer's line end (Environment.NewLine): CR LF on Windows, LF elsewhere. Each of its
    /// characters is written as one byte.
    /// </param>
    /// <returns>
    /// The bytes to write to the PC file.
    /// </returns>
    public static byte[] ToPc(byte[] data, string newLine)
    {
        int end = data.Length;
        while (end > 0 && data[end - 1] == EndOfFile)
        {
            end--;
        }

        var result = new MemoryStream(end);
        for (int i = 0; i < end; i++)
        {
            if (data[i] == Cr && i + 1 < end && data[i + 1] == Lf)
            {
                for (int c = 0; c < newLine.Length; c++)
                {
                    result.WriteByte((byte)newLine[c]);
                }

                i++;
            }
            else
            {
                result.WriteByte(data[i]);
            }
        }

        return result.ToArray();
    }

    private static bool IsLoneLf(byte[] data, int i)
    {
        return data[i] == Lf && (i == 0 || data[i - 1] != Cr);
    }

    private static bool IsLoneCr(byte[] data, int i)
    {
        return data[i] == Cr && (i + 1 == data.Length || data[i + 1] != Lf);
    }
}

/// <summary>
/// What one action of the IBM Host Files window came to: the line for the window's status
/// line, and for View the data set's text.
/// </summary>
public sealed class HostFilesOutcome
{
    /// <summary>
    /// Builds an outcome.
    /// </summary>
    /// <param name="success">
    /// True when the host said the transfer was complete.
    /// </param>
    /// <param name="message">
    /// The host's message (TRANS03, TRANS04) or what went wrong.
    /// </param>
    /// <param name="text">
    /// For View, the data set as text; otherwise null.
    /// </param>
    public HostFilesOutcome(bool success, string message, string? text)
    {
        Success = success;
        Message = message;
        Text = text;
    }

    /// <summary>
    /// Gets whether the host said the transfer was complete.
    /// </summary>
    public bool Success { get; }

    /// <summary>
    /// Gets the host's message or what went wrong, for the status line.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Gets the data set's text after a View, otherwise null.
    /// </summary>
    public string? Text { get; }
}

/// <summary>
/// HOSTSEND — send one PC file to a host data set with IND$FILE PUT.
/// </summary>
public sealed class HostSendCommand : ISessionCommand
{
    public string Name => "HOSTSEND";
    public bool TypesIntoTheTab => true;
    public string Summary => "Send a PC file to an IBM host data set with IND$FILE PUT (the host must be ready: TSO at READY, VM/CMS at R;, CICS on a cleared screen)";
    public string Example => "HOSTSEND \"C:\\\\temp\\\\hello.txt\" HELLO.TEXT"; // \\ in the DSL — \ starts an escape
    public bool CanTimeOut => true;
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("path", CommandParameterType.String, required: true, defaultValue: null,
            "Full path of the PC file to send"),
        new CommandParameter("dataset", CommandParameterType.String, required: true, defaultValue: null,
            "The host data set; without quotes TSO puts the user id in front"),
        new CommandParameter("mode", CommandParameterType.String, required: false, defaultValue: "ascii",
            "ascii (text: the host translates it and ends records at CR LF) or binary (bytes unchanged)"),
        new CommandParameter("options", CommandParameterType.String, required: false, defaultValue: "",
            "More IND$FILE options, for example RECFM(F) LRECL(80)"),
        new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "120000",
            "Give up waiting for the host after this many milliseconds"),
        new CommandParameter("overwrite", CommandParameterType.Bool, required: false, defaultValue: "false",
            "yes to let the upload replace the data set if it is already on the host; RetroTerm cannot check first, so without it every upload (except with APPEND) is refused"),
        HostFileTransfer.HostParameter(),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        string path = args.GetString("path") ?? string.Empty;
        string? mode = HostFileTransfer.Mode(args.GetString("mode"));
        if (mode == null)
        {
            return CommandResult.Fail("mode must be ascii or binary, not '" + args.GetString("mode") + "'");
        }

        if (!File.Exists(path))
        {
            return CommandResult.Fail("file not found: " + path);
        }

        string? badHost = HostFileTransfer.HostFromArgs(session, args, out HostFileTransferHost host);
        if (badHost != null)
        {
            return CommandResult.Fail(badHost);
        }

        // Bug B4 (docs\WEB3270-FILE-TRANSFER-OPTIONS.md): the same name check as the IBM Host
        // Files window. Until 30 November 2026 "A B" went out as IND$FILE PUT A B, and the host
        // took B as an option. Since host types came the check is the host's (a CMS file id has
        // blanks in it).
        string? badName = HostFileTransfer.CheckHostFileName(host, args.GetString("dataset"), out string dataSet);
        if (badName != null)
        {
            return CommandResult.Fail(badName);
        }

        string options = (args.GetString("options") ?? string.Empty).Trim();
        string? badOptions = HostFileTransfer.CheckOptions(host, true, options);
        if (badOptions != null)
        {
            return CommandResult.Fail(badOptions);
        }

        string? replaced = HostFileTransfer.WhatWouldBeReplaced(true, dataSet, path, options);
        if (replaced != null && !args.GetBool("overwrite", false))
        {
            return CommandResult.Fail(HostFileTransfer.OverwriteRefusal(replaced));
        }

        // The same READY check the IBM Host Files window makes, with the same words.
        string? notReady = await HostFileTransfer.CheckReadyAsync(session, host).ConfigureAwait(false);
        if (notReady != null)
        {
            return CommandResult.Fail(notReady);
        }

        string command = HostFileTransfer.Command(host, true, dataSet, mode, options);
        var outcome = await HostFileTransfer.SendFileAsync(session, path, command, args.GetInt("timeout", HostFileTransfer.DefaultTimeoutMs), cancellationToken, mode == "ascii").ConfigureAwait(false);
        return HostFileTransfer.Result(outcome, clock);
    }
}

/// <summary>
/// HOSTRECEIVE — receive one host data set into a PC file with IND$FILE GET.
/// </summary>
/// <remarks>
/// The bytes go to a ".part" file next to the target, which becomes the target only when the
/// host says the transfer is complete; a failed transfer never leaves half a file under the
/// real name, nor touches a file that was already there.
/// </remarks>
public sealed class HostReceiveCommand : ISessionCommand
{
    public string Name => "HOSTRECEIVE";
    public bool TypesIntoTheTab => true;
    public string Summary => "Receive an IBM host data set into a PC file with IND$FILE GET (the host must be ready: TSO at READY, VM/CMS at R;, CICS on a cleared screen)";
    public string Example => "HOSTRECEIVE \"C:\\\\temp\\\\back.txt\" HELLO.TEXT"; // \\ in the DSL — \ starts an escape
    public bool CanTimeOut => true;
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("path", CommandParameterType.String, required: true, defaultValue: null,
            "Full path of the PC file to write; replaced when the transfer is complete"),
        new CommandParameter("dataset", CommandParameterType.String, required: true, defaultValue: null,
            "The host data set; without quotes TSO puts the user id in front"),
        new CommandParameter("mode", CommandParameterType.String, required: false, defaultValue: "ascii",
            "ascii (text: the host translates it and adds CR LF to each record) or binary (bytes unchanged)"),
        new CommandParameter("options", CommandParameterType.String, required: false, defaultValue: "",
            "More IND$FILE options. APPEND here means exists=append: the PC adds to its file, and APPEND is not sent to the host"),
        new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "120000",
            "Give up waiting for the host after this many milliseconds"),
        new CommandParameter("overwrite", CommandParameterType.Bool, required: false, defaultValue: "false",
            "yes to let the transfer replace a PC file that is already at path; the same as exists=replace"),
        new CommandParameter("exists", CommandParameterType.String, required: false, defaultValue: null,
            "What to do when the PC file is already at path: replace, append or refuse. Without it (or overwrite=yes, or APPEND in options) such a transfer is refused",
            allowedValues: HostFileTransfer.ExistsChoices),
        HostFileTransfer.HostParameter(),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        string path = args.GetString("path") ?? string.Empty;
        string? mode = HostFileTransfer.Mode(args.GetString("mode"));
        if (mode == null)
        {
            return CommandResult.Fail("mode must be ascii or binary, not '" + args.GetString("mode") + "'");
        }

        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (path.Length == 0 || folder == null || !Directory.Exists(folder))
        {
            return CommandResult.Fail("folder not found for: " + path);
        }

        string? badHost = HostFileTransfer.HostFromArgs(session, args, out HostFileTransferHost host);
        if (badHost != null)
        {
            return CommandResult.Fail(badHost);
        }

        // Bug B4: the same name check as the IBM Host Files window (HOSTSEND has the same).
        string? badName = HostFileTransfer.CheckHostFileName(host, args.GetString("dataset"), out string dataSet);
        if (badName != null)
        {
            return CommandResult.Fail(badName);
        }

        string options = (args.GetString("options") ?? string.Empty).Trim();
        string? refused = HostFileTransfer.ExistingPcFileChoice(path, args.GetString("exists"), args.GetBool("overwrite", false), options, out ExistingPcFile ifExists);
        if (refused != null)
        {
            return CommandResult.Fail(refused);
        }

        // The same READY check the IBM Host Files window makes, with the same words.
        string? notReady = await HostFileTransfer.CheckReadyAsync(session, host).ConfigureAwait(false);
        if (notReady != null)
        {
            return CommandResult.Fail(notReady);
        }

        string command = HostFileTransfer.Command(host, false, dataSet, mode, HostFileTransfer.GetOptionsForHost(options));
        var outcome = await HostFileTransfer.ReceiveFileAsync(session, path, command, args.GetInt("timeout", HostFileTransfer.DefaultTimeoutMs), cancellationToken, mode == "ascii", ifExists == ExistingPcFile.Append).ConfigureAwait(false);
        return HostFileTransfer.Result(outcome, clock);
    }
}
