//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// Every PC key of the shared spec's key map (pc-keymap.json), pressed through RetroTerm's real PC
/// keyboard path, sends the bytes keys.json measured on the real firmware for the 4580 key it maps to.
/// </summary>
/// <remarks>
/// The other key-map tests compare the mapper with TDV2200KeyRegistry, which reads the same tables,
/// so a wrong table passes both sides. This one compares with the measured hostBytes instead.
/// Each map entry is pressed plain, with Shift and with Ctrl (the map's modifier rule: PC Shift and
/// Ctrl are the 4580's Shift and Ctrl on every mapped key), in set-up state B, the default
/// (Ronny, 7 December 2026). Keys that type a character (letters, digits, punctuation, space) are
/// not here: they reach the host as the PC's typed text, checked against the 4580 by
/// NorwegianCharacterKeysMatchThe4580Tests. There is no skip list; a red case goes into BUGS.md.
/// </remarks>
[Collection("TDVKeyBinding")]
public class Tdv2200PcKeyMapBytesTests
{
    private const int LeftWindowsKey = 91;

    private static readonly object s_lock = new();
    private static Dictionary<string, byte[]?>? s_measured;

    public Tdv2200PcKeyMapBytesTests()
    {
        TDVKeyBindingConfiguration.ResetForTesting();
        TDVPushKeyConfiguration.ResetForTesting();
    }

    /// <summary>
    /// One case per map entry and PC modifier: the entry's index, and none, shift or ctrl.
    /// </summary>
    public static TheoryData<int, string> Cases()
    {
        var data = new TheoryData<int, string>();
        Tdv2200PcKey[] map = Tdv2200PcKeyMap.Keys;
        for (int i = 0; i < map.Length; i++)
        {
            if (TDV2200KeyRegistry.IsCharacterKey(map[i].Position))
                continue;

            // The left Windows key (LWin to FUNK in the map) is left to Windows by Ronny's decision
            // of 8 December 2026: TheWindowsKeyIsLeftToWindows below.
            if (map[i].VirtualKeyCode == LeftWindowsKey)
                continue;

            data.Add(i, "none");
            data.Add(i, "shift");
            data.Add(i, "ctrl");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ThePcKeySendsWhatTheFirmwareSent(int index, string pcModifier)
    {
        Tdv2200PcKey entry = Tdv2200PcKeyMap.Keys[index];
        KeyModifiers modifiers = entry.Modifiers;
        bool shift = false;
        bool ctrl = entry.WithCtrl;
        if (pcModifier == "shift")
        {
            modifiers |= KeyModifiers.Shift;
            shift = true;
        }
        else if (pcModifier == "ctrl")
        {
            modifiers |= KeyModifiers.Ctrl;
            ctrl = true;
        }

        string name = ctrl ? (shift ? "ctrl+shift" : "ctrl") : (shift ? "shift" : "plain");
        Assert.True(Measured().TryGetValue(entry.Position + "-B-" + name, out byte[]? expected),
            "keys.json has no state B " + name + " case for " + entry.Position);

        string? sent = new TDV2200KeyboardMapper().MapKey(entry.VirtualKeyCode, modifiers, TerminalModes.None);

        // hostBytes null: the keyboard sends nothing; "": the terminal sends nothing. Both mean no bytes.
        Assert.Equal(Hex(expected ?? Array.Empty<byte>()), Hex(sent));
    }

    [Fact]
    public void TheWindowsKeyIsLeftToWindows()
    {
        // pc-keymap.json maps the left Windows key to FUNK (G51), from the nd-120 terminal's map.
        // Ronny decided on 8 December 2026, asked twice: the key keeps opening the Start menu, and
        // RetroTerm sends nothing for it. FUNK is reached with Alt+U, which the same map gives it.
        Assert.Null(new TDV2200KeyboardMapper().MapKey(LeftWindowsKey, KeyModifiers.None, TerminalModes.None));
        Assert.Equal(TDV2200KeyRegistry.GetSequence("G51", true, false),
            new TDV2200KeyboardMapper().MapKey(85, KeyModifiers.Alt, TerminalModes.None));
    }

    [Fact]
    public void AltGrStaysATypingKey()
    {
        // Windows reports AltGr as Ctrl+Alt. Alt+E is the map's NewParagraph, but AltGr+E types the
        // euro sign on a Nordic layout, so Ctrl is not passed on through an Alt binding.
        Assert.Null(new TDV2200KeyboardMapper().MapKey(69, KeyModifiers.Ctrl | KeyModifiers.Alt, TerminalModes.None));
    }

    private static string Hex(byte[] bytes)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < bytes.Length; i++)
        {
            if (i > 0)
                sb.Append(' ');
            sb.Append(bytes[i].ToString("X2"));
        }

        return sb.ToString();
    }

    private static string Hex(string? text)
    {
        if (text == null)
            return string.Empty;

        // Not hex when the mapper hands back a token rather than wire bytes (a push key's "p1").
        var bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] > 0xFF)
                return "not bytes: " + text;
            bytes[i] = (byte)text[i];
        }

        return Hex(bytes);
    }

    private static Dictionary<string, byte[]?> Measured()
    {
        lock (s_lock)
        {
            if (s_measured != null)
                return s_measured;

            string path = Path.Combine(AppContext.BaseDirectory, "TDV", "Spec", "keys.json");
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
            JsonElement keys = doc.RootElement.GetProperty("keys");
            var measured = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
            for (int k = 0; k < keys.GetArrayLength(); k++)
            {
                JsonElement key = keys[k];
                string position = key.GetProperty("position").GetString()!;
                JsonElement list = key.GetProperty("cases");
                for (int i = 0; i < list.GetArrayLength(); i++)
                {
                    JsonElement c = list[i];
                    JsonElement host = c.GetProperty("hostBytes");
                    byte[]? bytes = host.ValueKind == JsonValueKind.Null ? null : Tdv2200Spec.ParseBytes(host.GetString()!);
                    measured[position + "-" + c.GetProperty("state").GetString() + "-" + c.GetProperty("modifiers").GetString()] = bytes;
                }
            }

            s_measured = measured;
            return measured;
        }
    }
}
