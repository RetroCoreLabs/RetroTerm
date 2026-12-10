//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// What a Tektronix ESC final byte means, in one place for every terminal that speaks Tektronix.
/// </summary>
/// <remarks>
/// <para>
/// Two terminals use this: the Tektronix 4014 terminal (Tek4014Emulator) and the Tektronix mode a
/// VT340 or xterm enters with DECTEK (TerminalEmulatorBase). Until 10 December 2026 only the 4014
/// knew these meanings, so in DECTEK mode ESC c (short dash) ran the VT reset instead and threw the
/// terminal out of Tektronix mode in the middle of vttest's grid (BUGS.md B72).
/// </para>
/// <para>
/// The tables are DEC's: the VT330/VT340 Programmer Reference's 4010/4014 chapter, as the 4014
/// terminal already quoted them ("Select Vector Patterns", eight sequences and five patterns; the
/// character sizes, including the four Digital does not recommend).
/// </para>
/// </remarks>
public static class TektronixEscapeTable
{
    /// <summary>
    /// The line pattern an ESC final byte selects.
    /// </summary>
    /// <param name="final">
    /// The final byte of an ESC sequence with no intermediates.
    /// </param>
    /// <param name="pattern">
    /// The pattern, when the byte selects one.
    /// </param>
    /// <returns>
    /// True when the byte is one of ESC ` and ESC a to ESC g.
    /// </returns>
    public static bool TryGetPattern(byte final, out LinePattern pattern)
    {
        switch ((char)final)
        {
            // The manual lists eight sequences and five distinct patterns - e, f and g are solid
            // again, which is not a mistake in the table.
            case '`': pattern = LinePattern.Solid; return true;
            case 'a': pattern = LinePattern.Dotted; return true;
            case 'b': pattern = LinePattern.DotDash; return true;
            case 'c': pattern = LinePattern.ShortDash; return true;
            case 'd': pattern = LinePattern.LongDash; return true;
            case 'e':
            case 'f':
            case 'g': pattern = LinePattern.Solid; return true;
            default: pattern = LinePattern.Solid; return false;
        }
    }

    /// <summary>
    /// The character size an ESC final byte selects, counted from 0 (the power-on size) to 3.
    /// </summary>
    /// <param name="final">
    /// The final byte of an ESC sequence with no intermediates.
    /// </param>
    /// <returns>
    /// 0 to 3, or -1 when the byte is not a size.
    /// </returns>
    public static int CharacterSizeIndex(byte final)
    {
        switch ((char)final)
        {
            // The four Digital recommends.
            case '8': return 0;
            case '9': return 1;
            case ':': return 2;
            case ';': return 3;

            // And the four it does not: "Digital does not recommend using ESC 0, ESC 1, ESC 2,
            // and ESC 3. These sequences are not standard Tektronix sequences, and may not be
            // supported in future terminals." They are honoured anyway, because the manual prints
            // what each of them does.
            case '0': return 3;
            case '1':
            case '2':
            case '3': return 0;
            default: return -1;
        }
    }
}
