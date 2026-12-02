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
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// Makes and edits the user's own colour schemes (Ronny, 30 November 2026), opened from
/// Preferences. Per terminal family (text terminals, IBM 3270 displays) it lists the built-in
/// schemes and the user's own; a new scheme is made from scratch (white on black) or as a copy of
/// any scheme; a user scheme can be renamed, deleted and each colour changed with the colour
/// picker or typed as hex, with a live preview of a sample screen. Built-in schemes are shown
/// read-only. Every change is written to the scheme's file at once (ColourSchemeStore).
/// </summary>
public sealed class ColourSchemeEditorWindow : Window
{
    private readonly ColourSchemeStore _store;
    private readonly ComboBox _familyBox = new() { Name = "FamilyBox", MinWidth = 320 };
    private readonly ListBox _schemeList = new() { Name = "SchemeList", Height = 220, Width = 220 };
    private readonly TextBox _nameBox = new() { Name = "NameBox", MinWidth = 200, PlaceholderText = "Name" };
    private readonly Button _newButton = new() { Name = "NewButton", Content = "New from scratch" };
    private readonly Button _copyButton = new() { Name = "CopyButton", Content = "Copy" };
    private readonly Button _renameButton = new() { Name = "RenameButton", Content = "Rename" };
    private readonly Button _deleteButton = new() { Name = "DeleteButton", Content = "Delete" };
    private readonly TextBlock _note = new() { Name = "SchemeNote", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _message = new() { Name = "SchemeMessage", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _problems = new() { Name = "SchemeProblems", TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _slotPanel = new() { Spacing = 4 };
    // The preview box is big enough for a whole 3270 screen (80 x 24 and line 25, which a 3270
    // cannot go below) at scale 1 or more. With the IBM 3191 dot font the canvas rounds the scale
    // DOWN to whole device pixels per dot, never below one; in the old 560 x 200 box the fitted
    // scale was about 0.47 and the picture came out at one device pixel per dot - unreadable, in
    // the corner of a big empty box (Ronny, 30 November 2026). The canvas fits and centres the
    // picture itself; FollowWindowSize false keeps the sample's own size instead of letting a VT
    // grow columns to fill the box.
    private readonly TerminalCanvas _preview = new() { Name = "SchemePreview", Width = PreviewWidth, Height = PreviewHeight, FollowWindowSize = false };

    /// <summary>
    /// The preview box width, in device-independent pixels.
    /// </summary>
    internal const double PreviewWidth = 760;

    /// <summary>
    /// The preview box height, in device-independent pixels.
    /// </summary>
    internal const double PreviewHeight = 430;
    private readonly List<TextBox> _slotBoxes = new();
    private readonly List<Border> _slotSwatches = new();
    private readonly List<Button> _slotPickers = new();
    private bool _loading;

    /// <summary>
    /// The editor on a store.
    /// </summary>
    /// <param name="store">
    /// The user's schemes; null for ColourSchemeStore.Default. Tests pass their own, in a
    /// temporary folder.
    /// </param>
    public ColourSchemeEditorWindow(ColourSchemeStore? store = null)
    {
        _store = store ?? ColourSchemeStore.Default;
        Title = "Colour Schemes";
        Width = 1080;
        Height = 940;
        MinWidth = 760;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        // A file edited by hand since the last reading is seen when the editor opens.
        _store.Reload();

        _familyBox.ItemsSource = new[]
        {
            ColourSchemeFamilies.DisplayName(ColourSchemeFamily.Text),
            ColourSchemeFamilies.DisplayName(ColourSchemeFamily.Ibm3270),
        };
        _familyBox.SelectedIndex = 0;
        _familyBox.SelectionChanged += (_, _) => FillList(null);
        _schemeList.SelectionChanged += (_, _) => ShowSelected();

        _newButton.Click += (_, _) => CreateFromScratch();
        _copyButton.Click += (_, _) => CopySelected();
        _renameButton.Click += (_, _) => RenameSelected();
        _deleteButton.Click += (_, _) => DeleteSelected();

        _note[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryTextBrush");
        _message[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("WarningBrush");
        _problems[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("WarningBrush");

        var familyRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        familyRow.Children.Add(Label("Terminals:"));
        familyRow.Children.Add(_familyBox);

        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        nameRow.Children.Add(_nameBox);
        nameRow.Children.Add(_newButton);
        nameRow.Children.Add(_copyButton);
        nameRow.Children.Add(_renameButton);
        nameRow.Children.Add(_deleteButton);

        var left = new StackPanel { Spacing = 8, Width = 240 };
        left.Children.Add(Label("Schemes:"));
        left.Children.Add(_schemeList);

        var right = new StackPanel { Spacing = 8 };
        right.Children.Add(_note);
        right.Children.Add(new ScrollViewer { Height = 220, Content = _slotPanel });
        right.Children.Add(Label("Preview:"));
        right.Children.Add(new Border { BorderThickness = new Thickness(1), Child = _preview, HorizontalAlignment = HorizontalAlignment.Left });

        var middle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        middle.Children.Add(left);
        middle.Children.Add(right);

        var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, Classes = { "Primary" } };
        close.Click += (_, _) => Close();

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        root.Children.Add(familyRow);
        root.Children.Add(nameRow);
        root.Children.Add(Small(ColourSchemeFamilies.ScratchDescription + " \"Copy\" makes a new scheme from the one selected, under the name typed."));
        root.Children.Add(_message);
        root.Children.Add(middle);
        root.Children.Add(_problems);
        root.Children.Add(close);
        Content = new ScrollViewer { Content = root };

        ShowProblems();
        FillList(null);
    }

    /// <summary>
    /// Gets the scheme selected now, or null.
    /// </summary>
    internal ColourScheme? Selected => _schemeList.SelectedItem is SchemeItem item ? item.Scheme : null;

    /// <summary>
    /// Gets the family shown now.
    /// </summary>
    internal ColourSchemeFamily Family => _familyBox.SelectedIndex == 1 ? ColourSchemeFamily.Ibm3270 : ColourSchemeFamily.Text;

    /// <summary>
    /// Gets the hex boxes of the slots, in slot order, for the tests.
    /// </summary>
    internal IReadOnlyList<TextBox> SlotBoxes => _slotBoxes;

    /// <summary>
    /// Gets the colour-picker buttons of the slots, in slot order, for the tests.
    /// </summary>
    internal IReadOnlyList<Button> SlotPickers => _slotPickers;

    /// <summary>
    /// Gets the message line (what was refused, or what happened), for the tests.
    /// </summary>
    internal string MessageShown => _message.Text ?? string.Empty;

    /// <summary>
    /// Gets the note over the slots, for the tests.
    /// </summary>
    internal string NoteShown => _note.Text ?? string.Empty;

    /// <summary>
    /// Gets the canvas the preview is drawn on, for the tests.
    /// </summary>
    internal TerminalCanvas Preview => _preview;

    /// <summary>
    /// Shows a family and selects a scheme of it by name, as a click would.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <param name="name">
    /// The scheme name.
    /// </param>
    internal void SelectForTesting(ColourSchemeFamily family, string name)
    {
        _familyBox.SelectedIndex = family == ColourSchemeFamily.Ibm3270 ? 1 : 0;
        FillList(name);
    }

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
    public static Task ShowAsync(Window owner) => new ColourSchemeEditorWindow().ShowDialog(owner);

    private void FillList(string? select)
    {
        List<ColourScheme> all = ColourSchemeCatalogue.All(Family, _store);
        var items = new List<SchemeItem>(all.Count);
        int selected = 0;
        for (int i = 0; i < all.Count; i++)
        {
            items.Add(new SchemeItem(all[i]));
            if (select != null && string.Equals(all[i].Name, select, StringComparison.OrdinalIgnoreCase))
            {
                selected = i;
            }
        }

        _schemeList.ItemsSource = items;
        _schemeList.SelectedIndex = items.Count > 0 ? selected : -1;
        ShowSelected();
    }

    private void ShowSelected()
    {
        ColourScheme? scheme = Selected;
        _slotPanel.Children.Clear();
        _slotBoxes.Clear();
        _slotSwatches.Clear();
        _slotPickers.Clear();
        if (scheme == null)
        {
            return;
        }

        bool editable = !scheme.IsBuiltIn;
        _note.Text = editable
            ? "Your own scheme, saved as " + _store.PathFor(scheme.Name) + ". Every change is saved at once."
            : "Built-in - copy it to change it.";
        _renameButton.IsEnabled = editable;
        _deleteButton.IsEnabled = editable;
        if (scheme.Family == ColourSchemeFamily.Ibm3270 && scheme.IsBuiltIn && scheme.Name == Ibm3270ColourSchemes.BackgroundOnlyName)
        {
            _note.Text += " Its background is chosen per connection; black is shown here.";
        }

        _loading = true;
        try
        {
            IReadOnlyList<ColourSlot> slots = ColourSchemeFamilies.Slots(scheme.Family);
            for (int i = 0; i < slots.Count; i++)
            {
                int slot = i;
                var swatch = new Border { Width = 24, Height = 20, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
                swatch[!Border.BorderBrushProperty] = new DynamicResourceExtension("BorderBrush");
                var box = new TextBox { Name = "Slot-" + slots[i].Key, Width = 100, Text = scheme.Values[i], IsEnabled = editable, MaxLength = 7 };
                box.PropertyChanged += (_, e) =>
                {
                    // TextChanged does not fire on a programmatic set; TextProperty does.
                    if (e.Property == TextBox.TextProperty)
                    {
                        OnSlotTyped(slot);
                    }
                };
                var pick = new Button { Content = "Pick...", IsEnabled = editable };
                pick.Click += async (_, _) => await PickAsync(slot);

                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(swatch);
                row.Children.Add(box);
                row.Children.Add(pick);
                row.Children.Add(Label(slots[i].Label));
                _slotPanel.Children.Add(row);
                _slotBoxes.Add(box);
                _slotSwatches.Add(swatch);
                _slotPickers.Add(pick);
                Paint(swatch, scheme.Values[i]);
            }
        }
        finally
        {
            _loading = false;
        }

        RefreshPreview(scheme);
    }

    private void OnSlotTyped(int slot)
    {
        if (_loading)
        {
            return;
        }

        ColourScheme? scheme = Selected;
        if (scheme == null || slot >= _slotBoxes.Count)
        {
            return;
        }

        string? text = _slotBoxes[slot].Text;
        if (!TerminalColourMath.TryParseHex(text, out _))
        {
            // Half typed: nothing is saved until the box holds a colour.
            return;
        }

        ColourScheme? changed = _store.TrySetSlot(scheme, slot, text, out string? error);
        if (changed == null)
        {
            _message.Text = error ?? string.Empty;
            return;
        }

        _message.Text = string.Empty;
        ReplaceSelected(changed);
        Paint(_slotSwatches[slot], changed.Values[slot]);
        RefreshPreview(changed);
    }

    private async Task PickAsync(int slot)
    {
        ColourScheme? scheme = Selected;
        if (scheme == null || scheme.IsBuiltIn)
        {
            return;
        }

        // The pair picker, with the slot as the text colour and the scheme's background behind
        // it, so the contrast warning speaks about this colour on this screen.
        TerminalColourPickerResult? result = await TerminalColourPickerDialog.ShowAsync(this, scheme.Values[slot], scheme.Background, offerSave: false);
        if (result != null)
        {
            _slotBoxes[slot].Text = slot == 0 ? result.Background : result.Foreground;
        }
    }

    private void CreateFromScratch()
    {
        ColourScheme? created = _store.TryCreate(Family, _nameBox.Text, out string? error);
        Report(created, error, "made from scratch");
    }

    private void CopySelected()
    {
        ColourScheme? source = Selected;
        if (source == null)
        {
            _message.Text = "Select the scheme to copy.";
            return;
        }

        ColourScheme? copy = _store.TryCopy(source, _nameBox.Text, out string? error);
        Report(copy, error, "copied from \"" + source.Name + "\"");
    }

    private void RenameSelected()
    {
        ColourScheme? scheme = Selected;
        if (scheme == null)
        {
            return;
        }

        ColourScheme? renamed = _store.TryRename(scheme, _nameBox.Text, out string? error);
        Report(renamed, error, "renamed from \"" + scheme.Name + "\"");
    }

    private void DeleteSelected()
    {
        ColourScheme? scheme = Selected;
        if (scheme == null)
        {
            return;
        }

        if (!_store.TryDelete(scheme, out string? error))
        {
            _message.Text = error ?? string.Empty;
            return;
        }

        _message.Text = "\"" + scheme.Name + "\" deleted. A connection that used it now draws in "
            + (scheme.Family == ColourSchemeFamily.Ibm3270
                ? Ibm3270ColourSchemes.Ibm3279Name
                : "the default colours (Preferences, or the window theme)")
            + ", and its connection dialog says so.";
        FillList(null);
    }

    private void Report(ColourScheme? scheme, string? error, string what)
    {
        if (scheme == null)
        {
            _message.Text = error ?? string.Empty;
            return;
        }

        _message.Text = "\"" + scheme.Name + "\" " + what + ".";
        FillList(scheme.Name);
    }

    // Puts a changed scheme in the list in place of the selected one, without rebuilding the
    // slot rows (the box being typed in keeps its caret).
    private void ReplaceSelected(ColourScheme changed)
    {
        if (_schemeList.ItemsSource is List<SchemeItem> items && _schemeList.SelectedIndex >= 0)
        {
            items[_schemeList.SelectedIndex].Scheme = changed;
        }
    }

    private void ShowProblems()
    {
        IReadOnlyList<string> problems = _store.Problems;
        if (problems.Count == 0)
        {
            _problems.IsVisible = false;
            return;
        }

        var sb = new StringBuilder("Notes from the scheme files in " + _store.Folder + ":");
        for (int i = 0; i < problems.Count; i++)
        {
            sb.Append('\n').Append(problems[i]);
            RetroTerm.Core.Logging.ApplicationLogger.Log(RetroTerm.Core.Logging.LogCategory.UI, RetroTerm.Core.Logging.LogLevel.Warn, "ColourSchemes", problems[i]);
        }

        _problems.Text = sb.ToString();
        _problems.IsVisible = true;
    }

    private void RefreshPreview(ColourScheme scheme)
    {
        if (scheme.Family == ColourSchemeFamily.Ibm3270)
        {
            var emulator = new RetroTerm.Ibm3270.Ibm3270Emulator();
            emulator.ChooseColourScheme(scheme.ToIbm3270(), null);
            emulator.RepaintInColourScheme();
            emulator.ProcessData(ColourSchemeSamples.Ibm3270Screen());
            _preview.SetEmulator(emulator);
        }
        else
        {
            var emulator = new VT100Emulator(48, 10);   // the sample is 47 columns wide; a smaller screen is drawn larger
            emulator.ProcessData(ColourSchemeSamples.TextScreen());
            _preview.SetEmulator(emulator);
        }

        _preview.SetTheme(MainWindow.BuildTerminalTheme(scheme.Foreground, scheme.Background, false, scheme.Name, scheme.AnsiColoursIfChanged()));
    }

    private static void Paint(Border swatch, string hex)
    {
        if (TerminalColourMath.TryParseHex(hex, out var c))
        {
            swatch.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        }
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

    // One row of the list: the scheme and how it is shown.
    private sealed class SchemeItem
    {
        public SchemeItem(ColourScheme scheme)
        {
            Scheme = scheme;
        }

        public ColourScheme Scheme { get; set; }

        public override string ToString() => Scheme.IsBuiltIn ? Scheme.Name + " (built-in)" : Scheme.Name;
    }
}

/// <summary>
/// The sample screens the colour scheme editor previews a scheme on.
/// </summary>
public static class ColourSchemeSamples
{
    /// <summary>
    /// A text terminal sample: plain text, then the sixteen ANSI colours by name (SGR 30-37 and
    /// 90-97), each on its own line.
    /// </summary>
    /// <returns>
    /// The bytes to feed a VT100 emulator.
    /// </returns>
    public static byte[] TextScreen()
    {
        var sb = new StringBuilder();
        sb.Append("Plain text in the foreground colour  0123456789\r\n");
        string[] names = { "black", "red", "green", "yellow", "blue", "magenta", "cyan", "white" };
        for (int i = 0; i < 8; i++)
        {
            sb.Append('\u001b').Append('[').Append(30 + i).Append('m').Append(names[i].PadRight(10));
            sb.Append('\u001b').Append('[').Append(90 + i).Append('m').Append("bright ").Append(names[i]);
            sb.Append('\u001b').Append("[0m\r\n");
        }

        return Encoding.ASCII.GetBytes(sb.ToString());
    }

    /// <summary>
    /// A 3270 sample: one field of each base kind on row 0, then a field in each host colour
    /// X'F1' to X'F7' (the same screen the 3270 scheme tests draw).
    /// </summary>
    /// <returns>
    /// One 3270 Erase/Write record.
    /// </returns>
    public static byte[] Ibm3270Screen()
    {
        var bytes = new List<byte> { RetroIO.Protocols.Tn3270.Command3270.EraseWrite, 0xC3 };
        byte[] kinds = { 0x40, 0xC8, 0x60, 0xE8 };
        string[] words = { "UNPROT", "UNPINT", "PROT", "PRTINT" };
        for (int k = 0; k < 4; k++)
        {
            Address(bytes, 0, 1 + (k * 10));
            bytes.Add(RetroIO.Protocols.Tn3270.Order3270.StartField);
            bytes.Add(kinds[k]);
            Text(bytes, words[k]);
            bytes.Add(RetroIO.Protocols.Tn3270.Order3270.StartField);
            bytes.Add(0x60);
        }

        string[] colours = { "BLUE", "RED", "PINK", "GREEN", "TURQUOISE", "YELLOW", "NEUTRAL" };
        for (int i = 0; i < 7; i++)
        {
            Address(bytes, 2 + i, 1);
            bytes.Add(RetroIO.Protocols.Tn3270.Order3270.StartFieldExtended);
            bytes.Add(2);
            bytes.Add(0xC0);
            bytes.Add(0x60);
            bytes.Add(0x42);
            bytes.Add((byte)(0xF1 + i));
            Text(bytes, "HOST COLOUR F" + (i + 1) + " " + colours[i]);
            bytes.Add(RetroIO.Protocols.Tn3270.Order3270.StartField);
            bytes.Add(0x60);
        }

        return bytes.ToArray();
    }

    // The six-bit code table for 12-bit buffer addresses (GA23-0059-4 figure 3-6).
    private static readonly byte[] AddressCodes =
    {
        0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
        0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
        0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
        0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
    };

    private static void Address(List<byte> bytes, int row, int column)
    {
        int address = (row * 80) + column;
        bytes.Add(RetroIO.Protocols.Tn3270.Order3270.SetBufferAddress);
        bytes.Add(AddressCodes[(address >> 6) & 0x3F]);
        bytes.Add(AddressCodes[address & 0x3F]);
    }

    // Capital letters, digits and space in EBCDIC (code page 037).
    private static void Text(List<byte> bytes, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= 'A' && c <= 'I') bytes.Add((byte)(0xC1 + (c - 'A')));
            else if (c >= 'J' && c <= 'R') bytes.Add((byte)(0xD1 + (c - 'J')));
            else if (c >= 'S' && c <= 'Z') bytes.Add((byte)(0xE2 + (c - 'S')));
            else if (c >= '0' && c <= '9') bytes.Add((byte)(0xF0 + (c - '0')));
            else bytes.Add(0x40);
        }
    }
}
