//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Norsk Data machine as a Tektronix 4014: TDV2200 plus vector graphics, through the real
/// renderer.
/// </summary>
/// <remarks>
/// <para><b>Why this file exists</b></para>
/// The 4014 features were all tested against <c>Tek4014Emulator</c>, the standalone terminal, and
/// the TDV2200 was tested for vectors and for the ND <c>ESC "</c> protocol. Nothing drove the 4014
/// FEATURE set through a TDV2200 - and the two are not the same machine. The TDV has its own
/// Tektronix mode and answers <c>ESC ENQ</c> with the seven-byte ND form rather than a real 4014's
/// five.
///
/// That gap hid a defect. The ND analysis lists under "Compatible (standard Tek 4014)":
/// "Line types: Dotted (ESC a), dot-dashed (ESC b), short-dashed (ESC c), long-dashed (ESC d),
/// normal (ESC `)". <c>Tek4014Emulator</c> implemented all five; the TDV2200 implemented none, so a
/// host asking an ND machine for a dashed line got a solid one. Nothing could catch it, because
/// nothing drove that combination.
///
/// <para><b>The ESC c clash</b></para>
/// On a 4014 <c>ESC c</c> is the short-dashed line type; on the text terminal it is the reset that
/// TDVEmulatorBase handles and that ND software uses. Both have to work on one machine, so graph
/// mode decides which applies. DERIVED - the analysis lists the line types and says nothing about
/// the clash. Ronny's call, 2026-08-18.
/// </remarks>
[Collection("Avalonia")]
public class Tdv2200TektronixRenderingTests
{
    private const byte Gs = 0x1D;
    private const byte Us = 0x1F;
    private const byte Esc = 0x1B;

    private static void Feed(TDV2200Emulator emulator, params byte[] data)
        => emulator.ProcessData(data);

    private static void Feed(TDV2200Emulator emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    /// <summary>
    /// The four bytes a Tektronix host sends for one point.
    /// </summary>
    /// <param name="x">
    /// Horizontal, 0 to 1023.
    /// </param>
    /// <param name="y">
    /// Vertical, 0 to 779, measured upwards as the hardware does.
    /// </param>
    /// <returns>
    /// High Y, low Y, high X, low X.
    /// </returns>
    private static byte[] Point(int x, int y) => new byte[]
    {
        (byte)(0x20 | ((y >> 5) & 0x1F)),
        (byte)(0x60 | (y & 0x1F)),
        (byte)(0x20 | ((x >> 5) & 0x1F)),
        (byte)(0x40 | (x & 0x1F)),
    };

    /// <summary>
    /// Builds a TDV2200 with the cursor hidden, so nothing but the drawing puts ink down.
    /// </summary>
    /// <remarks>
    /// ND mode 17 makes the drawing plane visible. Without it the vectors land on the plane and the
    /// screen stays blank - which is a real behaviour, not a quirk of the test: a host turns the
    /// graphics display on before it plots.
    ///
    /// Both sequences are built from BYTES rather than string literals, for the same reason the
    /// line type letters are - see the remark on the helper below.
    /// </remarks>
    private static TDV2200Emulator Terminal()
    {
        var emulator = new TDV2200Emulator(80, 24);

        // ESC [ ? 2 5 l - hide the cursor, which is ink like any other.
        Feed(emulator, new byte[] { Esc, (byte)'[', (byte)'?', (byte)'2', (byte)'5', (byte)'l' });

        // ESC " 1 7 h - ND mode 17, which makes the drawing plane visible.
        Feed(emulator, new byte[] { 0x1F, Esc, (byte)'"', (byte)'1', (byte)'7', (byte)'h', 0x18 });   // US ... CAN: the main board drops ESC " in its own text (U93 2718)

        return emulator;
    }

    /// <summary>
    /// Draws one long horizontal vector and counts the lit pixels along it.
    /// </summary>
    /// <param name="lineType">
    /// The line type letter to send after ESC while in graph mode, or null for whatever is current.
    /// </param>
    /// <remarks>
    /// The letter is passed as a CHARACTER and the escape built from bytes, deliberately. Writing
    /// it as the string "\x1ba" does NOT give escape-then-a: C# reads up to four hex digits after
    /// \x, so that literal is the single character U+01BA and the emulator never sees an escape at
    /// all. Every line type letter except the backtick is a hex digit, so this bites four times out
    /// of five, and the one test that used a byte array passed while the rest reported solid lines.
    /// </remarks>
    /// <returns>
    /// How many pixels of the vector carry ink.
    /// </returns>
    private static int LitPixelsAlongAVector(char? lineType)
    {
        var emulator = Terminal();

        Feed(emulator, Gs);
        Feed(emulator, Point(100, 400));

        if (lineType != null) Feed(emulator, new byte[] { Esc, (byte)lineType.Value });

        Feed(emulator, Point(900, 400));
        Feed(emulator, Us);

        var plane = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId);
        var surface = plane!.Surface;

        // The vector was drawn at y=400 measured upwards, so it lands on one row of the surface.
        // Which row does not matter - the whole plane is scanned and the busiest row counted.
        int best = 0;
        for (int y = 0; y < surface.Height; y++)
        {
            int lit = 0;
            for (int x = 0; x < surface.Width; x++)
            {
                if (!surface.GetPixel(x, y).IsTransparent) lit++;
            }

            if (lit > best) best = lit;
        }

        return best;
    }

