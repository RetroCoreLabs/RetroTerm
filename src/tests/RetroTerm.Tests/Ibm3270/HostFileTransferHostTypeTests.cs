//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Transfer;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The IND$FILE host type, TSO, VM/CMS or CICS (Ronny, 30 November 2026): the command each
    /// one is sent, the file name each takes, the screen each counts as ready, and what is pressed
    /// after a transfer. Only TSO has a real host here (TK5); CMS and CICS are tested on
    /// constructed screens built from the FTTERM manual's words (p.4-41 to p.4-47), with the DFT
    /// records TK5 sent standing in for the host's side of the transfer itself.
    /// </summary>
    public class HostFileTransferHostTypeTests
    {
        // EBCDIC for the letters, digits, blank and the few marks the screens below need.
        private static byte[] Ebcdic(string text)
        {
            byte[] bytes = new byte[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bytes[i] = c == ' ' ? (byte)0x40
                    : c == ';' ? (byte)0x5E
                    : c == '.' ? (byte)0x4B
                    : c == '=' ? (byte)0x7E
                    : c == '/' ? (byte)0x61
                    : c >= '0' && c <= '9' ? (byte)(0xF0 + (c - '0'))
                    : c <= 'I' ? (byte)(0xC1 + (c - 'A'))
                    : c <= 'R' ? (byte)(0xD1 + (c - 'J'))
                    : (byte)(0xE2 + (c - 'S'));
            }

            return bytes;
        }

        // EW, WCC restore, one line of text on row 0, the cursor at the start of row 1 (address
        // 80, SBA C1 50): a line-mode screen with the given text as its last line.
        private static byte[] LastLine(string text)
        {
            var bytes = new List<byte> { Command3270.EraseWrite, 0xC3, Order3270.SetBufferAddress, 0x40, 0x40 };
            bytes.AddRange(Ebcdic(text));
            bytes.Add(Order3270.SetBufferAddress);
            bytes.Add(0xC1);
            bytes.Add(0x50);
            bytes.Add(Order3270.InsertCursor);
            return bytes.ToArray();
        }

        // EW, WCC restore, IC: a cleared screen, the cursor at row 0, column 0.
        private static readonly byte[] Cleared = HostFileTransferCommandTests.Hex("F5 C3 13");

        private static async Task<(TerminalSession Session, InMemoryConnection Connection, Ibm3270Emulator Emulator)> OpenAsync(HostFileTransferHost host, byte[] screen)
        {
            var opened = await HostFileTransferCommandTests.Open(screen);
            opened.Emulator.HostType = host;
            return opened;
        }

        private static async Task PlayAsync(TerminalSession session, InMemoryConnection connection, byte[][] records, int count)
        {
            for (int i = 0; i < count; i++)
            {
                connection.SimulateReceive(records[i]);
                await session.FlushAsync();
            }
        }

        private static bool LastSentIsClear(InMemoryConnection connection)
        {
            var sent = connection.GetSentData();
            return sent.Count > 0 && sent[sent.Count - 1].Length > 0 && sent[sent.Count - 1][0] == 0x6D;
        }

        private static async Task<string> TypedLineAsync(TerminalSession session, int row)
        {
            ScreenSnapshot typed = await session.ReadScreenAsync(stripTrailingBlanks: true);
            return typed.Text.Split('\n')[row].Trim();
        }

        [Fact]
        public void EachHostTypeWritesItsOwnCommand()
        {
            // TSO: unchanged from before host types (measured on TK5).
            Assert.Equal("IND$FILE PUT NEW.TEXT ASCII CRLF RECFM(F) LRECL(80)", HostFileTransfer.Command(HostFileTransferHost.Tso, true, "NEW.TEXT", "ascii", "RECFM(F) LRECL(80)"));
            Assert.Equal("IND$FILE GET 'SYS2.DATA'", HostFileTransfer.Command(HostFileTransferHost.Tso, false, "'SYS2.DATA'", "binary", string.Empty));

            // VM/CMS: options after "(" with no closing bracket (FTTERM p.4-42); binary writes no
            // word (p.4-52) and, with nothing else, no bracket.
            Assert.Equal("IND$FILE PUT PROFILE EXEC A (ASCII CRLF RECFM F LRECL 80", HostFileTransfer.Command(HostFileTransferHost.Cms, true, "PROFILE EXEC A", "ascii", "RECFM F LRECL 80"));
            Assert.Equal("IND$FILE GET PROFILE EXEC A (ASCII CRLF", HostFileTransfer.Command(HostFileTransferHost.Cms, false, "PROFILE EXEC A", "ascii", string.Empty));
            Assert.Equal("IND$FILE GET DATA BIN A", HostFileTransfer.Command(HostFileTransferHost.Cms, false, "DATA BIN A", "binary", string.Empty));
            Assert.Equal("IND$FILE PUT DATA BIN A (RECFM F", HostFileTransfer.Command(HostFileTransferHost.Cms, true, "DATA BIN A", "binary", "RECFM F"));

            // CICS: x3270's Common/ft.c ft_go form, both words always written.
            Assert.Equal("IND$FILE PUT SALES (ASCII CRLF", HostFileTransfer.Command(HostFileTransferHost.Cics, true, "SALES", "ascii", string.Empty));
            Assert.Equal("IND$FILE GET SALES (BINARY NOCRLF", HostFileTransfer.Command(HostFileTransferHost.Cics, false, "SALES", "binary", string.Empty));
        }

        [Fact]
        public void EachHostTypeChecksItsOwnFileNames()
        {
            Assert.Null(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Tso, " HERC01.DEMO.CNTL(HELLO) ", out string tso));
            Assert.Equal("HERC01.DEMO.CNTL(HELLO)", tso);
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Tso, "PROFILE EXEC A", out _));

            // CMS: fn ft [fm], 8, 8 and 2 characters (FTTERM p.4-43); blanks folded to one.
            Assert.Null(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, " PROFILE   EXEC  A1 ", out string cms));
            Assert.Equal("PROFILE EXEC A1", cms);
            Assert.Null(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "PROFILE EXEC", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "PROFILE", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "TOOLONGNAME EXEC A", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "PROFILE EXEC ABC", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "A B C D", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "A B (APPEND", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cms, "  ", out _));

            // CICS: one word, up to 8, a letter first (FTTERM p.4-47).
            Assert.Null(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cics, " SALES1 ", out string cics));
            Assert.Equal("SALES1", cics);
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cics, "1SALES", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cics, "SALESFILE", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cics, "SALES A", out _));
            Assert.NotNull(HostFileTransfer.CheckHostFileName(HostFileTransferHost.Cics, "", out _));
        }

        [Fact]
        public void EachHostTypeTakesOnlyItsOwnRecordOptions()
        {
            Assert.Null(HostFileTransfer.PutOptions(HostFileTransferHost.Tso, "NEW.DATA", "u", "", "6144", out string tso));
            Assert.Equal("RECFM(U) BLKSIZE(6144)", tso);

            // CMS: RECFM F or V, LRECL 1 to 256, written with a blank (FTTERM p.4-56, p.4-59).
            Assert.Null(HostFileTransfer.PutOptions(HostFileTransferHost.Cms, "A B A", "v", "256", "", out string cms));
            Assert.Equal("RECFM V LRECL 256", cms);
            Assert.Equal("LRECL must be from 1 to 256, not 257.", HostFileTransfer.PutOptions(HostFileTransferHost.Cms, "A B A", "", "257", "", out _));
            Assert.NotNull(HostFileTransfer.PutOptions(HostFileTransferHost.Cms, "A B A", "U", "", "", out _));
            Assert.NotNull(HostFileTransfer.PutOptions(HostFileTransferHost.Cms, "A B A", "", "", "3120", out _));

            // CICS: none (p.4-53, p.4-56, p.4-59).
            Assert.Null(HostFileTransfer.PutOptions(HostFileTransferHost.Cics, "SALES", "", "", "", out string cics));
            Assert.Equal(string.Empty, cics);
            Assert.NotNull(HostFileTransfer.PutOptions(HostFileTransferHost.Cics, "SALES", "F", "", "", out _));

            // APPEND is not a SEND option on CICS (p.4-52); a GET's APPEND is the PC's.
            Assert.NotNull(HostFileTransfer.CheckOptions(HostFileTransferHost.Cics, true, "APPEND"));
            Assert.Null(HostFileTransfer.CheckOptions(HostFileTransferHost.Cics, false, "APPEND"));
            Assert.Null(HostFileTransfer.CheckOptions(HostFileTransferHost.Cms, true, "APPEND"));
            Assert.Null(HostFileTransfer.CheckOptions(HostFileTransferHost.Tso, true, "APPEND"));
        }

        [Fact]
        public void EachHostTypeHasItsOwnReadyScreen()
        {
            // CMS: R; as the last line above the cursor (FTTERM p.4-41); a blank screen is not
            // ready there (same page: press Enter until RUNNING).
            Assert.True(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "LISTFILE", "R; T=0.01/0.01 10:00:00", "", "" }, 2, false));
            Assert.True(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "R;", "", "" }, 1, false));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "R;", "", "" }, 1, true));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "", "", "" }, 0, false));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "R;", "FILE NOT FOUND", "" }, 2, false));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cms, new[] { "READY", "", "" }, 1, false));

            // CICS: only a cleared screen (p.4-46).
            Assert.True(HostFileTransfer.IsAtReady(HostFileTransferHost.Cics, new[] { "", "", "" }, 0, false));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cics, new[] { "", "", "" }, 0, true));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Cics, new[] { "DFHAC2001 TRANSACTION NOT RECOGNIZED", "", "" }, 1, false));

            // TSO: as before, READY or blank; R; is not READY.
            Assert.True(HostFileTransfer.IsAtReady(HostFileTransferHost.Tso, new[] { "READY", "", "" }, 1, false));
            Assert.False(HostFileTransfer.IsAtReady(HostFileTransferHost.Tso, new[] { "R;", "", "" }, 1, false));
        }

        [Fact]
        public async Task TheConnectionsHostTypeDecidesTheReadyCheckAndItsWords()
        {
            var (session, connection, _) = await OpenAsync(HostFileTransferHost.Cms, LastLine("READY"));
            Assert.Equal(HostFileTransfer.CmsNotReadyMessage, await HostFileTransfer.CheckReadyAsync(session));
            Assert.Null(await HostFileTransfer.CheckReadyAsync(session, HostFileTransferHost.Tso));

            connection.SimulateReceive(LastLine("R; T=0.01/0.01"));
            await session.FlushAsync();
            Assert.Null(await HostFileTransfer.CheckReadyAsync(session));

            var (cicsSession, cicsConnection, _) = await OpenAsync(HostFileTransferHost.Cics, LastLine("WELCOME TO CICS"));
            Assert.Equal(HostFileTransfer.CicsNotReadyMessage, await HostFileTransfer.CheckReadyAsync(cicsSession));
            cicsConnection.SimulateReceive(Cleared);
            await cicsSession.FlushAsync();
            Assert.Null(await HostFileTransfer.CheckReadyAsync(cicsSession));
            Assert.Empty(cicsConnection.GetSentData());
        }

        [Fact]
        public async Task HostSendOnCmsTypesTheCmsCommandAtRSemicolon()
        {
            var (session, connection, _) = await OpenAsync(HostFileTransferHost.Cms, LastLine("R;"));
            string path = Path.Combine(Path.GetTempPath(), "rtt-hosttype-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "HELLO\r\n", Encoding.ASCII);
            try
            {
                Task<CommandResult> run = new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "HELLO TEXT A").Set("mode", "ascii").Set("options", "LRECL 80").Set("timeout", "10000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                Assert.Equal("IND$FILE PUT HELLO TEXT A (ASCII CRLF LRECL 80", await TypedLineAsync(session, 1));
                Assert.Equal(0x7D, connection.GetSentData()[0][0]);

                byte[][] records = HostFileTransferCommandTests.Tk5Upload();
                await PlayAsync(session, connection, records, records.Length);
                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task TheHostArgumentOverridesTheConnectionAndIsChecked()
        {
            var (session, connection, _) = await OpenAsync(HostFileTransferHost.Tso, Cleared);
            string path = Path.Combine(Path.GetTempPath(), "rtt-hosttype-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "HELLO\r\n", Encoding.ASCII);
            try
            {
                CommandResult bad = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "SALES").Set("host", "ims").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                Assert.False(bad.Success);
                Assert.Equal(HostFileTransferHosts.Refusal("ims"), bad.Error);

                // CICS has no APPEND on an upload: refused, nothing typed.
                CommandResult append = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "SALES").Set("options", "APPEND").Set("host", "cics"),
                    TestContext.Current.CancellationToken);
                Assert.False(append.Success);
                Assert.Contains("APPEND", append.Error, StringComparison.Ordinal);

                // A CMS file id on a blank screen: the name is fine for CMS, the screen is not.
                CommandResult blank = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "HELLO TEXT A").Set("host", "cms").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                Assert.False(blank.Success);
                Assert.Equal(HostFileTransfer.CmsNotReadyMessage, blank.Error);
                Assert.Empty(connection.GetSentData());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task CicsTypesTheCicsCommandOnACleanScreenAndPressesClearAfterwards()
        {
            var (session, connection, _) = await OpenAsync(HostFileTransferHost.Cics, Cleared);

            Task<HostFilesOutcome> run = HostFileTransfer.ViewAsync(session, HostFileTransferHost.Cics, "SALES", 10000, TestContext.Current.CancellationToken);
            await HostFilesTests.WaitForSentAsync(connection, 1);
            Assert.Equal("IND$FILE GET SALES (ASCII CRLF", await TypedLineAsync(session, 0));

            // The TK5 records stand in for the transfer itself; without TSO's READY at the end.
            byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
            await PlayAsync(session, connection, records, records.Length - 1);

            // p.4-46: after a host transaction, Clear. The host answers with a cleared screen.
            var clock = Stopwatch.StartNew();
            while (!LastSentIsClear(connection))
            {
                Assert.True(clock.ElapsedMilliseconds < 10000, "Clear was not pressed after the CICS transfer");
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            connection.SimulateReceive(Cleared);
            await session.FlushAsync();
            HostFilesOutcome outcome = await run;
            Assert.True(outcome.Success, outcome.Message);
            Assert.Equal("HELLO FROM RETROTERM\r\nLINE TWO OF THE TEST\r\n", outcome.Text);
            Assert.True(await HostFileTransfer.IsAtReadyAsync(session, HostFileTransferHost.Cics));
        }

        [Fact]
        public async Task CmsWaitsForRSemicolonAgainAndPressesNoClear()
        {
            var (session, connection, _) = await OpenAsync(HostFileTransferHost.Cms, LastLine("R;"));

            Task<HostFilesOutcome> run = HostFileTransfer.ViewAsync(session, HostFileTransferHost.Cms, "PROFILE EXEC A", 10000, TestContext.Current.CancellationToken);
            await HostFilesTests.WaitForSentAsync(connection, 1);
            Assert.Equal("IND$FILE GET PROFILE EXEC A (ASCII CRLF", await TypedLineAsync(session, 1));

            byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
            await PlayAsync(session, connection, records, records.Length - 1);
            connection.SimulateReceive(LastLine("R; T=0.01/0.01"));
            await session.FlushAsync();

            HostFilesOutcome outcome = await run;
            Assert.True(outcome.Success, outcome.Message);
            Assert.Equal("TRANS03   File transfer complete", outcome.Message);
            Assert.False(LastSentIsClear(connection), "Clear was pressed on CMS, which leaves a blank screen FTTERM p.4-41 calls not ready");
            Assert.True(await HostFileTransfer.IsAtReadyAsync(session));
        }

        [Fact]
        public async Task ConnsaveStoresTheHostTypeAndTheTerminalGetsIt()
        {
            string path = Path.Combine(Path.GetTempPath(), "RetroTermHostType-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                async Task<CommandResult> SaveAsync(string emulator, string value)
                {
                    var manager = new ConfigurationManager(path);
                    await manager.LoadAsync();
                    var registry = new CommandRegistry();
                    ConnectionCommands.RegisterAll(registry, manager);
                    using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                    var args = new CommandArgs().Set("name", "ht").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                        .Set("emulator", emulator).Set(Ibm3270ConnectionSettings.TransferHostArgument, value);
                    return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
                }

                async Task<HostConfiguration> ReadAsync()
                {
                    var reread = new ConfigurationManager(path);
                    await reread.LoadAsync();
                    return ConnectionCommands.FindByName(reread, "ht")!;
                }

                CommandResult set = await SaveAsync("IBM-3278-2", "CMS");
                Assert.True(set.Success, set.Error);
                HostConfiguration stored = await ReadAsync();
                Assert.Equal("cms", stored.Ibm3270FileTransferHost);
                Assert.Equal("cms", stored.Clone().Ibm3270FileTransferHost);
                Assert.Equal("cms", stored.ToConnectionParameters().Ibm3270FileTransferHost);

                // TSO is the default and is stored as nothing.
                Assert.True((await SaveAsync("IBM-3278-2", "tso")).Success);
                Assert.Null((await ReadAsync()).Ibm3270FileTransferHost);

                CommandResult bad = await SaveAsync("IBM-3278-2", "ims");
                Assert.False(bad.Success);
                Assert.Contains("tso, cms", bad.Error, StringComparison.Ordinal);

                CommandResult printer = await SaveAsync("IBM-3287-1", "cics");
                Assert.False(printer.Success);
                Assert.Contains(Ibm3270ConnectionSettings.TransferHostArgument, printer.Error, StringComparison.Ordinal);
            }
            finally
            {
                File.Delete(path);
            }

            var emulator3270 = new Ibm3270Emulator();
            using var tab = new TerminalSession(emulator3270, "test");
            Ibm3270ConnectionSettings.ApplyToSession(tab, new ConnectionFactory.ConnectionParameters { Ibm3270FileTransferHost = "cics" });
            Assert.Equal(HostFileTransferHost.Cics, emulator3270.HostType);
            Assert.Equal(HostFileTransferHost.Cics, HostFileTransfer.HostOf(tab));

            // A connection that sets none goes back to TSO.
            Ibm3270ConnectionSettings.ApplyToSession(tab, new ConnectionFactory.ConnectionParameters());
            Assert.Equal(HostFileTransferHost.Tso, emulator3270.HostType);
        }
    }
}
