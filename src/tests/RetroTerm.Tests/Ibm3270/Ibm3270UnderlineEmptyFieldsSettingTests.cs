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
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The per-connection setting "underline empty input fields" (Ronny, 30 November 2026): off by
    /// default, a TN3270 display setting only, taken by CONNSAVE and CONNECT under the one argument
    /// underline_empty_fields, and put on the terminal by the one rule every way of opening uses
    /// (Ibm3270ConnectionSettings.ApplyToSession). What it draws is Ibm3270UnderscoreRenderTests.
    /// </summary>
    public class Ibm3270UnderlineEmptyFieldsSettingTests
    {
        private static string NewPath() =>
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermUnderline-" + Guid.NewGuid().ToString("N") + ".json");

        private static async Task<CommandResult> SaveAsync(string path, string emulator, string? value)
        {
            // Loaded first, so a second save of the same name updates the stored connection.
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            var registry = new CommandRegistry();
            ConnectionCommands.RegisterAll(registry, manager);
            using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
            var args = new CommandArgs().Set("name", "uf").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                .Set("emulator", emulator);
            if (value != null)
            {
                args.Set(Ibm3270ConnectionSettings.UnderlineEmptyFieldsArgument, value);
            }

            return await registry.ExecuteAsync("CONNSAVE", session, args, TestContext.Current.CancellationToken);
        }

        private static async Task<HostConfiguration> ReadAsync(string path)
        {
            var reread = new ConfigurationManager(path);
            await reread.LoadAsync();
            return ConnectionCommands.FindByName(reread, "uf")!;
        }

        [Fact]
        public async Task ItIsOffUnlessTheConnectionAsksAndCanBeSavedOnAndOff()
        {
            string path = NewPath();
            try
            {
                Assert.True((await SaveAsync(path, "IBM-3278-2", null)).Success);
                HostConfiguration stored = await ReadAsync(path);
                Assert.Null(stored.Ibm3270UnderlineEmptyInputFields);
                Assert.False(stored.ToConnectionParameters().Ibm3270UnderlineEmptyInputFields);

                CommandResult on = await SaveAsync(path, "IBM-3278-2", "true");
                Assert.True(on.Success, on.Error);
                stored = await ReadAsync(path);
                Assert.True(stored.Ibm3270UnderlineEmptyInputFields);
                Assert.True(stored.ToConnectionParameters().Ibm3270UnderlineEmptyInputFields);
                Assert.True(stored.Clone().Ibm3270UnderlineEmptyInputFields);

                Assert.True((await SaveAsync(path, "IBM-3278-2", "false")).Success);
                Assert.Null((await ReadAsync(path)).Ibm3270UnderlineEmptyInputFields);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public async Task APrinterRefusesIt()
        {
            string path = NewPath();
            try
            {
                CommandResult refused = await SaveAsync(path, "IBM-3287-1", "true");
                Assert.False(refused.Success);
                Assert.Contains(Ibm3270ConnectionSettings.UnderlineEmptyFieldsArgument, refused.Error, StringComparison.Ordinal);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void TheConnectionPutsItOnTheTerminalAndTakesItOffAgain()
        {
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "test");
            Assert.False(emulator.UnderlineEmptyInputFields);

            Ibm3270ConnectionSettings.ApplyToSession(session, new RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters
            {
                Ibm3270UnderlineEmptyInputFields = true,
            });
            Assert.True(emulator.UnderlineEmptyInputFields);

            Ibm3270ConnectionSettings.ApplyToSession(session, null);
            Assert.False(emulator.UnderlineEmptyInputFields);
        }
    }
}
