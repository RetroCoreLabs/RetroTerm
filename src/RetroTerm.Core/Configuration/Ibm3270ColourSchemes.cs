//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Configuration;

/// <summary>
/// One set of colours a 3270 screen is drawn in: the screen background, the colour the cursor
/// and other uncoloured marks take, a colour for each host colour value X'F1' to X'F7', and the
/// four base colours a field with no colour of its own is drawn in.
/// </summary>
/// <remarks>
/// <para>
/// Ronny, 30 November 2026: a 3270 connection chooses a colour scheme, the way x3270 does,
/// because changing only the background left some host colours unreadable.
/// </para>
/// <para>
/// Only X'F1' to X'F7' have a slot. X'F8' to X'FF' exist only in x3270's query reply, not in our
/// manuals (docs\spec\IBM3270\3270-DATA-STREAM.md, the colour table), RetroIO's Color query reply
/// tells the host about X'F1' to X'F7' only, and the emulator draws any other value in the
/// field's own colour. A slot nothing can ask for would be a colour nobody ever sees.
/// </para>
/// </remarks>
public sealed class Ibm3270ColourScheme
{
    /// <summary>
    /// How many host colour slots a scheme has: X'F1' to X'F7'.
    /// </summary>
    public const int HostColourCount = 7;

    /// <summary>
    /// How many base colour slots a scheme has (see <see cref="BaseColours"/>).
    /// </summary>
    public const int BaseColourCount = 4;

    /// <summary>
    /// A scheme with the given colours.
    /// </summary>
    /// <param name="name">
    /// The name shown in the connection dialog and the tab menu.
    /// </param>
    /// <param name="background">
    /// The screen background, as "#RRGGBB".
    /// </param>
    /// <param name="foreground">
    /// The colour of the cursor and of anything the host did not colour, as "#RRGGBB".
    /// </param>
    /// <param name="hostColours">
    /// Seven colours, for X'F1' blue, X'F2' red, X'F3' pink, X'F4' green, X'F5' turquoise,
    /// X'F6' yellow and X'F7' neutral, in that order.
    /// </param>
    /// <param name="baseColours">
    /// Four colours: unprotected normal, unprotected intensified, protected normal, protected
    /// intensified.
    /// </param>
    /// <param name="usesConnectionBackground">
    /// True for the scheme whose background the connection chooses ("Background only").
    /// </param>
    public Ibm3270ColourScheme(string name, string background, string foreground, string[] hostColours, string[] baseColours, bool usesConnectionBackground = false)
    {
        if (hostColours == null || hostColours.Length != HostColourCount)
        {
            throw new ArgumentException("a 3270 scheme has seven host colours, X'F1' to X'F7'", nameof(hostColours));
        }

        if (baseColours == null || baseColours.Length != BaseColourCount)
        {
            throw new ArgumentException("a 3270 scheme has four base colours", nameof(baseColours));
        }

        Name = name;
        Background = background;
        Foreground = foreground;
        HostColours = hostColours;
        BaseColours = baseColours;
        UsesConnectionBackground = usesConnectionBackground;
    }

    /// <summary>
    /// Gets the name shown in the connection dialog and the tab menu.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the screen background, as "#RRGGBB". For <see cref="UsesConnectionBackground"/> this
    /// is only the colour used when the connection chose none.
    /// </summary>
    public string Background { get; }

    /// <summary>
    /// Gets the colour of the cursor and of anything the host did not colour, as "#RRGGBB".
    /// </summary>
    public string Foreground { get; }

    /// <summary>
    /// Gets the seven host colours, X'F1' to X'F7' in order (index 0 is X'F1').
    /// </summary>
    public IReadOnlyList<string> HostColours { get; }

