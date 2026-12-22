//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Tests.TDV.Spec;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2200's carriage return, line feed, CSI 32 h and l, a CR or LF inside ESC [, an SO
/// block in state A and CSI n X, each as the real TDV 2200/9 S firmware did them.
/// </summary>
/// <remarks>
/// <para><b>The measurement</b></para>
/// docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt: the real firmware (U93, U32)
/// run in RetroCore's TDV 2200 machine, a fresh boot per case from 11 set-up bytes, EM to clear,
/// host bytes one at a time. Each test names the section of that file it repeats (Q1 a to e,
/// Q2, Q3). Rows and columns in the file count from 1; here they count from 0.
/// <para><b>How the set-ups are reached here</b></para>
/// State B (SGR rendition, Extended Control on) is where RetroTerm's TDV 2200 starts. State A
/// is reached with RM 62 and RM 66, as the spec host tests do. The Carriage Return set-up
/// switch is the flag CSI 32 h and l change (mode 32 in the mode table), so a CRLF set-up is
/// given with CSI 32 h before RM 66 turns the escape sequences off.
/// <para><b>Echo Internal</b></para>
/// RetroTerm has no Echo set-up switch in the emulator. A connection's local echo writes what
/// was typed into the terminal as if the host had sent it (MainWindow, LocalEcho), so the
/// echoed RETURN is a received 0D, and the Echo Internal case is tested that way.
/// </remarks>
public class Tdv2200CrLfSoAndEraseFollowTheFirmwareTests
{
    private const int Rows = 25;
    private const int Columns = 80;

    // ---- Q1 (a), (c), (e): the RETURN key ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheReturnKeySendsCarriageReturnInStateAAndStateB(bool stateB)
    {
        // Q1 (a) in all four set-ups, and (c) after CSI 32 h and CSI 32 l: "RETURN C13:
        // keyboard byte CD -> terminal sent [0D]" every time. The keyboard has no Carriage
        // Return input at all, so the set-up switch cannot change what it sends.
        byte[] sent = Tdv4580Keyboard.Press("C13", Tdv4580Modifiers.Plain, stateB);

        Assert.Equal(new byte[] { 0x0D }, sent);
    }

    // ---- Q1 (b), (c): a carriage return from the host ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHostCarriageReturnWithTheCrSetUpGoesToColumnOneOfTheSameRow(bool stateA)
    {
        // Q1 (b), set-ups A CR and B CR: host 41 42 0D 43, "after 0D: cursor row 1 col 1",
        // final (1,1)=43/00 (1,2)=42/00.
        TDV2200Emulator emulator = Make(stateA, crlf: false);
        Host(emulator, 0x41, 0x42, 0x0D);
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x43);

