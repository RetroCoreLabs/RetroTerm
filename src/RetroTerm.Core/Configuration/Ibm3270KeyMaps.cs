//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// Every 3270 key RetroTerm knows by name: the ONE list that the PC keyboard (through a key map),
/// the on-screen keyboard, the special-keys bar and SENDKEY IBM.name / MCP terminal_sendkey all
/// press through. The names are the legends on the IBM 3278 keyboard (GA27-2890-4), written
/// without spaces: ERASE EOF is ERASEEOF.
/// </summary>
public static class Ibm3270KeyNames
{
    private static readonly string[] Names = Build();

    /// <summary>
    /// Gets every name, in the order the key map editor lists them.
    /// </summary>
    public static IReadOnlyList<string> All => Names;

    /// <summary>
    /// Whether a name is a 3270 key, ignoring case.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="canonical">
    /// The name in the program's spelling (upper case), or null.
    /// </param>
    /// <returns>
    /// True when known.
    /// </returns>
    public static bool TryFind(string? name, out string? canonical)
    {
        canonical = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string wanted = name!.Trim();
        for (int i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], wanted, StringComparison.OrdinalIgnoreCase))
            {
                canonical = Names[i];
                return true;
            }
        }

        return false;
    }

    private static string[] Build()
    {
        string[] fixedNames =
        {
            "ENTER", "CLEAR", "PA1", "PA2", "PA3", "RESET", "TAB", "BACKTAB", "HOME", "LEFT",
            "RIGHT", "UP", "DOWN", "NEWLINE", "BACKSPACE", "DELETE", "INSERT", "END", "ERASEEOF",
            "ERASEINPUT", "DUP", "FIELDMARK", "ATTN", "SYSREQ", "CURSORSELECT",

            // The partition keys: Jump (GA23-0059-4 p. 2-5) and the two scroll keys
            // (p. 7-16, 7-17).
            "JUMP", "SCROLLUP", "SCROLLDOWN",

            // The cursor keys of the 3278 (GA27-2890-4 p. 3-36): CURSR BLINK, and ALT CURSR
            // (the same key with ALT held). Local only.
            "CURSORBLINK", "ALTCURSOR",
        };
        var names = new string[fixedNames.Length + 24];
        for (int i = 0; i < fixedNames.Length; i++)
        {
            names[i] = fixedNames[i];
        }

        for (int i = 1; i <= 24; i++)
        {
            names[fixedNames.Length + i - 1] = "PF" + i.ToString(CultureInfo.InvariantCulture);
        }

        return names;
    }
}

