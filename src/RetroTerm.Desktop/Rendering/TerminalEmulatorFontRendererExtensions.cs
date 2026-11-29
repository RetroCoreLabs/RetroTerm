//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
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
    public static IFontRenderer CreateFontRenderer(this TerminalEmulatorBase emulator)
    {
        return emulator switch
        {
            TDV2200Emulator => new BitmapFontRenderer(new FontTDV2200()),
            TDV2215Emulator => new BitmapFontRenderer(new FontTDV2215()),

            // The 3270: the IBM 3191's own character set and its 9 x 16 cell (Ronny, 29 November
            // 2026), the system font only for what the ROM lacks. Programmed symbols as below.
            RetroTerm.Ibm3270.Ibm3270Emulator => new SystemFontRenderer(SystemFontRenderer.DefaultFontFamily, 14, ibm3191: true)
            {
                SoftFont = emulator.SoftFont,
                DotSymbols = emulator.DotSymbols,
            },
            // Default for VT100, VT220, TDV1200 and the rest. The emulator's downloaded character
            // set is handed over rather than copied, so a set that arrives mid-session is drawn
            // without anything having to notice and pass it again.
            // The 3270's programmed symbols are handed over the same way (null for the others).
            _ => new SystemFontRenderer { SoftFont = emulator.SoftFont, DotSymbols = emulator.DotSymbols },
        };
    }
}

