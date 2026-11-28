//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading;
using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Fonts;

/// <summary>
/// Character shapes a host loaded dot by dot, each dot carrying its own colour: the 3270's
/// programmed symbols (Load Programmed Symbols, GA23-0059-4 p. 5-18 to 5-33), copied out of the
/// screen model for the renderer.
/// </summary>
/// <remarks>
/// <para><b>Why a copy</b></para>
/// The screen model (RetroIO's Display3270) is written on the session thread and the renderer
/// draws on the UI thread. A Load PS may give a set a new slot size, which replaces its dot array,
/// so reading the model straight from the UI thread could index an array of the wrong size. The
/// emulator copies each set here after a Load PS and swaps the whole set in as one reference, so the
/// renderer always sees one complete set, old or new, never half of each.
///
/// <para><b>How a cell names a symbol</b></para>
/// A cell drawn from a set carries <see cref="CharacterSet"/> and the codepoint
/// <see cref="CodepointFor"/> gives: a private-use character (U+E000 up) holding the set number
/// and the 3270 code. Unicode has no character for a shape the host drew, so a copy to the
/// clipboard gives a private-use character rather than a wrong letter.
///
/// <para><b>Colours</b></para>
/// Each dot is a plane mask, bit 0 blue, bit 1 red, bit 2 green, ORed when shown (p. 5-24), so a
/// dot's colour is the 3270 colour X'F0' + mask. The emulator hands its colours for X'F1' to X'F7'
/// over in <see cref="SetPlaneColours"/>. A single-plane set is drawn in the cell's own colour.
/// </remarks>
public sealed class DotSymbolStore
{
    /// <summary>
    /// The character-set number of a cell drawn from a programmed symbol set. 6 continues the
    /// run of TerminalEmulatorBase's numbers (5 is the System Operator symbol).
    /// </summary>
    public const byte CharacterSet = 6;

    /// <summary>
    /// The first private-use codepoint a symbol cell carries.
    /// </summary>
    public const uint FirstCodepoint = 0xE000;

    /// <summary>
    /// How many sets a store holds at most: one private-use page of 256 codes each fits U+E000 to
    /// U+F8FF 25 times over; 16 is far more than the six RetroIO has.
    /// </summary>
    public const int MaximumSets = 16;

    private readonly DotSymbolSet?[] _sets = new DotSymbolSet?[MaximumSets];
    private TerminalColor[] _planeColours = new TerminalColor[8];
    private int _generation;

    /// <summary>
    /// Gets a number that changes every time a set is replaced, so a renderer can drop shapes it
    /// built from the old dots.
    /// </summary>
    public int Generation => Volatile.Read(ref _generation);

    /// <summary>
    /// The codepoint a cell carries for one symbol.
    /// </summary>
    /// <param name="set">
    /// The set number, 0 to <see cref="MaximumSets"/> - 1.
    /// </param>
    /// <param name="code">
    /// The 3270 code, X'40' to X'FE'.
    /// </param>
    /// <returns>
    /// U+E000 + set x 256 + code.
    /// </returns>
    public static uint CodepointFor(int set, byte code) => FirstCodepoint + ((uint)set << 8) + code;

    /// <summary>
    /// Splits a codepoint from <see cref="CodepointFor"/> back into set and code.
    /// </summary>
    /// <param name="codepoint">
    /// The cell's codepoint.
    /// </param>
    /// <param name="set">
    /// The set number.
    /// </param>
    /// <param name="code">
    /// The 3270 code.
    /// </param>
    /// <returns>
    /// False when the codepoint is not one of ours.
    /// </returns>
    public static bool TrySplit(uint codepoint, out int set, out byte code)
    {
        uint offset = codepoint - FirstCodepoint;
        set = (int)(offset >> 8);
        code = (byte)offset;
        return codepoint >= FirstCodepoint && set < MaximumSets;
    }

    /// <summary>
    /// Gets one set as last published, or null when it has none.
    /// </summary>
    /// <param name="set">
    /// The set number.
    /// </param>
    /// <returns>
    /// The set, or null.
    /// </returns>
    public DotSymbolSet? Get(int set) => (uint)set < MaximumSets ? Volatile.Read(ref _sets[set]) : null;

