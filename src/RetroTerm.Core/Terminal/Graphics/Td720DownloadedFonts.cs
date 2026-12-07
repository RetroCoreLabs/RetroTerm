//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The TD720 graphics board's three sets of characters defined by the host (fonts 7, 8 and 9),
/// kept the way the board's RAM keeps them.
/// </summary>
/// <remarks>
/// <para><b>Read in the board's ROM, 7 December 2026</b></para>
/// Each set lives in its own bank of the board's RAM at E000 (0E69 puts F0A3 minus 7 into bits 3
/// and 4 of output port 0; any other font selects bank 0, so a definition made while a ROM font is
/// chosen goes into font 7's set). A bank holds:
///  - 96 character headers of six bytes at E000 + 6 times (code minus 20h): columns, rows, drop,
///    first block, last block, and how many bytes the last block holds.
///  - a store of 16-byte blocks at E240 + 16 times n, fifteen bytes of dots and a link to the next
///    block; 1329 chains blocks 1 to 220 into a free list headed at EFF0.
/// <para><b>What is kept here</b></para>
/// The dots of each character in order and how many blocks they take, so that the store fills up
/// where the board's does: a byte that needs a new block when none is free is refused (14A7 returns
/// 0), and freeing a character gives all its blocks back (13D8). Block numbers and links are not
/// kept, because nothing outside the store can see them.
/// <para><b>Not shown</b></para>
/// 1329 links blocks 0 to 219 onward and leaves block 220's link as the RAM had it. The start-up
/// code clears E000 to FFFF (0E98) in the bank selected then, so there the link is 0 and the store
/// holds 220 blocks; in the other two banks the start-up clear is not shown, and 220 is taken for
/// them too.
/// </remarks>
public sealed class Td720DownloadedFonts
{
    private readonly Entry[][] _sets;
    private readonly int[] _freeBlocks;

    // The board's copy buffer at F0BF: 1719-176C copies every block of the character about to be
    // drawn here, fifteen bytes each, and the drawing reads its dots from it. It is not cleared
    // between characters, so a character with fewer bytes than its size needs is drawn with the
    // rest of the previous one's. 63 by 63 dots, the largest header, need 497 bytes.
    private readonly byte[] _drawBuffer = new byte[512];

    /// <summary>
    /// Characters per set: codes 20h to 7Fh (1389 clears 60h headers).
    /// </summary>
    public const int Characters = 96;

    /// <summary>
    /// Blocks in one bank's store (1329: 0DCh links).
    /// </summary>
    public const int Blocks = 220;

    /// <summary>
    /// Bytes of dots in one block; the sixteenth byte is the link.
    /// </summary>
    public const int BlockBytes = 15;

    /// <summary>
    /// Creates three empty sets, as the board starts.
    /// </summary>
    public Td720DownloadedFonts()
    {
        _sets = new Entry[3][];
        _freeBlocks = new int[3];
        for (int set = 0; set < 3; set++)
        {
            _sets[set] = new Entry[Characters];
            for (int i = 0; i < Characters; i++) _sets[set][i] = new Entry();
        }

        Clear();
    }

    /// <summary>
    /// Empties all three sets (the start-up loop 12C8 runs 1329 and 1389 in each bank).
    /// </summary>
    public void Clear()
    {
        for (int set = 0; set < 3; set++) ClearSet(set);
    }

    /// <summary>
    /// Empties one set: every character undefined and every block free (1329 then 1389).
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2 for fonts 7 to 9.
    /// </param>
    public void ClearSet(int set)
    {
        Entry[] entries = _sets[set];
        for (int i = 0; i < Characters; i++) entries[i].Reset();
        _freeBlocks[set] = Blocks;
    }

    /// <summary>
    /// Starts a new definition of one character: frees its old dots and stores its size and drop.
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h, 0 to 95.
    /// </param>
    /// <param name="columns">
    /// Header byte 0, the dots across.
    /// </param>
    /// <param name="rows">
    /// Header byte 1, the rows.
    /// </param>
    /// <param name="drop">
    /// Header byte 2, how many rows the character is drawn lower (negative is lower).
    /// </param>
    public void Begin(int set, int index, int columns, int rows, int drop)
    {
        Entry entry = _sets[set][index];
        _freeBlocks[set] += entry.Blocks;
        entry.Reset();

        // 1440 clears each block it hands out (1BEC, fifteen zeros), so the unused end of the
        // last block reads as zero.
        System.Array.Clear(entry.Dots, 0, entry.Dots.Length);
        entry.Columns = columns;
        entry.Rows = rows;
        entry.Drop = drop;
    }

