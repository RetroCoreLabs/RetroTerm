//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// Keyboard > Key Reference follows the terminal of the tab in front: a VT tab lists what its
    /// keys really send, a 3270 tab its 3270 keys, a TDV tab the TDV registry (Ronny, 28 November
    /// 2026). The VT list is checked against real key presses on a real terminal canvas, so the
    /// window cannot list a key that sends something else, and cannot miss one that sends anything.
    /// </summary>
    [Collection("Avalonia")]
    public class KeyReferenceFollowsTheTerminalTests
    {
        private const char Esc = (char)0x1B;

        // Every modifier combination a person can hold with one key, wider than the page tries, so
        // a combination the page leaves out but the canvas sends for shows up as missing.
        private static readonly KeyModifiers[] AllModifiers =
        {
            KeyModifiers.None,
            KeyModifiers.Shift,
            KeyModifiers.Alt,
            KeyModifiers.Alt | KeyModifiers.Shift,
            KeyModifiers.Control,
            KeyModifiers.Control | KeyModifiers.Shift,
            KeyModifiers.Control | KeyModifiers.Alt,
            KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift,
        };

        // One key-down on a real canvas showing this emulator. What the canvas handed on, or null.
        private static string? Press(TerminalEmulatorBase emulator, Key key, KeyModifiers mods)
        {
            var canvas = new TerminalCanvas();
            canvas.SetEmulator(emulator);
            string? sent = null;
            canvas.InputReceived += text => sent = (sent ?? string.Empty) + text;
            canvas.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = key,
                KeyModifiers = mods,
            });
            return sent;
        }

        private static void CheckListEqualsRealPresses(string type, string setup)
        {
            var emulator = EmulatorFactory.CreateEmulator(type, 80, 24, 100);
            emulator.ProcessData(Encoding.ASCII.GetBytes(setup));

            var listed = KeyboardReferenceWindow.MapperKeyPresses(emulator);
            Assert.True(listed.Count > 40, type + ": only " + listed.Count + " rows");

            var failures = new StringBuilder();
            var byPress = new Dictionary<(int, KeyModifiers), string>();
            for (int i = 0; i < listed.Count; i++)
            {
                byPress[((int)listed[i].key, listed[i].mods)] = listed[i].text;
                string? pressed = Press(emulator, listed[i].key, listed[i].mods);
                if (pressed != listed[i].text)
                {
                    failures.Append(listed[i].label).Append(": the page says ").Append(Visible(listed[i].text))
                        .Append(", the key sends ").Append(Visible(pressed)).Append('\n');
                }
            }

            // And the other way round: every key the canvas sends something for is on the page.
            // Plain and Shift letters, digits and symbols type through the text path, which a
            // key-down does not use, so the canvas hands on nothing for them here.
            var values = (Key[])System.Enum.GetValues(typeof(Key));
            var seen = new HashSet<int>();
            for (int k = 0; k < values.Length; k++)
            {
                if (!seen.Add((int)values[k]))
                {
                    continue;
                }

                for (int m = 0; m < AllModifiers.Length; m++)
                {
                    string? pressed = Press(emulator, values[k], AllModifiers[m]);
                    if (pressed == null)
                    {
                        continue;
                    }

                    if (!byPress.TryGetValue(((int)values[k], AllModifiers[m]), out var text) || text != pressed)
                    {
                        failures.Append(AllModifiers[m]).Append('+').Append(values[k]).Append(" sends ")
                            .Append(Visible(pressed)).Append(" but the page does not list it\n");
                    }
                }
            }

            Assert.True(failures.Length == 0, type + " " + Visible(setup) + "\n" + failures);
        }

        private static string Visible(string? s)
        {
            if (s == null)
            {
                return "nothing";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                sb.Append(((int)s[i]).ToString("X2", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
            }

            return sb.ToString().TrimEnd();
        }

        [AvaloniaFact]
        public void TheVtPageListsExactlyWhatTheKeysSendInEveryKeyMode()
        {
            // Factory modes; then cursor keys and keypad in application mode with 8-bit controls
            // (DECCKM CSI ? 1 h, DECKPAM ESC =, S8C1T ESC SP G).
            CheckListEqualsRealPresses("VT340", string.Empty);
            CheckListEqualsRealPresses("VT340", Esc + "[?1h" + Esc + "=" + Esc + " G");
            CheckListEqualsRealPresses("VT100", string.Empty);
            CheckListEqualsRealPresses("VT220", string.Empty);
        }

        [AvaloniaFact]
        public void TheVtPageShowsUpArrowAsCsiOnceTheHostAsksForEightBitControls()
        {
            var emulator = EmulatorFactory.CreateEmulator("VT340", 80, 24, 100);
            emulator.ProcessData(Encoding.ASCII.GetBytes(Esc + " G"));

            var rows = KeyboardReferenceWindow.MapperKeyRows(emulator);
            string? up = null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].key == "Up")
                {
                    up = rows[i].seq;
                }
            }

            Assert.Equal("CSI A", up);
        }

        private static (int shown, string? header) VisibleTabs(Window window)
        {
            var all = new List<ILogical>(window.GetLogicalDescendants());
            int shown = 0;
            string? header = null;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is TabItem tab && tab.IsVisible)
                {
                    shown++;
                    header = tab.Header as string;
                }
            }

            return (shown, header);
        }

        private static void SavePng(Window window, string name)
        {
            using var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
            string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(KeyReferenceFollowsTheTerminalTests).Assembly.Location)!,
                "..", "..", "..", "Avalonia", "images", "rendered");
            System.IO.Directory.CreateDirectory(folder);
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, name));
            frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }

        [AvaloniaFact]
        public void SwitchingTabsRebuildsThePageForTheNewTerminal()
        {
            var vt = EmulatorFactory.CreateEmulator("VT220", 80, 24, 100);
            var window = new KeyboardReferenceWindow(vt, "VT220");
            window.Show();

            Assert.Equal("MAPPER", window.Family);
            var (shown, header) = VisibleTabs(window);
            Assert.Equal(1, shown);
            Assert.Equal("VT220", header);

            // The grid holds a header row and one row per listed key, three cells each.
            var grid = window.FindControl<Grid>("NavigationKeysGrid")!;
            int rows = KeyboardReferenceWindow.MapperKeyRows(vt).Count;
            Assert.Equal(rows + 1, grid.RowDefinitions.Count);
            Assert.Equal((rows + 1) * 3, grid.Children.Count);
            SavePng(window, "keyreference-vt220.png");

            // To a 3270 tab.
            window.ShowFor(new Ibm3270Emulator(), "IBM-3278-2");
            Assert.Equal("IBM3270", window.Family);
            (shown, header) = VisibleTabs(window);
            Assert.Equal(1, shown);
            Assert.Equal("IBM 3270", header);
            Assert.Equal(KeyboardReferenceWindow.Ibm3270KeyRows().Count + 1, grid.RowDefinitions.Count);

            // To a TDV tab: all four tabs come back, with their own headers.
            window.ShowFor(EmulatorFactory.CreateEmulator("TDV2200", 80, 25, 100), "TDV2200");
            Assert.Equal("TDV", window.Family);
            (shown, _) = VisibleTabs(window);
            Assert.Equal(4, shown);
            Assert.Equal("Navigation", window.FindControl<TabItem>("NavigationTab")!.Header as string);
            SavePng(window, "keyreference-tdv-after-switch.png");

            window.Close();
        }
    }
}
