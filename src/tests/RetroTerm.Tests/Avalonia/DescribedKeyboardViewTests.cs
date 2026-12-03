//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.IO;

using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;

using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Desktop.Controls;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// The shared on-screen keyboard control: it draws a description and turns clicks into presses.
    /// Writes keyboard-IBM3278.png and keyboard-KB3270PLUS.png to the rendered images folder.
    /// </summary>
    /// <remarks>
    /// Every test here starts in the IBM original colour style, because these tests pin the real
    /// keyboards' colours; the Colour guide (the default since 1 December 2026) is tested by the
    /// tests that choose it, at the end of the class. Each test puts the default back.
    /// </remarks>
    [Collection("Avalonia")]
    public class DescribedKeyboardViewTests : System.IDisposable
    {
        /// <summary>
        /// Starts each test in the IBM original style, without touching the preferences file.
        /// </summary>
        public DescribedKeyboardViewTests()
        {
            RetroTerm.Desktop.Themes.ThemeManager.Instance.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.IbmOriginal, persist: false);
        }

        /// <summary>
        /// Puts the default style back for the tests that follow.
        /// </summary>
        public void Dispose()
        {
            RetroTerm.Desktop.Themes.ThemeManager.Instance.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
        }

        [AvaloniaTheory]
        [InlineData("IBM3278")]
        [InlineData("KB3270PLUS")]
        [InlineData("IBM3278DE")]
        [InlineData("IBM3278DEKP")]
        public void EveryKeyIsDrawnInsideTheControl(string id)
        {
            var description = Ibm3270Keyboards.Find(id)!;
            var view = new DescribedKeyboardView { Description = description };
            var bitmap = Render(view, "keyboard-" + id);

            // Every key's centre has key colour, not the empty background: a key drawn outside the
            // measured size, or not at all, would leave its centre transparent.
            for (int i = 0; i < description.Keys.Count; i++)
            {
                var cap = description.Keys[i];
                int x = (int)((cap.X + cap.Width / 2) * DescribedKeyboardView.UnitSize);
                int y = (int)((cap.Y + cap.Height / 2) * DescribedKeyboardView.UnitSize);
                Assert.True(bitmap.GetPixel(x, y).Alpha > 0, "key '" + cap.Legend + "' has no pixels at its centre");
            }
        }

        /// <summary>
        /// Every legend on every key of every layout drawn by the shared control is rendered on its
        /// own and its INK (the pixels it actually paints, not the box the text layout reports) is
        /// measured: the ink must stay inside the key's edge, and no two legends of one key may
        /// touch or overlap. Found by eye first on the 3278: ALT CURSR ran into CURSR BLINK and
        /// ERASE INPUT ran off the bottom of its key.
        /// </summary>
        [AvaloniaTheory]
        [InlineData("IBM3278")]
        [InlineData("KB3270PLUS")]
        [InlineData("IBM3278DE")]
        [InlineData("IBM3278DEKP")]
        public void EveryLegendsInkFitsItsKeyAndTouchesNoOtherLegend(string id)
        {
            var description = Ibm3270Keyboards.Find(id)!;
            var faults = new List<string>();

            for (int i = 0; i < description.Keys.Count; i++)
            {
                var cap = description.Keys[i];
                var key = DescribedKeyboardView.KeyRect(cap);
                // The edge pen is 1 px wide on the key's outline; ink must stay inside it.
                var inside = key.Deflate(1);
                var labels = DescribedKeyboardView.LayoutLabels(cap);
                var inks = new PixelRect?[labels.Count];

                for (int j = 0; j < labels.Count; j++)
                {
                    inks[j] = InkBounds(labels[j], key);
                    if (inks[j] is not PixelRect ink)
                    {
                        // Every legend in the list has text, so it must paint something. Without
                        // this a layout that drew NOTHING passed: a first fix laid every top and
                        // front legend out empty and this test stayed green until the PNG was read.
                        faults.Add(Name(cap) + ": " + labels[j].Which + " legend paints no ink");
                        continue;
                    }

                    if (ink.X < inside.X || ink.Y < inside.Y || ink.Right > inside.Right || ink.Bottom > inside.Bottom)
                    {
                        faults.Add(Name(cap) + ": " + labels[j].Which + " legend ink " + ink + " leaves the key " + inside);
                    }
                }

                for (int a = 0; a < labels.Count; a++)
                {
                    for (int b = a + 1; b < labels.Count; b++)
                    {
                        if (inks[a] is PixelRect ia && inks[b] is PixelRect ib && ia.Intersects(ib))
                        {
                            faults.Add(Name(cap) + ": " + labels[a].Which + " legend ink " + ia + " runs into " + labels[b].Which + " legend ink " + ib);
                        }
                    }
                }
            }

            Assert.True(faults.Count == 0, string.Join("\n", faults));
        }

        private static string Name(KeyCap cap)
        {
            return "'" + cap.Legend + "'" + (cap.TopLegend != null ? " top '" + cap.TopLegend + "'" : string.Empty)
                + (cap.FrontLegend != null ? " front '" + cap.FrontLegend + "'" : string.Empty);
        }

        // Renders one legend alone on a transparent bitmap that covers its key plus a wide margin
        // (so ink that overflows is still seen), and returns the box of every painted pixel in the
        // control's coordinates, or null when it paints nothing.
        private static PixelRect? InkBounds(DescribedKeyboardView.KeyLabel label, Rect key)
        {
            const int Margin = 40;
            int left = (int)key.X - Margin;
            int top = (int)key.Y - Margin;
            int width = (int)key.Width + 2 * Margin;
            int height = (int)key.Height + 2 * Margin;

            byte[] png;
            using (var target = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96)))
            {
                using (var context = target.CreateDrawingContext())
                {
                    label.Draw(context, new Vector(-left, -top));
                }

                using var stream = new MemoryStream();
                target.Save(stream, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                png = stream.ToArray();
            }

            using var bitmap = SKBitmap.Decode(png);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    if (bitmap.GetPixel(x, y).Alpha > 0)
                    {
                        if (x < minX) { minX = x; }
                        if (x > maxX) { maxX = x; }
                        if (y < minY) { minY = y; }
                        if (y > maxY) { maxY = y; }
                    }
                }
            }

            if (maxX < 0)
            {
                return null;
            }

            // Right and Bottom of a PixelRect are one past the last pixel.
            return new PixelRect(minX + left, minY + top, maxX - minX + 1, maxY - minY + 1);
        }

        /// <summary>
        /// The KB 3270 Plus lamps in Caps Lock, Num Lock and Scroll Lock follow the keyboard's own
        /// lock state: pressing the key lights its lamp, pressing it again puts it out. Read from
        /// the rendered pixels at the lamp's centre.
        /// </summary>
        [AvaloniaTheory]
        [InlineData("Caps Lock")]
        [InlineData("Num Lock")]
        [InlineData("ScrLk")]
        public void EachLockKeysLampFollowsItsLock(string legend)
        {
            var view = new DescribedKeyboardView { Description = Ibm3270Keyboards.Kb3270Plus };
            var key = Find(view, legend);
            Assert.NotEqual(KeyIndicator.None, key.Indicator);
            var lamp = DescribedKeyboardView.LampCentre(key);

            bool before = view.IsLit(key.Indicator);
            SKColor first = Render(view, "keyboard-KB3270PLUS-lamps").GetPixel((int)lamp.X, (int)lamp.Y);
            view.Press(key);
            Assert.NotEqual(before, view.IsLit(key.Indicator));
            SKColor second = Render(view, "keyboard-KB3270PLUS-lamps-toggled").GetPixel((int)lamp.X, (int)lamp.Y);
            view.Press(key);
            SKColor third = Render(view, "keyboard-KB3270PLUS-lamps").GetPixel((int)lamp.X, (int)lamp.Y);

            // Lit is the orange of the seasip drawing: strong red, little blue. Unlit is dull.
            SKColor lit = before ? first : second;
            SKColor dark = before ? second : first;
            Assert.True(lit.Red > 230 && lit.Blue < 60, legend + " lit lamp is " + lit);
            Assert.True(dark.Red < 150, legend + " dark lamp is " + dark);
            Assert.Equal(first, third);
        }

        [AvaloniaFact]
        public void NumLockStartsOnAndTheCapsLampLightsWithLock()
        {
            var view = new DescribedKeyboardView { Description = Ibm3270Keyboards.Kb3270Plus };
            Assert.True(view.IsLit(KeyIndicator.NumLock));
            Assert.False(view.IsLit(KeyIndicator.CapsLock));
            view.Press(Find(view, "Caps Lock"));
            Assert.True(view.LockOn);
            Assert.True(view.IsLit(KeyIndicator.CapsLock));
        }

        [AvaloniaFact]
        public void AClickOnAKeyPressesItAndShiftLatchesForOneKey()
        {
            var view = new DescribedKeyboardView { Description = Ibm3270Keyboards.Ibm3278 };
            var presses = new List<string?>();
            view.KeyPressed += (cap, keyName, text) => presses.Add(text);

            var a = Find(view, "A");
            var shift = Find(view, "SHIFT");
            var size = new Size(1400, 400);
            view.Measure(size);
            view.Arrange(new Rect(view.DesiredSize));

            // Hit testing finds the cap at its own centre.
            double cx = (a.X + 0.5) * DescribedKeyboardView.UnitSize;
            double cy = (a.Y + 0.5) * DescribedKeyboardView.UnitSize;
            Assert.Same(a, view.HitTest(new Point(cx, cy)));

            view.Press(a);
            view.Press(shift);
            Assert.True(view.ShiftLatched);
            view.Press(a);
            view.Press(a);

            Assert.Equal(3, presses.Count);
            Assert.Equal("a", presses[0]);
            Assert.Equal("A", presses[1]);
            Assert.Equal("a", presses[2]);
            Assert.False(view.ShiftLatched);
        }

        [AvaloniaFact]
        public void AltThenTheOneKeyPressesPf1()
        {
            var view = new DescribedKeyboardView { Description = Ibm3270Keyboards.Ibm3278 };
            string? pressed = null;
            view.KeyPressed += (cap, keyName, text) => pressed = keyName;

            view.Press(Find(view, "ALT"));
            view.Press(Find(view, "1"));

            Assert.Equal("PF1", pressed);
            Assert.False(view.AltLatched);
        }

        [AvaloniaFact]
        public void ABlankKeyDoesNothing()
        {
            var view = new DescribedKeyboardView { Description = Ibm3270Keyboards.Kb3270Plus };
            int count = 0;
            view.KeyPressed += (cap, keyName, text) => count++;

            view.Press(Find(view, "Help"));

            Assert.Equal(0, count);
        }

        private static KeyCap Find(DescribedKeyboardView view, string legend)
        {
            var keys = view.Description!.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].Legend == legend)
                {
                    return keys[i];
                }
            }

            throw new Xunit.Sdk.XunitException("no key '" + legend + "'");
        }

        // The first key whose legend and top legend match.
        private static KeyCap KeyOf(KeyboardDescription description, string legend, string? top = null)
        {
            for (int i = 0; i < description.Keys.Count; i++)
            {
                KeyCap cap = description.Keys[i];
                if (cap.Legend == legend && (top == null || cap.TopLegend == top))
                {
                    return cap;
                }
            }

            throw new Xunit.Sdk.XunitException("no key '" + legend + "'");
        }

        // The cap's own colour: a pixel just inside its left edge, half way down, where no
        // legend reaches.
        private static SKColor FaceOf(SKBitmap bitmap, KeyCap cap)
        {
            Rect key = DescribedKeyboardView.KeyRect(cap);
            return bitmap.GetPixel((int)key.X + 3, (int)(key.Y + (key.Height / 2)));
        }

        // How many clearly blue pixels lie in a part of a key (fractions of its rectangle).
        private static int BluePixels(SKBitmap bitmap, KeyCap cap, double fromY, double toY)
        {
            Rect key = DescribedKeyboardView.KeyRect(cap);
            int count = 0;
            for (int y = (int)(key.Y + (key.Height * fromY)); y < (int)(key.Y + (key.Height * toY)); y++)
            {
                for (int x = (int)key.X + 2; x < (int)key.Right - 2; x++)
                {
                    SKColor c = bitmap.GetPixel(x, y);
                    if (c.Blue > c.Red + 30 && c.Blue > c.Green + 15)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// GA27-2890-4: on the 3278 keyboards the character keys are WHITE and every other key is
        /// CHARCOAL with white legends; no key body is blue (the blue PF, PA and Enter bodies came
        /// from the seasip scancode-group colours and were wrong). Looked at in keyboard-IBM3278.png,
        /// keyboard-IBM3278DE.png and keyboard-IBM3278DEKP.png, 28 November 2026.
        /// </summary>
        [AvaloniaTheory]
        [InlineData("IBM3278")]
        [InlineData("IBM3278DE")]
        [InlineData("IBM3278DEKP")]
        public void The3278HasWhiteCharacterKeysAndCharcoalOthers(string id)
        {
            KeyboardDescription description = Ibm3270Keyboards.Find(id)!;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = description }, "keyboard-" + id);
            var faults = new List<string>();
            for (int i = 0; i < description.Keys.Count; i++)
            {
                KeyCap cap = description.Keys[i];
                SKColor face = FaceOf(bitmap, cap);
                int level = (face.Red + face.Green + face.Blue) / 3;
                bool blueBody = face.Blue > face.Red + 30;
                if (cap.Role == KeyRole.Character ? level < 200 : level > 90)
                {
                    faults.Add(Name(cap) + " is " + face + (cap.Role == KeyRole.Character ? ", not white" : ", not charcoal"));
                }

                if (blueBody)
                {
                    faults.Add(Name(cap) + " has a blue body " + face);
                }
            }

            Assert.True(faults.Count == 0, string.Join("\n", faults));
        }

        /// <summary>
        /// The double-speed cursor arrows on the front of the 3278 cursor-left and cursor-right keys
        /// (GA27-2890-4 p. 2-4, 2-5, Figure 3-2) are drawn, in blue, under the single arrows.
        /// </summary>
        [AvaloniaFact]
        public void TheDoubleSpeedArrowsAreDrawnInBlueOnTheCursorKeyFronts()
        {
            KeyboardDescription description = Ibm3270Keyboards.Ibm3278;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = description }, "keyboard-IBM3278");
            KeyCap left = KeyOf(description, "←", null);
            for (int i = 0; i < description.Keys.Count; i++)
            {
                if (description.Keys[i].Press == "LEFT")
                {
                    left = description.Keys[i];
                }
            }

            KeyCap right = KeyOf(description, "→");
            Assert.Equal(KeySymbol.DoubleSpeedLeft, left.FrontSymbol);
            Assert.Equal(KeySymbol.DoubleSpeedRight, right.FrontSymbol);

            // The lower half is the key front; the upper half (the single arrow) has no blue.
            Assert.True(BluePixels(bitmap, left, 0.55, 1) > 20, "no blue double-speed arrow on the cursor-left key front");
            Assert.True(BluePixels(bitmap, right, 0.55, 1) > 20, "no blue double-speed arrow on the cursor-right key front");
            Assert.Equal(0, BluePixels(bitmap, left, 0, 0.45));
        }

        /// <summary>
        /// The numbers on the Keypunch Layout letter keys are printed in blue (GA27-2890-4
        /// Figure 3-4); on the plain Data Entry keyboard they are the ordinary dark lettering.
        /// </summary>
        [AvaloniaFact]
        public void TheKeypunchNumbersAreBlue()
        {
            KeyboardDescription keypunch = Ibm3270Keyboards.Ibm3278DataEntryKeypunch;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = keypunch }, "keyboard-IBM3278DEKP");
            Assert.True(BluePixels(bitmap, KeyOf(keypunch, "U", "1"), 0, 0.5) > 5, "the 1 over U is not blue");
            Assert.True(BluePixels(bitmap, KeyOf(keypunch, "M", "7"), 0, 0.5) > 5, "the 7 over M is not blue");
            Assert.Equal(0, BluePixels(bitmap, KeyOf(keypunch, "Q", "+"), 0, 0.5));

            KeyboardDescription dataEntry = Ibm3270Keyboards.Ibm3278DataEntry;
            SKBitmap plain = Render(new DescribedKeyboardView { Description = dataEntry }, "keyboard-IBM3278DE");
            Assert.Equal(0, BluePixels(plain, KeyOf(dataEntry, "U", "1"), 0, 0.5));
        }

        /// <summary>
        /// The KB 3270 Plus PF keys are the grey of the other function keys, as on the photo
        /// (kb3270plus-native-photo-1.png), not blue.
        /// </summary>
        [AvaloniaFact]
        public void TheKb3270PlusPfKeysAreGreyAsOnThePhoto()
        {
            KeyboardDescription plus = Ibm3270Keyboards.Kb3270Plus;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = plus }, "keyboard-KB3270PLUS");
            SKColor pf1 = FaceOf(bitmap, KeyOf(plus, "PF1"));
            SKColor help = FaceOf(bitmap, KeyOf(plus, "Help"));
            Assert.True(RenderedScreenshot.ApproximatelyEqual(pf1, help, 6), "PF1 " + pf1 + " is not the grey of Help " + help);
        }

        /// <summary>
        /// Preferences can make the KB 3270 Plus PF1 to PF12 keys blue (Ronny, 28 November 2026);
        /// PF13 to PF24 stay grey, and grey comes back when the choice is undone.
        /// </summary>
        [AvaloniaFact]
        public void TheKb3270PlusPfKeysTurnBlueWhenPreferencesSaySo()
        {
            KeyboardDescription plus = Ibm3270Keyboards.Kb3270Plus;
            var manager = RetroTerm.Desktop.Themes.ThemeManager.Instance;
            try
            {
                manager.SetKb3270PlusPfKeysBlue(true, persist: false);
                SKBitmap bitmap = Render(new DescribedKeyboardView { Description = plus }, "keyboard-KB3270PLUS-blue-pf");
                SKColor pf1 = FaceOf(bitmap, KeyOf(plus, "PF1"));
                SKColor pf12 = FaceOf(bitmap, KeyOf(plus, "PF12"));
                SKColor pf13 = FaceOf(bitmap, KeyOf(plus, "PF13"));
                SKColor help = FaceOf(bitmap, KeyOf(plus, "Help"));
                Assert.True(pf1.Blue > pf1.Red + 30, "PF1 is " + pf1 + ", not blue");
                Assert.True(pf12.Blue > pf12.Red + 30, "PF12 is " + pf12 + ", not blue");
                Assert.True(RenderedScreenshot.ApproximatelyEqual(pf13, help, 6), "PF13 " + pf13 + " is not the grey of Help " + help);
            }
            finally
            {
                manager.SetKb3270PlusPfKeysBlue(false, persist: false);
            }

            SKBitmap grey = Render(new DescribedKeyboardView { Description = plus }, "keyboard-KB3270PLUS");
            Assert.True(RenderedScreenshot.ApproximatelyEqual(FaceOf(grey, KeyOf(plus, "PF1")), FaceOf(grey, KeyOf(plus, "Help")), 6));
        }

        /// <summary>
        /// The choice is made in Preferences and is kept in the preferences file.
        /// </summary>
        [AvaloniaFact]
        public void ThePreferencesWindowSetsAndSavesThePfKeyColour()
        {
            var manager = RetroTerm.Desktop.Themes.ThemeManager.Instance;
            string file = Path.Combine(Path.GetTempPath(), "retroterm-pfcolour-" + System.Guid.NewGuid().ToString("N") + ".txt");
            RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = file;
            try
            {
                manager.SetKb3270PlusPfKeysBlue(false, persist: false);
                var (window, view) = SettingsTabHost.Open();
                var combo = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.ComboBox>(view, "Kb3270PlusPfColourCombo")!;
                Assert.Equal(0, combo.SelectedIndex);

                // Nothing applies until Save (UI style guide section 4).
                combo.SelectedIndex = 1;
                Assert.False(manager.Kb3270PlusPfKeysBlue);
                Assert.True(view.Save());
                Assert.True(manager.Kb3270PlusPfKeysBlue);
                window.Close();

                // Read back from the file: the saved value comes back.
                manager.SetKb3270PlusPfKeysBlue(false, persist: false);
                manager.LoadPreferencesForTesting();
                Assert.True(manager.Kb3270PlusPfKeysBlue);
            }
            finally
            {
                manager.SetKb3270PlusPfKeysBlue(false, persist: false);
                RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        // A key found by what it presses (the 3278 has two arrow keys with the same legend, so a
        // legend does not always name one key).
        private static KeyCap KeyPressing(KeyboardDescription description, string press)
        {
            for (int i = 0; i < description.Keys.Count; i++)
            {
                if (description.Keys[i].Press == press)
                {
                    return description.Keys[i];
                }
            }

            throw new Xunit.Sdk.XunitException("no key pressing " + press);
        }

        private static void AssertFace(SKBitmap bitmap, KeyCap cap, KeyColourGroup group, string what)
        {
            var expected = ((global::Avalonia.Media.ISolidColorBrush)DescribedKeyboardView.GuideBrush(group)).Color;
            SKColor face = FaceOf(bitmap, cap);
            Assert.True(
                RenderedScreenshot.ApproximatelyEqual(face, new SKColor(expected.R, expected.G, expected.B), 6),
                what + " is " + face + ", not the " + group + " colour " + expected);
        }

        /// <summary>
        /// The Colour guide (Ronny, 1 December 2026) colours keys by what they do: a PF key light
        /// blue, a host key amber, Enter green, Reset and Insert teal, a cursor key grey, a letter
        /// off-white, on both IBM keyboards. Writes keyboard-IBM3278-colour-guide.png and
        /// keyboard-KB3270PLUS-colour-guide.png.
        /// </summary>
        [AvaloniaTheory]
        [InlineData("IBM3278")]
        [InlineData("KB3270PLUS")]
        public void TheColourGuideColoursEachKeyByWhatItDoes(string id)
        {
            RetroTerm.Desktop.Themes.ThemeManager.Instance.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
            KeyboardDescription description = Ibm3270Keyboards.Find(id)!;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = description }, "keyboard-" + id + "-colour-guide");

            AssertFace(bitmap, KeyOf(description, "PF13"), KeyColourGroup.ProgramFunction, "PF13");
            AssertFace(bitmap, KeyPressing(description, "ENTER"), KeyColourGroup.Enter, "Enter");
            AssertFace(bitmap, KeyPressing(description, "RESET"), KeyColourGroup.Editing, "Reset");
            AssertFace(bitmap, KeyPressing(description, "INSERT"), KeyColourGroup.Editing, "Insert");
            AssertFace(bitmap, KeyPressing(description, "LEFT"), KeyColourGroup.Cursor, "cursor left");
            AssertFace(bitmap, KeyOf(description, "Q"), KeyColourGroup.Typing, "Q");

            // Clear is its own key on the KB 3270 Plus; on the 3278 it is the Alt function of
            // Cursor Select, so the host key checked there is ATTN.
            KeyCap host = id == "KB3270PLUS" ? KeyPressing(description, "CLEAR") : KeyPressing(description, "ATTN");
            AssertFace(bitmap, host, KeyColourGroup.Host, host.Legend);
        }

        /// <summary>
        /// The IBM original style keeps today's colours: the 3278 PF13 key charcoal, the KB 3270
        /// Plus Clear and Enter the grey of Help.
        /// </summary>
        [AvaloniaFact]
        public void TheIbmOriginalStyleKeepsTheRealKeyboardsColours()
        {
            KeyboardDescription ibm3278 = Ibm3270Keyboards.Ibm3278;
            SKBitmap bitmap = Render(new DescribedKeyboardView { Description = ibm3278 }, "keyboard-IBM3278");
            SKColor pf13 = FaceOf(bitmap, KeyOf(ibm3278, "PF13"));
            Assert.True((pf13.Red + pf13.Green + pf13.Blue) / 3 < 90, "PF13 is " + pf13 + ", not charcoal");

            KeyboardDescription plus = Ibm3270Keyboards.Kb3270Plus;
            SKBitmap plusBitmap = Render(new DescribedKeyboardView { Description = plus }, "keyboard-KB3270PLUS");
            Assert.True(RenderedScreenshot.ApproximatelyEqual(FaceOf(plusBitmap, KeyOf(plus, "Clear")), FaceOf(plusBitmap, KeyOf(plus, "Help")), 6));
            Assert.True(RenderedScreenshot.ApproximatelyEqual(FaceOf(plusBitmap, KeyOf(plus, "Enter")), FaceOf(plusBitmap, KeyOf(plus, "Help")), 6));
        }

        /// <summary>
        /// Every Colour guide face keeps its legend readable: dark ink on every face except the
        /// unused keys, which keep light ink on a dark face, at a contrast of at least 4.5 to 1
        /// (the WCAG figure for normal text).
        /// </summary>
        [AvaloniaFact]
        public void EveryColourGuideFaceKeepsItsLegendReadable()
        {
            var groups = (KeyColourGroup[])System.Enum.GetValues(typeof(KeyColourGroup));
            double dark = Relative(0x1A, 0x1A, 0x1A);
            double light = Relative(0xDD, 0xDD, 0xDD);
            for (int i = 0; i < groups.Length; i++)
            {
                var face = ((global::Avalonia.Media.ISolidColorBrush)DescribedKeyboardView.GuideBrush(groups[i])).Color;
                double faceL = Relative(face.R, face.G, face.B);
                double ratio = groups[i] == KeyColourGroup.Unused
                    ? (light + 0.05) / (faceL + 0.05)
                    : (faceL + 0.05) / (dark + 0.05);
                Assert.True(ratio >= 4.5, groups[i] + " contrast " + ratio.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        // WCAG relative luminance of an sRGB colour.
        private static double Relative(byte r, byte g, byte b)
        {
            return (0.2126 * Linear(r)) + (0.7152 * Linear(g)) + (0.0722 * Linear(b));
        }

        private static double Linear(byte v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        /// <summary>
        /// The keyboard window shows the colour legend only in the Colour guide, and its style
        /// dropdown sets and saves the preference (a temporary preferences file, never the
        /// user's). Writes keyboard-window-colour-guide.png and keyboard-window-ibm-original.png.
        /// </summary>
        [AvaloniaFact]
        public void TheKeyboardWindowShowsTheLegendOnlyInTheColourGuide()
        {
            var manager = RetroTerm.Desktop.Themes.ThemeManager.Instance;
            string file = Path.Combine(Path.GetTempPath(), "retroterm-kbcolours-" + System.Guid.NewGuid().ToString("N") + ".txt");
            RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = file;
            var window = new RetroTerm.Desktop.Views.VirtualKeyboardWindow();
            try
            {
                manager.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
                // Shown first: a window given its keyboard before it is shown keeps the XAML's
                // 900 px width in the headless platform and the capture cuts the keyboard off.
                window.Show();
                window.ShowKeyboardsFor(new[] { Ibm3270Keyboards.Ibm3278, Ibm3270Keyboards.Kb3270Plus }, isTdv: false);
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var choice = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.ComboBox>(window, "ColourStyleChoice")!;
                Assert.Equal(0, choice.SelectedIndex);
                Assert.True(window.ColourLegendStrip!.IsVisible);
                Assert.Equal(7, window.ColourLegendStrip.Children.Count);

                // The legend wraps inside the keyboard's width rather than widening the window.
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var drawn = global::Avalonia.Controls.ControlExtensions.FindControl<DescribedKeyboardView>(window, "DescribedKeyboard")!;
                Assert.True(window.ColourLegendStrip.Bounds.Width <= drawn.Bounds.Width + 1,
                    "legend " + window.ColourLegendStrip.Bounds.Width + " wider than keyboard " + drawn.Bounds.Width);
                RenderedScreenshot.CaptureWindow(window, "keyboard-window-colour-guide")?.Dispose();

                choice.SelectedIndex = 1;
                global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(IbmKeyboardColourStyle.IbmOriginal, manager.IbmKeyboardColourStyle);
                Assert.False(window.ColourLegendStrip.IsVisible);
                RenderedScreenshot.CaptureWindow(window, "keyboard-window-ibm-original")?.Dispose();

                // A change made elsewhere (Preferences) shows here at once.
                manager.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
                Assert.True(window.ColourLegendStrip.IsVisible);
                Assert.Equal(0, choice.SelectedIndex);

                // The dropdown's choice was saved: read back from the file.
                manager.LoadPreferencesForTesting();
                Assert.Equal(IbmKeyboardColourStyle.IbmOriginal, manager.IbmKeyboardColourStyle);
            }
            finally
            {
                window.AllowClose = true;
                window.Close();
                RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        /// <summary>
        /// The style is chosen in Preferences too, and kept in the preferences file (a temporary
        /// one, never the user's).
        /// </summary>
        [AvaloniaFact]
        public void ThePreferencesWindowSetsAndSavesTheKeyboardColourStyle()
        {
            var manager = RetroTerm.Desktop.Themes.ThemeManager.Instance;
            string file = Path.Combine(Path.GetTempPath(), "retroterm-kbstyle-" + System.Guid.NewGuid().ToString("N") + ".txt");
            RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = file;
            try
            {
                manager.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
                var (window, view) = SettingsTabHost.Open();
                var combo = global::Avalonia.Controls.ControlExtensions.FindControl<global::Avalonia.Controls.ComboBox>(view, "IbmKeyboardColoursCombo")!;
                Assert.Equal(0, combo.SelectedIndex);

                combo.SelectedIndex = 1;
                Assert.Equal(IbmKeyboardColourStyle.ColourGuide, manager.IbmKeyboardColourStyle);
                Assert.True(view.Save());
                Assert.Equal(IbmKeyboardColourStyle.IbmOriginal, manager.IbmKeyboardColourStyle);
                window.Close();

                manager.SetIbmKeyboardColourStyle(IbmKeyboardColourStyle.ColourGuide, persist: false);
                manager.LoadPreferencesForTesting();
                Assert.Equal(IbmKeyboardColourStyle.IbmOriginal, manager.IbmKeyboardColourStyle);
            }
            finally
            {
                RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        private static SKBitmap Render(DescribedKeyboardView view, string saveAs)
        {
            view.Measure(new Size(4000, 4000));
            var size = view.DesiredSize;
            view.Arrange(new Rect(size));

            using var target = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
            target.Render(view);

            byte[] png;
            using (var stream = new MemoryStream())
            {
                target.Save(stream, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                png = stream.ToArray();
            }

            var folder = RenderedScreenshot.ImagesFolder;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, saveAs + ".png"), png);
            return SKBitmap.Decode(png);
        }
    }
}
