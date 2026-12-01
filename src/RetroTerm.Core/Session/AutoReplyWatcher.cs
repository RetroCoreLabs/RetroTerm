//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Session;

/// <summary>
/// Watches one session's screen for its automatic replies (<see cref="AutoReplyRule"/>) and says
/// which rules have just fired. ZOC's "auto reply", PLAN.md item 23.
/// </summary>
/// <remarks>
/// <para><b>When a rule fires</b></para>
/// <para>
/// A rule fires when its text APPEARS, once, and not again while the text simply stays where it
/// is. Firing on "is the text on the screen" would type the answer after every byte the host sent
/// for as long as the prompt stayed visible.
/// </para>
/// <para>
/// A prompt rule (the default) looks only at the cursor's row, left of the cursor, with blanks at
/// its end ignored on both sides: <c>Password:</c> matches a row reading <c>Password: </c> with
/// the cursor after the blank. It fires when that becomes true and is armed again when it stops
/// being true - which happens as soon as the host echoes the answer or moves to a new line. So a
/// second <c>Password:</c> prompt after a wrong password is answered again, as it should be.
/// </para>
/// <para>
/// An anywhere rule counts how many times its text is on the screen (row by row; text broken over
/// two rows is not seen). It fires when the count goes up and remembers the new count; when the
/// count goes down it just remembers it. The limit of counting: if in ONE batch of host data an
/// old copy scrolls off the top while a new copy appears, the count does not change and the new
/// copy is missed. A prompt rule has no such limit, which is why prompt is the default.
/// </para>
/// <para>
/// A rule marked once-per-connection fires at most once until <see cref="ResetForNewConnection"/>
/// (called by the session when it connects) or until the rules are replaced.
/// </para>
/// <para><b>Threads</b></para>
/// <para>
/// <see cref="CheckOnSessionThread"/> runs on the session pump, the only thread that may read the
/// buffer (SessionPump.cs, the thread rule). The rules can be replaced from any thread (the dialog,
/// MCP); a lock covers the rule list and the per-rule memory, and holding it costs one screen scan.
/// </para>
/// </remarks>
public sealed class AutoReplyWatcher
{
    private readonly object _gate = new object();

    // The rules, a private copy (AutoReplyRule.CopyList), and per rule what was seen last time.
    private AutoReplyRule[] _rules = Array.Empty<AutoReplyRule>();
    private bool[] _promptShowing = Array.Empty<bool>();
    private int[] _lastCount = Array.Empty<int>();
    private bool[] _firedThisConnection = Array.Empty<bool>();
    private bool _anyEnabled;

    /// <summary>
    /// A copy of the rules in force now.
    /// </summary>
    /// <returns>
    /// The rules, in their order; an empty list when there are none.
    /// </returns>
    public List<AutoReplyRule> GetRules()
    {
        lock (_gate)
        {
            return AutoReplyRule.CopyList(_rules) ?? new List<AutoReplyRule>();
        }
    }

    /// <summary>
    /// Whether any rule is switched on. Read without the lock; being one check late is harmless.
    /// </summary>
    public bool HasEnabledRules => System.Threading.Volatile.Read(ref _anyEnabled);

    /// <summary>
    /// Replaces the rules. Everything remembered about the old ones is forgotten.
    /// </summary>
    /// <param name="rules">
    /// The new rules, copied; null or empty for none.
    /// </param>
    /// <remarks>
    /// What is on the screen at this moment counts as already seen, on the next check: the rules
    /// start "armed" and a prompt that is already showing is answered. That is deliberate - a rule
    /// added while the host is sitting at <c>login:</c> should answer it.
    /// </remarks>
    public void SetRules(IReadOnlyList<AutoReplyRule>? rules)
    {
        List<AutoReplyRule> copy = AutoReplyRule.CopyList(rules) ?? new List<AutoReplyRule>();
        lock (_gate)
        {
            _rules = copy.ToArray();
            _promptShowing = new bool[_rules.Length];
            _lastCount = new int[_rules.Length];
            _firedThisConnection = new bool[_rules.Length];
            bool any = false;
            for (int i = 0; i < _rules.Length; i++)
            {
                if (_rules[i].Enabled && _rules[i].Pattern.Length > 0) any = true;
            }

            System.Threading.Volatile.Write(ref _anyEnabled, any);
        }
    }

