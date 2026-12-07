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
using Xunit;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// Every key case of the shared TDV 2200 spec against <see cref="Tdv4580Keyboard"/>.
/// </summary>
/// <remarks>
/// keys.json holds 123 key positions of the 4580 keyboard, each pressed in set-up states A and B
/// with six modifier states, measured on the real firmware: 1476 cases. Each is its own test case,
/// named position, state and modifiers, and checks two things: the code the keyboard sends (read
/// from the keyboard ROM) and the bytes the terminal sends the host. There is no skip list.
/// </remarks>
public class Tdv2200SpecKeyTests
{
    private static readonly object s_lock = new();
    private static Dictionary<string, SpecKeyCase>? s_cases;

    /// <summary>
    /// Every case id, for the theory.
    /// </summary>
    public static TheoryData<string> KeyCaseIds()
    {
        var data = new TheoryData<string>();
        var cases = Load();
        var ids = new List<string>(cases.Keys);
        ids.Sort(StringComparer.Ordinal);
        for (int i = 0; i < ids.Count; i++)
        {
            data.Add(ids[i]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(KeyCaseIds))]
    public void Key(string id)
    {
        SpecKeyCase c = Load()[id];

        int code = Tdv4580Keyboard.KeyboardCode(c.Position, c.Modifiers);
        Assert.Equal(c.KeyboardCode, code);

        byte[] sent = Tdv4580Keyboard.Press(c.Position, c.Modifiers, c.State == "B");
        Assert.Equal(Hex(c.HostBytes), Hex(sent));
    }

    [Fact]
    public void ThereAre1476KeyCases()
    {
        Assert.Equal(1476, Load().Count);
    }

    private static string Hex(byte[] bytes)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < bytes.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }

            sb.Append(bytes[i].ToString("X2"));
        }

        return sb.ToString();
    }

    private static Tdv4580Modifiers ModifiersOf(string name)
    {
        switch (name)
        {
            case "plain": return Tdv4580Modifiers.Plain;
            case "shift": return Tdv4580Modifiers.Shift;
            case "ctrl": return Tdv4580Modifiers.Ctrl;
            case "ctrl+shift": return Tdv4580Modifiers.CtrlShift;
            case "lock": return Tdv4580Modifiers.Lock;
            case "caps": return Tdv4580Modifiers.Caps;
            default: throw new InvalidDataException("keys.json has an unknown modifier state: " + name);
        }
    }

    private static int CodeOf(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return -1;
        }

        byte[] bytes = Tdv2200Spec.ParseBytes(text);
        int v = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            v = (v << 8) | bytes[i];
        }

        return v;
    }

    private static Dictionary<string, SpecKeyCase> Load()
    {
        lock (s_lock)
        {
            if (s_cases != null)
            {
                return s_cases;
            }

            string path = Path.Combine(AppContext.BaseDirectory, "TDV", "Spec", "keys.json");
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
            JsonElement keys = doc.RootElement.GetProperty("keys");
            var cases = new Dictionary<string, SpecKeyCase>(StringComparer.Ordinal);
            for (int k = 0; k < keys.GetArrayLength(); k++)
            {
                JsonElement key = keys[k];
                string position = key.GetProperty("position").GetString()!;
                JsonElement list = key.GetProperty("cases");
                for (int i = 0; i < list.GetArrayLength(); i++)
                {
                    JsonElement c = list[i];
                    string state = c.GetProperty("state").GetString()!;
                    string modifiers = c.GetProperty("modifiers").GetString()!;
                    JsonElement host = c.GetProperty("hostBytes");
                    byte[] hostBytes = host.ValueKind == JsonValueKind.Null
                        ? Array.Empty<byte>()
                        : Tdv2200Spec.ParseBytes(host.GetString()!);
                    string id = position + "-" + state + "-" + modifiers;
                    cases.Add(id, new SpecKeyCase(position, state, ModifiersOf(modifiers),
                        CodeOf(c.GetProperty("keyboardBytes").GetString()!), hostBytes));
                }
            }

            s_cases = cases;
            return cases;
        }
    }

    private sealed record SpecKeyCase(string Position, string State, Tdv4580Modifiers Modifiers, int KeyboardCode, byte[] HostBytes);
}