/// <summary>
/// One PC key with the modifiers held: what a key map maps to a 3270 key. The key is written by
/// its Avalonia key name (F1, PageUp, Back, D1 for the 1 on the main row), and as text with the
/// modifiers first: "Ctrl+Shift+PageUp", "Alt+1", "Shift+End".
/// </summary>
public readonly struct PcKeyChord : IEquatable<PcKeyChord>
{
    // The PC keys a map can name: Avalonia key names. A test checks every one is a real
    // Avalonia Key, so a name here is a name the canvas really reports.
    private static readonly string[] KnownKeys = BuildKnownKeys();

    /// <summary>
    /// A chord.
    /// </summary>
    /// <param name="key">
    /// The Avalonia key name. "Return" is read as "Enter" (Avalonia gives the one key both names).
    /// </param>
    /// <param name="shift">
    /// Shift held.
    /// </param>
    /// <param name="control">
    /// Ctrl held.
    /// </param>
    /// <param name="alt">
    /// Alt held.
    /// </param>
    public PcKeyChord(string key, bool shift, bool control, bool alt)
    {
        Key = string.Equals(key, "Return", StringComparison.OrdinalIgnoreCase) ? "Enter" : key ?? string.Empty;
        Shift = shift;
        Control = control;
        Alt = alt;
    }

    /// <summary>Gets the Avalonia key name.</summary>
    public string Key { get; }

    /// <summary>Gets whether Shift is held.</summary>
    public bool Shift { get; }

    /// <summary>Gets whether Ctrl is held.</summary>
    public bool Control { get; }

    /// <summary>Gets whether Alt is held.</summary>
    public bool Alt { get; }

    /// <summary>
    /// Gets every PC key name a map may use (Avalonia key names).
    /// </summary>
    public static IReadOnlyList<string> KeyNames => KnownKeys;

    /// <summary>
    /// The chord without Shift.
    /// </summary>
    /// <returns>
    /// A new chord.
    /// </returns>
    public PcKeyChord WithoutShift() => new PcKeyChord(Key, false, Control, Alt);

    /// <summary>
    /// The chord as a key map file and the editor write it: modifiers in the order Ctrl, Alt,
    /// Shift, then the key, the main-row digits as 0 to 9.
    /// </summary>
    /// <returns>
    /// The text.
    /// </returns>
    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Control) sb.Append("Ctrl+");
        if (Alt) sb.Append("Alt+");
        if (Shift) sb.Append("Shift+");
        sb.Append(DisplayKey(Key));
        return sb.ToString();
    }

    /// <inheritdoc/>
    public bool Equals(PcKeyChord other)
        => Shift == other.Shift && Control == other.Control && Alt == other.Alt
            && string.Equals(Key, other.Key, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PcKeyChord other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Key ?? string.Empty), Shift, Control, Alt);

    /// <summary>
    /// Equal chords.
    /// </summary>
    /// <param name="left">
    /// One chord.
    /// </param>
    /// <param name="right">
    /// The other.
    /// </param>
    /// <returns>
    /// True when the same key and modifiers.
    /// </returns>
    public static bool operator ==(PcKeyChord left, PcKeyChord right) => left.Equals(right);

    /// <summary>
    /// Different chords.
    /// </summary>
    /// <param name="left">
    /// One chord.
    /// </param>
    /// <param name="right">
    /// The other.
    /// </param>
    /// <returns>
    /// True when the key or a modifier differs.
    /// </returns>
    public static bool operator !=(PcKeyChord left, PcKeyChord right) => !left.Equals(right);

    /// <summary>
    /// Reads a chord written as text ("Ctrl+Shift+PageUp", "alt+1", "Shift+End"). Modifiers in
    /// any order and any case; "Control" is read as Ctrl. The key may be its Avalonia name or one
    /// of the plain spellings 0 to 9, Return, Esc, Backspace, Del, Ins, PgUp, PgDn.
    /// </summary>
    /// <param name="text">
    /// The text.
    /// </param>
    /// <param name="chord">
    /// The chord, when read.
    /// </param>
    /// <param name="error">
    /// What is wrong, naming the text, or null.
    /// </param>
    /// <returns>
    /// True when read.
    /// </returns>
    public static bool TryParse(string? text, out PcKeyChord chord, out string? error)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "an empty PC key";
            return false;
        }

        string[] parts = text!.Trim().Split('+');
        bool shift = false, control = false, alt = false;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            string part = parts[i].Trim();
            if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) shift = true;
            else if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase)) control = true;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) alt = true;
            else
            {
                error = "\"" + text + "\": \"" + part + "\" is not Ctrl, Alt or Shift";
                return false;
            }
        }

        string? key = CanonicalKey(parts[parts.Length - 1].Trim());
        if (key == null)
        {
            error = "\"" + text + "\": \"" + parts[parts.Length - 1].Trim() + "\" is not a PC key RetroTerm knows";
            return false;
        }

        chord = new PcKeyChord(key, shift, control, alt);
        error = null;
        return true;
    }

    /// <summary>
    /// The key name in the program's spelling, or null when no PC key has it.
    /// </summary>
    /// <param name="name">
    /// An Avalonia key name or a plain spelling (see <see cref="TryParse"/>).
    /// </param>
    /// <returns>
    /// The Avalonia key name, or null.
    /// </returns>
    public static string? CanonicalKey(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (name.Length == 1 && name[0] >= '0' && name[0] <= '9')
        {
            return "D" + name;
        }

        string alias = name.ToUpperInvariant() switch
        {
            "RETURN" => "Enter",
            "ESC" => "Escape",
            "BACKSPACE" => "Back",
            "DEL" => "Delete",
            "INS" => "Insert",
            "PGUP" => "PageUp",
            "PGDN" => "PageDown",
            "PRIOR" => "PageUp",
            "NEXT" => "PageDown",
            _ => name,
        };

        for (int i = 0; i < KnownKeys.Length; i++)
        {
            if (string.Equals(KnownKeys[i], alias, StringComparison.OrdinalIgnoreCase))
            {
                return KnownKeys[i];
            }
        }

        return null;
    }

    private static string DisplayKey(string key)
        => key.Length == 2 && key[0] == 'D' && key[1] >= '0' && key[1] <= '9' ? key.Substring(1) : key;

    private static string[] BuildKnownKeys()
    {
        var keys = new List<string>(128);
        for (int i = 1; i <= 24; i++)
        {
            keys.Add("F" + i.ToString(CultureInfo.InvariantCulture));
        }

        for (char c = 'A'; c <= 'Z'; c++)
        {
            keys.Add(c.ToString());
        }

        for (int i = 0; i <= 9; i++)
        {
            keys.Add("D" + i.ToString(CultureInfo.InvariantCulture));
        }

        for (int i = 0; i <= 9; i++)
        {
            keys.Add("NumPad" + i.ToString(CultureInfo.InvariantCulture));
        }

        string[] others =
        {
            "Enter", "Tab", "Escape", "Back", "Delete", "Insert", "Home", "End", "PageUp", "PageDown",
            "Left", "Right", "Up", "Down", "Space", "Pause", "Scroll", "PrintScreen", "Apps",
            "Add", "Subtract", "Multiply", "Divide", "Decimal",
            "OemPlus", "OemMinus", "OemComma", "OemPeriod", "OemQuestion", "OemTilde", "OemSemicolon",
            "OemQuotes", "OemOpenBrackets", "OemCloseBrackets", "OemPipe", "OemBackslash",
        };
        for (int i = 0; i < others.Length; i++)
        {
            keys.Add(others[i]);
        }

        return keys.ToArray();
    }
}

/// <summary>
/// One line of a key map: a PC key and the 3270 key it presses.
/// </summary>
public sealed class Ibm3270KeyBinding
{
    /// <summary>
    /// A binding.
    /// </summary>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="key3270">
    /// The 3270 key name (Ibm3270KeyNames).
    /// </param>
    public Ibm3270KeyBinding(PcKeyChord chord, string key3270)
    {
        Chord = chord;
        Key3270 = key3270;
    }

    /// <summary>Gets the PC key.</summary>
    public PcKeyChord Chord { get; }

    /// <summary>Gets the 3270 key name.</summary>
    public string Key3270 { get; }
}

/// <summary>
/// A 3270 key map: which PC key presses which 3270 key (Ronny, 30 November 2026). One PC key
/// presses at most one 3270 key; one 3270 key may have several PC keys (Enter and Ctrl+M).
/// Built-in maps live in code and are read-only; the user's own are files
/// (<see cref="Ibm3270KeyMapStore"/>).
/// </summary>
/// <remarks>
/// <para>
/// The lookup rule (<see cref="Resolve"/>): the exact key and modifiers first. When nothing is
/// mapped to it and Shift is held without Ctrl, the same key without Shift is tried, so Shift+Home
/// is Home and Alt+Shift+C is Alt+C unless the map says otherwise. This is how RetroTerm's keys
/// behaved before maps existed, and how wc3270 treats a Shift its keymap does not name (its
/// built-in keys ignore Shift: wc3270/screen.c, the switch on wVirtualKeyCode).
/// </para>
/// </remarks>
public sealed class Ibm3270KeyMap
{
    private readonly Dictionary<PcKeyChord, string> _byChord;
    private readonly Ibm3270KeyBinding[] _bindings;

