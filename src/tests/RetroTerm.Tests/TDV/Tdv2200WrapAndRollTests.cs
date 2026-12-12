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

    [Theory]
    [InlineData(0x20, 0x20)]
    [InlineData(0x40, 0x40)]
    [InlineData(0x38, 0x6F)]
    [InlineData(0x39, 0x20)]
    [InlineData(0x25, 0x2A)]
    public void ADleAddressOffTheScreenIsIgnored(byte row, byte column)
    {
        // DLE (266A) takes each byte AND 7Fh as the row and the column (0 = the first), and
        // set_cursor_checked (2442) moves only to row 1-25, column 1-80, else does nothing at all.
        // Spec cases A/B-dle-2020, -4040, -386F, -3920, -252A.
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x10, row, column, (byte)'Z' });

        Assert.Equal('Z', (char)CodeAt(emulator, 0, 0));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(1, emulator.Cursor.Column);
    }

    [Fact]
    public void ADleAddressOnTheScreenMovesTheCursor()
    {
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x10, 0x18, 0x4F, (byte)'Z' }); // row 25, column 80

        Assert.Equal('Z', (char)CodeAt(emulator, 24, 79));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EotErasesTheLineAndPutsTheCursorInColumnOne(bool stateA)
    {
        // EOT (24C0): cursor to column 1, then clear_row_h on the cursor row - in both set-up
        // states. Spec cases A/B-c0-top-04 and A/B-c0-mid-04.
        var emulator = Build();
        if (stateA) emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[62l\u001b[66l"));
        emulator.ProcessData(new byte[] { 0x19, (byte)'A', (byte)'A', (byte)'A', (byte)'A', 0x04, (byte)'Z' });

        Assert.Equal('Z', (char)CodeAt(emulator, 0, 0));
        for (int column = 1; column < 80; column++) Assert.Equal(0u, CodeAt(emulator, 0, column));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(1, emulator.Cursor.Column);
    }

    [Fact]
    public void EmErasesThePageAndHomesTheCursor()
    {
        // EM (26C2): jump_clear_screen_and_home. Spec cases A/B-c0-top-19 and A/B-c0-mid-19.
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x0B, (byte)'A', (byte)'A', (byte)'A', (byte)'A', 0x19, (byte)'Z' });

        Assert.Equal('Z', (char)CodeAt(emulator, 0, 0));
        Assert.Equal(0u, CodeAt(emulator, 1, 0));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(1, emulator.Cursor.Column);
    }

    [Theory]
    [InlineData(0xE1, 0x61)] // the 7-bit 'a'
    [InlineData(0xC1, 0x41)] // the 7-bit 'A'
    [InlineData(0xA0, 0x20)] // the 7-bit space
    public void InSgrModeAHighByteIsItsSevenBitByte(byte high, int seven)
    {
        // U93 2333: a byte of 80h and up loses bit 7 (5814); with Graphic Rendition Mode SGR
        // (5F24 = 2, state B) the 7-bit byte goes back to the ordinary byte handler (2367 ->
        // 2320). Spec cases B-high-E1, B-high-C1, B-high-A0.
        var emulator = Build();
        emulator.ProcessData(new byte[] { (byte)'A', high, (byte)'B' });

        Assert.Equal((uint)seven, CodeAt(emulator, 0, 1));
        Assert.Equal('B', (char)CodeAt(emulator, 0, 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHighFFIsDropped(bool stateA)
    {
        // FFh is 7Fh without bit 7, and 7Fh is dropped (2367 in SGR mode, 25FC in attribute
        // mode). Spec cases A/B-high-FF.
        var emulator = Build();
        if (stateA) emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[62l\u001b[66l"));
        emulator.ProcessData(new byte[] { 0x19, (byte)'A', 0xFF, (byte)'B' });

        Assert.Equal('B', (char)CodeAt(emulator, 0, 1));
    }

    [Fact]
    public void InAttributeModeSoYSiWritesAMarkThatGovernsTheCellsAfterIt()
    {
        // U93 25AB -> 25C2 -> 25F2: SO starts the attribute loop, Y 40h-4Fh is inverse (V 1), the
        // mark is code 11h with attribute 0Fh, and the main loop (2251) gives the cells after it
        // V. Spec case A-so-si.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[62l\u001b[66l"));
        emulator.ProcessData(new byte[] { 0x19, (byte)'A', 0x0E, (byte)'B', 0x0F, (byte)'C' });

        emulator.Buffer.TryGetCell(0, 1, out var mark);
        Assert.Equal(0x11u, mark.Codepoint);
        Assert.Equal(CharacterAttributes.Hidden, mark.Attributes);
        emulator.Buffer.TryGetCell(0, 2, out var c);
        Assert.Equal('C', (char)c.Codepoint);
        Assert.Equal(CharacterAttributes.Reverse, c.Attributes);
        emulator.Buffer.TryGetCell(5, 40, out var later);
        Assert.Equal(CharacterAttributes.Reverse, later.Attributes);
    }

    [Theory]
    [InlineData("1", CharacterAttributes.None)]          // bold is not in the table: skipped
    [InlineData("3", CharacterAttributes.None)]
    [InlineData("5;0", CharacterAttributes.Blink)]       // 0 ORs in nothing, it does not reset
    [InlineData("1;4", CharacterAttributes.Underline)]
    [InlineData("2;4;5", CharacterAttributes.None)]      // 0Eh is thrown away
    public void SgrFollowsTheFirmwaresTable(string sgr, CharacterAttributes expected)
    {
        // csi_m (U93 3B3A) with its table at 3BA1: 0 -> 0, 2 -> 2, 4 -> 4, 5 -> 8, 7 -> 1.
        // Spec cases B-sgr-1, -3, -pair-5-0, -pair-1-4.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[" + sgr + "mA"));

        emulator.Buffer.TryGetCell(0, 0, out var cell);
        Assert.Equal(expected, cell.Attributes);
    }

    [Theory]
    [InlineData((byte)'A', 0x141)] // page 1, code 41h
    [InlineData((byte)'C', 0x1C1)] // page 1, offset 80h
    [InlineData((byte)'H', 0x201)] // page 2, offset C0h: 41h + C0h wraps to 01h
    [InlineData((byte)'L', 0x301)] // page 3
    [InlineData((byte)'J', 0x381)] // page 3, offset 40h: the last quarter of the ROM
    public void EscALetterWritesOneCharacterFromItsGraphicPage(byte letter, int expectedGlyph)
    {
        // U93 2996 -> 29A8 -> 2A16: code (c - 20h + offset) on page (n - 1) / 4 + 1. Spec cases
        // B-esc-41, -43, -48, -4C. The expected value is the glyph: page x 100h + code.
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1B, letter, (byte)'a', (byte)'b' });

        int[] start = { 0, 0x380, 0x80, 0x100, 0x180, 0x200, 0x280, 0x300 };
        emulator.Buffer.TryGetCell(0, 0, out var cell);
        Assert.True(TdvCharacterGenerator.HasRomCode(cell));
        int glyph = start[cell.FontNumber] + TdvCharacterGenerator.RomCode(cell);
        Assert.Equal(expectedGlyph, glyph);
        Assert.Equal('b', (char)CodeAt(emulator, 0, 1)); // only one byte is taken
    }

    [Fact]
    public void EscCaretWritesAPrivacyMessageOnRowTwentyFiveAndHoldsWhatFollows()
    {
        // U93 2746 -> 28F5: row 25 gets H I, ESC \ ends the message and Z waits for CLEAR.
        // Spec case B-esc-privacy.
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1B, 0x5E, (byte)'H', (byte)'I', 0x1B, 0x5C, (byte)'Z' });

        Assert.Equal('H', (char)CodeAt(emulator, 24, 0));
        Assert.Equal('I', (char)CodeAt(emulator, 24, 1));
        Assert.NotEqual('Z', (char)CodeAt(emulator, 0, 0));
        Assert.Equal(24, emulator.Cursor.Row);
        Assert.Equal(2, emulator.Cursor.Column);

        Assert.True(emulator.PressClearKey());
        Assert.Equal('Z', (char)CodeAt(emulator, 0, 0)); // CLEAR puts the cursor back and replays Z
    }

    [Theory]
    [InlineData('L')]
    [InlineData('M')]
    public void InsertAndDeleteLineLeaveTheCursorInItsColumn(char final)
    {
        // U93 3901 / 3906: the cursor is read, never moved. Spec cases B-csi-4C, B-csi-4D.
        var emulator = Build();
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[2;4H\u001b[" + final));

        Assert.Equal(1, emulator.Cursor.Row);
        Assert.Equal(3, emulator.Cursor.Column);
    }

    [Fact]
    public void CtrlF4IsTheClearKeyTheRomWaitsFor()
    {
        // keyboard code FBh (Tdv4580KeyboardTables, F54 with Ctrl); U93 293E waits for it.
        Assert.True(TDV2200Emulator.IsClearKey("F54", shift: false, ctrl: true));
        Assert.False(TDV2200Emulator.IsClearKey("F54", shift: false, ctrl: false));
    }

    [Theory]
    [InlineData((byte)'a', 0x11)] // 50h-6Fh: b - 50h
    [InlineData((byte)'0', 0x80)] // 30h-4Fh: b + 50h
    public void EscOWritesAPageZeroCharacter(byte b, int expectedGlyph)
    {
        // U93 28D1. Spec cases B-esc-4F and B-esc-O-two.
        var emulator = Build();
        emulator.ProcessData(new byte[] { 0x1B, (byte)'O', b, (byte)'b' });

        int[] start = { 0, 0x380, 0x80, 0x100, 0x180, 0x200, 0x280, 0x300 };
        emulator.Buffer.TryGetCell(0, 0, out var cell);
        Assert.True(TdvCharacterGenerator.HasRomCode(cell));
        Assert.Equal(expectedGlyph, start[cell.FontNumber] + TdvCharacterGenerator.RomCode(cell));
        Assert.Equal('b', (char)CodeAt(emulator, 0, 1));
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
