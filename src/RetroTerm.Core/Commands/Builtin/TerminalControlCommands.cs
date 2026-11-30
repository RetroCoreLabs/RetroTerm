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
using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// Terminal control and logging commands: RESET, CLEAR, ECHO, SNAPSHOT,
/// LOGSTART/LOGSTOP. Registered by BuiltinCommands.RegisterAll.
/// </summary>
public static class TerminalControlCommands
{
    public static void RegisterAll(CommandRegistry registry)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        registry.Register(new EmulationCommand());
        registry.Register(new FontCommand());
        registry.Register(new ColourSchemeCommand());
        registry.Register(new ResetCommand());
        registry.Register(new ClearCommand());
        registry.Register(new EchoCommand());
        registry.Register(new SnapshotCommand());
        registry.Register(new LogStartCommand());
        registry.Register(new LogStopCommand());
    }
}

/// <summary>
/// EMULATION — change which terminal is decoding the bytes, without dropping the connection.
/// </summary>
/// <remarks>
/// The type is usually discovered to be wrong AFTER logging in, and nothing about the socket cares
/// which terminal is on this end - so this changes the terminal and leaves the line alone.
/// The screen, cursor and scrollback come across. Graphics do not, because the terminal being
/// switched to may have no bitmap at all; the reply says so when there were any.
/// </remarks>
public sealed class EmulationCommand : ISessionCommand
{
    public string Name => "EMULATION";
    public bool TypesIntoTheTab => true;
    public string Summary => "Change the terminal type on a live connection, keeping the screen and the connection";
    public string Example => "EMULATION type=TDV2200";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("type", CommandParameterType.String, required: true, defaultValue: null,
            "Terminal type: VT100, VT220, VT320, VT340, VT420, VT52, VT102, VT240, XTERM, XTERM-256COLOR, TDV1200, TDV2215, TDV2200, TEK4014")
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var type = args.GetString("type")!;

        if (!Configuration.EmulatorFactory.IsSupported(type))
        {
            return CommandResult.Fail(
                $"'{type}' is not a terminal type this program has — try one of: " +
                string.Join(", ", Configuration.EmulatorFactory.AvailableEmulators));
        }

        // Already that terminal: say so plainly rather than rebuilding it and throwing the screen
        // through a copy for nothing.
        if (string.Equals(session.Emulator.Profile.Name, type, StringComparison.OrdinalIgnoreCase))
        {
            return CommandResult.Ok($"already {type}");
        }

        bool hadGraphics = session.Emulator.Graphics?.HasAnythingToDraw() == true;

        var replacement = Configuration.EmulatorFactory.CreateForReplacement(
            type, session.Emulator.Width, session.Emulator.Height);

        await session.ChangeEmulatorAsync(replacement).ConfigureAwait(false);

        var message = $"terminal is now {type} ({replacement.Width}x{replacement.Height})";
        if (hadGraphics)
        {
            // Said out loud, because a picture disappearing with no explanation reads as a fault.
            message += " — the graphics were dropped, they cannot follow to a different terminal";
        }

        return CommandResult.Ok(message);
    }
}

/// <summary>
/// FONT — show or change the font this tab draws in, connected or not, redrawn at once.
/// </summary>
/// <remarks>
/// The same rule as the font of CONNECT, CONNSAVE, terminal_open and the Manage Connections
/// window (Configuration.TerminalFontChoices): the names the tab's terminal offers, refused by
/// name otherwise. It changes this tab only; the saved connection keeps its own font until
/// CONNSAVE font=... or the window changes it.
/// </remarks>
public sealed class FontCommand : ISessionCommand
{
    public string Name => "FONT";
    public bool TypesIntoTheTab => false;
    public string Summary => "Show the fonts this tab's terminal offers, or draw the tab in another one at once";
    public string Example => "FONT name=\"IBM 3191\"";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("name", CommandParameterType.String, required: false, defaultValue: null,
            "The font: " + string.Join(", ", Configuration.TerminalFontChoices.AllNames)
            + " (each terminal offers some of them), any installed monospaced font by name (Consolas), or a font file "
            + "loaded in Manage Connections (file:name.ttf). Without a name or a size the tab's font is shown"),

