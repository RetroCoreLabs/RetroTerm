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
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// PRINTSCREEN — print the screen of any terminal (3270, VT, TDV and the rest) to a PDF, the
/// system printer or a text file: one page with a heading line holding the tab's name, the host
/// and the date and time (VISTA-TN3270-ANALYSIS.md section 2.8; every terminal type, Ronny, 30
/// November 2026).
/// </summary>
/// <remarks>
/// The printing is <see cref="ScreenPrinter.Print"/>, the one print path every terminal shares.
/// The View menu's "Print Screen to PDF" and "Print Screen to Printer" call
/// <see cref="PrintAsync(TerminalSession, string, bool)"/> with byPerson true, so the menu, the
/// script DSL and MCP all print the same way; only the menu may then show the after-print window.
/// </remarks>
public sealed class PrintScreenCommand : ISessionCommand
{
    public string Name => "PRINTSCREEN";
    public string Summary => "Print the screen, one page with a heading (tab name, host, date and time), to a PDF file, the system printer or a text file";
    public string Example => "PRINTSCREEN output=pdf";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("output", CommandParameterType.String, required: false, defaultValue: "pdf",
            "pdf (a PDF file in the printer folder), printer (the PDF is sent to the system printer) or text (a text file)",
            allowedValues: ScreenPrinter.Outputs)
    };

    // A script or MCP run: never a window.
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
        => PrintAsync(session, args.GetString("output", "pdf")!, false);

    /// <summary>
    /// Prints a session's screen for a script or MCP run.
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
    public static Task<CommandResult> PrintAsync(TerminalSession session, string output)
        => PrintAsync(session, output, false);

    /// <summary>
    /// Prints a session's screen.
    /// </summary>
    /// <param name="session">
    /// The session whose screen is printed.
    /// </param>
    /// <param name="output">
    /// pdf, printer or text; any other word is refused by name.
    /// </param>
    /// <param name="byPerson">
    /// True from the window's menu (the after-print setting may show its window); false for a
    /// script or MCP run.
    /// </param>
    /// <returns>
    /// What was printed and where, or why not.
    /// </returns>
    public static async Task<CommandResult> PrintAsync(TerminalSession session, string output, bool byPerson)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        string? word = ScreenPrinter.Normalise(output);
        if (word == null)
        {
            return CommandResult.Fail($"output '{output}' is not valid — use pdf, printer or text");
        }

        DateTime now = DateTime.Now;
        try
        {
            string where = await session.RunOnSessionThreadAsync(() => ScreenPrinter.Print(session, word, byPerson, now)).ConfigureAwait(false);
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