    /// <summary>
    /// Adds one byte of dots to a character, taking a new block when the last one is full.
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    /// <param name="value">
    /// The byte.
    /// </param>
    /// <returns>
    /// False when a block was needed and none was free; the byte is then not stored.
    /// </returns>
    public bool Append(int set, int index, byte value)
    {
        Entry entry = _sets[set][index];
        if (entry.Length == entry.Blocks * BlockBytes)
        {
            if (_freeBlocks[set] == 0) return false;
            _freeBlocks[set]--;
            entry.Blocks++;
            if (entry.Dots.Length < entry.Blocks * BlockBytes)
            {
                System.Array.Resize(ref entry.Dots, entry.Blocks * BlockBytes * 2);
            }
        }

        entry.Dots[entry.Length++] = value;
        return true;
    }

    /// <summary>
    /// Whether a character is defined: it holds at least one block (16DB tests the first block).
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    /// <returns>
    /// True when the board would draw it.
    /// </returns>
    public bool IsDefined(int set, int index) => _sets[set][index].Blocks > 0;

    /// <summary>
    /// The dots across a character (header byte 0).
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    /// <returns>
    /// The column count.
    /// </returns>
    public int Columns(int set, int index) => _sets[set][index].Columns;

    /// <summary>
    /// The rows of a character (header byte 1).
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    /// <returns>
    /// The row count.
    /// </returns>
    public int Rows(int set, int index) => _sets[set][index].Rows;

    /// <summary>
    /// How many rows lower the character is drawn (header byte 2, signed).
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    /// <returns>
    /// The drop; negative is lower.
    /// </returns>
    public int Drop(int set, int index) => _sets[set][index].Drop;

    /// <summary>
    /// How many blocks are free in one set's store.
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <returns>
    /// The free block count.
    /// </returns>
    public int FreeBlocks(int set) => _freeBlocks[set];

    /// <summary>
    /// Copies a character's blocks into the board's drawing buffer, as 1719-176C does before
    /// every character drawn from a downloaded set.
    /// </summary>
    /// <param name="set">
    /// The set, 0 to 2.
    /// </param>
    /// <param name="index">
    /// The character code minus 20h.
    /// </param>
    public void LoadForDrawing(int set, int index)
    {
        Entry entry = _sets[set][index];
        int count = entry.Blocks * BlockBytes;
        if (count > _drawBuffer.Length) count = _drawBuffer.Length;
        System.Array.Copy(entry.Dots, _drawBuffer, count);
    }

    /// <summary>
    /// Whether one dot of the character last loaded is lit.
    /// </summary>
    /// <param name="columns">
    /// The character's dots across.
    /// </param>
    /// <param name="column">
    /// From the left, 0 up.
    /// </param>
    /// <param name="rowFromBottom">
    /// From the bottom row, 0 up.
    /// </param>
    /// <returns>
    /// True when lit.
    /// </returns>
    /// <remarks>
    /// The dots are one bit stream in the ROM fonts' order: the bottom row first, left to right,
    /// starting at bit 6 of the first byte and then eight bits a byte (the definition fills the
    /// first byte from mask 40h, 160E, and the rest from 80h, 16A0). The board copies the blocks
    /// to F0BF (1719-176C, see LoadForDrawing) and draws from there, so a dot past the stored
    /// bytes is whatever that buffer still holds.
    /// </remarks>
    public bool IsLit(int columns, int column, int rowFromBottom)
    {
        int bit = (rowFromBottom * columns) + column + 1;
        return (_drawBuffer[bit >> 3] & (0x80 >> (bit & 7))) != 0;
    }

    private sealed class Entry
    {
        public byte[] Dots = new byte[BlockBytes];

        public int Length;

        public int Blocks;

        public int Columns;

        public int Rows;

        public int Drop;

        public void Reset()
        {
            Length = 0;
            Blocks = 0;
            Columns = 0;
            Rows = 0;
            Drop = 0;
        }
    }
}
