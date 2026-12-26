//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// KEYMAP: what the 3270 key map editor does, from a script or MCP (PLAN.md Q5c, 26 December 2026).
/// On a store in a folder of the test's own, never the user's key maps.
/// </summary>
public sealed class KeyMapCommandTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTermKeyMaps-" + Guid.NewGuid().ToString("N"));
    private readonly Ibm3270KeyMapStore _store;
    private readonly KeyMapCommand _command;

    public KeyMapCommandTests()
    {
        Directory.CreateDirectory(_folder);
        _store = new Ibm3270KeyMapStore(_folder);
        _command = new KeyMapCommand(_store);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private Task<CommandResult> Run(params string[] pairs)
    {
        var args = new CommandArgs();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            args.Set(pairs[i], pairs[i + 1]);
        }

        return _command.ExecuteAsync(null!, args, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ACopyCanBeBoundRenamedAndDeletedAndTheBuiltInMapsCannotBeChanged()
    {
        CommandResult list = await Run("action", "list");
        Assert.True(list.Success, list.Error);
        Assert.StartsWith(Ibm3270KeyMaps.RetroTermDefaultName + " (built in), ", list.Output);
        Assert.Contains(Ibm3270KeyMaps.Wc3270StyleName + " (built in), ", list.Output);

        // A built-in map is refused with the store's own words.
        CommandResult builtIn = await Run("action", "bind", "map", Ibm3270KeyMaps.RetroTermDefaultName, "key", "PF13", "pc", "Ctrl+F1");
        Assert.False(builtIn.Success);
        Assert.StartsWith("KEYMAP bind: ", builtIn.Error);

        CommandResult copy = await Run("action", "copy", "map", Ibm3270KeyMaps.RetroTermDefaultName, "name", "Mine");
        Assert.True(copy.Success, copy.Error);
        Assert.True(File.Exists(_store.PathFor("Mine")), "a copy is saved at once, as in the editor");

        CommandResult bind = await Run("action", "bind", "map", "Mine", "key", "PF13", "pc", "Ctrl+F1");
        Assert.True(bind.Success, bind.Error);
        Assert.Equal("bound Ctrl+F1 to PF13 in Mine", bind.Output);
        Assert.Contains("\nCtrl+F1 -> PF13", (await Run("action", "show", "map", "Mine")).Output);

        CommandResult unbind = await Run("action", "unbind", "map", "Mine", "pc", "ctrl+f1");
        Assert.True(unbind.Success, unbind.Error);
        Assert.DoesNotContain("Ctrl+F1 -> ", (await Run("action", "show", "map", "Mine")).Output);

        CommandResult rename = await Run("action", "rename", "map", "Mine", "name", "Ours");
        Assert.True(rename.Success, rename.Error);
        Assert.Contains("Ours (your own)", (await Run("action", "list")).Output);

        CommandResult delete = await Run("action", "delete", "map", "Ours");
        Assert.True(delete.Success, delete.Error);
        Assert.False(File.Exists(_store.PathFor("Ours")));
        Assert.DoesNotContain("Ours", (await Run("action", "list")).Output);
    }

    [Fact]
    public async Task AMapThatIsNotThereIsRefusedNamingTheOnesThatAre()
    {
        CommandResult result = await Run("action", "show", "map", "Nothing");
        Assert.False(result.Success);
        Assert.Equal("KEYMAP show: there is no key map Nothing; there are " + string.Join(", ", Ibm3270KeyMaps.Names(_store)),
            result.Error);
    }
}