    /// <summary>
    /// Gets the four base colours for a field with no colour of its own: index 0 unprotected
    /// normal, 1 unprotected intensified, 2 protected normal, 3 protected intensified.
    /// </summary>
    /// <remarks>
    /// The order is x3270's: its scheme resource ends in four host colour numbers, read into
    /// field_fg[0..3] (x3270\screen.c, xfer_color_scheme, slots 19 to 22), and indexed by
    /// DEFCOLOR_MAP(fa) = ((fa AND FA_PROTECT) shift right 4) OR ((fa AND FA_INT_HIGH_SEL) shift
    /// right 3) (screen.c line 4435): protected adds 2, intensified adds 1. An unformatted screen
    /// takes index 0.
    /// </remarks>
    public IReadOnlyList<string> BaseColours { get; }

    /// <summary>
    /// Gets whether the connection chooses the background (the "Background only" scheme). The
    /// host colours stay exactly the IBM 3279 ones.
    /// </summary>
    public bool UsesConnectionBackground { get; }

    /// <summary>
    /// The colour for a host colour value.
    /// </summary>
    /// <param name="value">
    /// X'F1' to X'F7'.
    /// </param>
    /// <returns>
    /// The colour as "#RRGGBB", or null for any other value (the caller keeps the field's colour).
    /// </returns>
    public string? HostColour(byte value)
    {
        if (value < 0xF1 || value > 0xF7)
        {
            return null;
        }

        return HostColours[value - 0xF1];
    }
}

/// <summary>
/// The colour schemes a 3270 connection can choose, and the rule for which one a connection gets.
/// THE one place they are defined.
/// </summary>
public static class Ibm3270ColourSchemes
{
    /// <summary>
    /// The name of the default scheme.
    /// </summary>
    public const string Ibm3279Name = "IBM 3279 bright";

    /// <summary>
    /// The name of the softer 3279 look, web3270's "3279" theme.
    /// </summary>
    public const string Ibm3279SoftName = "IBM 3279 soft";

    /// <summary>
    /// The name of the scheme with a white background.
    /// </summary>
    public const string ReverseName = "Reverse";

    /// <summary>
    /// The name of the 3278 monochrome look in two greens.
    /// </summary>
    public const string GreenScreenName = "Green screen two-tone";

    /// <summary>
    /// The name of the monochrome look in several shades of green, web3270's "Green Screen" theme.
    /// </summary>
    public const string GreenScreenShadedName = "Green screen shaded";

    /// <summary>
    /// The names the two schemes had before 30 November 2026. A connection saved with one of them
    /// draws in the scheme that took it over: "IBM 3279" is IBM 3279 bright, "Green screen" is
    /// Green screen two-tone (Ronny's decision, 30 November 2026).
    /// </summary>
    public const string OldIbm3279Name = "IBM 3279";

    /// <summary>
    /// The old name of Green screen two-tone. See OldIbm3279Name.
    /// </summary>
    public const string OldGreenScreenName = "Green screen";

    /// <summary>
    /// The name of RetroTerm's own monochrome look in two ambers.
    /// </summary>
    public const string AmberName = "Amber";

    /// <summary>
    /// The name of the scheme where the user picks only the background.
    /// </summary>
    public const string BackgroundOnlyName = "Background only";

    /// <summary>
    /// The warning the connection dialog shows next to "Background only".
    /// </summary>
    public const string BackgroundOnlyWarning =
        "Background only: the host colours stay the IBM 3279 ones, so on a light or coloured background some of them may be hard to read.";

