//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Transfer;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The IND$FILE transfer buffer size as a per-connection setting (Ronny, 30 November 2026):
    /// default 16384, refused outside 2048 to 32639, saved by CONNSAVE, and put on the terminal
    /// where it becomes the size the host reads in the query reply.
    /// </summary>
    public class TransferBufferSizeTests
    {
        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermBufferSize-" + Guid.NewGuid().ToString("N") + ".json");

        private static async Task<CommandResult> SaveAsync(string path, string emulator, string? value)
        {
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var args = new CommandArgs().Set("name", "bs").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                .Set("emulator", emulator);
            if (value != null)
            {
                args.Set(Ibm3270ConnectionSettings.TransferBufferSizeArgument, value);
            }

            return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
        }

        private static async Task<HostConfiguration> ReadAsync(string path)
        {
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            return ConnectionCommands.FindByName(reread, "bs")!;
        }

        [Fact]
        public void TheLimitsAreIbmsAndTk5s()
        {
            Assert.Null(HostFileTransferSettings.CheckBufferSize(2048));
            Assert.Null(HostFileTransferSettings.CheckBufferSize(16384));
            Assert.Null(HostFileTransferSettings.CheckBufferSize(32639));
            Assert.NotNull(HostFileTransferSettings.CheckBufferSize(2047));
            Assert.Equal(
                "The transfer buffer size must be from 2048 to 32639 bytes, not 32767 (IBM gives 2K to 32K; TK5 lost data at 32767).",
                HostFileTransferSettings.CheckBufferSize(32767));
        }

        [Fact]
        public async Task ConnsaveStoresTheSizeAndRefusesOneOutsideTheLimits()
        {
            string path = NewPath();
            try
            {
                Assert.True((await SaveAsync(path, "IBM-3278-2", null)).Success);
                HostConfiguration stored = await ReadAsync(path);
                Assert.Null(stored.Ibm3270TransferBufferSize);
                Assert.Equal(16384, stored.ToConnectionParameters().Ibm3270TransferBufferSize);

                CommandResult set = await SaveAsync(path, "IBM-3278-2", "4096");
                Assert.True(set.Success, set.Error);
                stored = await ReadAsync(path);
                Assert.Equal(4096, stored.Ibm3270TransferBufferSize);
                Assert.Equal(4096, stored.ToConnectionParameters().Ibm3270TransferBufferSize);
                Assert.Equal(4096, stored.Clone().Ibm3270TransferBufferSize);

                CommandResult tooBig = await SaveAsync(path, "IBM-3278-2", "32767");
                Assert.False(tooBig.Success);
                Assert.Contains("2048 to 32639", tooBig.Error, StringComparison.Ordinal);
                Assert.Equal(4096, (await ReadAsync(path)).Ibm3270TransferBufferSize);

                CommandResult printer = await SaveAsync(path, "IBM-3287-1", "4096");
                Assert.False(printer.Success);
                Assert.Contains(Ibm3270ConnectionSettings.TransferBufferSizeArgument, printer.Error, StringComparison.Ordinal);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void TheConnectionsSizeIsPutOnTheTerminal()
        {
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "test");
            Assert.Equal(16384, emulator.TransferBufferSize);

            Ibm3270ConnectionSettings.ApplyToSession(session, new ConnectionFactory.ConnectionParameters { Ibm3270TransferBufferSize = 8192 });
            Assert.Equal(8192, emulator.TransferBufferSize);

            // A connection that sets none goes back to the default.
            Ibm3270ConnectionSettings.ApplyToSession(session, new ConnectionFactory.ConnectionParameters());
            Assert.Equal(16384, emulator.TransferBufferSize);
        }

        [Fact]
        public async Task TheHostIsOfferedTheConnectionsSizeInTheQueryReply()
        {
            // The DDM query reply (X'95') carries LIMIN and LIMOUT (GA23-0059-4 p.6-37): 4096 is
            // X'1000'. TK5's Read Partition Query, F3 00 05 01 FF 02, asks for every reply.
            var (session, connection, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            Ibm3270ConnectionSettings.ApplyToSession(session, new ConnectionFactory.ConnectionParameters { Ibm3270TransferBufferSize = 4096 });
            connection.ClearSentData();
            connection.SimulateReceive(HostFileTransferCommandTests.Hex("F3 00 05 01 FF 02"));
            await session.FlushAsync();

            Assert.Equal(4096, emulator.TransferBufferSize);
            bool found = false;
            var sent = connection.GetSentData();
            for (int i = 0; i < sent.Count; i++)
            {
                byte[] b = sent[i];
                for (int k = 0; k + 9 < b.Length; k++)
                {
                    // Query reply header: length (2 bytes), X'81', X'95' (DDM), flags (2 bytes),
                    // then LIMIN and LIMOUT.
                    if (b[k] == 0x81 && b[k + 1] == 0x95)
                    {
                        Assert.Equal(new byte[] { 0x10, 0x00, 0x10, 0x00 }, b.AsSpan(k + 4, 4).ToArray());
                        found = true;
                    }
                }
            }

            Assert.True(found, "no DDM query reply was sent");
        }
    }
}
