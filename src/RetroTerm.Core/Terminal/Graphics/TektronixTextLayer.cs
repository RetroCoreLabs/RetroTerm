//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// One character written in Tektronix alpha mode: where its cell's lower-left corner is, in
/// 4096 by 3072 units, and which of the four sizes it was written in.
/// </summary>
public readonly struct TektronixCharacter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TektronixCharacter"/> struct.
    /// </summary>
    /// <param name="codepoint">
    /// The character.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell, 0 to 4095.
    /// </param>
    /// <param name="y">
    /// Bottom of the cell, 0 to 3071, 0 at the bottom of the screen.
    /// </param>
    /// <param name="size">
    /// 0 (large, ESC 8) to 3 (small, ESC ;).
    /// </param>
    public TektronixCharacter(uint codepoint, int x, int y, int size)
    {
        Codepoint = codepoint;
        X = x;
        Y = y;
        Size = size;
    }

    /// <summary>
    /// Gets the character.
    /// </summary>
    public uint Codepoint { get; }

    /// <summary>
    /// Gets the left edge of the cell, 0 to 4095.
    /// </summary>
    public int X { get; }

    /// <summary>
    /// Gets the bottom of the cell, 0 to 3071, 0 at the bottom of the screen.
    /// </summary>
    public int Y { get; }

    /// <summary>
    /// Gets the size, 0 (large) to 3 (small).
    /// </summary>
    public int Size { get; }
}

/// <summary>
/// The text a host has written in Tektronix alpha mode, kept with the picture rather than in the
/// VT text grid, as on a 4014 where the beam writes characters onto the same storage screen as the
/// vectors and they stay, at the size they were written in, until PAGE erases everything.
/// </summary>
/// <remarks>
/// <para>
/// Decided 10 December 2026: Tektronix text is drawn into the picture in the four Tektronix sizes,
/// with the tab's own font scaled to each (Ronny's choice; the 4014's own character shapes are not
/// available here). The cell sizes are xterm's (TektronixAlphaCursor). The renderer draws the
/// characters; this class only keeps them.
/// </para>
/// <para>
/// Written on the session pump thread, read by the renderer on the UI thread: every access takes
/// the lock, and <see cref="CopyTo"/> hands the renderer its own copy.
/// </para>
/// </remarks>
public sealed class TektronixTextLayer
{
    private readonly object _sync = new();
    private TektronixCharacter[] _items = new TektronixCharacter[256];
    private int _count;

    /// <summary>
    /// Gets a number that changes whenever the layer does, so a renderer can tell it has nothing
    /// new to draw.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Gets how many characters the layer holds.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_sync) return _count;
        }
    }

    /// <summary>
    /// Adds a character.
    /// </summary>
    /// <param name="character">
    /// The character and where it was written.
    /// </param>
    public void Add(TektronixCharacter character)
    {
        lock (_sync)
        {
            if (_count == _items.Length) Array.Resize(ref _items, _items.Length * 2);
            _items[_count++] = character;
            Version++;
        }
    }

    /// <summary>
    /// Erases everything (PAGE, or a VT340 erase of the whole bitmap).
    /// </summary>
    public void Clear()
    {
        lock (_sync)
        {
            _count = 0;
            Version++;
        }
    }

    /// <summary>
    /// Copies the characters out for drawing.
    /// </summary>
    /// <param name="destination">
    /// Grown when it is too small.
    /// </param>
    /// <returns>
    /// How many were copied.
    /// </returns>
    public int CopyTo(ref TektronixCharacter[] destination)
    {
        lock (_sync)
        {
            if (destination.Length < _count) destination = new TektronixCharacter[_items.Length];
            Array.Copy(_items, destination, _count);
            return _count;
        }
    }
}