        // The size (Ronny, 30 November 2026), the same rule as CONNECT's font_size.
        Configuration.TerminalFontChoices.SizeParameter(),
    };

    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        string terminal = session.Emulator.Profile.Name;
        string[] offered = Configuration.TerminalFontChoices.Offered(terminal);
        bool sizeGiven = args.Contains(Configuration.TerminalFontChoices.SizeArgument);
        if (!args.Contains("name") && !sizeGiven)
        {
            string current = session.Emulator.Font;
            string size = Configuration.TerminalFontChoices.IsDotFont(current)
                ? "no size: drawn dot for dot"
                : "size " + (session.Emulator.FontSize ?? Configuration.TerminalFontChoices.DefaultSize).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string? missing = Configuration.TerminalFontChoices.MissingNote(terminal, session.Emulator.FontName);
            return Task.FromResult(CommandResult.Ok("font: " + current + ", " + size + " (" + terminal + " offers "
                + string.Join(", ", offered) + " and any installed monospaced font; the default is " + offered[0] + ")"
                + (missing == null ? string.Empty : "; " + missing)));
        }

        // The tab's terminal decides; a font it does not offer is refused by name.
        string? font = session.Emulator.FontName;
        if (args.Contains("name"))
        {
            string? problem = Configuration.TerminalFontChoices.Check(terminal, args.GetString("name"), out font);
            if (problem != null)
            {
                return Task.FromResult(CommandResult.Fail(problem));
            }
        }

        // The size is checked against the font the tab will draw in, so a size for a dot font is
        // refused by name. A font change alone keeps the size the tab had.
        double? fontSize = session.Emulator.FontSize;
        string resolved = Configuration.TerminalFontChoices.Resolve(terminal, font);
        if (sizeGiven)
        {
            string? sizeProblem = Configuration.TerminalFontChoices.CheckSize(resolved, args.GetString(Configuration.TerminalFontChoices.SizeArgument), out fontSize);
            if (sizeProblem != null)
            {
                return Task.FromResult(CommandResult.Fail(sizeProblem));
            }
        }

        session.Emulator.FontName = font;
        session.Emulator.FontSize = fontSize;
        return Task.FromResult(CommandResult.Ok("font is now " + resolved
            + (Configuration.TerminalFontChoices.IsDotFont(resolved)
                ? string.Empty
                : ", size " + (fontSize ?? Configuration.TerminalFontChoices.DefaultSize).ToString(System.Globalization.CultureInfo.InvariantCulture))));
    }
}

/// <summary>
/// COLOURSCHEME — show or change the colour scheme a 3270 tab is drawn in, redrawn at once.
/// </summary>
/// <remarks>
/// The schemes are Configuration.Ibm3270ColourSchemes, the same list the Manage Connections
/// window and the tab menu offer (the tab menu runs this command). It changes this tab only; the
/// saved connection keeps its own scheme until the window changes it. Refused by name on a
/// terminal that is not a 3270.
/// </remarks>
public sealed class ColourSchemeCommand : ISessionCommand
{
    public string Name => "COLOURSCHEME";
    public bool TypesIntoTheTab => false;
    public string Summary => "Show the 3270 colour schemes, or draw this 3270 tab in another one at once";
    public string Example => "COLOURSCHEME name=\"Reverse\"";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("name", CommandParameterType.String, required: false, defaultValue: null,
            "The scheme: " + string.Join(", ", Configuration.Ibm3270ColourSchemes.Names)
            + ", or one of your own 3270 schemes made in Preferences, Colour schemes (without a name the tab's scheme and the choices are listed)"),
        new CommandParameter("background", CommandParameterType.String, required: false, defaultValue: null,
            "With name=\"Background only\": the background as #RRGGBB (black when not given); the host colours stay the IBM 3279 ones")
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.Emulator is not Configuration.IColourSchemeTerminal terminal)
        {
            return CommandResult.Fail("COLOURSCHEME is for a 3270 display; this tab is a " + session.Emulator.Profile.Name);
        }

        if (!args.Contains("name"))
        {
            return CommandResult.Ok("colour scheme: " + terminal.ColourScheme.Name + " (the schemes are "
                + string.Join(", ", Configuration.ColourSchemeCatalogue.Names(Configuration.ColourSchemeFamily.Ibm3270)) + "; the default is "
                + Configuration.Ibm3270ColourSchemes.Ibm3279Name + ")");
        }

        string? problem = Configuration.Ibm3270ColourSchemes.Check(args.GetString("name"), out var scheme);
        if (problem != null)
        {
            return CommandResult.Fail(problem);
        }

        string? background = null;
        if (args.Contains("background"))
        {
            if (!scheme!.UsesConnectionBackground)
            {
                return CommandResult.Fail("'background' is for the \"" + Configuration.Ibm3270ColourSchemes.BackgroundOnlyName
                    + "\" scheme; \"" + scheme.Name + "\" has its own background");
            }

            string? text = args.GetString("background");
            if (!Configuration.TerminalColourMath.TryParseHex(text, out _))
            {
                return CommandResult.Fail("'background' must be a colour like #102040, got " + text);
            }

            background = Configuration.TerminalColourMath.Normalise(text!);
        }

        await Configuration.Ibm3270ColourSchemeApplier.ApplyAsync(session, scheme!, background).ConfigureAwait(false);
        return CommandResult.Ok("colour scheme is now " + scheme!.Name
            + (background != null ? " (background " + background + ")" : string.Empty));
    }
}

