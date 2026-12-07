//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The TD720 graphics board's own picture: 720 by 336 dots, each on or off.
/// </summary>
/// <remarks>
/// <para><b>Why RetroTerm keeps it</b></para>
/// The board writes every dot through one of three dot writers, chosen by the writing mode
/// (<c>ESC / n d</c>, F04C, table 08DD in board ROM 067141): mode 0 is OR (draw, 08EC), mode 1 is
/// AND with the inverted dot (erase, 08E7), mode 2 is XOR (invert, 08E3). Inverting needs to know
/// whether a dot is already on, and so do the board's cross-hair (it is drawn by inverting) and its
/// hard copy (it reads the picture back). So the picture is kept here as the board keeps it, and
/// the screen is painted from it. Ronny decided this on 7 December 2026, for the TDV 2200 graphics
/// layer only (docs\PLAN.md T7).
///
/// <para><b>Coordinates</b></para>
/// Board dots: x 0 to 719 from the left, y 0 to 335 from the BOTTOM, as the board's routines take
/// them. The board stores row 335 - y (09E1, LD HL,014F; SBC HL,DE) in four banks of 96-byte rows
/// (09F7-0A1D), and adds a column offset F2BB that the start-up code (0E2D) picks with the screen
/// timing, so that the dot the routines call x lands at the screen's x. None of that layout changes
/// which dot is which, so it is not copied here.
///
/// <para><b>What is not modelled</b></para>
/// A dot outside 0-719 by 0-335 is dropped. On the board such a write lands in memory the screen
/// does not show (a row holds 768 dots) or, for a far one, in another row; RetroTerm keeps only the
/// shown dots (BUGS.md B64).
/// </remarks>
public sealed class Td720Picture
{
    /// <summary>
    /// Dots across.
    /// </summary>
    public const int Width = 720;

    /// <summary>
    /// Dots up.
    /// </summary>
    public const int Height = 336;

    private readonly bool[] _dots = new bool[Width * Height];

    /// <summary>
    /// Called with a dot that has changed and its new state.
    /// </summary>
    /// <param name="x">
    /// The dot's x, 0 to 719.
    /// </param>
    /// <param name="y">
    /// The dot's y, 0 to 335 from the bottom.
    /// </param>
    /// <param name="lit">
    /// True when the dot is now on.
    /// </param>
    public delegate void DotChangedHandler(int x, int y, bool lit);

    /// <summary>
    /// Raised for every dot whose state changes.
    /// </summary>
    public event DotChangedHandler? DotChanged;

    /// <summary>
    /// Raised when the whole picture has been cleared at once.
    /// </summary>
    public event Action? Cleared;

    /// <summary>
    /// The writing mode, the board's F04C: 0 draws, 1 erases, 2 inverts.
    /// </summary>
    public int WritingMode { get; private set; }

    /// <summary>
    /// Sets the writing mode as <c>ESC / n d</c> does.
    /// </summary>
    /// <remarks>
    /// Board 07E9: <c>CP 3; RET NC</c>, so 3 and above leave the mode as it was.
    /// </remarks>
    /// <param name="mode">
    /// The new mode.
    /// </param>
    /// <returns>
    /// True when the mode was taken.
    /// </returns>
    public bool SetWritingMode(int mode)
    {
        if (mode < 0 || mode > 2) return false;
        WritingMode = mode;
        return true;
    }

    /// <summary>
    /// Whether a dot is on. A dot outside the picture is off.
    /// </summary>
    /// <param name="x">
    /// The dot's x.
    /// </param>
    /// <param name="y">
    /// The dot's y, from the bottom.
    /// </param>
    /// <returns>
    /// True when the dot is on.
    /// </returns>
    public bool IsLit(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height) return false;
        return _dots[(y * Width) + x];
    }

    /// <summary>
    /// Writes one dot through the current writing mode, as the board's dot writers do.
    /// </summary>
    /// <param name="x">
    /// The dot's x.
    /// </param>
    /// <param name="y">
    /// The dot's y, from the bottom.
    /// </param>
    public void WriteDot(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height) return;
        int index = (y * Width) + x;
        bool old = _dots[index];
        bool now = WritingMode switch
        {
            1 => false,     // 08E7: CPL; AND (HL)
            2 => !old,      // 08E3: XOR (HL)
            _ => true,      // 08EC: OR (HL)
        };

        if (now == old) return;
        _dots[index] = now;
        DotChanged?.Invoke(x, y, now);
    }

    /// <summary>
    /// Inverts one dot whatever the writing mode is, as the board's XOR writer 0ACB does when it
    /// is called directly (the blinking graphics-text mark, 09BA).
    /// </summary>
    /// <param name="x">
    /// The dot's x.
    /// </param>
    /// <param name="y">
    /// The dot's y, from the bottom.
    /// </param>
    public void InvertDot(int x, int y)
    {
        if ((uint)x >= Width || (uint)y >= Height) return;
        int index = (y * Width) + x;
        bool now = !_dots[index];
        _dots[index] = now;
        DotChanged?.Invoke(x, y, now);
    }

    /// <summary>
    /// Turns every dot off, as the board's erase of all four memory banks (0A5E) does.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_dots, 0, _dots.Length);
        Cleared?.Invoke();
    }
}
