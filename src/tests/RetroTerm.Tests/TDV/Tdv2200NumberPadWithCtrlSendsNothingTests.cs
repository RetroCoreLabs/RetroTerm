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
/// CTRL with a number-pad key on the TDV 2200 sends nothing, in Numeric and in Function mode
/// (PLAN.md Q2a).
/// </summary>
/// <remarks>
/// Measured 24 December 2026 on the real 9 S firmware in RetroCore (Tdv2200NumberPadCtrlTests): with
/// Extended Control on, every number-pad key (0-9, decimal point, minus, ENTER) sends its digit or CR
/// in Numeric mode and CSI 68 _ to CSI 81 _ in Function mode, and with CTRL held sends nothing in
/// either mode. The control case in the same rig, CTRL with A, sends 01, so CTRL does reach the
/// firmware. The pad's own space key (D54) has no PC key in the rig and was not measured.
/// </remarks>
public class Tdv2200NumberPadWithCtrlSendsNothingTests
{
    [Theory]
    [InlineData("A51")]
    [InlineData("A53")]
    [InlineData("B51")]
    [InlineData("B52")]
    [InlineData("B53")]
    [InlineData("B54")]
    [InlineData("C51")]
    [InlineData("C52")]
    [InlineData("C53")]
    [InlineData("C54")]
    [InlineData("D51")]
    [InlineData("D52")]
    [InlineData("D53")]
    public void CtrlWithANumberPadKeySendsNothingInEitherMode(string grid)
    {
        Assert.Null(TDV2200KeyRegistry.GetSequence(grid, extendedMode: true, numPadFuncMode: true, ctrl: true));
        Assert.Null(TDV2200KeyRegistry.GetSequence(grid, extendedMode: true, numPadFuncMode: false, ctrl: true));
    }

    [Theory]
    [InlineData("A51", "\u001b[68_")]
    [InlineData("D53", "\u001b[77_")]
    [InlineData("B54", "\u001b[81_")]
    public void WithoutCtrlFunctionModeStillSendsTheMeasuredSequence(string grid, string expected)
    {
        Assert.Equal(expected, TDV2200KeyRegistry.GetSequence(grid, extendedMode: true, numPadFuncMode: true));
    }
}
