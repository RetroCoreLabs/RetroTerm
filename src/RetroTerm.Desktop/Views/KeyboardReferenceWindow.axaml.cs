//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Desktop.Views;

public partial class KeyboardReferenceWindow : Window
{
    private string _emulatorType = "TDV2200";

    // The emulator the page describes: the active tab's, or one made from the type name.
    private TerminalEmulatorBase? _emulator;

    public KeyboardReferenceWindow() : this("TDV2200")
    {
    }

    public KeyboardReferenceWindow(string emulatorType) : this(null, emulatorType)
    {
    }

    /// <summary>
    /// Opens the reference for one tab's terminal.
    /// </summary>
    /// <param name="emulator">
    /// The tab's emulator, or null to make a fresh one from the type name.
    /// </param>
    /// <param name="emulatorType">
    /// The terminal type name, as the tab holds it.
    /// </param>
    public KeyboardReferenceWindow(TerminalEmulatorBase? emulator, string emulatorType)
    {
        AvaloniaXamlLoader.Load(this);
        ShowFor(emulator, emulatorType);
    }

    /// <summary>
    /// The family the page is showing now: "TDV", "IBM3270" or "MAPPER" (a VT, ANSI, xterm or
    /// other terminal whose keys go through the keyboard mapper). For tests.
    /// </summary>
    internal string Family { get; private set; } = "TDV";

    /// <summary>
    /// Rebuilds the page for another terminal. The main window calls this when the active tab
    /// changes, so an open reference always describes the tab in front (Ronny, 28 November 2026).
    /// </summary>
    /// <param name="emulator">
    /// The tab's emulator, or null to make a fresh one from the type name.
    /// </param>
    /// <param name="emulatorType">
    /// The terminal type name, as the tab holds it.
    /// </param>
    public void ShowFor(TerminalEmulatorBase? emulator, string emulatorType)
    {
        _emulatorType = string.IsNullOrEmpty(emulatorType) ? "TDV2200" : emulatorType;
        _emulator = emulator ?? RetroTerm.Core.Configuration.EmulatorFactory.CreateEmulator(_emulatorType);

        Title = $"Keyboard Reference - {_emulatorType}";
        var windowTitle = this.FindControl<TextBlock>("WindowTitle");
        if (windowTitle != null)
        {
            windowTitle.Text = $"Keyboard Reference - {_emulatorType}";
        }

        ResetPage();
        PopulateKeyMappings();
    }

    // Puts every tab, heading and grid back as the XAML has them, so a page built for one terminal
    // leaves nothing behind for the next.
    private void ResetPage()
    {
        string[] grids = { "ApplicationKeysGrid", "EditingKeysGrid", "PushKeysGrid", "NavigationKeysGrid" };
        for (int i = 0; i < grids.Length; i++)
        {
            var grid = this.FindControl<Grid>(grids[i]);
            if (grid != null)
            {
                grid.Children.Clear();
                grid.RowDefinitions.Clear();
                grid.ColumnDefinitions.Clear();
            }
        }

        string[] tabs = { "ApplicationTab", "EditingTab", "PushTab", "NavigationTab" };
        string[] headers = { "Application", "Editing", "PUSH Keys", "Navigation" };
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = this.FindControl<TabItem>(tabs[i]);
            if (tab != null)
            {
                tab.IsVisible = true;
                tab.Header = headers[i];
            }
        }

        var first = this.FindControl<TabItem>("ApplicationTab");
        if (first != null)
        {
            first.IsSelected = true;
        }

        var subtitle = this.FindControl<TextBlock>("SubtitleText");
        if (subtitle != null)
        {
            subtitle.Text = "Special key mappings and escape sequences";
        }