/// <summary>
/// RESET — full emulator reset, recovers a garbled screen.
/// </summary>
public sealed class ResetCommand : ISessionCommand
{
    public string Name => "RESET";
    public bool TypesIntoTheTab => true;
    public string Summary => "Reset the terminal emulator (modes, character sets, screen) — recovers a garbled display";
    public string Example => "RESET";

    public IReadOnlyList<CommandParameter> Parameters { get; } = Array.Empty<CommandParameter>();

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        // Emulator mutation belongs on the session pump, like all of it.
        await session.RunOnSessionThreadAsync(() => session.Emulator.Reset()).ConfigureAwait(false);
        return CommandResult.Ok("emulator reset");
    }
}

/// <summary>
/// CLEAR — clear the visible screen and the scrollback.
/// </summary>
public sealed class ClearCommand : ISessionCommand
{
    public string Name => "CLEAR";
    public bool TypesIntoTheTab => true;
    public string Summary => "Clear the screen and the scrollback buffer";
    public string Example => "CLEAR";

    public IReadOnlyList<CommandParameter> Parameters { get; } = Array.Empty<CommandParameter>();

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        await session.RunOnSessionThreadAsync(() =>
        {
            var buffer = session.Emulator.GetBuffer();
            buffer.Clear();
            buffer.ClearScrollback();
            session.Emulator.GetCursor().Row = 0;
            session.Emulator.GetCursor().Column = 0;
        }).ConfigureAwait(false);
        return CommandResult.Ok("screen and scrollback cleared");
    }
}

/// <summary>
/// ECHO — write a local note into the terminal (never goes on the wire).
/// </summary>
public sealed class EchoCommand : ISessionCommand
{
    public string Name => "ECHO";
    public string Summary => "Write a local note onto the terminal screen — nothing is sent to the host";
    public string Example => "ECHO \"--- starting backup ---\"";
    public bool ProducesOutput => true; // the note also lands in the transcript

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        // DecodeEscapes, because ECHO's text goes through WriteToTerminal and is therefore
        // PARSED by the emulator, exactly like bytes off the wire. Without the flag the two
        // surfaces disagreed: the script tokenizer decodes escapes in every quoted string, so
        // ECHO "\x1b P 1 p ... " drew a ReGIS picture from a .rts script, while the same value
        // over MCP arrived as literal backslash-x-1-b and printed as text. Found 31 August 2026
        // while trying to put a ReGIS drawing on screen for M6.5, and it is the same shape of
        // fault as SEND swallowing \r on one surface only.
        new CommandParameter("text", CommandParameterType.String, required: true, defaultValue: null,
            "The text to show locally. Escapes: \\r \\n \\t \\e (ESC) \\xHH (hex) \\NNN (octal)",
            decodeEscapes: true)
    };

    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var text = args.GetString("text")!;
        session.WriteToTerminal("\r\n" + text + "\r\n");
        await session.FlushAsync().ConfigureAwait(false); // visible before the next step runs
        return CommandResult.Ok(text);
    }
}

/// <summary>
/// SNAPSHOT — save the rendered screen to a file, as plain text or as an HTML page.
/// </summary>
/// <remarks>
/// format=html (VISTA-TN3270-ANALYSIS.md section 2.9) keeps colour, underline, reverse video and
/// blink, in the colours the tab is drawn in (ScreenHtmlWriter). The window's View menu items
/// "Save Screen as Text..." and "Save Screen as HTML..." call <see cref="SaveAsync"/>, so the menu,
/// the script DSL and MCP all save the same way.
/// </remarks>
public sealed class SnapshotCommand : ISessionCommand
{
    /// <summary>
    /// The formats SNAPSHOT writes. Declared once on the parameter, so the script parser, the
    /// dispatch check and the MCP tool list refuse any other word by name.
    /// </summary>
    public static readonly IReadOnlyList<string> Formats = new[] { "text", "html" };

