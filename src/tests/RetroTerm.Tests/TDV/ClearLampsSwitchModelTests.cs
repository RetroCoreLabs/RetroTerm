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
/// Mode 61, the Clear Lamps switch, belongs to the TDV 2215 and the TDV 2200, not the TDV 1200.
/// </summary>
/// <remarks>
/// The TDV 2215 Functional Specifications give mode 61 (sections 4.2.10 and 8.7.1). The TDV 2200/9 S
/// User's Guide does not list it, but the 2200/9 S firmware's own mode table (U32 91BA, read by the
/// SM/RM code at U93 3AD2) does - read 20 December 2026, so the 2200 obeys it as the real terminal
/// does. The TDV 1200 manual (ND-12054-1 5.64) does not list it: on the 1200 CSI 61 h goes to the
/// ANSI modes, which do not know it and count it, and SYN goes on clearing the lamps.
/// </remarks>
public class ClearLampsSwitchModelTests
{
    private const char Enq = (char)0x05;
    private const char Ack = (char)0x06;
    private const char Nak = (char)0x15;
    private const char Syn = (char)0x16;

    private static TDVEmulatorBase Create(string model)
    {
        return model switch
        {
            "1200" => new TDV1200Emulator(80, 25, 100),
            "2200" => new TDV2200Emulator(80, 25, 100),
            _ => new TDV2215Emulator(80, 25, 100),
        };
    }

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [Theory]
    [InlineData("1200")]
    public void Mode61IsNotATdvModeOnModelsWhoseManualLacksIt(string model)
    {
        var emulator = Create(model);

        Send(emulator, "\u001b[61h");

        Assert.Equal(TDVEmulatorBase.TDVClearLampsSwitch.Both, emulator.ClearLampsSwitch);
        Assert.NotEmpty(emulator.UnrecognisedSequences);
    }

    [Theory]
    [InlineData("1200")]
    public void SynStillClearsTheLampsAfterMode61OnThoseModels(string model)
    {
        var emulator = Create(model);
        Send(emulator, "\u001b[61h");
        Send(emulator, "" + Enq + Ack + Nak);

        Send(emulator, "" + Syn);

        Assert.Equal((false, false, false), emulator.KeyboardLights);
    }

    [Theory]
    [InlineData("2215")]
    [InlineData("2200")]
    public void The2215And2200ObeyMode61(string model)
    {
        var emulator = Create(model);

        Send(emulator, "\u001b[61h");

        Assert.Equal(TDVEmulatorBase.TDVClearLampsSwitch.Key, emulator.ClearLampsSwitch);
        Assert.Empty(emulator.UnrecognisedSequences);
    }
}
