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
/// The key click at power-on: Off on the TDV 2200, On on the TDV 2215.
/// </summary>
/// <remarks>
/// TDV 2200: measured 23 December 2026 on the 9 S firmware in RetroCore
/// (Tdv2200DefaultSetupTests.FreshTerminal_PrinterAndBellFields): a fresh terminal unpacks Key Click
/// (5F14) as 01, and the set-up menu's choices for it are "On, Off" in that order
/// (docs\spec\TDV1200\ROM\ghidra-command-lists.md), so it starts Off. TDV 2215: its manual 5.3, the
/// factory soft-switch list, "Key Click On". The TDV 1200 is not changed: its manual (ND-12054) gives
/// no power-on value.
/// </remarks>
public class TdvKeyClickStartsOnTests
{
    [Fact]
    public void Tdv2200StartsWithTheKeyClickOff_AndAResetPutsItBack()
    {
        var emulator = new TDV2200Emulator(80, 24);
        Assert.False(emulator.KeyClickEnabled);

        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\x1b[53l"));
        Assert.True(emulator.KeyClickEnabled);

        emulator.ResetToInitialState();
        Assert.False(emulator.KeyClickEnabled);
    }

    [Fact]
    public void Tdv2215StartsWithTheKeyClickOn()
    {
        var emulator = new TDV2215Emulator(80, 24);
        Assert.True(emulator.KeyClickEnabled);
    }
}
