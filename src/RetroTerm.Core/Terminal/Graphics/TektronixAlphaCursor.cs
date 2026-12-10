//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The position a 4014 keeps for its beam and its alpha (text) cursor, which are one and the same,
/// moved by vectors, by printed characters and by BS, LF, VT, CR and PAGE.
/// </summary>
/// <remarks>
/// <para>
/// The rules are xterm's, read in xterm 406 Tekproc.c (TCursorBack, TCursorForward, TCursorUp,
/// TCursorDown, TekPage, CASE_CR and the TekChar table), 10 December 2026. xterm is the terminal
/// vttest's Tektronix tests were written against, and the 4014 user manual here has no text layer
/// yet, so its own margin rules are NOT checked against this.
/// </para>
/// <para>
/// Why it matters: vttest finds the screen size by sending ESC FF then BS (which wraps to the far
/// right) and ESC FF then LF, asking ESC ENQ after each, and scales every point it draws from the
/// answers. RetroTerm answered 0 and 779 to both, so vttest's "mouse clicks, drawing lines between"
/// test drew each line a quarter of the way to the click (Ronny's report, 10 December 2026).
/// xterm answers x 1022 and y 726.
/// </para>
/// <para>
/// Positions are held in 4096 by 3072 units, as xterm holds them; a 10-bit address is four of them.
/// A 4014 has two margins: margin 2 starts half way across the screen, and the cursor goes there when
/// it runs off the top or the bottom.
/// </para>
/// </remarks>
public sealed class TektronixAlphaCursor
{
    /// <summary>
    /// Width of the address space in the units this class keeps.
    /// </summary>
    public const int FullWidth = 4096;

    // Per size, large first (ESC 8 to ESC ;): character width, line height, characters per line,
    // lines. xterm 406 Tekproc.c, TekChar.
    private static readonly int[] HorizontalSize = { 56, 51, 34, 31 };
    private static readonly int[] VerticalSize = { 88, 82, 53, 48 };
    private static readonly int[] CharactersPerLine = { 74, 81, 121, 133 };
    private static readonly int[] Lines = { 35, 38, 58, 64 };

    private int _size;

    /// <summary>
    /// Initializes a new instance of the <see cref="TektronixAlphaCursor"/> class, at home.
    /// </summary>
    public TektronixAlphaCursor()
    {
        Page();
    }

    /// <summary>
    /// Gets the X position, 0 to 4095.
    /// </summary>
    public int X { get; private set; }

    /// <summary>
    /// Gets the Y position, 0 to 3071, 0 at the bottom.
    /// </summary>
    public int Y { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the cursor is in margin 2, the right half of the screen.
    /// </summary>
    public bool InSecondMargin { get; private set; }

    /// <summary>
    /// Gets the character size in force, 0 (large) to 3 (small).
    /// </summary>
    public int Size => _size;

    /// <summary>
    /// Gets the X position as a 10-bit address, as ESC ENQ reports it (xterm TekEnq shifts by 2).
    /// </summary>
    public int ReportX => X >> 2;

    /// <summary>
    /// Gets the Y position as a 10-bit address.
    /// </summary>
    public int ReportY => Y >> 2;

    /// <summary>
    /// Selects the character size, 0 (large, ESC 8) to 3 (small, ESC ;).
    /// </summary>
    /// <param name="size">
    /// The size; anything else is ignored, as xterm rings the bell and keeps the old one.
    /// </param>
    public void SetSize(int size)
    {
        if (size >= 0 && size < HorizontalSize.Length) _size = size;
    }

    /// <summary>
    /// PAGE (ESC FF): top line, left edge, margin 1.
    /// </summary>
    /// <remarks>
    /// xterm homes with the page's size (TEKHOME uses page.fontsize), which only its menu changes, so
    /// home is always on the large size's top line: (35 - 1) times 88.
    /// </remarks>
    public void Page()
    {
        X = 0;
        Y = (Lines[0] - 1) * VerticalSize[0];
        InSecondMargin = false;
    }

    /// <summary>
    /// The beam moved to a plotted point.
    /// </summary>
    /// <param name="x10">
    /// X as a 10-bit address, 0 to 1023.
    /// </param>
    /// <param name="y10">
    /// Y as a 10-bit address, 0 to 779.
    /// </param>
    public void MoveTo(int x10, int y10)
    {
        X = x10 << 2;
        Y = y10 << 2;
    }

    /// <summary>
    /// CR: the left edge of the current margin.
    /// </summary>
    public void CarriageReturn()
    {
        X = InSecondMargin ? FullWidth / 2 : 0;
    }

    /// <summary>
    /// BS: one character back; past the margin's left edge it goes to the last column of the line
    /// above, and above the top line it goes to the bottom of the other margin (xterm TCursorBack).
    /// </summary>
    public void Back()
    {
        int h = HorizontalSize[_size];
        int v = VerticalSize[_size];
        X -= h;
        if ((!InSecondMargin && X < 0) || (InSecondMargin && X < FullWidth / 2))
        {
            int line = ((Y + (v - 1)) / v) + 1;
            if (line >= Lines[_size])
            {
                InSecondMargin = !InSecondMargin;
                line = 0;
            }

            Y = line * v;
            X = (CharactersPerLine[_size] - 1) * h;
        }
    }

    /// <summary>
    /// A printed character or SP: one character on; past the right edge it goes to the start of the
    /// line below, and below the bottom line to the top of the other margin (xterm TCursorForward).
    /// </summary>
    public void Forward()
    {
        int v = VerticalSize[_size];
        X += HorizontalSize[_size];
        if (X > FullWidth)
        {
            int line = (Y / v) - 1;
            if (line < 0)
            {
                InSecondMargin = !InSecondMargin;
                line = Lines[_size] - 1;
            }

            Y = line * v;
            X = InSecondMargin ? FullWidth / 2 : 0;
        }
    }

    /// <summary>
    /// LF: one line down; below the bottom line it goes to the top line of the other margin
    /// (xterm TCursorDown).
    /// </summary>
    public void Down()
    {
        int v = VerticalSize[_size];
        int line = (Y / v) - 1;
        if (line < 0)
        {
            line = Lines[_size] - 1;
            SwapMargin();
        }

        Y = line * v;
    }

    /// <summary>
    /// VT: one line up; above the top line it goes to the bottom line of the other margin
    /// (xterm TCursorUp).
    /// </summary>
    public void Up()
    {
        int v = VerticalSize[_size];
        int line = ((Y + (v - 1)) / v) + 1;
        if (line >= Lines[_size])
        {
            line = 0;
            SwapMargin();
        }

        Y = line * v;
    }

    // Changing margin keeps the column, moved into the other half (xterm TCursorUp/TCursorDown).
    private void SwapMargin()
    {
        InSecondMargin = !InSecondMargin;
        if (InSecondMargin)
        {
            if (X < FullWidth / 2) X += FullWidth / 2;
        }
        else if (X >= FullWidth / 2)
        {
            X -= FullWidth / 2;
        }
    }
}
