//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Core.Session;

/// <summary>
/// Types one piece of text into several tabs at once (ZOC's "send to all", PLAN.md item 23). The
/// one place this is done: the Type to All Tabs window and the SENDALL command both call it.
/// </summary>
public static class BroadcastInput
{
    /// <summary>
    /// What happened in one tab.
    /// </summary>
    public readonly struct Outcome
    {
        /// <summary>
        /// Creates an outcome.
        /// </summary>
        /// <param name="session">
        /// The tab's session.
        /// </param>
        /// <param name="problem">
        /// Null when the text was typed; else why not.
        /// </param>
        public Outcome(TerminalSession session, string? problem)
        {
            Session = session;
            Problem = problem;
        }

        /// <summary>
        /// The tab's session.
        /// </summary>
        public TerminalSession Session { get; }

        /// <summary>
        /// Null when the text was typed; else why not, in words.
        /// </summary>
        public string? Problem { get; }
    }

    /// <summary>
    /// Types the text into every connected session in the list, each the way SEND types (a 3270
    /// types into its fields, CR is its Enter key). A session that is not connected is skipped and
    /// says so; one that refuses (a locked 3270 keyboard, a file transfer) says why. One tab's
    /// refusal never stops the others.
    /// </summary>
    /// <param name="sessions">
    /// The sessions, in tab order.
    /// </param>
    /// <param name="text">
    /// The text, already decoded (a real CR for Return).
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels sends still waiting on a connection.
    /// </param>
    /// <returns>
    /// One outcome per session, in the same order.
    /// </returns>
    /// <remarks>
    /// All sends start together and are then awaited, so a slow serial line does not hold up the
    /// network tabs.
    /// </remarks>
    public static async Task<Outcome[]> SendToAllAsync(IReadOnlyList<TerminalSession> sessions, string text,
        CancellationToken cancellationToken = default)
    {
        if (sessions == null) throw new ArgumentNullException(nameof(sessions));
        text ??= string.Empty;

        var outcomes = new Outcome[sessions.Count];
        var sends = new Task<string?>?[sessions.Count];
        for (int i = 0; i < sessions.Count; i++)
        {
            TerminalSession session = sessions[i];
            if (!session.IsConnected)
            {
                outcomes[i] = new Outcome(session, "not connected");
                continue;
            }

            sends[i] = SendOneAsync(session, text, cancellationToken);
        }

        for (int i = 0; i < sends.Length; i++)
        {
            Task<string?>? send = sends[i];
            if (send == null) continue;
            outcomes[i] = new Outcome(sessions[i], await send.ConfigureAwait(false));
        }

        return outcomes;
    }

    /// <summary>
    /// A short report of a broadcast, one line per tab, for SENDALL and the window's status line.
    /// </summary>
    /// <param name="outcomes">
    /// The outcomes.
    /// </param>
    /// <param name="typed">
    /// Receives how many tabs the text was typed into.
    /// </param>
    /// <returns>
    /// The report.
    /// </returns>
    public static string Describe(Outcome[] outcomes, out int typed)
    {
        if (outcomes == null) throw new ArgumentNullException(nameof(outcomes));
        typed = 0;
        var sb = new StringBuilder();
        for (int i = 0; i < outcomes.Length; i++)
        {
            if (outcomes[i].Problem == null) typed++;
        }

        sb.Append("typed into ").Append(typed).Append(" of ").Append(outcomes.Length).Append(outcomes.Length == 1 ? " tab" : " tabs");
        for (int i = 0; i < outcomes.Length; i++)
        {
            sb.Append('\n').Append(outcomes[i].Session.Title).Append(": ")
              .Append(outcomes[i].Problem ?? "typed");
        }

        return sb.ToString();
    }

    private static async Task<string?> SendOneAsync(TerminalSession session, string text, CancellationToken cancellationToken)
    {
        try
        {
            return await session.SendInputAsync(text, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // A file transfer owning the tab, or a connection that dropped mid-send: reported for
            // that tab, in words, and the other tabs carry on.
            return ex.Message;
        }
    }
}