    // Nobody here has IBM's own RGB values for the 3279's colours: IBM's manuals name the colours
    // but give no numbers. Every scheme below is therefore taken from another emulator (x3270,
    // web3270) or is RetroTerm's own, and each comment says which.
    //
    // X'F8'-X'FF' have no slot in any scheme: RetroIO's Color query reply reports only X'F1'-X'F7',
    // and ExtendedColour in Ibm3270Emulator draws any other value in the field's base colour
    // (the "fallback"). That is the same for every scheme, the two web3270 ones included.
    //
    // IBM 3279 bright: the colours RetroTerm has drawn since 22 November 2026, x3270's RGB-mode table
    // (Common\c3270\cscreen.c, rgbmap; the blue is wc3270's remap_blue), on black. Must render
    // exactly as before colour schemes existed (commit c01678e): the cells drew these colours on
    // the White preset's ground, #000000 with #F8F8F8 for the cursor.
    private static readonly string[] Ibm3279Host =
    {
        "#1E90FF", // X'F1' blue (dodgerBlue)
        "#FF0000", // X'F2' red
        "#FF00FF", // X'F3' pink
        "#32CD32", // X'F4' green (limeGreen)
        "#00FFFF", // X'F5' turquoise
        "#FFFF00", // X'F6' yellow
        "#FFFFFF", // X'F7' neutral (white on a dark screen)
    };

    // Green, red, blue, neutral white: wc3270\screen.c field_colors, and x3270's "4 2 1 15"
    // with 15 drawn as neutral white, as RetroTerm has drawn it.
    private static readonly string[] Ibm3279Base = { "#32CD32", "#FF0000", "#1E90FF", "#FFFFFF" };

    /// <summary>
    /// Gets the default scheme: the IBM 3279 colours on black.
    /// </summary>
    public static Ibm3270ColourScheme Ibm3279 { get; } = new Ibm3270ColourScheme(
        Ibm3279Name, "#000000", "#F8F8F8", Ibm3279Host, Ibm3279Base);

    /// <summary>
    /// Gets the softer 3279 look: web3270's "3279" theme.
    /// </summary>
    /// <remarks>
    /// moshix web3270, terminal.js, THEMES entry "3279": background #000000, green #00c000,
    /// blue #7890f0, red #f07070, pink #ff00ff, turquoise #00e0e0, yellow #e0e000, white #ffffff,
    /// default text #00c000. The colour values are web3270's; the mapping is ours: the seven host
    /// colours one to one, the cursor in the default text colour, and the four base colours in
    /// x3270's order (green, red, blue, neutral) for unprotected, unprotected intensified,
    /// protected and protected intensified, exactly as IBM 3279 bright does.
    /// </remarks>
    public static Ibm3270ColourScheme Ibm3279Soft { get; } = new Ibm3270ColourScheme(
        Ibm3279SoftName, "#000000", "#00C000",
        new[] { "#7890F0", "#F07070", "#FF00FF", "#00C000", "#00E0E0", "#E0E000", "#FFFFFF" },
        new[] { "#00C000", "#F07070", "#7890F0", "#FFFFFF" });

    /// <summary>
    /// Gets the white-background scheme.
    /// </summary>
    /// <remarks>
    /// x3270's "reverse" scheme (x3270\fb-x3270, x3270.colorScheme.reverse): background white,
    /// host colours #0000ff, firebrick, HotPink2, #00cc00, DarkTurquoise, yellow3, black, base
    /// colours "4 2 1 7" (green, red, blue, neutral). The X11 names are written out as the hex
    /// rgb.txt gives them. The cursor is black, the colour of neutral on this screen.
    /// </remarks>
    public static Ibm3270ColourScheme Reverse { get; } = new Ibm3270ColourScheme(
        ReverseName, "#FFFFFF", "#000000",
        new[] { "#0000FF", "#B22222", "#EE6AA7", "#00CC00", "#00CED1", "#CDCD00", "#000000" },
        new[] { "#00CC00", "#B22222", "#0000FF", "#000000" });

