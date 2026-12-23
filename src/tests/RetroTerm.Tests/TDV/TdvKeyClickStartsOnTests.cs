//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The key click starts On on the TDV 2200 and 2215, as ndterm (RetroTermWeb 1c34c62).
/// </summary>
/// <remarks>
/// TDV 2215 manual 5.3, the factory soft-switch list: "Key Click On". The TDV 2200/9 S set-up lists Key
/// Click (5F14) as On / Off with On the first choice (docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md,
/// the set-up table). The TDV 1200 is not changed: its manual (ND-12054, 4.15 and the mode 4 table) gives
/// what SET and RESET do but no power-on value.
/// </remarks>
public class TdvKeyClickStartsOnTests
{
    [Fact]
    public void Tdv2200StartsWithTheKeyClickOn_AndAResetPutsItBack()
    {
        var emulator = new TDV2200Emulator(80, 24);
        Assert.True(emulator.KeyClickEnabled);

        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\x1b[53h"));
        Assert.False(emulator.KeyClickEnabled);

        emulator.ResetToInitialState();
        Assert.True(emulator.KeyClickEnabled);
    }

    [Fact]
    public void Tdv2215StartsWithTheKeyClickOn()
    {
        var emulator = new TDV2215Emulator(80, 24);
        Assert.True(emulator.KeyClickEnabled);
    }
}
