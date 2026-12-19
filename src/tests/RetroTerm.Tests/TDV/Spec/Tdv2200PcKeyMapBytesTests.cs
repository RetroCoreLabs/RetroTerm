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

            // Ctrl held on a key whose Ctrl combination has an entry of its own is that entry, not
            // this key with the 4580's Ctrl: Tab + Ctrl is F47 (pc-keymap.json 1.1.0 tabRule), and
            // an entry that already holds Ctrl gets no second Ctrl. Those presses are checked by
            // the Ctrl entry's own cases.
            if ((map[i].Modifiers & KeyModifiers.Ctrl) == 0 && !HasOwnCtrlEntry(map, map[i].VirtualKeyCode))
                data.Add(i, "ctrl");
        }

        return data;
    }

    // True when the map has an entry for this PC key with Ctrl and no other modifier.
    private static bool HasOwnCtrlEntry(Tdv2200PcKey[] map, int virtualKeyCode)
    {
        for (int i = 0; i < map.Length; i++)
        {
            if (map[i].VirtualKeyCode == virtualKeyCode && map[i].Modifiers == KeyModifiers.Ctrl)
                return true;
        }

        return false;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ThePcKeySendsWhatTheFirmwareSent(int index, string pcModifier)
    {
        PressAndCompare(index, pcModifier, "B", TerminalModes.None);
    }

    /// <summary>
    /// The same keys in set-up state A, the 2115-compatible set-up (Extended Control Off, Graphic
    /// Rendition Attr.), which RetroTerm runs as TDV 2115 mode: keys.json measured both states.
    /// </summary>
    /// <param name="index">
    /// The map entry.
    /// </param>
    /// <param name="pcModifier">
    /// none, shift or ctrl.
    /// </param>
    [Theory]
    [MemberData(nameof(Cases))]
    public void InStateAThePcKeySendsWhatTheFirmwareSent(int index, string pcModifier)
    {
        PressAndCompare(index, pcModifier, "A", TerminalModes.TDV2115Mode);
    }

    private static void PressAndCompare(int index, string pcModifier, string state, TerminalModes terminalModes)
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
        Assert.True(Measured().TryGetValue(entry.Position + "-" + state + "-" + name, out byte[]? expected),
            "keys.json has no state " + state + " " + name + " case for " + entry.Position);

        string? sent = new TDV2200KeyboardMapper().MapKey(entry.VirtualKeyCode, modifiers, terminalModes);

        // hostBytes null: the keyboard sends nothing; "": the terminal sends nothing. Both mean no bytes.
        Assert.Equal(Hex(expected ?? Array.Empty<byte>()), Hex(sent));
    }

    [Fact]
    public void TabIsTabRightAndCtrlTabIsTheTabKeyLeftOfQ()
    {
        // pc-keymap.json 1.1.0 tabRule, owner's decision 11 December 2026: PC Tab presses A49 (tab
        // right, as Alt+T), Ctrl+Tab presses F47 (TAB+ TAB-) without the 4580's Ctrl, and
        // Ctrl+Shift+Tab presses F47 shifted (TAB-).
        var mapper = new TDV2200KeyboardMapper();
        Assert.Equal(TDV2200KeyRegistry.GetSequence("A49", true, false),
            mapper.MapKey(9, KeyModifiers.None, TerminalModes.None));
        Assert.Equal(mapper.MapKey(84, KeyModifiers.Alt, TerminalModes.None),
            mapper.MapKey(9, KeyModifiers.None, TerminalModes.None));
        Assert.Equal(TDV2200KeyRegistry.GetSequence("F47", true, false),
            mapper.MapKey(9, KeyModifiers.Ctrl, TerminalModes.None));
        Assert.Equal(TDV2200KeyRegistry.GetSequence("F47", true, false, true, false),
            mapper.MapKey(9, KeyModifiers.Ctrl | KeyModifiers.Shift, TerminalModes.None));
    }

    [Fact]
    public void TheKeyReferenceListsEveryKeyOfTheMapOnTheKeyItPresses()
    {
        // Keyboard > Key Reference is made from the bindings, not written by hand, so it can only
        // say what a key press really does: every entry of the shared PC key map must be a row with
        // that PC key and that TDV key (Ronny, 17 December 2026: "help text for keys auto
        // generated"). Backspace on E14 (DEL) is the row that was asked about.
        var rows = RetroTerm.Desktop.Views.KeyboardReferenceWindow.TdvBindingRows();
        var missing = new List<string>();
        var map = Tdv2200PcKeyMap.Keys;
        for (int k = 0; k < map.Length; k++)
        {
            string label = TDVKeyBindingConfiguration.GetBindingLabel(map[k].VirtualKeyCode, map[k].Modifiers);
            string grid = "(" + map[k].Position + ")";
            bool found = false;
            for (int i = 0; i < rows.Count && !found; i++)
            {
                found = rows[i].key == label && rows[i].desc.Contains(grid);
            }

            if (!found) missing.Add(label + " -> " + map[k].Position);
        }

        Assert.True(missing.Count == 0, "not in Key Reference: " + string.Join(", ", missing));
        bool backspace = false;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].key == "Backspace" && rows[i].desc.Contains("(E14)")) backspace = true;
        }

        Assert.True(backspace, "no row Backspace -> E14 (DEL)");
    }

    [Fact]
    public void TheVirtualKeyboardAndTheKeyReferenceShowTheTabKeys()
    {
        // The virtual keyboard writes GetBindingLabelForGrid on each key, and Keyboard > Key
        // Reference lists TdvBindingRows: both must show the map's Tab and Ctrl+Tab, not the old
        // registry keys (Ronny, 11 December 2026).
        var config = TDVKeyBindingConfiguration.Instance;
        Assert.Contains("Tab", config.GetBindingLabelForGrid("A49") ?? string.Empty);
        Assert.Contains("Ctrl+Tab", config.GetBindingLabelForGrid("F47") ?? string.Empty);

        var rows = RetroTerm.Desktop.Views.KeyboardReferenceWindow.TdvBindingRows();
        bool tab = false, ctrlTab = false, f1 = false;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].key == "Tab" && rows[i].desc.Contains("(A49)")) tab = true;
            if (rows[i].key == "Ctrl+Tab" && rows[i].desc.Contains("(F47)")) ctrlTab = true;
            if (rows[i].key == "F11" && rows[i].desc.Contains("(G53)")) f1 = true;
        }

        Assert.True(tab, "no row Tab -> A49");
        Assert.True(ctrlTab, "no row Ctrl+Tab -> F47");
        Assert.True(f1, "no row F11 -> G53 (HJELP)");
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
