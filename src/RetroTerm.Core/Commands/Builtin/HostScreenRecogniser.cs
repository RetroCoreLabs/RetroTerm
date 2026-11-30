//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// What a mainframe screen is, as far as RetroTerm can tell from its text.
/// </summary>
/// <remarks>
/// Only the screens the recordings in src\tests\RetroTerm.Tests\Oracle\Recordings show (TK5, MVS
/// 3.8J, recorded 23 and 24 November 2026) have a name here. Running (a job or command still
/// working), the operator console and a file transfer in progress are in docs\PLAN.md as open:
/// no recorded screen shows them, so there is nothing to build a rule from.
/// </remarks>
public enum HostScreen
{
    /// <summary>
    /// None of the screens below. Higher-level host commands stop here.
    /// </summary>
    Unknown,

    /// <summary>
    /// Nothing on the screen: what TSO shows after Clear at READY, and also for a moment while
    /// TSO clears the screen between two writes. The text alone cannot tell those two apart.
    /// </summary>
    Blank,

    /// <summary>
    /// The TK5 logon panel: "Logon ===>" on it.
    /// </summary>
    Logon,

    /// <summary>
    /// TSO asking for the password: the top line starts "ENTER CURRENT PASSWORD FOR".
    /// </summary>
    Password,

    /// <summary>
    /// TSO waiting for a command: READY is the last line with text above the cursor.
    /// </summary>
    Ready,

    /// <summary>
    /// TSO's "***" prompt: more output follows after Enter. "***" is the last line with text.
    /// </summary>
    MoreOutput,

    /// <summary>
    /// An ISPF panel (the primary option menu, utilities, tutorial, settings): line 2 starts with
    /// "Option ===>" or "Command ===>", in any case, and the top line names neither RFE nor RPF.
    /// </summary>
    Ispf,

    /// <summary>
    /// RFE (Review Front End) and its editor REVEDIT, both run from ISPF on TK5: an ISPF-style
    /// command line, and the top line says REVIEW, RFE or REVEDIT.
    /// </summary>
    Rfe,

    /// <summary>
    /// RPF, the full-screen editor TK5 bundles: the top line starts with "RPF ", or names RPF
    /// above an ISPF-style command line.
    /// </summary>
    Rpf,
}

/// <summary>
/// Names the screen a 3270 tab shows (<see cref="HostScreen"/>). One rule for the IBM Host Files
/// window, HOSTSEND and HOSTRECEIVE in a script, and the same two over MCP.
/// </summary>
/// <remarks>
/// Built 30 November 2026 from the recorded TK5 screens and tested on every one of them
/// (HostScreenRecogniserTests). A screen that matches no rule is <see cref="HostScreen.Unknown"/>,
/// and a higher-level host command stops there with a plain message rather than typing into
/// something it does not understand. Plain SEND is not checked and still types.
/// </remarks>
public static class HostScreenRecogniser
{
    /// <summary>
    /// Names a screen.
    /// </summary>
    /// <param name="rows">
    /// The host's rows, top first, without the status line.
    /// </param>
    /// <param name="cursorRow">
    /// The cursor's row, counted from 0.
    /// </param>
    /// <returns>
    /// The screen's name, or <see cref="HostScreen.Unknown"/>.
    /// </returns>
    public static HostScreen Recognise(IReadOnlyList<string> rows, int cursorRow)
    {
        if (rows == null)
        {
            throw new ArgumentNullException(nameof(rows));
        }

        int lastWithText = -1;
        for (int r = rows.Count - 1; r >= 0; r--)
        {
            if (rows[r].Trim().Length > 0)
            {
                lastWithText = r;
                break;
            }
        }

        if (lastWithText < 0)
        {
            return HostScreen.Blank;
        }

        string top = rows[0].Trim();
        string second = rows.Count > 1 ? rows[1].Trim() : string.Empty;

        // RPF's own entry panels have no command line: "RPF Browse  entry: User ID = ..." is the
        // top line of one (recorded, ispf-3278t screen 26).
        if (top.StartsWith("RPF ", StringComparison.Ordinal))
        {
            return HostScreen.Rpf;
        }

        // Full-screen programs first: their text can hold anything, READY included.
        if (StartsWithCommandLine(second))
        {
            if (top.Contains("RPF", StringComparison.Ordinal))
            {
                return HostScreen.Rpf;
            }

            if (top.Contains("REVIEW", StringComparison.Ordinal) || top.Contains("RFE", StringComparison.Ordinal)
                || top.Contains("REVEDIT", StringComparison.Ordinal))
            {
                return HostScreen.Rfe;
            }

            return HostScreen.Ispf;
        }

        // The TK5 logon panel: "Logon ===>" on row 22 of a model 2 (the row moves with the model,
        // so any row counts).
        for (int r = 0; r <= lastWithText; r++)
        {
            if (rows[r].TrimStart().StartsWith("Logon ===>", StringComparison.Ordinal))
            {
                return HostScreen.Logon;
            }
        }

        // TSO's line mode. READY above the cursor wins over an older "***" or password line.
        int last = cursorRow > rows.Count ? rows.Count : cursorRow;
        for (int r = last - 1; r >= 0; r--)
        {
            string line = rows[r].Trim();
            if (line.Length > 0)
            {
                if (line == "READY")
                {
                    return HostScreen.Ready;
                }

                break;
            }
        }

        if (rows[lastWithText].Trim() == "***")
        {
            return HostScreen.MoreOutput;
        }

        if (lastWithText == 0 && top.StartsWith("ENTER CURRENT PASSWORD FOR", StringComparison.Ordinal))
        {
            return HostScreen.Password;
        }

        return HostScreen.Unknown;
    }

    // "Option ===>", "OPTION  ===>", "Command ===>", "COMMAND ===>": the ISPF command line.
    private static bool StartsWithCommandLine(string line)
    {
        string word;
        if (line.StartsWith("Option", StringComparison.OrdinalIgnoreCase))
        {
            word = line.Substring("Option".Length);
        }
        else if (line.StartsWith("Command", StringComparison.OrdinalIgnoreCase))
        {
            word = line.Substring("Command".Length);
        }
        else
        {
            return false;
        }

        return word.TrimStart().StartsWith("===>", StringComparison.Ordinal);
    }
}
