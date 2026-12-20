//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// A key press on a TDV 2215 sends what the real 2215 sends: the 4024 keyboard's code
/// (Tdv4024Keyboard), then the firmware's handling of that code (key_code_dispatch 21BA).
/// </summary>
/// <remarks>
/// Every expected value is a row of docs/spec/TDV1200/ROM/ghidra-command-lists.md, section
/// "Keyboard codes: what each one does (TDV 2215, read 20 December 2026)", named by its address.
/// The key positions and their codes are rows of the 4024 layout file (see Tdv4024KeyboardTests).
/// </remarks>
[Collection("TDVKeyBinding")]
public class Tdv2215KeyCodesTests
{
    private static async Task<(TerminalSession Session, InMemoryConnection Connection)> ConnectAsync(TDVEmulatorBase emulator)
    {
        var session = new TerminalSession(emulator, "Keys2215");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        return (session, connection);
    }

    private static async Task ReceiveAsync(TerminalSession session, InMemoryConnection connection, string text)
    {
        connection.SimulateReceive(Encoding.ASCII.GetBytes(text));
        await session.FlushAsync();
    }

    // Everything the connection was given, as one byte string.
    private static byte[] Sent(InMemoryConnection connection)
    {
        var all = new List<byte>();
        IReadOnlyList<byte[]> chunks = connection.GetSentData();
        for (int i = 0; i < chunks.Count; i++)
        {
            all.AddRange(chunks[i]);
        }

        return all.ToArray();
    }

    private static async Task<(TDV2215Emulator Emulator, TerminalSession Session, InMemoryConnection Connection)> Tdv2215Async(bool extendedControl)
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        var (session, connection) = await ConnectAsync(emulator);

