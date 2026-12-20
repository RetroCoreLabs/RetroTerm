//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The drawing of the TDV 2215's keyboard, the 4024 (Tdv4024KeyVisualLayout): every key of its layout
/// file and every special key, at the place the key grid drawing gives, with the file's legend; and
/// SENDKEY on a 2215 finding keys by the 4024's names (Ronny, 20 December 2026).
/// </summary>
[Collection("TDVKeyBinding")]
public class Tdv4024KeyVisualLayoutTests
{
    private static readonly string[] SpecialKeys = { "B99", "B11", "C0", "D0", "E0" };

    [Fact]
    public void EveryKeyOfTheLayoutFileAndEverySpecialKeyIsDrawnOnce()
    {
        TDVKeyVisualMetadata[] keys = Tdv4024KeyVisualLayout.GetAllKeys();
        var seen = new HashSet<string>();
        for (int i = 0; i < keys.Length; i++)
        {
            Assert.True(seen.Add(keys[i].GridPosition), keys[i].GridPosition + " is drawn twice");
            Assert.True(Tdv4024Keyboard.HasKey(keys[i].GridPosition) || Tdv4024Keyboard.IsSpecialKey(keys[i].GridPosition),
                keys[i].GridPosition + " is drawn but is not a 4024 key");
        }

        for (int i = 0; i < SpecialKeys.Length; i++)
        {
            Assert.Contains(SpecialKeys[i], seen);
        }

        // Every position with a row in the layout file (lines 35-157), G51 included since the ROM.
        string[] some = { "B0", "A5", "G13", "G51", "G52", "G53", "G54", "A50", "G50", "E14", "C99", "D99", "F53", "B54" };
        for (int i = 0; i < some.Length; i++)
        {
            Assert.Contains(some[i], seen);
        }

        // 123 rows in the file (lines 35-157), one position per row since the ROM settled G53, plus 5 special keys.
        Assert.Equal(128, keys.Length);
    }

    [Fact]
    public void KeysSitWhereTheGridDrawingPutsThemAndDoNotOverlap()
    {
        // G0 starts at column 2, G13 at 54, G54 at 95 (four columns a key, 16 units a column).
        Assert.Equal(2 * 16.0, Find("G0").X);
        Assert.Equal(54 * 16.0, Find("G13").X);
        Assert.Equal(95 * 16.0, Find("G54").X);
        Assert.Equal(0.0, Find("G13").Y);
        Assert.Equal(6 * 65.0, Find("A47").Y);

        TDVKeyVisualMetadata[] keys = Tdv4024KeyVisualLayout.GetAllKeys();
        for (int i = 0; i < keys.Length; i++)
        {
            Assert.True(keys[i].X + keys[i].Width <= 1590 && keys[i].Y + keys[i].Height <= 460,
                keys[i].GridPosition + " falls outside the 1590 x 460 keyboard canvas");
            for (int j = i + 1; j < keys.Length; j++)
            {
                bool apart = keys[i].X + keys[i].Width <= keys[j].X || keys[j].X + keys[j].Width <= keys[i].X
                    || keys[i].Y + keys[i].Height <= keys[j].Y || keys[j].Y + keys[j].Height <= keys[i].Y;
                Assert.True(apart, keys[i].GridPosition + " overlaps " + keys[j].GridPosition);
            }
        }
    }

    [Fact]
    public void TheCapsCarryTheLayoutFilesLegends()
    {
        Assert.Equal("CLEAR", Tdv4024KeyVisualLayout.CapLegend("G13"));
        Assert.Equal("MODE", Tdv4024KeyVisualLayout.CapLegend("G53"));
        Assert.Equal("PRINT", Tdv4024KeyVisualLayout.CapLegend("G52"));
        Assert.Equal("ESC", Tdv4024KeyVisualLayout.CapLegend("F53"));
        Assert.Equal("LOCK", Tdv4024KeyVisualLayout.CapLegend("C0"));
        Assert.Equal("SHIFT", Tdv4024KeyVisualLayout.CapLegend("B11"));
        Assert.Equal("7", Tdv4024KeyVisualLayout.CapLegend("D51"));   // "7 (np)" in the file
        Assert.Equal("---", Tdv4024KeyVisualLayout.CapLegend("G51"));
        Assert.True(Tdv4024KeyVisualLayout.IsLocalKey("G13"));
        Assert.True(Tdv4024KeyVisualLayout.IsLocalKey("G52"));
        Assert.False(Tdv4024KeyVisualLayout.IsLocalKey("C1"));
    }

    [Fact]
    public async Task SendKeyOnATdv2215FindsKeysByThe4024sNames()
    {
        var registry = new CommandRegistry();
        registry.Register(new SendKeyCommand());
        using var session = new TerminalSession(new TDV2215Emulator(80, 25, 100), "names");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // ESC is F53 on the 4024 (code DBh, which sends 1B alone, 23FE); on the 4580 the name
        // ESC is G0, which is DEL (7Fh) on the 4024.
        CommandResult esc = await registry.ExecuteAsync("SENDKEY", session, new CommandArgs().Set("key", "ESC"),
            TestContext.Current.CancellationToken);
        Assert.True(esc.Success, esc.Error);
        Assert.Equal("\u001b", connection.GetLastSentAsString());

        // HJELP is a 4580 key the 4024 does not have: refused, nothing sent.
        connection.ClearSentData();
        CommandResult hjelp = await registry.ExecuteAsync("SENDKEY", session, new CommandArgs().Set("key", "HJELP"),
            TestContext.Current.CancellationToken);
        Assert.False(hjelp.Success);
        Assert.Empty(connection.GetSentData());
    }

    private static TDVKeyVisualMetadata Find(string position)
    {
        TDVKeyVisualMetadata[] keys = Tdv4024KeyVisualLayout.GetAllKeys();
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i].GridPosition == position) return keys[i];
        }

        throw new Xunit.Sdk.XunitException(position + " is not drawn");
    }
}
