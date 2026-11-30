//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Profiles;

namespace RetroTerm.Core.Terminal.Emulators;

/// <summary>
/// VT100 terminal emulator implementation.
/// Most VT100 functionality is provided by the base class.
/// This class can override specific behaviors if needed.
/// </summary>
public class VT100Emulator : TerminalEmulatorBase, RetroTerm.Core.Terminal.Input.ISpecialKeysTerminal
{
    /// <inheritdoc/>
    public System.Collections.Generic.IReadOnlyList<RetroTerm.Core.Terminal.Input.SpecialKey> SpecialKeys => RetroTerm.Core.Terminal.Input.VtNamedKeys.SpecialKeys;

    public VT100Emulator(int width = 80, int height = 24, int maxScrollback = 10000)
        : base(width, height, maxScrollback)
    {
    }

    /// <inheritdoc/>
    public override TerminalProfile Profile => TerminalProfile.VT100;

    /// <summary>
    /// Gets the terminal type identification
    /// </summary>
    public override string ToString() => "VT100";
}

