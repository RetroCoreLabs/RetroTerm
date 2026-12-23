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
/// Mode 61, the Clear Lamps switch (CLL), and what it does to SYN (TDV 2215 Functional
/// Specifications 4.2.10 and 8.7.1).
/// </summary>
/// <remarks>
/// 8.7.1: RM is BOTH, 1.SM is KEY, 2.SM is SYN. 4.2.10: "When the switch is in the SYN position,
/// the lamps are cleared by the SYN code &lt;16&gt;. When the switch is in the KEY position, the
/// lamps are cleared by the CLEAR key. The BOTH position combines the two above cases." The
/// power-on list in chapter 4 gives "Clear Lamps Both". Until 4 December 2026 mode 61 was counted
/// as unhandled and SYN always cleared the lamps.
/// </remarks>
public class ClearLampsSwitchTests
{
    private const char Escape = (char)0x1B;
    private const char Enq = (char)0x05;
    private const char Ack = (char)0x06;
    private const char Nak = (char)0x15;
    private const char Syn = (char)0x16;

    private static TDV2215Emulator Tdv2215()
    {
        return new TDV2215Emulator(80, 25, 100);
    }

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [Fact]
    public void AtPowerOnTheSwitchIsBoth()
    {
        Assert.Equal(TDVEmulatorBase.TDVClearLampsSwitch.Both, Tdv2215().ClearLampsSwitch);
    }

    [Theory]
    [InlineData("[61l", TDVEmulatorBase.TDVClearLampsSwitch.Both)]
    [InlineData("[61l" + "\u001b[61h", TDVEmulatorBase.TDVClearLampsSwitch.Key)]
    [InlineData("[61l" + "\u001b[61;61h", TDVEmulatorBase.TDVClearLampsSwitch.Syn)]
    [InlineData("[61;61h" + "\u001b[61l", TDVEmulatorBase.TDVClearLampsSwitch.Both)]
    public void Mode61WalksBothKeySyn(string sequence, TDVEmulatorBase.TDVClearLampsSwitch expected)
    {
        var emulator = Tdv2215();

        Send(emulator, Escape + sequence);

        Assert.Equal(expected, emulator.ClearLampsSwitch);
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Theory]
    [InlineData("[61l", false)]               // BOTH: SYN clears
    [InlineData("[61h", true)]                // KEY: only the CLEAR key clears
    [InlineData("[61;61h", false)]            // SYN: SYN clears
    public void SynClearsTheLampsUnlessTheSwitchIsKey(string sequence, bool lampsStayLit)
    {
        var emulator = Tdv2215();
        Send(emulator, Escape + sequence);
        Send(emulator, "" + Enq + Ack + Nak);
        Assert.Equal((true, true, true), emulator.KeyboardLights);

        Send(emulator, "" + Syn);

        Assert.Equal((lampsStayLit, lampsStayLit, lampsStayLit), emulator.KeyboardLights);
    }

    /// <summary>
    /// The CLEAR key (keyboard code FBh) obeys the switch too: it clears L1 to L3 in BOTH and KEY,
    /// and not in SYN.
    /// </summary>
    /// <remarks>
    /// 4.2.10: "When the switch is in the KEY position, the lamps are cleared by the CLEAR key
    /// (6.3.9). The BOTH position combines the two above cases." 6.3.6 CLEAR: "Depending on the
    /// CLL switch the CLEAR key may also clear the ACK, NAK and ENQ indicators on the keyboard."
    /// The 2215 firmware's CLEAR (24CF) runs clear_lamps 3607 unless Clear Lamps is Syn. Until
    /// 23 December 2026 the CLEAR key cleared no lamp in any position.
    /// </remarks>
    [Theory]
    [InlineData("[61l", false)]               // BOTH: CLEAR clears
    [InlineData("[61h", false)]               // KEY: CLEAR clears
    [InlineData("[61;61h", true)]             // SYN: only SYN clears
    public void TheClearKeyClearsTheLampsUnlessTheSwitchIsSyn(string sequence, bool lampsStayLit)
    {
        var emulator = Tdv2215();
        Send(emulator, Escape + sequence);
        Send(emulator, "" + Enq + Ack + Nak);
        Assert.Equal((true, true, true), emulator.KeyboardLights);

        var output = new System.Collections.Generic.List<byte>();
        Tdv2215KeyOutcome outcome = emulator.PressKeyboardCode(Tdv4024Keyboard.ClearCode, output, out _);

        Assert.Equal(Tdv2215KeyOutcome.Clear, outcome);
        Assert.Empty(output);
        Assert.Equal((lampsStayLit, lampsStayLit, lampsStayLit), emulator.KeyboardLights);
    }
}
