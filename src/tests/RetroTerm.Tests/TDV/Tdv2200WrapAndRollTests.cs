//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2200's end of line and its FF, read in the main board ROM (U32, Ghidra program
/// TDV2200-9S-main) and measured by the shared spec (host-sequences.json, B61).
/// </summary>
/// <remarks>
/// After a character the firmware moves the cursor right (94C8 -> 0073); at column 80 it reads
/// set-up byte 5F23, End of Line Wrap, and with 0 (Stop, the factory value) it returns and the
/// cursor stays, so the next character overwrites column 80 (94E3-94EB). FF (259A) rolls the screen
/// up one row through 955B and leaves the cursor where it was. Spec cases A/B-col79-two,
/// A/B-row24-col79, B-c0-top-0C and B-c0-mid-0C.
/// </remarks>
public class Tdv2200WrapAndRollTests
{
    private static TDV2200Emulator Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { 0x19 }); // EM: erase the page, cursor home
        return emulator;
    }

    private static uint CodeAt(TDV2200Emulator emulator, int row, int column)
    {
        emulator.Buffer.TryGetCell(row, column, out TerminalCell cell);
        return cell.Codepoint;
    }

    [Fact]
    public void AtColumnEightyTheNextCharacterOverwritesItAndTheCursorStays()
    {
        var emulator = Build();
        var bytes = new byte[81];
        for (int i = 0; i < 79; i++) bytes[i] = (byte)'A';
        bytes[79] = (byte)'B';
        bytes[80] = (byte)'C';
        emulator.ProcessData(bytes);

        Assert.Equal('C', (char)CodeAt(emulator, 0, 79));
        Assert.Equal(0u, CodeAt(emulator, 1, 0));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(79, emulator.Cursor.Column);
    }

    [Fact]
    public void FormFeedRollsTheScreenUpAndLeavesTheCursor()
    {
        var emulator = Build();
        for (int i = 0; i < 12; i++) emulator.ProcessData(new byte[] { 0x0B }); // VT: cursor down
        emulator.ProcessData(new byte[] { (byte)'A', (byte)'A', (byte)'A', (byte)'A', 0x0C, (byte)'Z' });

        Assert.Equal('A', (char)CodeAt(emulator, 11, 0));
        Assert.Equal('Z', (char)CodeAt(emulator, 12, 4));
        Assert.Equal(0u, CodeAt(emulator, 12, 0));
        Assert.Equal(12, emulator.Cursor.Row);
        Assert.Equal(5, emulator.Cursor.Column);
    }
}