    /// <summary>
    /// A point at height 63 is sent with low-Y byte 7Fh (60h OR 31). In a drawing 7Fh is a
    /// coordinate byte like any other, so the vector from (100,63) to (900,63) must come out as one
    /// long horizontal line.
    /// </summary>
    /// <remarks>
    /// Found by the notis-debug session on 14 December 2026: NOTIS-BG B04 chart BG-EX04 sends
    /// 27 7F 39 40 = point (800,255); RetroTerm dropped the 7Fh before the drawing decoder saw it
    /// (TDVInputProcessor, the high-byte rule for text), read (768,807) instead and drew a line off
    /// the top of the screen. The same bytes through the real TDV 2200 and TD720 firmware in
    /// RetroCore draw the chart correctly.
    /// </remarks>
    [AvaloniaFact]
    public void AVectorWhoseLowYByteIs7FhIsDrawnWhereItWasSent()
    {
        var emulator = Terminal();
        Feed(emulator, Gs);
        Feed(emulator, Point(100, 63));
        Feed(emulator, Point(900, 63));
        Feed(emulator, Us);

        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        int best = 0;
        for (int y = 0; y < surface.Height; y++)
        {
            int lit = 0;
            for (int x = 0; x < surface.Width; x++)
            {
                if (!surface.GetPixel(x, y).IsTransparent) lit++;
            }

            if (lit > best) best = lit;
        }

        int solid = LitPixelsAlongAVector(null);
        Assert.True(best >= solid * 9 / 10,
            "the vector at height 63 should be as long as the one at height 400 (" + solid + " dots), but its busiest row has " + best);
    }

    /// <summary>
    /// The same vector with low-Y byte FFh: in a drawing the firmware takes FFh as the coordinate 7Fh.
    /// </summary>
    /// <remarks>
    /// Measured 18 December 2026 through the unpatched main board and TD720 firmwares in RetroCore
    /// (Tdv2200DrawingHighByteTests, RetroCore 6aa034301): 7Fh and FFh draw 720 dots on the same dot line.
    /// </remarks>
    [AvaloniaFact]
    public void AVectorWhoseLowYByteIsFFhIsDrawnAs7Fh()
    {
        var emulator = Terminal();
        byte[] start = Point(100, 63);
        byte[] end = Point(900, 63);
        start[1] = 0xFF;
        end[1] = 0xFF;
        Feed(emulator, Gs);
        Feed(emulator, start);
        Feed(emulator, end);
        Feed(emulator, Us);

        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        int best = 0;
        for (int y = 0; y < surface.Height; y++)
        {
            int lit = 0;
            for (int x = 0; x < surface.Width; x++)
            {
                if (!surface.GetPixel(x, y).IsTransparent) lit++;
            }

            if (lit > best) best = lit;
        }

        int solid = LitPixelsAlongAVector(null);
        Assert.True(best >= solid * 9 / 10,
            "the vector sent with low-Y FFh should be as long as the one at height 400 (" + solid + " dots), but its busiest row has " + best);
    }

