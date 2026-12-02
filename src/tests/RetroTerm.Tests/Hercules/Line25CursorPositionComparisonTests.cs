//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Xunit;

namespace RetroTerm.Tests.Hercules
{
    /// <summary>
    /// The one line 25 difference the TK5 comparison accepts (BUGS.md B38): the cursor position
    /// ends in the last column in RetroTerm and one column earlier in wc3270. No TK5 needed.
    /// </summary>
    public class Line25CursorPositionComparisonTests
    {
        private const string RetroTerm = "4A                                                                       023/012";
        private const string Wc3270 = "4A                                                                      023/012 ";

        [Fact]
        public void TheOneColumnShiftIsAccepted()
        {
            Assert.Equal(80, RetroTerm.Length);
            Assert.Equal(80, Wc3270.Length);
            Assert.True(Tk5Screen.OnlyTheCursorPositionColumnDiffers(RetroTerm, Wc3270));
        }

        [Fact]
        public void ADifferentPositionStillFails()
        {
            string other = "4A                                                                      023/013 ";
            Assert.False(Tk5Screen.OnlyTheCursorPositionColumnDiffers(RetroTerm, other));
        }

        [Fact]
        public void AnyOtherDifferenceStillFails()
        {
            string other = "4A     X Not Connected                                                  023/012 ";
            Assert.False(Tk5Screen.OnlyTheCursorPositionColumnDiffers(RetroTerm, other));
        }

        [Fact]
        public void TheShiftTheOtherWayIsNotAccepted()
        {
            Assert.False(Tk5Screen.OnlyTheCursorPositionColumnDiffers(Wc3270, RetroTerm));
        }
    }
}
