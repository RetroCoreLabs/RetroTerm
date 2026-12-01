//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// AUTOREPLY — list and change a tab's automatic replies (PLAN.md item 23), so a script and an MCP
/// client can do what the Automatic Replies window does.
/// </summary>
/// <remarks>
/// Changes the LIVE tab. With <c>save=true</c> the tab's rules (after the change) are also stored
/// with the tab's stored connection, as the window's Save does; a tab opened by quick connect has
/// no stored connection and is refused in words, before anything is changed. Saving needs the host
/// that knows which stored connection a tab came from: it hands that in through
/// <see cref="UseStore"/>. A host that never does (the headless session host) refuses save=true by
/// name. Added 1 December 2026 (Ronny).
/// </remarks>
public sealed class AutoReplyCommand : ISessionCommand
{
    private AutoReplyStore? _store;

    /// <summary>
    /// Gives a registry's AUTOREPLY the host's way of saving rules with a stored connection, so
    /// <c>save=true</c> works from a script and over MCP alike.
    /// </summary>
    /// <param name="registry">
    /// The registry AUTOREPLY is registered in.
    /// </param>
    /// <param name="store">
    /// The host's store.
    /// </param>
    public static void UseStore(CommandRegistry registry, AutoReplyStore store)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        if (store == null) throw new ArgumentNullException(nameof(store));
        if (!registry.TryGet("AUTOREPLY", out ISessionCommand command) || command is not AutoReplyCommand autoReply)
        {
            throw new ArgumentException("AUTOREPLY is not registered in this registry", nameof(registry));
        }