    /// <summary>
    /// In attribute mode (ESC [ 62 l) a high byte inside a drawing is still a coordinate, never an attribute mark.
    /// </summary>
    /// <remarks>
    /// Read 18 December 2026 in the U93/U32 listing: US (26FA) points the host-byte handler at 97A9, which
    /// sends every byte to the graphics board as 82h then (byte AND 7Fh) until CAN; the high-byte rule
    /// at 2320 and the attribute mark at 235A are not reached while the board has the line.
    /// </remarks>
    [AvaloniaFact]
    public void InAttributeModeAHighByteInADrawingIsACoordinate()
    {
        int plainRow = BusiestRowOfAVectorAtHeight63InAttributeMode(0x00, out int plainDots);
        int highRow = BusiestRowOfAVectorAtHeight63InAttributeMode(0x80, out int highDots);

        Assert.True(plainDots > 600, "the reference vector is drawn (" + plainDots + " dots)");
        Assert.Equal(plainDots, highDots);
        Assert.Equal(plainRow, highRow);
    }

    /// <summary>
    /// Draws the vector (100,63) to (900,63) in attribute mode with the given bit added to both high-Y bytes.
    /// </summary>
    /// <param name="highBit">
    /// 00h for the plain bytes, 80h to send the high-Y bytes with bit 7 set.
    /// </param>
    /// <param name="dots">
    /// How many dots the busiest row has.
    /// </param>
    /// <returns>
    /// The busiest row of the drawing plane.
    /// </returns>
    private static int BusiestRowOfAVectorAtHeight63InAttributeMode(byte highBit, out int dots)
    {
        var emulator = Terminal();
        Feed(emulator, new byte[] { Esc, (byte)'[', (byte)'6', (byte)'2', (byte)'l' });
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);

        byte[] start = Point(100, 63);
        byte[] end = Point(900, 63);
        start[0] |= highBit;
        end[0] |= highBit;
        Feed(emulator, Gs);
        Feed(emulator, start);
        Feed(emulator, end);
        Feed(emulator, Us);

        var surface = emulator.Graphics!.FindPlane(NorskDataGraphicsModule.DrawingPlaneId)!.Surface;
        int best = 0;
        int bestRow = -1;
        for (int y = 0; y < surface.Height; y++)
        {
            int lit = 0;
            for (int x = 0; x < surface.Width; x++)
            {
                if (!surface.GetPixel(x, y).IsTransparent) lit++;
            }

            if (lit > best)
            {
                best = lit;
                bestRow = y;
            }
        }

