//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using System.Text.Json;
using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// Which kind of terminal a colour scheme is for. Each kind draws a different set of colours,
/// so each has its own list of colour slots (<see cref="ColourSchemeFamilies.Slots"/>).
/// </summary>
/// <remarks>
/// Two kinds, read from what the emulators draw (30 November 2026):
/// <list type="bullet">
/// <item>Text terminals: every terminal that is not a 3270. They draw a foreground and a
/// background; the ones whose profile has TerminalFeatures.AnsiColour (VT100, VT220 and later,
/// xterm, ANSI) also draw the sixteen ANSI colours, SGR 30-37 and 90-97, through the theme
/// (TerminalTheme.TryGetBaseColour). TDV, VT52 and Tektronix draw only the two. One kind for all
/// of them, because the old colour presets applied to all of them alike and must stay available
/// to every one; the sixteen slots are simply unused by a terminal that draws no ANSI colour.</item>
/// <item>IBM 3270 displays: background, cursor, the seven host colours X'F1' to X'F7' and the
/// four base colours (Ibm3270ColourScheme).</item>
/// </list>
/// </remarks>
public enum ColourSchemeFamily
{
    /// <summary>Every terminal that is not a 3270 display.</summary>
    Text,

    /// <summary>IBM 3270 displays (3277, 3278, 3279, 3179, 3180).</summary>
    Ibm3270,
}

/// <summary>
/// One colour a scheme sets: its key in the scheme file and the plain name shown in the editor.
/// </summary>
public sealed class ColourSlot
{
    /// <summary>
    /// A slot.
    /// </summary>
    /// <param name="key">
    /// The key in the scheme file, plain words in lower case ("background", "bright-red").
    /// </param>
    /// <param name="label">
    /// What the editor calls it.
    /// </param>
    public ColourSlot(string key, string label)
    {
        Key = key;
        Label = label;
    }

    /// <summary>Gets the key in the scheme file.</summary>
    public string Key { get; }

    /// <summary>Gets what the editor calls it.</summary>
    public string Label { get; }
}

/// <summary>
/// The two kinds of colour scheme, their slots, and which kind a terminal type takes.
/// </summary>
public static class ColourSchemeFamilies
{
    /// <summary>The family's name in a scheme file for text terminals.</summary>
    public const string TextId = "text";

    /// <summary>The family's name in a scheme file for 3270 displays.</summary>
    public const string Ibm3270Id = "3270";

    /// <summary>
    /// What a scheme made from scratch starts with: every colour white and the background
    /// black, so it can be used at once. The editor says so in these words.
    /// </summary>
    public const string ScratchDescription = "A new scheme starts as white on black: the background black and every other colour white.";

    // The sixteen ANSI colour names, in index order (SGR 30-37, then 90-97).
    private static readonly string[] AnsiKeys =
    {
        "black", "red", "green", "yellow", "blue", "magenta", "cyan", "white",
        "bright-black", "bright-red", "bright-green", "bright-yellow", "bright-blue", "bright-magenta", "bright-cyan", "bright-white",
    };

    private static readonly string[] AnsiLabels =
    {
        "Black (ANSI colour 0)", "Red (ANSI colour 1)", "Green (ANSI colour 2)", "Yellow (ANSI colour 3)",
        "Blue (ANSI colour 4)", "Magenta (ANSI colour 5)", "Cyan (ANSI colour 6)", "White (ANSI colour 7)",
        "Bright black (ANSI colour 8)", "Bright red (ANSI colour 9)", "Bright green (ANSI colour 10)", "Bright yellow (ANSI colour 11)",
        "Bright blue (ANSI colour 12)", "Bright magenta (ANSI colour 13)", "Bright cyan (ANSI colour 14)", "Bright white (ANSI colour 15)",
    };

    private static readonly ColourSlot[] TextSlots = BuildTextSlots();

    private static readonly ColourSlot[] Ibm3270Slots =
    {
        new ColourSlot("background", "Background"),
        new ColourSlot("cursor", "Cursor"),
        new ColourSlot("blue", "Host colour blue (X'F1')"),
        new ColourSlot("red", "Host colour red (X'F2')"),
        new ColourSlot("pink", "Host colour pink (X'F3')"),
        new ColourSlot("green", "Host colour green (X'F4')"),
        new ColourSlot("turquoise", "Host colour turquoise (X'F5')"),
        new ColourSlot("yellow", "Host colour yellow (X'F6')"),
        new ColourSlot("neutral", "Host colour neutral (X'F7'), also blank cells and line 25"),
        new ColourSlot("unprotected", "Field with no colour: unprotected"),
        new ColourSlot("unprotected-intensified", "Field with no colour: unprotected, intensified"),
        new ColourSlot("protected", "Field with no colour: protected"),
        new ColourSlot("protected-intensified", "Field with no colour: protected, intensified"),
    };

    /// <summary>
    /// The number of ANSI colours a text scheme sets.
    /// </summary>
    public const int AnsiColourCount = 16;

