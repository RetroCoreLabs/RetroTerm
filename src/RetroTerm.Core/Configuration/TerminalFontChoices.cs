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
        return at >= 0 ? offered[at] : offered[0];
    }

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
            + "or TrueType; every other terminal: TrueType. Changes an open tab at once",
            allowedValues: AllNames);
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