        // Mode 66, EC: SM is ON, RM is OFF (2215 Functional Specifications 8.7.1).
        await ReceiveAsync(session, connection, extendedControl ? "\u001b[66h" : "\u001b[66l");
        Assert.Equal(extendedControl, emulator.IsExtendedMode);
        connection.ClearSentData();
        return (emulator, session, connection);
    }

    [Theory]
    [InlineData("C1", false, false, 0x61)]  // A, line 54: Normal 61h
    [InlineData("C1", true, false, 0x41)]   // Shift 41h
    [InlineData("C1", false, true, 0x01)]   // Ctrl 01h
    [InlineData("G0", false, false, 0x7F)]  // DEL, line 84
    public async Task APlainAsciiCodeIsSentAsItIs(string position, bool shift, bool ctrl, int expected)
    {
        // 00h-7Fh: 21BC -> 2531, the byte is sent as it is.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync(position, shift, ctrl);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Sent, press.Outcome);
        Assert.Equal(new[] { (byte)expected }, Sent(connection));
    }

    [Fact]
    public async Task AnEscKeySendsEscAndCodeLess40hWithExtendedControlOn()
    {
        // G50 sends 80h (line 85); 236C -> 2537: ESC, then 80h - 40h = '@'.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        await session.PressTdv2215KeyAsync("G50", false, false);

        Assert.Equal(new byte[] { 0x1B, 0x40 }, Sent(connection));
    }

    [Fact]
    public async Task AnEscKeySendsNothingWithExtendedControlOff()
    {
        var (_, session, connection) = await Tdv2215Async(extendedControl: false);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("G50", false, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press.Outcome);
        Assert.Empty(Sent(connection));
    }

    [Theory]
    [InlineData("G12", (byte)'@')]  // INSCHAR B0h, 238B -> 2547
    [InlineData("G11", (byte)'P')]  // DELCHAR C0h, 23D1 -> 2547
    [InlineData("A47", (byte)'Z')]  // TAB left CAh, 23EA -> 2547
    public async Task ACsiKeySendsCsiWithExtendedControlOn(string position, byte final)
    {
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        await session.PressTdv2215KeyAsync(position, false, false);

        // CSI as the two bytes 1B 5B (2589), never the 8-bit 9Bh.
        Assert.Equal(new byte[] { 0x1B, 0x5B, final }, Sent(connection));
    }

    [Theory]
    [InlineData("G12")]
    [InlineData("G11")]
    [InlineData("A47")]
    public async Task ACsiKeySendsNothingWithExtendedControlOff(string position)
    {
        var (_, session, connection) = await Tdv2215Async(extendedControl: false);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync(position, false, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press.Outcome);
        Assert.Empty(Sent(connection));
    }

    [Theory]
    [InlineData("C48", 0x1C)]  // Up B1h, 23AB FS
    [InlineData("A49", 0x09)]  // TAB right 99h, 2351 HT
    [InlineData("C13", 0x0D)]  // CR CDh, 23EF
    [InlineData("F53", 0x1B)]  // ESC DBh, 23FE: ESC alone, Extended Control not tested
    [InlineData("B51", 0x31)]  // numeric pad 1, E1h, 2461
    [InlineData("G49", 0x19)]  // ERPAGE F0h, 2481 EM
    public async Task ACodeThatSendsAControlSendsItWithExtendedControlOff(string position, int expected)
    {
        var (_, session, connection) = await Tdv2215Async(extendedControl: false);

        await session.PressTdv2215KeyAsync(position, false, false);

        Assert.Equal(new[] { (byte)expected }, Sent(connection));
    }

    [Fact]
    public async Task APushKeySendsItsStoredTextWithoutTrailingSpaces()
    {
        // G1 sends A0h (line 111): push key 01; 0169 cuts trailing spaces.
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: true);
        emulator.PushKeys.ProgramKey(1, "LIST  ");

        await session.PressTdv2215KeyAsync("G1", false, false);

        Assert.Equal(Encoding.ASCII.GetBytes("LIST"), Sent(connection));
    }

    [Fact]
    public async Task APushKeysByteOf80hAndUpActsAsAKeyCode()
    {
        // Shift+G1 sends A8h (line 111): push key 09. Each byte goes through 21BA as if typed, so
        // B0h in the text is INSCHAR and sends CSI @ with Extended Control on.
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: true);
        emulator.PushKeys.ProgramKey(9, "X°");

        await session.PressTdv2215KeyAsync("G1", true, false);

        Assert.Equal(new byte[] { 0x58, 0x1B, 0x5B, 0x40 }, Sent(connection));
    }

    [Fact]
    public async Task ClearWithoutAPrivacyMessageSendsNothing()
    {
        // FBh CLEAR (24CF): local, nothing sent.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("G13", false, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Clear, press.Outcome);
        Assert.Empty(Sent(connection));
    }

    [Fact]
    public async Task LineIsNotKnownAndSendsNothing()
    {
        // FAh LINE (24C9) calls 3FB8 and 3FE2, not read.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("G14", false, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.NotKnown, press.Outcome);
        Assert.NotNull(press.Reason);
        Assert.Empty(Sent(connection));
    }

    [Fact]
    public async Task PrintInLocalRemoteModePrintsTheScreenHereAndSendsNothing()
    {
        // The default (TDV2215.md 4.2.14: "The default setting is LOCAL/REM."). Shift+G52 is FCh
        // (layout file line 157); 24F8 runs print_screen 3EF0 and sends nothing.
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: true);
        Assert.Equal(Tdv2215PrinterMode.LocalRemote, emulator.PrinterMode);
        await ReceiveAsync(session, connection, "HELLO");
        var printer = new RecordingPrinter();
        emulator.PrintSink = printer;

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("G52", true, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press.Outcome);
        Assert.Empty(Sent(connection));
        Assert.Contains("HELLO", System.Text.Encoding.ASCII.GetString(printer.Bytes.ToArray()));

        // FDh (Ctrl+G52, ROM 5AAh) does something only in Remote mode.
        printer.Bytes.Clear();
        press = await session.PressTdv2215KeyAsync("G52", false, true);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press!.Outcome);
        Assert.Empty(Sent(connection));
        Assert.Empty(printer.Bytes);
    }

    [Fact]
    public async Task PrintInRemoteModeSendsCsiIAndCsi4I()
    {
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: true);
        emulator.PrinterMode = Tdv2215PrinterMode.Remote;
        var printer = new RecordingPrinter();
        emulator.PrintSink = printer;

        await session.PressTdv2215KeyAsync("G52", true, false);
        Assert.Equal(new byte[] { 0x1B, 0x5B, 0x69 }, Sent(connection));
        connection.ClearSentData();

        await session.PressTdv2215KeyAsync("G52", false, true);
        Assert.Equal(new byte[] { 0x1B, 0x5B, 0x34, 0x69 }, Sent(connection));
        Assert.Empty(printer.Bytes);   // "no action is taken locally"
    }

    [Fact]
    public async Task PrintInRemoteModeWithoutExtendedControlAndInLogModeSendsNothing()
    {
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: false);
        emulator.PrinterMode = Tdv2215PrinterMode.Remote;
        await session.PressTdv2215KeyAsync("G52", true, false);
        Assert.Empty(Sent(connection));

        var (logEmulator, logSession, logConnection) = await Tdv2215Async(extendedControl: true);
        logEmulator.PrinterMode = Tdv2215PrinterMode.Log;
        var printer = new RecordingPrinter();
        logEmulator.PrintSink = printer;
        await logSession.PressTdv2215KeyAsync("G52", true, false);
        await logSession.PressTdv2215KeyAsync("G52", false, true);
        Assert.Empty(Sent(logConnection));
        Assert.Empty(printer.Bytes);   // "The PRINT key will be ignored in this mode."
    }

    private sealed class RecordingPrinter : RetroTerm.Core.Terminal.Printing.IPrintSink
    {
        public System.Collections.Generic.List<byte> Bytes { get; } = new System.Collections.Generic.List<byte>();

        public void Write(System.ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++) Bytes.Add(data[i]);
        }

        public void FormFeed()
        {
        }

        public void EndJob()
        {
        }
    }

    [Fact]
    public async Task AnIgnoredCodeSendsNothing()
    {
        // G54 with no modifier sends FEh (line 154); FEh is ignored (the 2421 table).
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("G54", false, false);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, press.Outcome);
        Assert.Empty(Sent(connection));
    }

    [Fact]
    public void FortyOneCodesFrom80hUpAreIgnored()
    {
        // The section's count: over 80h-FFh, 41 codes are ignored. MODE (F8h) also sends nothing
        // but is local, and A0h-AFh with no text stored send nothing; both are left out.
        var pushKeys = new TDVPushKeys();
        int ignored = 0;
        for (int code = 0x80; code <= 0xFF; code++)
        {
            if (code >= 0xA0 && code <= 0xAF) continue;
            if (code == Tdv2215KeyCodes.ModeCode) continue;
            var output = new List<byte>();
            if (Tdv2215KeyCodes.Translate(code, true, pushKeys, output, out _) == Tdv2215KeyOutcome.Nothing)
            {
                ignored++;
                Assert.Empty(output);
            }
        }

        Assert.Equal(41, ignored);
    }

    [Fact]
    public void ModeSendsNothingAndASecondModeIsNotKnown()
    {
        // F8h MODE (2494): local, nothing sent; the next F8h runs code not read (249E).
        var emulator = new TDV2215Emulator(80, 25, 100);
        var output = new List<byte>();

        Assert.Equal(Tdv2215KeyOutcome.Nothing, emulator.PressKeyboardCode(0xF8, output, out _));
        Assert.Equal(Tdv2215KeyOutcome.NotKnown, emulator.PressKeyboardCode(0xF8, output, out string? reason));
        Assert.NotNull(reason);
        Assert.Empty(output);
    }

    [Fact]
    public void BreakAsksForABreakAndUsesUpTheNextKey()
    {
        // F9h BREAK (24BA): no byte; the next key code is waited for and used up (24BD).
        var emulator = new TDV2215Emulator(80, 25, 100);
        var output = new List<byte>();

        Assert.Equal(Tdv2215KeyOutcome.Break, emulator.PressKeyboardCode(0xF9, output, out _));
        Assert.Equal(Tdv2215KeyOutcome.Nothing, emulator.PressKeyboardCode(0x61, output, out _));
        Assert.Empty(output);
        Assert.Equal(Tdv2215KeyOutcome.Sent, emulator.PressKeyboardCode(0x61, output, out _));
        Assert.Equal(new byte[] { 0x61 }, output.ToArray());
    }

    [Fact]
    public async Task WhileAPrivacyMessageWaitsForClearOtherKeysSendNothing()
    {
        // After ESC \ the firmware loops on the keyboard until FBh (28F5-297F); other codes are
        // used up.
        var (emulator, session, connection) = await Tdv2215Async(extendedControl: true);
        await ReceiveAsync(session, connection, "\u001b^PRIVATE\u001b\\");
        connection.ClearSentData();

        await session.PressTdv2215KeyAsync("C1", false, false);
        Assert.Empty(Sent(connection));
        Assert.True(emulator.PrivacyMessage.IsActive);

        await session.PressTdv2215KeyAsync("G13", false, false);
        Assert.False(emulator.PrivacyMessage.IsActive);
        Assert.Empty(Sent(connection));
    }

    [Fact]
    public async Task CtrlWithShiftSendsTheCtrlCode()
    {
        // Ctrl with Shift has no column in the layout file; the keyboard ROM tests Ctrl first and
        // reads only the Ctrl table (961292 2.asm lines 267-273, 342-358). Until 20 December 2026
        // this press was refused as not settled.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? press = await session.PressTdv2215KeyAsync("C1", true, true);

        Assert.NotNull(press);
        Assert.Equal(Tdv2215KeyOutcome.Sent, press.Outcome);
        Assert.Equal(new byte[] { 0x01 }, Sent(connection));
    }

    [Fact]
    public async Task ShiftG53IsModeAndShiftG51SendsEsc53()
    {
        // G53 with Shift is F8h, MODE (ROM 527h): local, nothing sent. G51 with Shift is 93h (ROM
        // 52Fh), which 236C/2537 sends as ESC then 93h - 40h = 53h, with Extended Control on.
        var (_, session, connection) = await Tdv2215Async(extendedControl: true);

        Tdv2215KeyPress? mode = await session.PressTdv2215KeyAsync("G53", true, false);
        Assert.NotNull(mode);
        Assert.Equal(Tdv2215KeyOutcome.Nothing, mode.Outcome);
        Assert.Empty(Sent(connection));

        // The MODE press leaves the firmware looking at the next code first (249E); a code other
        // than F8h is handled as usual.
        Tdv2215KeyPress? g51 = await session.PressTdv2215KeyAsync("G51", true, false);
        Assert.NotNull(g51);
        Assert.Equal(Tdv2215KeyOutcome.Sent, g51.Outcome);
        Assert.Equal(new byte[] { 0x1B, 0x53 }, Sent(connection));
    }

    [Fact]
    public async Task ATdv2200DoesNotComeHere()
    {
        var emulator = new TDV2200Emulator(80, 25);
        var (session, connection) = await ConnectAsync(emulator);

        Assert.Null(await session.PressTdv2215KeyAsync("C1", false, false));
        Assert.False(session.TryPressTdv2215Key("C1", false, false));
        await session.FlushAsync();
        Assert.Empty(Sent(connection));
    }
}
