//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroIO.Protocols.Tn3270;

using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// GA23-0061-2 p. 2-18: "The NL, EM, and FF order codes are displayed as 5, 9, and <
    /// respectively on a 3277, but are not displayed on 3178, 3278, and 3279 units", and "The DUP
    /// and FM characters are displayed as * and ; on 3277 displays".
    /// </summary>
    public class Ibm3277ControlCodeDisplayTests
    {
        // EW, then NL EM FF DUP FM written at row 0, column 0 to 4.
        private static string Row0(string display)
        {
            var emulator = new Ibm3270Emulator(display);
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0xC3,
                Order3270.SetBufferAddress, 0x40, 0x40,
                FormatControl.NewLine, FormatControl.EndOfMedium, FormatControl.FormFeed,
                FormatControl.Dup, FormatControl.FieldMark,
            });
            var text = new char[5];
            for (int column = 0; column < 5; column++)
            {
                uint c = emulator.Buffer.GetCell(0, column).Codepoint;
                text[column] = c == 0 ? ' ' : (char)c;
            }

            return new string(text);
        }

        [Fact]
        public void A3277ShowsNlEmFfDupAndFmAs59LessThanAsteriskAndSemicolon()
        {
            Assert.Equal("59<*;", Row0("IBM-3277-2"));
        }

        [Fact]
        public void A3278DoesNotShowThemThatWay()
        {
            Assert.Equal("     ", Row0("IBM-3278-2"));
        }
    }
}
