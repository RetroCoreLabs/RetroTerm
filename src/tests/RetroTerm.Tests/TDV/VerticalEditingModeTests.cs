//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// VEM, the Vertical Editing Mode switch, mode 7: CSI 7 l is FOLLOWING, CSI 7 h is PRECEDING.
/// </summary>
/// <remarks>
/// <para>
/// The number and the direction: TDV 2215 Functional Specifications section 8.7.1 (7, RM FOL,
/// 1.SM PRE) and ND-12054-1 section 5.64 (7, Reset FOLLOWING, Set PRECEDING). ND-12054-1 chapter
/// 4.4 prints the opposite (SET MODE: FOLLOWING); that disagreement is BUGS.md B49 and only the
/// two tables, which agree, are implemented.
/// </para>
/// <para>
/// What PRECEDING does to IL and DL: TDV 2215 section 8.7 (IL "p1 erased lines are inserted at the
/// active line and down/up-ward. The contents of the active line and all following/preceding lines
/// are shifted away from the active line"; DL "the active line and the p1-1 following or preceding
/// lines are removed. The contents of all adjacent lines are shifted towards the active line"), and
/// the 1200 User Guide ND-12045-1, Display menu: "Preceding: Insertion of a line will cause the
/// line with the cursor, and the lines above, to move up one line. If a line is deleted, the lines
/// above will move down one line."
/// </para>
/// </remarks>
public class VerticalEditingModeTests
{
    private const char Escape = (char)0x1B;

    private static TerminalEmulatorBase WithSixLetteredLines(string type)
    {
        var emulator = EmulatorFactory.CreateEmulator(type, 80, 25, 100);
        Send(emulator, "A\r\nB\r\nC\r\nD\r\nE\r\nF" + Escape + "[4;1H");
        Assert.Equal(3, emulator.Cursor.Row);
        return emulator;
    }

    private static void Send(TerminalEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    /// <summary>
    /// The first column of rows 0 to 5, a blank cell written as '.'.
    /// </summary>
    private static string FirstColumn(TerminalEmulatorBase emulator)
    {
        var text = new StringBuilder();
        for (int row = 0; row < 6; row++)
        {
            uint codepoint = emulator.Buffer.GetCell(row, 0).Codepoint;
            text.Append(codepoint <= ' ' ? '.' : (char)codepoint);
        }

        return text.ToString();
    }

    [Theory]
    [InlineData("TDV1200")]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void FollowingIsThePowerOnSettingAndInsertsDownward(string type)
    {
        var emulator = WithSixLetteredLines(type);

        Send(emulator, Escape + "[L");

        Assert.Equal("ABC.DE", FirstColumn(emulator));
        Assert.False(((TDVEmulatorBase)emulator).VerticalEditingPreceding);
    }

    [Theory]
    [InlineData("TDV1200")]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void PrecedingInsertShiftsTheActiveLineAndTheLinesAboveUp(string type)
    {
        var emulator = WithSixLetteredLines(type);

        Send(emulator, Escape + "[7h" + Escape + "[L");

        Assert.Equal("BCD.EF", FirstColumn(emulator));
        Assert.Equal(3, emulator.Cursor.Row);
        Assert.False(emulator.UnrecognisedSequences.ContainsKey("mode 7 set"), "mode 7 was not taken as VEM");
        Assert.True(((TDVEmulatorBase)emulator).VerticalEditingPreceding);
    }

    [Theory]
    [InlineData("TDV1200")]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void PrecedingDeleteRemovesTheActiveLineAndTheLinesAboveAndShiftsDown(string type)
    {
        var emulator = WithSixLetteredLines(type);

        Send(emulator, Escape + "[7h" + Escape + "[2M");

        Assert.Equal("..ABEF", FirstColumn(emulator));
    }

    [Theory]
    [InlineData("TDV1200")]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void ResetModeSevenReturnsToFollowing(string type)
    {
        var emulator = WithSixLetteredLines(type);

        Send(emulator, Escape + "[7h" + Escape + "[7l" + Escape + "[M");

        Assert.Equal("ABCEF.", FirstColumn(emulator));
        Assert.False(emulator.UnrecognisedSequences.ContainsKey("mode 7 reset"), "mode 7 was not taken as VEM");
    }

    [Fact]
    public void ReportTwoParameterOneBitTwoIsSetWhilePreceding()
    {
        // ND-12054-1 section 5.48, report type 2, p1 bit 2 "Vertical editing mode". Power on
        // answers ESC[2;0;16;0x (NdrqTerminalParameterReportTests); PRECEDING adds 4 to p1.
        var emulator = (TDVEmulatorBase)WithSixLetteredLines("TDV1200");
        var wire = new System.Collections.Generic.List<string>();
        emulator.DataToSend += bytes => wire.Add(Encoding.ASCII.GetString(bytes));

        Send(emulator, Escape + "[7h" + Escape + "[2x");

        Assert.True(emulator.VerticalEditingPreceding);
        Assert.Single(wire);
        Assert.StartsWith(Escape + "[2;4;", wire[0]);
    }
}
