//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// The TDV 2200's character keys with the Norwegian layout send what the real 4580 keyboard and
/// main board send (Tdv4580Keyboard.Press, keyboard ROM 965313 layout 531300).
/// </summary>
/// <remarks>
/// The 4580 keyboard ROM holds one layout, 531300 (the only layout id in it, at 680h; read
/// 8 December 2026), so Norwegian is the only layout with measured character codes. Ronny decided on
/// 7 December 2026 that character keys follow the measured codes wherever the ROM has them
/// (docs\PLAN.md T1).
/// </remarks>
public class NorwegianCharacterKeysMatchThe4580Tests
{
    [Fact]
    public void EveryNorwegianCharacterKeySendsTheKeyboardsCode()
    {
        var wrong = new List<string>();
        foreach (KeyValuePair<string, TDVKeyDefinition> entry in TDV2200KeyRegistry.AllKeys)
        {
            string grid = entry.Key;
            if (!TDV2200KeyRegistry.IsCharacterKey(grid) || !Tdv4580Keyboard.HasKey(grid)) continue;
            if (!TDV2200KeyRegistry.TryGetLabel(grid, "no", out TDVKeyLabel label)) continue;

            Check(grid, label, false, wrong);
            Check(grid, label, true, wrong);
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    private static void Check(string grid, TDVKeyLabel label, bool shift, List<string> wrong)
    {
        string sent = TDV2200KeyRegistry.CharacterKeyText(grid, "no", shift, capsLock: false) ?? string.Empty;
        byte[] rom = Tdv4580Keyboard.Press(grid, shift ? Tdv4580Modifiers.Shift : Tdv4580Modifiers.Plain, true);
        string expected = Encoding.Latin1.GetString(rom);
        if (sent != expected)
        {
            wrong.Add(grid + (shift ? " shift" : " plain") + " label " + label.Primary + "/" + label.Shifted
                + ": RetroTerm " + Hex(sent) + ", keyboard " + Hex(expected));
        }
    }

    private static string Hex(string s)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++) sb.Append(((int)s[i]).ToString("X2")).Append(' ');
        return sb.ToString().TrimEnd();
    }
}
