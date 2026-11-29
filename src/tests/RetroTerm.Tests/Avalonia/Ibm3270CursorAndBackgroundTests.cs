//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.IO;

using Avalonia;
using Avalonia.Headless.XUnit;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;
using RetroTerm.Desktop.Themes;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The 3270 screen's one background colour, its cursor shapes from the IBM 3278 manual, and the
/// cursor position at the right end of line 25 (Ronny's decisions of 30 November 2026).
/// </summary>
/// <remarks>
/// <para>
/// Background: cells and the border round them are one colour, the connection's background,
/// black when the connection chose none (TerminalColourPresets.DefaultFor).
/// </para>
/// <para>
/// Cursor: GA27-2890-4 p. 2-15, "The normal cursor appears on the screen as an underline"; the
/// alternate cursor "is a reverse image of the character". p. 3-36: CURSR BLINK starts and stops
/// the blinking, ALT CURSR (the same key with ALT) switches between the two.
/// </para>
/// </remarks>
[Collection("Avalonia")]
public class Ibm3270CursorAndBackgroundTests
{
    // ------------------------------------------------------------------ the default colours

    [Fact]
    public void A3270ConnectionWithNoColoursIsBlack()
    {
        TerminalColourPreset? preset = TerminalColourPresets.DefaultFor("IBM-3278-2");
        Assert.NotNull(preset);
        Assert.Equal("#000000", preset!.Background);
        Assert.NotNull(TerminalColourPresets.DefaultFor("IBM-3279-5"));
        Assert.NotNull(TerminalColourPresets.DefaultFor("IBM-3277"));
        Assert.Null(TerminalColourPresets.DefaultFor("VT100"));
        Assert.Null(TerminalColourPresets.DefaultFor(null));
    }

    [Fact]
    public void The3270BlackOutranksThePreferencesDefaultButNotTheConnectionsOwnColours()
    {
        var theme = ThemeManager.Instance.CurrentTheme;

        var none = TerminalColourResolver.Resolve(null, null, false, "#FFBF00", "#0A0800", false, theme, "IBM-3278-2");
        Assert.Equal(TerminalColourSource.TerminalType, none.Source);
        Assert.Equal("#000000", none.Background);

        var chosen = TerminalColourResolver.Resolve("#00BFFF", "#000A14", false, "#FFBF00", "#0A0800", false, theme, "IBM-3278-2");
        Assert.Equal(TerminalColourSource.Connection, chosen.Source);
        Assert.Equal("#000A14", chosen.Background);

        var vt = TerminalColourResolver.Resolve(null, null, false, "#FFBF00", "#0A0800", false, theme, "VT100");
        Assert.Equal(TerminalColourSource.PreferencesDefault, vt.Source);
    }

    [AvaloniaFact]
    public void TheBorderAndAnEmptyCellAreOneColourTheBlackDefault()
    {
        TerminalColourPreset preset = TerminalColourPresets.DefaultFor("IBM-3278-2")!;
        AssertBorderMatchesEmptyCell(preset.Foreground, preset.Background, new SKColor(0, 0, 0), "ibm3270-border-black");
    }

    [AvaloniaFact]
    public void TheBorderAndAnEmptyCellAreOneColourAChosenBackground()
    {
        // The Blue preset's background, #000A14: what the connection chose wins on cells and border.
        AssertBorderMatchesEmptyCell("#00BFFF", "#000A14", new SKColor(0x00, 0x0A, 0x14), "ibm3270-border-blue");
    }

    // Renders a 3270 screen into a canvas 200 pixels wider than the screen, so there is a border at
    // each side, and checks a border pixel and a pixel in an empty cell.
    private static void AssertBorderMatchesEmptyCell(string foreground, string background, SKColor expected, string name)
    {
        var emulator = new Ibm3270Emulator();
        emulator.Refresh();

        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        canvas.SetTheme(MainWindow.BuildTerminalTheme(foreground, background, false));

        var fontRenderer = emulator.CreateFontRenderer();
        double cellWidth = fontRenderer.GetCharWidth();
        double cellHeight = fontRenderer.GetCharHeight();
        var buffer = emulator.GetBuffer();
        int natural = (int)System.Math.Round(cellWidth * buffer.Width);
        int width = natural + 200;
        int height = (int)System.Math.Round(cellHeight * buffer.Height);

        var size = new Size(width, height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));