    /// <summary>
    /// The slots of a family, in the order the editor shows them and the file lists them.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// The slots. Text: background, foreground, then the sixteen ANSI colours. 3270: background,
    /// cursor, X'F1' to X'F7', then the four base colours.
    /// </returns>
    public static IReadOnlyList<ColourSlot> Slots(ColourSchemeFamily family)
        => family == ColourSchemeFamily.Ibm3270 ? Ibm3270Slots : TextSlots;

    /// <summary>
    /// The name of a family in a scheme file.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// "text" or "3270".
    /// </returns>
    public static string Id(ColourSchemeFamily family)
        => family == ColourSchemeFamily.Ibm3270 ? Ibm3270Id : TextId;

    /// <summary>
    /// The name of a family as the editor shows it.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// Plain words.
    /// </returns>
    public static string DisplayName(ColourSchemeFamily family)
        => family == ColourSchemeFamily.Ibm3270
            ? "IBM 3270 displays"
            : "Text terminals (VT, xterm, ANSI, TDV, VT52, Tektronix)";

    /// <summary>
    /// Reads a family name from a scheme file.
    /// </summary>
    /// <param name="id">
    /// The text in the file.
    /// </param>
    /// <param name="family">
    /// Receives the family.
    /// </param>
    /// <returns>
    /// True when the text names a family.
    /// </returns>
    public static bool TryParse(string? id, out ColourSchemeFamily family)
    {
        family = ColourSchemeFamily.Text;
        if (string.Equals(id, TextId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(id, Ibm3270Id, StringComparison.OrdinalIgnoreCase))
        {
            family = ColourSchemeFamily.Ibm3270;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The family a terminal type takes.
    /// </summary>
    /// <param name="emulatorType">
    /// The terminal type as a connection stores it.
    /// </param>
    /// <returns>
    /// Ibm3270 for a 3270 display, Text for everything else.
    /// </returns>
    public static ColourSchemeFamily FamilyOf(string? emulatorType)
        => TerminalSizeChoices.Is3270Display(emulatorType) ? ColourSchemeFamily.Ibm3270 : ColourSchemeFamily.Text;

    /// <summary>
    /// The colours a scheme made from scratch starts with (<see cref="ScratchDescription"/>).
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// One value per slot: "#000000" for the background, "#FFFFFF" for every other slot.
    /// </returns>
    public static string[] ScratchValues(ColourSchemeFamily family)
    {
        IReadOnlyList<ColourSlot> slots = Slots(family);
        var values = new string[slots.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = i == 0 ? "#000000" : "#FFFFFF";
        }

        return values;
    }

    /// <summary>
    /// The value a slot falls back to when a hand-edited file has a bad value or none: the
    /// family's default scheme (IBM 3279 for a 3270; for text, black, the White preset's
    /// foreground and the canonical ANSI palette).
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="slot">
    /// The slot index.
    /// </param>
    /// <returns>
    /// The colour as "#RRGGBB".
    /// </returns>
    public static string DefaultValue(ColourSchemeFamily family, int slot)
        => ColourSchemeCatalogue.FamilyDefault(family).Values[slot];

    /// <summary>
    /// The canonical value of an ANSI colour (TerminalPalette), as "#RRGGBB".
    /// </summary>
    /// <param name="index">
    /// 0 to 15.
    /// </param>
    /// <returns>
    /// The colour.
    /// </returns>
    public static string CanonicalAnsi(int index)
    {
        var (r, g, b) = TerminalPalette.GetRgb((byte)index);
        return TerminalColourMath.ToHex(r, g, b);
    }

    private static ColourSlot[] BuildTextSlots()
    {
        var slots = new ColourSlot[2 + AnsiColourCount];
        slots[0] = new ColourSlot("background", "Background");
        slots[1] = new ColourSlot("foreground", "Text (foreground) and cursor");
        for (int i = 0; i < AnsiColourCount; i++)
        {
            slots[2 + i] = new ColourSlot(AnsiKeys[i], AnsiLabels[i]);
        }

        return slots;
    }
}

/// <summary>
/// A colour scheme: a name, its family and a colour for every slot of the family. Built-in
/// schemes live in code and can never be changed, renamed or deleted; the user's own are files
/// (<see cref="ColourSchemeStore"/>).
/// </summary>
public sealed class ColourScheme
{
    private readonly string[] _values;

    /// <summary>
    /// A scheme.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="values">
    /// One "#RRGGBB" per slot of the family, in slot order. Copied.
    /// </param>
    /// <param name="isBuiltIn">
    /// True for a scheme that lives in code.
    /// </param>
    public ColourScheme(ColourSchemeFamily family, string name, IReadOnlyList<string> values, bool isBuiltIn)
    {
        int count = ColourSchemeFamilies.Slots(family).Count;
        if (values == null || values.Count != count)
        {
            throw new ArgumentException("a " + ColourSchemeFamilies.Id(family) + " scheme has " + count + " colours", nameof(values));
        }

        _values = new string[count];
        for (int i = 0; i < count; i++)
        {
            _values[i] = TerminalColourMath.Normalise(values[i]);
        }

        Family = family;
        Name = name;
        IsBuiltIn = isBuiltIn;
    }

    /// <summary>Gets the family.</summary>
    public ColourSchemeFamily Family { get; }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets whether this scheme lives in code (read-only).</summary>
    public bool IsBuiltIn { get; }

    /// <summary>Gets one "#RRGGBB" per slot, in slot order.</summary>
    public IReadOnlyList<string> Values => _values;

    /// <summary>Gets the background (slot 0 in both families).</summary>
    public string Background => _values[0];

    /// <summary>Gets the text colour of a text scheme, or the cursor of a 3270 scheme (slot 1).</summary>
    public string Foreground => _values[1];

    /// <summary>
    /// The value of a slot by its key, or null when the family has no such slot.
    /// </summary>
    /// <param name="key">
    /// The slot key.
    /// </param>
    /// <returns>
    /// The colour, or null.
    /// </returns>
    public string? Value(string key)
    {
        int index = SlotIndex(Family, key);
        return index < 0 ? null : _values[index];
    }

    /// <summary>
    /// The sixteen ANSI colours of a text scheme, or null when they are the canonical palette
    /// (every built-in), so the terminal draws exactly as it did before schemes existed.
    /// </summary>
    /// <returns>
    /// Sixteen colours, or null.
    /// </returns>
    public string[]? AnsiColoursIfChanged()
    {
        if (Family != ColourSchemeFamily.Text)
        {
            return null;
        }

        bool changed = false;
        var colours = new string[ColourSchemeFamilies.AnsiColourCount];
        for (int i = 0; i < colours.Length; i++)
        {
            colours[i] = _values[2 + i];
            if (!string.Equals(colours[i], ColourSchemeFamilies.CanonicalAnsi(i), StringComparison.OrdinalIgnoreCase))
            {
                changed = true;
            }
        }

        return changed ? colours : null;
    }

    /// <summary>
    /// This 3270 scheme in the form the emulator draws from.
    /// </summary>
    /// <returns>
    /// The 3270 scheme.
    /// </returns>
    public Ibm3270ColourScheme ToIbm3270()
    {
        if (Family != ColourSchemeFamily.Ibm3270)
        {
            throw new InvalidOperationException("'" + Name + "' is not a 3270 scheme");
        }

        var host = new string[Ibm3270ColourScheme.HostColourCount];
        for (int i = 0; i < host.Length; i++)
        {
            host[i] = _values[2 + i];
        }

        var baseColours = new string[Ibm3270ColourScheme.BaseColourCount];
        for (int i = 0; i < baseColours.Length; i++)
        {
            baseColours[i] = _values[2 + Ibm3270ColourScheme.HostColourCount + i];
        }

        return new Ibm3270ColourScheme(Name, _values[0], _values[1], host, baseColours);
    }

    /// <summary>
    /// The same colours under another name, as a user scheme.
    /// </summary>
    /// <param name="name">
    /// The new name.
    /// </param>
    /// <returns>
    /// The copy.
    /// </returns>
    public ColourScheme CopyAs(string name) => new ColourScheme(Family, name, _values, isBuiltIn: false);

    /// <summary>
    /// The same scheme with one slot changed.
    /// </summary>
    /// <param name="slot">
    /// The slot index.
    /// </param>
    /// <param name="value">
    /// The new colour.
    /// </param>
    /// <returns>
    /// The changed scheme.
    /// </returns>
    public ColourScheme WithValue(int slot, string value)
    {
        var values = (string[])_values.Clone();
        values[slot] = value;
        return new ColourScheme(Family, Name, values, IsBuiltIn);
    }

    /// <summary>
    /// The index of a slot by key, or -1.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="key">
    /// The key, ignoring case.
    /// </param>
    /// <returns>
    /// The index, or -1.
    /// </returns>
    public static int SlotIndex(ColourSchemeFamily family, string? key)
    {
        IReadOnlyList<ColourSlot> slots = ColourSchemeFamilies.Slots(family);
        for (int i = 0; i < slots.Count; i++)
        {
            if (string.Equals(slots[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>
/// The built-in schemes of both families, and every scheme a connection can choose: the built-in
/// ones and the user's own from <see cref="ColourSchemeStore.Default"/>.
/// </summary>
public static class ColourSchemeCatalogue
{
    private static readonly ColourScheme[] TextBuiltIn = BuildTextBuiltIn();
    private static readonly ColourScheme[] Ibm3270BuiltIn = Build3270BuiltIn();

    /// <summary>
    /// The built-in schemes of a family, in menu order.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// Text: the colour presets (TerminalColourPresets.BuiltIn) with the canonical ANSI palette,
    /// so a connection that chose one draws exactly as before. 3270: Ibm3270ColourSchemes.BuiltIn.
    /// </returns>
    public static IReadOnlyList<ColourScheme> BuiltIn(ColourSchemeFamily family)
        => family == ColourSchemeFamily.Ibm3270 ? Ibm3270BuiltIn : TextBuiltIn;

    /// <summary>
    /// The scheme a slot falls back to: IBM 3279 for a 3270, the White preset for text.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// The scheme.
    /// </returns>
    public static ColourScheme FamilyDefault(ColourSchemeFamily family)
    {
        IReadOnlyList<ColourScheme> builtIn = BuiltIn(family);
        if (family == ColourSchemeFamily.Ibm3270)
        {
            return builtIn[0];
        }

        for (int i = 0; i < builtIn.Count; i++)
        {
            if (builtIn[i].Name == "White")
            {
                return builtIn[i];
            }
        }

        return builtIn[0];
    }

    /// <summary>
    /// The built-in scheme of this name in the family, ignoring case, or null.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The scheme, or null.
    /// </returns>
    public static ColourScheme? FindBuiltIn(ColourSchemeFamily family, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name!.Trim();

        // The 3270 schemes' names before 30 November 2026 still find the scheme that took them
        // over (Ibm3270ColourSchemes.OldIbm3279Name), so a saved connection keeps its look and no
        // user scheme can take an old name.
        if (family == ColourSchemeFamily.Ibm3270)
        {
            if (string.Equals(trimmed, Ibm3270ColourSchemes.OldIbm3279Name, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = Ibm3270ColourSchemes.Ibm3279Name;
            }
            else if (string.Equals(trimmed, Ibm3270ColourSchemes.OldGreenScreenName, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = Ibm3270ColourSchemes.GreenScreenName;
            }
        }

        IReadOnlyList<ColourScheme> builtIn = BuiltIn(family);
        for (int i = 0; i < builtIn.Count; i++)
        {
            if (string.Equals(builtIn[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return builtIn[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Every scheme of a family: the built-in ones, then the user's own from a store.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="store">
    /// The user's schemes; null for <see cref="ColourSchemeStore.Default"/>.
    /// </param>
    /// <returns>
    /// The schemes.
    /// </returns>
    public static List<ColourScheme> All(ColourSchemeFamily family, ColourSchemeStore? store = null)
    {
        var all = new List<ColourScheme>(BuiltIn(family));
        IReadOnlyList<ColourScheme> user = (store ?? ColourSchemeStore.Default).Schemes;
        for (int i = 0; i < user.Count; i++)
        {
            if (user[i].Family == family)
            {
                all.Add(user[i]);
            }
        }

        return all;
    }

    /// <summary>
    /// The scheme of this name in the family, built-in first, ignoring case, or null.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="store">
    /// The user's schemes; null for <see cref="ColourSchemeStore.Default"/>.
    /// </param>
    /// <returns>
    /// The scheme, or null.
    /// </returns>
    public static ColourScheme? Find(ColourSchemeFamily family, string? name, ColourSchemeStore? store = null)
    {
        ColourScheme? builtIn = FindBuiltIn(family, name);
        if (builtIn != null)
        {
            return builtIn;
        }

        ColourScheme? user = (store ?? ColourSchemeStore.Default).Find(name);
        return user != null && user.Family == family ? user : null;
    }

    /// <summary>
    /// The names of every scheme of a family, built-in first.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="store">
    /// The user's schemes; null for <see cref="ColourSchemeStore.Default"/>.
    /// </param>
    /// <returns>
    /// The names.
    /// </returns>
    public static string[] Names(ColourSchemeFamily family, ColourSchemeStore? store = null)
    {
        List<ColourScheme> all = All(family, store);
        var names = new string[all.Count];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = all[i].Name;
        }

        return names;
    }

    private static ColourScheme[] BuildTextBuiltIn()
    {
        IReadOnlyList<TerminalColourPreset> presets = TerminalColourPresets.BuiltIn;
        var schemes = new ColourScheme[presets.Count];
        for (int p = 0; p < presets.Count; p++)
        {
            var values = new string[2 + ColourSchemeFamilies.AnsiColourCount];
            values[0] = presets[p].Background;
            values[1] = presets[p].Foreground;
            for (int i = 0; i < ColourSchemeFamilies.AnsiColourCount; i++)
            {
                values[2 + i] = ColourSchemeFamilies.CanonicalAnsi(i);
            }

            schemes[p] = new ColourScheme(ColourSchemeFamily.Text, presets[p].Name, values, isBuiltIn: true);
        }

        return schemes;
    }

    private static ColourScheme[] Build3270BuiltIn()
    {
        IReadOnlyList<Ibm3270ColourScheme> builtIn = Ibm3270ColourSchemes.BuiltIn;
        var schemes = new ColourScheme[builtIn.Count];
        for (int s = 0; s < builtIn.Count; s++)
        {
            Ibm3270ColourScheme scheme = builtIn[s];
            var values = new string[2 + Ibm3270ColourScheme.HostColourCount + Ibm3270ColourScheme.BaseColourCount];
            values[0] = scheme.Background;
            values[1] = scheme.Foreground;
            for (int i = 0; i < Ibm3270ColourScheme.HostColourCount; i++)
            {
                values[2 + i] = scheme.HostColours[i];
            }

            for (int i = 0; i < Ibm3270ColourScheme.BaseColourCount; i++)
            {
                values[2 + Ibm3270ColourScheme.HostColourCount + i] = scheme.BaseColours[i];
            }

            schemes[s] = new ColourScheme(ColourSchemeFamily.Ibm3270, scheme.Name, values, isBuiltIn: true);
        }

        return schemes;
    }
}

/// <summary>
/// The user's own colour schemes: one JSON file per scheme in a folder (Ronny, 30 November 2026:
/// %APPDATA%\RetroTerm\colour-schemes, next to the other settings, for easy backup and editing by
/// hand). Built-in schemes are never written here and can never be changed through it.
/// </summary>
/// <remarks>
/// <para>
/// A file holds the name, the family ("text" or "3270") and one "#RRGGBB" per slot under the
/// slot's plain key, indented. A file edited by hand with a bad value or a missing slot is
/// reported by name in <see cref="Problems"/> (and so in the editor and the log), and the slot
/// falls back to the family's default; a file that cannot be read at all, or has no name or no
/// family it knows, is reported and not used. Never a crash, never a silent drop.
/// </para>
/// <para>
/// The colour presets saved before schemes existed (terminal-colours.json, UserTerminalColourStore)
/// are moved into this folder once, as text schemes with the canonical ANSI colours, and the old
/// file is renamed to terminal-colours.json.bak.
/// </para>
/// </remarks>
public sealed class ColourSchemeStore
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly object _lock = new();
    private readonly string _folder;
    private readonly string? _legacyPresetFile;
    private List<ColourScheme>? _schemes;
    private List<string> _problems = new();

    /// <summary>
    /// A store reading and writing the given folder. Tests pass a temporary one.
    /// </summary>
    /// <param name="folder">
    /// The folder of scheme files. It does not have to exist yet.
    /// </param>
    /// <param name="legacyPresetFile">
    /// The old terminal-colours.json to move in once, or null for none.
    /// </param>
    public ColourSchemeStore(string folder, string? legacyPresetFile = null)
    {
        _folder = folder;
        _legacyPresetFile = legacyPresetFile;
    }

    /// <summary>
    /// The store the application uses: colour-schemes under RetroTerm in the application-data
    /// folder, with terminal-colours.json there moved in once.
    /// </summary>
    public static ColourSchemeStore Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RetroTerm", "colour-schemes"),
        UserTerminalColourStore.DefaultPath);

    /// <summary>
    /// Raised after a scheme was created, changed, renamed or deleted, or the folder read again.
    /// </summary>
    public event Action? Changed;

    /// <summary>Gets the folder the scheme files are in.</summary>
    public string Folder => _folder;

    /// <summary>
    /// Gets the user's schemes, both families, in name order.
    /// </summary>
    public IReadOnlyList<ColourScheme> Schemes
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
    /// Gets what was wrong in the files at the last reading, one line per problem, each naming the
    /// file. Empty when every file was good.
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
    /// Reads the folder again (at start-up the first use reads it; the editor calls this when it
    /// opens, so a file edited by hand meanwhile is seen).
    /// </summary>
    public void Reload()
    {
        lock (_lock)
        {
            _schemes = null;
            EnsureLoaded();
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// The user scheme of this name, ignoring case, or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The scheme, or null.
    /// </returns>
    public ColourScheme? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            int index = IndexOf(list, name!.Trim());
            return index < 0 ? null : list[index];
        }
    }

    /// <summary>
    /// Makes a new scheme from scratch (<see cref="ColourSchemeFamilies.ScratchDescription"/>).
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The new scheme, or null when refused.
    /// </returns>
    public ColourScheme? TryCreate(ColourSchemeFamily family, string? name, out string? error)
    {
        string? checkedName = CheckNewName(family, name, null, out error);
        if (checkedName == null)
        {
            return null;
        }

        return Add(new ColourScheme(family, checkedName, ColourSchemeFamilies.ScratchValues(family), isBuiltIn: false), out error);
    }

    /// <summary>
    /// Makes a new scheme as a copy of any scheme, built-in or the user's own.
    /// </summary>
    /// <param name="source">
    /// The scheme to copy.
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
    public ColourScheme? TryCopy(ColourScheme source, string? name, out string? error)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        string? checkedName = CheckNewName(source.Family, name, null, out error);
        if (checkedName == null)
        {
            return null;
        }

        return Add(source.CopyAs(checkedName), out error);
    }

    /// <summary>
    /// Renames a user scheme. A built-in scheme is refused.
    /// </summary>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="newName">
    /// The new name.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The renamed scheme, or null when refused.
    /// </returns>
    public ColourScheme? TryRename(ColourScheme scheme, string? newName, out string? error)
    {
        if (scheme == null) throw new ArgumentNullException(nameof(scheme));
        if (RefuseBuiltIn(scheme, out error))
        {
            return null;
        }

        string? checkedName = CheckNewName(scheme.Family, newName, scheme.Name, out error);
        if (checkedName == null)
        {
            return null;
        }

        var renamed = new ColourScheme(scheme.Family, checkedName, scheme.Values, isBuiltIn: false);
        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            int index = IndexOf(list, scheme.Name);
            if (index < 0)
            {
                error = "there is no scheme called '" + scheme.Name + "'";
                return null;
            }

            if (!Write(renamed, out error))
            {
                return null;
            }

            string oldPath = PathFor(scheme.Name);
            if (!string.Equals(oldPath, PathFor(checkedName), StringComparison.OrdinalIgnoreCase))
            {
                TryDeleteFile(oldPath);
            }

            list[index] = renamed;
            Sort(list);
        }

        Changed?.Invoke();
        return renamed;
    }

    /// <summary>
    /// Deletes a user scheme and its file. A built-in scheme is refused. A connection that chose
    /// it falls back to its family's default (Ibm3270ColourSchemes.Choose for a 3270, the
    /// Preferences default or the theme for text), and the connection dialog says so.
    /// </summary>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// True when it was deleted.
    /// </returns>
    public bool TryDelete(ColourScheme scheme, out string? error)
    {
        if (scheme == null) throw new ArgumentNullException(nameof(scheme));
        if (RefuseBuiltIn(scheme, out error))
        {
            return false;
        }

        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            int index = IndexOf(list, scheme.Name);
            if (index < 0)
            {
                error = "there is no scheme called '" + scheme.Name + "'";
                return false;
            }

            if (!TryDeleteFile(PathFor(scheme.Name)))
            {
                error = "the file " + PathFor(scheme.Name) + " could not be deleted";
                return false;
            }

            list.RemoveAt(index);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Changes one colour of a user scheme and writes its file. A built-in scheme is refused.
    /// </summary>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="slot">
    /// The slot index (ColourSchemeFamilies.Slots).
    /// </param>
    /// <param name="value">
    /// The colour, as hex.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// The changed scheme, or null when refused.
    /// </returns>
    public ColourScheme? TrySetSlot(ColourScheme scheme, int slot, string? value, out string? error)
    {
        if (scheme == null) throw new ArgumentNullException(nameof(scheme));
        if (RefuseBuiltIn(scheme, out error))
        {
            return null;
        }

        if (slot < 0 || slot >= ColourSchemeFamilies.Slots(scheme.Family).Count)
        {
            error = "slot " + slot + " is not a slot of a " + ColourSchemeFamilies.Id(scheme.Family) + " scheme";
            return null;
        }

        if (!TerminalColourMath.TryParseHex(value, out _))
        {
            error = "a colour is a hex value like #00FF88, got '" + value + "'";
            return null;
        }

        ColourScheme changed = scheme.WithValue(slot, TerminalColourMath.Normalise(value!));
        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            int index = IndexOf(list, scheme.Name);
            if (index < 0)
            {
                error = "there is no scheme called '" + scheme.Name + "'";
                return null;
            }

            if (!Write(changed, out error))
            {
                return null;
            }

            list[index] = changed;
        }

        Changed?.Invoke();
        return changed;
    }

    /// <summary>
    /// Saves a text scheme with these two colours and the canonical ANSI colours, replacing the
    /// two colours of a user text scheme of the same name (the old "save as a preset" of the
    /// colour picker, UserTerminalColourStore.TrySave).
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="foreground">
    /// The text colour.
    /// </param>
    /// <param name="background">
    /// The background.
    /// </param>
    /// <param name="error">
    /// Why it was refused, or null.
    /// </param>
    /// <returns>
    /// True when it was saved.
    /// </returns>
    public bool TrySaveTextPair(string? name, string foreground, string background, out string? error)
    {
        ColourScheme? existing = Find(name);
        if (existing != null && existing.Family == ColourSchemeFamily.Text)
        {
            ColourScheme? step = TrySetSlot(existing, 0, background, out error);
            return step != null && TrySetSlot(step, 1, foreground, out error) != null;
        }

        string? checkedName = CheckNewName(ColourSchemeFamily.Text, name, null, out error);
        if (checkedName == null)
        {
            return false;
        }

        if (!TerminalColourMath.TryParseHex(foreground, out _) || !TerminalColourMath.TryParseHex(background, out _))
        {
            error = "Both colours must be hex values like #00FF88.";
            return false;
        }

        return Add(new ColourScheme(ColourSchemeFamily.Text, checkedName, TextValues(foreground, background), isBuiltIn: false), out error) != null;
    }

    /// <summary>
    /// The file a scheme of this name is kept in: the name with every character a file name may
    /// not hold replaced by '_', and ".json".
    /// </summary>
    /// <param name="name">
    /// The scheme name.
    /// </param>
    /// <returns>
    /// The full path.
    /// </returns>
    public string PathFor(string name) => Path.Combine(_folder, SafeFileName(name) + ".json");

    /// <summary>
    /// A scheme name made safe as a file name.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The name with every character outside letters, digits, space, '-', '_', '(' and ')'
    /// replaced by '_'. Kept the same on every platform, so a folder copied from one machine
    /// to another reads back the same.
    /// </returns>
    public static string SafeFileName(string name)
    {
        var sb = new StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            bool safe = char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '(' || c == ')';
            sb.Append(safe ? c : '_');
        }

        return sb.ToString().Trim();
    }

    private static string[] TextValues(string foreground, string background)
    {
        var values = new string[2 + ColourSchemeFamilies.AnsiColourCount];
        values[0] = TerminalColourMath.Normalise(background);
        values[1] = TerminalColourMath.Normalise(foreground);
        for (int i = 0; i < ColourSchemeFamilies.AnsiColourCount; i++)
        {
            values[2 + i] = ColourSchemeFamilies.CanonicalAnsi(i);
        }

        return values;
    }

    private static bool RefuseBuiltIn(ColourScheme scheme, out string? error)
    {
        if (scheme.IsBuiltIn)
        {
            error = "\"" + scheme.Name + "\" is built-in - copy it to change it";
            return true;
        }

        error = null;
        return false;
    }

    // Null and the reason when the name cannot be used for a new or renamed scheme: empty, a
    // built-in name of the family, a name another user scheme has (any family: one folder), or
    // a name that is nothing but unsafe characters.
    private string? CheckNewName(ColourSchemeFamily family, string? name, string? renaming, out string? error)
    {
        string trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            error = "Give the scheme a name.";
            return null;
        }

        if (SafeFileName(trimmed).Trim('_').Length == 0)
        {
            error = "A scheme name needs at least one letter or digit.";
            return null;
        }

        if (ColourSchemeCatalogue.FindBuiltIn(family, trimmed) != null)
        {
            error = "\"" + trimmed + "\" is a built-in scheme. Choose another name.";
            return null;
        }

        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            for (int i = 0; i < list.Count; i++)
            {
                if (renaming != null && string.Equals(list[i].Name, renaming, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.Equals(list[i].Name, trimmed, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(SafeFileName(list[i].Name), SafeFileName(trimmed), StringComparison.OrdinalIgnoreCase))
                {
                    error = "There is already a scheme called \"" + list[i].Name + "\".";
                    return null;
                }
            }
        }

        error = null;
        return trimmed;
    }

    private ColourScheme? Add(ColourScheme scheme, out string? error)
    {
        lock (_lock)
        {
            List<ColourScheme> list = EnsureLoaded();
            if (!Write(scheme, out error))
            {
                return null;
            }

            list.Add(scheme);
            Sort(list);
        }

        Changed?.Invoke();
        return scheme;
    }

    private bool Write(ColourScheme scheme, out string? error)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            IReadOnlyList<ColourSlot> slots = ColourSchemeFamilies.Slots(scheme.Family);
            var colours = new Dictionary<string, string>();
            for (int i = 0; i < slots.Count; i++)
            {
                colours[slots[i].Key] = scheme.Values[i];
            }

            var file = new SchemeFile { Name = scheme.Name, Family = ColourSchemeFamilies.Id(scheme.Family), Colours = colours };
            File.WriteAllText(PathFor(scheme.Name), JsonSerializer.Serialize(file, WriteOptions));
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            error = "the scheme could not be written to " + PathFor(scheme.Name) + ": " + ex.Message;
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

    private static int IndexOf(List<ColourScheme> list, string name)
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

    private static void Sort(List<ColourScheme> list)
        => list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

    private List<ColourScheme> EnsureLoaded()
    {
        if (_schemes != null)
        {
            return _schemes;
        }

        _schemes = new List<ColourScheme>();
        _problems = new List<string>();
        MoveLegacyPresetsIn();

        if (Directory.Exists(_folder))
        {
            string[] files = Directory.GetFiles(_folder, "*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                ColourScheme? scheme = ReadFile(files[i]);
                if (scheme == null)
                {
                    continue;
                }

                if (IndexOf(_schemes, scheme.Name) >= 0)
                {
                    _problems.Add(Path.GetFileName(files[i]) + ": another file already holds a scheme called \"" + scheme.Name + "\"; this one is not used");
                    continue;
                }

                _schemes.Add(scheme);
            }
        }

        Sort(_schemes);
        return _schemes;
    }

    // One file. Null (and a problem written) when it cannot be used at all; a scheme with the
    // bad or missing slots set to the family default (and a problem per slot) otherwise.
    private ColourScheme? ReadFile(string path)
    {
        string file = Path.GetFileName(path);
        SchemeFile? stored;
        try
        {
            stored = JsonSerializer.Deserialize<SchemeFile>(File.ReadAllText(path));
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

        if (!ColourSchemeFamilies.TryParse(stored.Family, out ColourSchemeFamily family))
        {
            _problems.Add(file + ": \"family\" must be \"" + ColourSchemeFamilies.TextId + "\" or \"" + ColourSchemeFamilies.Ibm3270Id
                + "\", got \"" + stored.Family + "\"; not used");
            return null;
        }

        string name = stored.Name!.Trim();
        if (ColourSchemeCatalogue.FindBuiltIn(family, name) != null)
        {
            _problems.Add(file + ": \"" + name + "\" is the name of a built-in scheme; not used");
            return null;
        }

        IReadOnlyList<ColourSlot> slots = ColourSchemeFamilies.Slots(family);
        var values = new string[slots.Count];

        // Keys compared ignoring case: a file edited by hand may write "Background".
        // Copied entry by entry, so two keys that differ only in case cannot throw: the later wins.
        var colours = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (stored.Colours != null)
        {
            // Not a using: a using local is read-only, and MoveNext on a read-only struct
            // enumerator would run on a copy and never advance. Its Dispose does nothing.
            Dictionary<string, string>.Enumerator entry = stored.Colours.GetEnumerator();
            while (entry.MoveNext())
            {
                colours[entry.Current.Key] = entry.Current.Value;
            }
        }
        for (int i = 0; i < slots.Count; i++)
        {
            colours.TryGetValue(slots[i].Key, out string? value);

            if (TerminalColourMath.TryParseHex(value, out _))
            {
                values[i] = value!;
                continue;
            }

            values[i] = ColourSchemeFamilies.DefaultValue(family, i);
            _problems.Add(file + ": " + (value == null ? "no \"" + slots[i].Key + "\"" : "\"" + slots[i].Key + "\" is \"" + value + "\", not a colour")
                + "; using " + values[i] + " from " + ColourSchemeCatalogue.FamilyDefault(family).Name);
        }

        return new ColourScheme(family, name, values, isBuiltIn: false);
    }

    // Moves the presets of the old terminal-colours.json in as text schemes, once: the old file
    // is renamed to .bak afterwards, so the next start finds nothing to move.
    private void MoveLegacyPresetsIn()
    {
        if (_legacyPresetFile == null || !File.Exists(_legacyPresetFile))
        {
            return;
        }

        string legacyName = Path.GetFileName(_legacyPresetFile);
        List<LegacyPreset>? presets = null;
        try
        {
            presets = JsonSerializer.Deserialize<List<LegacyPreset>>(File.ReadAllText(_legacyPresetFile));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
        {
            _problems.Add(legacyName + ": the old colour presets could not be read (" + ex.Message + "); nothing was moved");
        }

        int moved = 0;
        if (presets != null)
        {
            Directory.CreateDirectory(_folder);
            for (int i = 0; i < presets.Count; i++)
            {
                LegacyPreset preset = presets[i];
                string name = preset.Name?.Trim() ?? string.Empty;
                if (name.Length == 0 || !TerminalColourMath.TryParseHex(preset.Foreground, out _) || !TerminalColourMath.TryParseHex(preset.Background, out _))
                {
                    _problems.Add(legacyName + ": old preset " + (i + 1) + " (\"" + name + "\") has no name or a colour that is not hex; not moved");
                    continue;
                }

                if (File.Exists(PathFor(name)) || ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Text, name) != null)
                {
                    _problems.Add(legacyName + ": old preset \"" + name + "\" was not moved, a scheme of that name exists");
                    continue;
                }

                var scheme = new ColourScheme(ColourSchemeFamily.Text, name, TextValues(preset.Foreground!, preset.Background!), isBuiltIn: false);
                if (Write(scheme, out string? error))
                {
                    moved++;
                }
                else
                {
                    _problems.Add(legacyName + ": old preset \"" + name + "\" was not moved: " + error);
                }
            }
        }

        try
        {
            string backup = _legacyPresetFile + ".bak";
            if (File.Exists(backup))
            {
                File.Delete(backup);
            }

            File.Move(_legacyPresetFile, backup);
            _problems.Add(legacyName + ": " + moved + " old colour preset(s) moved into " + _folder + "; the old file is kept as " + Path.GetFileName(backup));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            _problems.Add(legacyName + ": could not be renamed to .bak (" + ex.Message + "); it will be read again next time");
        }
    }

    // The JSON of one scheme file. Property names are written in lower case by the attribute
    // so the file reads as plain words.
    private sealed class SchemeFile
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string? Name { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("family")]
        public string? Family { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("colours")]
        public Dictionary<string, string>? Colours { get; set; }
    }

    // One entry of the old terminal-colours.json.
    private sealed class LegacyPreset
    {
        public string? Name { get; set; }

        public string? Foreground { get; set; }

        public string? Background { get; set; }
    }
}