    /// <summary>
    /// A map. Bindings are taken as given; the store and the editor check them first
    /// (<see cref="Ibm3270KeyMaps.CheckBinding"/>).
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="bindings">
    /// The bindings. A PC key given twice keeps the first.
    /// </param>
    /// <param name="isBuiltIn">
    /// True for a map that lives in code.
    /// </param>
    public Ibm3270KeyMap(string name, IReadOnlyList<Ibm3270KeyBinding> bindings, bool isBuiltIn)
    {
        if (bindings == null) throw new ArgumentNullException(nameof(bindings));
        Name = name;
        IsBuiltIn = isBuiltIn;
        _byChord = new Dictionary<PcKeyChord, string>(bindings.Count);
        var kept = new List<Ibm3270KeyBinding>(bindings.Count);
        for (int i = 0; i < bindings.Count; i++)
        {
            if (_byChord.TryAdd(bindings[i].Chord, bindings[i].Key3270))
            {
                kept.Add(bindings[i]);
            }
        }

        _bindings = kept.ToArray();
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets whether the map lives in code (read-only).</summary>
    public bool IsBuiltIn { get; }

    /// <summary>Gets the bindings, in the order given.</summary>
    public IReadOnlyList<Ibm3270KeyBinding> Bindings => _bindings;

    /// <summary>
    /// The 3270 key mapped to exactly this PC key and these modifiers, or null.
    /// </summary>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <returns>
    /// The 3270 key name, or null.
    /// </returns>
    public string? Lookup(PcKeyChord chord) => _byChord.TryGetValue(chord, out string? name) ? name : null;

    /// <summary>
    /// The 3270 key a PC key press gives, by the rule in the remarks of this class.
    /// </summary>
    /// <param name="keyName">
    /// The Avalonia key name.
    /// </param>
    /// <param name="shift">
    /// Shift held.
    /// </param>
    /// <param name="control">
    /// Ctrl held.
    /// </param>
    /// <param name="alt">
    /// Alt held.
    /// </param>
    /// <returns>
    /// The 3270 key name, or null when the press is not a 3270 key.
    /// </returns>
    public string? Resolve(string keyName, bool shift, bool control, bool alt)
    {
        var chord = new PcKeyChord(keyName, shift, control, alt);
        string? name = Lookup(chord);
        if (name == null && shift && !control)
        {
            name = Lookup(chord.WithoutShift());
        }

        return name;
    }

    /// <summary>
    /// The PC keys mapped to a 3270 key, in the order given.
    /// </summary>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    /// <returns>
    /// The chords; empty when none.
    /// </returns>
    public List<PcKeyChord> ChordsFor(string key3270)
    {
        var chords = new List<PcKeyChord>();
        for (int i = 0; i < _bindings.Length; i++)
        {
            if (string.Equals(_bindings[i].Key3270, key3270, StringComparison.OrdinalIgnoreCase))
            {
                chords.Add(_bindings[i].Chord);
            }
        }

        return chords;
    }

    /// <summary>
    /// This map under another name, as the user's own.
    /// </summary>
    /// <param name="name">
    /// The new name.
    /// </param>
    /// <returns>
    /// The copy.
    /// </returns>
    public Ibm3270KeyMap CopyAs(string name) => new Ibm3270KeyMap(name, _bindings, isBuiltIn: false);

    /// <summary>
    /// This map with one more binding. Check it first (<see cref="Ibm3270KeyMaps.CheckBinding"/>).
    /// </summary>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    /// <returns>
    /// The new map.
    /// </returns>
    public Ibm3270KeyMap With(PcKeyChord chord, string key3270)
    {
        var list = new List<Ibm3270KeyBinding>(_bindings.Length + 1);
        list.AddRange(_bindings);
        list.Add(new Ibm3270KeyBinding(chord, key3270));
        return new Ibm3270KeyMap(Name, list, IsBuiltIn);
    }

    /// <summary>
    /// This map without the binding of one PC key.
    /// </summary>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <returns>
    /// The new map.
    /// </returns>
    public Ibm3270KeyMap Without(PcKeyChord chord)
    {
        var list = new List<Ibm3270KeyBinding>(_bindings.Length);
        for (int i = 0; i < _bindings.Length; i++)
        {
            if (_bindings[i].Chord != chord)
            {
                list.Add(_bindings[i]);
            }
        }

        return new Ibm3270KeyMap(Name, list, IsBuiltIn);
    }

    /// <summary>
    /// This map under a new name, keeping whether it is built in.
    /// </summary>
    /// <param name="name">
    /// The new name.
    /// </param>
    /// <returns>
    /// The new map.
    /// </returns>
    public Ibm3270KeyMap Renamed(string name) => new Ibm3270KeyMap(name, _bindings, IsBuiltIn);
}

/// <summary>
/// A terminal whose PC keys go through a 3270 key map (the IBM 3270 display).
/// </summary>
public interface IKeyMapTerminal
{
    /// <summary>
    /// Gets or sets the key map. Read on the UI thread at every key press, so a change takes
    /// effect at the next key.
    /// </summary>
    Ibm3270KeyMap KeyMap { get; set; }
}

/// <summary>
/// The built-in 3270 key maps, the keys RetroTerm itself owns (which no map may take), and the
/// rule for which map a connection gets.
/// </summary>
public static class Ibm3270KeyMaps
{
    /// <summary>The name of the map every connection gets unless it chose another.</summary>
    public const string RetroTermDefaultName = "RetroTerm default";

    /// <summary>The name of the map with wc3270's own default keys.</summary>
    public const string Wc3270StyleName = "x3270 / wc3270 style";

