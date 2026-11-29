//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// The font per connection (Ronny, 29 November 2026), through the real render chain: each
    /// terminal draws in the font it was given, a switch on an open tab takes effect at once, a
    /// 3270's line 25 is IBM's dots in either font, and the shapes a host loaded survive a switch
    /// both ways. Each picture is saved in <c>images\rendered\</c> as <c>font-*.png</c>.
    /// </summary>
    [Collection("Avalonia")]
    public class FontPerConnectionRenderTests
    {
        [AvaloniaFact]
        public void EachTerminalDrawsInItsDefaultFontWhenNothingWasChosen()
        {
            // TrueType for a 3270 and a VT100; the TDV 2200 and 2215 keep their ROM fonts.
            Assert.IsType<SystemFontRenderer>(new Ibm3270Emulator(2).CreateFontRenderer());
            Assert.False(((SystemFontRenderer)new Ibm3270Emulator(2).CreateFontRenderer()).DrawsIbm3191);
            Assert.IsType<SystemFontRenderer>(EmulatorFactory.CreateEmulator("VT100").CreateFontRenderer());
            Assert.IsType<BitmapFontRenderer>(EmulatorFactory.CreateEmulator("TDV2200", 80, 25).CreateFontRenderer());
            Assert.IsType<BitmapFontRenderer>(EmulatorFactory.CreateEmulator("TDV2215", 80, 25).CreateFontRenderer());
        }

        [AvaloniaFact]
        public void A3270InTheIbm3191FontHasTheRomsCellAndInTrueTypeTheSystemFontsCell()
        {
            var emulator = new Ibm3270Emulator(2);
            emulator.FontName = TerminalFontChoices.Ibm3191;
            using RenderedScreenshot rom = RenderedScreenshot.Capture(emulator, "font-3270-ibm3191-cell");
            Assert.Equal(Ibm3191Glyphs.CellWidth, rom.CellWidth);
            Assert.Equal(Ibm3191Glyphs.CellHeight, rom.CellHeight);

            emulator.FontName = TerminalFontChoices.TrueType;
            using RenderedScreenshot trueType = RenderedScreenshot.Capture(emulator, "font-3270-truetype-cell");
            Assert.NotEqual(Ibm3191Glyphs.CellWidth, trueType.CellWidth);
        }

        [AvaloniaFact]
        public void Line25OfA3270IsIbmsDotsInBothFonts()
        {
            // The renderer's own switch, for both fonts: line 25's pictures from the 3191 ROM.
            var emulator = new Ibm3270Emulator(2);
            var trueType = (SystemFontRenderer)emulator.CreateFontRenderer();
            Assert.True(trueType.DrawsIbmLine25Dots);
            emulator.FontName = TerminalFontChoices.Ibm3191;
            var rom = (SystemFontRenderer)emulator.CreateFontRenderer();
            Assert.True(rom.DrawsIbmLine25Dots);

            // And not on a terminal that has no line 25 of IBM's.
            Assert.False(((SystemFontRenderer)EmulatorFactory.CreateEmulator("VT100").CreateFontRenderer()).DrawsIbmLine25Dots);
        }

        [AvaloniaFact]
        public void AProgrammedSymbolSurvivesAFontSwitchBothWays()
        {
            // The symbol of Ibm3270PartitionScreenTests: top half red, bottom half green, loaded by
            // the host into the emulator's own store. The font is switched TrueType -> IBM 3191 ->
            // TrueType, and every time the cells still draw the loaded dots in the loaded colours.
            var emulator = new Ibm3270Emulator(2);
            emulator.ProcessData(Ibm3270PartitionScreenTests.LoadPs(0x42, 0xC1, 0xF2, top: true));
            emulator.ProcessData(Ibm3270PartitionScreenTests.LoadPs(0x42, 0xC1, 0xF4, top: false));
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0xD1,
                Order3270.SetAttribute, 0x43, 0x42, 0xC1, 0xC1, 0xC1,
            });

            AssertTheSymbolIsDrawn(emulator, "font-ps-truetype-before");
            emulator.FontName = TerminalFontChoices.Ibm3191;
            AssertTheSymbolIsDrawn(emulator, "font-ps-ibm3191");
            emulator.FontName = TerminalFontChoices.TrueType;
            AssertTheSymbolIsDrawn(emulator, "font-ps-truetype-after");
        }

        [AvaloniaFact]
        public void EveryTrueTypeRendererIsHandedTheEmulatorsOwnShapeStores()
        {
            // The downloaded set (VT DECDLD) and the programmed symbols live in the emulator; each
            // renderer built for a font gets the SAME stores, never a copy, so whatever the host
            // loaded before a switch is there after it. A TDV 2200 switched ROM -> TrueType -> ROM
            // -> TrueType gets its emulator's store both times.
            // Measured 29 November 2026: the TDV emulators take no downloaded set at all (a DECDLD
            // sent to a TDV 2200 loads nothing, and no TDV code reads one), so on a TDV the store
            // is empty; the 3270's programmed symbols are the shapes a switch can really meet, and
            // AProgrammedSymbolSurvivesAFontSwitchBothWays draws them.
            var emulator = EmulatorFactory.CreateEmulator("TDV2200", 20, 4, 100);
            SoftFont store = emulator.SoftFont;
            Assert.IsType<BitmapFontRenderer>(emulator.CreateFontRenderer());
            emulator.FontName = TerminalFontChoices.TrueType;
            Assert.Same(store, ((SystemFontRenderer)emulator.CreateFontRenderer()).SoftFont);
            emulator.FontName = TerminalFontChoices.Tdv2200Rom;
            Assert.IsType<BitmapFontRenderer>(emulator.CreateFontRenderer());
            emulator.FontName = TerminalFontChoices.TrueType;
            Assert.Same(store, ((SystemFontRenderer)emulator.CreateFontRenderer()).SoftFont);

            var ibm = new Ibm3270Emulator(2);
            Assert.Same(ibm.DotSymbols, ((SystemFontRenderer)ibm.CreateFontRenderer()).DotSymbols);
            ibm.FontName = TerminalFontChoices.Ibm3191;
            Assert.Same(ibm.DotSymbols, ((SystemFontRenderer)ibm.CreateFontRenderer()).DotSymbols);
        }

        [AvaloniaFact]
        public void ChangingTheFontOnAnOpenTabRedrawsItAtOnce()
        {
            // The canvas a tab shows: the font is set on the emulator (as the window's Font menu,
            // CONNECT and the FONT command do), and the canvas's renderer is rebuilt in that call.
            var emulator = new Ibm3270Emulator(2);
            var canvas = new TerminalCanvas();
            canvas.SetEmulator(emulator);
            TerminalRenderer renderer = canvas.GetRenderer()!;
            Assert.Equal(TerminalFontChoices.TrueType, emulator.Font);
            Assert.False(((SystemFontRenderer)renderer.FontRenderer).DrawsIbm3191);

            emulator.FontName = TerminalFontChoices.Ibm3191;
            Assert.Same(renderer, canvas.GetRenderer());
            Assert.True(((SystemFontRenderer)renderer.FontRenderer).DrawsIbm3191);
            Assert.Equal(Ibm3191Glyphs.CellWidth, renderer.GetCharWidth());

            emulator.FontName = null;
            Assert.False(((SystemFontRenderer)renderer.FontRenderer).DrawsIbm3191);
        }

        [AvaloniaFact]
        public void ATdvTabSwitchedToTrueTypeAndBackDrawsTheBitmapFontAgain()
        {
            var emulator = EmulatorFactory.CreateEmulator("TDV2215", 80, 25);
            var canvas = new TerminalCanvas();
            canvas.SetEmulator(emulator);
            TerminalRenderer renderer = canvas.GetRenderer()!;
            Assert.IsType<BitmapFontRenderer>(renderer.FontRenderer);
            emulator.FontName = TerminalFontChoices.TrueType;
            Assert.IsType<SystemFontRenderer>(renderer.FontRenderer);
            emulator.FontName = TerminalFontChoices.Tdv2215Rom;
            Assert.IsType<BitmapFontRenderer>(renderer.FontRenderer);
        }

        [AvaloniaTheory]
        [InlineData("IBM-3278-2", TerminalFontChoices.TrueType)]
        [InlineData("IBM-3278-2", TerminalFontChoices.Ibm3191)]
        [InlineData("TDV2200", TerminalFontChoices.Tdv2200Rom)]
        [InlineData("TDV2200", TerminalFontChoices.TrueType)]
        [InlineData("TDV2215", TerminalFontChoices.Tdv2215Rom)]
        [InlineData("TDV2215", TerminalFontChoices.TrueType)]
        [InlineData("VT100", TerminalFontChoices.TrueType)]
        [InlineData("TDV1200", TerminalFontChoices.TrueType)]
        public void EachTerminalTypeIsDrawnInEachOfItsFonts(string terminal, string font)
        {
            // The pictures of the comparison page: the same text in every font a terminal offers,
            // saved as font-compare-<terminal>-<font>.png. A 3270 shows its line 25 (connected,
            // the keyboard free) so the line-25 symbols can be compared between the two fonts.
            Assert.Contains(font, TerminalFontChoices.Offered(terminal));
            TerminalEmulatorBase emulator;
            if (terminal.StartsWith("IBM-", StringComparison.Ordinal))
            {
                var ibm = new Ibm3270Emulator(2);
                ibm.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
                var data = new System.Collections.Generic.List<byte> { Command3270.EraseWrite, 0x02 };
                AddText(data, 0, "RetroTerm 3270  ABCDEFGHIJKLMNOPQRSTUVWXYZ");
                AddText(data, 80, "abcdefghijklmnopqrstuvwxyz 0123456789 .,:;!?()<>+-*/=");
                AddText(data, 160, "READY  LOGON TSO   æøå ÆØÅ");
                ibm.ProcessData(data.ToArray());
                emulator = ibm;
            }
            else
            {
                emulator = EmulatorFactory.CreateEmulator(terminal, 80, terminal.StartsWith("TDV", StringComparison.Ordinal) ? 25 : 24);
                emulator.ProcessData(Encoding.ASCII.GetBytes(
                    "RetroTerm " + terminal + "  ABCDEFGHIJKLMNOPQRSTUVWXYZ\r\nabcdefghijklmnopqrstuvwxyz 0123456789 .,:;!?()<>+-*/=\r\n@SINTRAN III  {|}[\\]~\r\n"));
            }

            emulator.FontName = font;
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator,
                "font-compare-" + terminal.ToLowerInvariant() + "-" + font.Replace(" ", "-", StringComparison.Ordinal).ToLowerInvariant());
            Assert.True(shot.CellHasInk(0, 2), "nothing drawn at row 0 (column 2, clear of the cursor): " + shot.SavedPath);
            Assert.True(shot.CellHasInk(1, 0), "nothing drawn at row 1: " + shot.SavedPath);
        }

        [AvaloniaFact]
        public void Line25InTrueTypeKeepsEveryDotOfTheBoxed4AndTheA()
        {
            // In TrueType the cell is narrower than the ROM's 9 dots, so a dot is a fraction of a
            // pixel wide. Until 29 November 2026 such dots were drawn with fractional edges and
            // some lit no pixel: the boxed 4 lost its upright and the A its sides. Now every lit
            // ROM dot must light the pixel in the middle of its whole-pixel rectangle.
            var emulator = new Ibm3270Emulator(2);
            emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
            emulator.FontName = TerminalFontChoices.TrueType;
            emulator.Refresh();
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "font-3270-truetype-line25-dots");
            Assert.True(shot.CellWidth < Ibm3191Glyphs.CellWidth, "the TrueType cell is not narrower than 9 dots, this test checks nothing: " + shot.CellWidth);

            OiaPicture[] pictures = { OiaPicture.Ready4, OiaPicture.OnlineA };
            for (int p = 0; p < pictures.Length; p++)
            {
                int column = -1;
                for (int c = 0; c < 80; c++)
                {
                    if (OiaPictures.FromCharacterSet(emulator.Buffer.GetCell(emulator.StatusRow, c).CharacterSet) == pictures[p])
                    {
                        column = c;
                        break;
                    }
                }

                Assert.True(column >= 0, pictures[p] + " is not on line 25: [" + emulator.DrawnStatusLine + "]");
                Ibm3191Glyph glyph = Ibm3191Glyphs.ByCode((byte)Ibm3191Glyphs.PictureCode(pictures[p]))!;
                double dotWidth = shot.CellWidth / Ibm3191Glyphs.CellWidth;
                double dotHeight = shot.CellHeight / Ibm3191Glyphs.CellHeight;
                double x = column * shot.CellWidth;
                double y = emulator.StatusRow * shot.CellHeight;
                var missing = new StringBuilder();
                for (int r = 1; r < Ibm3191Glyphs.CellHeight; r++)
                {
                    for (int c = 0; c < Ibm3191Glyphs.CellWidth; c++)
                    {
                        if (!glyph.IsLit(r, c))
                        {
                            continue;
                        }

                        double left = Math.Round(x + (c * dotWidth));
                        double right = Math.Max(left + 1, Math.Round(x + ((c + 1) * dotWidth)));
                        double top = Math.Round(y + (r * dotHeight));
                        double bottom = Math.Max(top + 1, Math.Round(y + ((r + 1) * dotHeight)));
                        SKColor pixel = shot.PixelAt((int)((left + right) / 2), (int)((top + bottom) / 2));
                        if (Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue)) <= 80)
                        {
                            missing.Append(' ').Append(c).Append(',').Append(r);
                        }
                    }
                }

                Assert.True(missing.Length == 0, pictures[p] + " at column " + column + " lost dots" + missing + " (" + shot.SavedPath + ")");
            }
        }

        [AvaloniaFact]
        public void TheIbm3191FontIsScaledByWholePixelsAndTrueTypeFillsTheWindow()
        {
            // Ronny, 29 November 2026: in the app the IBM dots looked unevenly scaled, because a
            // window 1700 by 1000 fitted the 720 by 400 screen at 2.36, making some dots 2 pixels
            // wide and others 3. The dot font now takes the largest whole number that fits (2);
            // TrueType still fills the window.
            Assert.Equal(2.0, ScaleIn(TerminalFontChoices.Ibm3191, 1700, 1000));
            double trueType = ScaleIn(TerminalFontChoices.TrueType, 1700, 1000);
            Assert.NotEqual(Math.Floor(trueType), trueType);

            // A window smaller than the screen still draws it, one pixel per dot.
            Assert.Equal(1.0, ScaleIn(TerminalFontChoices.Ibm3191, 500, 300));
        }

        private static double ScaleIn(string font, double width, double height)
        {
            var emulator = new Ibm3270Emulator(2);
            emulator.FontName = font;
            var canvas = new TerminalCanvas();
            canvas.SetEmulator(emulator);
            var size = new global::Avalonia.Size(width, height);
            canvas.Measure(size);
            canvas.Arrange(new global::Avalonia.Rect(size));
            using var target = new global::Avalonia.Media.Imaging.RenderTargetBitmap(new global::Avalonia.PixelSize((int)width, (int)height), new global::Avalonia.Vector(96, 96));
            target.Render(canvas);
            var field = typeof(TerminalCanvas).GetField("_scale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            return (double)field.GetValue(canvas)!;
        }

        // EBCDIC text at a buffer address: SBA, then each character in code page 037.
        private static void AddText(System.Collections.Generic.List<byte> data, int address, string text)
        {
            data.Add(Order3270.SetBufferAddress);
            data.Add(Address12(address >> 6));
            data.Add(Address12(address & 0x3F));
            for (int i = 0; i < text.Length; i++)
            {
                Assert.True(CodePage.Cp037.TryFromUnicode(text[i], out byte b), "not in code page 037: " + text[i]);
                data.Add(b);
            }
        }

        // The 12-bit address code of six bits (GA23-0059-4, Figure D-1).
        private static byte Address12(int sixBits)
        {
            ReadOnlySpan<byte> codes = new byte[]
            {
                0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
                0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
                0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
                0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
            };
            return codes[sixBits];
        }

        private static void AssertTheSymbolIsDrawn(Ibm3270Emulator emulator, string name)
        {
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, name);
            var red = new SKColor(0xFF, 0x00, 0x00);
            var green = new SKColor(0x32, 0xCD, 0x32);
            SKColor top = shot.PixelAt((int)(17.5 * shot.CellWidth), (int)(0.25 * shot.CellHeight));
            SKColor bottom = shot.PixelAt((int)(17.5 * shot.CellWidth), (int)(0.75 * shot.CellHeight));
            Assert.True(RenderedScreenshot.ApproximatelyEqual(top, red, 24), name + " top half " + top + " " + shot.SavedPath);
            Assert.True(RenderedScreenshot.ApproximatelyEqual(bottom, green, 24), name + " bottom half " + bottom + " " + shot.SavedPath);
        }
    }
}