        using var target = new global::Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        target.Render(canvas);
        byte[] png;
        using (var stream = new MemoryStream())
        {
            target.Save(stream, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            png = stream.ToArray();
        }

        Directory.CreateDirectory(RenderedScreenshot.ImagesFolder);
        File.WriteAllBytes(Path.Combine(RenderedScreenshot.ImagesFolder, name + ".png"), png);

        using var bitmap = SKBitmap.Decode(png);
        SKColor border = bitmap.GetPixel(5, height / 2);
        SKColor emptyCell = bitmap.GetPixel(width / 2, height / 3);

        Assert.Equal(expected, border);
        Assert.Equal(expected, emptyCell);
    }

    // ------------------------------------------------------------------ the cursor shape

    [Fact]
    public void A3270TabStartsWithASteadyUnderlineCursor()
    {
        var emulator = new Ibm3270Emulator();
        emulator.Refresh();
        Assert.Equal(CursorStyle.Underline, emulator.Cursor.Style);
    }

    [Fact]
    public void CursrBlinkTurnsBlinkingOnAndOff()
    {
        var emulator = new Ibm3270Emulator();
        Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("CURSORBLINK", out _));
        Assert.Equal(CursorStyle.BlinkingUnderline, emulator.Cursor.Style);
        emulator.PressNamedKey("CURSORBLINK", out _);
        Assert.Equal(CursorStyle.Underline, emulator.Cursor.Style);
    }

    [Fact]
    public void AltCursrSwitchesBetweenUnderlineAndReverseImageAndKeepsTheBlink()
    {
        var emulator = new Ibm3270Emulator();
        Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("ALTCURSOR", out _));
        Assert.Equal(CursorStyle.ReverseImage, emulator.Cursor.Style);
        emulator.PressNamedKey("CURSORBLINK", out _);
        Assert.Equal(CursorStyle.BlinkingReverseImage, emulator.Cursor.Style);
        emulator.PressNamedKey("ALTCURSOR", out _);
        Assert.Equal(CursorStyle.BlinkingUnderline, emulator.Cursor.Style);
    }

    [Fact]
    public void TheCursorKeysSendNothingToTheHost()
    {
        var emulator = new Ibm3270Emulator();
        int sent = 0;
        emulator.DataToSend += _ => sent++;
        emulator.PressNamedKey("CURSORBLINK", out _);
        emulator.PressNamedKey("ALTCURSOR", out _);
        Assert.Equal(0, sent);
    }

    [Fact]
    public void AltBIsCursrBlinkAndAltShiftBIsAltCursr()
    {
        Assert.Equal("CURSORBLINK", Ibm3270Emulator.PcKeyToName("B", false, false, true));
        Assert.Equal("ALTCURSOR", Ibm3270Emulator.PcKeyToName("B", true, false, true));
    }

    [Fact]
    public void TheOnScreenCursrBlinkKeyIsCursrBlinkAloneAndAltCursrWithAlt()
    {
        IReadOnlyList<KeyCap> keys = Ibm3270Keyboards.Ibm3278.Keys;
        KeyCap? key = null;
        for (int i = 0; i < keys.Count; i++)
        {
            if (keys[i].Legend == "CURSR BLINK")
            {
                key = keys[i];
            }
        }

        Assert.NotNull(key);
        Assert.Equal("CURSORBLINK", key!.Press);
        Assert.Equal("ALTCURSOR", key.AltPress);
        Assert.Equal("ALT CURSR", key.FrontLegend);
    }

    [AvaloniaFact]
    public void TheNormalCursorIsAnUnderlineNotABlock()
    {
        // A blank screen: the cursor at row 0, column 0, on an empty cell.
        var emulator = new Ibm3270Emulator();
        emulator.Refresh();
        using var shot = Black(emulator, "ibm3270-cursor-underline");

        var background = new SKColor(0, 0, 0);
        int x = (int)(0.5 * shot.CellWidth);
        int bottom = (int)shot.CellHeight - 1;

        Assert.NotEqual(background, shot.PixelAt(x, bottom));
        for (int y = 0; y < (int)(shot.CellHeight * 0.6); y++)
        {
            Assert.Equal(background, shot.PixelAt(x, y));
        }
    }

    [AvaloniaFact]
    public void TheAlternateCursorShowsTheCharacterInReverse()
    {
        // Type an A at row 0, column 0 and move back onto it.
        var emulator = new Ibm3270Emulator();
        emulator.HandleText("A");
        emulator.PressNamedKey("LEFT", out _);
        emulator.PressNamedKey("ALTCURSOR", out _);
        using var shot = Black(emulator, "ibm3270-cursor-reverse");

        // The cell is filled with the character's colour, and the character itself is drawn in the
        // background colour, so both colours are in the cell: a solid block has no background.
        var background = new SKColor(0, 0, 0);
        int filled = 0;
        int glyph = 0;
        for (int y = 1; y < (int)shot.CellHeight - 1; y++)
        {
            for (int x = 0; x < (int)shot.CellWidth; x++)
            {
                // Near the background, not equal: the glyph's edges are smoothed.
                SKColor pixel = shot.PixelAt(x, y);
                if (pixel.Red < 60 && pixel.Green < 60 && pixel.Blue < 60)
                {
                    glyph++;
                }
                else
                {
                    filled++;
                }
            }
        }

        Assert.True(filled > glyph, "the cell is not filled: " + filled + " filled, " + glyph + " background");
        Assert.True(glyph > 3, "no character drawn in reverse inside the cursor");

        // And next to it, row 0 column 1, an ordinary empty cell.
        Assert.Equal(background, shot.PixelAt((int)(1.5 * shot.CellWidth), (int)(0.5 * shot.CellHeight)));
    }

    private static RenderedScreenshot Black(Ibm3270Emulator emulator, string name)
    {
        TerminalColourPreset preset = TerminalColourPresets.DefaultFor("IBM-3278-2")!;
        return RenderedScreenshot.Capture(emulator, name,
            configureCanvas: c => c.SetTheme(MainWindow.BuildTerminalTheme(preset.Foreground, preset.Background, false)));
    }

    // ------------------------------------------------------------------ the position on line 25

    [Fact]
    public void Line25EndsWithTheCursorPositionAndFollowsALocalMove()
    {
        var emulator = new Ibm3270Emulator();
        emulator.Refresh();
        Assert.Equal("001/001", Line25End(emulator, 80));

        emulator.PressNamedKey("DOWN", out _);
        emulator.PressNamedKey("DOWN", out _);
        emulator.PressNamedKey("RIGHT", out _);
        Assert.Equal("003/002", Line25End(emulator, 80));
    }

    [Fact]
    public void OnAModel5TheCursorPositionIsAtTheEndOfThe132ColumnLine()
    {
        var emulator = new Ibm3270Emulator(5);
        emulator.Refresh();
        emulator.PressNamedKey("UP", out _);
        Assert.Equal(132, emulator.Buffer.Width);
        string end = Line25End(emulator, 132);
        Assert.EndsWith("/001", end);
        Assert.Equal('/', end[3]);
    }

    // The last seven characters of the indicator row (the row under the largest screen).
    private static string Line25End(Ibm3270Emulator emulator, int columns)
    {
        int row = emulator.Buffer.Height - 1;
        var chars = new char[Ibm3270Emulator.CursorPositionWidth];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)emulator.Buffer.GetCell(row, columns - chars.Length + i).Codepoint;
        }

        return new string(chars);
    }
}
