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
/// The 3270 underscore highlight (extended highlighting X'41' X'F4', GA23-0059-4 p. 4-18) as it
/// is DRAWN, in both 3270 fonts: a bar under every letter of an underscored field, what an empty
/// underscored field shows, and that a non-display field with the same attributes shows nothing.
/// </summary>
/// <remarks>
/// Every field here is green (X'42' X'F4'), so the bar and the letters are the IBM 3279 bright
/// scheme's green #32CD32 and can be told from the black ground pixel by pixel. The pictures are
/// written as ibm3270-underscore-truetype.png and ibm3270-underscore-ibm-3191.png in the rendered
/// images folder, to be looked at.
/// </remarks>
[Collection("Avalonia")]
public class Ibm3270UnderscoreRenderTests
{
    // The rows the test screen uses, and the ten columns each field's content takes (1 to 10;
    // the field attribute sits in column 0).
    private const int LettersRow = 0;
    private const int BlanksRow = 2;
    private const int NullsRow = 4;
    private const int NonDisplayRow = 6;
    private const int ProtectedNullsRow = 8;
    private const int FirstColumn = 1;
    private const int ContentColumns = 10;

    private static readonly SKColor Green = new SKColor(0x32, 0xCD, 0x32);

    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void EveryUnderscoredLetterHasTheBarUnderIt(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);

        for (int column = FirstColumn; column < FirstColumn + ContentColumns; column++)
        {
            Assert.True(HasBar(bitmap, left, cellWidth, cellHeight, LettersRow, column),
                font + ": no underscore bar under the letter in column " + column);
        }

