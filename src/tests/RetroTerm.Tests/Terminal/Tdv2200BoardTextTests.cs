//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Text sent between US and CAN is drawn by the TD720 board into its picture, with its own font,
/// and never reaches the text screen.
/// </summary>
/// <remarks>
/// The cases are the ones RetroCore's emulated TDV 2200 ran with both real firmwares on
/// 6 December 2026; the board's steps are in NorskDataGraphicsModule.ConsumeBoardText.
/// </remarks>
public class Tdv2200BoardTextTests
{
    // GS, move to Tektronix (0, 384), US: the board's point is dot (0, 165).
    private static readonly byte[] MoveThenAlpha = { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x1F };

    private static TDV2200Emulator Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });   // US ESC FF, as NOTIS-BG starts
        return emulator;
    }

    /// <summary>
    /// Whether the plane is lit at the middle of one board dot (x from the left, y up).
    /// </summary>
    private static bool DotLit(TDV2200Emulator emulator, int dotX, int dotY)
    {
        int tekX = ((dotX * 1023) + 359) / 719;
        int tekXNext = (((dotX + 1) * 1023) + 359) / 719;
        int tekY = ((dotY * 779) + 167) / 335;
        int tekYNext = (((dotY + 1) * 779) + 167) / 335;
        int x = (tekX + tekXNext) / 2;
        int row = 779 - ((tekY + tekYNext) / 2);
        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        return !surface.GetPixel(x, row).IsTransparent;
    }

    private static bool TextScreenEmpty(TDV2200Emulator emulator)
    {
        for (int row = 0; row < 25; row++)
        {
            for (int col = 0; col < 80; col++)
            {
                if (!emulator.Buffer[row, col].IsEmpty && emulator.Buffer[row, col].Codepoint != ' ') return false;
            }
        }

        return true;
    }

    [Fact]
    public void TextAfterUsIsDrawnByTheBoardAndNotOnTheTextScreen()
    {
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A', (byte)'B', (byte)'C', 0x18 });

        // A, measured on the firmware: bottom row on the point's row, x 0 and 6; the crossbar
        // three rows up, x 0 to 6; the tip five rows up at x 3.
        Assert.True(DotLit(emulator, 0, 165));
        Assert.True(DotLit(emulator, 6, 165));
        Assert.False(DotLit(emulator, 3, 165));
        Assert.True(DotLit(emulator, 1, 168));
        Assert.True(DotLit(emulator, 3, 170));
        Assert.False(DotLit(emulator, 3, 171));

        // B starts one advance on, at x 9: its left column is lit from bottom to top.
        Assert.True(DotLit(emulator, 9, 165));
        Assert.True(DotLit(emulator, 9, 170));

        Assert.True(TextScreenEmpty(emulator), "the board took the text; the text screen must stay empty");
    }

    [Fact]
    public void TextAfterCanGoesToTheTextScreenAgain()
    {
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { 0x18, (byte)'H', (byte)'I' });

        Assert.False(emulator.GraphicsModule!.BoardTakesText);
        Assert.False(TextScreenEmpty(emulator));
        Assert.False(DotLit(emulator, 0, 165));
    }

    [Fact]
    public void TextWithNoUsGoesToTheTextScreenOnly()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { (byte)'H', (byte)'E', (byte)'L', (byte)'L', (byte)'O' });

        Assert.Equal('H', (char)emulator.Buffer[0, 0].Codepoint);
        Assert.False(emulator.Graphics!.HasAnythingToDraw());
    }

    [Fact]
    public void CarriageReturnAndLineFeedMoveTheBoardsPoint()
    {
        // CR to the margin (0 after a vector), LF one line of 10 dots down (0662, 0647).
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A', (byte)'B', 0x0D, 0x0A });

        Assert.Equal((0, 155), emulator.GraphicsModule!.TextPosition);
    }

    [Fact]
    public void AtTheRightEdgeTheBoardStartsANewLine()
    {
        // 06B1: when another character no longer fits (x above 720 - 9), CR then LF.
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        var text = new byte[80];
        for (int i = 0; i < text.Length; i++) text[i] = (byte)'X';
        emulator.ProcessData(text);

        // 80 characters of 9 dots: the 80th lands at 711 and would leave the next at 720, so the
        // point wraps to the margin one line down.
        Assert.Equal((0, 155), emulator.GraphicsModule!.TextPosition);
    }

    [Theory]
    [InlineData((byte)'0', 1)]
    [InlineData((byte)'1', 2)]
    [InlineData((byte)'2', 3)]
    [InlineData((byte)'3', 4)]
    public void EscZeroToThreeSetTheCharacterSize(byte final, int size)
    {
        // The RetroCore stream: US ESC FF, GS move to (0,384), ESC n, US "AB" CAN. The firmware
        // set F099 = F09A = n + 1 and drew every font dot n + 1 square, B one advance of
        // 9 x size on, the bottom row on the point's row (dot 165).
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x1B, final, 0x1F, (byte)'A', (byte)'B' });

        var module = emulator.GraphicsModule!;
        Assert.Equal(size, module.TextWidthMultiplier);
        Assert.Equal(size, module.TextHeightMultiplier);
        Assert.Equal((2 * 9 * size, 165), module.TextPosition);

        // A's bottom row: its left column (font x 0) covers dots 0 to size-1, and its right column
        // (font x 6) starts at 6 x size; the middle of the row is dark.
        Assert.True(DotLit(emulator, 0, 165));
        Assert.True(DotLit(emulator, size - 1, 165));
        Assert.True(DotLit(emulator, 6 * size, 165));
        Assert.False(DotLit(emulator, 3 * size, 165));

        // The tip (font row 5, x 3) is size rows tall, the top one 6 x size - 1 above the bottom.
        Assert.True(DotLit(emulator, 3 * size, 165 + (6 * size) - 1));
        Assert.False(DotLit(emulator, 3 * size, 165 + (6 * size)));

        // B's left column starts one advance on.
        Assert.True(DotLit(emulator, 9 * size, 165));
        Assert.True(TextScreenEmpty(emulator));
    }

    [Fact]
    public void TheSizeCanBeChosenWhileTheBoardHasTheText()
    {
        // The board's text loop uses the same escape handler (0284) as its graphics loop.
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { 0x1B, (byte)'2', (byte)'A' });

        Assert.Equal(3, emulator.GraphicsModule!.TextWidthMultiplier);
        Assert.Equal((27, 165), emulator.GraphicsModule.TextPosition);
        Assert.True(TextScreenEmpty(emulator));
    }

    [Fact]
    public void EscEnqAfterTextReportsThePointTheTextMovedTo()
    {
        // The RetroCore stream and reply, both real firmwares, 6 December 2026: US ESC FF,
        // GS (0,384), US "ABC", ESC ENQ answered 35 21 26 2C 20 0D - status '5' (alpha), x 38
        // (dot 27, three advances), y 384, then the CR the board's reset sets as end byte.
        var emulator = Build();
        byte[]? reply = null;
        emulator.DataToSend += bytes => reply = bytes;

        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A', (byte)'B', (byte)'C', 0x1B, 0x05 });

        Assert.Equal(new byte[] { 0x35, 0x21, 0x26, 0x2C, 0x20, 0x0D }, reply);
    }

    // GS, then a solid line from Tektronix (0,384) to (1023,384): board dot row 165.
    private static readonly byte[] SolidLine = { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x2C, 0x60, 0x3F, 0x5F };

    // Whether the vector at Tektronix y 384 (surface row 779 - 384) is lit at surface column x.
    // Vectors are one surface pixel tall at their own row, so DotLit (a dot's middle) misses them.
    private static bool LineLitAt(TDV2200Emulator emulator, int surfaceX)
    {
        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        return !surface.GetPixel(surfaceX, 779 - 384).IsTransparent;
    }

    [Fact]
    public void EscSlashOneDErasesWhatIsDrawnAgain()
    {
        // The RetroCore case, both real firmwares, 6 December 2026: a solid line, ESC / 1 d, the
        // same line again, US CAN: the line is gone (picture bytes 0).
        var emulator = Build();
        emulator.ProcessData(SolidLine);
        Assert.True(LineLitAt(emulator, 512));

        emulator.ProcessData(new byte[] { 0x1B, 0x2F, 0x31, 0x64 });
        emulator.ProcessData(SolidLine);
        emulator.ProcessData(new byte[] { 0x1F, 0x18 });

        Assert.True(emulator.GraphicsModule!.Erasing);
        Assert.False(LineLitAt(emulator, 0));
        Assert.False(LineLitAt(emulator, 512));
        Assert.False(LineLitAt(emulator, 1023));
    }

    [Fact]
    public void EscSlashZeroDAndEscFfDrawAgain()
    {
        // ESC / 0 d sets the mode back to draw (07E9 with 0); so does ESC FF (07A6 -> 07E8),
        // which also sets the size back to 1 (07B5 -> 02F3).
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1B, 0x2F, 0x31, 0x64 });
        Assert.True(emulator.GraphicsModule!.Erasing);
        emulator.ProcessData(new byte[] { 0x1B, 0x2F, 0x30, 0x64 });
        Assert.False(emulator.GraphicsModule.Erasing);

        emulator.ProcessData(new byte[] { 0x1B, 0x2F, 0x31, 0x64, 0x1D, 0x1B, (byte)'3', 0x1F, 0x1B, 0x0C });
        Assert.False(emulator.GraphicsModule.Erasing);
        Assert.Equal(1, emulator.GraphicsModule.TextWidthMultiplier);

        emulator.ProcessData(SolidLine);
        Assert.True(LineLitAt(emulator, 512));
    }

    [Fact]
    public void EscQuoteThreeSetsWidthAndHeightApart()
    {
        // Board ROM: ESC " 3 ; w ; h h goes through the table at 0430 to 048E, which stores w in
        // F099 and h in F09A through 1BC6, each only when it is 1 to 10.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"3;2;5h"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A' });

        var module = emulator.GraphicsModule!;
        Assert.Equal(2, module.TextWidthMultiplier);
        Assert.Equal(5, module.TextHeightMultiplier);
        Assert.Equal((18, 165), module.TextPosition);

        // Out of range (0 and 11) changes neither.
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"3;0;11h"));
        Assert.Equal(2, module.TextWidthMultiplier);
        Assert.Equal(5, module.TextHeightMultiplier);
    }

    [Fact]
    public void InProportionalSpacingTheHostsNextByteIsTheAdvance()
    {
        // Board ROM: ESC " 2 ; 1 h stores 1 in F09D (0483 through 1BC6). After each character it
        // draws, 1108 reads the next host byte (0D08), keeps its low six bits and multiplies them
        // by the width F099: so "A" then 45h (low bits 5) moves 5 dots, "B" then 18h (CAN, low
        // bits 24) moves 24, and neither of those bytes is drawn or acted on.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"2;1h"));
        emulator.ProcessData(MoveThenAlpha);
        var module = emulator.GraphicsModule!;

        emulator.ProcessData(new byte[] { (byte)'A', 0x45 });
        Assert.Equal((5, 165), module.TextPosition);

        emulator.ProcessData(new byte[] { (byte)'B', 0x18 });
        Assert.Equal((29, 165), module.TextPosition);
        Assert.True(module.BoardTakesText, "the CAN was the advance byte, not a CAN");

        // With width 2 (ESC 1) the advance is doubled; ESC " 2 ; 0 h turns it off again.
        emulator.ProcessData(new byte[] { 0x1B, (byte)'1', (byte)'C', 0x03 });
        Assert.Equal((35, 165), module.TextPosition);
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"2;0hD"));
        Assert.Equal((35 + 18, 165), module.TextPosition);
        Assert.True(TextScreenEmpty(emulator));
    }

    [Fact]
    public void EscQuoteElevenSlantsTheText()
    {
        // Board ROM: ESC " 11 ; 1 h stores 1 in F09E (04BC through 1BC6); every picture row of a
        // character then starts one dot further right than the row below it (1233-1246). "A" has
        // no drop, so its bottom row stays at x 0, its crossbar (two rows up, x 0-6) moves to
        // x 2-8, the row above it (x 1 and 5) to x 4 and 8, and its tip (five rows up, x 3) to x 8.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"11;1h"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A' });

        Assert.True(emulator.GraphicsModule!.Slanted);
        Assert.True(DotLit(emulator, 0, 165));
        Assert.True(DotLit(emulator, 6, 165));
        Assert.False(DotLit(emulator, 0, 167));
        Assert.True(DotLit(emulator, 8, 167));
        Assert.False(DotLit(emulator, 1, 168));
        Assert.True(DotLit(emulator, 4, 168));
        Assert.True(DotLit(emulator, 8, 170));
        Assert.False(DotLit(emulator, 3, 170));

        // The advance is not changed by the slant.
        Assert.Equal((9, 165), emulator.GraphicsModule.TextPosition);
    }

    [Fact]
    public void EscApostropheDefinesACharacterForFontSeven()
    {
        // Board ROM 158A: ESC ' code, then columns, rows and drop (each AND 3Fh), then dot bytes
        // of six bits, bottom row first, ended by a full stop. "C" "B" "@" is 3 across, 2 rows,
        // no drop; "j" (6Ah, bits 101010) is the bottom row #.# and the top row .#. Drawing it
        // moves the point by columns plus 2 (16F4).
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"1;7h"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { 0x1B, 0x27, (byte)'A', (byte)'C', (byte)'B', (byte)'@', (byte)'j', (byte)'.' });

        var module = emulator.GraphicsModule!;
        Assert.False(module.DefiningCharacter);
        Assert.True(module.DownloadedFonts.IsDefined(0, 'A' - 0x20));

        emulator.ProcessData(new byte[] { (byte)'A' });
        Assert.True(DotLit(emulator, 0, 165));
        Assert.False(DotLit(emulator, 1, 165));
        Assert.True(DotLit(emulator, 2, 165));
        Assert.True(DotLit(emulator, 1, 166));
        Assert.False(DotLit(emulator, 0, 166));
        Assert.Equal((5, 165), module.TextPosition);
        Assert.True(TextScreenEmpty(emulator));
    }

    [Fact]
    public void EscApostropheWhileDrawingAlsoDefinesACharacter()
    {
        // The board's drawing loop (00E3) reaches the same escape handler (0202 -> 023B -> 0284)
        // as its text loop, so a definition sent in graph mode is stored, and none of its bytes is
        // taken as a coordinate. No US first, so the board has never had the text.
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"1;7h"));
        emulator.ProcessData(new byte[] { 0x1D, 0x2C, 0x60, 0x20, 0x40 });
        Assert.False(emulator.GraphicsModule!.BoardTakesText);
        emulator.ProcessData(new byte[] { 0x1B, 0x27, (byte)'A', (byte)'C', (byte)'B', (byte)'@', (byte)'j', (byte)'.' });

        var module = emulator.GraphicsModule!;
        Assert.True(module.InGraphicsMode);
        Assert.False(module.DefiningCharacter);
        Assert.True(module.DownloadedFonts.IsDefined(0, 'A' - 0x20));
        Assert.Equal(3, module.DownloadedFonts.Columns(0, 'A' - 0x20));
    }

    [Fact]
    public void AnUndefinedCharacterInADownloadedFontDrawsNothingAndDoesNotMove()
    {
        // 10F3 returns before drawing and before the advance when the header has no first block.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"1;8h"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A' });

        Assert.Equal((0, 165), emulator.GraphicsModule!.TextPosition);
        Assert.False(DotLit(emulator, 0, 165));
    }

    [Fact]
    public void WhileDrawingXonDoesNotEndTheSkipAfterAReply()
    {
        // 0D08 skips XON and XOFF without clearing F059 (0D1C-0D22); CR clears it (0D24).
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1D, 0x1B, 0x05 });
        var module = emulator.GraphicsModule!;
        Assert.True(module.InGraphicsMode);
        Assert.True(module.SkipTextAfterReply);

        emulator.ProcessData(new byte[] { 0x11 });
        Assert.True(module.SkipTextAfterReply);

        emulator.ProcessData(new byte[] { 0x0D });
        Assert.False(module.SkipTextAfterReply);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public void EscQuoteOneChoosesTheRomFont(int font, bool secondDotOfTheBottomRowLit)
    {
        // Board ROM: ESC " 1 ; p h stores p in F0A3 when it is 0-4 or 7-9 (046B). Font 0's [ has
        // a full bottom row; font 1's has #...### there, so its second dot is dark. 5 is refused
        // and leaves font 0.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"1;" + font + "h"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'[' });

        Assert.True(DotLit(emulator, 0, 165));
        Assert.Equal(secondDotOfTheBottomRowLit, DotLit(emulator, 1, 165));
        Assert.True(DotLit(emulator, 6, 165));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EscQuoteOneRMakesBackspaceEraseTheUnderlineDotsOfTheCell(bool destructive)
    {
        // Board ROM: ESC " p r stores p in F0A6 (039F); with it set BS runs 0683, which erases
        // the underline (5Fh) and the grave accent (60h) in the cell it stepped back onto. An A
        // there loses its bottom row (the underline's row) and keeps its crossbar (row 2).
        var emulator = Build();
        if (destructive) emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b\"1r"));
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A', 0x08 });

        Assert.Equal((0, 165), emulator.GraphicsModule!.TextPosition);
        Assert.Equal(!destructive, DotLit(emulator, 0, 165));
        Assert.Equal(!destructive, DotLit(emulator, 6, 165));
        Assert.True(DotLit(emulator, 0, 167));
        Assert.True(DotLit(emulator, 6, 167));
        Assert.False(emulator.GraphicsModule!.Erasing);
    }

    [Fact]
    public void AfterAReplyPrintableBytesAreDroppedUntilAControlByte()
    {
        // Board ROM: ESC ENQ's reply routine (07BA) calls 080B, which sets F059; the text loop
        // then drops 20h-7Eh (0140-0144) until a byte below 20h clears it (014B). So "AB" after
        // the reply is neither drawn nor moves the point; after CR, "C" is drawn again.
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { 0x1B, 0x05, (byte)'A', (byte)'B' });

        var module = emulator.GraphicsModule!;
        Assert.Equal((0, 165), module.TextPosition);
        Assert.False(DotLit(emulator, 0, 165));
        Assert.True(TextScreenEmpty(emulator));

        emulator.ProcessData(new byte[] { 0x0D, (byte)'C' });
        Assert.False(module.SkipTextAfterReply);
        Assert.Equal((9, 165), module.TextPosition);
    }

    [Fact]
    public void AControlSequenceWhileTheBoardHasTheTextIsDrawnAsText()
    {
        // Board ROM: its escape handler (0284) has no entry for '[', so ESC [ is dropped and
        // "5;10HZ" is drawn with the board's font, six advances of 9 dots. Measured by RetroCore's
        // emulated TDV 2200 with both real firmwares from a fresh boot, 6 December 2026:
        // US ESC FF then ESC [ 5 ; 1 0 H Z leaves the text screen empty and changes only picture
        // bytes about six characters wide.
        var emulator = Build();
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { 0x1B, 0x5B, 0x35, 0x3B, 0x31, 0x30, 0x48, 0x5A });

        Assert.True(TextScreenEmpty(emulator), "the board took the text; nothing may reach the text screen");
        Assert.Equal((6 * 9, 165), emulator.GraphicsModule!.TextPosition);
        Assert.True(emulator.GraphicsModule.BoardTakesText);
    }

    [Fact]
    public void WithoutTheBoardTheTextGoesToTheScreen()
    {
        var emulator = Build();
        emulator.GraphicsBoardFitted = false;
        emulator.ProcessData(MoveThenAlpha);
        emulator.ProcessData(new byte[] { (byte)'A' });

        Assert.False(TextScreenEmpty(emulator));
    }
}
