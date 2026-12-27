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
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// SENDSECRET: types a password, as SEND types text, from where a recorded script keeps it -
/// Windows Data Protection (windows=), XOR 127 and base64 (xor127=), or by asking the person at the
/// screen when the line runs (ask=). Exactly one of the three is given. The rule is Ronny's, of
/// 27 December 2026 (<see cref="ScriptSecret"/>); MACRO writes these lines.
/// </summary>
/// <remarks>
/// The password never appears in the command's output or in an error, so a script log or an MCP
/// answer does not carry it.
/// </remarks>
public sealed class SendSecretCommand : ISessionCommand
{
    /// <inheritdoc/>
    public string Name => "SENDSECRET";

    /// <inheritdoc/>
    public bool TypesIntoTheTab => true;

    /// <inheritdoc/>
    public string Summary => "Type a password kept in the script (windows= or xor127=), or ask for it when the line runs (ask=)";

    /// <inheritdoc/>
    public string Example => "SENDSECRET ask=\"Password for TSO\"";

    /// <inheritdoc/>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("windows", CommandParameterType.String, required: false, defaultValue: null,
            "The password kept with Windows Data Protection, base64; only the Windows user who recorded it can read it"),
        new CommandParameter("xor127", CommandParameterType.String, required: false, defaultValue: null,
            "The password as XOR 127 then base64 - unsafe, anyone with the script can read it"),
        new CommandParameter("ask", CommandParameterType.String, required: false, defaultValue: null,
            "No password is kept: this question is asked when the line runs"),
    };

    /// <inheritdoc/>
    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        string? windows = args.GetString("windows");
        string? xor127 = args.GetString("xor127");
        string? ask = args.GetString("ask");
        int given = (windows != null ? 1 : 0) + (xor127 != null ? 1 : 0) + (ask != null ? 1 : 0);
        if (given != 1)
        {
            return CommandResult.Fail("SENDSECRET: give exactly one of windows=, xor127= or ask=");
        }

        string? secret;
        if (windows != null)
        {
            if (!ScriptSecret.TryReadWindows(windows, out secret, out string? why))
            {
                return CommandResult.Fail("SENDSECRET: " + why);
            }
        }
        else if (xor127 != null)
        {
            if (!ScriptSecret.TryReadXor127(xor127, out secret))
            {
                return CommandResult.Fail("SENDSECRET: the xor127= password is not base64");
            }
        }
        else
        {
            ISecretPrompt? prompt = ScriptSecret.Prompt;
            if (prompt == null)
            {
                return CommandResult.Fail("SENDSECRET: the script asks for a password (" + ask + "), and there is no window here to ask in");
            }

            secret = await prompt.AskAsync(ask!, cancellationToken).ConfigureAwait(false);
            if (secret == null)
            {
                return CommandResult.Fail("SENDSECRET: the password was not given (" + ask + ")");
            }
        }

        string? refused = await session.SendInputAsync(secret!, cancellationToken).ConfigureAwait(false);
        return refused == null ? CommandResult.Ok() : CommandResult.Fail(refused);
    }
}
