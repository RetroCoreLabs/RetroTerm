//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The real on-screen TDV 2200 keyboard sends the 4580 keyboard's measured codes for character keys
/// in the Norwegian layout (TDV2200KeyRegistry.CharacterKeyText).
/// </summary>
[Collection("Avalonia")]
public class NorwegianOnScreenCharacterKeyTests
{
    private static List<string> Press(string grid, bool shift)
    {
        var panel = new VirtualKeyboardPanel();
        var sent = new List<string>();
        panel.InputReceived += (_, text) => sent.Add(text);
        var vm = panel.ViewModelForTesting!;
        vm.SelectedLayout = NationalKeyboardLayout.Norwegian;
        Assert.True(TDV2200KeyVisualRegistry.TryGetKey(grid, out var meta));
        if (shift)
        {
            Assert.True(TDV2200KeyVisualRegistry.TryGetKey("B99", out var shiftKey));
            vm.HandleKeyDown(shiftKey);
        }

        vm.HandleKeyDown(meta);
        return sent;
    }

    [AvaloniaFact]
    public void TheLessThanKeySendsLessThanPlainAndGreaterThanShifted()
    {
        // Layout 531300, key B0: keyboard code 5C plain and 7C with Shift, which the main board
        // turns into < and > (shared TDV 2200 spec). Until 8 December 2026 the on-screen key sent
        // them the other way round, from its legend.
        Assert.Equal(new[] { "<" }, Press("B0", false).ToArray());
        Assert.Equal(new[] { ">" }, Press("B0", true).ToArray());
    }

    [AvaloniaFact]
    public void TheLessThanKeysCapShowsLessThanPlainAndGreaterThanShifted()
    {
        // The real 4580 cap (photo https://i.imgur.com/QcDRz58.jpg, checked 9 December 2026): > in
        // the upper, shifted place and < in the lower, plain place, as the 1 key has ! over 1. The
        // keyboard ROM's layout file names the key "< >". Until 9 December 2026 the Norwegian
        // legend had them the other way round.
        Assert.True(TDV2200KeyRegistry.TryGetLabel("B0", "no", out TDVKeyLabel label));
        Assert.Equal("<", label.Primary);
        Assert.Equal(">", label.Shifted);
    }

    [AvaloniaFact]
    public void ALetterKeySendsTheLowerCaseLetterPlain()
    {
        Assert.Equal(new[] { "a" }, Press("C1", false).ToArray());
    }
}
