//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroIO.Protocols.Tn3270;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// The text character of a byte from the alternate character set (code page 310, reached by
    /// a Graphic Escape): one rule for the screen's copy text and for the printers' text and PDF
    /// output.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Code page 310 X'81' is "Double Vertical, Bar Graphic" and X'82' "Double Horizontal, Bar
    /// Graphic" (IBM registry CP00310.txt; docs\spec\IBM3270\EBCDIC.md). Drawn, they are lines on
    /// the cell EDGES: X'81' left and right, X'82' top and bottom (GA27-2837-9 fig. 10-41,
    /// p. 10-42, a figure that names the 3287 Model 1 or 2 as well as the displays). The code
    /// page table gives no Unicode character for either, because none has that shape.
    /// </para>
    /// <para>
    /// Text has no line on a cell edge, so the text form is the nearest box character: ║ U+2551
    /// for X'81' and ═ U+2550 for X'82' (what tnz shows, and what the screen has copied since
    /// 24 November 2026). Ronny chose the same characters for the printers on 30 November 2026
    /// (docs\BUGS.md B24, closed). The screen still DRAWS the edge lines
    /// (TerminalEmulatorBase.EdgeBarCharacterSet); only the text is this.
    /// </para>
    /// </remarks>
    public static class AlternateCharacterText
    {
        /// <summary>
        /// Code page 310 "Double Vertical, Bar Graphic".
        /// </summary>
        public const byte DoubleVerticalBar = 0x81;

        /// <summary>
        /// Code page 310 "Double Horizontal, Bar Graphic".
        /// </summary>
        public const byte DoubleHorizontalBar = 0x82;

        /// <summary>
        /// The text character of an alternate-set byte.
        /// </summary>
        /// <param name="code">
        /// The byte after the Graphic Escape.
        /// </param>
        /// <returns>
        /// ║ for X'81', ═ for X'82', otherwise what code page 310 gives ('\0' for nothing).
        /// </returns>
        public static char ToUnicode(byte code) => code switch
        {
            DoubleVerticalBar => '║',
            DoubleHorizontalBar => '═',
            _ => CodePage.Cp310.ToUnicode(code),
        };
    }
}
