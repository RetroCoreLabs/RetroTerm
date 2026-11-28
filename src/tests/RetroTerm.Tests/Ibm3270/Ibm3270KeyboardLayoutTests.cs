//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The two IBM on-screen keyboards, checked against docs\spec\IBM3270\KEYBOARD.md.
    /// </summary>
    public class Ibm3270KeyboardLayoutTests
    {
        [Fact]
        public void The3278HasItsEightySevenKeys()
        {
            // GA27-2890-4 Figure 3-2 note: 87-key keyboard (75 + the PF13-PF24 block).
            Assert.Equal(87, Ibm3270Keyboards.Ibm3278.Keys.Count);
        }

        [Fact]
        public void TheKb3270PlusHasItsHundredAndTwentyTwoKeys()
        {
            Assert.Equal(122, Ibm3270Keyboards.Kb3270Plus.Keys.Count);
        }

        [Fact]
        public void TheDataEntryKeyboardsHaveTheirSeventyFiveKeys()
        {
            // GA27-2890-4 Figures 3-3 and 3-4: the 75-key layout, no PF13-PF24 block.
            Assert.Equal(75, Ibm3270Keyboards.Ibm3278DataEntry.Keys.Count);
            Assert.Equal(75, Ibm3270Keyboards.Ibm3278DataEntryKeypunch.Keys.Count);
        }

        [Fact]
        public void The3278KeyAboveNewLineIsBackTabWithHomeOnItsFront()
        {
            // Figure 3-2: an arrow to a bar, a small square on the front; p. 3-29, 3-30.
            var key = FindCap(Ibm3270Keyboards.Ibm3278, "BACK TAB");
            Assert.Equal("BACKTAB", key.Press);
            Assert.Equal("HOME", key.AltPress);
            Assert.Equal(KeySymbol.BackTab, key.Symbol);
            Assert.Equal(KeySymbol.Home, key.FrontSymbol);
            Assert.Equal(2, FindCap(Ibm3270Keyboards.Ibm3278, "NEW LINE").Height);
        }

        [Fact]
        public void DataEntryLettersTypeCapitalsAndNumericModeTypesTheTop()
        {
            // p. 3-20: "All alphabetic characters are always displayed as capital letters".
            var u = FindCap(Ibm3270Keyboards.Ibm3278DataEntry, "U");
            u.ResolvePress(false, false, out _, out string? plain);
            u.ResolvePress(true, false, out _, out string? numeric);
            Assert.Equal("U", plain);
            Assert.Equal("1", numeric);
        }

        [Fact]
        public void WithNumLockOffAPadKeyPressesItsCursorFunctionOrNothing()
        {
            var seven = FindPad("7");
            Assert.True(seven.ResolvePress(false, false, numLockOff: true, out string? name, out string? text));
            Assert.Equal("HOME", name);
            Assert.Null(text);
            Assert.True(seven.ResolvePress(false, false, numLockOff: false, out _, out string? digit));
            Assert.Equal("7", digit);

            // PgUp: no 3270 key, so nothing.
            var nine = FindPad("9");
            Assert.False(nine.ResolvePress(false, false, numLockOff: true, out _, out _));
        }

        [Fact]
        public void TheKb3270PlusFirstColumnSlantsRightGoingDown()
        {
            // Ronny's photo: 1, Q, A, Z sit on a line slanting right going down.
            var kb = Ibm3270Keyboards.Kb3270Plus;
            double one = FindCap(kb, "1").X;
            double q = FindCap(kb, "Q").X;
            double a = FindCap(kb, "A").X;
            double z = FindCap(kb, "Z").X;
            Assert.True(one < q && q < a && a < z, "1 " + one + ", Q " + q + ", A " + a + ", Z " + z);
        }

        [Theory]
        [InlineData("IBM3278")]
        [InlineData("KB3270PLUS")]
        [InlineData("IBM3278DE")]
        [InlineData("IBM3278DEKP")]
        public void NoTwoKeysOverlap(string id)
        {
            // An L-shaped key (the KB 3270 Plus Return) is two rectangles: its body, and its first
            // row reaching further left.
            var keys = Find(id).Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                for (int j = i + 1; j < keys.Count; j++)
                {
                    var a = keys[i];
                    var b = keys[j];
                    bool overlap = Overlaps(a, b) || (a.TopRowExtendsLeft > 0 && OverlapsRect(b, a.X - a.TopRowExtendsLeft, a.Y, a.Width + a.TopRowExtendsLeft, 1))
                        || (b.TopRowExtendsLeft > 0 && OverlapsRect(a, b.X - b.TopRowExtendsLeft, b.Y, b.Width + b.TopRowExtendsLeft, 1));
                    Assert.False(overlap, "'" + a.Legend + "' at " + a.X + "," + a.Y + " overlaps '" + b.Legend + "' at " + b.X + "," + b.Y);
                }
            }
        }

        // The number pad key, not the digit-row key with the same legend.
        private static KeyCap FindPad(string legend)
        {
            var keys = Ibm3270Keyboards.Kb3270Plus.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].IsPadKey && keys[i].Legend == legend)
                {
                    return keys[i];
                }
            }

            throw new Xunit.Sdk.XunitException("no pad key '" + legend + "'");
        }

        private static bool Overlaps(KeyCap a, KeyCap b)
        {
            return OverlapsRect(a, b.X, b.Y, b.Width, b.Height);
        }

        private static bool OverlapsRect(KeyCap a, double x, double y, double w, double h)
        {
            return a.X < x + w - 0.001 && x < a.X + a.Width - 0.001
                && a.Y < y + h - 0.001 && y < a.Y + a.Height - 0.001;
        }

        [Theory]
        [InlineData("IBM3278")]
        [InlineData("KB3270PLUS")]
        [InlineData("IBM3278DE")]
        [InlineData("IBM3278DEKP")]
        public void EveryKeyNameOnACapIsInTheKeyTable(string id)
        {
            // A cap naming a key the table does not know would do nothing when clicked.
            var emulator = new Ibm3270Emulator();
            var keys = Find(id).Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                Check(emulator, keys[i].Press);
                Check(emulator, keys[i].ShiftPress);
                Check(emulator, keys[i].AltPress);
                Check(emulator, keys[i].NumLockOffPress);
            }
        }

        [Fact]
        public void Alt1On3278IsPf1AndLettersTypeBothCases()
        {
            var one = FindCap(Ibm3270Keyboards.Ibm3278, "1");
            Assert.True(one.ResolvePress(shift: false, alt: true, out string? name, out _));
            Assert.Equal("PF1", name);

            var a = FindCap(Ibm3270Keyboards.Ibm3278, "A");
            a.ResolvePress(false, false, out _, out string? plain);
            a.ResolvePress(true, false, out _, out string? shifted);
            Assert.Equal("a", plain);
            Assert.Equal("A", shifted);
        }

        [Fact]
        public void AltOnAKeyWithoutAnAltFunctionDoesNothing()
        {
            var q = FindCap(Ibm3270Keyboards.Ibm3278, "Q");
            Assert.False(q.ResolvePress(false, true, out string? name, out string? text));
            Assert.Null(name);
            Assert.Null(text);
        }

        [Fact]
        public void TheEmulatorOffersAllFourKeyboardsThe3278First()
        {
            var keyboards = new Ibm3270Emulator().OnScreenKeyboards;
            Assert.Equal(4, keyboards.Count);
            Assert.Equal("IBM3278", keyboards[0].Id);
            Assert.Equal("KB3270PLUS", keyboards[1].Id);
            Assert.Equal("IBM3278DE", keyboards[2].Id);
            Assert.Equal("IBM3278DEKP", keyboards[3].Id);
            Assert.Equal("IBM", keyboards[0].Family);
        }

        private static void Check(Ibm3270Emulator emulator, string? name)
        {
            if (name != null)
            {
                Assert.NotEqual(NamedKeyResult.UnknownName, emulator.PressNamedKey(name, out _));
            }
        }

        private static KeyboardDescription Find(string id)
        {
            return Ibm3270Keyboards.Find(id) ?? throw new Xunit.Sdk.XunitException("no keyboard " + id);
        }

        private static KeyCap FindCap(KeyboardDescription keyboard, string legend)
        {
            for (int i = 0; i < keyboard.Keys.Count; i++)
            {
                if (keyboard.Keys[i].Legend == legend)
                {
                    return keyboard.Keys[i];
                }
            }

            throw new Xunit.Sdk.XunitException("no key '" + legend + "'");
        }
    }
}
