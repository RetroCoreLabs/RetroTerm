//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// MACRO: records what is typed into a tab and saves it as a script, which RUN, the script console
/// and terminal_run_script play back (PLAN.md Q5a, 26 December 2026).
/// </summary>
/// <remarks>
/// action=start begins a recording on the tab, action=stop ends it and saves it to the script
/// library under the name given at the start, action=status says whether one is running. The
/// recording itself is <see cref="MacroRecorder"/>; this command only starts and stops it, so a
/// button in the window that runs MACRO records exactly what a script or MCP call would.
/// </remarks>
public sealed class MacroCommand : ISessionCommand
{
    private static readonly string[] Actions = { "start", "stop", "status" };

    // One recording per session at most. A weak table, so a closed session takes its recording
    // with it; read and written on the session's own thread only.
    private static readonly ConditionalWeakTable<TerminalSession, Recording> Running = new();

    private readonly CommandRegistry _registry;
    private readonly ScriptLibrary? _library;

    /// <summary>
    /// Initializes a new instance of the <see cref="MacroCommand"/> class, saving into the user's
    /// script library.
    /// </summary>
    /// <param name="registry">
    /// The registry the command is in: the saved script is checked against it, as
    /// terminal_scripts checks a script before saving it.
    /// </param>
    public MacroCommand(CommandRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacroCommand"/> class on a library of its own,
    /// for tests that must not write into the user's scripts.
    /// </summary>
    /// <param name="registry">
    /// The registry the saved script is checked against.
    /// </param>
    /// <param name="library">
    /// Where the macro is saved.
    /// </param>
    public MacroCommand(CommandRegistry registry, ScriptLibrary library)
        : this(registry)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
    }

    /// <inheritdoc/>
    public string Name => "MACRO";

    /// <inheritdoc/>
    public string Summary => "Record what is typed into the tab and save it as a script that types it again: start, stop, status";

    /// <inheritdoc/>
    public string Example => "MACRO action=start name=logon";

    /// <inheritdoc/>
    public bool ProducesOutput => true;

