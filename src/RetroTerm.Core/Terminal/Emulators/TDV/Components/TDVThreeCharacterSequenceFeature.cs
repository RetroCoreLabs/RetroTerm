//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Emulators.TDV.Components;

/// <summary>
/// TDV2215 Three-Character ESC Sequence Feature - Reusable component for any TDV terminal
/// Handles ESC ? ? h/l and ESC # # sequences
/// </summary>
public class TDVThreeCharacterSequenceFeature
{
    private readonly TDVExtendedModeFeature _extendedMode;
    private readonly TDVTransparentModeFeature _transparentMode;

    public TDVThreeCharacterSequenceFeature(
        TDVExtendedModeFeature extendedMode,
        TDVTransparentModeFeature transparentMode)
    {
        _extendedMode = extendedMode ?? throw new ArgumentNullException(nameof(extendedMode));
        _transparentMode = transparentMode ?? throw new ArgumentNullException(nameof(transparentMode));
    }

    /// <summary>
    /// Handle three-character ESC sequence
    /// Returns true if the sequence was handled
    /// </summary>
    public bool HandleThreeCharacterSequence(char final, ReadOnlySpan<byte> intermediates, TDVEmulatorBase emulator)
    {
        if (intermediates.Length < 2) return false;

        var inter1 = (char)intermediates[0];
        var inter2 = (char)intermediates[1];

        // TDV2215 specific three-character sequences
        switch (inter1)
        {
            case '?':
                return HandleThreeCharacterPrivateSequence(final, inter2);

            case '#':
                return HandleThreeCharacterHashSequence(final, inter2);

            default:
                return false;
        }
    }

    /// <summary>
    /// Handle three-character private sequences (ESC ? ? h/l)
    /// </summary>
    private bool HandleThreeCharacterPrivateSequence(char final, char inter2)
    {
        switch (inter2)
        {
            case '1': // Extended mode control
                switch (final)
                {
                    case 'h': // Enable extended mode
                        _extendedMode.Enable();
                        return true;

                    case 'l': // Disable extended mode
                        _extendedMode.Disable();
                        return true;
                }
                break;

            case '2': // Transparent mode control
                switch (final)
                {
                    case 'h': // Enable transparent mode
                        _transparentMode.Enable();
                        return true;

                    case 'l': // Disable transparent mode
                        _transparentMode.Disable();
                        return true;
                }
                break;
        }

        return false;
    }

    /// <summary>
    /// Three-character hash sequences: ESC, then '#' and one more intermediate, then a final.
    /// None is defined, so every one is reported as not handled.
    /// </summary>
    /// <remarks>
    /// Checked 30 November 2026 against every TDV manual held in docs/spec: the ND Display
    /// Terminal 1200 manual (ND-12054-1, section 2, the ESC table: only ESC # 3, 4, 5 and 6), the
    /// TDV 2215 manual (TDV2215.md: only ESC # 5 and 6) and the TDV 2200 guides. All of them define
    /// ESC # with ONE byte after it, and that form is owned by TerminalEmulatorBase.HandleLineSize.
    /// No manual defines a sequence with '#' followed by a second intermediate. So this returns
    /// false on purpose: the caller then treats the sequence as one this terminal does not know,
    /// instead of this method claiming it and doing something no manual describes.
    /// </remarks>
    /// <param name="final">The final byte of the sequence.</param>
    /// <param name="inter2">The second intermediate byte, after '#'.</param>
    /// <returns>Always false.</returns>
    private static bool HandleThreeCharacterHashSequence(char final, char inter2)
    {
        return false;
    }
}

