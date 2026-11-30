//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Rendering;

namespace RetroTerm.Desktop.Rendering;

/// <summary>
/// Extension methods to provide font renderer implementations for terminal emulators.
/// This bridges the Core (interface) and Desktop (implementation) layers.
/// </summary>
public static class TerminalEmulatorFontRendererExtensions
{
    /// <summary>
    /// Creates a font renderer for the given emulator type.
    /// Each terminal type provides its own font rendering strategy.
    /// </summary>
    /// <remarks>
    /// The font is the tab's choice (<see cref="TerminalEmulatorBase.Font"/>, resolved by
    /// RetroTerm.Core.Configuration.TerminalFontChoices; Ronny, 29 November 2026). A new font is one
    /// more name there and one more arm here.
    /// </remarks>
    public static IFontRenderer CreateFontRenderer(this TerminalEmulatorBase emulator)
    {
        if (emulator == null) throw new ArgumentNullException(nameof(emulator));
        bool is3270Display = emulator is RetroTerm.Ibm3270.Ibm3270Emulator;
        return emulator.Font switch
        {
            // The TDV ROM fonts: the bitmap fonts every TDV 2200 and 2215 tab drew in before the
            // setting existed, still their default.
            TerminalFontChoices.Tdv2200Rom => new BitmapFontRenderer(new FontTDV2200()),
            TerminalFontChoices.Tdv2215Rom => new BitmapFontRenderer(new FontTDV2215()),

            // The 3270's "IBM 3191": the 3191's own character set and its 9 x 16 cell, the system
            // font only for what the ROM lacks. Programmed symbols as below.
            TerminalFontChoices.Ibm3191 => new SystemFontRenderer(SystemFontRenderer.DefaultFontFamily, 14, ibm3191: true)
            {
                SoftFont = emulator.SoftFont,
                DotSymbols = emulator.DotSymbols,
            },

            // TrueType, the default for VT100, VT220, TDV1200, a 3270 and the rest. The emulator's
            // downloaded character set is handed over rather than copied, so a set that arrives
            // mid-session is drawn without anything having to notice and pass it again, and a font
            // switch keeps it. The 3270's programmed symbols are handed over the same way (null
            // for the others). On a 3270 line 25 stays IBM's own dots (ibmLine25Dots).
            // A TDV 2200 or 2215 also hands over its ROM, for the pictures no Unicode character
            // draws (TdvCharacterGenerator).
            //
            // Any installed monospaced font, or a loaded font file, goes the same way, by the family
            // RetroTerm.Desktop.Fonts.InstalledFonts gives it, at the connection's size (Ronny,
            // 30 November 2026). The dot fonts above have no size: they are scaled by whole pixels.
            _ => new SystemFontRenderer(
                RetroTerm.Desktop.Fonts.InstalledFonts.Current.AvaloniaFamilyFor(emulator.Font),
                emulator.FontSize ?? TerminalFontChoices.DefaultSize,
                ibm3191: false,
                ibmLine25Dots: is3270Display)
            {
                SoftFont = emulator.SoftFont,
                DotSymbols = emulator.DotSymbols,
                TdvRomFont = TdvRomFontFor(emulator),
            },
        };
    }

    /// <summary>
    /// The character-generator ROM of a TDV 2200 or 2215, or null for any other terminal.
    /// </summary>
    /// <param name="emulator">
    /// The tab's emulator.
    /// </param>
    /// <returns>
    /// A new ROM font for the terminal, or null.
    /// </returns>
    private static FontBase? TdvRomFontFor(TerminalEmulatorBase emulator)
    {
        FontBase? font = emulator switch
        {
            RetroTerm.Core.Terminal.Emulators.TDV.TDV2215Emulator => new FontTDV2215(),
            RetroTerm.Core.Terminal.Emulators.TDV.TDV2200Emulator => new FontTDV2200(),
            _ => null,
        };
        return font;
    }
}