    public string Name => "SNAPSHOT";
    public string Summary => "Save the rendered screen to a file, as plain text or as an HTML page with its colours";
    public string Example => "SNAPSHOT \"C:\\\\logs\\\\after-login.html\" format=html"; // \\ in the DSL — \ starts an escape
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("file", CommandParameterType.String, required: true, defaultValue: null,
            "File to write the screen to (directory must exist)"),
        new CommandParameter("format", CommandParameterType.String, required: false, defaultValue: "text",
            "text (the characters only) or html (a page keeping colour, underline, reverse video and blink)",
            allowedValues: Formats)
    };

    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
        => SaveAsync(session, args.GetString("file")!, args.GetString("format", "text")!);

    /// <summary>
    /// Saves the screen of a session to a file.
    /// </summary>
    /// <param name="session">
    /// The session whose screen is saved.
    /// </param>
    /// <param name="path">
    /// The file; its folder must exist.
    /// </param>
    /// <param name="format">
    /// text or html; any other word is refused by name.
    /// </param>
    /// <returns>
    /// What was saved, or why not.
    /// </returns>
    public static async Task<CommandResult> SaveAsync(TerminalSession session, string path, string format)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        if (string.IsNullOrWhiteSpace(path))
        {
            return CommandResult.Fail("no file given");
        }

        bool html = string.Equals(format, "html", StringComparison.OrdinalIgnoreCase);
        if (!html && !string.Equals(format, "text", StringComparison.OrdinalIgnoreCase))
        {
            return CommandResult.Fail($"format '{format}' is not valid — use text or html");
        }

        var fullPath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(fullPath);
        if (dir != null && !Directory.Exists(dir))
        {
            return CommandResult.Fail($"directory not found: {dir}");
        }

        string content;
        if (html)
        {
            content = await session.ReadScreenHtmlAsync().ConfigureAwait(false);
        }
        else
        {
            var screen = await session.ReadScreenAsync().ConfigureAwait(false);
            content = screen.Text;
        }

        File.WriteAllText(fullPath, content);
        return CommandResult.Ok($"screen saved to {fullPath} ({(html ? "html, " : "")}{content.Length} chars)");
    }
}

/// <summary>
/// LOGSTART — record the raw session traffic to a file.
/// </summary>
public sealed class LogStartCommand : ISessionCommand
{
    public string Name => "LOGSTART";
    public string Summary => "Start logging the raw session traffic (both directions) to a file";
    public string Example => "LOGSTART \"C:\\\\logs\\\\session.txt\""; // \\ in the DSL — \ starts an escape
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("file", CommandParameterType.String, required: true, defaultValue: null,
            "Log file path (directory must exist)"),
        new CommandParameter("format", CommandParameterType.String, required: false, defaultValue: "text",
            "text (decoded), hex (hex dump) or raw (binary with direction framing)")
    };

    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session.DataLogger != null)
        {
            return Task.FromResult(CommandResult.Fail("a session log is already running — LOGSTOP first"));
        }

        var path = args.GetString("file")!;
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir != null && !Directory.Exists(dir))
        {
            return Task.FromResult(CommandResult.Fail($"directory not found: {dir}"));
        }

        var formatText = args.GetString("format", "text")!;
        SessionLogFormat format;
        if (string.Equals(formatText, "text", StringComparison.OrdinalIgnoreCase))
        {
            format = SessionLogFormat.DecodedText;
        }
        else if (string.Equals(formatText, "hex", StringComparison.OrdinalIgnoreCase))
        {
            format = SessionLogFormat.HexDump;
        }
        else if (string.Equals(formatText, "raw", StringComparison.OrdinalIgnoreCase))
        {
            format = SessionLogFormat.RawBinary;
        }
        else
        {
            return Task.FromResult(CommandResult.Fail($"format '{formatText}' is not valid — use text, hex or raw"));
        }

        var logger = new FileSessionDataLogger();
        logger.Start(path, format);
        session.DataLogger = logger;
        return Task.FromResult(CommandResult.Ok($"logging to {Path.GetFullPath(path)} ({formatText})"));
    }
}

/// <summary>
/// LOGSTOP — stop the session log started with LOGSTART.
/// </summary>
public sealed class LogStopCommand : ISessionCommand
{
    public string Name => "LOGSTOP";
    public string Summary => "Stop the running session log and close the file";
    public string Example => "LOGSTOP";
    public bool ProducesOutput => true;

    public IReadOnlyList<CommandParameter> Parameters { get; } = Array.Empty<CommandParameter>();

    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        var logger = session.DataLogger;
        if (logger == null)
        {
            return Task.FromResult(CommandResult.Ok("no session log running"));
        }
        session.DataLogger = null;
        (logger as IDisposable)?.Dispose();
        return Task.FromResult(CommandResult.Ok("session log stopped"));
    }
}
