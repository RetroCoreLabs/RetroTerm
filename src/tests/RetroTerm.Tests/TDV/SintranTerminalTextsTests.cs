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
using RetroTerm.TestServer.App;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The SINTRAN VTM start and end texts (RetroTerm.TestServer, SintranTerminalTexts) replayed on
/// the matching TDV emulator: nothing may be left unhandled except the sequences BUGS.md names.
/// </summary>
/// <remarks>
/// <para><b>The allowed unknowns, and where each is written down</b></para>
/// Mode 30 and mode 78: BUGS.md B44 (no manual held here describes them). CSI &gt; BS h in type 100's
/// start text: BUGS.md B45 (a control character inside a control sequence). CSI &gt; 8;9 l in the
/// TDV 1200 types' start text: ND-12054-1 5.64 defines only '&gt;' modes 1 to 7 and says undefined
/// ones are ignored with a parameter error, so they are counted (docs/TDV-EMULATION-CHANGES.md
/// entry 1). Everything else in these texts must be handled.
/// </remarks>
public class SintranTerminalTextsTests
{
    private static readonly Dictionary<int, string[]> AllowedUnknowns = new()
    {
        [53] = ["mode 30 reset"],
        [80] = ["mode 30 reset"],
        [83] = ["mode 30 reset"],
        [90] = ["mode 30 reset"],
        [93] = ["mode 30 reset"],
        [100] = ["mode 30 reset", "CSI > mode (none) set"],
        [103] = ["mode 30 reset", "mode 78 reset"],
        [110] = ["CSI > mode 8 reset", "CSI > mode 9 reset"],
        [113] = ["CSI > mode 8 reset", "CSI > mode 9 reset"],
    };

    private static TDVEmulatorBase Create(SintranTerminalTexts.Model model)
    {
        return model == SintranTerminalTexts.Model.Tdv1200
            ? new TDV1200Emulator(80, 25, 100)
            : new TDV2200Emulator(80, 25, 100);
    }

    [Fact]
    public void EveryTypeIsThere()
    {
        int[] wanted = [3, 53, 80, 83, 90, 93, 100, 103, 110, 113];
        Assert.Equal(wanted.Length, SintranTerminalTexts.Types.Length);
        for (int i = 0; i < wanted.Length; i++)
        {
            Assert.Equal(wanted[i], SintranTerminalTexts.Types[i].Type);
        }
    }

    [Fact]
    public void EveryTextMatchesTheDecodedTableFile()
    {
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot(), "docs", "spec", "SINTRAN-TERMINAL-TYPES", "terminal-types.json")));
        JsonElement c11 = default;
        JsonElement files = json.RootElement.GetProperty("files");
        for (int f = 0; f < files.GetArrayLength(); f++)
        {
            if (files[f].GetProperty("file_name").GetString() == "DDBTABLES-C11.VTM")
            {
                c11 = files[f];
            }
        }

        Assert.Equal(JsonValueKind.Object, c11.ValueKind);

        SintranTerminalTexts.Entry[] types = SintranTerminalTexts.Types;
        for (int i = 0; i < types.Length; i++)
        {
            JsonElement block = FindType(c11, types[i].Type).GetProperty("blocks")[0];
            JsonElement list = block.GetProperty("tail").GetProperty("items").GetProperty("list");
            Assert.Equal(types[i].JsonItems.Length, types[i].Texts.Length);
            for (int t = 0; t < types[i].Texts.Length; t++)
            {
                JsonElement item = list[types[i].JsonItems[t]];
                Assert.Equal(types[i].JsonItems[t], item.GetProperty("index").GetInt32());
                Assert.Equal(item.GetProperty("hex").GetString(), types[i].Texts[t]);
            }
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(53)]
    [InlineData(80)]
    [InlineData(83)]
    [InlineData(90)]
    [InlineData(93)]
    [InlineData(100)]
    [InlineData(103)]
    [InlineData(110)]
    [InlineData(113)]
    public void OnlyTheDocumentedUnknownsAreLeftUnhandled(int type)
    {
        SintranTerminalTexts.Entry entry = Find(type);
        TDVEmulatorBase emulator = Create(entry.Model);
        if (entry.Model == SintranTerminalTexts.Model.Tdv2115)
        {
            emulator.ProcessData(SintranTerminalTexts.Enter2115Mode);
        }

        for (int t = 0; t < entry.Texts.Length; t++)
        {
            emulator.ProcessData(SintranTerminalTexts.Bytes(entry.Texts[t]));
        }

        string[] allowed = AllowedUnknowns.TryGetValue(type, out string[]? a) ? a : [];
        var unexpected = new StringBuilder();
        var seen = new List<string>(emulator.UnrecognisedSequences.Keys);
        for (int k = 0; k < seen.Count; k++)
        {
            if (Array.IndexOf(allowed, seen[k]) < 0)
            {
                unexpected.Append('[').Append(seen[k]).Append("] ");
            }
        }

        Assert.True(unexpected.Length == 0, "type " + type + " left unhandled: " + unexpected);
    }

    private static SintranTerminalTexts.Entry Find(int type)
    {
        SintranTerminalTexts.Entry[] types = SintranTerminalTexts.Types;
        for (int i = 0; i < types.Length; i++)
        {
            if (types[i].Type == type)
            {
                return types[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(type));
    }

    private static JsonElement FindType(JsonElement file, int type)
    {
        JsonElement types = file.GetProperty("types");
        for (int i = 0; i < types.GetArrayLength(); i++)
        {
            if (types[i].GetProperty("type").GetInt32() == type)
            {
                return types[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(type));
    }

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "src", "RetroTerm.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return dir;
    }
}
