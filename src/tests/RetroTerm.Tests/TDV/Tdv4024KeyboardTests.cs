//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2215's own keyboard, Tandberg keyboard 4024, against its layout file, and its CLEAR key
/// (G13, code FBh) ending a 2215 privacy message.
/// </summary>
/// <remarks>
/// The expected table is the layout file "Keyboard Layout-Definitions 961292 2.txt" (Tandberg
/// ROM-Files folder "TDV-2200 Keyboard 4024"), lines 35 to 157, written out here because the file is
/// not in this repository and CI cannot read it. Each row names its line. -1 is "(00)", not used. A
/// row with one code across Normal and Shift has it in both.
/// </remarks>
[Collection("TDVKeyBinding")]
public class Tdv4024KeyboardTests
{
    private const int VkO = 0x4F;

    public Tdv4024KeyboardTests()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
    }

    /// <summary>
    /// Position, Normal, Shift, Ctrl, in the file's order.
    /// </summary>
    private static readonly (string Position, int Normal, int Shift, int Ctrl)[] LayoutFile =
    {
        ("B0", -1, -1, -1), // line 35: (no name, nothing used)
        ("A5", 0x20, 0x20, 0x00), // line 36: Space
        ("E10", 0x30, 0x5F, 0x1F), // line 37: 0 []
        ("E1", 0x31, 0x21, -1), // line 38: 1 !
        ("E2", 0x32, 0x22, -1), // line 39: 2 \"
        ("E3", 0x33, 0x23, -1), // line 40: 3 #
        ("E4", 0x34, 0x24, -1), // line 41: 4 $
        ("E5", 0x35, 0x25, -1), // line 42: 5 %
        ("E6", 0x36, 0x26, -1), // line 43: 6 &
        ("E7", 0x37, 0x27, -1), // line 44: 7 '
        ("E8", 0x38, 0x28, -1), // line 45: 8 (
        ("E9", 0x39, 0x29, -1), // line 46: 9 )
        ("C12", 0x3A, 0x2A, -1), // line 47: : *
        ("D12", 0x3B, 0x2B, -1), // line 48: ; +
        ("B8", 0x2C, 0x3C, -1), // line 49: , <
        ("E11", 0x2D, 0x3D, -1), // line 50: - =
        ("B9", 0x2E, 0x3E, -1), // line 51: . >
        ("B10", 0x2F, 0x3F, -1), // line 52: / ?
        ("E13", 0x40, 0x60, 0x00), // line 53: @ `
        ("C1", 0x61, 0x41, 0x01), // line 54: A
        ("B5", 0x62, 0x42, 0x02), // line 55: B
        ("B3", 0x63, 0x43, 0x03), // line 56: C
        ("C3", 0x64, 0x44, 0x04), // line 57: D
        ("D3", 0x65, 0x45, 0x05), // line 58: E
        ("C4", 0x66, 0x46, 0x06), // line 59: F
        ("C5", 0x67, 0x47, 0x07), // line 60: G
        ("C6", 0x68, 0x48, 0x08), // line 61: H
        ("D8", 0x69, 0x49, 0x09), // line 62: I
        ("C7", 0x6A, 0x4A, 0x0A), // line 63: J
        ("C8", 0x6B, 0x4B, 0x0B), // line 64: K
        ("C9", 0x6C, 0x4C, 0x0C), // line 65: L
        ("B7", 0x6D, 0x4D, 0x0D), // line 66: M
        ("B6", 0x6E, 0x4E, 0x0E), // line 67: N
        ("D9", 0x6F, 0x4F, 0x0F), // line 68: O
        ("D10", 0x70, 0x50, 0x10), // line 69: P
        ("D1", 0x71, 0x51, 0x11), // line 70: Q
        ("D4", 0x72, 0x52, 0x12), // line 71: R
        ("C2", 0x73, 0x53, 0x13), // line 72: S
        ("D5", 0x74, 0x54, 0x14), // line 73: T
        ("D7", 0x75, 0x55, 0x15), // line 74: U
        ("B4", 0x76, 0x56, 0x16), // line 75: V
        ("D2", 0x77, 0x57, 0x17), // line 76: W
        ("B2", 0x78, 0x58, 0x18), // line 77: X
        ("D6", 0x79, 0x59, 0x19), // line 78: Y
        ("B1", 0x7A, 0x5A, 0x1A), // line 79: Z
        ("C11", 0x7B, 0x5B, 0x1B), // line 80: Æ
        ("C10", 0x7C, 0x5C, 0x1C), // line 81: Ø
        ("D11", 0x7D, 0x5D, 0x1D), // line 82: Å
        ("E12", 0x5E, 0x7E, 0x1E), // line 83: ^ |
        ("G0", 0x7F, 0x7F, -1), // line 84: DEL
        ("G50", 0x80, 0x80, -1), // line 85: ---
        ("F50", 0x81, 0x81, -1), // line 86: ---
        ("E50", 0x82, 0x82, -1), // line 87: ---
        ("D50", 0x83, 0x83, -1), // line 88: ---
        ("C50", 0x84, 0x84, -1), // line 89: ---
        ("B50", 0x85, 0x85, -1), // line 90: ---
        ("A50", 0x86, 0x86, -1), // line 91: ---
        ("F47", 0x87, 0x87, -1), // line 92: ---
        ("E48", 0x88, 0xD7, -1), // line 93: ---
        ("F48", 0x89, 0x89, -1), // line 94: ---
        ("F49", 0x8A, 0x8A, -1), // line 95: ---
        ("E51", 0x8B, 0x8B, -1), // line 96: ---
        ("E52", 0x8C, 0x8C, -1), // line 97: ---
        ("E53", 0x8D, 0x8D, -1), // line 98: ---
        ("E54", 0x8E, 0x8E, -1), // line 99: ---
        ("E14", 0x8F, 0x8F, -1), // line 100: ---
        ("D99", 0x90, 0x90, -1), // line 101: ---
        ("C99", 0x91, 0x91, -1), // line 102: ---
        ("G51", -1, 0x93, -1), // line 103: --- (written "G53" in the file; key 2Fh, G51, in the ROM: 52Fh = 93h)
        ("E47", 0x96, 0x96, -1), // line 104: ---
        ("E49", 0x97, 0x97, -1), // line 105: ---
        ("A49", 0x99, 0x99, -1), // line 106: TABRight
        ("D13", 0x9A, 0x9A, -1), // line 107: LF
        ("F54", 0x9B, 0x9B, -1), // line 108: CSI
        ("F52", 0x9C, 0x9C, -1), // line 109: ---
        ("F51", 0x9D, 0x9D, -1), // line 110: ---
        ("G1", 0xA0, 0xA8, -1), // line 111: P1
        ("G2", 0xA1, 0xA9, -1), // line 112: P2
        ("G3", 0xA2, 0xAA, -1), // line 113: P3
        ("G4", 0xA3, 0xAB, -1), // line 114: P4
        ("G5", 0xA4, 0xAC, -1), // line 115: P5
        ("G6", 0xA5, 0xAD, -1), // line 116: P6
        ("G7", 0xA6, 0xAE, -1), // line 117: P7
        ("G8", 0xA7, 0xAF, -1), // line 118: P8
        ("G12", 0xB0, 0xB0, -1), // line 119: INSCHAR
        ("C48", 0xB1, 0xB1, -1), // line 120: Up
        ("A48", 0xB2, 0xB2, -1), // line 121: Down
        ("B49", 0xB3, 0xB3, -1), // line 122: Right
        ("B47", 0xB4, 0xB4, -1), // line 123: Left
        ("B48", 0xB8, 0xB8, -1), // line 124: Home
        ("G10", 0xBC, 0xBC, -1), // line 125: INSLINE
        ("G9", 0xBD, 0xBD, -1), // line 126: DELLINE
        ("G11", 0xC0, 0xC0, -1), // line 127: DELCHAR
        ("C47", 0xC3, 0xC3, -1), // line 128: RollUp
        ("C49", 0xC4, 0xC4, -1), // line 129: RollDown
        ("D47", 0xC5, 0xC5, -1), // line 130: ---
        ("D49", 0xC6, 0xC6, -1), // line 131: ---
        ("A47", 0xCA, 0xCA, -1), // line 132: TABLeft
        ("C13", 0xCD, 0xCD, -1), // line 133: CR
        ("D48", 0xCE, 0xCF, -1), // line 134: SO SI
        ("F53", 0xDB, 0xDB, -1), // line 135: ESC
        ("A51", 0xE0, 0xE0, -1), // line 136: 0 (np)
        ("B51", 0xE1, 0xE1, -1), // line 137: 1 (np)
        ("B52", 0xE2, 0xE2, -1), // line 138: 2 (np)
        ("B53", 0xE3, 0xE3, -1), // line 139: 3 (np)
        ("C51", 0xE4, 0xE4, -1), // line 140: 4 (np)
        ("C52", 0xE5, 0xE5, -1), // line 141: 5 (np)
        ("C53", 0xE6, 0xE6, -1), // line 142: 6 (np)
        ("D51", 0xE7, 0xE7, -1), // line 143: 7 (np)
        ("D52", 0xE8, 0xE8, -1), // line 144: 8 (np)
        ("D53", 0xE9, 0xE9, -1), // line 145: 9 (np)
        ("C54", 0xEA, 0xEA, -1), // line 146: - (np)
        ("A53", 0xEB, 0xEB, -1), // line 147: . (np)
        ("D54", 0xEC, 0xEC, -1), // line 148: SP (np)
        ("B54", 0xED, 0xED, -1), // line 149: ENTER (np)
        ("G49", 0xF0, 0xF0, -1), // line 150: ERPAGE
        ("G47", 0xF1, 0xF1, -1), // line 151: ERLINE
        ("G48", 0xF2, 0xF2, -1), // line 152: ---
        ("G53", -1, 0xF8, -1), // line 153: MODE
        ("G54", 0xFE, 0xF9, 0xF4), // line 154: BREAK
        ("G14", 0xFA, 0xFA, -1), // line 155: LINE
        ("G13", 0xFB, 0xFB, -1), // line 156: CLEAR
        ("G52", -1, 0xFC, 0xFD), // line 157: PRINT
    };

    [Fact]
    public void EveryCodeOfTheLayoutFileIsTheKeyboards()
    {
        for (int i = 0; i < LayoutFile.Length; i++)
        {
            var row = LayoutFile[i];
            Assert.True(Tdv4024Keyboard.HasKey(row.Position), row.Position);
            Assert.Equal(row.Normal, Tdv4024Keyboard.KeyboardCode(row.Position, shift: false, ctrl: false));
            Assert.Equal(row.Ctrl, Tdv4024Keyboard.KeyboardCode(row.Position, shift: false, ctrl: true));
            Assert.Equal(row.Shift, Tdv4024Keyboard.KeyboardCode(row.Position, shift: true, ctrl: false));
        }
    }

    /// <summary>
    /// The layout file's two "G53" rows, settled by the keyboard ROM 961292 2.2716.u8 (20 December
    /// 2026): key 27h is G53, flags 427h = 34h, Shift 527h = F8h (MODE); key 2Fh is G51, flags
    /// 42Fh = 34h, Normal 4AFh = 00, Shift 52Fh = 93h.
    /// </summary>
    [Fact]
    public void TheRomSettlesG53AsModeAndPutsLine103OnG51()
    {
        Assert.Equal(0xF8, Tdv4024Keyboard.KeyboardCode("G53", shift: true, ctrl: false));
        Assert.Equal("MODE", Tdv4024Keyboard.Legend("G53"));
        Assert.True(Tdv4024Keyboard.HasKey("G51"));
        Assert.Equal(0x93, Tdv4024Keyboard.KeyboardCode("G51", shift: true, ctrl: false));
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G51", shift: false, ctrl: false));
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G51", shift: false, ctrl: true));
    }

    /// <summary>
    /// Ctrl is tested before Shift (961292 2.asm ProccessKey lines 267-273), and the Ctrl path reads
    /// only the Ctrl table (lines 342-358): Ctrl+Shift sends the Ctrl code, and a key without the
    /// Ctrl flag sends nothing.
    /// </summary>
    [Fact]
    public void CtrlWithShiftSendsTheCtrlCode()
    {
        Assert.Equal(0x01, Tdv4024Keyboard.KeyboardCode("C1", shift: true, ctrl: true));    // A: Ctrl 01h
        Assert.Equal(0xFD, Tdv4024Keyboard.KeyboardCode("G52", shift: true, ctrl: true));   // PRINT: Ctrl FDh
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("E1", shift: true, ctrl: true));      // 1: no Ctrl flag
    }

    /// <summary>
    /// Lock takes the Shift path (jb2 ProcessKeyWithSHIFT); a key flagged "Shift, but not
    /// Caps/Lock" (bit 2 without bit 1) sends its Shift code only with Shift itself held (L0145).
    /// </summary>
    [Fact]
    public void LockActsAsAHeldShiftButNotForShiftOnlyKeys()
    {
        Assert.Equal(0x41, Tdv4024Keyboard.KeyboardCode("C1", false, false, lockOn: true, capsOn: false)); // A
        Assert.Equal(0x21, Tdv4024Keyboard.KeyboardCode("E1", false, false, lockOn: true, capsOn: false)); // ! (flags 17h, bit 1)
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G54", false, false, lockOn: true, capsOn: false));  // BREAK, flags 3Dh
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G52", false, false, lockOn: true, capsOn: false));  // PRINT, flags 3Ch
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G53", false, false, lockOn: true, capsOn: false));  // MODE, flags 34h
        Assert.Equal(0xF9, Tdv4024Keyboard.KeyboardCode("G54", true, false, lockOn: true, capsOn: false)); // Shift held: F9h
        Assert.Equal(0xF8, Tdv4024Keyboard.KeyboardCode("G53", true, false, lockOn: true, capsOn: false)); // Shift held: MODE
    }

    /// <summary>
    /// Caps alone (ProcessKeyWithCAPS lines 368-374): "treat Caps as Normal" (bit 4) keys send the
    /// Normal code, others go the Shift way with Shift not held.
    /// </summary>
    [Fact]
    public void CapsShiftsTheLettersOnly()
    {
        Assert.Equal(0x41, Tdv4024Keyboard.KeyboardCode("C1", false, false, lockOn: false, capsOn: true)); // A: flags 0Fh
        Assert.Equal(0x31, Tdv4024Keyboard.KeyboardCode("E1", false, false, lockOn: false, capsOn: true)); // 1: flags 17h, bit 4
        Assert.Equal(0xFE, Tdv4024Keyboard.KeyboardCode("G54", false, false, lockOn: false, capsOn: true)); // BREAK: flags 3Dh has bit 4, so Normal FEh
        Assert.Equal(-1, Tdv4024Keyboard.KeyboardCode("G52", false, false, lockOn: false, capsOn: true));   // PRINT: bit 4, Normal not used
        Assert.Equal(0x41, Tdv4024Keyboard.KeyboardCode("C1", true, false, lockOn: false, capsOn: true));   // Shift is tested before Caps
        Assert.Equal(0x21, Tdv4024Keyboard.KeyboardCode("E1", true, false, lockOn: false, capsOn: true));   // so Shift+1 is still !
    }

    /// <summary>
    /// LOCK latches until Shift (DoLOCK, DoSHIFT); CAPS toggles per press (DoCAPS); both start off
    /// (Init clears data memory). Pressed on their own they send nothing.
    /// </summary>
    [Fact]
    public async Task LockAndCapsAreKeptByTheKeyboardAndSendNothing()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        var (session, connection) = await ConnectAsync(emulator);
        Assert.False(emulator.Keyboard4024.LockOn);
        Assert.False(emulator.Keyboard4024.CapsOn);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("C0", false, false);
        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press.Outcome);
        Assert.True(emulator.Keyboard4024.LockOn);

        await session.PressTdv2215KeyAsync("C1", false, false);   // A under Lock
        await session.PressTdv2215KeyAsync("C1", false, false);   // still latched
        await session.PressTdv2215KeyAsync("B99", false, false);  // SHIFT lets it go
        Assert.False(emulator.Keyboard4024.LockOn);
        await session.PressTdv2215KeyAsync("C1", false, false);   // a again

        await session.PressTdv2215KeyAsync("E0", false, false);
        Assert.True(emulator.Keyboard4024.CapsOn);
        await session.PressTdv2215KeyAsync("C1", false, false);   // A under Caps
        await session.PressTdv2215KeyAsync("E0", false, false);
        Assert.False(emulator.Keyboard4024.CapsOn);

        await session.PressTdv2215KeyAsync("C0", false, false);
        await session.PressTdv2215KeyAsync("C1", true, false);    // Shift held with a key also lets Lock go
        Assert.False(emulator.Keyboard4024.LockOn);

        var sent = new System.Collections.Generic.List<byte>();
        var chunks = connection.GetSentData();
        for (int i = 0; i < chunks.Count; i++) sent.AddRange(chunks[i]);
        Assert.Equal(new byte[] { 0x41, 0x41, 0x61, 0x41, 0x41 }, sent.ToArray());
    }

    [Fact]
    public void ThereIsNoKeyTheFileDoesNotName()
    {
        // B11 and B99 are the SHIFT keys (Special keys, line 163-164), not table rows.
        Assert.False(Tdv4024Keyboard.HasKey("B11"));
        Assert.False(Tdv4024Keyboard.HasKey("F55"));
    }

    [Fact]
    public void TheNorwegianLettersAreReadAsLatin1()
    {
        Assert.Equal("Æ", Tdv4024Keyboard.Legend("C11"));
        Assert.Equal("Ø", Tdv4024Keyboard.Legend("C10"));
        Assert.Equal("Å", Tdv4024Keyboard.Legend("D11"));
    }

    [Fact]
    public void G13IsClearWithAndWithoutShift()
    {
        // Line 156: "G13: CLEAR 37 FB (00)".
        Assert.Equal("CLEAR", Tdv4024Keyboard.Legend("G13"));
        Assert.True(Tdv4024Keyboard.IsClearKey("G13", shift: false, ctrl: false));
        Assert.True(Tdv4024Keyboard.IsClearKey("G13", shift: true, ctrl: false));
        Assert.False(Tdv4024Keyboard.IsClearKey("G13", shift: false, ctrl: true));
        Assert.False(Tdv4024Keyboard.IsClearKey("F54", shift: false, ctrl: true)); // the 4580's CLEAR place is CSI here
        Assert.False(Tdv4024Keyboard.IsClearKey("G53", shift: true, ctrl: false));
    }

    [Fact]
    public void ThePcKeyForG13IsAltO()
    {
        // The shared PC map (pc-keymap.json) presses G13 with Alt+O; on a 2215 that key is CLEAR.
        Assert.True(TDV2200KeyboardMapper.TryResolveTdvKey(VkO, KeyModifiers.Alt, out string grid, out bool shift, out bool ctrl));
        Assert.Equal("G13", grid);
        Assert.True(Tdv4024Keyboard.IsClearKey(grid, shift, ctrl));
    }

    private static async Task<(TerminalSession Session, InMemoryConnection Connection)> ConnectAsync(TDVEmulatorBase emulator)
    {
        var session = new TerminalSession(emulator, "Clear");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        return (session, connection);
    }

    private static async Task ReceiveAsync(TerminalSession session, InMemoryConnection connection, string text)
    {
        connection.SimulateReceive(Encoding.ASCII.GetBytes(text));
        await session.FlushAsync();
    }

    [Fact]
    public async Task G13EndsATdv2215PrivacyMessage()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        var (session, connection) = await ConnectAsync(emulator);
        await ReceiveAsync(session, connection, "\u001b^PRIVATE\u001b\\HELD");
        Assert.True(emulator.PrivacyMessage.IsActive);
        connection.ClearSentData();

        Assert.True(session.TryGiveKeyToGraphicsBoard("G13", false, false));
        await session.FlushAsync();

        Assert.False(emulator.PrivacyMessage.IsActive);
        Assert.Empty(connection.GetSentData());
    }

    [Fact]
    public async Task OnATdv2215WithoutAPrivacyMessageG13IsNotTaken()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        var (session, _) = await ConnectAsync(emulator);

        Assert.False(session.TryGiveKeyToGraphicsBoard("G13", false, false));
    }

    [Fact]
    public async Task OnATdv2215CtrlF4DoesNotClear()
    {
        // The 2200's CLEAR (F54 with Ctrl on the 4580) is CSI on the 4024, unused with Ctrl.
        var emulator = new TDV2215Emulator(80, 25, 100);
        var (session, connection) = await ConnectAsync(emulator);
        await ReceiveAsync(session, connection, "\u001b^PRIVATE\u001b\\");

        Assert.False(session.TryGiveKeyToGraphicsBoard("F54", false, true));
        await session.FlushAsync();
        Assert.True(emulator.PrivacyMessage.IsActive);
    }

    [Fact]
    public async Task TheTdv2200StillClearsWithCtrlF4AndNotWithG13()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var (session, connection) = await ConnectAsync(emulator);
        await ReceiveAsync(session, connection, "\u001b^PRIVATE\u001b\\");
        Assert.True(emulator.PrivacyMessage.IsActive);

        // G13 is ORD on the 4580: not CLEAR, and not taken.
        Assert.False(session.TryGiveKeyToGraphicsBoard("G13", false, false));
        await session.FlushAsync();
        Assert.True(emulator.PrivacyMessage.IsActive);

        Assert.True(session.TryGiveKeyToGraphicsBoard("F54", false, true));
        await session.FlushAsync();
        Assert.False(emulator.PrivacyMessage.IsActive);
    }
}
