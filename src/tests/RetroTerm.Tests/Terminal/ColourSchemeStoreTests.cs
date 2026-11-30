//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using RetroTerm.Core.Configuration;

using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The user's own colour schemes as files (Ronny, 30 November 2026): one indented JSON file per
/// scheme in a folder, built-in schemes never written and never changed, hand-edited mistakes
/// reported by name, and the old terminal-colours.json presets moved in once. Every test uses a
/// folder of its own under %TEMP%, never the real %APPDATA%.
/// </summary>
public sealed class ColourSchemeStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "RetroTermSchemes-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private string Folder => Path.Combine(_dir, "colour-schemes");

    private string Legacy => Path.Combine(_dir, "terminal-colours.json");

    private ColourSchemeStore NewStore() => new(Folder, Legacy);

    [Fact]
    public void ASchemeFromScratchIsWhiteOnBlackAndIsWrittenAsReadableJson()
    {
        var store = NewStore();
        ColourScheme? scheme = store.TryCreate(ColourSchemeFamily.Ibm3270, "My 3270", out string? error);
        Assert.True(scheme != null, error);
        Assert.Equal("#000000", scheme!.Background);
        for (int i = 1; i < scheme.Values.Count; i++)
        {
            Assert.Equal("#FFFFFF", scheme.Values[i]);
        }

        string text = File.ReadAllText(Path.Combine(Folder, "My 3270.json"));
        Assert.Contains("\"name\": \"My 3270\"", text, StringComparison.Ordinal);
        Assert.Contains("\"family\": \"3270\"", text, StringComparison.Ordinal);
        Assert.Contains("\"protected-intensified\": \"#FFFFFF\"", text, StringComparison.Ordinal);
        Assert.Contains("\n", text, StringComparison.Ordinal);   // indented, one value per line
    }

    [Fact]
    public void ACopyEditAndRenameComeBackFromAnotherStoreOnTheSameFolder()
    {
        var store = NewStore();
        ColourScheme copy = store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Text, "Amber")!, "Warm", out _)!;
        Assert.Equal("#FFBF00", copy.Foreground);
        int red = ColourScheme.SlotIndex(ColourSchemeFamily.Text, "red");
        ColourScheme edited = store.TrySetSlot(copy, red, "#aa0000", out _)!;
        ColourScheme renamed = store.TryRename(edited, "Warmer", out _)!;

        var again = NewStore();
        Assert.Null(again.Find("Warm"));
        ColourScheme read = again.Find("warmer")!;
        Assert.Equal(ColourSchemeFamily.Text, read.Family);
        Assert.Equal("#AA0000", read.Value("red"));
        Assert.Equal("#FFBF00", read.Foreground);
        Assert.False(File.Exists(Path.Combine(Folder, "Warm.json")));
        Assert.Empty(again.Problems);
        Assert.Equal(renamed.Name, read.Name);
    }

    [Fact]
    public void BuiltInSchemesCanNeverBeChangedRenamedOrDeleted()
    {
        var store = NewStore();
        IReadOnlyList<ColourScheme> builtIn = ColourSchemeCatalogue.BuiltIn(ColourSchemeFamily.Ibm3270);
        for (int i = 0; i < builtIn.Count; i++)
        {
            Assert.Null(store.TrySetSlot(builtIn[i], 0, "#123456", out string? setError));
            Assert.Contains("built-in - copy it to change it", setError, StringComparison.Ordinal);
            Assert.Null(store.TryRename(builtIn[i], "Other", out string? renameError));
            Assert.Contains("built-in", renameError, StringComparison.Ordinal);
            Assert.False(store.TryDelete(builtIn[i], out string? deleteError));
            Assert.Contains("built-in", deleteError, StringComparison.Ordinal);
        }

        Assert.Null(store.TrySetSlot(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Text, "White")!, 1, "#123456", out _));

        // And a built-in name cannot be taken by a user scheme of the same family.
        Assert.Null(store.TryCreate(ColourSchemeFamily.Ibm3270, "reverse", out string? nameError));
        Assert.Contains("built-in", nameError, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Folder) && Directory.GetFiles(Folder).Length > 0);
        Assert.Equal("#FFFFFF", Ibm3270ColourSchemes.Reverse.Background);
    }

    [Fact]
    public void AHandEditedFileWithABadValueAndAMissingSlotIsReportedAndFallsBack()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "hand.json"),
            "{ \"name\": \"Hand\", \"family\": \"3270\", \"colours\": { \"Background\": \"#102030\", \"blue\": \"not a colour\" } }");
        File.WriteAllText(Path.Combine(Folder, "broken.json"), "{ this is not json");
        File.WriteAllText(Path.Combine(Folder, "nofamily.json"), "{ \"name\": \"X\", \"family\": \"vt\" }");

        var store = NewStore();
        ColourScheme hand = store.Find("Hand")!;
        Assert.Equal("#102030", hand.Background);                               // key read ignoring case
        Assert.Equal(Ibm3270ColourSchemes.Ibm3279.HostColours[0], hand.Value("blue"));  // bad value: IBM 3279
        Assert.Equal(Ibm3270ColourSchemes.Ibm3279.BaseColours[3], hand.Value("protected-intensified")); // missing

        IReadOnlyList<string> problems = store.Problems;
        Assert.Contains(problems, p => p.StartsWith("hand.json: \"blue\" is \"not a colour\"", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("hand.json: no \"protected-intensified\"", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("broken.json: could not be read", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("nofamily.json: \"family\" must be", StringComparison.Ordinal));
        Assert.Single(store.Schemes);
    }

    [Fact]
    public void TheOldPresetsAreMovedInOnceAndTheOldFileIsKeptAsBak()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Legacy,
            "[{\"Name\":\"My blue\",\"Foreground\":\"#00BFFF\",\"Background\":\"#000A14\"}," +
            "{\"Name\":\"Bad\",\"Foreground\":\"zzz\",\"Background\":\"#EEEEEE\"}]");

        var store = NewStore();
        ColourScheme moved = store.Find("My blue")!;
        Assert.Equal(ColourSchemeFamily.Text, moved.Family);
        Assert.Equal("#00BFFF", moved.Foreground);
        Assert.Equal("#000A14", moved.Background);
        Assert.Null(moved.AnsiColoursIfChanged());   // the canonical ANSI colours: draws as before
        Assert.False(File.Exists(Legacy));
        Assert.True(File.Exists(Legacy + ".bak"));
        Assert.Contains(store.Problems, p => p.Contains("1 old colour preset(s) moved", StringComparison.Ordinal));
        Assert.Contains(store.Problems, p => p.Contains("\"Bad\"", StringComparison.Ordinal));

        // Once: a second store finds the scheme file and nothing more to move.
        var again = NewStore();
        Assert.Single(again.Schemes);
        Assert.Empty(again.Problems);
    }

    [Fact]
    public void AUser3270SchemeIsOfferedOnlyFor3270AndDrawsItsColours()
    {
        var store = NewStore();
        ColourScheme mine = store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Ibm3270, "Reverse")!, "Paper", out _)!;
        Assert.Contains("Paper", ColourSchemeCatalogue.Names(ColourSchemeFamily.Ibm3270, store));
        Assert.DoesNotContain("Paper", ColourSchemeCatalogue.Names(ColourSchemeFamily.Text, store));
        Assert.Equal("#FFFFFF", mine.ToIbm3270().Background);
        Assert.Equal("#000000", mine.ToIbm3270().HostColour(0xF7));
    }
}
