//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// One row of the TDV 2215 keyboard 4024's layout table.
    /// </summary>
    internal readonly struct Tdv4024Key
    {
        /// <summary>
        /// The key position, as the layout file names it (G13, B1).
        /// </summary>
        public readonly string Position;

        /// <summary>
        /// The key's name in the layout file. "---" is a key the file gives no name.
        /// </summary>
        public readonly string Legend;

        /// <summary>
        /// The flag byte: bit 0 Normal used, bits 1-2 Shift/Caps/Lock use, bit 3 Ctrl used,
        /// bit 4 Caps treated as Normal, bit 5 key repeat off (the file's own header).
        /// </summary>
        public readonly int Flags;

        /// <summary>
        /// The Normal code, -1 when the key is not used without a modifier.
        /// </summary>
        public readonly int Normal;

        /// <summary>
        /// The Shift code, -1 when the key is not used with Shift.
        /// </summary>
        public readonly int Shift;

        /// <summary>
        /// The Ctrl code, -1 when the key is not used with Ctrl.
        /// </summary>
        public readonly int Ctrl;

        /// <summary>
        /// The line of the layout file the row is on.
        /// </summary>
        public readonly int Line;

        /// <summary>
        /// Makes one row.
        /// </summary>
        /// <param name="position">
        /// The key position.
        /// </param>
        /// <param name="legend">
        /// The key's name in the file.
        /// </param>
        /// <param name="flags">
        /// The flag byte.
        /// </param>
        /// <param name="normal">
        /// The Normal code or -1.
        /// </param>
        /// <param name="shift">
        /// The Shift code or -1.
        /// </param>
        /// <param name="ctrl">
        /// The Ctrl code or -1.
        /// </param>
        /// <param name="line">
        /// The line in the layout file.
        /// </param>
        public Tdv4024Key(string position, string legend, int flags, int normal, int shift, int ctrl, int line)
        {
            Position = position;
            Legend = legend;
            Flags = flags;
            Normal = normal;
            Shift = shift;
            Ctrl = ctrl;
            Line = line;
        }
    }

    /// <summary>
    /// The layout table of the TDV 2215's keyboard, Tandberg keyboard 4024, layout 1292 version 2.1.
    /// </summary>
    /// <remarks>
    /// Copied row by row from the layout file "Keyboard Layout-Definitions 961292 2.txt" in the
    /// Tandberg ROM-Files folder "TDV-2200 Keyboard 4024" (header "TDV-2215 General Purpose ASCII
    /// terminal keyboard", layout code 129221), lines 35 to 157, in the file's order. Nothing is
    /// added or worked out. How the columns are read:
    ///  - "(00)" in a column means the key is not used there, held as -1. Every row's codes agree
    ///    with its flag bits (bit 0 Normal, bits 1-2 Shift, bit 3 Ctrl), checked when the table was made.
    ///  - A row with ONE code printed across the Normal and Shift columns sends that code for both.
    ///    The 4580 file uses the same layout (G14 LOKAL "FA (00)"), and the 4580's measured keys.json
    ///    gives such a key the same code for Normal and Shift.
    ///  - The three Norwegian letter keys are written in the file in Latin-1 (C6, D8, C5): Æ, Ø, Å.
    ///  - The file has TWO rows named G53: line 103 ("---", Shift 93) and line 153 ("MODE", Shift
    ///    F8). Until 20 December 2026 both were kept and the Shift code of G53 was refused. The ROM
    ///    itself (961292 2.2716.u8) settles it: G53 is F8h and line 103 is really key G51. That row
    ///    is held here as G51; the comment on it gives the ROM addresses.
    /// The file has no Lock or Ctrl+Shift column. What the ROM does with them (Ctrl first, Lock as a
    /// held Shift) is in <see cref="Tdv4024Keyboard.KeyboardCode(string, bool, bool, bool, bool)"/>.
    /// </remarks>
    internal static class Tdv4024KeyboardTables
    {
        /// <summary>
        /// Every row of the layout table, in the file's order.
        /// </summary>
        internal static readonly Tdv4024Key[] Keys =
        {
            new Tdv4024Key("B0", "", 0x00, -1, -1, -1, 35),
            new Tdv4024Key("A5", "Space", 0x1F, 0x20, 0x20, 0x00, 36),
            new Tdv4024Key("E10", "0 []", 0x1F, 0x30, 0x5F, 0x1F, 37),
            new Tdv4024Key("E1", "1 !", 0x17, 0x31, 0x21, -1, 38),
            new Tdv4024Key("E2", "2 \"", 0x17, 0x32, 0x22, -1, 39),
            new Tdv4024Key("E3", "3 #", 0x17, 0x33, 0x23, -1, 40),
            new Tdv4024Key("E4", "4 $", 0x17, 0x34, 0x24, -1, 41),
            new Tdv4024Key("E5", "5 %", 0x17, 0x35, 0x25, -1, 42),
            new Tdv4024Key("E6", "6 &", 0x17, 0x36, 0x26, -1, 43),
            new Tdv4024Key("E7", "7 '", 0x17, 0x37, 0x27, -1, 44),
            new Tdv4024Key("E8", "8 (", 0x17, 0x38, 0x28, -1, 45),
            new Tdv4024Key("E9", "9 )", 0x17, 0x39, 0x29, -1, 46),
            new Tdv4024Key("C12", ": *", 0x17, 0x3A, 0x2A, -1, 47),
            new Tdv4024Key("D12", "; +", 0x17, 0x3B, 0x2B, -1, 48),
            new Tdv4024Key("B8", ", <", 0x17, 0x2C, 0x3C, -1, 49),
            new Tdv4024Key("E11", "- =", 0x17, 0x2D, 0x3D, -1, 50),
            new Tdv4024Key("B9", ". >", 0x17, 0x2E, 0x3E, -1, 51),
            new Tdv4024Key("B10", "/ ?", 0x17, 0x2F, 0x3F, -1, 52),
            new Tdv4024Key("E13", "@ `", 0x1F, 0x40, 0x60, 0x00, 53),
            new Tdv4024Key("C1", "A", 0x0F, 0x61, 0x41, 0x01, 54),
            new Tdv4024Key("B5", "B", 0x0F, 0x62, 0x42, 0x02, 55),
            new Tdv4024Key("B3", "C", 0x0F, 0x63, 0x43, 0x03, 56),
            new Tdv4024Key("C3", "D", 0x0F, 0x64, 0x44, 0x04, 57),
            new Tdv4024Key("D3", "E", 0x0F, 0x65, 0x45, 0x05, 58),
            new Tdv4024Key("C4", "F", 0x0F, 0x66, 0x46, 0x06, 59),
            new Tdv4024Key("C5", "G", 0x0F, 0x67, 0x47, 0x07, 60),
            new Tdv4024Key("C6", "H", 0x0F, 0x68, 0x48, 0x08, 61),
            new Tdv4024Key("D8", "I", 0x0F, 0x69, 0x49, 0x09, 62),
            new Tdv4024Key("C7", "J", 0x0F, 0x6A, 0x4A, 0x0A, 63),
            new Tdv4024Key("C8", "K", 0x0F, 0x6B, 0x4B, 0x0B, 64),
            new Tdv4024Key("C9", "L", 0x0F, 0x6C, 0x4C, 0x0C, 65),
            new Tdv4024Key("B7", "M", 0x0F, 0x6D, 0x4D, 0x0D, 66),
            new Tdv4024Key("B6", "N", 0x0F, 0x6E, 0x4E, 0x0E, 67),
            new Tdv4024Key("D9", "O", 0x0F, 0x6F, 0x4F, 0x0F, 68),
            new Tdv4024Key("D10", "P", 0x0F, 0x70, 0x50, 0x10, 69),
            new Tdv4024Key("D1", "Q", 0x0F, 0x71, 0x51, 0x11, 70),
            new Tdv4024Key("D4", "R", 0x0F, 0x72, 0x52, 0x12, 71),
            new Tdv4024Key("C2", "S", 0x0F, 0x73, 0x53, 0x13, 72),
            new Tdv4024Key("D5", "T", 0x0F, 0x74, 0x54, 0x14, 73),
            new Tdv4024Key("D7", "U", 0x0F, 0x75, 0x55, 0x15, 74),
            new Tdv4024Key("B4", "V", 0x0F, 0x76, 0x56, 0x16, 75),
            new Tdv4024Key("D2", "W", 0x0F, 0x77, 0x57, 0x17, 76),
            new Tdv4024Key("B2", "X", 0x0F, 0x78, 0x58, 0x18, 77),
            new Tdv4024Key("D6", "Y", 0x0F, 0x79, 0x59, 0x19, 78),
            new Tdv4024Key("B1", "Z", 0x0F, 0x7A, 0x5A, 0x1A, 79),
            new Tdv4024Key("C11", "Æ", 0x0F, 0x7B, 0x5B, 0x1B, 80),
            new Tdv4024Key("C10", "Ø", 0x0F, 0x7C, 0x5C, 0x1C, 81),
            new Tdv4024Key("D11", "Å", 0x0F, 0x7D, 0x5D, 0x1D, 82),
            new Tdv4024Key("E12", "^ |", 0x1F, 0x5E, 0x7E, 0x1E, 83),
            new Tdv4024Key("G0", "DEL", 0x37, 0x7F, 0x7F, -1, 84),
            new Tdv4024Key("G50", "---", 0x37, 0x80, 0x80, -1, 85),
            new Tdv4024Key("F50", "---", 0x37, 0x81, 0x81, -1, 86),
            new Tdv4024Key("E50", "---", 0x37, 0x82, 0x82, -1, 87),
            new Tdv4024Key("D50", "---", 0x37, 0x83, 0x83, -1, 88),
            new Tdv4024Key("C50", "---", 0x37, 0x84, 0x84, -1, 89),
            new Tdv4024Key("B50", "---", 0x37, 0x85, 0x85, -1, 90),
            new Tdv4024Key("A50", "---", 0x37, 0x86, 0x86, -1, 91),
            new Tdv4024Key("F47", "---", 0x37, 0x87, 0x87, -1, 92),
            new Tdv4024Key("E48", "---", 0x37, 0x88, 0xD7, -1, 93),
            new Tdv4024Key("F48", "---", 0x37, 0x89, 0x89, -1, 94),
            new Tdv4024Key("F49", "---", 0x37, 0x8A, 0x8A, -1, 95),
            new Tdv4024Key("E51", "---", 0x37, 0x8B, 0x8B, -1, 96),
            new Tdv4024Key("E52", "---", 0x37, 0x8C, 0x8C, -1, 97),
            new Tdv4024Key("E53", "---", 0x37, 0x8D, 0x8D, -1, 98),
            new Tdv4024Key("E54", "---", 0x37, 0x8E, 0x8E, -1, 99),
            new Tdv4024Key("E14", "---", 0x37, 0x8F, 0x8F, -1, 100),
            new Tdv4024Key("D99", "---", 0x37, 0x90, 0x90, -1, 101),
            new Tdv4024Key("C99", "---", 0x37, 0x91, 0x91, -1, 102),
            // The layout file writes this row as "G53: --- 34 (00) 93 (00)", but it is key G51. The
            // ROM is the authority (961292 2.2716.u8, the 8048 keyboard ROM, read byte by byte
            // 20 December 2026): key 27h is G53 and key 2Fh is G51 (key-table map in "Keyboards
            // Technical Info.txt", offsets 20h-2Fh = F50 F49 F53 F52 F51 F54 G54 G53 D49 F48 G52
            // G48 F47 E49 G49 G51). G53 is flags 427h = 34, Shift 527h = F8 (MODE, line 153); G51 is
            // flags 42Fh = 34, Normal 4AFh = 00, Shift 52Fh = 93. So 93h belongs to G51, and the
            // file's "G53" on line 103 is a slip in the file. The legend "---" is the file's.
            new Tdv4024Key("G51", "---", 0x34, -1, 0x93, -1, 103),
            new Tdv4024Key("E47", "---", 0x37, 0x96, 0x96, -1, 104),
            new Tdv4024Key("E49", "---", 0x37, 0x97, 0x97, -1, 105),
            new Tdv4024Key("A49", "TABRight", 0x37, 0x99, 0x99, -1, 106),
            new Tdv4024Key("D13", "LF", 0x17, 0x9A, 0x9A, -1, 107),
            new Tdv4024Key("F54", "CSI", 0x37, 0x9B, 0x9B, -1, 108),
            new Tdv4024Key("F52", "---", 0x37, 0x9C, 0x9C, -1, 109),
            new Tdv4024Key("F51", "---", 0x37, 0x9D, 0x9D, -1, 110),
            new Tdv4024Key("G1", "P1", 0x37, 0xA0, 0xA8, -1, 111),
            new Tdv4024Key("G2", "P2", 0x37, 0xA1, 0xA9, -1, 112),
            new Tdv4024Key("G3", "P3", 0x37, 0xA2, 0xAA, -1, 113),
            new Tdv4024Key("G4", "P4", 0x37, 0xA3, 0xAB, -1, 114),
            new Tdv4024Key("G5", "P5", 0x37, 0xA4, 0xAC, -1, 115),
            new Tdv4024Key("G6", "P6", 0x37, 0xA5, 0xAD, -1, 116),
            new Tdv4024Key("G7", "P7", 0x37, 0xA6, 0xAE, -1, 117),
            new Tdv4024Key("G8", "P8", 0x37, 0xA7, 0xAF, -1, 118),
            new Tdv4024Key("G12", "INSCHAR", 0x37, 0xB0, 0xB0, -1, 119),
            new Tdv4024Key("C48", "Up", 0x17, 0xB1, 0xB1, -1, 120),
            new Tdv4024Key("A48", "Down", 0x17, 0xB2, 0xB2, -1, 121),
            new Tdv4024Key("B49", "Right", 0x17, 0xB3, 0xB3, -1, 122),
            new Tdv4024Key("B47", "Left", 0x17, 0xB4, 0xB4, -1, 123),
            new Tdv4024Key("B48", "Home", 0x37, 0xB8, 0xB8, -1, 124),
            new Tdv4024Key("G10", "INSLINE", 0x37, 0xBC, 0xBC, -1, 125),
            new Tdv4024Key("G9", "DELLINE", 0x37, 0xBD, 0xBD, -1, 126),
            new Tdv4024Key("G11", "DELCHAR", 0x37, 0xC0, 0xC0, -1, 127),
            new Tdv4024Key("C47", "RollUp", 0x17, 0xC3, 0xC3, -1, 128),
            new Tdv4024Key("C49", "RollDown", 0x17, 0xC4, 0xC4, -1, 129),
            new Tdv4024Key("D47", "---", 0x37, 0xC5, 0xC5, -1, 130),
            new Tdv4024Key("D49", "---", 0x37, 0xC6, 0xC6, -1, 131),
            new Tdv4024Key("A47", "TABLeft", 0x37, 0xCA, 0xCA, -1, 132),
            new Tdv4024Key("C13", "CR", 0x37, 0xCD, 0xCD, -1, 133),
            new Tdv4024Key("D48", "SO SI", 0x37, 0xCE, 0xCF, -1, 134),
            new Tdv4024Key("F53", "ESC", 0x37, 0xDB, 0xDB, -1, 135),
            new Tdv4024Key("A51", "0 (np)", 0x17, 0xE0, 0xE0, -1, 136),
            new Tdv4024Key("B51", "1 (np)", 0x17, 0xE1, 0xE1, -1, 137),
            new Tdv4024Key("B52", "2 (np)", 0x17, 0xE2, 0xE2, -1, 138),
            new Tdv4024Key("B53", "3 (np)", 0x17, 0xE3, 0xE3, -1, 139),
            new Tdv4024Key("C51", "4 (np)", 0x17, 0xE4, 0xE4, -1, 140),
            new Tdv4024Key("C52", "5 (np)", 0x17, 0xE5, 0xE5, -1, 141),
            new Tdv4024Key("C53", "6 (np)", 0x17, 0xE6, 0xE6, -1, 142),
            new Tdv4024Key("D51", "7 (np)", 0x17, 0xE7, 0xE7, -1, 143),
            new Tdv4024Key("D52", "8 (np)", 0x17, 0xE8, 0xE8, -1, 144),
            new Tdv4024Key("D53", "9 (np)", 0x17, 0xE9, 0xE9, -1, 145),
            new Tdv4024Key("C54", "- (np)", 0x17, 0xEA, 0xEA, -1, 146),
            new Tdv4024Key("A53", ". (np)", 0x17, 0xEB, 0xEB, -1, 147),
            new Tdv4024Key("D54", "SP (np)", 0x17, 0xEC, 0xEC, -1, 148),
            new Tdv4024Key("B54", "ENTER (np)", 0x17, 0xED, 0xED, -1, 149),
            new Tdv4024Key("G49", "ERPAGE", 0x37, 0xF0, 0xF0, -1, 150),
            new Tdv4024Key("G47", "ERLINE", 0x37, 0xF1, 0xF1, -1, 151),
            new Tdv4024Key("G48", "---", 0x37, 0xF2, 0xF2, -1, 152),
            new Tdv4024Key("G53", "MODE", 0x34, -1, 0xF8, -1, 153),
            new Tdv4024Key("G54", "BREAK", 0x3D, 0xFE, 0xF9, 0xF4, 154),
            new Tdv4024Key("G14", "LINE", 0x37, 0xFA, 0xFA, -1, 155),
            new Tdv4024Key("G13", "CLEAR", 0x37, 0xFB, 0xFB, -1, 156),
            new Tdv4024Key("G52", "PRINT", 0x3C, -1, 0xFC, 0xFD, 157),
        };
    }
}
