//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Protocols;

/// <summary>
/// One automatic reply of a connection: when the text appears on the screen, type the reply (or
/// run a script). The idea is from ZOC's "auto reply" (PLAN.md item 23, chosen by Ronny on
/// 22 November 2026).
/// </summary>
/// <remarks>
/// <para>
/// Plain data, so it is saved in the connection list (HostConfiguration.AutoReplies) and carried
/// on <see cref="ConnectionFactory.ConnectionParameters.AutoReplies"/> to whichever host opens the
/// tab. It lives here, beside the connection parameters, because this project references nothing
/// and the parameters must be able to carry it. The watching is done in RetroTerm.Core
/// (AutoReplyWatcher, on the session thread).
/// </para>
/// <para>
/// When a rule fires is described on AutoReplyWatcher; in short, a rule fires once each time its
/// text APPEARS, never again and again while the text simply stays on the screen.
/// </para>
/// </remarks>
public sealed class AutoReplyRule
{
    /// <summary>
    /// The text to look for on the screen. Empty never matches.
    /// </summary>
    public string Pattern { get; set; } = string.Empty;

    /// <summary>
    /// What to type when the text appears, written the way SEND takes it: <c>\r</c> is Return,
    /// <c>\n</c> line feed, <c>\t</c> Tab, <c>\e</c> Escape, <c>\x1b</c> a byte by number.
    /// </summary>
    public string Reply { get; set; } = string.Empty;

    /// <summary>
    /// A script from the script library to run instead of (after) typing the reply; null or
    /// empty for none. Only the RetroTerm window runs scripts; the headless session host types
    /// the reply and reports the script as not run.
    /// </summary>
    public string? Script { get; set; }

    /// <summary>
    /// Whether the rule is switched on. A switched-off rule is kept but never fires.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// False (the default): the text must be right before the cursor, the way a prompt such as
    /// <c>login:</c> or <c>Password:</c> is. True: the text may be anywhere on the screen.
    /// </summary>
    public bool Anywhere { get; set; }

    /// <summary>
    /// Whether upper and lower case count as the same letter.
    /// </summary>
    public bool IgnoreCase { get; set; }

    /// <summary>
    /// Fire at most once per connection (a login), instead of every time the text appears.
    /// </summary>
    public bool OncePerConnection { get; set; }

    /// <summary>
    /// A copy, so a list handed to a session cannot be changed under it by the dialog.
    /// </summary>
    /// <returns>
    /// The copy.
    /// </returns>
    public AutoReplyRule Copy()
    {
        return new AutoReplyRule
        {
            Pattern = Pattern,
            Reply = Reply,
            Script = Script,
            Enabled = Enabled,
            Anywhere = Anywhere,
            IgnoreCase = IgnoreCase,
            OncePerConnection = OncePerConnection,
        };
    }

    /// <summary>
    /// A copy of a whole list, or null for null.
    /// </summary>
    /// <param name="rules">
    /// The list, or null.
    /// </param>
    /// <returns>
    /// The copied list, or null.
    /// </returns>
    public static List<AutoReplyRule>? CopyList(IReadOnlyList<AutoReplyRule>? rules)
    {
        if (rules == null) return null;
        var copy = new List<AutoReplyRule>(rules.Count);
        for (int i = 0; i < rules.Count; i++)
        {
            if (rules[i] != null) copy.Add(rules[i].Copy());
        }

        return copy;
    }
}
