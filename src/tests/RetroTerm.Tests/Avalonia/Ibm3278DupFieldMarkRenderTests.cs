//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Configuration;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The DUP and Field Mark control codes as a 3278 DRAWS them, in both 3270 fonts.
/// </summary>
/// <remarks>
/// GA27-2837-9 fig. 10-1 note 2 (p. 10-2): "The DUP and FM control characters are respectively
/// displayed as" an asterisk and a semicolon with a bar over each "in dual-case mode". The page
/// image shows the bar above the character with a dark gap between. GA23-0059-4 p. 4-10 names
/// them "overscore asterisk" and "overscore semicolon". The test screen is one green field
/// holding DUP, FM, a plain * and a plain ; in columns 1 to 4, so each picture can be compared
/// with the plain character beside it. The pictures are written as ibm3278-dup-fm-truetype.png
/// and ibm3278-dup-fm-ibm-3191.png in the rendered images folder, to be looked at.
/// </remarks>
[Collection("Avalonia")]
public class Ibm3278DupFieldMarkRenderTests
{
    private const int Row = 0;
    private const int DupColumn = 1;
    private const int FieldMarkColumn = 2;
    private const int AsteriskColumn = 3;
    private const int SemicolonColumn = 4;

    private static readonly SKColor Green = new SKColor(0x32, 0xCD, 0x32);

    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void DupIsAnAsteriskWithABarAboveIt(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);
        AssertBarAbove(bitmap, left, cellWidth, cellHeight, DupColumn, AsteriskColumn, font + ", DUP");
    }

    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void FieldMarkIsASemicolonWithABarAboveIt(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);
        AssertBarAbove(bitmap, left, cellWidth, cellHeight, FieldMarkColumn, SemicolonColumn, font + ", FM");
    }

    [AvaloniaTheory]
    [InlineData(DupColumn, AsteriskColumn, "DUP")]
    [InlineData(FieldMarkColumn, SemicolonColumn, "FM")]
    public void InTheSystemFontTheBarHasADarkRowAboveItInsideTheCell(int pictureColumn, int plainColumn, string what)
    {
        // Ronny, 30 November 2026: with the system font the DUP bar sat on the cell's top pixel
        // row, because the font's asterisk is high, so it touched the row above. The asterisk is
        // now drawn smaller and lower (GA27-2837-9 fig. 10-1). Field Mark gets the same check.
        using SKBitmap bitmap = Render(TerminalFontChoices.TrueType, out double cellWidth, out double cellHeight, out int left);
        int x0 = left + (int)System.Math.Ceiling(pictureColumn * cellWidth);
        int x1 = left + (int)System.Math.Floor((pictureColumn + 1) * cellWidth);
        int px0 = left + (int)System.Math.Ceiling(plainColumn * cellWidth);
        int px1 = left + (int)System.Math.Floor((plainColumn + 1) * cellWidth);
        int y0 = (int)System.Math.Ceiling(Row * cellHeight);
        int y1 = (int)System.Math.Floor((Row + 1) * cellHeight);

        int barTop = TopInkRow(bitmap, x0, x1, y0, y1);
        Assert.True(barTop > y0, what + ": the bar is on the cell's top pixel row " + y0);

        // The bar and the gap under it, then the character: never taller than the plain one.
        int y = barTop;
        while (y < y1 && GreenInRow(bitmap, x0, x1, y) > 0)
        {
            y++;
        }

        int characterTop = TopInkRow(bitmap, x0, x1, y, y1);
        Assert.True(characterTop > y, what + ": no gap between the bar and the character");
        // Heights count every lit pixel, the smoothed edge included: the plain asterisk is mostly
        // smoothed pixels, so counting full green only gave it two rows.
        int characterHeight = LitBottomRow(bitmap, x0, x1, characterTop, y1) - LitTopRow(bitmap, x0, x1, y, y1) + 1;
        int plainTop = LitTopRow(bitmap, px0, px1, y0, y1);
        int plainHeight = LitBottomRow(bitmap, px0, px1, plainTop, y1) - plainTop + 1;
        Assert.True(characterHeight <= plainHeight, what + ": the character under the bar is " + characterHeight
            + " rows, taller than the plain one's " + plainHeight);
    }

    private static int LitTopRow(SKBitmap bitmap, int x0, int x1, int y0, int y1)
    {
        for (int y = y0; y < y1; y++)
        {
            if (RowIsLit(bitmap, x0, x1, y))
            {
                return y;
            }
        }

        return -1;
    }

    private static int LitBottomRow(SKBitmap bitmap, int x0, int x1, int y0, int y1)
    {
        for (int y = y1 - 1; y >= y0; y--)
        {
            if (RowIsLit(bitmap, x0, x1, y))
            {
                return y;
            }
        }

        return -1;
    }

    // Any pixel with some green in it: ink, or the smoothed edge of ink, on the black screen.
    private static bool RowIsLit(SKBitmap bitmap, int x0, int x1, int y)
    {
        for (int x = x0; x < x1; x++)
        {
            if (bitmap.GetPixel(x, y).Green > 40)
            {
                return true;
            }
        }

        return false;
    }

    // The picture's top ink row is above the plain character's top, it is a bar (a run of green
    // at least half the plain character's width), and a dark row separates it from the character.
    private static void AssertBarAbove(SKBitmap bitmap, int left, double cellWidth, double cellHeight,
        int pictureColumn, int plainColumn, string what)
    {
        int x0 = left + (int)System.Math.Ceiling(pictureColumn * cellWidth);
        int x1 = left + (int)System.Math.Floor((pictureColumn + 1) * cellWidth);
        int px0 = left + (int)System.Math.Ceiling(plainColumn * cellWidth);
        int px1 = left + (int)System.Math.Floor((plainColumn + 1) * cellWidth);
        int y0 = (int)System.Math.Ceiling(Row * cellHeight);
        int y1 = (int)System.Math.Floor((Row + 1) * cellHeight);

        int pictureTop = TopInkRow(bitmap, x0, x1, y0, y1);
        int plainTop = TopInkRow(bitmap, px0, px1, y0, y1);
        Assert.True(pictureTop >= 0, what + ": the cell is empty");
        Assert.True(plainTop >= 0, what + ": the plain character beside it is empty");
        Assert.True(pictureTop < plainTop, what + ": nothing above the character (top ink row " + pictureTop + ", plain " + plainTop + ")");

        int plainWidth = InkWidth(bitmap, px0, px1, y0, y1);
        int bar = GreenInRow(bitmap, x0, x1, pictureTop);
        Assert.True(bar * 2 >= plainWidth, what + ": the top row is " + bar + " pixels wide, not a bar over a " + plainWidth + "-pixel character");

        // Below the bar (it may be more than one row thick), a dark row before the character.
        int y = pictureTop;
        while (y < y1 && GreenInRow(bitmap, x0, x1, y) > 0)
        {
            y++;
        }

        Assert.True(y < y1 && GreenInRow(bitmap, x0, x1, y) == 0, what + ": no gap under the bar");
        Assert.True(TopInkRow(bitmap, x0, x1, y, y1) > y, what + ": no character under the bar");
    }

    private static int TopInkRow(SKBitmap bitmap, int x0, int x1, int y0, int y1)
    {
        for (int y = y0; y < y1; y++)
        {
            if (GreenInRow(bitmap, x0, x1, y) > 0)
            {
                return y;
            }
        }

        return -1;
    }

    // The width from the leftmost to the rightmost green pixel anywhere in the cell.
    private static int InkWidth(SKBitmap bitmap, int x0, int x1, int y0, int y1)
    {
        int first = int.MaxValue;
        int last = -1;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                if (RenderedScreenshot.ApproximatelyEqual(bitmap.GetPixel(x, y), Green, 90))
                {
                    if (x < first)
                    {
                        first = x;
                    }

                    if (x > last)
                    {
                        last = x;
                    }
                }
            }
        }

        return last < 0 ? 0 : last - first + 1;
    }

    private static int GreenInRow(SKBitmap bitmap, int x0, int x1, int y)
    {
        int green = 0;
        for (int x = x0; x < x1; x++)
        {
            if (RenderedScreenshot.ApproximatelyEqual(bitmap.GetPixel(x, y), Green, 90))
            {
                green++;
            }
        }

        return green;
    }

    // Renders the test screen in the font, IBM 3279 bright scheme, and saves the picture.
    private static SKBitmap Render(string font, out double cellWidth, out double cellHeight, out int left)
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Ibm3279;
        var emulator = new Ibm3270Emulator();
        emulator.FontName = font;
        emulator.ChooseColourScheme(scheme, null);
        emulator.RepaintInColourScheme();

        // A green unprotected field (SFE: field attribute X'C0' X'40', colour X'42' X'F4';
        // GA23-0059-4 p. 4-9, 4-15), then DUP X'1C', FM X'1E', * X'5C' and ; X'5E' (code page 037).
        var bytes = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Ibm3270ColourSchemeTests.Address(bytes, Row, 0);
        bytes.Add(Order3270.StartFieldExtended);
        bytes.Add(2);
        bytes.Add(0xC0);
        bytes.Add(0x40);
        bytes.Add(0x42);
        bytes.Add(0xF4);
        bytes.Add(FormatControl.Dup);
        bytes.Add(FormatControl.FieldMark);
        bytes.Add(0x5C);
        bytes.Add(0x5E);
        emulator.ProcessData(bytes.ToArray());

        var (fg, bg) = Ibm3270ColourSchemes.ScreenColours(scheme, null);
        return Ibm3270ColourSchemeTests.RenderWide(emulator, fg, bg,
            "ibm3278-dup-fm-" + font.Replace(' ', '-').ToLowerInvariant(), out cellWidth, out cellHeight, out left);
    }
}