        // The bar ends with the field: the field attribute after it (column 11) and the cell after
        // that carry none.
        Assert.False(HasBar(bitmap, left, cellWidth, cellHeight, LettersRow, FirstColumn + ContentColumns + 1),
            font + ": a bar past the end of the underscored field");
    }

    /// <summary>
    /// An underscored field holding only blanks, and one holding only nulls (never written after the
    /// Erase/Write), both draw NO bar in RetroTerm with the connection's "underline empty input
    /// fields" setting off, which is the default (the setting on is the test after this one).
    /// </summary>
    /// <remarks>
    /// UNCONFIRMED BY IBM. GA23-0059-4 does not say what a null under an underscore attribute looks
    /// like, and this test does not claim the behaviour for blanks is IBM's either: it records what
    /// RetroTerm draws, because both renderers draw the bar together with the glyph
    /// (SystemFontRenderer and BitmapFontRenderer, "Underline and strikethrough are cell
    /// ATTRIBUTES"), and TerminalRenderer.DrawRow draws no glyph for a blank or a null. If a real
    /// 3279 is found to underline empty input positions, this test is the one to change, with the
    /// page that says so.
    /// </remarks>
    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void AnEmptyUnderscoredFieldDrawsNoBarWhetherBlanksOrNullsUnconfirmedByIbm(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);

        for (int column = FirstColumn; column < FirstColumn + ContentColumns; column++)
        {
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, BlanksRow, column));
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, NullsRow, column));
        }
    }

    /// <summary>
    /// With the connection's "underline empty input fields" setting on (Ronny, 30 November 2026),
    /// the empty underscored INPUT fields draw the bar across every position, blanks and nulls
    /// alike; the protected one with the same attributes and the non-display one stay as they are.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void WithTheSettingOnAnEmptyUnderscoredInputFieldDrawsTheBarAcrossItsWholeLength(string font)
    {
        using SKBitmap bitmap = Render(font, true, out double cellWidth, out double cellHeight, out int left);

        for (int column = FirstColumn; column < FirstColumn + ContentColumns; column++)
        {
            Assert.True(HasBar(bitmap, left, cellWidth, cellHeight, BlanksRow, column),
                font + ": no bar under the blank in column " + column);
            Assert.True(HasBar(bitmap, left, cellWidth, cellHeight, NullsRow, column),
                font + ": no bar under the null in column " + column);
            Assert.True(HasBar(bitmap, left, cellWidth, cellHeight, LettersRow, column),
                font + ": no bar under the letter in column " + column);

            // Protected: unchanged, no bar on an empty position. Non-display: nothing at all.
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, ProtectedNullsRow, column));
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, NonDisplayRow, column));
        }

        // The bar still ends with the field.
        Assert.False(HasBar(bitmap, left, cellWidth, cellHeight, NullsRow, FirstColumn + ContentColumns + 1),
            font + ": a bar past the end of the empty underscored field");
    }

    /// <summary>
    /// The bar is ONE pixel row of the field's full colour along the whole field, with nothing in
    /// the row under it, in both fonts.
    /// </summary>
    /// <remarks>
    /// Measured 30 November 2026 in the system font before the fix: the bar came out as two dim
    /// rows ((25,102,25) twice), then, rounded without the fit-to-window scale, as one row of
    /// (46,191,46) to (34,140,34) with (1,8,1) under it. Each pixel is compared exactly, so a
    /// blend of any kind fails.
    /// </remarks>
    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void TheBarIsOneRowOfTheFullColour(string font)
    {
        using SKBitmap bitmap = Render(font, true, out double cellWidth, out double cellHeight, out int left);

        int[] rows = { LettersRow, BlanksRow, NullsRow };
        for (int r = 0; r < rows.Length; r++)
        {
            int x0 = left + (int)System.Math.Ceiling(FirstColumn * cellWidth);
            int x1 = left + (int)System.Math.Floor((FirstColumn + ContentColumns) * cellWidth);
            int y0 = (int)((rows[r] + 0.75) * cellHeight);
            int y1 = (int)((rows[r] + 1) * cellHeight);

            // The bar's row: the one in the bottom quarter with the most pixels of the colour.
            int barY = -1;
            int best = 0;
            for (int y = y0; y < y1; y++)
            {
                int count = 0;
                for (int x = x0; x < x1; x++)
                {
                    if (bitmap.GetPixel(x, y) == Green)
                    {
                        count++;
                    }
                }

                if (count > best)
                {
                    best = count;
                    barY = y;
                }
            }

            Assert.True(barY >= 0, font + ": no bar on row " + rows[r]);
            for (int x = x0; x < x1; x++)
            {
                Assert.True(bitmap.GetPixel(x, barY) == Green,
                    font + ": row " + rows[r] + " bar pixel x " + x + " is " + bitmap.GetPixel(x, barY) + ", not " + Green);
            }

            // Under an empty field nothing else is drawn, so the row under the bar is the ground.
            if (rows[r] != LettersRow)
            {
                for (int x = x0; x < x1; x++)
                {
                    Assert.True(bitmap.GetPixel(x, barY + 1) == SKColors.Black,
                        font + ": row " + rows[r] + " pixel x " + x + " under the bar is " + bitmap.GetPixel(x, barY + 1));
                }
            }
        }
    }

    /// <summary>
    /// The setting off (the default) leaves the protected empty underscored field without a bar too.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void WithTheSettingOffAProtectedEmptyUnderscoredFieldDrawsNoBar(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);

        for (int column = FirstColumn; column < FirstColumn + ContentColumns; column++)
        {
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, ProtectedNullsRow, column));
        }
    }

    /// <summary>
    /// A non-display field with the same underscore and colour shows nothing at all.
    /// </summary>
    /// <remarks>
    /// GA23-0059-4 p. 4-16: non-display "will override any extended field or character attribute"
    /// (also p. 1-7). Ibm3270Emulator.CellFor returns a plain blank for such a cell.
    /// </remarks>
    [AvaloniaTheory]
    [InlineData(TerminalFontChoices.TrueType)]
    [InlineData(TerminalFontChoices.Ibm3191)]
    public void ANonDisplayUnderscoredFieldShowsNothing(string font)
    {
        using SKBitmap bitmap = Render(font, out double cellWidth, out double cellHeight, out int left);

        for (int column = FirstColumn; column < FirstColumn + ContentColumns; column++)
        {
            Assert.Equal(0, InkInCell(bitmap, left, cellWidth, cellHeight, NonDisplayRow, column));
        }
    }

    // Renders the test screen in the font, IBM 3279 bright scheme, and saves the picture.
    private static SKBitmap Render(string font, out double cellWidth, out double cellHeight, out int left)
        => Render(font, false, out cellWidth, out cellHeight, out left);

    // The same, with the "underline empty input fields" setting on or off; the picture of the
    // setting on is saved under its own name (ibm3270-underscore-empty-...).
    private static SKBitmap Render(string font, bool underlineEmptyInputFields, out double cellWidth, out double cellHeight, out int left)
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Ibm3279;
        var emulator = new Ibm3270Emulator();
        emulator.UnderlineEmptyInputFields = underlineEmptyInputFields;
        emulator.FontName = font;
        emulator.ChooseColourScheme(scheme, null);
        emulator.RepaintInColourScheme();
        emulator.ProcessData(Screen());

        var (fg, bg) = Ibm3270ColourSchemes.ScreenColours(scheme, null);
        return Ibm3270ColourSchemeTests.RenderWide(emulator, fg, bg,
            (underlineEmptyInputFields ? "ibm3270-underscore-empty-" : "ibm3270-underscore-") + font.Replace(' ', '-').ToLowerInvariant(),
            out cellWidth, out cellHeight, out left);
    }

    // The test screen. Each field is a Start Field Extended with three pairs: the field attribute
    // (X'C0'), underscore (X'41' X'F4') and green (X'42' X'F4') (GA23-0059-4 p. 4-9, 4-18), ended
    // by a plain protected field so the attributes stop after ten positions.
    //   row 0: "UNDERSCORE"        unprotected, normal
    //   row 2: ten blanks (X'40')  unprotected, normal
    //   row 4: nothing written     unprotected, normal - the positions stay nulls
    //   row 6: "SECRETWORD"        unprotected, NON-DISPLAY (X'4C')
    //   row 8: nothing written     PROTECTED, normal (X'60') - nulls under an underscore
    private static byte[] Screen()
    {
        var bytes = new List<byte> { Command3270.EraseWrite, 0xC3 };
        Field(bytes, LettersRow, 0x40, "UNDERSCORE");
        Field(bytes, BlanksRow, 0x40, "          ");
        Field(bytes, NullsRow, 0x40, null);
        Field(bytes, NonDisplayRow, 0x4C, "SECRETWORD");
        Field(bytes, ProtectedNullsRow, 0x60, null);
        return bytes.ToArray();
    }

    private static void Field(List<byte> bytes, int row, byte attribute, string? text)
    {
        Ibm3270ColourSchemeTests.Address(bytes, row, 0);
        bytes.Add(Order3270.StartFieldExtended);
        bytes.Add(3);
        bytes.Add(0xC0);
        bytes.Add(attribute);
        bytes.Add(0x41);
        bytes.Add(0xF4);
        bytes.Add(0x42);
        bytes.Add(0xF4);
        if (text != null)
        {
            Ibm3270ColourSchemeTests.Text(bytes, text);
        }

        Ibm3270ColourSchemeTests.Address(bytes, row, FirstColumn + ContentColumns);
        bytes.Add(Order3270.StartField);
        bytes.Add(0x60);
    }

    // Whether the bottom quarter of the cell holds a pixel row that is green across at least
    // three quarters of the cell's width: the underscore bar. A letter's own strokes are never
    // that wide in that band (the bottom of "U" or "O" is a curve, of "E" and "D" a stroke that
    // the bar sits under).
    private static bool HasBar(SKBitmap bitmap, int left, double cellWidth, double cellHeight, int row, int column)
    {
        int x0 = left + (int)System.Math.Ceiling(column * cellWidth);
        int x1 = left + (int)System.Math.Floor((column + 1) * cellWidth);
        int y0 = (int)((row + 0.75) * cellHeight);
        int y1 = (int)((row + 1) * cellHeight);
        int needed = (int)((x1 - x0) * 0.75);
        for (int y = y0; y < y1; y++)
        {
            int green = 0;
            for (int x = x0; x < x1; x++)
            {
                if (RenderedScreenshot.ApproximatelyEqual(bitmap.GetPixel(x, y), Green, 90))
                {
                    green++;
                }
            }

            if (green >= needed)
            {
                return true;
            }
        }

        return false;
    }

    // Pixels in the cell that are not the black ground.
    private static int InkInCell(SKBitmap bitmap, int left, double cellWidth, double cellHeight, int row, int column)
    {
        int x0 = left + (int)(column * cellWidth);
        int x1 = left + (int)((column + 1) * cellWidth);
        int y0 = (int)(row * cellHeight);
        int y1 = (int)((row + 1) * cellHeight);
        int ink = 0;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                if (!RenderedScreenshot.ApproximatelyEqual(bitmap.GetPixel(x, y), SKColors.Black, 24))
                {
                    ink++;
                }
            }
        }

        return ink;
    }
}
