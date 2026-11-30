//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The 3270 key map editor (Ronny, 30 November 2026), driven as a person would: copy a built-in
/// map, click "Add key" and press a PC key, see it saved; a conflict refused with a message; a
/// built-in map read-only; a hand-edited file's mistakes shown; and a tab on the changed map
/// sending the new AID when the real canvas gets the key. Every test works on a store in a
/// folder of its own under %TEMP%.
/// </summary>
[Collection("Avalonia")]
public sealed class Ibm3270KeyMapEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "RetroTermKeyMapEditor-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private Ibm3270KeyMapStore NewStore() => new(_dir);

    private static int IndexOfKey(string key3270)
    {
        for (int i = 0; i < Ibm3270KeyNames.All.Count; i++)
        {
            if (Ibm3270KeyNames.All[i] == key3270) return i;
        }

        throw new ArgumentException(key3270);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public void ABuiltInMapIsReadOnly()
    {
        var editor = new Ibm3270KeyMapEditorWindow(NewStore());
        editor.Show();
        editor.SelectForTesting(Ibm3270KeyMaps.Wc3270StyleName);
        Assert.Equal(Ibm3270KeyMaps.Wc3270StyleName, editor.Selected!.Name);
        Assert.Contains("Built-in", editor.NoteShown, StringComparison.Ordinal);
        Assert.False(editor.AddButtons[IndexOfKey("PF1")].IsEnabled);
        Assert.Equal("End", editor.ChordTexts[IndexOfKey("END")].Text);
        Assert.Equal("Alt+E, Shift+End", editor.ChordTexts[IndexOfKey("ERASEEOF")].Text);
        editor.Close();
    }

    [AvaloniaFact]
    public void PressingAKeyAfterAddKeySavesItAndTheTabSendsTheNewAid()
    {
        var store = NewStore();
        var editor = new Ibm3270KeyMapEditorWindow(store);
        editor.Show();
        editor.SelectForTesting(Ibm3270KeyMaps.RetroTermDefaultName);
        editor.TypeName("My keys");
        Click(editor.CopyButton);
        Assert.Equal("My keys", editor.Selected!.Name);

        // Add key beside PF3, then Alt+P on the keyboard.
        Click(editor.AddButtons[IndexOfKey("PF3")]);
        editor.KeyPressQwerty(PhysicalKey.P, RawInputModifiers.Alt);
        Assert.Contains("Alt+P now presses PF3", editor.MessageShown, StringComparison.Ordinal);
        Assert.Equal("F3, Alt+P", editor.ChordTexts[IndexOfKey("PF3")].Text);
        editor.Close();

        // Saved: a fresh store reads it from the file.
        Ibm3270KeyMap saved = new Ibm3270KeyMapStore(_dir).Find("My keys")!;
        Assert.Equal("PF3", saved.Lookup(new PcKeyChord("P", false, false, true)));
        Assert.Contains("Alt+P", File.ReadAllText(store.PathFor("My keys")), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task ATabOnTheChangedMapSendsTheNewAidFromTheRealCanvas()
    {
        var store = NewStore();
        Ibm3270KeyMap mine = store.TryCopy(Ibm3270KeyMaps.RetroTermDefault, "Mine", out _)!;
        mine = store.TryBind(mine, "PF3", new PcKeyChord("P", false, false, true), out _)!;

        var emulator = new Ibm3270Emulator { KeyMap = mine };
        var session = new TerminalSession(emulator, "Test");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(new byte[]
        {
            RetroIO.Protocols.Tn3270.Command3270.EraseWrite, 0x02,
            RetroIO.Protocols.Tn3270.Order3270.StartField, 0x40,
            RetroIO.Protocols.Tn3270.Order3270.InsertCursor,
        });
        await session.FlushAsync();
        connection.ClearSentData();

        var canvas = new TerminalCanvas { Focusable = true };
        canvas.SetEmulator(emulator);
        var window = new Window { Content = canvas, Width = 800, Height = 500 };
        window.Show();
        canvas.Focus();
        window.KeyPressQwerty(PhysicalKey.P, RawInputModifiers.Alt);
        await session.FlushAsync();

        var sent = connection.GetSentData();
        Assert.Single(sent);
        Assert.Equal(0xF3, sent[0][0]);   // AID PF3
        window.Close();
    }

    [AvaloniaFact]
    public void AConflictIsRefusedInTheEditorWithAMessage()
    {
        var store = NewStore();
        var editor = new Ibm3270KeyMapEditorWindow(store);
        editor.Show();
        editor.TypeName("Mine");
        editor.SelectForTesting(Ibm3270KeyMaps.RetroTermDefaultName);
        Click(editor.CopyButton);

        // F5 already presses PF5.
        Click(editor.AddButtons[IndexOfKey("PF1")]);
        editor.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
        Assert.Contains("F5 already presses PF5", editor.MessageShown, StringComparison.Ordinal);
        Assert.Equal("F1", editor.ChordTexts[IndexOfKey("PF1")].Text);

        // And RetroTerm's own key: Ctrl+Shift+C is copy.
        Click(editor.AddButtons[IndexOfKey("PF1")]);
        editor.KeyPressQwerty(PhysicalKey.C, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Contains("RetroTerm's own key (copy)", editor.MessageShown, StringComparison.Ordinal);
        editor.Close();
    }

    [AvaloniaFact]
    public void SwitchingMapsShowsEachMapsKeysAndClearTakesThemOff()
    {
        var store = NewStore();
        var editor = new Ibm3270KeyMapEditorWindow(store);
        editor.Show();
        editor.SelectForTesting(Ibm3270KeyMaps.RetroTermDefaultName);
        Assert.Equal("Alt+R", editor.ChordTexts[IndexOfKey("RESET")].Text);
        editor.SelectForTesting(Ibm3270KeyMaps.Wc3270StyleName);
        Assert.Equal("Ctrl+R, Alt+R", editor.ChordTexts[IndexOfKey("RESET")].Text);

        editor.TypeName("From wc3270");
        Click(editor.CopyButton);
        editor.ClearKey("RESET");
        Assert.Equal("(no PC key)", editor.ChordTexts[IndexOfKey("RESET")].Text);
        Assert.Null(new Ibm3270KeyMapStore(_dir).Find("From wc3270")!.Lookup(new PcKeyChord("R", false, true, false)));
        editor.Close();
    }

    [AvaloniaFact]
    public void AHandEditedFilesMistakesAreShownByName()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "typo.json"), "{ \"name\": \"Typo\", \"keys\": { \"ENTRE\": [ \"Enter\" ] } }");
        var editor = new Ibm3270KeyMapEditorWindow(NewStore());
        editor.Show();
        Assert.Contains("typo.json: \"ENTRE\" is not a 3270 key; left out", editor.ProblemsShown, StringComparison.Ordinal);
        editor.Close();
    }
}
