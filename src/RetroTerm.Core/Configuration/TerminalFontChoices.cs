//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// The one rule for the font a connection draws its screen in (Ronny, 29 November 2026): which
/// fonts a terminal type offers, which one it gets when nothing was chosen, and refusing a name
/// it does not offer, by name. The Manage Connections window, Quick Connect, CONNECT, CONNSAVE
/// and terminal_open all ask here, so a font accepted on one surface is accepted on all of them.
/// </summary>
/// <remarks>
/// <para>
/// A new font is one more name here (in <see cref="AllNames"/> and in the list of the types that
/// offer it) and one more arm in the desktop's CreateFontRenderer, which builds the drawing for it.
/// </para>
/// <para>
/// The first name each type offers is its default. That is TrueType for every type except the
/// TDV 2200 and TDV 2215, which keep their own ROM fonts: those are what every TDV tab drew before
/// the setting existed, and changing them would change every TDV connection's look unasked.
/// </para>
/// </remarks>
public static class TerminalFontChoices
{
    /// <summary>
    /// The system font (Consolas and its stand-ins), drawn by RetroTerm's TrueType renderer. On a
    /// 3270 its line 25 is still IBM's own dots.
    /// </summary>
    public const string TrueType = "TrueType";

    /// <summary>
    /// The IBM 3191's character ROM, dot for dot (RetroTerm.Core.Fonts.Ibm3191Glyphs), in the
    /// 3191's 9 x 16 cell. 3270 displays only.
    /// </summary>
    public const string Ibm3191 = "IBM 3191";

    /// <summary>
    /// The TDV 2200's own bitmap font (RetroTerm.Core.Fonts.FontTDV2200).
    /// </summary>
    public const string Tdv2200Rom = "TDV 2200 ROM";

    /// <summary>
    /// The TDV 2215's own bitmap font (RetroTerm.Core.Fonts.FontTDV2215).
    /// </summary>
    public const string Tdv2215Rom = "TDV 2215 ROM";

    /// <summary>
    /// The argument CONNECT, CONNSAVE and terminal_open take the font by.
    /// </summary>
    public const string FontArgument = "font";

    /// <summary>
    /// Every font name this build knows, for the command declaration's allowed words.
    /// </summary>
    public static readonly string[] AllNames = { TrueType, Ibm3191, Tdv2200Rom, Tdv2215Rom };

    private static readonly string[] Ibm3270Fonts = { TrueType, Ibm3191 };
    private static readonly string[] Tdv2200Fonts = { Tdv2200Rom, TrueType };
    private static readonly string[] Tdv2215Fonts = { Tdv2215Rom, TrueType };
    private static readonly string[] TrueTypeOnly = { TrueType };

    /// <summary>
    /// The fonts a terminal type offers, its default first.
    /// </summary>
    /// <param name="terminalType">
    /// The terminal as a connection stores it (EmulatorType: "TDV2200", "IBM-3278-2") or as an
    /// emulator's profile names it ("IBM-3278-2-E", "IBM-DYNAMIC"); case does not matter.
    /// </param>
    /// <returns>
    /// The names; never empty. The array is shared and must not be changed.
    /// </returns>
    public static string[] Offered(string? terminalType)
    {
        if (string.IsNullOrWhiteSpace(terminalType))
        {
            return TrueTypeOnly;
        }

        string type = terminalType!.Trim();
        if (string.Equals(type, "TDV2200", StringComparison.OrdinalIgnoreCase))
        {
            return Tdv2200Fonts;
        }

        if (string.Equals(type, "TDV2215", StringComparison.OrdinalIgnoreCase))
        {
            return Tdv2215Fonts;
        }

        if (Is3270Display(type))
        {
            return Ibm3270Fonts;
        }

        return TrueTypeOnly;
    }