    /// <summary>
    /// Forgets what was seen and which once-per-connection rules have fired: a new connection
    /// starts with every rule armed.
    /// </summary>
    public void ResetForNewConnection()
    {
        lock (_gate)
        {
            Array.Clear(_promptShowing, 0, _promptShowing.Length);
            Array.Clear(_lastCount, 0, _lastCount.Length);
            Array.Clear(_firedThisConnection, 0, _firedThisConnection.Length);
        }
    }

    /// <summary>
    /// Looks at the screen and adds every rule that fires now to <paramref name="fired"/>. MUST run
    /// on the session pump.
    /// </summary>
    /// <param name="buffer">
    /// The screen.
    /// </param>
    /// <param name="cursorRow">
    /// The cursor's row, from 0.
    /// </param>
    /// <param name="cursorColumn">
    /// The cursor's column, from 0.
    /// </param>
    /// <param name="fired">
    /// Receives a copy of each rule that fired, in rule order.
    /// </param>
    public void CheckOnSessionThread(TerminalBuffer buffer, int cursorRow, int cursorColumn, List<AutoReplyRule> fired)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (!HasEnabledRules) return;

        string beforeCursor = string.Empty;
        if (cursorRow >= 0 && cursorRow < buffer.Height)
        {
            string row = ScreenReader.GetRowText(buffer, cursorRow, stripTrailing: false);
            int end = Math.Min(Math.Max(cursorColumn, 0), row.Length);
            beforeCursor = row.Substring(0, end);
        }

        // The whole screen is read only when an anywhere rule needs it.
        string? screen = null;
        lock (_gate)
        {
            for (int i = 0; i < _rules.Length; i++)
            {
                if (_rules[i].Anywhere && _rules[i].Enabled)
                {
                    screen = ScreenReader.GetScreenText(buffer, stripTrailingBlanks: true);
                    break;
                }
            }
        }

        Check(beforeCursor, screen ?? string.Empty, fired);
    }

    /// <summary>
    /// The matching itself, on text: what is left of the cursor on its row, and the whole screen.
    /// </summary>
    /// <param name="beforeCursor">
    /// The cursor row's text left of the cursor.
    /// </param>
    /// <param name="screen">
    /// The screen's text, rows separated by line feeds (only read by anywhere rules).
    /// </param>
    /// <param name="fired">
    /// Receives a copy of each rule that fired, in rule order.
    /// </param>
    /// <remarks>
    /// Public so the rules about firing can be tested without a terminal; the session calls
    /// <see cref="CheckOnSessionThread"/>.
    /// </remarks>
    public void Check(string beforeCursor, string screen, List<AutoReplyRule> fired)
    {
        if (fired == null) throw new ArgumentNullException(nameof(fired));
        beforeCursor ??= string.Empty;
        screen ??= string.Empty;
        string trimmedBefore = beforeCursor.TrimEnd(' ');

        lock (_gate)
        {
            for (int i = 0; i < _rules.Length; i++)
            {
                AutoReplyRule rule = _rules[i];
                if (!rule.Enabled || rule.Pattern.Length == 0) continue;

                StringComparison comparison = rule.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                bool fires;
                if (rule.Anywhere)
                {
                    int count = CountOccurrences(screen, rule.Pattern, comparison);
                    fires = count > _lastCount[i];
                    _lastCount[i] = count;
                }
                else
                {
                    string pattern = rule.Pattern.TrimEnd(' ');
                    bool showing = pattern.Length > 0 && trimmedBefore.EndsWith(pattern, comparison);
                    fires = showing && !_promptShowing[i];
                    _promptShowing[i] = showing;
                }

                if (!fires) continue;
                if (rule.OncePerConnection)
                {
                    if (_firedThisConnection[i]) continue;
                    _firedThisConnection[i] = true;
                }

                fired.Add(rule.Copy());
            }
        }
    }

    /// <summary>
    /// How many times a text occurs, not overlapping.
    /// </summary>
    /// <param name="text">
    /// Where to look.
    /// </param>
    /// <param name="pattern">
    /// What to look for; not empty.
    /// </param>
    /// <param name="comparison">
    /// Case rule.
    /// </param>
    /// <returns>
    /// The count.
    /// </returns>
    private static int CountOccurrences(string text, string pattern, StringComparison comparison)
    {
        int count = 0;
        int at = 0;
        while (at <= text.Length - pattern.Length)
        {
            int found = text.IndexOf(pattern, at, comparison);
            if (found < 0) break;
            count++;
            at = found + pattern.Length;
        }

        return count;
    }
}