    /// <summary>The argument CONNECT, CONNSAVE and terminal_open take the key map by.</summary>
    public const string KeyMapArgument = "keymap";

    /// <summary>
    /// What the editor and the documents say about the lookup rule.
    /// </summary>
    public const string ShiftRule = "A key pressed with Shift (and without Ctrl) that has no Shift entry of its own presses what the key alone presses.";

    /// <summary>
    /// Gets the map RetroTerm always had (docs\spec\IBM3270\KEYBOARD.md section 7, with Ronny's
    /// choices of 22 and 29 November 2026).
    /// </summary>
    public static Ibm3270KeyMap RetroTermDefault { get; } = BuildRetroTermDefault();

    /// <summary>
    /// Gets wc3270's own default keys, read from the x3270 4.x source, not from memory: the keys
    /// wc3270 handles itself (wc3270/screen.c, the switch on wVirtualKeyCode: the arrows, Home,
    /// Tab, Delete, Backspace, Enter, F1 to F24) and its two base keymaps for Windows
    /// (Common/fb-c3270, keymap.base and keymap.base.3270). Only the keys that press a 3270 key
    /// are here; wc3270's own functions (Escape opens its prompt, PageUp and PageDown scroll its
    /// window back, Ctrl+C/V/X clipboard, Alt+K keypad, Ctrl+U delete field) have no 3270 key in
    /// RetroTerm and are left out.
    /// </summary>
    public static Ibm3270KeyMap Wc3270Style { get; } = BuildWc3270Style();

    private static readonly Ibm3270KeyMap[] BuiltInMaps = { RetroTermDefault, Wc3270Style };

    /// <summary>
    /// Gets the built-in maps, the default first.
    /// </summary>
    public static IReadOnlyList<Ibm3270KeyMap> BuiltIn => BuiltInMaps;

