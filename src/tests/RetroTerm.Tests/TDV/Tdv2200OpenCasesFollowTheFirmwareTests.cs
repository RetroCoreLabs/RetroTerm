//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Rendering;
using RetroTerm.Tests.TDV.Spec;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// Five TDV 2200 behaviours left open by BUGS.md B80 and B81, each as the real TDV 2200/9 S
/// firmware did them: a CR or LF after a parameter inside ESC [, a CR on row 25 in Roll and in
/// Page, STX and ETX, a change of mode 62, and the keyboard lamps with the CLEAR key and SYN.
/// </summary>
/// <remarks>
/// <para><b>The measurement</b></para>
/// docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt: the real firmware (U93, U32) run
/// in RetroCore's TDV 2200 machine, a fresh boot per case from 11 set-up bytes, EM to clear, host
/// bytes one at a time, keys as keyboard-line bytes. Each test names the case of that file it
/// repeats. Rows and columns in the file count from 1; here they count from 0.
/// <para><b>How the set-ups are reached here</b></para>
/// As in <see cref="Tdv2200CrLfSoAndEraseFollowTheFirmwareTests"/>: state B (Extended Control
/// on) is where RetroTerm's TDV 2200 starts; state A is RM 62 and RM 66; the CRLF set-up is
/// CSI 32 h. The keyboard lamps are the firmware's lamp byte 5855 (bit 0 = lamp 1 ... bit 3 =
/// lamp 4), which RetroTerm holds as <see cref="TDVEmulatorBase.MessageLEDState"/>. The Clear
/// Lamps setting is 5F20: 0 after no CSI 61 h (Both), 1 after one (Key), 2 after two (Syn).
/// </remarks>
public class Tdv2200OpenCasesFollowTheFirmwareTests
{
    private const int Rows = 25;
    private const int Columns = 80;

    // ---- case 1: a CR or LF after a parameter inside ESC [ ----