        var heading = this.FindControl<TextBlock>("NavigationHeading");
        if (heading != null)
        {
            heading.Text = "Fixed keys - one byte in every mode";
        }
    }

    // Shows only the one tab, under a new header, for a terminal that has no TDV tabs.
    private void ShowOnlyNavigationTab(string header)
    {
        string[] tabs = { "ApplicationTab", "EditingTab", "PushTab" };
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = this.FindControl<TabItem>(tabs[i]);
            if (tab != null)
            {
                tab.IsVisible = false;
            }
        }

        var nav = this.FindControl<TabItem>("NavigationTab");
        if (nav != null)
        {
            nav.Header = header;
            nav.IsSelected = true;
        }
    }

    private void PopulateKeyMappings()
    {
        // Decided by the emulator itself, not by its name: the 3270 types into its own fields, a
        // TDV has its key registry, and everything else presses keys through the mapper its
        // profile names.
        if (_emulator is RetroTerm.Ibm3270.Ibm3270Emulator)
        {
            Family = "IBM3270";
            Populate3270Keys();
        }
        else if (_emulator is TDVEmulatorBase)
        {
            Family = "TDV";
            PopulateTDVKeys();
        }
        else
        {
            Family = "MAPPER";
            PopulateMapperKeys(_emulator!);
        }
    }

    /// <summary>
    /// Fills the four TDV tabs from TDV2200KeyRegistry, so this window can only ever say what the
    /// keyboard actually sends.
    /// </summary>
    /// <remarks>
    /// Until 27 September 2026 these tables were typed in by hand and every sequence in them was
    /// VT-style (ESC[28~, ESC[M, ESC[5~ ...) - not one matched the CSI nn _ the registry sends, and
    /// the Application tab listed an Alt+C binding that has never existed. The registry is the
    /// single source of truth for the keyboard, and a second copy of it in a window is exactly the
    /// kind of thing that drifts. Everything shown here is now read from it at open time.
    /// </remarks>
    private void PopulateTDVKeys()
    {
        // Application tab: every key binding in force now (TDVKeyBindingConfiguration), which is
        // what the terminal really uses - the shared spec's PC key map by default (Ronny, 7 December
        // 2026), or the bindings saved from the virtual keyboard. Until 11 December 2026 this tab
        // listed the registry's built-in Alt keys, so the map (F1 to F8, Backspace, Tab = TAB RIGHT,
        // Ctrl+Tab = TAB) never showed here.
        var appGrid = this.FindControl<Grid>("ApplicationKeysGrid");
        if (appGrid != null)
        {
            FillGrid(appGrid, TdvBindingRows());
        }

        // Editing tab: every plain PC key that reaches a TDV key through the VK codes in the registry.
        var editGrid = this.FindControl<Grid>("EditingKeysGrid");
        if (editGrid != null)
        {
            var rows = new List<(string key, string seq, string desc)>();
            var keys = TDV2200KeyRegistry.AllKeys;
            var grids = new List<string>(keys.Keys);
            for (int i = 0; i < grids.Count; i++)
            {
                var def = keys[grids[i]];
                if (def.VirtualKeyCode == 0) continue;
                if ((def.Flags & TDVKeyFlags.IsProgrammable) != 0) continue;
                // Only the key the VK actually resolves to (registration is first-wins).
                if (TDV2200KeyRegistry.GetGridForVK(def.VirtualKeyCode) != grids[i]) continue;
                // A PC key with a binding of its own presses the bound key instead (Tab is TAB
                // RIGHT, not TAB); the Application tab lists it.
                if (TDVKeyBindingConfiguration.Instance.TryGetTarget(def.VirtualKeyCode, KeyModifiers.None, out _)) continue;
                var seq = TDV2200KeyRegistry.GetSequence(grids[i], true, false);
                if (string.IsNullOrEmpty(seq)) continue; // plain character keys type their own text
                rows.Add((TDVKeyBindingConfiguration.GetVKCodeName(def.VirtualKeyCode),
                    ToVisible(seq), DescribeKey(grids[i], def)));
            }
            rows.Sort(static (a, b) => string.CompareOrdinal(a.desc, b.desc));
            FillGrid(editGrid, rows);
        }

        // PUSH tab: the programmable keys and every Alt combination that reaches them.
        var pushGrid = this.FindControl<Grid>("PushKeysGrid");
        if (pushGrid != null)
        {
            var rows = new List<(string key, string seq, string desc)>();
            for (int n = 1; n <= 8; n++)
            {
                var grid = "G" + n;
                var stored = TDVPushKeyConfiguration.Instance.GetKeyString(grid, false);
                rows.Add(($"Alt+{n} / Alt+F{n}",
                    string.IsNullOrEmpty(stored) ? "(not programmed)" : ToVisible(stored),
                    $"PUSH {n} (P{n}, {grid}) - the string stored on the key"));
            }
            for (int n = 1; n <= 8; n++)
            {
                var grid = "G" + n;
                var stored = TDVPushKeyConfiguration.Instance.GetKeyString(grid, true);
                rows.Add(($"Alt+Shift+F{n}",
                    string.IsNullOrEmpty(stored) ? "(not programmed)" : ToVisible(stored),
                    $"PUSH {n + 8} (P{n + 8}, shifted {grid})"));
            }
            FillGrid(pushGrid, rows);
        }

        // Navigation tab: the fixed keys that send one C0 byte in every mode.
        var navGrid = this.FindControl<Grid>("NavigationKeysGrid");
        if (navGrid != null)
        {
            var rows = new List<(string key, string seq, string desc)>();
            var keys = TDV2200KeyRegistry.AllKeys;
            var grids = new List<string>(keys.Keys);
            for (int i = 0; i < grids.Count; i++)
            {
                var def = keys[grids[i]];
                if ((def.Flags & TDVKeyFlags.AlwaysSameCode) == 0) continue;
                var seq = TDV2200KeyRegistry.GetSequence(grids[i], true, false);
                if (string.IsNullOrEmpty(seq)) continue;
                var pcKey = def.VirtualKeyCode == 0
                    ? "(virtual keyboard only)"
                    : TDVKeyBindingConfiguration.GetVKCodeName(def.VirtualKeyCode);
                rows.Add((pcKey, ToVisible(seq), DescribeKey(grids[i], def) + " - same byte in both modes"));
            }
            rows.Sort(static (a, b) => string.CompareOrdinal(a.desc, b.desc));
            FillGrid(navGrid, rows);
        }
    }

    // The Sequence text of a key that only types its own character.
    private const string TypesItsCharacter = "(types its character)";

    /// <summary>
    /// One row per key binding in force now (PUSH keys left out of these, the PUSH tab has them):
    /// the PC key, what the bound TDV key sends with Extended Control on, and the TDV key. Then one
    /// row for every other key of the shared PC key map, so every key the map gives has a line.
    /// </summary>
    /// <returns>
    /// The rows, sorted by the PC key's name, with the keys that only type their character last.
    /// </returns>
    internal static List<(string key, string seq, string desc)> TdvBindingRows()
    {
        var rows = new List<(string key, string seq, string desc)>();
        var bindings = TDVKeyBindingConfiguration.Instance.GetAllBindings();
        for (int i = 0; i < bindings.Count; i++)
        {
            var source = bindings[i].Key;
            var target = bindings[i].Value;
            if (!TDV2200KeyRegistry.TryGetKey(target.GridPosition, out var def)) continue;
            if ((def.Flags & TDVKeyFlags.IsProgrammable) != 0) continue;
            var seq = TDV2200KeyRegistry.GetSequence(target.GridPosition, true, false, target.Shifted);
            var desc = DescribeKey(target.GridPosition, def) + (target.Shifted ? ", shifted" : string.Empty);
            rows.Add((TDVKeyBindingConfiguration.GetBindingLabel(source), ToVisible(seq), desc));
        }

        // Then every other key of the shared PC key map (the same map in ndterm, the RetroCore
        // TDV 2200 and here): letters, digits, the number pad, Caps Lock, Pause, the Windows key,
        // Ctrl+F11 for HJELP and the PUSH keys. Until 17 December 2026 only the bound keys were
        // listed, so about 80 keys of the map had no line in this window. The bytes are asked of
        // the mapper a real key press uses (Ronny: "help text for keys auto generated").
        var mapper = new TDV2200KeyboardMapper();
        for (int k = 0; k < Tdv2200PcKeyMapEntries.Count; k++)
        {
            Tdv2200PcKeyMapEntries.Get(k, out int vk, out var mods, out string grid, out bool withCtrl);
            string label = TDVKeyBindingConfiguration.GetBindingLabel(vk, mods);
            bool listed = false;
            for (int i = 0; i < rows.Count && !listed; i++)
            {
                listed = rows[i].key == label;
            }

            if (listed || !TDV2200KeyRegistry.TryGetKey(grid, out var def)) continue;

            string seq;
            if ((def.Flags & TDVKeyFlags.IsProgrammable) != 0)
            {
                seq = "(its stored string, see PUSH)";
            }
            else
            {
                string? sent = mapper.MapKey(vk, mods, TerminalModes.None);
                // Nothing from the mapper: a character key types its text, any other key (CAPS,
                // LOCK, LOKAL, FUNK) acts in the terminal and sends no byte of its own.
                seq = sent != null ? ToVisible(sent)
                    : label.Length == 1 || label.StartsWith("Num", StringComparison.Ordinal) ? TypesItsCharacter
                    : "(nothing; acts in the terminal)";
            }

            rows.Add((label, seq, DescribeKey(grid, def) + (withCtrl ? ", with Ctrl" : string.Empty)));
        }

        // The keys that only type their character go last, so Backspace, Tab, Ctrl+F11 and the
        // other keys worth looking up come first.
        rows.Sort(static (a, b) =>
        {
            bool aTypes = a.seq == TypesItsCharacter, bTypes = b.seq == TypesItsCharacter;
            if (aTypes != bTypes) return aTypes ? 1 : -1;
            return string.CompareOrdinal(a.key, b.key);
        });
        return rows;
    }

    /// <summary>
    /// Builds the three-column layout and adds a header plus one row per entry.
    /// </summary>
    /// <param name="grid">
    /// The empty grid from the window's XAML.
    /// </param>
    /// <param name="rows">
    /// One entry per row: the PC key, the bytes it sends, and what the key is.
    /// </param>
    private void FillGrid(Grid grid, List<(string key, string seq, string desc)> rows)
    {
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); // Header
        for (int i = 0; i < rows.Count; i++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(150)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(150)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));

        AddKeyHeader(grid, 0);
        for (int i = 0; i < rows.Count; i++)
        {
            AddKeyRow(grid, i + 1, rows[i].key, rows[i].seq, rows[i].desc);
        }
    }

    /// <summary>
    /// Names a TDV key by its registry name and grid position, for example "HJELP (G53)".
    /// </summary>
    /// <remarks>
    /// The same words the virtual keyboard and the binding popup use.
    /// </remarks>
    /// <param name="grid">
    /// The grid position, for example G53.
    /// </param>
    /// <param name="def">
    /// The registry entry for that position.
    /// </param>
    /// <returns>
    /// The name followed by the grid position in brackets.
    /// </returns>
    private static string DescribeKey(string grid, TDVKeyDefinition def)
    {
        return $"{def.Name} ({grid})";
    }

    /// <summary>
    /// Renders a sequence the way the manuals print it: ESC and other control bytes by name,
    /// printable text as it is.
    /// </summary>
    /// <param name="seq">
    /// The bytes a key sends, or null when it sends nothing.
    /// </param>
    /// <returns>
    /// Readable text such as "ESC [28_" or "0x06", or "(none)" for an empty sequence.
    /// </returns>
    private static string ToVisible(string? seq)
    {
        if (string.IsNullOrEmpty(seq)) return "(none)";
        var sb = new StringBuilder(seq.Length * 3);
        for (int i = 0; i < seq.Length; i++)
        {
            char c = seq[i];
            if (c == 0x1B) sb.Append("ESC ");
            else if (c == 0x9B) sb.Append("CSI ");
            else if (c == 0x8F) sb.Append("SS3 ");
            else if (c < 0x20) sb.Append("0x").Append(((int)c).ToString("X2")).Append(' ');
            else if (c == 0x7F) sb.Append("DEL ");
            else sb.Append(c);
        }
        return sb.ToString().TrimEnd();
    }


    /// <summary>
    /// The page for a VT, ANSI, xterm or other terminal whose keys go through the keyboard mapper:
    /// every PC key and modifier combination the terminal window hands to the mapper, with what it
    /// sends now.
    /// </summary>
    /// <remarks>
    /// Until 28 November 2026 this page was ten rows typed in by hand (Home said ESC[1~ where the
    /// mapper sends ESC[H). It is now asked of the same code a real key press runs.
    /// </remarks>
    /// <param name="emulator">
    /// The tab's emulator; its live modes decide the bytes.
    /// </param>
    private void PopulateMapperKeys(TerminalEmulatorBase emulator)
    {
        var rows = MapperKeyRows(emulator);
        var subtitle = this.FindControl<TextBlock>("SubtitleText");
        if (subtitle != null)
        {
            subtitle.Text = "What each PC key sends on this " + emulator.Profile.Name + " tab, in its current modes";
        }

        var heading = this.FindControl<TextBlock>("NavigationHeading");
        if (heading != null)
        {
            heading.Text = "Letters, digits and symbols type themselves. Backspace and Delete can be changed per connection.";
        }

        var grid = this.FindControl<Grid>("NavigationKeysGrid");
        if (grid != null)
        {
            FillGrid(grid, rows);
        }

        ShowOnlyNavigationTab(emulator.Profile.Name);
    }

    // The modifier combinations the page tries, in the order rows are listed.
    private static readonly Avalonia.Input.KeyModifiers[] PageModifiers =
    {
        Avalonia.Input.KeyModifiers.None,
        Avalonia.Input.KeyModifiers.Shift,
        Avalonia.Input.KeyModifiers.Alt,
        Avalonia.Input.KeyModifiers.Alt | Avalonia.Input.KeyModifiers.Shift,
        Avalonia.Input.KeyModifiers.Control,
        Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Shift,
        Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Alt,
        Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Alt | Avalonia.Input.KeyModifiers.Shift,
    };

    /// <summary>
    /// The rows of the mapper page: every PC key and modifier that the terminal window hands to the
    /// mapper (AvaloniaKeyHelper.RoutesToMapper), with what VtNamedKeys.Encode - the one press
    /// path, DECUDK first and then the mapper with the emulator's live modes - sends for it. For
    /// tests as well as for the window.
    /// </summary>
    /// <param name="emulator">
    /// The emulator whose keys to list.
    /// </param>
    /// <returns>
    /// One row per key combination that sends something: the key as Avalonia names it, its label,
    /// the modifiers, the text it sends, and the visible form.
    /// </returns>
    internal static List<(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods, string label, string text)> MapperKeyPresses(TerminalEmulatorBase emulator)
    {
        var rows = new List<(Avalonia.Input.Key key, Avalonia.Input.KeyModifiers mods, string label, string text)>();
        var mapper = KeyboardMapperFactory.CreateMapperForLayout(emulator.Profile.KeyboardLayout);
        if (mapper == null)
        {
            return rows;
        }

        bool applicationKeypad = emulator.GetActiveModes().HasFlag(TerminalModes.ApplicationKeypad);
        var values = (Avalonia.Input.Key[])Enum.GetValues(typeof(Avalonia.Input.Key));
        var seenValue = new HashSet<int>();
        var keys = new List<Avalonia.Input.Key>();
        for (int i = 0; i < values.Length; i++)
        {
            // Avalonia has two names for some keys (Return and Enter); list each key once.
            if (seenValue.Add((int)values[i]))
            {
                keys.Add(values[i]);
            }
        }

        for (int m = 0; m < PageModifiers.Length; m++)
        {
            var avMods = PageModifiers[m];
            var coreMods = RetroTerm.Desktop.Helpers.AvaloniaKeyHelper.ConvertModifiers(avMods);
            for (int k = 0; k < keys.Count; k++)
            {
                var key = keys[k];
                if (!RetroTerm.Desktop.Helpers.AvaloniaKeyHelper.RoutesToMapper(key, avMods, applicationKeypad))
                {
                    continue;
                }

                int vk = RetroTerm.Desktop.Helpers.AvaloniaKeyHelper.ToVKCodeForMapper(key);
                if (vk <= 0)
                {
                    continue;
                }

                string? text = VtNamedKeys.Encode(emulator, mapper, vk, coreMods);
                if (string.IsNullOrEmpty(text))
                {
                    continue;
                }

                rows.Add((key, avMods, ModifierLabel(avMods) + PcKeyLabel(key.ToString()), text));
            }
        }

        return rows;
    }

    /// <summary>
    /// The rows of the mapper page as the window shows them.
    /// </summary>
    /// <param name="emulator">
    /// The emulator whose keys to list.
    /// </param>
    /// <returns>
    /// One row per key: the PC key, the visible sequence and what kind of thing it sends.
    /// </returns>
    internal static List<(string key, string seq, string desc)> MapperKeyRows(TerminalEmulatorBase emulator)
    {
        var presses = MapperKeyPresses(emulator);
        var rows = new List<(string key, string seq, string desc)>(presses.Count);
        for (int i = 0; i < presses.Count; i++)
        {
            rows.Add((presses[i].label, ToVisible(presses[i].text), DescribeSequence(presses[i].text)));
        }

        return rows;
    }

    // "Ctrl+Alt+Shift+" and so on.
    private static string ModifierLabel(Avalonia.Input.KeyModifiers mods)
    {
        var sb = new StringBuilder();
        if (mods.HasFlag(Avalonia.Input.KeyModifiers.Control)) sb.Append("Ctrl+");
        if (mods.HasFlag(Avalonia.Input.KeyModifiers.Alt)) sb.Append("Alt+");
        if (mods.HasFlag(Avalonia.Input.KeyModifiers.Shift)) sb.Append("Shift+");
        return sb.ToString();
    }

    // What kind of thing a key sends, in words.
    private static string DescribeSequence(string text)
    {
        if (text.Length == 1 && text[0] == 0x1B)
        {
            return "Escape";
        }

        if (text.Length == 1 && text[0] < 0x20)
        {
            return "Control character " + ((int)text[0]).ToString("X2");
        }

        if (text[0] == (char)0x9B || text[0] == (char)0x8F)
        {
            return "Control sequence, 8-bit form (the host turned 8-bit controls on)";
        }

        return text[0] == 0x1B ? "Escape sequence" : "Text";
    }

    /// <summary>
    /// The 3270 page: every PC key that presses a 3270 key, read from the emulator's own mapping
    /// (Ibm3270Emulator.PcKeyToName) by trying every key Avalonia can report, alone, with Shift and
    /// with Alt, and with Ctrl+Shift. So the page can only say what the keyboard really does, and a key added to the
    /// mapping appears here the day it is added.
    /// </summary>
    private void Populate3270Keys()
    {
        var rows = Ibm3270KeyRows();
        var subtitle = this.FindControl<TextBlock>("SubtitleText");
        if (subtitle != null)
        {
            subtitle.Text = "The PC keys that press IBM 3270 keys";
        }

        var heading = this.FindControl<TextBlock>("NavigationHeading");
        if (heading != null)
        {
            heading.Text = "A key that sends to the host locks the keyboard until the host answers";
        }

        var grid = this.FindControl<Grid>("NavigationKeysGrid");
        if (grid != null)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int i = 0; i < rows.Count; i++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(150)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(150)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
            AddKeyHeader(grid, 0, "3270 key");
            for (int i = 0; i < rows.Count; i++)
            {
                AddKeyRow(grid, i + 1, rows[i].PcKey, rows[i].Key3270, rows[i].Description);
            }
        }

        // Only the one tab means anything on a 3270: the other three are TDV keys and PUSH keys.
        ShowOnlyNavigationTab("IBM 3270");
    }

    /// <summary>
    /// The rows of the 3270 page, in the order of the emulator's key names (Enter first, PF keys
    /// last). For tests as well as for the window.
    /// </summary>
    /// <returns>
    /// One row per PC key combination that presses a 3270 key.
    /// </returns>
    internal static List<(string PcKey, string Key3270, string Description)> Ibm3270KeyRows()
    {
        string[] pcKeys = Enum.GetNames(typeof(Avalonia.Input.Key));
        var found = new List<(string PcKey, string Key3270, string Description)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var order = RetroTerm.Ibm3270.Ibm3270Emulator.AllKeyNamesForReference;
        for (int k = 0; k < order.Count; k++)
        {
            for (int i = 0; i < pcKeys.Length; i++)
            {
                // Alone, Shift, Alt, and Ctrl+Shift (the partition keys).
                for (int m = 0; m < 4; m++)
                {
                    bool control = m == 3;
                    bool shift = m == 1 || control;
                    bool alt = m == 2;
                    if (RetroTerm.Ibm3270.Ibm3270Emulator.PcKeyToName(pcKeys[i], shift, control, alt) != order[k])
                    {
                        continue;
                    }

                    // Shift that changes nothing (Shift+Enter is Enter) is not a key of its own.
                    if (shift && !control && RetroTerm.Ibm3270.Ibm3270Emulator.PcKeyToName(pcKeys[i], false, false, false) == order[k])
                    {
                        continue;
                    }

                    string pc = (control ? "Ctrl+Shift+" : shift ? "Shift+" : alt ? "Alt+" : string.Empty) + PcKeyLabel(pcKeys[i]);
                    if (!seen.Add(pc))
                    {
                        continue;
                    }

                    // Pressed on a throwaway emulator that is connected to nothing, so the page asks
                    // the same code a real press runs whether the key is built, rather than keeping its own
                    // list. Since Backspace was built (23 November 2026) no key answers not built.
                    var probe = new RetroTerm.Ibm3270.Ibm3270Emulator();
                    bool built = probe.PressNamedKey(order[k], out _) != NamedKeyResult.NotBuilt;
                    found.Add((pc, order[k], !built
                        ? "Not built yet: does nothing"
                        : RetroTerm.Ibm3270.Ibm3270Emulator.IsAttentionKey(order[k])
                            ? "Sends to the host"
                            : "Local: changes the screen, sends nothing"));
                }
            }
        }

        return found;
    }

    // How a PC key is written on the page: Avalonia's D1 is the 1 key, Back is Backspace, Return
    // and Enter are the same key.
    private static string PcKeyLabel(string avaloniaName) => avaloniaName switch
    {
        "Back" => "Backspace",
        "Return" => "Enter",
        _ when avaloniaName.Length == 2 && avaloniaName[0] == 'D' && char.IsDigit(avaloniaName[1]) => avaloniaName.Substring(1),
        _ => avaloniaName,
    };

    private void AddKeyHeader(Grid grid, int row)
    {
        AddKeyHeader(grid, row, "Sequence");
    }

    private void AddKeyHeader(Grid grid, int row, string secondColumn)
    {
        var keyHeader = new TextBlock
        {
            Text = "Key",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        // Theme colour, looked up live so it follows a theme change.
        keyHeader.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("PrimaryTextBrush"));
        Grid.SetRow(keyHeader, row);
        Grid.SetColumn(keyHeader, 0);
        grid.Children.Add(keyHeader);

        var seqHeader = new TextBlock
        {
            Text = secondColumn,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        // Theme colour, looked up live so it follows a theme change.
        seqHeader.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("PrimaryTextBrush"));
        Grid.SetRow(seqHeader, row);
        Grid.SetColumn(seqHeader, 1);
        grid.Children.Add(seqHeader);

        var descHeader = new TextBlock
        {
            Text = "Description",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        // Theme colour, looked up live so it follows a theme change.
        descHeader.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("PrimaryTextBrush"));
        Grid.SetRow(descHeader, row);
        Grid.SetColumn(descHeader, 2);
        grid.Children.Add(descHeader);
    }

    private void AddKeyRow(Grid grid, int row, string keyName, string sequence, string description)
    {
        var keyText = new TextBlock
        {
            Text = keyName,
            FontFamily = new FontFamily("Consolas,Courier New"),
            Margin = new Thickness(0, 0, 0, 8)
        };
        // Theme colour, looked up live so it follows a theme change.
        keyText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("CodeKeywordBrush"));
        Grid.SetRow(keyText, row);
        Grid.SetColumn(keyText, 0);
        grid.Children.Add(keyText);

        var seqText = new TextBlock
        {
            Text = sequence,
            FontFamily = new FontFamily("Consolas,Courier New"),
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 8)
        };
        // Theme colour, looked up live so it follows a theme change.
        seqText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("CodeStringBrush"));
        Grid.SetRow(seqText, row);
        Grid.SetColumn(seqText, 1);
        grid.Children.Add(seqText);

        var descText = new TextBlock
        {
            Text = description,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        // Theme colour, looked up live so it follows a theme change.
        descText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("SecondaryTextBrush"));
        Grid.SetRow(descText, row);
        Grid.SetColumn(descText, 2);
        grid.Children.Add(descText);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
