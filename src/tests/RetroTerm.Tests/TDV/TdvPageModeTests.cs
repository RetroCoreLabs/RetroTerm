//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The Roll/Page switch at PAGE: the screen does not roll at the bottom line.
/// </summary>
/// <remarks>
/// TDV 2215 Functional Specifications 4.2.8: "When the switch setting is PAGE, no roll-up will take
/// place, and action on the bottom line will encounter the same effects as action on a line when
/// the EOL switch (section 4.2.7) is set to STOP." Mode 47 (8.7.1): RM ROLL, SM PAGE.
/// TDV 2200/9 S firmware (docs/spec/TDV1200/ROM/TDV2200-9S-FIRMWARE-FINDINGS.md): LF 257F "at the
/// bottom scrolls only in Roll mode"; End of Line Wrap ON "on row 25 only in Roll mode ... in Page
/// mode the cursor stays". ND-12054-1 (TDV 1200) 5.33 LF: "If page mode is set, the sequence is
/// ignored"; 5.62 RI on the first line: "If page mode is set, the sequence is ignored"; mode is
/// ND private 3 (CSI &gt; 3 h). Until 23 December 2026 the switch was held and reported, and the
/// screen rolled anyway.
/// </remarks>
public class TdvPageModeTests
{
    private const char Escape = (char)0x1B;

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    private static TDVEmulatorBase Build(string model)
    {
        return model switch
        {
            "1200" => new TDV1200Emulator(80, 25, 100),
            "2200" => new TDV2200Emulator(80, 25, 100),
            _ => new TDV2215Emulator(80, 25, 100),
        };
    }

    private static string PageModeOn(string model)
    {
        return model == "1200" ? Escape + "[>3h" : Escape + "[47h";
    }

    private static char CharAt(TDVEmulatorBase emulator, int row, int column)
    {
        return (char)emulator.Buffer.GetCell(row, column).Codepoint;
    }

    [Theory]
    [InlineData("1200")]
    [InlineData("2200")]
    [InlineData("2215")]
    public void InPageModeALineFeedOnTheBottomLineDoesNotRoll(string model)
    {
        var emulator = Build(model);
        Send(emulator, "TOP" + PageModeOn(model) + Escape + "[25;5H" + "\n");

        Assert.True(emulator.PageMode);
        Assert.Equal('T', CharAt(emulator, 0, 0));
        Assert.Equal(24, emulator.Cursor.Row);
        Assert.Equal(4, emulator.Cursor.Column);
    }

    [Theory]
    [InlineData("1200")]
    [InlineData("2200")]
    [InlineData("2215")]
    public void InRollModeALineFeedOnTheBottomLineRolls(string model)
    {
        var emulator = Build(model);
        Send(emulator, "TOP" + Escape + "[25;5H" + "\n");

        Assert.False(emulator.PageMode);
        Assert.NotEqual('T', CharAt(emulator, 0, 0));
        Assert.Equal(24, emulator.Cursor.Row);
    }

    [Theory]
    [InlineData("2200")]
    [InlineData("2215")]
    public void InPageModeWritingPastTheLastColumnOfTheBottomLineOverwritesItLikeEolStop(string model)
    {
        var emulator = Build(model);
        var text = new StringBuilder();
        text.Append("TOP").Append(PageModeOn(model)).Append(Escape).Append("[36h").Append(Escape).Append("[25;1H");
        for (int i = 0; i < 79; i++) text.Append('A');
        text.Append("BC");

        Send(emulator, text.ToString());

        Assert.Equal('T', CharAt(emulator, 0, 0));
        Assert.Equal('C', CharAt(emulator, 24, 79));
        Assert.Equal('A', CharAt(emulator, 24, 0));
        Assert.Equal(24, emulator.Cursor.Row);
    }

    [Fact]
    public void Tdv2215In2115ModeALineFeedOnTheBottomLineDoesNotRollInPageMode()
    {
        var emulator = Build("2215");

        // Page mode, then Extended Control off (mode 66 RM), then DLE to row 25 column 1.
        Send(emulator, "TOP" + Escape + "[47h" + Escape + "[66l");
        Assert.True(emulator.Is2115CompatibilityMode);
        emulator.ProcessData(new byte[] { 0x10, 24, 0, 0x0A });

        Assert.Equal('T', CharAt(emulator, 0, 0));
        Assert.Equal(24, emulator.Cursor.Row);
    }

    [Fact]
    public void Tdv1200InPageModeReverseIndexOnTheTopLineDoesNotRollDown()
    {
        var emulator = Build("1200");
        Send(emulator, "TOP" + PageModeOn("1200") + Escape + "[1;1H" + Escape + "M");

        Assert.Equal('T', CharAt(emulator, 0, 0));
        Assert.Equal(0, emulator.Cursor.Row);
    }
}
