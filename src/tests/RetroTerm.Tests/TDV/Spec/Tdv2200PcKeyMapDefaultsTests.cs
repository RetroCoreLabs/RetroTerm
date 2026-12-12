//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// RetroTerm's default PC keys for the TDV 2200 follow the shared spec's PC key map, pc-keymap.json
/// (Ronny, 7 December 2026, docs\PLAN.md T1c).
/// </summary>
[Collection("TDVKeyBinding")]
public class Tdv2200PcKeyMapDefaultsTests
{
    public Tdv2200PcKeyMapDefaultsTests()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
        TDVPushKeyConfiguration.ResetForTesting();
    }

    [Fact]
    public void EveryNonCharacterKeyOfTheMapIsADefaultBinding()
    {
        // Every entry except the ones SetDefaults names as left out (character keys, the Windows key,
        // the Ctrl entry the modifier rule covers) must be bound to the map's 4580 key.
        int checkedKeys = 0;
        Tdv2200PcKey[] map = Tdv2200PcKeyMap.Keys;
        for (int i = 0; i < map.Length; i++)
        {
            Tdv2200PcKey entry = map[i];
            var source = new KeyBindingSource(entry.VirtualKeyCode, entry.Modifiers);
            if (entry.WithCtrl || TDV2200KeyRegistry.IsCharacterKey(entry.Position) || !source.IsValid())
                continue;

            Assert.True(TDVKeyBindingConfiguration.Instance.TryGetTarget(source, out KeyBindingTarget target),
                "PC key " + entry.VirtualKeyCode + " " + entry.Modifiers + " is not bound");
            Assert.Equal(entry.Position, target.GridPosition);
            Assert.False(target.Shifted);
            checkedKeys++;
        }

        // 116 entries: the letters, digits, punctuation, space, pad digits and lock keys are left out.
        Assert.True(checkedKeys >= 40, "only " + checkedKeys + " keys checked");
    }

    [Theory]
    [InlineData(112, KeyModifiers.None, "G1")]   // PC F1 presses P1, no longer the TDV's F1
    [InlineData(119, KeyModifiers.None, "G8")]   // PC F8 presses P8
    [InlineData(8, KeyModifiers.None, "E14")]    // Backspace presses DEL (owner, 11 December 2026; B47 is the left arrow)
    [InlineData(122, KeyModifiers.None, "G53")]  // F11 presses HJELP
    [InlineData(123, KeyModifiers.None, "G54")]  // F12 presses SLUTT
    [InlineData(35, KeyModifiers.None, "G54")]   // End presses SLUTT
    [InlineData(83, KeyModifiers.Alt, "G47")]    // Alt+S presses STRYK (was SLUTT)
    [InlineData(68, KeyModifiers.Alt, "C47")]    // Alt+D presses FieldLeft (was REPLACE)
    [InlineData(76, KeyModifiers.Alt, "G10")]    // Alt+L is not in the map: RetroTerm's own FELT stays
    [InlineData(49, KeyModifiers.Alt, "G1")]     // Alt+1 is not in the map: RetroTerm's own PUSH 1 stays
    public void TheMapDecidesTheDefaultBinding(int vk, KeyModifiers modifiers, string position)
    {
        Assert.True(TDVKeyBindingConfiguration.Instance.TryGetTarget(vk, modifiers, out KeyBindingTarget target));
        Assert.Equal(position, target.GridPosition);
    }

    [Fact]
    public void BackspaceSendsWhatDelSends()
    {
        // PC Backspace presses DEL (E14) since 11 December 2026; until then it pressed Left (B47).
        var mapper = new TDV2200KeyboardMapper();
        string? expected = TDV2200KeyRegistry.GetSequence("E14", true, false);
        Assert.NotNull(expected);
        Assert.Equal(expected, mapper.MapKey(8, KeyModifiers.None, TerminalModes.None));
    }

    [Fact]
    public void ShiftHeldWithABoundKeyIsTheTdvKeysShift()
    {
        // The map's modifier rule: PC Shift and Ctrl are the 4580's Shift and Ctrl on every mapped key.
        var mapper = new TDV2200KeyboardMapper();
        string? expected = TDV2200KeyRegistry.GetSequence("G54", true, false, shift: true);
        Assert.NotNull(expected);
        Assert.NotEqual(TDV2200KeyRegistry.GetSequence("G54", true, false), expected);
        Assert.Equal(expected, mapper.MapKey(123, KeyModifiers.Shift, TerminalModes.None));
    }

    [Fact]
    public void CtrlF11IsCtrlHjelpAsTheMapSays()
    {
        // pc-keymap.json lists Ctrl+F11 as G53 with Ctrl; the modifier rule gives it from the F11 binding.
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal(TDV2200KeyRegistry.GetSequence("G53", true, false, ctrl: true),
            mapper.MapKey(122, KeyModifiers.Ctrl, TerminalModes.None));
    }

    [Fact]
    public void CtrlBackspaceIsCtrlDel()
    {
        // Backspace presses DEL (E14) since 11 December 2026, and Ctrl passes on: DEL sends 7F with
        // Ctrl too (TDV2200KeyRegistry E14). From 7 December it was Ctrl+Left (08); before that NUL.
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal("\x7F", mapper.MapKey(8, KeyModifiers.Ctrl, TerminalModes.None));
    }

    [Fact]
    public void CtrlOnAPushKeySendsNothing()
    {
        // P1's flag byte is 05, no bit 3: the keyboard ignores it with Ctrl held (965313
        // ProcessKeyWithCTRL), even when the key is programmed.
        TDVPushKeyConfiguration.Instance.ProgramKey(1, "p1");
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal("p1", mapper.MapKey(112, KeyModifiers.None, TerminalModes.None));
        Assert.Null(mapper.MapKey(112, KeyModifiers.Ctrl, TerminalModes.None));
    }

    [Fact]
    public void ShiftOnAPushKeySendsTheShiftedPushKey()
    {
        // Shift+P1 is P9 on the terminal (TDVPushKeyConfiguration.GridToKeyNumber).
        TDVPushKeyConfiguration.Instance.ProgramKey(9, "p9");
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal("p9", mapper.MapKey(112, KeyModifiers.Shift, TerminalModes.None));
    }
}
