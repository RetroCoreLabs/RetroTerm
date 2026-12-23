//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// What a PC number-pad key sends on a TDV 2200 while the host has put the numeric pad in
/// Function mode (CSI 80 h).
/// </summary>
/// <remarks>
/// <para><b>Sources</b></para>
/// <para>
/// PC key to 4580 key: the shared spec's PC key map, src\tests\RetroTerm.Tests\TDV\Spec\pc-keymap.json
/// (NumPad0 presses A51, NumPad1 B51, NumPad2 B52, NumPad3 B53, NumPad4 C51, NumPad5 C52, NumPad6 C53,
/// NumPad7 D51, NumPad8 D52, NumPad9 D53, Subtract C54, Decimal A53; its modifierRule: "PC Shift and
/// Ctrl are the 4580's Shift and Ctrl on every mapped key").
/// </para>
/// <para>
/// What the 4580 key sends in Function mode: TDV-2200/9 User's Guide section 9.2, "If the soft-switch
/// 'Numeric Pad' is set to 'Function' mode, the numeric pad keys send the CSI sequences listed below
/// instead of the ASCII characters marked on the key tops", "The Extended Control Mode switch MUST be
/// in the ON state", one code for Unshift and Shift: A51 1B 5B 36 38 5F, B51 36 39, B52 37 30,
/// B53 37 31, C51 37 32, C52 37 33, C53 37 34, D51 37 35, D52 37 36, D53 37 37, A53 37 38, C54 37 39
/// (docs\spec\TDV2200\OCR\TDV-2200_9-User-s_Guide-ND_combined.md; the OCR's 3F at D51-D53 is the
/// misreading docs\spec\Keyboards\keyboard-spec.md 6.8.4 records, and section 9.3 of the same guide
/// gives every one of these keys as 1B 5B 3? 3? 5F). Section 11.2: CSI 80 h is "Numeric pad to
/// Function mode", CSI 80 l "Numeric pad to Numeric mode".
/// </para>
/// <para>
/// With Ctrl: keys.json (measured on the 9 S firmware) gives every pad key a ROM ctrl code of
/// nothing, "the keyboard sends nothing for this key in this state, so the terminal gets nothing".
/// The keyboard does not know the pad's mode, so nothing reaches the terminal in Function mode either.
/// </para>
/// <para>
/// A null from the mapper means the key is left to the typed-text path, which types the digit;
/// keys.json gives those digits (A51 30h and so on) for both states with the pad in Numeric mode.
/// </para>
/// </remarks>
[Collection("TDVKeyBinding")]
public class Tdv2200NumericPadFunctionModeTests
{
    public Tdv2200NumericPadFunctionModeTests()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
        TDVPushKeyConfiguration.ResetForTesting();
    }

    private static TerminalModes ModesAfter(string hostText)
    {
        var emulator = new TDV2200Emulator(80, 25, 100);
        emulator.ProcessData(Encoding.ASCII.GetBytes(hostText));
        return emulator.GetActiveModes();
    }

    // State B (Extended Control Mode on, RetroTerm's TDV 2200 default) with CSI 80 h.
    [Theory]
    [InlineData(96, "\x1B[68_")]    // NumPad0 -> A51
    [InlineData(97, "\x1B[69_")]    // NumPad1 -> B51
    [InlineData(98, "\x1B[70_")]    // NumPad2 -> B52
    [InlineData(99, "\x1B[71_")]    // NumPad3 -> B53
    [InlineData(100, "\x1B[72_")]   // NumPad4 -> C51
    [InlineData(101, "\x1B[73_")]   // NumPad5 -> C52
    [InlineData(102, "\x1B[74_")]   // NumPad6 -> C53
    [InlineData(103, "\x1B[75_")]   // NumPad7 -> D51
    [InlineData(104, "\x1B[76_")]   // NumPad8 -> D52
    [InlineData(105, "\x1B[77_")]   // NumPad9 -> D53
    [InlineData(109, "\x1B[79_")]   // Subtract -> C54
    [InlineData(110, "\x1B[78_")]   // Decimal -> A53
    public void InStateBFunctionModeThePadKeySendsItsCsiSequence(int vk, string expected)
    {
        TerminalModes modes = ModesAfter("\x1B[80h");
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal(expected, mapper.MapKey(vk, KeyModifiers.None, modes));
        // Section 9.2 gives one code for Unshift and Shift.
        Assert.Equal(expected, mapper.MapKey(vk, KeyModifiers.Shift, modes));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(97)]
    [InlineData(98)]
    [InlineData(99)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(102)]
    [InlineData(103)]
    [InlineData(104)]
    [InlineData(105)]
    [InlineData(109)]
    [InlineData(110)]
    public void InStateBFunctionModeCtrlWithThePadKeySendsNothing(int vk)
    {
        TerminalModes modes = ModesAfter("\x1B[80h");
        var mapper = new TDV2200KeyboardMapper();
        Assert.Null(mapper.MapKey(vk, KeyModifiers.Ctrl, modes));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(97)]
    [InlineData(98)]
    [InlineData(99)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(102)]
    [InlineData(103)]
    [InlineData(104)]
    [InlineData(105)]
    [InlineData(109)]
    [InlineData(110)]
    public void InStateBNumericModeThePadKeyTypesItsCharacter(int vk)
    {
        // CSI 80 h then CSI 80 l: back to Numeric, so the digit goes the typed-text path.
        TerminalModes modes = ModesAfter("\x1B[80h\x1B[80l");
        var mapper = new TDV2200KeyboardMapper();
        Assert.Null(mapper.MapKey(vk, KeyModifiers.None, modes));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(97)]
    [InlineData(98)]
    [InlineData(99)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(102)]
    [InlineData(103)]
    [InlineData(104)]
    [InlineData(105)]
    [InlineData(109)]
    [InlineData(110)]
    public void InStateAFunctionModeThePadKeyStillTypesItsCharacter(int vk)
    {
        // State A is Extended Control Mode off, the TDV 2115 mode (CSI 66 l). Section 9.2: the pad
        // acts as function keys only with Extended Control Mode on.
        TerminalModes modes = ModesAfter("\x1B[66l\x1B[80h");
        Assert.True(modes.HasFlag(TerminalModes.TDV2115Mode));
        var mapper = new TDV2200KeyboardMapper();
        Assert.Null(mapper.MapKey(vk, KeyModifiers.None, modes));
    }

    [Fact]
    public void FunctionModeIsReportedToTheKeyPathOnlyWhileItIsSet()
    {
        Assert.False(ModesAfter("").HasFlag(TerminalModes.TdvNumericPadFunction));
        Assert.True(ModesAfter("\x1B[80h").HasFlag(TerminalModes.TdvNumericPadFunction));
        Assert.False(ModesAfter("\x1B[80h\x1B[80l").HasFlag(TerminalModes.TdvNumericPadFunction));
    }
}
