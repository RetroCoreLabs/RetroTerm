//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The per-connection setting "keep keys typed while the keyboard is locked" (Ronny,
    /// 30 November 2026): off by default, so keys typed while locked are thrown away as on a real
    /// 3278; when on, they are kept while the keyboard waits on the host and typed in order when a
    /// write with keyboard restore unlocks it. The rules beyond that are x3270's (Common\kybd.c):
    /// operator errors keep nothing, Reset with keys kept only throws them away, a lost connection
    /// throws them away. The lock and the unlock are driven by host records, never by a clock.
    /// </summary>
    public class Ibm3270TypeAheadTests
    {
        // EW, WCC keyboard restore, SBA(0) SF(protected) "NAME", SF(unprotected) IC: the cursor at
        // address 6, the first position of the unprotected field.
        private static readonly byte[] Screen =
        {
            Command3270.EraseWrite, 0x02,
            Order3270.SetBufferAddress, 0x40, 0x40,
            Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
            Order3270.StartField, 0x40,
            Order3270.InsertCursor,
        };

        // Write with keyboard restore and nothing else: the host's answer that unlocks the
        // keyboard (GA23-0059-4 p. 3-20: "TWAIT is removed by a write with keyboard restore").
        private static readonly byte[] Restore = { Command3270.Write, 0x02 };

        private static Ibm3270Emulator NewLockedDisplay(bool keep, List<byte[]> sent)
        {
            var e = new Ibm3270Emulator { KeepKeysTypedWhileLocked = keep };
            e.DataToSend += sent.Add;
            e.ProcessData(Screen);
            e.PressNamedKey("ENTER", out _);
            Assert.Equal(KeyboardLock.WaitingForHost, e.Display.Lock);
            return e;
        }

        [Fact]
        public void ByDefaultKeysTypedWhileLockedAreThrownAway()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: false, sent);

            e.HandleText("hi");
            Assert.Equal(0, e.KeptKeyCount);

            e.ProcessData(Restore);
            Assert.Equal(KeyboardLock.None, e.Display.Lock);
            Assert.Equal(0x00, e.Display.GetByte(6));
            Assert.Single(sent);
        }

        [Fact]
        public void KeptKeysAreTypedInOrderWhenTheHostUnlocksTheKeyboard()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: true, sent);

            e.HandleText("h");
            e.PressNamedKey("RIGHT", out _);
            e.HandleText("i");
            Assert.Equal(3, e.KeptKeyCount);
            Assert.Equal(0x00, e.Display.GetByte(6));

            e.ProcessData(Restore);

            // h at 6, the cursor moved over 7, i at 8 (EBCDIC 0x88 and 0x89).
            Assert.Equal(0, e.KeptKeyCount);
            Assert.Equal(0x88, e.Display.GetByte(6));
            Assert.Equal(0x00, e.Display.GetByte(7));
            Assert.Equal(0x89, e.Display.GetByte(8));
            Assert.Equal(KeyboardLock.None, e.Display.Lock);
        }

        [Fact]
        public void AKeptEnterLocksTheKeyboardAgainAndTheKeysBehindItWaitForTheNextUnlock()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: true, sent);

            e.HandleText("a");
            e.PressNamedKey("ENTER", out _);
            e.HandleText("b");
            Assert.Equal(3, e.KeptKeyCount);
            Assert.Single(sent);

            e.ProcessData(Restore);

            // a typed, Enter sent (the second record carries the a), the keyboard locked again,
            // b still kept.
            Assert.Equal(2, sent.Count);
            Assert.Equal(Aid.Enter, sent[1][0]);
            Assert.Equal(KeyboardLock.WaitingForHost, e.Display.Lock);
            Assert.Equal(1, e.KeptKeyCount);
            Assert.Equal(0x81, e.Display.GetByte(6));

            e.ProcessData(Restore);
            Assert.Equal(0, e.KeptKeyCount);
            Assert.Equal(0x82, e.Display.GetByte(7));
        }

        [Fact]
        public void ResetWithKeysKeptOnlyThrowsThemAway()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: true, sent);
            e.HandleText("xy");
            Assert.Equal(2, e.KeptKeyCount);

            e.PressNamedKey("RESET", out _);

            Assert.Equal(0, e.KeptKeyCount);
            e.ProcessData(Restore);
            Assert.Equal(0x00, e.Display.GetByte(6));
        }

        [Fact]
        public void AnOperatorErrorLockKeepsNothing()
        {
            var sent = new List<byte[]>();
            var e = new Ibm3270Emulator { KeepKeysTypedWhileLocked = true };
            e.DataToSend += sent.Add;
            e.ProcessData(Screen);

            // Typing into the protected field at address 1 locks the keyboard with an operator
            // error, a lock the operator ends with Reset, not the host.
            e.Display.MoveCursor(1);
            e.HandleText("z");
            Assert.NotEqual(KeyboardLock.None, e.Display.Lock);
            Assert.NotEqual(KeyboardLock.WaitingForHost, e.Display.Lock);

            e.HandleText("q");
            Assert.Equal(0, e.KeptKeyCount);
        }

        [Fact]
        public void ALostConnectionThrowsTheKeptKeysAway()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: true, sent);
            e.HandleText("xy");
            Assert.Equal(2, e.KeptKeyCount);

            e.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Disconnected);

            Assert.Equal(0, e.KeptKeyCount);
        }

        [Fact]
        public void AttnIsNeverKept()
        {
            var sent = new List<byte[]>();
            Ibm3270Emulator e = NewLockedDisplay(keep: true, sent);
            int breaks = 0;
            e.BreakRequested += () => breaks++;

            e.PressNamedKey("ATTN", out _);

            // Plain TN3270 Attn: the PA1 short read goes at once, with the telnet break.
            Assert.Equal(0, e.KeptKeyCount);
            Assert.Equal(1, breaks);
            Assert.Equal(2, sent.Count);
        }

        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTypeAhead-" + Guid.NewGuid().ToString("N") + ".json");

        private static async Task<CommandResult> SaveAsync(string path, string emulator, string? value)
        {
            // Loaded first, so a second save of the same name updates the stored connection.
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var args = new CommandArgs().Set("name", "ta").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                .Set("emulator", emulator);
            if (value != null)
            {
                args.Set(Ibm3270ConnectionSettings.KeepLockedKeysArgument, value);
            }

            return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
        }

        private static async Task<HostConfiguration> ReadAsync(string path)
        {
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            return ConnectionCommands.FindByName(reread, "ta")!;
        }

        [Fact]
        public async Task TheSettingIsOffUnlessTheConnectionAsksAndCanBeSavedOnAndOff()
        {
            string path = NewPath();
            try
            {
                Assert.True((await SaveAsync(path, "IBM-3278-2", null)).Success);
                HostConfiguration stored = await ReadAsync(path);
                Assert.Null(stored.Ibm3270KeepKeysTypedWhileLocked);
                Assert.False(stored.ToConnectionParameters().Ibm3270KeepKeysTypedWhileLocked);

                CommandResult on = await SaveAsync(path, "IBM-3278-2", "true");
                Assert.True(on.Success, on.Error);
                stored = await ReadAsync(path);
                Assert.True(stored.Ibm3270KeepKeysTypedWhileLocked);
                Assert.True(stored.ToConnectionParameters().Ibm3270KeepKeysTypedWhileLocked);
                Assert.True(stored.Clone().Ibm3270KeepKeysTypedWhileLocked);

                Assert.True((await SaveAsync(path, "IBM-3278-2", "false")).Success);
                Assert.Null((await ReadAsync(path)).Ibm3270KeepKeysTypedWhileLocked);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public async Task APrinterRefusesTheSetting()
        {
            string path = NewPath();
            try
            {
                CommandResult refused = await SaveAsync(path, "IBM-3287-1", "true");
                Assert.False(refused.Success);
                Assert.Contains(Ibm3270ConnectionSettings.KeepLockedKeysArgument, refused.Error, StringComparison.Ordinal);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void TheConnectionPutsTheSettingOnTheTerminalAndTakesItOffAgain()
        {
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "test");
            Assert.False(emulator.KeepKeysTypedWhileLocked);

            Ibm3270ConnectionSettings.ApplyToSession(session, new RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters
            {
                Ibm3270KeepKeysTypedWhileLocked = true,
            });
            Assert.True(emulator.KeepKeysTypedWhileLocked);

            Ibm3270ConnectionSettings.ApplyToSession(session, null);
            Assert.False(emulator.KeepKeysTypedWhileLocked);
        }
    }
}
