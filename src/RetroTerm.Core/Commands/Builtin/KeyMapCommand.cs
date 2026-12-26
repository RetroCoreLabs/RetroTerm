//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// KEYMAP: the 3270 key maps, as the key map editor window works on them - list them, show one,
/// copy, rename and delete your own, and bind or unbind a PC key to a 3270 key in one.
/// </summary>
/// <remarks>
/// Added 26 December 2026 (PLAN.md Q5c, every 3270 feature reachable over MCP): until then the
/// editor was the only way to change a key map. It works on the same store
/// (<see cref="Ibm3270KeyMapStore.Default"/>), and every refusal is the store's own words, so the
/// editor and this command cannot answer differently. KEYBIND is the TDV keyboard's command and is
/// unchanged. The built-in maps can be listed, shown and copied, not changed.
/// </remarks>
public sealed class KeyMapCommand : ISessionCommand
{
    private static readonly string[] Actions = { "list", "show", "copy", "rename", "delete", "bind", "unbind" };

    private readonly Ibm3270KeyMapStore? _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="KeyMapCommand"/> class, on the user's own key
    /// maps.
    /// </summary>
    public KeyMapCommand()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KeyMapCommand"/> class on a store of its own,
    /// for tests that must not touch the user's key maps.
    /// </summary>
    /// <param name="store">
    /// The key maps to work on.
    /// </param>
    public KeyMapCommand(Ibm3270KeyMapStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <inheritdoc/>
    public string Name => "KEYMAP";

    /// <inheritdoc/>
    public string Summary => "The 3270 key maps, as the key map editor works on them: list, show, copy, rename, delete, bind and unbind a PC key";

    /// <inheritdoc/>
    public string Example => "KEYMAP action=bind map=\"My keys\" key=PF13 pc=Ctrl+F1";

    /// <inheritdoc/>
    public bool ProducesOutput => true;

    /// <inheritdoc/>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("action", CommandParameterType.String, required: true, defaultValue: null,
            "list, show, copy, rename, delete, bind or unbind", allowedValues: Actions),
        new CommandParameter("map", CommandParameterType.String, required: false, defaultValue: null,
            "The key map's name, as action=list gives it. Needed by every action but list"),
        new CommandParameter("name", CommandParameterType.String, required: false, defaultValue: null,
            "The new name, for copy and rename"),
        new CommandParameter("key", CommandParameterType.String, required: false, defaultValue: null,
            "The 3270 key, such as PF13, PA1, Clear or Enter, for bind"),
        new CommandParameter("pc", CommandParameterType.String, required: false, defaultValue: null,
            "The PC key, such as Ctrl+F1 or Shift+PageUp, for bind and unbind"),
    };

    /// <inheritdoc/>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        return Task.FromResult(Run(args));
    }

    private CommandResult Run(CommandArgs args)
    {
        Ibm3270KeyMapStore store = _store ?? Ibm3270KeyMapStore.Default;
        string action = (args.GetString("action") ?? string.Empty).Trim().ToLowerInvariant();
        if (action == "list")
        {
            return List(store);
        }

        if (Array.IndexOf(Actions, action) < 0)
        {
            return CommandResult.Fail("KEYMAP: no action " + action + "; there are list, show, copy, rename, delete, bind and unbind");
        }

        string? mapName = args.GetString("map");
        if (string.IsNullOrWhiteSpace(mapName))
        {
            return CommandResult.Fail("KEYMAP " + action + ": 'map=' (the key map's name) is required");
        }

        Ibm3270KeyMap? map = Ibm3270KeyMaps.Find(mapName, store);
        if (map == null)
        {
            return CommandResult.Fail("KEYMAP " + action + ": there is no key map " + mapName + "; there are "
                + string.Join(", ", Ibm3270KeyMaps.Names(store)));
        }

        string? error;
        switch (action)
        {
            case "show":
                return Show(map);

            case "copy":
                Ibm3270KeyMap? copy = store.TryCopy(map, args.GetString("name"), out error);
                return copy == null ? CommandResult.Fail("KEYMAP copy: " + error) : CommandResult.Ok("copied " + map.Name + " as " + copy.Name);

            case "rename":
                Ibm3270KeyMap? renamed = store.TryRename(map, args.GetString("name"), out error);
                return renamed == null ? CommandResult.Fail("KEYMAP rename: " + error) : CommandResult.Ok("renamed " + map.Name + " to " + renamed.Name);

            case "delete":
                return store.TryDelete(map, out error) ? CommandResult.Ok("deleted " + map.Name) : CommandResult.Fail("KEYMAP delete: " + error);

            case "bind":
            case "unbind":
                if (!PcKeyChord.TryParse(args.GetString("pc"), out PcKeyChord chord, out error))
                {
                    return CommandResult.Fail("KEYMAP " + action + ": " + error);
                }

                if (action == "unbind")
                {
                    Ibm3270KeyMap? without = store.TryUnbind(map, chord, out error);
                    return without == null ? CommandResult.Fail("KEYMAP unbind: " + error) : CommandResult.Ok("unbound " + chord + " in " + map.Name);
                }

                Ibm3270KeyMap? with = store.TryBind(map, args.GetString("key"), chord, out error);
                return with == null ? CommandResult.Fail("KEYMAP bind: " + error)
                    : CommandResult.Ok("bound " + chord + " to " + with.Lookup(chord) + " in " + map.Name);
        }

        return CommandResult.Fail("KEYMAP: no action " + action);
    }

    // Every map, built-in ones first, as the editor's list shows them.
    private static CommandResult List(Ibm3270KeyMapStore store)
    {
        string[] names = Ibm3270KeyMaps.Names(store);
        var text = new StringBuilder(names.Length * 40);
        for (int i = 0; i < names.Length; i++)
        {
            Ibm3270KeyMap? map = Ibm3270KeyMaps.Find(names[i], store);
            if (map == null) continue;
            if (text.Length > 0) text.Append('\n');
            text.Append(map.Name).Append(map.IsBuiltIn ? " (built in)" : " (your own)")
                .Append(", ").Append(map.Bindings.Count).Append(map.Bindings.Count == 1 ? " key" : " keys");
        }

        IReadOnlyList<string> problems = store.Problems;
        for (int i = 0; i < problems.Count; i++)
        {
            text.Append('\n').Append(problems[i]);
        }

        return CommandResult.Ok(text.ToString());
    }

    // One line per binding: PC key, then the 3270 key it presses.
    private static CommandResult Show(Ibm3270KeyMap map)
    {
        var text = new StringBuilder(map.Bindings.Count * 24 + 64);
        text.Append(map.Name).Append(map.IsBuiltIn ? " (built in, copy it to change it)" : " (your own)");
        for (int i = 0; i < map.Bindings.Count; i++)
        {
            text.Append('\n').Append(map.Bindings[i].Chord).Append(" -> ").Append(map.Bindings[i].Key3270);
        }

        return CommandResult.Ok(text.ToString());
    }
}