    /// <summary>
    /// Replaces one set. Called on the session thread.
    /// </summary>
    /// <param name="set">
    /// The set number.
    /// </param>
    /// <param name="symbols">
    /// The new copy, or null for none.
    /// </param>
    public void Publish(int set, DotSymbolSet? symbols)
    {
        if ((uint)set >= MaximumSets)
        {
            throw new ArgumentOutOfRangeException(nameof(set), set, "a store holds sets 0 to " + (MaximumSets - 1));
        }

        Volatile.Write(ref _sets[set], symbols);
        Interlocked.Increment(ref _generation);
    }

    /// <summary>
    /// Sets the colour shown for each plane mask 1 to 7 (the 3270 colours X'F1' to X'F7').
    /// </summary>
    /// <param name="colours">
    /// Eight colours, index = mask; index 0 is not used.
    /// </param>
    public void SetPlaneColours(TerminalColor[] colours)
    {
        if (colours == null || colours.Length != 8)
        {
            throw new ArgumentException("eight colours, one per plane mask 0 to 7", nameof(colours));
        }

        var copy = new TerminalColor[8];
        Array.Copy(colours, copy, 8);
        Volatile.Write(ref _planeColours, copy);
        Interlocked.Increment(ref _generation);
    }

    /// <summary>
    /// The colour of a plane mask, 1 to 7.
    /// </summary>
    /// <param name="mask">
    /// The mask.
    /// </param>
    /// <returns>
    /// The colour.
    /// </returns>
    public TerminalColor PlaneColour(int mask) => Volatile.Read(ref _planeColours)[mask & 7];
}

/// <summary>
/// One copied programmed symbol set: every slot's dots, row by row from the top.
/// </summary>
public sealed class DotSymbolSet
{
    private readonly byte[] _dots;

    /// <summary>
    /// Creates a copy.
    /// </summary>
    /// <param name="width">
    /// Dots across a slot.
    /// </param>
    /// <param name="height">
    /// Dots down a slot.
    /// </param>
    /// <param name="triplePlane">
    /// True when every dot carries its own colour; false when a dot is only on or off and takes
    /// the cell's colour.
    /// </param>
    /// <param name="dots">
    /// The dots of codes X'40' to X'FE' in order, width x height each, one plane mask per dot. Kept,
    /// not copied: the caller hands over a new array.
    /// </param>
    public DotSymbolSet(int width, int height, bool triplePlane, byte[] dots)
    {
        if (width <= 0 || height <= 0 || dots == null || dots.Length != SlotCount * width * height)
        {
            throw new ArgumentException("the dots must be " + SlotCount + " slots of width x height", nameof(dots));
        }

        Width = width;
        Height = height;
        TriplePlane = triplePlane;
        _dots = dots;
    }

    /// <summary>
    /// The slots a set holds: codes X'40' to X'FE' (p. 5-18).
    /// </summary>
    public const int SlotCount = 191;

    /// <summary>
    /// The first code with a slot.
    /// </summary>
    public const byte FirstCode = 0x40;

    /// <summary>
    /// Gets the dots across a slot.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the dots down a slot.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets a value indicating whether each dot carries its own colour.
    /// </summary>
    public bool TriplePlane { get; }

    /// <summary>
    /// The plane mask of one dot: 0 off, else bit 0 blue, bit 1 red, bit 2 green.
    /// </summary>
    /// <param name="code">
    /// The 3270 code.
    /// </param>
    /// <param name="x">
    /// The column, 0 at the left.
    /// </param>
    /// <param name="y">
    /// The row, 0 at the top.
    /// </param>
    /// <returns>
    /// The mask; 0 outside the slot or for a code with no slot.
    /// </returns>
    public byte GetDot(byte code, int x, int y)
    {
        if (code < FirstCode || code > FirstCode + SlotCount - 1 || (uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            return 0;
        }

        return _dots[((((code - FirstCode) * Height) + y) * Width) + x];
    }
}
