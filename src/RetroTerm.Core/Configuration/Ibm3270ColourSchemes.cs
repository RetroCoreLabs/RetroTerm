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
    public const string Ibm3279Name = "IBM 3279";

    /// <summary>
    /// The name of the scheme with a white background.
    /// </summary>
    public const string ReverseName = "Reverse";

    /// <summary>
    /// The name of the 3278 monochrome look in two greens.
    /// </summary>
    public const string GreenScreenName = "Green screen";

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

    // IBM 3279: the colours RetroTerm has drawn since 22 November 2026, x3270's RGB-mode table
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
        Ibm3279, Reverse, GreenScreen, Amber, BackgroundOnly,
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
    public static Ibm3270ColourScheme? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name.Trim();
        var all = BuiltIn;
        for (int i = 0; i < all.Count; i++)
        {
            if (string.Equals(all[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return all[i];
            }
        }

        return null;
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
    public static Ibm3270ColourScheme Choose(string? schemeName, string? connectionBackground)
    {
        Ibm3270ColourScheme? chosen = Find(schemeName);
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

        return "there is no 3270 colour scheme called '" + (name ?? string.Empty) + "'; the schemes are " + string.Join(", ", Names);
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