        autoReply._store = store;
    }

    /// <summary>
    /// The actions, in the order HELP lists them.
    /// </summary>
    public static readonly IReadOnlyList<string> Actions = new[] { "list", "add", "remove", "clear", "on", "off" };

    public string Name => "AUTOREPLY";
    public string Summary => "List or change this tab's automatic replies: when text appears on the screen, type an answer (this tab only, unless save=true stores them with the tab's stored connection)";
    public string Example => "AUTOREPLY add pattern=\"Password:\" reply=\"secret\\r\" once=true save=true";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("action", CommandParameterType.String, required: false, defaultValue: "list",
            "list, add, remove (by number), clear (all), on or off (switch one rule by number)",
            allowedValues: Actions),
        new CommandParameter("pattern", CommandParameterType.String, required: false, defaultValue: null,
            "add: the text to look for on the screen"),
        new CommandParameter("reply", CommandParameterType.String, required: false, defaultValue: null,
            "add: what to type, written as SEND takes it (\\r is Return); kept as written and decoded when it fires"),
        new CommandParameter("script", CommandParameterType.String, required: false, defaultValue: null,
            "add: a script from the library to run when it fires (only the RetroTerm window runs scripts)"),
        new CommandParameter("anywhere", CommandParameterType.Bool, required: false, defaultValue: "false",
            "add: true looks anywhere on the screen; false (default) only right before the cursor, like a prompt"),
        new CommandParameter("ignorecase", CommandParameterType.Bool, required: false, defaultValue: "false",
            "add: true makes upper and lower case the same"),
        new CommandParameter("once", CommandParameterType.Bool, required: false, defaultValue: "false",
            "add: true fires at most once per connection"),
        new CommandParameter("number", CommandParameterType.Int, required: false, defaultValue: null,
            "remove, on, off: the rule's number as list shows it (from 1)"),
        new CommandParameter("save", CommandParameterType.Bool, required: false, defaultValue: "false",
            "true also stores the tab's rules (after this change) with the tab's stored connection, so the next connect has them; refused when the tab was not opened from a stored connection"),
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        string action = (args.GetString("action") ?? "list").ToLowerInvariant();
        bool save = args.GetBool("save", false);

        // Refused BEFORE anything changes, so a refused save leaves the tab as it was.
        string? storedName = null;
        if (save)
        {
            if (_store == null)
            {
                return CommandResult.Fail("save=true cannot be done here: this host does not keep stored connections (use the RetroTerm window)");
            }

            storedName = _store.StoredConnectionOf(session);
            if (string.IsNullOrWhiteSpace(storedName))
            {
                return CommandResult.Fail("save=true refused: this tab was not opened from a stored connection (quick connect, or the connection was deleted), so there is nothing to save the rules with. Nothing was changed.");
            }
        }

        CommandResult result = await ChangeAsync(action, session, args).ConfigureAwait(false);
        if (!save || !result.Success) return result;

        List<AutoReplyRule> now = session.AutoReplies.GetRules();
        string? problem = await _store!.SaveAsync(session, now).ConfigureAwait(false);
        if (problem != null)
        {
            return CommandResult.Fail("the rules are in use on this tab, but saving them with " + storedName + " failed: " + problem, result.Output);
        }

        return CommandResult.Ok((result.Output ?? string.Empty) + "\nsaved with " + storedName);
    }

    private static async Task<CommandResult> ChangeAsync(string action, TerminalSession session, CommandArgs args)
    {
        List<AutoReplyRule> rules = session.AutoReplies.GetRules();

        switch (action)
        {
            case "list":
                return CommandResult.Ok(Describe(rules));

            case "add":
            {
                string pattern = args.GetString("pattern") ?? string.Empty;
                if (pattern.Length == 0) return CommandResult.Fail("add needs pattern= (the text to look for)");
                string reply = args.GetString("reply") ?? string.Empty;
                string? script = args.GetString("script");
                if (reply.Length == 0 && string.IsNullOrWhiteSpace(script))
                {
                    return CommandResult.Fail("add needs reply= or script= (a rule that does nothing is a mistake)");
                }

                if (!Scripting.ScriptStringEscapes.TryDecode(reply, out _, out string? error))
                {
                    return CommandResult.Fail("reply has a bad escape: " + error);
                }

                rules.Add(new AutoReplyRule
                {
                    Pattern = pattern,
                    Reply = reply,
                    Script = string.IsNullOrWhiteSpace(script) ? null : script.Trim(),
                    Anywhere = args.GetBool("anywhere", false),
                    IgnoreCase = args.GetBool("ignorecase", false),
                    OncePerConnection = args.GetBool("once", false),
                });
                await session.SetAutoRepliesAsync(rules).ConfigureAwait(false);
                return CommandResult.Ok("added rule " + rules.Count.ToString(CultureInfo.InvariantCulture) + "\n" + Describe(rules));
            }

            case "clear":
                await session.SetAutoRepliesAsync(null).ConfigureAwait(false);
                return CommandResult.Ok("no automatic replies");

            case "remove":
            case "on":
            case "off":
            {
                int number = args.GetInt("number", 0);
                if (number < 1 || number > rules.Count)
                {
                    return CommandResult.Fail(action + " needs number= from 1 to " + rules.Count.ToString(CultureInfo.InvariantCulture)
                        + " (this tab has " + rules.Count.ToString(CultureInfo.InvariantCulture) + " rules)");
                }

                if (action == "remove") rules.RemoveAt(number - 1);
                else rules[number - 1].Enabled = action == "on";
                await session.SetAutoRepliesAsync(rules).ConfigureAwait(false);
                return CommandResult.Ok(Describe(rules));
            }

            default:
                return CommandResult.Fail("unknown action '" + action + "' - use list, add, remove, clear, on or off");
        }
    }

    /// <summary>
    /// The rules as numbered lines, one per rule.
    /// </summary>
    /// <param name="rules">
    /// The rules.
    /// </param>
    /// <returns>
    /// The text; "no automatic replies" for none.
    /// </returns>
    public static string Describe(IReadOnlyList<AutoReplyRule> rules)
    {
        if (rules.Count == 0) return "no automatic replies";
        var sb = new StringBuilder();
        for (int i = 0; i < rules.Count; i++)
        {
            AutoReplyRule rule = rules[i];
            if (i > 0) sb.Append('\n');
            sb.Append(i + 1).Append(". ").Append(rule.Enabled ? "on " : "off").Append("  \"").Append(rule.Pattern).Append('"')
              .Append(rule.Anywhere ? " anywhere" : " before cursor");
            if (rule.IgnoreCase) sb.Append(", any case");
            if (rule.OncePerConnection) sb.Append(", once");
            if (rule.Reply.Length > 0) sb.Append(" -> \"").Append(rule.Reply).Append('"');
            if (!string.IsNullOrWhiteSpace(rule.Script)) sb.Append(" -> script ").Append(rule.Script);
        }

        return sb.ToString();
    }
}

