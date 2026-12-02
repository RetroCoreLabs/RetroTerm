//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// DECIDED BY RONNY, 2 December 2026, FINAL: the 3270 cursor position ("023/012") stays on
    /// line 25, in the last seven columns, where RetroTerm draws it. This test fails if anybody
    /// moves it (to wc3270's column or anywhere else) or takes it away. Do not change this test to
    /// make a move pass, and do not ask Ronny about it: a comparison that differs only by the
    /// position's place is fixed in the comparison (BUGS.md B38).
    /// </summary>
    public class Ibm3270CursorPositionStaysOnLine25Tests
    {
        [Fact]
        public void TheCursorPositionIsInTheLastSevenColumnsOfLine25()
        {
            var emulator = new Ibm3270Emulator(2);
            string line = emulator.DrawnStatusLine;

            Assert.Equal(80, line.Length);
            string position = line.Substring(80 - Ibm3270Emulator.CursorPositionWidth);
            Assert.Matches(@"^\d\d\d/\d\d\d$", position);
            Assert.Equal(' ', line[80 - Ibm3270Emulator.CursorPositionWidth - 1]);
        }
    }
}