        dots = best;
        return bestRow;
    }

    [AvaloniaFact]
    public void ASolidVectorFillsItsWholeLength()
    {
        // The baseline every dashed line is measured against. Since 7 December 2026 the line is written
        // into the board's own dots (docs\PLAN.md T7): Tektronix x 100 and 900 are board dots 70 and 633
        // (0B4A), and dot 633 covers Tektronix x up to 902, so pixels 100 to 901. Before, the line was
        // drawn straight onto the 1024-wide plane and ended at pixel 900 (801 pixels).
        Assert.Equal(802, LitPixelsAlongAVector(null));
    }

    [AvaloniaFact]
    public void EscapeADrawsADottedLine()
    {
        // "Dotted (ESC a)". The board's ROM pattern 1 (0F4E: 09 88), 4 dots on and 5 off.
        int lit = LitPixelsAlongAVector('a');

        Assert.True(lit < 802, $"a dotted line must be shorter than a solid one - got {lit}");
        Assert.True(lit > 0, "a dotted line still draws something");
    }

    [AvaloniaFact]
    public void EachLineTypeUsesLessInkThanSolid()
    {
        // All four patterned types, in one place. Before the TDV2200 knew about them every one of
        // these came back as 801 - a solid line - which is the defect this file was written for.
        char[] lineTypes = { 'a', 'b', 'c', 'd' };

        for (int i = 0; i < lineTypes.Length; i++)
        {
            int lit = LitPixelsAlongAVector(lineTypes[i]);
            Assert.True(lit < 802,
                $"line type {i} drew {lit} pixels of 802 - it is still solid");
        }
    }

    [AvaloniaFact]
    public void EscapeBacktickPutsTheLineBackToSolid()
    {
        // "normal (ESC `)". A host that dashes one curve and wants the next one solid sends this.
        var emulator = Terminal();

        Feed(emulator, Gs);
        Feed(emulator, Point(100, 400));
        Feed(emulator, new byte[] { Esc, (byte)'a' });
        Assert.Equal(1, emulator.GraphicsModule!.BoardPatterns.Selected);

        Feed(emulator, new byte[] { Esc, (byte)'`' });
        Assert.Equal(0, emulator.GraphicsModule!.BoardPatterns.Selected);
    }

    [AvaloniaFact]
    public void EscapeCIsTheResetWhenTheTerminalIsNotPlotting()
    {
        // The clash, from the text side. Outside graph mode ESC c must still reach the terminal
        // reset that ND software uses - it must NOT be swallowed as a line type.
        // The reset is seen by what it does: the text written before it is gone.
        var emulator = Terminal();
        Feed(emulator, "X");
        Assert.Equal('X', (char)emulator.GetBuffer()[0, 0].Codepoint);

        Feed(emulator, new byte[] { Esc, (byte)'c' });

        Assert.True(emulator.GetBuffer()[0, 0].IsEmpty, "ESC c outside graph mode is the terminal reset");
    }

    [AvaloniaFact]
    public void EscapeCIsTheLineTypeWhilePlotting()
    {
        // And the same escape from the graphics side, in the same test file so the pair cannot
        // drift apart.
        // A reset would clear the text written before graph mode, so the text staying is the proof.
        var emulator = Terminal();
        Feed(emulator, "X");

        Feed(emulator, Gs);
        Feed(emulator, Point(100, 400));
        Feed(emulator, new byte[] { Esc, (byte)'c' });

        Assert.Equal(3, emulator.GraphicsModule!.BoardPatterns.Selected);
        Assert.Equal('X', (char)emulator.GetBuffer()[0, 0].Codepoint);
    }

    [AvaloniaFact]
    public void APlottedPictureReachesTheScreenThroughTheRealRenderer()
    {
        // The whole path, not just the plane: bytes to pixels through TerminalRenderer. A box in
        // dot-dash, which is what an ND plotting program draws its border with.
        var emulator = Terminal();

        Feed(emulator, Gs);
        Feed(emulator, Point(200, 200));
        Feed(emulator, new byte[] { Esc, (byte)'b' });
        Feed(emulator, Point(800, 200));
        Feed(emulator, Point(800, 600));
        Feed(emulator, Point(200, 600));
        Feed(emulator, Point(200, 200));
        Feed(emulator, Us);

        using var shot = RenderedScreenshot.Capture(emulator, "tdv2200-tek-dashed-box", saveZoom: 1);

        Assert.True(shot.HasAnyPixelDifferentFrom(shot.PixelAt(2, 2), 30),
            "the dashed box never reached the screen");
    }

    [AvaloniaFact]
    public void TextStillPrintsAfterAPlot()
    {
        // Leaving graph mode has to hand the terminal back. A label after a plot is how every
        // Tektronix program annotates its axes.
        var emulator = Terminal();
        // Without the TD720 board: with it fitted the text after US is drawn by the board into
        // the picture instead (Tdv2200BoardTextTests, measured on the real firmware 6 December 2026).
        emulator.GraphicsBoardFitted = false;

        Feed(emulator, Gs);
        Feed(emulator, Point(300, 300));
        Feed(emulator, Point(700, 300));
        Feed(emulator, Us);
        Feed(emulator, "SIN");

        using var shot = RenderedScreenshot.Capture(emulator, "tdv2200-tek-label", saveZoom: 1);

        // The cursor is parked at the last plotted point when graph mode ends, so the label starts
        // there rather than wherever the previous one finished.
        bool foundS = false;
        for (int row = 0; row < 24 && !foundS; row++)
        {
            for (int col = 0; col < 80; col++)
            {
                if (emulator.Buffer[row, col].Codepoint == 'S') { foundS = true; break; }
            }
        }

        Assert.True(foundS, "the label after the plot never reached the buffer");
    }

    [AvaloniaFact]
    public void TheLineTypeSurvivesLeavingAndReenteringGraphMode()
    {
        // A plotting program sets its style once and draws many curves, dropping to alpha between
        // them to print labels. Resetting the style on every US would silently solidify the lot.
        var emulator = Terminal();

        Feed(emulator, Gs);
        Feed(emulator, Point(100, 400));
        Feed(emulator, new byte[] { Esc, (byte)'d' });
        Feed(emulator, Us);
        Feed(emulator, Gs);

        Assert.Equal(4, emulator.GraphicsModule!.BoardPatterns.Selected);
    }
}