/// <summary>
/// How a host saves a tab's automatic replies with the stored connection the tab was opened from.
/// Handed to AUTOREPLY with <see cref="AutoReplyCommand.UseStore"/>; only the host knows which
/// stored connection a tab belongs to.
/// </summary>
public sealed class AutoReplyStore
{
    private readonly Func<TerminalSession, string?> _storedConnectionOf;
    private readonly Func<TerminalSession, List<AutoReplyRule>, Task<string?>> _save;

    /// <summary>
    /// Creates the store.
    /// </summary>
    /// <param name="storedConnectionOf">
    /// The name of the stored connection a tab's session was opened from, or null for none.
    /// </param>
    /// <param name="save">
    /// Saves the rules with that stored connection; returns null when saved, else why not.
    /// </param>
    public AutoReplyStore(Func<TerminalSession, string?> storedConnectionOf, Func<TerminalSession, List<AutoReplyRule>, Task<string?>> save)
    {
        _storedConnectionOf = storedConnectionOf ?? throw new ArgumentNullException(nameof(storedConnectionOf));
        _save = save ?? throw new ArgumentNullException(nameof(save));
    }

    /// <summary>
    /// The stored connection a tab's session was opened from.
    /// </summary>
    /// <param name="session">
    /// The tab's session.
    /// </param>
    /// <returns>
    /// Its name, or null when it has none.
    /// </returns>
    public string? StoredConnectionOf(TerminalSession session) => _storedConnectionOf(session);

    /// <summary>
    /// Saves rules with the tab's stored connection.
    /// </summary>
    /// <param name="session">
    /// The tab's session.
    /// </param>
    /// <param name="rules">
    /// The rules.
    /// </param>
    /// <returns>
    /// Null when saved, else why not in words.
    /// </returns>
    public Task<string?> SaveAsync(TerminalSession session, List<AutoReplyRule> rules) => _save(session, rules);
}

/// <summary>
/// SENDALL — type the same text into every connected tab at once (PLAN.md item 23, ZOC's "send to
/// all"). The tab the command runs in is one of them.
/// </summary>
public sealed class SendAllCommand : ISessionCommand
{
    private readonly Func<IReadOnlyList<TerminalSession>> _allSessions;

    /// <summary>
    /// Creates the command.
    /// </summary>
    /// <param name="allSessions">
    /// Every open tab's session, in tab order; supplied by the host that owns the tabs.
    /// </param>
    public SendAllCommand(Func<IReadOnlyList<TerminalSession>> allSessions)
    {
        _allSessions = allSessions ?? throw new ArgumentNullException(nameof(allSessions));
    }

    public string Name => "SENDALL";
    public string Summary => "Type the same text into every connected tab at once, as SEND types it; says which tabs took it";
    public string Example => "SENDALL \"WHO\\r\"";
    public bool ProducesOutput => true;

    // Each tab is checked on its own (a file transfer in one tab refuses only that tab), so the
    // dispatcher's whole-command refusal for the tab it runs in is not wanted here.
    public bool TypesIntoTheTab => false;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("text", CommandParameterType.String, required: true, defaultValue: null,
            "The text to type, verbatim. Escapes: \\r \\n \\t \\e (ESC) \\xHH (hex) \\NNN (octal)",
            decodeEscapes: true)
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        string text = args.GetString("text") ?? string.Empty;
        IReadOnlyList<TerminalSession> sessions = _allSessions();
        if (sessions.Count == 0) return CommandResult.Fail("there are no tabs");

        BroadcastInput.Outcome[] outcomes = await BroadcastInput.SendToAllAsync(sessions, text, cancellationToken).ConfigureAwait(false);
        string report = BroadcastInput.Describe(outcomes, out int typed);
        return typed > 0 ? CommandResult.Ok(report) : CommandResult.Fail(report);
    }

    /// <summary>
    /// Adds SENDALL to a registry, for the script DSL and MCP alike.
    /// </summary>
    /// <param name="registry">
    /// The registry.
    /// </param>
    /// <param name="allSessions">
    /// Every open tab's session.
    /// </param>
    public static void RegisterAll(CommandRegistry registry, Func<IReadOnlyList<TerminalSession>> allSessions)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        registry.Register(new SendAllCommand(allSessions));
    }
}
