//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The ND private mode list, CSI &gt; n1 ; ... nn h and l (ND Display Terminal 1200, ND-12054-1,
/// section 5.64, pages 104 to 106).
/// </summary>
/// <remarks>
/// The manual's '&gt;' table holds modes 1 to 7 only, RM and SM have no default, and "For undefined
/// parameters the sequences are ignored and a parameter error occurs." Until 4 December 2026 a
/// '&gt;' list that held no defined mode lost its '&gt;' and went to the plain ANSI modes, so
/// CSI &gt; 20 h switched on the line feed/new line mode, and CSI &gt; 8;9 l (TDV 1200/1, SINTRAN
/// types 110 and 113, at program start) was counted as plain modes 8 and 9; an empty list, as
/// CSI &gt; BS h leaves (SINTRAN types 100 and 103, one table file), vanished without a count.
/// </remarks>
public class NdPrivateModeListTests
{
    private const char Escape = (char)0x1B;

    private static TerminalEmulatorBase Tdv(string type)
    {
        return EmulatorFactory.CreateEmulator(type, 80, 25, 100);
    }

    private static void Send(TerminalEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [Theory]
    [InlineData("TDV1200")]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void AnUndefinedNdPrivateModeIsNotTakenForAPlainMode(string type)
    {
        var emulator = Tdv(type);

        // Mode 20 is not in the '>' table. As a plain mode it is LNM, which makes a line feed
        // also return the carriage; that must not happen.
        Send(emulator, "abcde" + Escape + "[>20h\n");

        Assert.Equal(5, emulator.Cursor.Column);
        Assert.False(emulator.UnrecognisedSequences.ContainsKey("mode 20 set"), "the '>' was dropped and 20 counted as a plain mode");
        Assert.True(emulator.UnrecognisedSequences.ContainsKey("CSI > mode 20 set"), "the parameter error was not counted");
    }

    [Fact]
    public void TheTdv1200StartTextsEightAndNineAreParameterErrorsNotPlainModes()
    {
        var emulator = Tdv("TDV1200");

        Send(emulator, Escape + "[>8;9l");

        Assert.True(emulator.UnrecognisedSequences.ContainsKey("CSI > mode 8 reset"));
        Assert.True(emulator.UnrecognisedSequences.ContainsKey("CSI > mode 9 reset"));
        Assert.False(emulator.UnrecognisedSequences.ContainsKey("mode 8 reset"));
        Assert.False(emulator.UnrecognisedSequences.ContainsKey("mode 9 reset"));
    }

    [Fact]
    public void AnEmptyNdPrivateModeListIsCountedRatherThanLost()
    {
        var emulator = Tdv("TDV2200");

        Send(emulator, Escape + "[>h");

        Assert.True(emulator.UnrecognisedSequences.ContainsKey("CSI > mode (none) set"), "an empty '>' list vanished");
    }

    [Fact]
    public void ADefinedNdPrivateModeIsStillObeyed()
    {
        var emulator = Tdv("TDV1200");

        // Mode 4, key click: RESET is DISABLE, SET is ENABLE (5.64).
        Send(emulator, Escape + "[>4h");
        Assert.True(((RetroTerm.Core.Terminal.Emulators.TDV.TDVEmulatorBase)emulator).KeyClickEnabled);
        Send(emulator, Escape + "[>4l");
        Assert.False(((RetroTerm.Core.Terminal.Emulators.TDV.TDVEmulatorBase)emulator).KeyClickEnabled);
        Assert.Empty(emulator.UnrecognisedSequences);
    }
}
