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
/// The TDV 2215 in TDV 2115 compatible mode (Extended Control switch OFF) shows every escape
/// sequence except ESC Q as text: "If control sequences are received, the ESC code will be
/// ignored, while the rest of the sequence will be displayed ... The only exception from this rule
/// is ESC Q which turns the Extended Control switch (EC) on" (TDV 2215 Functional Specifications,
/// section 3.1; again in 7.9.2).
/// </summary>
/// <remarks>
/// Until 4 December 2026 every sequence was still carried out in 2115 mode. The TDV 1200 and TDV
/// 2200 are not changed: their manuals do not state this rule (BUGS.md B48).
/// </remarks>
public class Tdv2215CompatibleModeEscapeTests
{
    private const char Escape = (char)0x1B;

    private static TDVEmulatorBase Tdv2215In2115Mode()
    {
        var emulator = (TDVEmulatorBase)EmulatorFactory.CreateEmulator("TDV2215", 80, 25, 100);
        // Mode 66 RESET is the 2115 side of the Extended Control switch (2215 section 8.7.1).
        emulator.ProcessData(Encoding.ASCII.GetBytes(Escape + "[66l"));
        Assert.True(emulator.Is2115CompatibilityMode);
        return emulator;
    }

    private static string Row(TerminalEmulatorBase emulator, int row, int length)
    {
        var text = new StringBuilder();
        for (int col = 0; col < length; col++)
        {
            text.Append((char)emulator.Buffer.GetCell(row, col).Codepoint);
        }

        return text.ToString();
    }

    [Fact]
    public void AControlSequenceIsShownAsTextWithoutItsEsc()
    {
        var emulator = Tdv2215In2115Mode();

        emulator.ProcessData(Encoding.ASCII.GetBytes(Escape + "[2J" + Escape + "[5;10H"));

        // Nothing erased, the cursor not moved: the rest of each sequence is ordinary text.
        Assert.Equal("[2J[5;10H", Row(emulator, 0, 9));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(9, emulator.Cursor.Column);
        Assert.True(emulator.Is2115CompatibilityMode);
    }

    [Fact]
    public void EscQStillTurnsExtendedControlOnAndSequencesActAgain()
    {
        var emulator = Tdv2215In2115Mode();

        emulator.ProcessData(Encoding.ASCII.GetBytes(Escape + "Q"));
        Assert.False(emulator.Is2115CompatibilityMode);
        Assert.NotEqual((uint)'Q', emulator.Buffer.GetCell(0, 0).Codepoint);

        emulator.ProcessData(Encoding.ASCII.GetBytes(Escape + "[5;10H"));
        Assert.Equal(4, emulator.Cursor.Row);
        Assert.Equal(9, emulator.Cursor.Column);
    }

    [Fact]
    public void AnEscFollowedByAC0ControlIgnoresTheEscAndCarriesOutTheControl()
    {
        var emulator = Tdv2215In2115Mode();

        // ESC then BS: the ESC is ignored, the BS backspaces as any C0 code does (3.1, table 3.1).
        emulator.ProcessData(Encoding.ASCII.GetBytes("ab" + Escape + "\bc"));

        Assert.Equal("ac", Row(emulator, 0, 2));
    }
}
