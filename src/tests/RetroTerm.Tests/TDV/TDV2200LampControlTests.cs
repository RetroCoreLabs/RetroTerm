//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// TDV 2200 lamp control as the TDV 2200/9 S firmware (Rev. Lev. 22) does it: CSI n S on
/// (3527), CSI n T blink (3595), CSI n R off (355E), DCS L n s ST (8B9E). The cases follow the
/// new-planc session's C tests csi_lamps and dcs_lamps (RetroTermWeb c/tests/test_tdv.c).
/// On every other terminal CSI S and CSI T still scroll.
/// </summary>
public class TDV2200LampControlTests
{
    private const TDVMessageLampState Off = TDVMessageLampState.Off;
    private const TDVMessageLampState On = TDVMessageLampState.Lit;
    private const TDVMessageLampState Blink = TDVMessageLampState.Blinking;

    // "~E" stands for ESC, so no raw control byte lands in this file.
    private static void Feed(TerminalEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text.Replace("~E", ((char)0x1B).ToString())));
    }

    private static TDVMessageLampState[] Lamps(TDV2200Emulator emulator)
    {
        var states = new TDVMessageLampState[4];
        for (int i = 0; i < 4; i++)
            states[i] = emulator.MessageLEDs.GetState(i + 1);
        return states;
    }

    private static TDV2200Emulator Lit(string setup)
    {
        var emulator = new TDV2200Emulator(80, 24);
        Feed(emulator, setup);
        return emulator;
    }

    [Fact]
    public void CsiSLightsTheLamp()
    {
        Assert.Equal(new[] { Off, On, Off, Off }, Lamps(Lit("~E[2S")));
    }

    [Fact]
    public void CsiTBlinksTheLamp()
    {
        Assert.Equal(new[] { Off, Off, Blink, Off }, Lamps(Lit("~E[3T")));
    }

    [Fact]
    public void CsiRClearsTheLamp()
    {
        Assert.Equal(new[] { On, Off, On, On }, Lamps(Lit("~E[1;2;3;4S~E[2R")));
    }

    [Fact]
    public void SeveralNumbersApplyToEach()
    {
        Assert.Equal(new[] { Blink, On, Blink, Off }, Lamps(Lit("~E[2S~E[1;3T")));
    }

    [Fact]
    public void SAndTWithNoNumberOrZeroDoNothing()
    {
        Assert.Equal(new[] { On, Off, Off, Off }, Lamps(Lit("~E[1S~E[S~E[T~E[0S~E[0T")));
    }

    [Fact]
    public void RWithNoNumberClearsAll()
    {
        Assert.Equal(new[] { Off, Off, Off, Off }, Lamps(Lit("~E[1;2S~E[3T~E[R")));
    }

    [Fact]
    public void RWithZeroClearsAll()
    {
        Assert.Equal(new[] { Off, Off, Off, Off }, Lamps(Lit("~E[1;2;3;4S~E[0R")));
    }

    [Fact]
    public void NineOrMoreEndsTheSequenceAndDropsTheNumbersBeforeIt()
    {
        // Taken last to first: 2 is set, 9 ends it, so 4 is never reached.
        Assert.Equal(new[] { Off, On, Off, Off }, Lamps(Lit("~E[4;9;2S")));
    }

    [Fact]
    public void FiveToEightHaveNoLampHereAndDoNotEndTheSequence()
    {
        Assert.Equal(new[] { On, Off, Off, Off }, Lamps(Lit("~E[5;6;7;8;1S~E[5T~E[8R")));
    }

    [Fact]
    public void LampSequencesDoNotScrollTheTdv2200()
    {
        var emulator = Lit("A\r\nB~E[1S~E[1T~E[1R~E[S~E[T~E[R");
        Assert.Equal((uint)'A', emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal((uint)'B', emulator.Buffer.GetCell(1, 0).Codepoint);
    }

    [Fact]
    public void DcsLSetsOneLampPerString()
    {
        Assert.Equal(new[] { On, Off, On, Blink }, Lamps(Lit("~EPL11~E\\~EPL42~E\\~EPL31~E\\")));
    }

    [Fact]
    public void DcsLZeroTurnsTheLampOffAndAnUnknownStateDoesNothing()
    {
        var emulator = Lit("~EPL11~E\\~EPL42~E\\~EPL31~E\\");
        Feed(emulator, "~EPL10~E\\~EPL40~E\\~EPL33~E\\");
        Assert.Equal(new[] { Off, Off, On, Off }, Lamps(emulator));
    }

    [Fact]
    public void DcsLWithoutAStateChangesNothing()
    {
        Assert.Equal(new[] { Off, Off, Off, Off }, Lamps(Lit("~EPL2~E\\")));
    }

    [Fact]
    public void SintranStartTextClearsTheLamps()
    {
        // SINTRAN terminal type 93 (DDBTABLES-C11.VTM at 256A) start text, one string per
        // lamp, each ended by ST, as PedStartupCaptureTests captured it from D100.
        var emulator = Lit("~E[1;2;3;4S");
        Feed(emulator, "~EPL10~E\\~EPL20~E\\~EPL30~E\\~EPL40~E\\");
        Assert.Equal(new[] { Off, Off, Off, Off }, Lamps(emulator));
    }

    [Fact]
    public void SintranEndTextClearsAllFourLamps()
    {
        var emulator = Lit("~E[1;2S~E[3;4T");
        Feed(emulator, "~E[1;2;3;4R");
        Assert.Equal(new[] { Off, Off, Off, Off }, Lamps(emulator));
    }

    [Fact]
    public void Vt100StillScrollsUpOnCsiS()
    {
        var emulator = new VT100Emulator(80, 24, 1000);
        Feed(emulator, "A\r\nB~E[S");
        Assert.Equal((uint)'B', emulator.Buffer.GetCell(0, 0).Codepoint);
    }

    [Fact]
    public void Vt100StillScrollsDownOnCsiT()
    {
        var emulator = new VT100Emulator(80, 24, 1000);
        Feed(emulator, "A~E[T");
        Assert.Equal((uint)'A', emulator.Buffer.GetCell(1, 0).Codepoint);
    }
}