    /// <inheritdoc/>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("action", CommandParameterType.String, required: true, defaultValue: null,
            "start, stop or status", allowedValues: Actions),
        new CommandParameter("name", CommandParameterType.String, required: false, defaultValue: null,
            "The script name the macro is saved under, for start (a plain file name)"),
        new CommandParameter("replace", CommandParameterType.Bool, required: false, defaultValue: "false",
            "For start: save over a script that already has the name"),
        new CommandParameter("unsafepassword", CommandParameterType.String, required: false, defaultValue: null,
            "For stop, on a system that is not Windows, when a password was typed: allow keeps it as XOR 127 and base64, which anyone with the script can read; refuse keeps none and the script asks for it when it runs",
            allowedValues: UnsafePasswordAnswers),
    };

    /// <summary>
    /// The words MACRO status ends with while a password is waiting to be kept, before the count:
    /// the window reads them to know it must warn and ask (on a system that is not Windows).
    /// </summary>
    public const string PasswordCharactersMarker = ", password characters typed: ";

    private static readonly string[] UnsafePasswordAnswers = { "allow", "refuse" };

    /// <inheritdoc/>
    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        string action = (args.GetString("action") ?? string.Empty).Trim().ToLowerInvariant();
        ScriptLibrary library = _library ?? ScriptLibrary.CreateDefault();
        switch (action)
        {
            case "start":
                return await session.RunOnSessionThreadAsync(() => Start(session, library, args)).ConfigureAwait(false);

            case "stop":
                return await session.RunOnSessionThreadAsync(() => Stop(session, library, args)).ConfigureAwait(false);

            case "status":
                return await session.RunOnSessionThreadAsync(() => Status(session)).ConfigureAwait(false);
        }

        return CommandResult.Fail("MACRO: no action " + action + "; there are start, stop and status");
    }

    private static CommandResult Start(TerminalSession session, ScriptLibrary library, CommandArgs args)
    {
        if (Running.TryGetValue(session, out Recording? running))
        {
            return CommandResult.Fail("MACRO start: the tab is already recording " + running.Name + "; stop it first");
        }

        if (session.Emulator is not ITypedInputTerminal terminal)
        {
            return CommandResult.Fail("MACRO start: only an IBM 3270 tab can record a macro; this tab is " + session.Emulator.GetType().Name);
        }

        string? name = args.GetString("name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return CommandResult.Fail("MACRO start: 'name=' (the script name to save the macro under) is required");
        }

        name = name.Trim();
        string path;
        try
        {
            path = library.PathFor(name);
        }
        catch (ArgumentException e)
        {
            return CommandResult.Fail("MACRO start: " + e.Message);
        }

        if (library.Exists(name) && !args.GetBool("replace", false))
        {
            return CommandResult.Fail("MACRO start: there is already a script " + name + " (" + path + "); give replace=true to save over it");
        }

        Running.Add(session, new Recording(name, new MacroRecorder(terminal, "IBM")));
        return CommandResult.Ok("recording " + name + "; MACRO action=stop saves it to " + path);
    }

    private CommandResult Stop(TerminalSession session, ScriptLibrary library, CommandArgs args)
    {
        if (!Running.TryGetValue(session, out Recording? recording))
        {
            return CommandResult.Fail("MACRO stop: the tab is not recording");
        }

        // How a password is kept, by Ronny's rule of 27 December 2026 (ScriptSecret): Windows Data
        // Protection on Windows, with no question; elsewhere only what the user has answered to
        // the warning. With no answer the recording goes on, so nothing typed is lost.
        SecretStorage storage = SecretStorage.Ask;
        if (recording.Recorder.HiddenCharacters > 0)
        {
            if (ScriptSecret.HasWindowsProtection)
            {
                storage = SecretStorage.Windows;
            }
            else
            {
                string? answer = args.GetString("unsafepassword");
                if (answer == null)
                {
                    return CommandResult.Fail("MACRO stop: a password was typed (" + recording.Recorder.HiddenCharacters
                        + " characters into a field the screen does not show). On this system it can only be kept the unsafe way,"
                        + " XOR 127 and base64, which anyone with the script can read. Stop again with unsafepassword=allow to keep it"
                        + " that way, or unsafepassword=refuse to keep none and have the script ask for it when it runs. Still recording.");
                }

                storage = string.Equals(answer.Trim(), "allow", StringComparison.OrdinalIgnoreCase) ? SecretStorage.Xor127 : SecretStorage.Ask;
            }
        }

        recording.Recorder.Stop();
        Running.Remove(session);
        string script = recording.Recorder.ToScript("Macro " + recording.Name + ", recorded by RetroTerm "
            + DateTime.Now.ToString("d MMMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture), storage);

        // Checked as terminal_scripts checks a script it saves, so the library never holds one
        // that cannot run. A recorder line that does not parse is a defect here, and says so.
        ParsedScript parsed = new ScriptParser(_registry).Parse(script);
        if (!parsed.IsValid)
        {
            return CommandResult.Fail("MACRO stop: the recording of " + recording.Name + " did not make a valid script ("
                + parsed.Errors[0] + "); nothing was saved");
        }

        library.Save(recording.Name, script);
        string saved = "saved " + recording.Name + " (" + parsed.Steps.Count + " steps) to " + library.PathFor(recording.Name);
        if (recording.Recorder.HiddenCharacters > 0)
        {
            saved += storage switch
            {
                SecretStorage.Windows => "; the password is kept with Windows Data Protection, readable only by this Windows user",
                SecretStorage.Xor127 => "; the password is kept the unsafe way (XOR 127 and base64): anyone with the script can read it",
                _ => "; the password was not kept: the script asks for it when it runs",
            };
        }

        return CommandResult.Ok(saved);
    }

    private static CommandResult Status(TerminalSession session)
    {
        return Running.TryGetValue(session, out Recording? recording)
            ? CommandResult.Ok("recording " + recording.Name + ", " + recording.Recorder.InputCount + " inputs so far"
                + (recording.Recorder.HiddenCharacters > 0 ? PasswordCharactersMarker + recording.Recorder.HiddenCharacters : string.Empty))
            : CommandResult.Ok("not recording");
    }

    private sealed class Recording
    {
        public Recording(string name, MacroRecorder recorder)
        {
            Name = name;
            Recorder = recorder;
        }

        public string Name { get; }

        public MacroRecorder Recorder { get; }
    }
}
