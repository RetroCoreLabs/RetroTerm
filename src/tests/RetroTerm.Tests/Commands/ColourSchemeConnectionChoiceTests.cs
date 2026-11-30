//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

using Xunit;

namespace RetroTerm.Tests.Commands
{
    /// <summary>
    /// colour_scheme on CONNECT, CONNSAVE and terminal_open (Ronny, 30 November 2026): one
    /// declaration (Ibm3270ConnectionSettings.TabParameters) and one reader (ReadChoices), so all
    /// three take the same names and refuse the same ones with the same words.
    /// </summary>
    /// <remarks>
    /// The user's own schemes come from a store in a folder of its own under %TEMP%, never the
    /// real one.
    /// </remarks>
    public sealed class ColourSchemeConnectionChoiceTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "rtt-scheme-choice-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private ColourSchemeStore NewStore() => new ColourSchemeStore(Path.Combine(_dir, "colour-schemes"));

        private static CommandArgs Scheme(string name) =>
            new CommandArgs(new Dictionary<string, string> { [Ibm3270ConnectionSettings.ColourSchemeArgument] = name });

        [Fact]
        public void TheArgumentIsDeclaredOnceWhereConnectConnsaveAndTerminalOpenReadTheirSettings()
        {
            CommandParameter[] declared = Ibm3270ConnectionSettings.TabParameters();
            int found = 0;
            for (int i = 0; i < declared.Length; i++)
            {
                if (declared[i].Name == "colour_scheme")
                {
                    found++;
                    Assert.Equal(CommandParameterType.String, declared[i].Type);
                    Assert.False(declared[i].Required);
                }
            }

            Assert.Equal(1, found);
        }

        [Fact]
        public void A3270TakesA3270SchemeInItsOwnSpelling()
        {
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(Scheme("amber"), ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out Ibm3270Choices choices, NewStore()));
            Assert.True(choices.ColourSchemeGiven);
            Assert.Equal("Amber", choices.ColourScheme);

            var parameters = new ConnectionFactory.ConnectionParameters();
            choices.ApplyTo(parameters);
            Assert.Equal("Amber", parameters.ColourScheme);
            Assert.Null(parameters.ForegroundColor);
        }

        [Fact]
        public void A3270RefusesATextSchemeAndListsThe3270Ones()
        {
            string? problem = Ibm3270ConnectionSettings.ReadChoices(Scheme("White"), ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _, NewStore());
            Assert.NotNull(problem);
            Assert.StartsWith("'colour_scheme' White is not a 3270 colour scheme; there are ", problem, StringComparison.Ordinal);
            Assert.Contains(Ibm3270ColourSchemes.Ibm3279Name, problem, StringComparison.Ordinal);
            Assert.Contains("Background only", problem, StringComparison.Ordinal);
        }

        [Fact]
        public void ATextTerminalTakesATextSchemeAndItsTwoColours()
        {
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(Scheme("white"), ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices, NewStore()));
            Assert.Equal("White", choices.ColourScheme);

            var config = new HostConfiguration { EmulatorType = "VT100", Protocol = "telnet" };
            choices.ApplyTo(config);
            Assert.Equal("White", config.ColourScheme);
            Assert.Equal("#F8F8F8", config.ForegroundColor);
            Assert.Equal("#000000", config.BackgroundColor);
        }

        [Fact]
        public void ATextTerminalRefusesA3270SchemeAndListsTheTextOnes()
        {
            string? problem = Ibm3270ConnectionSettings.ReadChoices(Scheme("IBM 3279 bright"), ConnectionFactory.ProtocolType.Telnet, "VT100", out _, NewStore());
            Assert.NotNull(problem);
            Assert.StartsWith("'colour_scheme' IBM 3279 bright is not a text terminal colour scheme; there are ", problem, StringComparison.Ordinal);
            Assert.Contains("White", problem, StringComparison.Ordinal);
        }

        [Fact]
        public void AUserSchemeIsTakenAndListed()
        {
            ColourSchemeStore store = NewStore();
            Assert.NotNull(store.TryCreate(ColourSchemeFamily.Text, "Night shift", out string? error));
            Assert.Null(error);

            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(Scheme("night shift"), ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices, store));
            Assert.Equal("Night shift", choices.ColourScheme);

            string? problem = Ibm3270ConnectionSettings.ReadChoices(Scheme("Day shift"), ConnectionFactory.ProtocolType.Telnet, "VT100", out _, store);
            Assert.Contains("Night shift", problem, StringComparison.Ordinal);

            // A text scheme is not a 3270 one, whoever made it.
            Assert.NotNull(Ibm3270ConnectionSettings.ReadChoices(Scheme("Night shift"), ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _, store));
        }

        [Fact]
        public void APrinterTakesNoScheme()
        {
            string? problem = Ibm3270ConnectionSettings.ReadChoices(Scheme("Amber"), ConnectionFactory.ProtocolType.TN3270, ConnectionFactory.Ibm3287, out _, NewStore());
            Assert.Equal("'colour_scheme' is for a terminal screen, not a printer", problem);
        }

        [Fact]
        public void ConnshowSaysTheSchemeForA3270AndForATextTerminal()
        {
            var text = new HostConfiguration { EmulatorType = "VT100", Protocol = "telnet", ColourScheme = "White" };
            var sb = new StringBuilder();
            Ibm3270ConnectionSettings.Describe(text, sb);
            Assert.Contains("colour scheme: White\n", sb.ToString(), StringComparison.Ordinal);

            var none = new HostConfiguration { EmulatorType = "VT100", Protocol = "telnet" };
            sb.Clear();
            Ibm3270ConnectionSettings.Describe(none, sb);
            Assert.Contains("colour scheme: none", sb.ToString(), StringComparison.Ordinal);

            var display = new HostConfiguration { EmulatorType = "IBM-3278-2", Protocol = "tn3270", ColourScheme = "Amber" };
            sb.Clear();
            Ibm3270ConnectionSettings.Describe(display, sb);
            Assert.Contains("colour scheme: Amber\n", sb.ToString(), StringComparison.Ordinal);
        }
    }
}
