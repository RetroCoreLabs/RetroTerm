//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Configuration;

namespace RetroTerm.Desktop.Themes;

/// <summary>
/// Where a terminal's colours came from.
/// </summary>
public enum TerminalColourSource
{
    /// <summary>The user picked them from this tab's own context menu.</summary>
    Tab,

    /// <summary>The connection saved its own colours.</summary>
    Connection,

    /// <summary>
    /// The terminal type's own default (TerminalColourPresets.DefaultFor): black for a 3270.
    /// </summary>
    TerminalType,

    /// <summary>The default set in Preferences.</summary>
    PreferencesDefault,

    /// <summary>The pair that goes with the current window theme.</summary>
    WindowTheme,
}

/// <summary>
/// The colours a terminal draws with, and which rule chose them.
/// </summary>
/// <param name="Foreground">Foreground hex.</param>
/// <param name="Background">Background hex.</param>
/// <param name="SinglePhosphor">Whether the sixteen ANSI colours collapse onto the one hue.</param>
/// <param name="Source">The rule that decided.</param>
/// <param name="AnsiColours">
/// The sixteen ANSI colours of a user's colour scheme when they differ from the canonical palette,
/// or null to draw the canonical palette (every built-in scheme and every plain pair).
/// </param>
public sealed record ResolvedTerminalColours(
    string Foreground, string Background, bool SinglePhosphor, TerminalColourSource Source,
    IReadOnlyList<string>? AnsiColours = null);

/// <summary>
/// Decides which colours a terminal gets. In order, the first that applies wins:
/// <list type="number">
/// <item>this tab's own choice from the tab menu (applied by the caller, after this),</item>
/// <item>the colours saved on the connection,</item>
/// <item>the terminal type's own default, when it has one (a 3270 is black),</item>
/// <item>the default set in Preferences,</item>
/// <item>the pair that goes with the current window theme.</item>
/// </list>
/// A choice the user made outranks one that is merely implied, which is why the Preferences default
/// beats the theme's pair even though the theme changes more often.
/// </summary>
public static class TerminalColourResolver
{
    /// <summary>
    /// Works out the colours for one terminal.
    /// </summary>
    /// <param name="connectionForeground">
    /// The connection's saved foreground, or null/empty when it saved none.
    /// </param>
    /// <param name="connectionBackground">
    /// The connection's saved background, or null/empty when it saved none.
    /// </param>
    /// <param name="connectionSinglePhosphor">
    /// The connection's single-phosphor flag. Only used when the connection's colours are used.
    /// </param>
    /// <param name="defaultForeground">
    /// The Preferences default foreground, or null when none is set.
    /// </param>
    /// <param name="defaultBackground">
    /// The Preferences default background, or null when none is set.
    /// </param>
    /// <param name="defaultSinglePhosphor">
    /// The Preferences single-phosphor switch, applied to the default and to the theme's pair.
    /// </param>
    /// <param name="theme">
    /// The current window theme.
    /// </param>
    /// <param name="emulatorType">
    /// The connection's terminal type, or null when there is none (a tab with no connection, the
    /// Preferences preview). A type with colours of its own (TerminalColourPresets.DefaultFor)
    /// outranks the Preferences default and the theme: a 3270 screen is black unless its
    /// connection chose other colours (Ronny, 30 November 2026).
    /// </param>
    /// <param name="colourScheme">
    /// A 3270's colour scheme by name, or null. For a 3270 type the scheme decides both colours
    /// (Ibm3270ColourSchemes.Choose and ScreenColours), ahead of the connection's own pair:
    /// only "Background only" takes the connection's background. For any other type a text
    /// scheme of that name (ColourSchemeCatalogue, built-in or the user's own) decides the two
    /// colours and the sixteen ANSI colours, ahead of the connection's own pair; a name that no
    /// longer exists (the scheme was deleted) is passed over, and the connection's pair, the
    /// Preferences default or the theme decides, as for a connection that chose no scheme.
    /// </param>
    /// <param name="store">
    /// The user's own schemes; null for ColourSchemeStore.Default. Tests pass their own.
    /// </param>
    public static ResolvedTerminalColours Resolve(
        string? connectionForeground, string? connectionBackground, bool connectionSinglePhosphor,
        string? defaultForeground, string? defaultBackground, bool defaultSinglePhosphor,
        ThemeDefinition theme, string? emulatorType = null, string? colourScheme = null,
        ColourSchemeStore? store = null)
    {
        // A 3270 is drawn in its colour scheme (Ronny, 30 November 2026). The connection's
        // foreground is never used: a 3270 draws its text in the scheme's host colours.
        if (TerminalSizeChoices.Is3270Display(emulatorType))
        {
            Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Choose(colourScheme, connectionBackground, store);
            var (schemeForeground, schemeBackground) = Ibm3270ColourSchemes.ScreenColours(scheme, connectionBackground);
            return new ResolvedTerminalColours(
                schemeForeground,
                schemeBackground,
                false,
                scheme.UsesConnectionBackground && TerminalColourMath.TryParseHex(connectionBackground, out _)
                    ? TerminalColourSource.Connection
                    : TerminalColourSource.TerminalType);
        }

        // A text terminal's colour scheme, built-in or the user's own (Ronny, 30 November 2026).
        ColourScheme? textScheme = ColourSchemeCatalogue.Find(ColourSchemeFamily.Text, colourScheme, store);
        if (textScheme != null)
        {
            return new ResolvedTerminalColours(
                textScheme.Foreground,
                textScheme.Background,
                connectionSinglePhosphor,
                TerminalColourSource.Connection,
                textScheme.AnsiColoursIfChanged());
        }

        // Both colours must be present AND valid. Half a pair, or a hand-edited value that is not
        // a colour, is treated as "not set" so the terminal never ends up half one scheme and
        // half another, and a bad value never reaches the colour parser in the renderer.
        if (IsPair(connectionForeground, connectionBackground))
        {
            return new ResolvedTerminalColours(
                TerminalColourMath.Normalise(connectionForeground!),
                TerminalColourMath.Normalise(connectionBackground!),
                connectionSinglePhosphor,
                TerminalColourSource.Connection);
        }

        TerminalColourPreset? typeDefault = TerminalColourPresets.DefaultFor(emulatorType);
        if (typeDefault != null)
        {
            return new ResolvedTerminalColours(
                TerminalColourMath.Normalise(typeDefault.Foreground),
                TerminalColourMath.Normalise(typeDefault.Background),
                false,
                TerminalColourSource.TerminalType);
        }

        if (IsPair(defaultForeground, defaultBackground))
        {
            return new ResolvedTerminalColours(
                TerminalColourMath.Normalise(defaultForeground!),
                TerminalColourMath.Normalise(defaultBackground!),
                defaultSinglePhosphor,
                TerminalColourSource.PreferencesDefault);
        }

        return new ResolvedTerminalColours(
            TerminalColourMath.ToHex(theme.TerminalForeground.R, theme.TerminalForeground.G, theme.TerminalForeground.B),
            TerminalColourMath.ToHex(theme.TerminalBackground.R, theme.TerminalBackground.G, theme.TerminalBackground.B),
            defaultSinglePhosphor,
            TerminalColourSource.WindowTheme);
    }

    private static bool IsPair(string? foreground, string? background)
        => TerminalColourMath.TryParseHex(foreground, out _) && TerminalColourMath.TryParseHex(background, out _);
}
