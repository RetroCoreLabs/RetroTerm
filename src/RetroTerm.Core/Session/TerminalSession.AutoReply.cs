//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Session;

/// <summary>
/// Automatic replies: the session watches its own screen and types a rule's reply when the rule's
/// text appears (PLAN.md item 23, ZOC's auto reply).
/// </summary>
/// <remarks>
/// The behaviour lives here, in the session, so every way of opening a tab gets it: the window,
/// the headless MCP host and CONNECT all put the connection's rules on the session through
/// Ibm3270ConnectionSettings.ApplyToSession, and the AUTOREPLY command changes them on a live tab
/// from a script or over MCP. The window only edits the list.
/// </remarks>
public partial class TerminalSession
{
    // Reused on the pump for each check, so a check that fires nothing allocates nothing.
    private readonly List<AutoReplyRule> _autoRepliesFired = new List<AutoReplyRule>();

    /// <summary>
    /// This session's automatic replies and what they have seen.
    /// </summary>
    public AutoReplyWatcher AutoReplies { get; } = new AutoReplyWatcher();

    /// <summary>
    /// Raised when an automatic reply fires: the rule, and null when its reply was typed, or a
    /// sentence saying why it was not. Raised on a worker thread, after the typing.
    /// </summary>
    /// <remarks>
    /// The window runs the rule's script from here (only the window has the script library) and
    /// shows the outcome in the status bar.
    /// </remarks>
    public event Action<AutoReplyRule, string?>? AutoReplyFired;

    /// <summary>
    /// Replaces this session's automatic replies and checks them against the screen at once.
    /// </summary>
    /// <param name="rules">
    /// The rules, copied; null or empty for none.
    /// </param>
    /// <returns>
    /// The check, finished on the session pump.
    /// </returns>
    /// <remarks>
    /// The immediate check matters: the window puts a connection's rules on the tab AFTER the
    /// connection opens, and a fast host may already be sitting at <c>login:</c> by then, with no
    /// more data coming to trigger a check. Nothing needs to wait for the returned task.
    /// </remarks>
    public Task SetAutoRepliesAsync(IReadOnlyList<AutoReplyRule>? rules)
    {
        AutoReplies.SetRules(rules);
        return _pump.RunAsync(CheckAutoReplies);
    }

    /// <summary>
    /// Checks the automatic replies against the screen. Runs on the session pump, after the
    /// emulator has drawn a batch of host data.
    /// </summary>
    private void CheckAutoReplies()
    {
        if (!AutoReplies.HasEnabledRules) return;

        var cursor = Emulator.GetCursor();
        _autoRepliesFired.Clear();
        AutoReplies.CheckOnSessionThread(Emulator.GetBuffer(), cursor.Row, cursor.Column, _autoRepliesFired);
        for (int i = 0; i < _autoRepliesFired.Count; i++)
        {
            AutoReplyRule rule = _autoRepliesFired[i];

            // Typed off the pump: SEND's path for a 3270 runs keys ON the pump and waits for them,
            // and this method is the pump. Nothing waits for it here; the outcome is the event.
            _ = Task.Run(() => TypeAutoReplyAsync(rule));
        }

        _autoRepliesFired.Clear();
    }

    /// <summary>
    /// Types one fired rule's reply, the way SEND types text, and reports the outcome.
    /// </summary>
    /// <param name="rule">
    /// The rule that fired.
    /// </param>
    /// <returns>
    /// The typing.
    /// </returns>
    private async Task TypeAutoReplyAsync(AutoReplyRule rule)
    {
        string? problem = null;
        if (rule.Reply.Length > 0)
        {
            // The reply is written as SEND takes it (\r for Return), so one decoder for both.
            if (!Scripting.ScriptStringEscapes.TryDecode(rule.Reply, out string decoded, out string? error))
            {
                problem = "the reply has a bad escape: " + error;
            }
            else
            {
                try
                {
                    problem = await SendInputAsync(decoded).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // Not connected, or a file transfer owns the tab: said in words, not dropped.
                    problem = ex.Message;
                }
            }
        }

        ApplicationLogger.Log(LogCategory.Session, problem == null ? LogLevel.Info : LogLevel.Warn, "TerminalSession",
            "Automatic reply to '" + rule.Pattern + "'" + (problem == null ? " typed" : " not typed: " + problem));
        AutoReplyFired?.Invoke(rule, problem);
    }
}