    /// <summary>
    /// Gets the 3278 monochrome look: everything in a dim green, red and neutral in a bright one.
    /// </summary>
    /// <remarks>
    /// x3270's "GreenScreen" scheme (x3270\fb-x3270, x3270.colorScheme.GreenScreen): every host
    /// colour #21a021 except red (2), neutral white (7) and white (15), which are lime (#00ff00);
    /// background grey10 (#1A1A1A); base colours "4 2 1 15", so unprotected normal and protected
    /// normal are dim and the two intensified kinds bright.
    /// </remarks>
    public static Ibm3270ColourScheme GreenScreen { get; } = new Ibm3270ColourScheme(
        GreenScreenName, "#1A1A1A", "#00FF00",
        new[] { "#21A021", "#00FF00", "#21A021", "#21A021", "#21A021", "#21A021", "#00FF00" },
        new[] { "#21A021", "#00FF00", "#21A021", "#00FF00" });

    /// <summary>
    /// Gets the monochrome look in several greens: web3270's "Green Screen" theme.
    /// </summary>
    /// <remarks>
    /// moshix web3270, terminal.js, THEMES entry "Green Screen": background #001100, green
    /// #00bb00, blue #009900, red #007700, pink #00bb00, turquoise #005500, yellow #007700, white
    /// #00ff00, default text #00bb00. The values are web3270's; the mapping is the same as IBM 3279
    /// soft: host colours one to one, the cursor in the default text colour, base colours
    /// green, red, blue, neutral - except unprotected intensified, which is the bright #00FF00 and
    /// not the red slot's #007700. A 3279 shows intensify as a colour and RetroTerm no longer draws
    /// it brighter on top (GA33-3056-0 p. 3-5, BUGS.md B31), so on a one-colour screen intensified
    /// has to be the brightest shade or an intensified input field would come out DIMMER than a
    /// normal one.
    /// </remarks>
    public static Ibm3270ColourScheme GreenScreenShaded { get; } = new Ibm3270ColourScheme(
        GreenScreenShadedName, "#001100", "#00BB00",
        new[] { "#009900", "#007700", "#00BB00", "#00BB00", "#005500", "#007700", "#00FF00" },
        new[] { "#00BB00", "#00FF00", "#009900", "#00FF00" });

    /// <summary>
    /// Gets the same idea as <see cref="GreenScreen"/> in two ambers.
    /// </summary>
    /// <remarks>
    /// RetroTerm's own scheme, not IBM's and not x3270's: neither has an amber 3270 screen. It
    /// follows the GreenScreen pattern exactly (red and neutral bright, the rest dim) with the
    /// bright amber and the near-black background of RetroTerm's Amber preset
    /// (TerminalColourPresets.BuiltIn) and a dim amber at seven tenths of the bright one, channel by channel (#FFBF00 times 0.7).
    /// </remarks>
    public static Ibm3270ColourScheme Amber { get; } = new Ibm3270ColourScheme(
        AmberName, "#0A0800", "#FFBF00",
        new[] { "#B38600", "#FFBF00", "#B38600", "#B38600", "#B38600", "#B38600", "#FFBF00" },
        new[] { "#B38600", "#FFBF00", "#B38600", "#FFBF00" });

    // ---- RetroTerm's own schemes (30 November 2026) ----
    //
    // Ronny asked for new schemes "with web3270's other themes (Chalk, Earthsong, FunForrest,
    // Kolorit, Ubuntu) only as inspiration; names entirely our own". The four below take only an
    // idea from those (a dark slate, an earth brown, a forest green, an aubergine ground); every
    // value is chosen here and none is copied from web3270's tables. Each has a text-terminal
    // preset of the same name in TerminalColourPresets.BuiltIn, with the same background and
    // default text colour.
    //
    // Rule for each: every host colour, every base colour and the default text colour has a
    // contrast ratio of at least 3 to 1 against the background (WCAG 2 relative luminance, the
    // same sum as TerminalColourMath.ContrastRatio). Ibm3270ColourSchemeTests checks it. The
    // ratios, measured when the values were chosen, are in each scheme's remarks. The base colours
    // follow x3270's order as the other schemes do: green, red, blue, neutral.

    /// <summary>
    /// The name of <see cref="Slate"/>.
    /// </summary>
    public const string SlateName = "Slate";

