//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The mvsMF settings of a TN3270 display (the tick, address and user ID on the Protocol tab of
    /// Manage Connections, 9f34b94) as arguments: mvsmf, mvsmf_url and mvsmf_user. They are
    /// declared once in Ibm3270ConnectionSettings.TabParameters, so CONNECT, CONNSAVE and
    /// terminal_open all take them (CommandSurfaceEquivalenceTests checks the two surfaces agree).
    /// </summary>
    public class MvsMfConnectionArgumentTests
    {
        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermMvsMf-" + Guid.NewGuid().ToString("N") + ".json");

        private static bool Declares(IReadOnlyList<CommandParameter> parameters, string name)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].Name == name)
                {
                    return true;
                }
            }

            return false;
        }

        [Theory]
        [InlineData("CONNECT")]
        [InlineData("CONNSAVE")]
        public void TheCommandDeclaresAllThree(string command)
        {
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, new ConfigurationManager(NewPath()));
            Assert.True(registry.TryGet(command, out ISessionCommand found));

            Assert.True(Declares(found.Parameters, Ibm3270ConnectionSettings.MvsMfArgument));
            Assert.True(Declares(found.Parameters, Ibm3270ConnectionSettings.MvsMfUrlArgument));
            Assert.True(Declares(found.Parameters, Ibm3270ConnectionSettings.MvsMfUserArgument));
        }

        [Fact]
        public async Task ConnSaveStoresThemAndConnShowSaysThem()
        {
            string path = NewPath();
            try
            {
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var args = new CommandArgs().Set("name", "mf").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                    .Set(Ibm3270ConnectionSettings.MvsMfArgument, "true")
                    .Set(Ibm3270ConnectionSettings.MvsMfUrlArgument, " http://localhost:8080/ ")
                    .Set(Ibm3270ConnectionSettings.MvsMfUserArgument, " IBMUSER ");

                var saved = await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration stored = ConnectionCommands.FindByName(reread, "mf")!;
                Assert.True(stored.MvsMfEnabled);
                Assert.Equal("http://localhost:8080", stored.MvsMfUrl);
                Assert.Equal("IBMUSER", stored.MvsMfUser);

                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "mf"), TestContext.Current.CancellationToken);
                Assert.True(shown.Success, shown.Error);
                Assert.Contains("mvsMF: yes, address http://localhost:8080, user ID IBMUSER", shown.Output, StringComparison.Ordinal);

                // false and empty clear them again, the way unticking and emptying the boxes does.
                var cleared = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs().Set("name", "mf")
                    .Set(Ibm3270ConnectionSettings.MvsMfArgument, "false")
                    .Set(Ibm3270ConnectionSettings.MvsMfUrlArgument, "")
                    .Set(Ibm3270ConnectionSettings.MvsMfUserArgument, ""), TestContext.Current.CancellationToken);
                Assert.True(cleared.Success, cleared.Error);
                reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                stored = ConnectionCommands.FindByName(reread, "mf")!;
                Assert.Null(stored.MvsMfEnabled);
                Assert.Null(stored.MvsMfUrl);
                Assert.Null(stored.MvsMfUser);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void ConnectAndTerminalOpenPutThemOnTheConnection()
        {
            // CONNECT and terminal_open both read the choices with ReadChoices and put them on the
            // new connection with ApplyTo(ConnectionParameters).
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.MvsMfArgument, "true")
                .Set(Ibm3270ConnectionSettings.MvsMfUrlArgument, "https://mvs.example:8443")
                .Set(Ibm3270ConnectionSettings.MvsMfUserArgument, "HERC01");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out var choices);
            Assert.Null(problem);
            var parameters = new ConnectionFactory.ConnectionParameters();
            choices.ApplyTo(parameters);

            Assert.True(parameters.MvsMfEnabled);
            Assert.Equal("https://mvs.example:8443", parameters.MvsMfUrl);
            Assert.Equal("HERC01", parameters.MvsMfUser);
        }

        [Fact]
        public void AStoredConnectionCarriesThemToTheConnection()
        {
            var config = new HostConfiguration { Protocol = "TN3270", MvsMfEnabled = true, MvsMfUrl = "http://localhost:8080", MvsMfUser = "IBMUSER" };

            ConnectionFactory.ConnectionParameters parameters = config.ToConnectionParameters();

            Assert.True(parameters.MvsMfEnabled);
            Assert.Equal("http://localhost:8080", parameters.MvsMfUrl);
            Assert.Equal("IBMUSER", parameters.MvsMfUser);
        }

        [Theory]
        [InlineData("localhost:8080", "is an http:// or https:// address")]
        [InlineData("ftp://localhost", "is an http:// or https:// address")]
        [InlineData("http://localhost:8080/zosmf", "no path, query or login")]
        [InlineData("http://localhost:8080?x=1", "no path, query or login")]
        [InlineData("http://user@localhost:8080", "no path, query or login")]
        public void ABadAddressIsRefusedByName(string url, string expected)
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.MvsMfUrlArgument, url);

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);

            Assert.NotNull(problem);
            Assert.StartsWith("'mvsmf_url'", problem, StringComparison.Ordinal);
            Assert.Contains(expected, problem, StringComparison.Ordinal);
        }

        [Fact]
        public void AUserIdWithASpaceIsRefused()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.MvsMfUserArgument, "IBM USER");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);

            Assert.Equal("'mvsmf_user' is one word with no spaces, got IBM USER", problem);
        }

        [Theory]
        [InlineData("mvsmf")]
        [InlineData("mvsmf_url")]
        [InlineData("mvsmf_user")]
        public void TheyAreRefusedOffTn3270AndOnThePrinter(string name)
        {
            string value = name == "mvsmf" ? "true" : name == "mvsmf_url" ? "http://localhost:8080" : "IBMUSER";
            var args = new CommandArgs().Set(name, value);

            Assert.Equal("'" + name + "' only applies with protocol=tn3270",
                Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out _));
            Assert.Equal("'" + name + "' is for a 3278 display, not the IBM-3287-1 printer",
                Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, ConnectionFactory.Ibm3287, out _));
        }
    }
}
