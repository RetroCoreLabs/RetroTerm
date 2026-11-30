//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The 3270 key maps (Ronny, 30 November 2026): the built-in maps, the one key table they
    /// share with the on-screen keyboard and SENDKEY, conflicts and RetroTerm's own keys refused,
    /// the user's maps as readable JSON files with hand-edit mistakes reported by name, and the
    /// map a connection chooses reaching the tab. Every store is in a folder of its own under
    /// %TEMP%, never the real %APPDATA%.
    /// </summary>
    public sealed class Ibm3270KeyMapTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "RetroTermKeyMaps-" + Guid.NewGuid().ToString("N"));

        private static readonly byte[] Screen =
        {
            RetroIO.Protocols.Tn3270.Command3270.EraseWrite, 0x02,
            RetroIO.Protocols.Tn3270.Order3270.StartField, 0x40,
            RetroIO.Protocols.Tn3270.Order3270.InsertCursor,
        };

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private Ibm3270KeyMapStore NewStore() => new(_dir);

        [Fact]
        public void ShiftEnterPressesNewLineInTheDefaultMap()
        {
            // Ronny, 30 November 2026: Shift+Enter is New Line, as x3270's base keymap has it
            // (fb-x3270, "Shift<Key>Return: Newline()"). Until then it fell back to Enter under
            // the Shift rule and sent the screen. Enter alone still sends.
            Ibm3270KeyMap map = Ibm3270KeyMaps.RetroTermDefault;
            Assert.Equal("NEWLINE", map.Resolve("Enter", true, false, false));
            Assert.Equal("NEWLINE", map.Resolve("Return", true, false, false));
            Assert.Equal("ENTER", map.Resolve("Enter", false, false, false));
            Assert.Equal("ENTER", map.Resolve("Return", false, false, false));
        }

        [Fact]
        public void TheDefaultMapGivesNoKeyToEraseInputOrCursorSelect()
        {
            // x3270, wc3270 and c3270 bind neither in their default keymaps (fb-x3270 base and
            // base.3270, Common/fb-c3270 keymap.base and keymap.base.3270), so RetroTerm invents
            // none: they stay on the special keys bar, the on-screen keyboards and SENDKEY.
            Ibm3270KeyMap map = Ibm3270KeyMaps.RetroTermDefault;
            for (int i = 0; i < map.Bindings.Count; i++)
            {
                Assert.NotEqual("ERASEINPUT", map.Bindings[i].Key3270);
                Assert.NotEqual("CURSORSELECT", map.Bindings[i].Key3270);
            }
        }

        [Fact]
        public void TheDefaultMapGivesTheKeysRetroTermAlwaysGave()
        {
            // The table PcKeyToName held before maps existed, including the Shift rule.
            Ibm3270KeyMap map = Ibm3270KeyMaps.RetroTermDefault;
            Assert.Equal("PF1", map.Resolve("F1", false, false, false));
            Assert.Equal("PF13", map.Resolve("F1", true, false, false));
            Assert.Equal("ENTER", map.Resolve("Return", false, false, false));
            Assert.Equal("PF7", map.Resolve("PageUp", false, false, false));
            Assert.Equal("SCROLLDOWN", map.Resolve("PageUp", true, true, false));
            Assert.Equal("JUMP", map.Resolve("Right", true, true, false));
            Assert.Null(map.Resolve("Right", false, true, false));
            Assert.Equal("BACKTAB", map.Resolve("Tab", true, false, false));
            Assert.Equal("CLEAR", map.Resolve("C", true, false, true));      // Alt+Shift+C is Alt+C
            Assert.Equal("ALTCURSOR", map.Resolve("B", true, false, true));
            Assert.Equal("CURSORBLINK", map.Resolve("B", false, false, true));
            Assert.Equal("HOME", map.Resolve("Home", true, false, false));
            Assert.Null(map.Resolve("Escape", false, false, false));
            Assert.Null(map.Resolve("C", false, true, false));
            Assert.Null(map.Resolve("C", true, true, false));
        }

        [Fact]
        public void TheWc3270StyleMapIsWhatTheWc3270SourceSays()
        {
            // Common/fb-c3270 keymap.base / keymap.base.3270 for _WIN32, and wc3270/screen.c.
            Ibm3270KeyMap map = Ibm3270KeyMaps.Wc3270Style;
            Assert.Equal("END", map.Resolve("End", false, false, false));          // <Key>END: FieldEnd()
            Assert.Equal("ERASEEOF", map.Resolve("End", true, false, false));      // Shift <Key>END: EraseEOF()
            Assert.Equal("ATTN", map.Resolve("A", false, true, false));            // Ctrl <Key>a: Attn()
            Assert.Equal("RESET", map.Resolve("R", false, true, false));           // Ctrl <Key>r: Reset()
            Assert.Equal("ENTER", map.Resolve("M", false, true, false));           // Ctrl <Key>m: Enter()
            Assert.Equal("PF24", map.Resolve("F24", false, false, false));         // VK_F1 to VK_F24
            Assert.Equal("PF13", map.Resolve("F1", true, false, false));           // Shift <Key>F1: PF(13)

            // Escape is wc3270's own prompt and PageUp/PageDown scroll its window: no 3270 key.
            Assert.Null(map.Resolve("Escape", false, false, false));
            Assert.Null(map.Resolve("PageUp", false, false, false));
        }

        [Fact]
        public void EveryMapNamesOnlyKeysTheTerminalKnowsAndTheOnScreenKeyboardAgrees()
        {
            // The one key table: what a map presses, what SENDKEY / MCP accept and what the
            // on-screen keyboard sends are all names in Ibm3270KeyNames.
            var emulator = new Ibm3270Emulator();
            Assert.Same(Ibm3270KeyNames.All, emulator.KeyNames);
            IReadOnlyList<Ibm3270KeyMap> maps = Ibm3270KeyMaps.BuiltIn;
            for (int m = 0; m < maps.Count; m++)
            {
                for (int i = 0; i < maps[m].Bindings.Count; i++)
                {
                    string name = maps[m].Bindings[i].Key3270;
                    Assert.True(Ibm3270KeyNames.TryFind(name, out _), maps[m].Name + " presses unknown " + name);
                    Assert.NotEqual(RetroTerm.Core.Terminal.Input.NamedKeyResult.UnknownName, emulator.PressNamedKey(name, out _));
                    Assert.False(Ibm3270KeyMaps.IsReserved(maps[m].Bindings[i].Chord, out _), maps[m].Name + " takes " + maps[m].Bindings[i].Chord);
                }
            }

            IReadOnlyList<KeyboardDescription> keyboards = emulator.OnScreenKeyboards;
            for (int k = 0; k < keyboards.Count; k++)
            {
                List<string> names = KeyNamesOf(keyboards[k]);
                for (int i = 0; i < names.Count; i++)
                {
                    Assert.True(Ibm3270KeyNames.TryFind(names[i], out _), keyboards[k].Name + " sends " + names[i]);
                }
            }
        }

        [Fact]
        public void EveryPcKeyNameIsARealAvaloniaKey()
        {
            IReadOnlyList<string> names = PcKeyChord.KeyNames;
            for (int i = 0; i < names.Count; i++)
            {
                Assert.True(Enum.TryParse(names[i], out global::Avalonia.Input.Key _), names[i]);
            }
        }

        [Fact]
        public void AChordReadsAndWritesAsPlainText()
        {
            Assert.True(PcKeyChord.TryParse("shift+ctrl+pgup", out PcKeyChord chord, out _));
            Assert.Equal("Ctrl+Shift+PageUp", chord.ToString());
            Assert.True(PcKeyChord.TryParse("Alt+1", out chord, out _));
            Assert.Equal("D1", chord.Key);
            Assert.Equal("Alt+1", chord.ToString());
            Assert.False(PcKeyChord.TryParse("Hyper+X", out _, out string? error));
            Assert.Contains("Hyper", error, StringComparison.Ordinal);
            Assert.False(PcKeyChord.TryParse("Ctrl+Banana", out _, out error));
            Assert.Contains("Banana", error, StringComparison.Ordinal);
        }

        [Fact]
        public void AConflictIsRefusedNamingTheOtherKey()
        {
            var store = NewStore();
            Ibm3270KeyMap? mine = store.TryCopy(Ibm3270KeyMaps.RetroTermDefault, "Mine", out string? error);
            Assert.True(mine != null, error);
            Assert.Null(store.TryBind(mine!, "PF1", new PcKeyChord("F5", false, false, false), out error));
            Assert.Contains("PF5", error, StringComparison.Ordinal);
            Assert.Contains("only one 3270 key", error, StringComparison.Ordinal);
            Assert.Equal("PF5", store.Find("Mine")!.Lookup(new PcKeyChord("F5", false, false, false)));
        }

        [Fact]
        public void RetroTermsOwnKeysAreRefused()
        {
            var store = NewStore();
            Ibm3270KeyMap mine = store.TryCopy(Ibm3270KeyMaps.RetroTermDefault, "Mine", out _)!;
            string[] reserved = { "Ctrl+Shift+C", "Ctrl+Shift+V", "Ctrl+Shift+A", "Ctrl+Shift+F", "Ctrl+Shift+N", "Ctrl+Shift+Tab",
                "Ctrl+Tab", "Ctrl+T", "Ctrl+W", "Ctrl+OemPlus", "Ctrl+Subtract", "Ctrl+0", "Alt+F4", "Alt+Tab" };
            for (int i = 0; i < reserved.Length; i++)
            {
                Assert.True(PcKeyChord.TryParse(reserved[i], out PcKeyChord chord, out _), reserved[i]);
                Assert.Null(store.TryBind(mine, "PF1", chord, out string? error));
                Assert.Contains("RetroTerm's own key", error, StringComparison.Ordinal);
            }
        }

        [Fact]
        public void ATabNeverTakesRetroTermsOwnKeys()
        {
            // Untaken, so the canvas lets them bubble to the window (new tab, close tab, next tab).
            var emulator = new Ibm3270Emulator();
            Assert.False(emulator.HandleKey("T", false, true, false));
            Assert.False(emulator.HandleKey("W", false, true, false));
            Assert.False(emulator.HandleKey("Tab", false, true, false));
            Assert.True(emulator.HandleKey("Q", false, true, false));   // an unused Ctrl key is still taken
        }

        [Fact]
        public void BuiltInMapsCannotBeChanged()
        {
            var store = NewStore();
            Assert.Null(store.TryBind(Ibm3270KeyMaps.RetroTermDefault, "PF1", new PcKeyChord("P", false, false, true), out string? error));
            Assert.Contains("copy it", error, StringComparison.Ordinal);
            Assert.False(store.TryDelete(Ibm3270KeyMaps.Wc3270Style, out _));
            Assert.Null(store.TryCopy(Ibm3270KeyMaps.RetroTermDefault, Ibm3270KeyMaps.Wc3270StyleName, out _));
        }

        [Fact]
        public void AUserMapIsReadableJsonAndReadsBackTheSame()
        {
            var store = NewStore();
            Ibm3270KeyMap mine = store.TryCopy(Ibm3270KeyMaps.Wc3270Style, "Mine", out _)!;
            mine = store.TryBind(mine, "PF3", new PcKeyChord("Escape", false, false, false), out string? error)!;
            Assert.True(mine != null, error);

            string text = File.ReadAllText(store.PathFor("Mine"));
            Assert.Contains("\"name\": \"Mine\"", text, StringComparison.Ordinal);
            Assert.Contains("\"PF3\": [", text, StringComparison.Ordinal);
            Assert.Contains("\"Escape\"", text, StringComparison.Ordinal);
            Assert.Contains("\"Shift+End\"", text, StringComparison.Ordinal);

            var again = new Ibm3270KeyMapStore(_dir);
            Ibm3270KeyMap read = again.Find("Mine")!;
            Assert.Empty(again.Problems);
            Assert.Equal(mine.Bindings.Count, read.Bindings.Count);
            for (int i = 0; i < mine.Bindings.Count; i++)
            {
                Assert.Equal(mine.Lookup(mine.Bindings[i].Chord), read.Lookup(mine.Bindings[i].Chord));
            }
        }

        [Fact]
        public void HandEditedMistakesAreReportedByNameAndTheRestIsUsed()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "hand.json"), """
                {
                  "Name": "Hand made",
                  "keys": {
                    "PF1": [ "F1", "Ctrl+Banana" ],
                    "PF2": [ "F1" ],
                    "FLY": [ "F9" ],
                    "CLEAR": [ "Ctrl+Shift+C", "Pause" ]
                  }
                }
                """);
            File.WriteAllText(Path.Combine(_dir, "broken.json"), "{ not json");

            var store = NewStore();
            Ibm3270KeyMap map = store.Find("Hand made")!;
            Assert.Equal("PF1", map.Lookup(new PcKeyChord("F1", false, false, false)));
            Assert.Equal("CLEAR", map.Lookup(new PcKeyChord("Pause", false, false, false)));
            Assert.Equal(2, map.Bindings.Count);

            string problems = string.Join("\n", store.Problems);
            Assert.Contains("hand.json: PF1: \"Ctrl+Banana\"", problems, StringComparison.Ordinal);
            Assert.Contains("hand.json: PF2: F1 already presses PF1", problems, StringComparison.Ordinal);
            Assert.Contains("hand.json: \"FLY\" is not a 3270 key", problems, StringComparison.Ordinal);
            Assert.Contains("hand.json: CLEAR: Ctrl+Shift+C is RetroTerm's own key (copy)", problems, StringComparison.Ordinal);
            Assert.Contains("broken.json: could not be read", problems, StringComparison.Ordinal);
        }

        [Fact]
        public void TheConnectionsKeyMapRoundTripsThroughItsFile()
        {
            var config = new HostConfiguration { Name = "TK5", Protocol = "TN3270", EmulatorType = "IBM-3278-2", KeyMap = Ibm3270KeyMaps.Wc3270StyleName };
            string json = JsonSerializer.Serialize(config);
            HostConfiguration back = JsonSerializer.Deserialize<HostConfiguration>(json)!;
            Assert.Equal(Ibm3270KeyMaps.Wc3270StyleName, back.KeyMap);
            Assert.Equal(Ibm3270KeyMaps.Wc3270StyleName, back.ToConnectionParameters().KeyMap);
            Assert.Equal(Ibm3270KeyMaps.Wc3270StyleName, back.Clone().KeyMap);
        }

        [Fact]
        public void ConnectTakesTheKeyMapByNameAndRefusesAnUnknownOne()
        {
            var args = new CommandArgs(new Dictionary<string, string> { [Ibm3270KeyMaps.KeyMapArgument] = "x3270 / WC3270 style" });
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out Ibm3270Choices choices));
            Assert.True(choices.KeyMapGiven);
            Assert.Equal(Ibm3270KeyMaps.Wc3270StyleName, choices.KeyMap);

            args = new CommandArgs(new Dictionary<string, string> { [Ibm3270KeyMaps.KeyMapArgument] = "No such map" });
            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);
            Assert.Contains("No such map", problem, StringComparison.Ordinal);
            Assert.Contains(Ibm3270KeyMaps.RetroTermDefaultName, problem, StringComparison.Ordinal);

            args = new CommandArgs(new Dictionary<string, string> { [Ibm3270KeyMaps.KeyMapArgument] = Ibm3270KeyMaps.Wc3270StyleName });
            Assert.NotNull(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out _));
        }

        [Fact]
        public void TheSessionGetsTheConnectionsMap()
        {
            var emulator = new Ibm3270Emulator();
            var session = new TerminalSession(emulator, "Test");
            Ibm3270ConnectionSettings.ApplyToSession(session, new ConnectionFactory.ConnectionParameters { KeyMap = Ibm3270KeyMaps.Wc3270StyleName });
            Assert.Same(Ibm3270KeyMaps.Wc3270Style, emulator.KeyMap);

            // None chosen, or a map that is gone: RetroTerm default.
            Ibm3270ConnectionSettings.ApplyToSession(session, new ConnectionFactory.ConnectionParameters { KeyMap = "Deleted long ago" });
            Assert.Same(Ibm3270KeyMaps.RetroTermDefault, emulator.KeyMap);
        }

        [Fact]
        public async Task AKeyGivenInAUserMapSendsItsAid()
        {
            var store = NewStore();
            Ibm3270KeyMap mine = store.TryCopy(Ibm3270KeyMaps.RetroTermDefault, "Mine", out _)!;
            mine = store.TryBind(mine, "PF3", new PcKeyChord("P", false, false, true), out string? error)!;
            Assert.True(mine != null, error);

            var emulator = new Ibm3270Emulator { KeyMap = mine };
            var session = new TerminalSession(emulator, "Test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            connection.SimulateReceive(Screen);
            await session.FlushAsync();
            connection.ClearSentData();

            Assert.True(emulator.HandleKey("P", false, false, true));
            await session.FlushAsync();

            var sent = connection.GetSentData();
            Assert.Single(sent);
            Assert.Equal(0xF3, sent[0][0]);   // AID PF3
        }

        private static List<string> KeyNamesOf(KeyboardDescription keyboard)
        {
            var names = new List<string>();
            for (int k = 0; k < keyboard.Keys.Count; k++)
            {
                KeyCap key = keyboard.Keys[k];
                string?[] presses = { key.Press, key.ShiftPress, key.AltPress, key.NumLockOffPress };
                for (int p = 0; p < presses.Length; p++)
                {
                    string? name = presses[p];
                    if (!string.IsNullOrEmpty(name))
                    {
                        names.Add(name!.StartsWith("IBM.", StringComparison.Ordinal) ? name.Substring(4) : name);
                    }
                }
            }

            return names;
        }
    }
}