    /// <summary>
    /// The name of <see cref="Clay"/>.
    /// </summary>
    public const string ClayName = "Clay";

    /// <summary>
    /// The name of <see cref="Pine"/>.
    /// </summary>
    public const string PineName = "Pine";

    /// <summary>
    /// The name of <see cref="Plum"/>.
    /// </summary>
    public const string PlumName = "Plum";

    /// <summary>
    /// Gets RetroTerm's own Slate scheme: soft chalk colours on a dark blue-grey.
    /// </summary>
    /// <remarks>
    /// Contrast against #1E2328: blue 6.23, red 5.80, pink 6.63, green 8.92, turquoise 8.83,
    /// yellow 10.52, neutral 12.69, default text 11.49.
    /// </remarks>
    public static Ibm3270ColourScheme Slate { get; } = new Ibm3270ColourScheme(
        SlateName, "#1E2328", "#D8DCE0",
        new[] { "#6CA6E8", "#F07A6A", "#E08AD8", "#8CD47E", "#5FD3D0", "#E8D36A", "#E6E6E6" },
        new[] { "#8CD47E", "#F07A6A", "#6CA6E8", "#E6E6E6" });

    /// <summary>
    /// Gets RetroTerm's own Clay scheme: warm earth colours on a dark brown.
    /// </summary>
    /// <remarks>
    /// Contrast against #2B1E16: blue 6.74, red 5.28, pink 7.42, green 8.15, turquoise 7.71,
    /// yellow 9.81, neutral 13.13, default text 11.55.
    /// </remarks>
    public static Ibm3270ColourScheme Clay { get; } = new Ibm3270ColourScheme(
        ClayName, "#2B1E16", "#E8D8C0",
        new[] { "#8AA8E0", "#E8704F", "#E59AB8", "#A8C26A", "#6FC2B0", "#F0C45A", "#F2E6D6" },
        new[] { "#A8C26A", "#E8704F", "#8AA8E0", "#F2E6D6" });

    /// <summary>
    /// Gets RetroTerm's own Pine scheme: clear colours on a deep forest green.
    /// </summary>
    /// <remarks>
    /// Contrast against #0E1F16: blue 7.64, red 6.55, pink 8.13, green 10.20, turquoise 10.05,
    /// yellow 12.48, neutral 14.73, default text 11.38.
    /// </remarks>
    public static Ibm3270ColourScheme Pine { get; } = new Ibm3270ColourScheme(
        PineName, "#0E1F16", "#A8E0B0",
        new[] { "#7FB0F0", "#F08070", "#E89AD0", "#7FDC8A", "#66D9C8", "#E6E07A", "#E8F0E8" },
        new[] { "#7FDC8A", "#F08070", "#7FB0F0", "#E8F0E8" });

    /// <summary>
    /// Gets RetroTerm's own Plum scheme: bright colours on a dark aubergine.
    /// </summary>
    /// <remarks>
    /// Contrast against #2A0E24: blue 7.64, red 6.97, pink 8.89, green 11.11, turquoise 11.31,
    /// yellow 13.39, neutral 15.47, default text 13.01.
    /// </remarks>
    public static Ibm3270ColourScheme Plum { get; } = new Ibm3270ColourScheme(
        PlumName, "#2A0E24", "#EAD8E4",
        new[] { "#8CA8F8", "#FF7A70", "#F49AE0", "#8EE08A", "#70E0E0", "#F8E070", "#F4EEF2" },
        new[] { "#8EE08A", "#FF7A70", "#8CA8F8", "#F4EEF2" });

    /// <summary>
    /// Gets the scheme where the connection picks the background and every host colour stays
    /// exactly the IBM 3279 one (Ronny's request, 30 November 2026). Black when none is picked.
    /// </summary>
    public static Ibm3270ColourScheme BackgroundOnly { get; } = new Ibm3270ColourScheme(
        BackgroundOnlyName, "#000000", "#F8F8F8", Ibm3279Host, Ibm3279Base, usesConnectionBackground: true);

