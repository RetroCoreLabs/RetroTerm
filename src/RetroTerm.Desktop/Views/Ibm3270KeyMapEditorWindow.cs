//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using RetroTerm.Core.Configuration;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// Makes and edits the user's own 3270 key maps (Ronny, 30 November 2026), opened from
/// Preferences: which PC key presses which 3270 key. It lists the built-in maps (RetroTerm
/// default, x3270 / wc3270 style) read-only and the user's own; a new map is a copy of any map.
/// In a user map each 3270 key can be given a PC key by pressing it, or have its PC keys taken
/// off. A PC key that already presses another 3270 key, and RetroTerm's own keys, are refused
/// with a message. Every change is written to the map's file at once (Ibm3270KeyMapStore).
/// </summary>
public sealed class Ibm3270KeyMapEditorWindow : Window
{
    private readonly Ibm3270KeyMapStore _store;
    private readonly ListBox _mapList = new() { Name = "MapList", Height = 360, Width = 240 };
    private readonly TextBox _nameBox = new() { Name = "NameBox", MinWidth = 200, PlaceholderText = "Name" };
    private readonly Button _copyButton = new() { Name = "CopyButton", Content = "Copy" };
    private readonly Button _renameButton = new() { Name = "RenameButton", Content = "Rename" };
    private readonly Button _deleteButton = new() { Name = "DeleteButton", Content = "Delete" };
    private readonly TextBlock _note = new() { Name = "KeyMapNote", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _message = new() { Name = "KeyMapMessage", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _problems = new() { Name = "KeyMapProblems", TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _keyPanel = new() { Spacing = 2 };
    private readonly List<Button> _addButtons = new();
    private readonly List<TextBlock> _chordTexts = new();

    // The 3270 key waiting for a PC key press, or null.
    private string? _capturing;

    /// <summary>
    /// The editor on a store.
    /// </summary>
    /// <param name="store">
    /// The user's maps; null for Ibm3270KeyMapStore.Default. Tests pass their own, in a temporary
    /// folder.
    /// </param>
    public Ibm3270KeyMapEditorWindow(Ibm3270KeyMapStore? store = null)
    {
        _store = store ?? Ibm3270KeyMapStore.Default;
        Title = "3270 Key Maps";
        Width = 900;
        Height = 760;
        MinWidth = 700;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        // A file edited by hand since the last reading is seen when the editor opens.
        _store.Reload();

        _mapList.SelectionChanged += (_, _) => ShowSelected();
        _copyButton.Click += (_, _) => CopySelected();
        _renameButton.Click += (_, _) => RenameSelected();
        _deleteButton.Click += (_, _) => DeleteSelected();

        _note[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryTextBrush");
        _message[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("WarningBrush");
        _problems[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("WarningBrush");

        // Tunnel, so the key press reaches the capture before a focused button or the list can
        // take it (Tab, the arrows, Enter and Space would otherwise move focus or click).
        AddHandler(KeyDownEvent, OnCaptureKeyDown, RoutingStrategies.Tunnel);

        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        nameRow.Children.Add(_nameBox);
        nameRow.Children.Add(_copyButton);
        nameRow.Children.Add(_renameButton);
        nameRow.Children.Add(_deleteButton);

        var left = new StackPanel { Spacing = 8, Width = 250 };
        left.Children.Add(Label("Key maps:"));
        left.Children.Add(_mapList);

        var right = new StackPanel { Spacing = 8 };
        right.Children.Add(_note);
        right.Children.Add(new ScrollViewer { Height = 520, Width = 600, Content = _keyPanel });

        var middle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        middle.Children.Add(left);
        middle.Children.Add(right);

        var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, Classes = { "Primary" } };
        close.Click += (_, _) => Close();

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        root.Children.Add(nameRow);
        root.Children.Add(Small("\"Copy\" makes a new map from the one selected, under the name typed. Built-in maps cannot be changed. "
            + "To give a 3270 key a PC key, click \"Add key\" beside it and press the PC key. " + Ibm3270KeyMaps.ShiftRule
            + " A connection chooses its map in Manage Connections, Keyboard."));
        root.Children.Add(_message);
        root.Children.Add(middle);
        root.Children.Add(_problems);
        root.Children.Add(close);
        Content = new ScrollViewer { Content = root };

        ShowProblems();
        FillList(null);
    }

    /// <summary>
    /// Gets the map selected now, or null.
    /// </summary>
    internal Ibm3270KeyMap? Selected => _mapList.SelectedItem is MapItem item ? item.Map : null;

    /// <summary>
    /// Gets the message line (what was refused, or what happened), for the tests.
    /// </summary>
    internal string MessageShown => _message.Text ?? string.Empty;

    /// <summary>
    /// Gets the note over the keys, for the tests.
    /// </summary>
    internal string NoteShown => _note.Text ?? string.Empty;

    /// <summary>
    /// Gets the problems read from the files, as shown, for the tests.
    /// </summary>
    internal string ProblemsShown => _problems.IsVisible ? _problems.Text ?? string.Empty : string.Empty;

    /// <summary>
    /// Gets the "Add key" buttons, in the order of Ibm3270KeyNames.All, for the tests.
    /// </summary>
    internal IReadOnlyList<Button> AddButtons => _addButtons;

    /// <summary>
    /// Gets the Copy button, for the tests.
    /// </summary>
    internal Button CopyButton => _copyButton;

    /// <summary>
    /// Gets the text listing each 3270 key's PC keys, in the order of Ibm3270KeyNames.All.
    /// </summary>
    internal IReadOnlyList<TextBlock> ChordTexts => _chordTexts;

    /// <summary>
    /// Selects a map by name, as a click would.
    /// </summary>
    /// <param name="name">
    /// The map name.
    /// </param>
    internal void SelectForTesting(string name) => FillList(name);

    /// <summary>
    /// Types a name into the name box, for the tests.
    /// </summary>
    /// <param name="name">
    /// The name.
    /// </param>
    internal void TypeName(string name) => _nameBox.Text = name;

    /// <summary>
    /// Shows the editor over a window and waits for it to close.
    /// </summary>
    /// <param name="owner">
    /// The window to centre over.
    /// </param>
    /// <returns>
    /// A task that completes when it closes.
    /// </returns>
    public static Task ShowAsync(Window owner) => new Ibm3270KeyMapEditorWindow().ShowDialog(owner);

    /// <summary>
    /// Gives a 3270 key one more PC key in the selected map: the one path both a captured key
    /// press and the tests take. Refusals are shown in the message line.
    /// </summary>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    /// <param name="chord">
    /// The PC key.
    /// </param>
    /// <returns>
    /// True when saved.
    /// </returns>
    internal bool Bind(string key3270, PcKeyChord chord)
    {
        Ibm3270KeyMap? map = Selected;
        if (map == null)
        {
            _message.Text = "Select a key map first.";
            return false;
        }

        Ibm3270KeyMap? changed = _store.TryBind(map, key3270, chord, out string? error);
        if (changed == null)
        {
            _message.Text = "Not changed: " + error + ".";
            return false;
        }

        _message.Text = chord + " now presses " + key3270 + " in \"" + changed.Name + "\".";
        FillList(changed.Name);
        return true;
    }

    /// <summary>
    /// Takes every PC key off a 3270 key in the selected map.
    /// </summary>
    /// <param name="key3270">
    /// The 3270 key name.
    /// </param>
    internal void ClearKey(string key3270)
    {
        Ibm3270KeyMap? map = Selected;
        if (map == null)
        {
            return;
        }

        List<PcKeyChord> chords = map.ChordsFor(key3270);
        Ibm3270KeyMap current = map;
        for (int i = 0; i < chords.Count; i++)
        {
            Ibm3270KeyMap? changed = _store.TryUnbind(current, chords[i], out string? error);
            if (changed == null)
            {
                _message.Text = "Not changed: " + error + ".";
                FillList(current.Name);
                return;
            }

            current = changed;
        }

        _message.Text = key3270 + " has no PC key now in \"" + current.Name + "\". It is still on the on-screen keyboard and SENDKEY.";
        FillList(current.Name);
    }

    private void OnCaptureKeyDown(object? sender, KeyEventArgs e)
    {
        if (_capturing == null)
        {
            return;
        }

        // A modifier alone is not a key; wait for the key it is held with.
        if (e.Key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin or Key.None)
        {
            e.Handled = true;
            return;
        }

        e.Handled = true;
        string key3270 = _capturing;
        _capturing = null;
        string? name = PcKeyChord.CanonicalKey(e.Key.ToString());
        if (name == null)
        {
            _message.Text = "Not changed: " + e.Key + " is not a PC key a key map can name.";
            FillList(Selected?.Name);
            return;
        }

        KeyModifiers mods = e.KeyModifiers;
        Bind(key3270, new PcKeyChord(name, mods.HasFlag(KeyModifiers.Shift), mods.HasFlag(KeyModifiers.Control), mods.HasFlag(KeyModifiers.Alt)));
    }

    private void StartCapture(string key3270, Button button)
    {
        if (_capturing != null)
        {
            // A second click cancels.
            _capturing = null;
            _message.Text = "No key added.";
            FillList(Selected?.Name);
            return;
        }

        _capturing = key3270;
        button.Content = "Cancel";
        _message.Text = "Press the PC key for " + key3270 + " now, with Ctrl, Alt or Shift if wanted. Click Cancel to stop.";
    }

    private void FillList(string? select)
    {
        var items = new List<MapItem>();
        IReadOnlyList<Ibm3270KeyMap> builtIn = Ibm3270KeyMaps.BuiltIn;
        for (int i = 0; i < builtIn.Count; i++)
        {
            items.Add(new MapItem(builtIn[i]));
        }

        IReadOnlyList<Ibm3270KeyMap> own = _store.Maps;
        for (int i = 0; i < own.Count; i++)
        {
            items.Add(new MapItem(own[i]));
        }

        int selected = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (select != null && string.Equals(items[i].Map.Name, select, StringComparison.OrdinalIgnoreCase))
            {
                selected = i;
            }
        }

        _mapList.ItemsSource = items;
        _mapList.SelectedIndex = items.Count > 0 ? selected : -1;
        ShowSelected();
    }

    private void ShowSelected()
    {
        _capturing = null;
        Ibm3270KeyMap? map = Selected;
        _keyPanel.Children.Clear();
        _addButtons.Clear();
        _chordTexts.Clear();
        if (map == null)
        {
            return;
        }

        bool editable = !map.IsBuiltIn;
        _note.Text = editable
            ? "Your own map, saved as " + _store.PathFor(map.Name) + ". Every change is saved at once."
            : "Built-in - copy it to change it.";
        _renameButton.IsEnabled = editable;
        _deleteButton.IsEnabled = editable;

        IReadOnlyList<string> names = Ibm3270KeyNames.All;
        for (int i = 0; i < names.Count; i++)
        {
            string key3270 = names[i];
            List<PcKeyChord> chords = map.ChordsFor(key3270);
            var text = new StringBuilder();
            for (int c = 0; c < chords.Count; c++)
            {
                if (c > 0) text.Append(", ");
                text.Append(chords[c].ToString());
            }

            var chordText = new TextBlock
            {
                Name = "Keys-" + key3270,
                Text = chords.Count == 0 ? "(no PC key)" : text.ToString(),
                Width = 260,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
            };
            chordText[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");

            var add = new Button { Name = "Add-" + key3270, Content = "Add key", IsEnabled = editable, FontSize = 12 };
            add.Click += (_, _) => StartCapture(key3270, add);
            var clear = new Button { Name = "Clear-" + key3270, Content = "Clear", IsEnabled = editable && chords.Count > 0, FontSize = 12 };
            clear.Click += (_, _) => ClearKey(key3270);

            var nameText = Label(key3270);
            nameText.Width = 130;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(nameText);
            row.Children.Add(chordText);
            row.Children.Add(add);
            row.Children.Add(clear);
            _keyPanel.Children.Add(row);
            _addButtons.Add(add);
            _chordTexts.Add(chordText);
        }
    }

    private void CopySelected()
    {
        Ibm3270KeyMap? source = Selected;
        if (source == null)
        {
            _message.Text = "Select the key map to copy.";
            return;
        }

        Ibm3270KeyMap? copy = _store.TryCopy(source, _nameBox.Text, out string? error);
        Report(copy, error, "copied from \"" + source.Name + "\"");
    }

    private void RenameSelected()
    {
        Ibm3270KeyMap? map = Selected;
        if (map == null)
        {
            return;
        }

        Ibm3270KeyMap? renamed = _store.TryRename(map, _nameBox.Text, out string? error);
        Report(renamed, error, "renamed from \"" + map.Name + "\"");
    }

    private void DeleteSelected()
    {
        Ibm3270KeyMap? map = Selected;
        if (map == null)
        {
            return;
        }

        if (!_store.TryDelete(map, out string? error))
        {
            _message.Text = error ?? string.Empty;
            return;
        }

        _message.Text = "\"" + map.Name + "\" deleted. A connection that used it now uses " + Ibm3270KeyMaps.RetroTermDefaultName
            + ", and CONNSHOW says so.";
        FillList(null);
    }

    private void Report(Ibm3270KeyMap? map, string? error, string what)
    {
        if (map == null)
        {
            _message.Text = "Not done: " + error + ".";
            return;
        }

        _message.Text = "\"" + map.Name + "\" " + what + ".";
        FillList(map.Name);
    }

    private void ShowProblems()
    {
        IReadOnlyList<string> problems = _store.Problems;
        if (problems.Count == 0)
        {
            _problems.IsVisible = false;
            return;
        }

        var sb = new StringBuilder("Notes from the key map files in " + _store.Folder + ":");
        for (int i = 0; i < problems.Count; i++)
        {
            sb.Append('\n').Append(problems[i]);
            RetroTerm.Core.Logging.ApplicationLogger.Log(RetroTerm.Core.Logging.LogCategory.UI, RetroTerm.Core.Logging.LogLevel.Warn, "KeyMaps", problems[i]);
        }

        _problems.Text = sb.ToString();
        _problems.IsVisible = true;
    }

    private static TextBlock Label(string text)
    {
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        label[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        return label;
    }

    private static TextBlock Small(string text)
    {
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        label[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryTextBrush");
        return label;
    }

    // One row of the list: the map and how it is shown.
    private sealed class MapItem
    {
        public MapItem(Ibm3270KeyMap map)
        {
            Map = map;
        }

        public Ibm3270KeyMap Map { get; }

        public override string ToString() => Map.IsBuiltIn ? Map.Name + " (built-in)" : Map.Name;
    }
}