    /// <summary>
    /// Every font a person can pick for a terminal type, in the order a list shows them: the
    /// terminal's own fonts (its default first), then the font files loaded into RetroTerm, then
    /// the installed monospaced fonts.
    /// </summary>
    /// <remarks>
    /// The one list every surface shows: the connection window, Quick Connect and the View, Font
    /// menu of a tab (Ronny, 30 November 2026). Before this, Quick Connect and the menu built their
    /// list from <see cref="Offered"/> alone and showed only the built-in fonts, while the
    /// connection window and the FONT command also took installed fonts and loaded files.
    /// Without a <see cref="Catalogue"/> (no desktop) it is <see cref="Offered"/>.
    /// </remarks>
    /// <param name="terminalType">
    /// The terminal type, as for <see cref="Offered"/>.
    /// </param>
    /// <returns>
    /// A new array; never empty, the default first.
    /// </returns>
    public static string[] Listed(string? terminalType)
    {
        string[] offered = Offered(terminalType);
        IInstalledFontCatalogue? catalogue = Catalogue;
        if (catalogue == null)
        {
            return (string[])offered.Clone();
        }

        IReadOnlyList<string> files = catalogue.LoadedFiles;
        IReadOnlyList<string> families = catalogue.MonospacedFamilies;
        var list = new string[offered.Length + files.Count + families.Count];
        int at = 0;
        for (int i = 0; i < offered.Length; i++) list[at++] = offered[i];
        for (int i = 0; i < files.Count; i++) list[at++] = files[i];
        for (int i = 0; i < families.Count; i++) list[at++] = families[i];
        return list;
    }

    /// <summary>
    /// The font a terminal type gets when the connection has not chosen one.
    /// </summary>
    /// <param name="terminalType">
    /// The terminal type, as for <see cref="Offered"/>.
    /// </param>
    /// <returns>
    /// The default name.
    /// </returns>
    public static string DefaultFor(string? terminalType) => Offered(terminalType)[0];

    /// <summary>
    /// The font a tab draws in: the stored choice when the terminal offers it, else the default.
    /// </summary>
    /// <remarks>
    /// A stored name the terminal does not offer can only come from a connection whose terminal
    /// was changed afterwards (the window clears the font when that happens, CONNSAVE refuses the
    /// pair), or a file edited by hand; such a tab draws in its terminal's default.
    /// </remarks>
    /// <param name="terminalType">
    /// The terminal type, as for <see cref="Offered"/>.
    /// </param>
    /// <param name="stored">
    /// The connection's font, or null.
    /// </param>
    /// <returns>
    /// One of <see cref="Offered"/>.
    /// </returns>
    public static string Resolve(string? terminalType, string? stored)
    {
        string[] offered = Offered(terminalType);
        int at = IndexOf(offered, stored);
        if (at >= 0)
        {
            return offered[at];
        }

        // Any installed monospaced font, or a font file loaded into RetroTerm's fonts folder
        // (Ronny, 30 November 2026). One that is gone since (uninstalled, file deleted) draws
        // in the terminal's default; MissingNote says so.
        if (IsOtherFont(stored) && Catalogue != null && Catalogue.CheckFont(stored!.Trim(), out string? canonical) == null)
        {
            return canonical!;
        }

        return offered[0];
    }

    /// <summary>
    /// Gets or sets the installed fonts and the loaded font files, which only the desktop can
    /// list (it measures them). Set once at start-up by the desktop; null where there is no
    /// desktop, and then only the built-in fonts are offered.
    /// </summary>
    public static IInstalledFontCatalogue? Catalogue { get; set; }

    /// <summary>
    /// The prefix of a font loaded from a file, as a connection stores it: "file:" and the file's
    /// name in RetroTerm's fonts folder (%APPDATA%\RetroTerm\fonts).
    /// </summary>
    public const string FilePrefix = "file:";

    /// <summary>
    /// The size an outline font is drawn at when the connection chose none, in device-independent
    /// pixels. What every tab drew at before the setting existed.
    /// </summary>
    public const double DefaultSize = 14;

    /// <summary>The smallest size a connection may choose.</summary>
    public const double SmallestSize = 6;

    /// <summary>The largest size a connection may choose.</summary>
    public const double LargestSize = 72;

    /// <summary>
    /// The argument CONNECT, CONNSAVE, terminal_open and FONT take the size by.
    /// </summary>
    public const string SizeArgument = "font_size";

    /// <summary>
    /// Why the dot fonts have no size, in the words the window and the commands use.
    /// </summary>
    public const string DotFontsHaveNoSize =
        "is drawn dot for dot from the terminal's own character ROM and scaled by whole pixels to fit the window, so it has no size of its own";