    /// <summary>
    /// Gets every scheme, the default first, in the order the menus show them.
    /// </summary>
    public static IReadOnlyList<Ibm3270ColourScheme> BuiltIn { get; } = new[]
    {
        Ibm3279, Ibm3279Soft, Reverse, GreenScreen, GreenScreenShaded, Amber, Slate, Clay, Pine, Plum, BackgroundOnly,
    };

    /// <summary>
    /// Gets the scheme names, the default first.
    /// </summary>
    public static string[] Names { get; } = BuildNames();

    /// <summary>
    /// The scheme of this name, ignoring case, or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <returns>
    /// The scheme, or null when there is none of that name.
    /// </returns>
    public static Ibm3270ColourScheme? Find(string? name) => Find(name, null);

    /// <summary>
    /// The scheme of this name, ignoring case: a built-in one, else the user's own 3270 scheme
    /// of that name (ColourSchemeStore), or null.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="store">
    /// The user's own schemes; null for ColourSchemeStore.Default.
    /// </param>
    /// <returns>
    /// The scheme, or null.
    /// </returns>
    public static Ibm3270ColourScheme? Find(string? name, ColourSchemeStore? store)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name!.Trim();
        if (string.Equals(trimmed, OldIbm3279Name, StringComparison.OrdinalIgnoreCase))
        {
            return Ibm3279;
        }

        if (string.Equals(trimmed, OldGreenScreenName, StringComparison.OrdinalIgnoreCase))
        {
            return GreenScreen;
        }

        var all = BuiltIn;
        for (int i = 0; i < all.Count; i++)
        {
            if (string.Equals(all[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return all[i];
            }
        }

        ColourScheme? user = ColourSchemeCatalogue.Find(ColourSchemeFamily.Ibm3270, trimmed, store);
        return user?.ToIbm3270();
    }

    /// <summary>
    /// THE rule for which scheme a 3270 connection gets.
    /// </summary>
    /// <param name="schemeName">
    /// The scheme the connection chose, or null.
    /// </param>
    /// <param name="connectionBackground">
    /// The background the connection saved, or null.
    /// </param>
    /// <returns>
    /// The scheme the connection chose when there is one of that name. With none chosen: a
    /// connection that saved a background of its own (one saved before schemes existed, when a
    /// 3270 took only the background from its colours) gets "Background only", so it keeps the
    /// look it had; every other connection gets IBM 3279.
    /// </returns>
    public static Ibm3270ColourScheme Choose(string? schemeName, string? connectionBackground) => Choose(schemeName, connectionBackground, null);

    /// <summary>
    /// The same rule, with the user's own schemes from a given store (tests pass their own).
    /// </summary>
    /// <param name="schemeName">
    /// The scheme the connection chose, or null.
    /// </param>
    /// <param name="connectionBackground">
    /// The background the connection saved, or null.
    /// </param>
    /// <param name="store">
    /// The user's own schemes; null for ColourSchemeStore.Default.
    /// </param>
    /// <returns>
    /// The scheme. A name that no longer exists (a user scheme that was deleted) falls back as
    /// if none was chosen.
    /// </returns>
    public static Ibm3270ColourScheme Choose(string? schemeName, string? connectionBackground, ColourSchemeStore? store)
    {
        Ibm3270ColourScheme? chosen = Find(schemeName, store);
        if (chosen != null)
        {
            return chosen;
        }

        return TerminalColourMath.TryParseHex(connectionBackground, out _) ? BackgroundOnly : Ibm3279;
    }

    /// <summary>
    /// The screen's background and foreground under a scheme.
    /// </summary>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="connectionBackground">
    /// The background the connection saved, or null. Used only by "Background only".
    /// </param>
    /// <returns>
    /// The two colours, as "#RRGGBB".
    /// </returns>
    public static (string Foreground, string Background) ScreenColours(Ibm3270ColourScheme scheme, string? connectionBackground)
    {
        if (scheme == null) throw new ArgumentNullException(nameof(scheme));
        if (scheme.UsesConnectionBackground && TerminalColourMath.TryParseHex(connectionBackground, out _))
        {
            return (scheme.Foreground, TerminalColourMath.Normalise(connectionBackground!));
        }

        return (scheme.Foreground, scheme.Background);
    }

    /// <summary>
    /// Checks a scheme name a person or a script typed.
    /// </summary>
    /// <param name="name">
    /// The name typed.
    /// </param>
    /// <param name="scheme">
    /// Receives the scheme, or null.
    /// </param>
    /// <returns>
    /// Null when the name is a scheme; otherwise why not, naming the schemes there are.
    /// </returns>
    public static string? Check(string? name, out Ibm3270ColourScheme? scheme)
    {
        scheme = Find(name);
        if (scheme != null)
        {
            return null;
        }

        return "there is no 3270 colour scheme called '" + (name ?? string.Empty) + "'; the schemes are "
            + string.Join(", ", ColourSchemeCatalogue.Names(ColourSchemeFamily.Ibm3270));
    }

    private static string[] BuildNames()
    {
        var all = BuiltIn;
        var names = new string[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            names[i] = all[i].Name;
        }

        return names;
    }
}

/// <summary>
/// A terminal whose screen is drawn in a colour scheme the connection chooses (a 3270).
/// </summary>
/// <remarks>
/// The choice is stored at once on any thread (<see cref="ChooseColourScheme"/>); the cells are
/// drawn again in the new colours only by <see cref="RepaintInColourScheme"/>, which writes the
/// buffer and so must run on the session thread (SessionPump.cs, the thread rule).
/// <see cref="Ibm3270ColourSchemeApplier.ApplyAsync"/> does both in the right places.
/// </remarks>
public interface IColourSchemeTerminal
{
    /// <summary>
    /// Gets the scheme chosen now.
    /// </summary>
    Ibm3270ColourScheme ColourScheme { get; }