    [Theory]
    [InlineData(new byte[] { 0x31, 0x0D }, false)]   // case 1.0
    [InlineData(new byte[] { 0x31, 0x0D }, true)]    // case 1.1
    [InlineData(new byte[] { 0x31, 0x0A }, false)]   // case 1.2
    [InlineData(new byte[] { 0x31, 0x0A }, true)]    // case 1.3
    [InlineData(new byte[] { 0x31, 0x3B, 0x0D }, false)]  // case 1.4
    [InlineData(new byte[] { 0x31, 0x3B, 0x0D }, true)]   // case 1.5
    public void InStateBACrOrLfAfterAParameterEndsTheSequenceAndDoesNothing(byte[] inside, bool crlf)
    {
        // Cases 1.0 to 1.5: host 41 42 1B 5B 31 (3B) 0D|0A 6D 41. The cursor stays at row 1
        // col 3 from 1B to the CR or LF; then 6D is drawn at col 3 and 41 at col 4: row 1 reads
        // "ABmA", cursor row 1 col 5, in the CR and the CRLF set-up alike.
        TDV2200Emulator emulator = Make(stateA: false, crlf);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B);
        Host(emulator, inside);
        Assert.Equal((0, 2), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "6D/00", "41/00", "00/00");
        Assert.Equal((0, 4), (emulator.Cursor.Row, emulator.Cursor.Column));
        AssertRowBlank(emulator, 1);
    }

    // ---- case 2: a CR on row 25 ----

    [Fact]
    public void ACrWithTheCrLfSetUpOnRowTwentyFiveRollsTheScreenInRollMode()
    {
        // Case 2.0, set-up B CRLF as booted (Roll): rows 1 and 25 filled, CSI 25;5 H, 41 then
        // 0D: the screen rolls one row (row 1 blank, "ROW2AXYZ" now on row 24, row 25 blank),
        // cursor row 25 col 1; then 42 is drawn at row 25 col 1.
        TDV2200Emulator emulator = Make(stateA: false, crlf: true);
        FillRowsOneAndTwentyFive(emulator);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[25;5H"));
        Host(emulator, 0x41, 0x0D);

        Assert.Equal((24, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        AssertRowBlank(emulator, 0);
        AssertText(emulator, 23, "ROW2AXYZ");
        AssertRowBlank(emulator, 24);

        Host(emulator, 0x42);
        AssertRow(emulator, 24, "42/00", "00/00");
        Assert.Equal((24, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void ACrWithTheCrLfSetUpOnRowTwentyFiveDoesNotRollInPageMode()
    {
        // Case 2.1, set-up B CRLF after CSI 47 h (5F29 = 01, Page): the same bytes; after 0D the
        // screen is unchanged and the cursor is at row 25 col 1; 42 overwrites the R: row 25
        // reads "BOW2AXYZ", row 1 still "ROW1TEXT".
        TDV2200Emulator emulator = Make(stateA: false, crlf: true);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[47h"));
        Assert.True(emulator.PageMode);
        FillRowsOneAndTwentyFive(emulator);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[25;5H"));
        Host(emulator, 0x41, 0x0D);

        Assert.Equal((24, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        AssertText(emulator, 0, "ROW1TEXT");
        AssertText(emulator, 24, "ROW2AXYZ");

        Host(emulator, 0x42);
        AssertText(emulator, 24, "BOW2AXYZ");
        AssertText(emulator, 0, "ROW1TEXT");
        Assert.Equal((24, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void ACrWithTheCrSetUpOnRowTwentyFiveOnlyGoesToColumnOne()
    {
        // Case 2.2, set-up B CR as booted: after 0D the cursor is at row 25 col 1, no roll; 42
        // gives "BOW2AXYZ" on row 25 and row 1 keeps "ROW1TEXT".
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        FillRowsOneAndTwentyFive(emulator);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[25;5H"));
        Host(emulator, 0x41, 0x0D, 0x42);

        AssertText(emulator, 24, "BOW2AXYZ");
        AssertText(emulator, 0, "ROW1TEXT");
        Assert.Equal((24, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    // ---- case 3: STX and ETX ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StxBlanksThePictureAndKeepsTheTextAndEtxBringsItBack(bool stateA)
    {
        // Case 3, states A and B: HELLO, then 02: VOF (video off) goes on and 5E19 = 01, the
        // character RAM still holds HELLO and the cursor stays at row 1 col 6, and it stays so
        // 2,000,000 instructions later. 03: VOF off, 5E19 = 00, HELLO unchanged.
        TDV2200Emulator emulator = Make(stateA, crlf: false);
        Host(emulator, Encoding.ASCII.GetBytes("HELLO"));
        Assert.Equal('H', PublishedChar(emulator, 0, 0));

        Host(emulator, 0x02);
        Assert.False(emulator.VideoOn);
        Assert.NotEqual('H', PublishedChar(emulator, 0, 0));
        AssertText(emulator, 0, "HELLO");
        Assert.Equal((0, 5), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x03);
        Assert.True(emulator.VideoOn);
        Assert.Equal('H', PublishedChar(emulator, 0, 0));
        AssertText(emulator, 0, "HELLO");
        Assert.Equal((0, 5), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    // ---- case 4: a change of mode 62 ----

    [Fact]
    public void InStateBCsiSixtyTwoLErasesTheScreenAndHomesTheCursor()
    {
        // Case 4, state B: HELLO, then 1B 5B 36 32 6C: rows with ink 0, cursor row 1 col 1;
        // then X is drawn at row 1 col 1.
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        Host(emulator, Encoding.ASCII.GetBytes("HELLO"));
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[62l"));

        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        AssertRowBlank(emulator, 0);

        Host(emulator, 0x58);
        AssertRow(emulator, 0, "58/00", "00/00");
        Assert.Equal((0, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void InStateACsiSixtyTwoHIsDrawnAsText()
    {
        // Case 4, state A: HELLO, then 1B 5B 36 32 68: row 1 reads "HELLO" + the '[' cell + "62h",
        // cursor row 1 col 10; X then goes to col 10. The '[' is the Norwegian national cell
        // 02/40, as measured for state A on 22 December 2026 (Q1 d).
        TDV2200Emulator emulator = Make(stateA: true, crlf: false);
        Host(emulator, Encoding.ASCII.GetBytes("HELLO\u001b[62h"));

        AssertRow(emulator, 0, "48/00", "45/00", "4C/00", "4C/00", "4F/00", "02/40", "36/00", "32/00", "68/00", "00/00");
        Assert.Equal((0, 9), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    // ---- case 5: the keyboard lamps, the CLEAR key and SYN ----

    [Theory]
    [InlineData(0, "F54", false, new byte[] { 0x1B, 0x5B, 0x35, 0x38, 0x5F })]
    [InlineData(0, "F54", true, new byte[] { 0x1B, 0x5B, 0x35, 0x39, 0x5F })]
    [InlineData(1, "F54", false, new byte[] { 0x1B, 0x5B, 0x35, 0x38, 0x5F })]
    [InlineData(2, "F54", true, new byte[] { 0x1B, 0x5B, 0x35, 0x39, 0x5F })]
    public async Task ThePlainAndShiftedClearKeySendTheirSequenceAndClearNoLamp(int clearLampsSteps, string key, bool shift, byte[] expected)
    {
        // Case 5, state B, keyboard bytes 9B (F54 plain) and BF (F54 shifted), every Clear Lamps
        // setting: "terminal sent to host [1B 5B 35 38 5F]" / "[1B 5B 35 39 5F]", 5855 stays 0F.
        // The session does not take the key as CLEAR, so the surface sends the sequence.
        TDV2200Emulator emulator = MakeWithLampsLit(clearLampsSteps);
        var session = new TerminalSession(emulator, "Lamps");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        Assert.False(session.TryGiveKeyToGraphicsBoard(key, shift, false));
        await session.FlushAsync();
        byte[] sent = Tdv4580Keyboard.Press(key, shift ? Tdv4580Modifiers.Shift : Tdv4580Modifiers.Plain, extendedControl: true);

        Assert.Equal(expected, sent);
        AssertLamps(emulator, true, true, true, true);
    }

    [Theory]
    [InlineData(0, true)]    // Both: 5855 0F -> 08
    [InlineData(1, true)]    // Key:  5855 0F -> 08
    [InlineData(2, false)]   // Syn:  5855 stays 0F
    public void CtrlClearSendsNothingAndClearsLampsOneToThreeUnlessTheSettingIsSyn(int clearLampsSteps, bool clears)
    {
        // Case 5, state B, keyboard byte FB (F54 with Ctrl): "terminal sent to host []"; 5855
        // goes 0F -> 08 after zero or one CSI 61 h, stays 0F after two. Lamp 4 is never cleared.
        TDV2200Emulator emulator = MakeWithLampsLit(clearLampsSteps);

        Assert.Empty(Tdv4580Keyboard.Press("F54", Tdv4580Modifiers.Ctrl, extendedControl: true));
        emulator.PressClearKeyCode();

        AssertLamps(emulator, !clears, !clears, !clears, true);
    }

    /// <summary>
    /// ENQ, ACK and NAK light lamps 1, 2 and 3 of the same one lamp byte as CSI n S, so Ctrl+CLEAR and
    /// SYN put them out whichever lit them, and the keyboard shows them as the same lamps.
    /// </summary>
    /// <remarks>
    /// Measured 23 December 2026 on the 9 S firmware in RetroCore (Tdv2200EnqAckNakLampTests), with
    /// Extended Control on: lamps start 10, ENQ 11, ACK 13, NAK 17, SYN 10, CSI 1 S 11, SYN 10.
    /// BUGS.md B81.
    /// </remarks>
    [Fact]
    public void EnqAckNakLightTheSameLampsAsCsiS_SoCtrlClearPutsThemOut()
    {
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);

        Host(emulator, new byte[] { 0x05 });
        AssertLamps(emulator, true, false, false, false);
        Host(emulator, new byte[] { 0x06, 0x15 });
        AssertLamps(emulator, true, true, true, false);

        emulator.PressClearKeyCode();
        AssertLamps(emulator, false, false, false, false);
        Assert.Equal((false, false, false), emulator.KeyboardLights);

        Host(emulator, new byte[] { 0x05 });
        Host(emulator, new byte[] { 0x16 });
        AssertLamps(emulator, false, false, false, false);
        Assert.Equal((false, false, false), emulator.KeyboardLights);
    }

    [Theory]
    [InlineData(0, true)]    // Both: 5855 0F -> 08
    [InlineData(1, false)]   // Key:  5855 stays 0F
    [InlineData(2, true)]    // Syn:  5855 0F -> 08
    public void HostSynClearsLampsOneToThreeUnlessTheSettingIsKey(int clearLampsSteps, bool clears)
    {
        // Case 5, state B, host 16: 5855 goes 0F -> 08 after zero or two CSI 61 h, stays 0F
        // after one. Lamp 4 is never cleared. Nothing is sent.
        TDV2200Emulator emulator = MakeWithLampsLit(clearLampsSteps);
        List<byte> sent = Sent(emulator);

        Host(emulator, 0x16);

        Assert.Empty(sent);
        AssertLamps(emulator, !clears, !clears, !clears, true);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task CtrlF54FromAKeySurfaceClearsTheLampsThroughTheSession(int clearLampsSteps, bool clears)
    {
        // Case 5, keyboard byte FB, reached the way the desktop keyboard and the on-screen
        // keyboard give a TDV key: grid position F54 with Ctrl, through the session.
        TDV2200Emulator emulator = MakeWithLampsLit(clearLampsSteps);
        var session = new TerminalSession(emulator, "Lamps");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        Assert.True(session.TryGiveKeyToGraphicsBoard("F54", false, true));
        await session.FlushAsync();

        Assert.Empty(connection.GetSentData());
        AssertLamps(emulator, !clears, !clears, !clears, true);
    }

    // ---- helpers ----

    private static TDV2200Emulator Make(bool stateA, bool crlf)
    {
        var emulator = new TDV2200Emulator(Columns, Rows);
        emulator.CharacterSetVariant = (int)TDV2200ISO646Variant.Norwegian;
        emulator.Nationality = Tdv2200Nationality.Norwegian;
        if (crlf) Host(emulator, Encoding.ASCII.GetBytes("\u001b[32h"));
        if (stateA)
        {
            // RM 62: graphic rendition to ATTR. RM 66: Extended Control off.
            Host(emulator, Encoding.ASCII.GetBytes("\u001b[62l\u001b[66l"));
            Assert.True(emulator.Is2115CompatibilityMode, "the test failed to reach state A");
        }

        Host(emulator, 0x19);
        return emulator;
    }

    // State B, CSI 61 h the given number of times, then CSI 1;2;3;4 S: 5855 = 0F.
    private static TDV2200Emulator MakeWithLampsLit(int clearLampsSteps)
    {
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        for (int i = 0; i < clearLampsSteps; i++) Host(emulator, Encoding.ASCII.GetBytes("\u001b[61h"));
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[1;2;3;4S"));
        AssertLamps(emulator, true, true, true, true);
        return emulator;
    }

    // Case 2's fill: CSI 1;1 H ROW1TEXT, CSI 25;1 H ROW25XYZ.
    private static void FillRowsOneAndTwentyFive(TDV2200Emulator emulator)
    {
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[1;1HROW1TEXT\u001b[25;1HROW25XYZ"));
        AssertText(emulator, 0, "ROW1TEXT");
        AssertText(emulator, 24, "ROW25XYZ");
        Assert.Equal((24, 8), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    private static void AssertLamps(TDV2200Emulator emulator, bool one, bool two, bool three, bool four)
    {
        var state = emulator.MessageLEDState;
        Assert.Equal(
            (one, two, three, four),
            (state.Expand != TDVMessageLampState.Off, state.Append != TDVMessageLampState.Off,
             state.Busy != TDVMessageLampState.Off, state.Message != TDVMessageLampState.Off));
    }

    private static List<byte> Sent(TDV2200Emulator emulator)
    {
        var sent = new List<byte>();
        emulator.DataToSend += data => sent.AddRange(data);
        return sent;
    }

    // One byte per read, as the measurement sent them.
    private static void Host(TDV2200Emulator emulator, params byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++) emulator.ProcessData(new[] { bytes[i] });
    }

    private static char PublishedChar(TDV2200Emulator emulator, int row, int column)
    {
        ScreenFrame? frame = emulator.AcquireFrame();
        Assert.NotNull(frame);
        try
        {
            return (char)frame[row, column].Codepoint;
        }
        finally
        {
            emulator.ReleaseFrame(frame);
        }
    }

    private static string Cell(TDV2200Emulator emulator, int row, int column)
    {
        (string code, string attr) = Tdv2200SpecHostSequenceTests.Read(emulator, row, column);
        return code + "/" + attr;
    }

    private static void AssertText(TDV2200Emulator emulator, int row, string text)
    {
        for (int c = 0; c < text.Length; c++)
        {
            Assert.Equal($"{row},{c}={(int)text[c]:X2}/00", $"{row},{c}={Cell(emulator, row, c)}");
        }

        Assert.Equal($"{row},{text.Length}=00/00", $"{row},{text.Length}={Cell(emulator, row, text.Length)}");
    }

    private static void AssertRow(TDV2200Emulator emulator, int row, params string[] cells)
    {
        for (int c = 0; c < cells.Length; c++) Assert.Equal($"{row},{c}={cells[c]}", $"{row},{c}={Cell(emulator, row, c)}");
    }

    private static void AssertRowBlank(TDV2200Emulator emulator, int row)
    {
        for (int c = 0; c < Columns; c++) Assert.Equal($"{row},{c}=00/00", $"{row},{c}={Cell(emulator, row, c)}");
    }
}
