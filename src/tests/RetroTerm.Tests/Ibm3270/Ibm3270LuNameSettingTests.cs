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
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The LU or device name setting for TN3270 displays and printers (docs\PLAN.md, Phase 2):
    /// stored by CONNSAVE lu_name, it reaches the wire as TERMINAL-TYPE type@name (RFC 1646
    /// "IAC SB TERM-TYPE IS IBM-3287-1 @ LUNAME IAC SE"; TK5 takes a Hercules device number there,
    /// docs\spec\IBM3270\TN3270-NEGOTIATION.md section 9), and Tn3270Protocol sends the same name as
    /// TN3270E CONNECT (Tn3270ProtocolTests.AnLuAfterTheAtSignIsAskedForWithConnect).
    /// </summary>
    public class Ibm3270LuNameSettingTests
    {
        private static async Task<HostConfiguration> SaveAsync(string path, params (string Name, string Value)[] extra)
        {
            var manager = new ConfigurationManager(path);
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var args = new CommandArgs().Set("name", "lu").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270");
            for (int i = 0; i < extra.Length; i++)
            {
                args.Set(extra[i].Name, extra[i].Value);
            }

            var saved = await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
            Assert.True(saved.Success, saved.Error);
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            return ConnectionCommands.FindByName(reread, "lu")!;
        }

        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermLuName-" + Guid.NewGuid().ToString("N") + ".json");

        [Fact]
        public async Task ADisplayAsksForItsDeviceAsTypeAtName()
        {
            string path = NewPath();
            try
            {
                HostConfiguration stored = await SaveAsync(path, ("model", "IBM-3278-2"), (Ibm3270ConnectionSettings.LuNameArgument, " 00C2 "));
                Assert.Equal("00C2", stored.Ibm3270LuName);

                using IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters());
                Assert.Equal("IBM-3278-2-E@00C2", Assert.IsType<Tn3270Connection>(built).TerminalType);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public async Task APrinterAsksForItsDeviceAsTypeAtName()
        {
            string path = NewPath();
            try
            {
                // TK5's printer is 00C7 (docs\PLAN.md, the design audit).
                HostConfiguration stored = await SaveAsync(path, ("emulator", "IBM-3287-1"), (Ibm3270ConnectionSettings.LuNameArgument, "00C7"));

                using IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters());
                Assert.Equal("IBM-3287-1@00C7", Assert.IsType<Tn3270Connection>(built).TerminalType);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public async Task NoNameMeansNoAtSign()
        {
            string path = NewPath();
            try
            {
                HostConfiguration stored = await SaveAsync(path);
                Assert.Null(stored.Ibm3270LuName);
                using IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters());
                Assert.DoesNotContain("@", Assert.IsType<Tn3270Connection>(built).TerminalType, StringComparison.Ordinal);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Theory]
        [InlineData("TOOLONGNAME", "at most 8 characters")]
        [InlineData("A B", "letters, digits, @, # and $")]
        public void ABadNameIsRefusedByName(string name, string expected)
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.LuNameArgument, name);

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);

            Assert.NotNull(problem);
            Assert.StartsWith("'lu_name'", problem, StringComparison.Ordinal);
            Assert.Contains(expected, problem, StringComparison.Ordinal);
        }

        [Fact]
        public void ANameAndAPartnerDisplayTogetherAreRefused()
        {
            // RFC 2355 7.1.1: CONNECT or ASSOCIATE, not both (Tn3270Protocol throws on it too).
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.LuNameArgument, "00C7")
                .Set(Ibm3270ConnectionSettings.PrinterAssociateArgument, "TERM0001");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, ConnectionFactory.Ibm3287, out _);

            Assert.NotNull(problem);
            Assert.Contains("CONNECT or ASSOCIATE, not both", problem, StringComparison.Ordinal);
        }

        [Fact]
        public void TheNameIsRefusedOffTn3270()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.LuNameArgument, "00C2");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out _);

            Assert.Equal("'lu_name' only applies with protocol=tn3270", problem);
        }
    }
}