    /// <summary>
    /// Gets the background the connection chose for "Background only", or null.
    /// </summary>
    string? ColourSchemeBackground { get; }

    /// <summary>
    /// Raised after <see cref="ChooseColourScheme"/> changed the choice, on the thread that made
    /// it, so the desktop can give the tab the scheme's background and cursor colour.
    /// </summary>
    event Action? ColourSchemeChanged;

    /// <summary>
    /// Stores a new choice. Does not touch the buffer.
    /// </summary>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="background">
    /// The background for "Background only", or null.
    /// </param>
    void ChooseColourScheme(Ibm3270ColourScheme scheme, string? background);

    /// <summary>
    /// Draws every cell again in the chosen scheme. Session thread only.
    /// </summary>
    void RepaintInColourScheme();
}

/// <summary>
/// Puts a colour scheme on an open session: THE one way, used by the connection settings, the
/// COLOURSCHEME command and the tab menu.
/// </summary>
public static class Ibm3270ColourSchemeApplier
{
    /// <summary>
    /// Chooses a scheme on the session's terminal and redraws its screen on the session thread.
    /// Does nothing for a terminal that has no colour schemes.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <param name="scheme">
    /// The scheme.
    /// </param>
    /// <param name="background">
    /// The background for "Background only", or null.
    /// </param>
    /// <returns>
    /// A task that completes when the screen has been drawn again.
    /// </returns>
    public static Task ApplyAsync(Session.TerminalSession session, Ibm3270ColourScheme scheme, string? background)
    {
        if (session == null) throw new ArgumentNullException(nameof(session));
        if (session.Emulator is not IColourSchemeTerminal terminal)
        {
            return Task.CompletedTask;
        }

        terminal.ChooseColourScheme(scheme, background);
        return session.RunOnSessionThreadAsync(terminal.RepaintInColourScheme);
    }
}