    /// <summary>
    /// The built-in map of a name, ignoring case, or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The map, or null.
    /// </returns>
    public static Ibm3270KeyMap? FindBuiltIn(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        for (int i = 0; i < BuiltInMaps.Length; i++)
        {
            if (string.Equals(BuiltInMaps[i].Name, name!.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return BuiltInMaps[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The map of a name, built-in or the user's own, or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="store">
    /// The user's maps; null for <see cref="Ibm3270KeyMapStore.Default"/>.
    /// </param>
    /// <returns>
    /// The map, or null.
    /// </returns>
    public static Ibm3270KeyMap? Find(string? name, Ibm3270KeyMapStore? store = null)
        => FindBuiltIn(name) ?? (store ?? Ibm3270KeyMapStore.Default).Find(name);

    /// <summary>
    /// The map a connection draws its keys from: the named one, or the default when none is named
    /// or the named one is gone (its file deleted).
    /// </summary>
    /// <param name="name">
    /// The connection's key map, or null.
    /// </param>
    /// <param name="store">
    /// The user's maps; null for <see cref="Ibm3270KeyMapStore.Default"/>.
    /// </param>
    /// <returns>
    /// The map.
    /// </returns>
    public static Ibm3270KeyMap Choose(string? name, Ibm3270KeyMapStore? store = null)
        => Find(name, store) ?? RetroTermDefault;

    /// <summary>
    /// Every map name, built-in first, then the user's in name order.
    /// </summary>
    /// <param name="store">
    /// The user's maps; null for <see cref="Ibm3270KeyMapStore.Default"/>.
    /// </param>
    /// <returns>
    /// The names.
    /// </returns>
    public static string[] Names(Ibm3270KeyMapStore? store = null)
    {
        IReadOnlyList<Ibm3270KeyMap> own = (store ?? Ibm3270KeyMapStore.Default).Maps;
        var names = new string[BuiltInMaps.Length + own.Count];
        for (int i = 0; i < BuiltInMaps.Length; i++)
        {
            names[i] = BuiltInMaps[i].Name;
        }

        for (int i = 0; i < own.Count; i++)
        {
            names[BuiltInMaps.Length + i] = own[i].Name;
        }

        return names;
    }

    /// <summary>
    /// Whether RetroTerm itself owns a PC key, so no key map may give it to the 3270. These are
    /// every shortcut the program answers on a terminal tab, found in the code, plus the two that
    /// Windows takes before any program sees them.
    /// </summary>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="what">
    /// What the key does in RetroTerm, or null.
    /// </param>
    /// <returns>
    /// True when the key is RetroTerm's or Windows'.
    /// </returns>
    public static bool IsReserved(PcKeyChord chord, out string? what)
    {
        what = null;
        string key = chord.Key;

        // TerminalCanvas.OnKeyDown step 0: zoom, Ctrl with any other modifier.
        if (chord.Control && (key is "OemPlus" or "Add"))
        {
            what = "zoom in";
        }
        else if (chord.Control && (key is "OemMinus" or "Subtract"))
        {
            what = "zoom out";
        }
        else if (chord.Control && (key is "D0" or "NumPad0"))
        {
            what = "zoom back to fit the window";
        }

        // TerminalCanvas.OnKeyDown step 1 and MainWindow.OnWindowKeyDown: Ctrl+Shift shortcuts.
        else if (chord.Control && chord.Shift && !chord.Alt)
        {
            what = key switch
            {
                "C" => "copy",
                "V" => "paste",
                "A" => "select all",
                "F" => "find",
                "N" => "quick connect",
                "Tab" => "previous tab",
                _ => null,
            };
        }

        // MainWindow.OnWindowKeyDown: Ctrl alone.
        else if (chord.Control && !chord.Shift && !chord.Alt)
        {
            what = key switch
            {
                "Tab" => "next tab",
                "T" => "new tab",
                "W" => "close tab",
                _ => null,
            };
        }

        // Windows: Alt+F4 closes the window, Alt+Tab switches programs.
        else if (chord.Alt && !chord.Control && !chord.Shift)
        {
            what = key switch
            {
                "F4" => "close the window (Windows)",
                "Tab" => "switch programs (Windows)",
                _ => null,
            };
        }

        return what != null;
    }

    /// <summary>
    /// Checks one more binding for a map: the 3270 key must be known, the PC key must not be
    /// RetroTerm's own, and it must not press another 3270 key already (a conflict).
    /// </summary>
    /// <param name="map">
    /// The map.
    /// </param>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="canonical">
    /// The 3270 key name in the program's spelling, when accepted.
    /// </param>
    /// <returns>
    /// Null when accepted, else why not, in plain words naming both keys.
    /// </returns>
    public static string? CheckBinding(Ibm3270KeyMap map, string? key3270, PcKeyChord chord, out string? canonical)
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (!Ibm3270KeyNames.TryFind(key3270, out canonical))
        {
            return "\"" + key3270 + "\" is not a 3270 key";
        }

        if (IsReserved(chord, out string? what))
        {
            canonical = null;
            return chord + " is RetroTerm's own key (" + what + "), so a 3270 key cannot have it";
        }

        string? taken = map.Lookup(chord);
        if (taken != null)
        {
            string already = string.Equals(taken, canonical, StringComparison.Ordinal)
                ? chord + " already presses " + taken
                : chord + " already presses " + taken + "; one PC key can press only one 3270 key, so take it off " + taken + " first";
            canonical = null;
            return already;
        }

        return null;
    }

    /// <summary>
    /// The declaration of the key map argument, shared by CONNECT, CONNSAVE and terminal_open.
    /// </summary>
    /// <returns>
    /// A new parameter description.
    /// </returns>
    public static Commands.CommandParameter KeyMapParameter()
    {
        return new Commands.CommandParameter(KeyMapArgument, Commands.CommandParameterType.String, required: false, defaultValue: null,
            "TN3270 display only: the key map, which PC key presses which 3270 key - \"" + RetroTermDefaultName
            + "\" (the default), \"" + Wc3270StyleName + "\" or one of your own (Preferences, 3270 key maps)");
    }

    private static Ibm3270KeyMap BuildRetroTermDefault()
    {
        // The table PcKeyToName held until 30 November 2026, entry for entry.
        var b = new List<Ibm3270KeyBinding>(64);

        // The partition keys (Ronny, 29 November 2026). Ctrl+Shift, because every plain, Shift
        // and Alt combination of these keys is taken already and Alt+Tab belongs to Windows.
        // PgUp shows the rows above, as on a PC: that is IBM's Scroll Down key (the window moves
        // up the presentation space, GA23-0059-4 p. 7-17), and PgDn shows the rows below, IBM's
        // Scroll Up (p. 7-16, 7-17).
        Add(b, "Right", true, true, false, "JUMP");
        Add(b, "PageUp", true, true, false, "SCROLLDOWN");
        Add(b, "PageDown", true, true, false, "SCROLLUP");

        // Alt+letter gives 3270 keys as in x3270 (Ronny, 22 November 2026).
        Add(b, "D1", false, false, true, "PA1");
        Add(b, "D2", false, false, true, "PA2");
        Add(b, "D3", false, false, true, "PA3");
        Add(b, "C", false, false, true, "CLEAR");
        Add(b, "R", false, false, true, "RESET");
        Add(b, "A", false, false, true, "ATTN");

        // CURSR BLINK and, with Shift as the 3278's ALT, ALT CURSR: the two legends of one key
        // (GA27-2890-4 p. 3-36). No oracle has a key for either.
        Add(b, "B", false, false, true, "CURSORBLINK");
        Add(b, "B", true, false, true, "ALTCURSOR");
        Add(b, "S", false, false, true, "SYSREQ"); // KEYBOARD.md section 8: PC SysRq is Alt+PrintScreen, which Windows takes
        Add(b, "D", false, false, true, "DUP");
        Add(b, "F", false, false, true, "FIELDMARK");
        Add(b, "E", false, false, true, "ERASEEOF");
        Add(b, "I", false, false, true, "INSERT");

        AddFunctionKeys(b, 12);

        Add(b, "Enter", false, false, false, "ENTER");

        // Shift+Enter is New Line (Ronny, 30 November 2026), as in x3270's own base keymap
        // (x3270/fb-x3270, x3270.keymap.base.3270: "Shift<Key>Return: Newline()"), tnz and
        // Vista TN3270. Before this line Shift+Enter fell back to Enter under the Shift rule and
        // sent an unfinished screen to the host. x3270, wc3270 and c3270 give Erase Input and
        // Cursor Select no default key at all (fb-x3270 base keymaps, Common/fb-c3270
        // keymap.base and keymap.base.3270, read at x3270 commit c8c5e07), so this map gives
        // them none either; they stay on the special keys bar, the on-screen keyboards and
        // SENDKEY.
        Add(b, "Enter", true, false, false, "NEWLINE");

        // PgUp/PgDn are PF7/PF8 as in tnz (Ronny, 22 November 2026).
        Add(b, "PageUp", false, false, false, "PF7");
        Add(b, "PageDown", false, false, false, "PF8");
        Add(b, "Tab", false, false, false, "TAB");
        Add(b, "Tab", true, false, false, "BACKTAB");
        Add(b, "Home", false, false, false, "HOME");
        Add(b, "Left", false, false, false, "LEFT");
        Add(b, "Right", false, false, false, "RIGHT");
        Add(b, "Up", false, false, false, "UP");
        Add(b, "Down", false, false, false, "DOWN");
        Add(b, "Back", false, false, false, "BACKSPACE");
        Add(b, "Delete", false, false, false, "DELETE");
        Add(b, "Insert", false, false, false, "INSERT");
        Add(b, "End", false, false, false, "END");
        return new Ibm3270KeyMap(RetroTermDefaultName, b, isBuiltIn: true);
    }

    private static Ibm3270KeyMap BuildWc3270Style()
    {
        var b = new List<Ibm3270KeyBinding>(72);

        // wc3270/screen.c, the default switch on wVirtualKeyCode (both modes, then 3270 mode,
        // then "Catch PF keys"): VK_UP/DOWN/LEFT/RIGHT, VK_HOME, VK_TAB, VK_DELETE,
        // VK_BACK (BackSpace), VK_RETURN (Enter), VK_F1 to VK_F24 (PF 1 to 24). VK_ESCAPE runs
        // wc3270's Escape action (its own prompt), which is no 3270 key.
        Add(b, "Up", false, false, false, "UP");
        Add(b, "Down", false, false, false, "DOWN");
        Add(b, "Left", false, false, false, "LEFT");
        Add(b, "Right", false, false, false, "RIGHT");
        Add(b, "Home", false, false, false, "HOME");
        Add(b, "Tab", false, false, false, "TAB");
        Add(b, "Delete", false, false, false, "DELETE");
        Add(b, "Back", false, false, false, "BACKSPACE");
        Add(b, "Enter", false, false, false, "ENTER");
        for (int i = 1; i <= 24; i++)
        {
            string n = i.ToString(CultureInfo.InvariantCulture);
            Add(b, "F" + n, false, false, false, "PF" + n);
        }

        // Common/fb-c3270, keymap.base for _WIN32: Alt 1/2/3 PA(1-3), Shift F1-F12 PF(13-24),
        // End FieldEnd (RetroTerm's END).
        Add(b, "D1", false, false, true, "PA1");
        Add(b, "D2", false, false, true, "PA2");
        Add(b, "D3", false, false, true, "PA3");
        for (int i = 1; i <= 12; i++)
        {
            Add(b, "F" + i.ToString(CultureInfo.InvariantCulture), true, false, false, "PF" + (i + 12).ToString(CultureInfo.InvariantCulture));
        }

        Add(b, "End", false, false, false, "END");

        // Common/fb-c3270, keymap.base.3270 for _WIN32.
        Add(b, "A", false, true, false, "ATTN");
        Add(b, "A", false, false, true, "ATTN");
        Add(b, "C", false, false, true, "CLEAR");
        Add(b, "D", false, true, false, "DUP");
        Add(b, "D", false, false, true, "DUP");
        Add(b, "E", false, false, true, "ERASEEOF");
        Add(b, "F", false, true, false, "FIELDMARK");
        Add(b, "F", false, false, true, "FIELDMARK");
        Add(b, "H", false, true, false, "BACKSPACE"); // Erase()
        Add(b, "I", false, false, true, "INSERT");    // Set(insertMode,true); RetroTerm's INSERT switches insert on and off
        Add(b, "I", false, true, false, "TAB");
        Add(b, "J", false, true, false, "NEWLINE");
        Add(b, "M", false, true, false, "ENTER");
        Add(b, "R", false, true, false, "RESET");
        Add(b, "R", false, false, true, "RESET");
        Add(b, "Insert", false, false, false, "INSERT"); // Toggle(insertMode)
        Add(b, "Tab", true, false, false, "BACKTAB");
        Add(b, "End", true, false, false, "ERASEEOF");
        return new Ibm3270KeyMap(Wc3270StyleName, b, isBuiltIn: true);
    }

    private static void AddFunctionKeys(List<Ibm3270KeyBinding> b, int count)
    {
        for (int i = 1; i <= count; i++)
        {
            string n = i.ToString(CultureInfo.InvariantCulture);
            Add(b, "F" + n, false, false, false, "PF" + n);
            Add(b, "F" + n, true, false, false, "PF" + (i + 12).ToString(CultureInfo.InvariantCulture));
        }
    }

    private static void Add(List<Ibm3270KeyBinding> b, string key, bool shift, bool control, bool alt, string key3270)
        => b.Add(new Ibm3270KeyBinding(new PcKeyChord(key, shift, control, alt), key3270));
}

/// <summary>
/// The user's own 3270 key maps: one readable JSON file per map in a folder (by default
/// %APPDATA%\RetroTerm\3270-key-maps), the same way the colour schemes are kept
/// (ColourSchemeStore). Built-in maps are never written; a user map starts as a copy.
/// </summary>
/// <remarks>
/// <para>
/// The file: <c>{ "name": "My keys", "keys": { "ENTER": [ "Enter", "Ctrl+M" ], "PF1": [ "F1" ] } }</c>,
/// each 3270 key (Ibm3270KeyNames) with the PC keys that press it. A 3270 key not listed has
/// no PC key (it is still on the on-screen keyboard and SENDKEY).
/// </para>
/// <para>
/// A file edited by hand is read entry by entry: an unknown 3270 key, a PC key that cannot be
/// read, a PC key RetroTerm owns, or a PC key a second 3270 key also claims is left out, and
/// each is reported by file and name in <see cref="Problems"/>.
/// </para>
/// </remarks>
public sealed class Ibm3270KeyMapStore
{
    // Relaxed escaping, so "Shift+End" is written as it reads and not as "Shift\u002BEnd": the
    // file is for people to read and edit.
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // A file edited by hand may write "Name" or "Keys".
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly object _lock = new();
    private readonly string _folder;
    private List<Ibm3270KeyMap>? _maps;
    private List<string> _problems = new();

    /// <summary>
    /// A store reading and writing the given folder. Tests pass a temporary one.
    /// </summary>
    /// <param name="folder">
    /// The folder of map files. It does not have to exist yet.
    /// </param>
    public Ibm3270KeyMapStore(string folder)
    {
        _folder = folder;
    }

    /// <summary>
    /// Gets the store the application uses: 3270-key-maps under RetroTerm in the
    /// application-data folder.
    /// </summary>
    public static Ibm3270KeyMapStore Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RetroTerm", "3270-key-maps"));

    /// <summary>
    /// Raised after a map was created, changed, renamed or deleted, or the folder read again.
    /// </summary>
    public event Action? Changed;

    /// <summary>Gets the folder the map files are in.</summary>
    public string Folder => _folder;

    /// <summary>
    /// Gets the user's maps, in name order.
    /// </summary>
    public IReadOnlyList<Ibm3270KeyMap> Maps
    {
        get
        {
            lock (_lock)
            {
                return EnsureLoaded().ToArray();
            }
        }
    }

    /// <summary>
    /// Gets what was wrong in the files at the last reading, one line per problem, each naming
    /// the file. Empty when every file was good.
    /// </summary>
    public IReadOnlyList<string> Problems
    {
        get
        {
            lock (_lock)
            {
                EnsureLoaded();
                return _problems.ToArray();
            }
        }
    }

    /// <summary>
    /// Reads the folder again (the editor calls this when it opens, so a hand edit is seen).
    /// </summary>
    public void Reload()
    {
        lock (_lock)
        {
            _maps = null;
            EnsureLoaded();
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// The user map of this name, ignoring case, or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The map, or null.
    /// </returns>
    public Ibm3270KeyMap? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        lock (_lock)
        {
            List<Ibm3270KeyMap> list = EnsureLoaded();
            int index = IndexOf(list, name!.Trim());
            return index < 0 ? null : list[index];
        }
    }

    /// <summary>
    /// The file a map of this name is kept in.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The full path.
    /// </returns>
    public string PathFor(string name) => Path.Combine(_folder, ColourSchemeStore.SafeFileName(name) + ".json");

    /// <summary>
    /// Makes a new map as a copy of any map, built-in or the user's own.
    /// </summary>
    /// <param name="source">
    /// The map to copy.
    /// </param>
    /// <param name="name">
    /// The new name.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The copy, or null when refused.
    /// </returns>
    public Ibm3270KeyMap? TryCopy(Ibm3270KeyMap source, string? name, out string? error)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        string? checkedName = CheckNewName(name, null, out error);
        if (checkedName == null)
        {
            return null;
        }

        Ibm3270KeyMap copy = source.CopyAs(checkedName);
        lock (_lock)
        {
            List<Ibm3270KeyMap> list = EnsureLoaded();
            if (!Write(copy, out error))
            {
                return null;
            }

            list.Add(copy);
            Sort(list);
        }

        Changed?.Invoke();
        return copy;
    }

    /// <summary>
    /// Renames a user map (its file is renamed with it).
    /// </summary>
    /// <param name="map">
    /// The map.
    /// </param>
    /// <param name="newName">
    /// The new name.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The renamed map, or null when refused.
    /// </returns>
    public Ibm3270KeyMap? TryRename(Ibm3270KeyMap map, string? newName, out string? error)
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (RefuseBuiltIn(map, out error))
        {
            return null;
        }

        string? checkedName = CheckNewName(newName, map.Name, out error);
        if (checkedName == null)
        {
            return null;
        }

        Ibm3270KeyMap renamed = map.Renamed(checkedName);
        lock (_lock)
        {
            List<Ibm3270KeyMap> list = EnsureLoaded();
            if (!Write(renamed, out error))
            {
                return null;
            }

            if (!string.Equals(PathFor(map.Name), PathFor(checkedName), StringComparison.OrdinalIgnoreCase))
            {
                TryDeleteFile(PathFor(map.Name));
            }

            int index = IndexOf(list, map.Name);
            if (index >= 0) list.RemoveAt(index);
            list.Add(renamed);
            Sort(list);
        }

        Changed?.Invoke();
        return renamed;
    }

    /// <summary>
    /// Deletes a user map and its file.
    /// </summary>
    /// <param name="map">
    /// The map.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// True when deleted.
    /// </returns>
    public bool TryDelete(Ibm3270KeyMap map, out string? error)
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (RefuseBuiltIn(map, out error))
        {
            return false;
        }

        lock (_lock)
        {
            if (!TryDeleteFile(PathFor(map.Name)))
            {
                error = "the file " + PathFor(map.Name) + " could not be deleted";
                return false;
            }

            List<Ibm3270KeyMap> list = EnsureLoaded();
            int index = IndexOf(list, map.Name);
            if (index >= 0) list.RemoveAt(index);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Gives a 3270 key one more PC key in a user map, refused by name when the PC key is
    /// RetroTerm's own or already presses a 3270 key (<see cref="Ibm3270KeyMaps.CheckBinding"/>).
    /// Saved at once.
    /// </summary>
    /// <param name="map">
    /// The map.
    /// </param>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The changed map, or null when refused.
    /// </returns>
    public Ibm3270KeyMap? TryBind(Ibm3270KeyMap map, string? key3270, PcKeyChord chord, out string? error)
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (RefuseBuiltIn(map, out error))
        {
            return null;
        }

        error = Ibm3270KeyMaps.CheckBinding(map, key3270, chord, out string? canonical);
        if (error != null)
        {
            return null;
        }

        return Replace(map, map.With(chord, canonical!), out error);
    }

    /// <summary>
    /// Takes a PC key off whatever 3270 key it presses in a user map. Saved at once.
    /// </summary>
    /// <param name="map">
    /// The map.
    /// </param>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The changed map, or null when refused.
    /// </returns>
    public Ibm3270KeyMap? TryUnbind(Ibm3270KeyMap map, PcKeyChord chord, out string? error)
    {
        if (map == null) throw new ArgumentNullException(nameof(map));
        if (RefuseBuiltIn(map, out error))
        {
            return null;
        }

        if (map.Lookup(chord) == null)
        {
            error = chord + " presses no 3270 key in \"" + map.Name + "\"";
            return null;
        }

        return Replace(map, map.Without(chord), out error);
    }

    private Ibm3270KeyMap? Replace(Ibm3270KeyMap old, Ibm3270KeyMap changed, out string? error)
    {
        lock (_lock)
        {
            List<Ibm3270KeyMap> list = EnsureLoaded();
            if (!Write(changed, out error))
            {
                return null;
            }

            int index = IndexOf(list, old.Name);
            if (index >= 0) list[index] = changed;
            else list.Add(changed);
            Sort(list);
        }

        Changed?.Invoke();
        return changed;
    }

    private static bool RefuseBuiltIn(Ibm3270KeyMap map, out string? error)
    {
        if (map.IsBuiltIn)
        {
            error = "\"" + map.Name + "\" is built in and cannot be changed; copy it to make your own";
            return true;
        }

        error = null;
        return false;
    }

    private string? CheckNewName(string? name, string? renaming, out string? error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "type a name for the key map";
            return null;
        }

        string trimmed = name!.Trim();
        if (Ibm3270KeyMaps.FindBuiltIn(trimmed) != null)
        {
            error = "\"" + trimmed + "\" is the name of a built-in key map";
            return null;
        }

        Ibm3270KeyMap? existing = Find(trimmed);
        if (existing != null && !string.Equals(existing.Name, renaming, StringComparison.OrdinalIgnoreCase))
        {
            error = "a key map called \"" + existing.Name + "\" exists already";
            return null;
        }

        error = null;
        return trimmed;
    }

    private bool Write(Ibm3270KeyMap map, out string? error)
    {
        try
        {
            Directory.CreateDirectory(_folder);

            // In the order of the 3270 key list, so the file reads like the editor.
            var keys = new Dictionary<string, string[]>();
            IReadOnlyList<string> names = Ibm3270KeyNames.All;
            for (int i = 0; i < names.Count; i++)
            {
                List<PcKeyChord> chords = map.ChordsFor(names[i]);
                if (chords.Count == 0)
                {
                    continue;
                }

                var texts = new string[chords.Count];
                for (int c = 0; c < texts.Length; c++)
                {
                    texts[c] = chords[c].ToString();
                }

                keys[names[i]] = texts;
            }

            var file = new MapFile { Name = map.Name, Keys = keys };
            File.WriteAllText(PathFor(map.Name), JsonSerializer.Serialize(file, WriteOptions));
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            error = "the key map could not be written to " + PathFor(map.Name) + ": " + ex.Message;
            return false;
        }
    }

    private static bool TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static int IndexOf(List<Ibm3270KeyMap> list, string name)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static void Sort(List<Ibm3270KeyMap> list)
        => list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

    private List<Ibm3270KeyMap> EnsureLoaded()
    {
        if (_maps != null)
        {
            return _maps;
        }

        _maps = new List<Ibm3270KeyMap>();
        _problems = new List<string>();
        if (Directory.Exists(_folder))
        {
            string[] files = Directory.GetFiles(_folder, "*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                Ibm3270KeyMap? map = ReadFile(files[i]);
                if (map == null)
                {
                    continue;
                }

                if (IndexOf(_maps, map.Name) >= 0)
                {
                    _problems.Add(Path.GetFileName(files[i]) + ": another file already holds a key map called \"" + map.Name + "\"; this one is not used");
                    continue;
                }

                _maps.Add(map);
            }
        }

        Sort(_maps);
        return _maps;
    }

    // One file. Null (and a problem written) when it cannot be used at all; otherwise a map of
    // every entry that could be used, and a problem for each one left out.
    private Ibm3270KeyMap? ReadFile(string path)
    {
        string file = Path.GetFileName(path);
        MapFile? stored;
        try
        {
            stored = JsonSerializer.Deserialize<MapFile>(File.ReadAllText(path), ReadOptions);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
        {
            _problems.Add(file + ": could not be read (" + ex.Message + "); not used");
            return null;
        }

        if (stored == null || string.IsNullOrWhiteSpace(stored.Name))
        {
            _problems.Add(file + ": has no \"name\"; not used");
            return null;
        }

        string name = stored.Name!.Trim();
        if (Ibm3270KeyMaps.FindBuiltIn(name) != null)
        {
            _problems.Add(file + ": \"" + name + "\" is the name of a built-in key map; not used");
            return null;
        }

        var map = new Ibm3270KeyMap(name, Array.Empty<Ibm3270KeyBinding>(), isBuiltIn: false);
        if (stored.Keys != null)
        {
            // Not a using: a using local is read-only, and MoveNext on a read-only struct
            // enumerator would run on a copy and never advance. Its Dispose does nothing.
            Dictionary<string, string[]>.Enumerator entry = stored.Keys.GetEnumerator();
            while (entry.MoveNext())
            {
                string key3270 = entry.Current.Key;
                string[]? chords = entry.Current.Value;
                if (!Ibm3270KeyNames.TryFind(key3270, out _))
                {
                    _problems.Add(file + ": \"" + key3270 + "\" is not a 3270 key; left out");
                    continue;
                }

                if (chords == null)
                {
                    continue;
                }

                for (int c = 0; c < chords.Length; c++)
                {
                    if (!PcKeyChord.TryParse(chords[c], out PcKeyChord chord, out string? parseError))
                    {
                        _problems.Add(file + ": " + key3270 + ": " + parseError + "; left out");
                        continue;
                    }

                    string? refused = Ibm3270KeyMaps.CheckBinding(map, key3270, chord, out string? canonical);
                    if (refused != null)
                    {
                        _problems.Add(file + ": " + key3270 + ": " + refused + "; left out");
                        continue;
                    }

                    map = map.With(chord, canonical!);
                }
            }
        }

        return map;
    }

    private sealed class MapFile
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string? Name { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("keys")]
        public Dictionary<string, string[]>? Keys { get; set; }
    }
}
