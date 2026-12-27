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
using RetroTerm.Core.Transfer;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// HOSTVIEW: the IBM Host Files window's View as a command - receives a host data set as text and
/// gives it back as the command's output, with no PC file (PLAN.md Q5c; Ronny, 27 December 2026).
/// </summary>
/// <remarks>
/// It runs <see cref="HostFileTransfer.ViewAsync(TerminalSession, HostFileTransferHost, string?, int, CancellationToken)"/>,
/// the very call the window's View makes, so the name check, the ready check, the transfer and the
/// clean-up after it (TSO's READY again and Clear) cannot differ between the two.
/// </remarks>
public sealed class HostViewCommand : ISessionCommand
{
    /// <inheritdoc/>
    public string Name => "HOSTVIEW";

    /// <inheritdoc/>
    public bool TypesIntoTheTab => true;

    /// <inheritdoc/>
    public string Summary => "Receive an IBM host data set as text and give it back as the output, as the Host Files window's View does (the host must be ready)";

    /// <inheritdoc/>
    public string Example => "HOSTVIEW HERC01.DEMO.CNTL(HELLO)";

    /// <inheritdoc/>
    public bool CanTimeOut => true;

    /// <inheritdoc/>
    public bool ProducesOutput => true;

    /// <inheritdoc/>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("dataset", CommandParameterType.String, required: true, defaultValue: null,
            "The host data set; without quotes TSO puts the user id in front"),
        new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "120000",
            "Give up waiting for the host after this many milliseconds"),
        HostFileTransfer.HostParameter(),
    };

    /// <inheritdoc/>
    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        string? badHost = HostFileTransfer.HostFromArgs(session, args, out HostFileTransferHost host);
        if (badHost != null)
        {
            return CommandResult.Fail(badHost);
        }

        HostFilesOutcome outcome = await HostFileTransfer.ViewAsync(session, host, args.GetString("dataset"),
            args.GetInt("timeout", HostFileTransfer.DefaultTimeoutMs), cancellationToken).ConfigureAwait(false);
        CommandResult result = outcome.Success && outcome.Text != null ? CommandResult.Ok(outcome.Text) : CommandResult.Fail(outcome.Message);
        result.Elapsed = clock.Elapsed;
        return result;
    }
}