        Assert.Equal("43/00", Cell(emulator, 0, 0));
        Assert.Equal("42/00", Cell(emulator, 0, 1));
        Assert.Equal((0, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHostCarriageReturnWithTheCrLfSetUpGoesToColumnOneOfTheNextRow(bool stateA)
    {
        // Q1 (b), set-ups A CRLF and B CRLF: host 41 42 0D 43, "after 0D: cursor row 2 col 1",
        // final (1,1)=41/00 (1,2)=42/00 (2,1)=43/00.
        TDV2200Emulator emulator = Make(stateA, crlf: true);
        Host(emulator, 0x41, 0x42, 0x0D);
        Assert.Equal((1, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x43);

        Assert.Equal("41/00", Cell(emulator, 0, 0));
        Assert.Equal("42/00", Cell(emulator, 0, 1));
        Assert.Equal("43/00", Cell(emulator, 1, 0));
        Assert.Equal((1, 1), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CsiThirtyTwoHSetsCrLfAndCsiThirtyTwoLSetsCrWithNoAnswerAndTheCursorStays(bool crlfBefore)
    {
        // Q1 (c), set-ups B CR and B CRLF: "after CSI 32h: ... cursor row 1 col 1 back []",
        // then 0D goes to the next row; "after CSI 32l: ... cursor row 1 col 1 back []", then
        // 0D stays on the row.
        TDV2200Emulator emulator = Make(stateA: false, crlfBefore);
        List<byte> sent = Sent(emulator);

        Host(emulator, Encoding.ASCII.GetBytes("\u001b[32h"));
        Assert.Empty(sent);
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x41, 0x42, 0x0D);
        Assert.Equal((1, 0), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x19);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[32l"));
        Assert.Empty(sent);
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x41, 0x42, 0x0D);
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void AnEchoedReturnWithTheCrLfSetUpGoesToColumnOneOfTheNextRow()
    {
        // Q1 (e), "A CRLF Echo Internal": "RETURN: ... sent [0D]; cursor row 1 col 1 -> cursor
        // row 2 col 1". With "A CR Echo Internal" the cursor stays at row 1 col 1.
        TDV2200Emulator crlf = Make(stateA: true, crlf: true);
        Host(crlf, Tdv4580Keyboard.Press("C13", Tdv4580Modifiers.Plain, false));
        Assert.Equal((1, 0), (crlf.Cursor.Row, crlf.Cursor.Column));

        TDV2200Emulator cr = Make(stateA: true, crlf: false);
        Host(cr, Tdv4580Keyboard.Press("C13", Tdv4580Modifiers.Plain, false));
        Assert.Equal((0, 0), (cr.Cursor.Row, cr.Cursor.Column));
    }

    // ---- Q1 (d), state B: a CR or LF right after ESC [ ----

    [Theory]
    [InlineData(0x0D, false)]
    [InlineData(0x0D, true)]
    [InlineData(0x0A, false)]
    [InlineData(0x0A, true)]
    public void InStateBACrOrLfRightAfterEscBracketIsIgnoredAndEndsTheSequence(byte control, bool crlf)
    {
        // Q1 (d), set-ups B CR and B CRLF: host 41 42 1B 5B 0D 31 6D 41 (and the same with
        // 0A): the cursor stays at col 3 for 1B, 5B and the CR or LF, then "1 m A" are drawn
        // as text: final (1,1)=41 (1,2)=42 (1,3)=31 (1,4)=6D (1,5)=41, cursor row 1 col 6.
        TDV2200Emulator emulator = Make(stateA: false, crlf);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B, control);
        Assert.Equal((0, 2), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "31/00", "6D/00", "41/00", "00/00");
        Assert.Equal((0, 5), (emulator.Cursor.Row, emulator.Cursor.Column));
        AssertRowBlank(emulator, 1);
    }

    [Fact]
    public void InStateBEscBracketOneMIsASequenceAndDrawsNothing()
    {
        // Q1 (d) control, set-up B: host 41 42 1B 5B 31 6D 41 (no control inside): final
        // (1,1)=41 (1,2)=42 (1,3)=41/00, cursor row 1 col 4.
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "41/00", "00/00");
        Assert.Equal((0, 3), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    // ---- Q1 (d), state A: ESC [ is no sequence ----

    [Fact]
    public void InStateAEscBracketDrawsTheBracketAndTheBytesAfterItAsText()
    {
        // Q1 (d) control, set-up A CR: host 41 42 1B 5B 31 6D 41: the ESC is dropped and '['
        // is drawn as the Norwegian national cell 02/40: row 1 = 41 42 02/40 31 6D 41, cursor
        // row 1 col 7.
        TDV2200Emulator emulator = Make(stateA: true, crlf: false);
        Host(emulator, 0x41, 0x42, 0x1B);
        Assert.Equal((0, 2), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x5B, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "02/40", "31/00", "6D/00", "41/00", "00/00");
        Assert.Equal((0, 6), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void InStateAACarriageReturnAfterEscBracketActsWithTheCrSetUp()
    {
        // Q1 (d), set-up A CR: host 41 42 1B 5B 0D 31 6D 41: "after 0D: cursor row 1 col 1",
        // final (1,1)=31 (1,2)=6D (1,3)=41, cursor row 1 col 4.
        TDV2200Emulator emulator = Make(stateA: true, crlf: false);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B, 0x0D, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "31/00", "6D/00", "41/00", "00/00");
        Assert.Equal((0, 3), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Fact]
    public void InStateAACarriageReturnAfterEscBracketActsWithTheCrLfSetUp()
    {
        // Q1 (d), set-up A CRLF: host 41 42 1B 5B 0D 31 6D 41: "after 0D: cursor row 2 col 1",
        // final row 1 = 41 42 02/40, row 2 = 31 6D 41, cursor row 2 col 4.
        TDV2200Emulator emulator = Make(stateA: true, crlf: true);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B, 0x0D, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "02/40", "00/00");
        AssertRow(emulator, 1, "31/00", "6D/00", "41/00", "00/00");
        Assert.Equal((1, 3), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InStateAALineFeedMovesDownAndKeepsTheColumnWhateverTheCrSetUp(bool crlf)
    {
        // Q1 (d), set-ups A CR and A CRLF: host 41 42 1B 5B 0A 31 6D 41: "after 0A: cursor row 2
        // col 4" in both, final row 1 = 41 42 02/40, (2,4)=31 (2,5)=6D (2,6)=41, cursor row 2
        // col 7.
        TDV2200Emulator emulator = Make(stateA: true, crlf);
        Host(emulator, 0x41, 0x42, 0x1B, 0x5B, 0x0A);
        Assert.Equal((1, 3), (emulator.Cursor.Row, emulator.Cursor.Column));
        Host(emulator, 0x31, 0x6D, 0x41);

        AssertRow(emulator, 0, "41/00", "42/00", "02/40", "00/00");
        AssertRow(emulator, 1, "00/00", "00/00", "00/00", "31/00", "6D/00", "41/00", "00/00");
        Assert.Equal((1, 6), (emulator.Cursor.Row, emulator.Cursor.Column));
    }

    // ---- Q2: an SO block in state A ----

    [Fact]
    public void InStateAEachByteOfAnSoBlockWritesAMarkAndTheFirstMarkGivesTheRestOfTheScreenItsAttribute()
    {
        // Q2: host 0E 41 42 43 44 0F 45. After 0E nothing changes. After each of 41-44 a mark
        // cell 11/0F at the cursor and the cursor steps on; after the first mark every cell to
        // the end of the screen reads 00/01. 0F changes nothing, and 45 is drawn at col 5 as
        // 45/01. Cursor row 1 col 6; the last cell of the screen is 00/01.
        TDV2200Emulator emulator = Make(stateA: true, crlf: false);
        Host(emulator, 0x0E);
        AssertRow(emulator, 0, "00/00", "00/00");
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x41);
        AssertRow(emulator, 0, "11/0F", "00/01", "00/01");
        Assert.Equal((0, 1), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x42, 0x43, 0x44);
        AssertRow(emulator, 0, "11/0F", "11/0F", "11/0F", "11/0F", "00/01");
        Assert.Equal((0, 4), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x0F);
        Assert.Equal((0, 4), (emulator.Cursor.Row, emulator.Cursor.Column));

        Host(emulator, 0x45);
        AssertRow(emulator, 0, "11/0F", "11/0F", "11/0F", "11/0F", "45/01", "00/01");
        Assert.Equal((0, 5), (emulator.Cursor.Row, emulator.Cursor.Column));
        Assert.Equal("00/01", Cell(emulator, Rows - 1, Columns - 1));
    }

    // ---- Q3: CSI n X ----

    [Fact]
    public void CsiNXStopsAtTheEndOfRowTwentyFive()
    {
        // Q3, case CSI 25;70H then CSI 20X: row 25 cols 70-79 go from 64 to 00/00 (col 80 was
        // already 00), nothing else changes, nothing is sent and the cursor stays at row 25
        // col 70.
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        Fill(emulator);
        List<byte> sent = Sent(emulator);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[25;70H\u001b[20X"));

        Assert.Empty(sent);
        Assert.Equal((24, 69), (emulator.Cursor.Row, emulator.Cursor.Column));
        for (int c = 0; c < 69; c++) Assert.Equal("64/00", Cell(emulator, 24, c));
        for (int c = 69; c < Columns; c++) Assert.Equal("00/00", Cell(emulator, 24, c));
        for (int c = 0; c < 79; c++) Assert.Equal("61/00", Cell(emulator, 0, c));
        for (int c = 0; c < 79; c++) Assert.Equal("63/00", Cell(emulator, 23, c));
    }

    [Fact]
    public void CsiNXRunsOverTheEndOfTheRowIntoTheNextAndDoesNotWrapToRowOne()
    {
        // Q3, case CSI 24;70H then CSI 100X: row 24 cols 70-79 and row 25 cols 1-79 go to
        // 00/00; row 1 and row 23 are unchanged; the cursor stays at row 24 col 70.
        TDV2200Emulator emulator = Make(stateA: false, crlf: false);
        Fill(emulator);
        Host(emulator, Encoding.ASCII.GetBytes("\u001b[24;70H\u001b[100X"));

        Assert.Equal((23, 69), (emulator.Cursor.Row, emulator.Cursor.Column));
        for (int c = 0; c < 69; c++) Assert.Equal("63/00", Cell(emulator, 23, c));
        for (int c = 69; c < Columns; c++) Assert.Equal("00/00", Cell(emulator, 23, c));
        for (int c = 0; c < Columns; c++) Assert.Equal("00/00", Cell(emulator, 24, c));
        for (int c = 0; c < 79; c++) Assert.Equal("61/00", Cell(emulator, 0, c));
        for (int c = 0; c < 79; c++) Assert.Equal("62/00", Cell(emulator, 22, c));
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

    // Rows 1, 23, 24 and 25, columns 1-79, filled with a, b, c and d, as the measurement shows
    // them before the erase (column 80 reads 00 there).
    private static void Fill(TDV2200Emulator emulator)
    {
        int[] rows = { 1, 23, 24, 25 };
        byte[] letters = { 0x61, 0x62, 0x63, 0x64 };
        for (int i = 0; i < rows.Length; i++)
        {
            Host(emulator, Encoding.ASCII.GetBytes("\u001b[" + rows[i] + ";1H"));
            for (int c = 0; c < 79; c++) Host(emulator, letters[i]);
        }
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

    private static string Cell(TDV2200Emulator emulator, int row, int column)
    {
        (string code, string attr) = Tdv2200SpecHostSequenceTests.Read(emulator, row, column);
        return code + "/" + attr;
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
