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
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// CUT: the cut of a rectangle on a 3270 screen - gives back the rectangle's text, as Copy takes
/// it, then blanks the cells of it that the operator may type into (PLAN.md Q5a, 27 December 2026).
/// </summary>
/// <remarks>
/// The blanking is the terminal's (<see cref="ICutTerminal"/>), the same call the window's Cut
/// makes with its selection, so the two cannot differ. Over MCP and in a script the text comes back
/// as the command's output, since there is no clipboard to put it on.
/// </remarks>
public sealed class CutCommand : ISessionCommand
{
    /// <inheritdoc/>
    public string Name => "CUT";

    /// <inheritdoc/>
    public string Summary => "Cut a rectangle of a 3270 screen: gives back its text and blanks the cells of it in fields you may type into";

    /// <inheritdoc/>
    public string Example => "CUT top=5 left=10 bottom=6 right=30";

    /// <inheritdoc/>
    public bool ProducesOutput => true;

    /// <inheritdoc/>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("top", CommandParameterType.Int, required: true, defaultValue: null,
            "The rectangle's first row, counted from 1"),
        new CommandParameter("left", CommandParameterType.Int, required: true, defaultValue: null,
            "The rectangle's first column, counted from 1"),
        new CommandParameter("bottom", CommandParameterType.Int, required: true, defaultValue: null,
            "The rectangle's last row, counted from 1"),
        new CommandParameter("right", CommandParameterType.Int, required: true, defaultValue: null,
            "The rectangle's last column, counted from 1"),
    };

    /// <inheritdoc/>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        if (session.Emulator is not ICutTerminal cut)
        {
            return Task.FromResult(CommandResult.Fail("CUT: only an IBM 3270 tab can cut; this tab is " + session.Emulator.GetType().Name));
        }

        int top = args.GetInt("top", 0);
        int left = args.GetInt("left", 0);
        int bottom = args.GetInt("bottom", 0);
        int right = args.GetInt("right", 0);
        return session.RunOnSessionThreadAsync(() => Cut(session, cut, top, left, bottom, right));
    }

    private static CommandResult Cut(TerminalSession session, ICutTerminal cut, int top, int left, int bottom, int right)
    {
        TerminalBuffer buffer = session.Emulator.GetBuffer();
        if (top < 1 || left < 1 || bottom < top || right < left || bottom > buffer.Height || right > buffer.Width)
        {
            return CommandResult.Fail("CUT: rows " + top + " to " + bottom + " and columns " + left + " to " + right
                + " are not a rectangle on the " + buffer.Height.ToString(CultureInfo.InvariantCulture)
                + " by " + buffer.Width.ToString(CultureInfo.InvariantCulture) + " screen");
        }

        // The text first, as the window copies before it cuts, by the rectangle rule Copy uses
        // (SelectionManager.GetRectangularSelection): every cell, rows joined by line breaks, the
        // right half of a wide character left out.
        var text = new StringBuilder((bottom - top + 1) * (right - left + 2));
        var runs = new List<CellRun>(bottom - top + 1);
        for (int row = top - 1; row < bottom; row++)
        {
            for (int column = left - 1; column < right; column++)
            {
                if (buffer.TryGetCell(row, column, out TerminalCell cell) && !cell.IsWideTrail)
                {
                    text.Append(cell.GetString());
                }
            }

            if (row < bottom - 1)
            {
                text.Append('\n');
            }

            runs.Add(new CellRun(row, left - 1, right - 1));
        }

        int blanked = cut.CutCells(runs);
        return CommandResult.Ok(text.ToString() + "\n[" + blanked.ToString(CultureInfo.InvariantCulture)
            + (blanked == 1 ? " cell" : " cells") + " blanked]");
    }
}