    /// <summary>
    /// Whether a font is one of the dot fonts (IBM 3191, TDV 2200 ROM, TDV 2215 ROM), which have
    /// no size.
    /// </summary>
    /// <param name="font">
    /// The font name, as <see cref="Resolve"/> gives it.
    /// </param>
    /// <returns>
    /// True for a dot font.
    /// </returns>
    public static bool IsDotFont(string? font)
        => string.Equals(font, Ibm3191, StringComparison.OrdinalIgnoreCase)
            || string.Equals(font, Tdv2200Rom, StringComparison.OrdinalIgnoreCase)
            || string.Equals(font, Tdv2215Rom, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What to say when a connection's font is gone (uninstalled, or its file deleted) and the
    /// tab draws in the default instead, or null when the font is there.
    /// </summary>
    /// <param name="terminalType">
    /// The terminal type, as for <see cref="Offered"/>.
    /// </param>
    /// <param name="stored">
    /// The connection's font, or null.
    /// </param>
    /// <returns>
    /// The note, or null.
    /// </returns>
    public static string? MissingNote(string? terminalType, string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored) || IndexOf(Offered(terminalType), stored) >= 0)
        {
            return null;
        }

        string resolved = Resolve(terminalType, stored);
        if (!string.Equals(resolved, DefaultFor(terminalType), StringComparison.Ordinal)
            || string.Equals(stored!.Trim(), resolved, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string why = Catalogue == null ? "no font list here" : Catalogue.CheckFont(stored.Trim(), out _) ?? "not offered";
        return "the font \"" + stored.Trim() + "\" cannot be used (" + why + "), so the screen is drawn in "
            + resolved + ", the terminal's default";
    }

    /// <summary>
    /// Checks a font size typed for a font.
    /// </summary>
    /// <param name="font">
    /// The font it is for, as <see cref="Resolve"/> gives it.
    /// </param>
    /// <param name="text">
    /// The size as typed; empty or null means the default.
    /// </param>
    /// <param name="size">
    /// The size, or null for the default.
    /// </param>
    /// <returns>
    /// Null when accepted, else what is wrong.
    /// </returns>
    public static string? CheckSize(string? font, string? text, out double? size)
    {
        size = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!double.TryParse(text!.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
            || value < SmallestSize || value > LargestSize)
        {
            return "'" + SizeArgument + "' must be a number from " + SmallestSize.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " to " + LargestSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", got " + text;
        }

        if (IsDotFont(font))
        {
            return "'" + SizeArgument + "': the " + font + " font " + DotFontsHaveNoSize;
        }

        size = value;
        return null;
    }

    /// <summary>
    /// The declaration of the font size argument, shared by CONNECT, CONNSAVE, terminal_open and
    /// FONT.
    /// </summary>
    /// <returns>
    /// A new parameter description.
    /// </returns>
    public static CommandParameter SizeParameter()
    {
        return new CommandParameter(SizeArgument, CommandParameterType.String, required: false, defaultValue: null,
            "The font size in pixels, " + SmallestSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + " to "
            + LargestSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + " (default "
            + DefaultSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + "); empty for the default. Not for IBM 3191 "
            + "or the TDV ROM fonts, which are drawn dot for dot and scaled by whole pixels");
    }

    // A name that is not one of the built-in fonts: an installed family or a loaded file.
    private static bool IsOtherFont(string? name)
        => !string.IsNullOrWhiteSpace(name) && IndexOf(AllNames, name) < 0;

    /// <summary>
    /// Checks a font name typed for a terminal.
    /// </summary>
    /// <param name="terminalType">
    /// The terminal type, as for <see cref="Offered"/>.
    /// </param>
    /// <param name="name">
    /// The name as typed.
    /// </param>
    /// <param name="font">
    /// The name in the program's spelling, or null when refused.
    /// </param>
    /// <returns>
    /// Null when the terminal offers the font, else what is wrong, naming the font, the terminal
    /// and the fonts it does offer.
    /// </returns>
    public static string? Check(string? terminalType, string? name, out string? font)
    {
        font = null;
        string[] offered = Offered(terminalType);
        int at = IndexOf(offered, name);
        if (at >= 0)
        {
            font = offered[at];
            return null;
        }

        // Any installed monospaced font or a loaded font file, on every terminal.
        if (IsOtherFont(name) && Catalogue != null)
        {
            string? problem = Catalogue.CheckFont(name!.Trim(), out string? canonical);
            if (problem == null)
            {
                font = canonical;
                return null;
            }

            return "'" + FontArgument + "' " + name!.Trim() + ": " + problem;
        }

        return "'" + FontArgument + "' " + (name ?? "(none)") + " is not a font of "
            + (string.IsNullOrWhiteSpace(terminalType) ? "this terminal" : terminalType)
            + "; it offers " + string.Join(", ", offered);
    }

    /// <summary>
    /// The font a connection saved BEFORE the setting existed was drawn in: what it must keep
    /// (Ronny: existing saved connections keep their current look). A 3270 display drew in the
    /// IBM 3191 font from 29 November 2026 (commit 0889669); every other type drew in its
    /// default. Used once per record, by the settings migration to version 2.
    /// </summary>
    /// <param name="terminalType">
    /// The stored terminal type.
    /// </param>
    /// <returns>
    /// The font name.
    /// </returns>
    public static string LookBeforeTheSetting(string? terminalType)
    {
        return !string.IsNullOrWhiteSpace(terminalType) && Is3270Display(terminalType!.Trim())
            ? Ibm3191
            : DefaultFor(terminalType);
    }

    /// <summary>
    /// The declaration of the font argument, shared by CONNECT, CONNSAVE and terminal_open.
    /// </summary>
    /// <returns>
    /// A new parameter description.
    /// </returns>
    public static CommandParameter FontParameter()
    {
        return new CommandParameter(FontArgument, CommandParameterType.String, required: false, defaultValue: null,
            "The font the screen is drawn in. A 3270 display: TrueType (the default) or IBM 3191 (the 3191's own "
            + "character ROM); TDV2200: TDV 2200 ROM (the default) or TrueType; TDV2215: TDV 2215 ROM (the default) "
            + "or TrueType; every other terminal: TrueType. Any terminal also takes any installed monospaced font by "
            + "its name (Consolas, Cascadia Mono) or a font file loaded in Manage Connections (file:name.ttf). "
            + "Changes an open tab at once");
    }

    // A 3270 display by any name it goes by: a stored model (IBM-3278-2), the name a tab's
    // profile carries (IBM-3278-2-E, IBM-DYNAMIC). Not the 3287 printer and not the 1403 line
    // printer, whose tabs show the printer's state in the system font.
    private static bool Is3270Display(string type)
    {
        if (string.Equals(type, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, ConnectionFactory.LinePrinterTerminal, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(type, "IBM-DYNAMIC", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string[] displays = ConnectionFactory.Ibm3270Displays;
        for (int i = 0; i < displays.Length; i++)
        {
            if (type.StartsWith(displays[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static int IndexOf(string[] names, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return -1;
        }

        string wanted = name!.Trim();
        for (int i = 0; i < names.Length; i++)
        {
            if (string.Equals(names[i], wanted, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>
/// The fonts installed on this computer and the font files loaded into RetroTerm, as the desktop
/// lists them (Ronny, 30 November 2026). Only monospaced fonts are offered: a terminal draws on a
/// grid of equal cells, and a proportional font would come out letter-spaced.
/// </summary>
public interface IInstalledFontCatalogue
{
    /// <summary>
    /// Gets the installed monospaced font families, in name order.
    /// </summary>
    IReadOnlyList<string> MonospacedFamilies { get; }

    /// <summary>
    /// Gets the font files loaded into RetroTerm's fonts folder, each as a connection stores it
    /// ("file:" and the file name).
    /// </summary>
    IReadOnlyList<string> LoadedFiles { get; }

    /// <summary>
    /// Checks a font that is not one of the built-in ones: an installed family by name, or a
    /// loaded file ("file:name.ttf").
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    /// <param name="canonical">
    /// The name in the catalogue's spelling, when usable.
    /// </param>
    /// <returns>
    /// Null when the font is there and monospaced, else why not in plain words.
    /// </returns>
    string? CheckFont(string name, out string? canonical);
}
