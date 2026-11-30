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
using RetroTerm.Core.Session;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The print_action setting (what happens after a print PDF is made: Ask, PdfOnly or
    /// PdfAndPrint; Ronny, 30 November 2026) through CONNSAVE and CONNSHOW, for every value, and
    /// a word it does not know refused by name.
    /// </summary>
    public class PrintActionArgumentTests
    {
        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermPrintAction-" + Guid.NewGuid().ToString("N") + ".json");

        [Theory]
        [InlineData("Ask", null, "after a print PDF is made: ask")]
        [InlineData("PdfOnly", "PdfOnly", "after a print PDF is made: PDF only")]
        [InlineData("PdfAndPrint", "PdfAndPrint", "after a print PDF is made: PDF and print")]
        public async Task ConnSaveStoresItAndConnShowSaysIt(string word, string? stored, string shownLine)
        {
            string path = NewPath();
            try
            {
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var args = new CommandArgs().Set("name", "pa").Set("protocol", "telnet").Set("host", "localhost").Set("port", "23")
                    .Set(Ibm3270ConnectionSettings.PrintActionArgument, word);

                var saved = await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration found = ConnectionCommands.FindByName(reread, "pa")!;
                Assert.Equal(stored, found.PrintAction);

                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "pa"), TestContext.Current.CancellationToken);
                Assert.True(shown.Success, shown.Error);
                Assert.Contains(shownLine, shown.Output, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public async Task AWordItDoesNotKnowIsRefusedByName()
        {
            string path = NewPath();
            try
            {
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, new ConfigurationManager(path));
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var args = new CommandArgs().Set("name", "pa").Set("protocol", "telnet").Set("host", "localhost").Set("port", "23")
                    .Set(Ibm3270ConnectionSettings.PrintActionArgument, "sometimes");

                var saved = await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
                Assert.False(saved.Success);
                Assert.Contains("sometimes", saved.Error, StringComparison.Ordinal);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }
    }
}
