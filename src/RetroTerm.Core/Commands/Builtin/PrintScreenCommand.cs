//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// PRINTSCREEN — print the 3270 screen to a PDF, the system printer or a text file, one page with
/// a heading line holding the tab's name, the host and the date and time
/// (VISTA-TN3270-ANALYSIS.md section 2.8).
/// </summary>
/// <remarks>
/// The printing is the terminal's own (IScreenPrintTerminal, the 3270 local copy), through the
/// same output classes the 3287 printer writes its jobs with. The View menu's "Print Screen to
/// PDF" and "Print Screen to Printer" call <see cref="PrintAsync"/>, so the menu, the script DSL
/// and MCP all print the same way.
/// </remarks>
public sealed class PrintScreenCommand : ISessionCommand
{
    /// <summary>
    /// Where PRINTSCREEN can print. Declared once on the parameter, so the script parser, the
    /// dispatch check and the MCP tool list refuse any other word by name.
    /// </summary>
    public static readonly IReadOnlyList<string> Outputs = new[] { "pdf", "printer", "text" };

    public string Name => "PRINTSCREEN";
    public string Summary => "Print the 3270 screen, one page with a heading (tab name, host, date and time), to a PDF file, the system printer or a text file";
    public string Example => "PRINTSCREEN output=pdf";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("output", CommandParameterType.String, required: false, defaultValue: "pdf",
            "pdf (a PDF file in the printer folder), printer (the PDF is sent to the system printer) or text (a text file)",
            allowedValues: Outputs)
    };

    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
        => PrintAsync(session, args.GetString("output", "pdf")!);

    /// <summary>
    /// The heading text for a session's printed screen: the tab's title, and the connection
    /// when it says something the title does not.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <returns>
    /// The heading, without the date and time.
    /// </returns>
    public static string HeadingFor(TerminalSession session)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        string title = session.Title ?? string.Empty;
        string? host = session.Connection?.Description;
        if (string.IsNullOrWhiteSpace(host) || title.Contains(host, StringComparison.OrdinalIgnoreCase))
        {
            return title;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            return host;
        }

        return title + " - " + host;
    }

    /// <summary>
    /// Prints a session's screen.
    /// </summary>
    /// <param name="session">
    /// The session whose screen is printed.
    /// </param>
    /// <param name="output">
    /// pdf, printer or text; any other word is refused by name.
    /// </param>
    /// <returns>
    /// What was printed and where, or why not.
    /// </returns>
    public static async Task<CommandResult> PrintAsync(TerminalSession session, string output)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        string? word = null;
        for (int i = 0; i < Outputs.Count; i++)
        {
            if (string.Equals(Outputs[i], output, StringComparison.OrdinalIgnoreCase))
            {
                word = Outputs[i];
            }
        }

        if (word == null)
        {
            return CommandResult.Fail($"output '{output}' is not valid — use pdf, printer or text");
        }

        if (session.Emulator is not IScreenPrintTerminal printer)
        {
            return CommandResult.Fail("this tab's terminal (" + session.Emulator.GetType().Name + ") cannot print its screen; PRINTSCREEN is for a 3270 display");
        }

        string heading = HeadingFor(session);
        DateTime now = DateTime.Now;
        try
        {
            string where = await session.RunOnSessionThreadAsync(() => printer.PrintScreen(word, heading, now)).ConfigureAwait(false);
            return CommandResult.Ok("screen printed to " + where);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
        {
            // A folder that cannot be written, or no program registered to print PDFs: said, not
            // swallowed.
            return CommandResult.Fail("screen not printed: " + ex.Message);
        }
    }
}
