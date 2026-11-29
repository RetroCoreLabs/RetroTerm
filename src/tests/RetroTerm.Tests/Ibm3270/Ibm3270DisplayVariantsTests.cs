//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The 3270 displays of Hercules' table besides the 3278 (SDL Hyperion console.c, tttab;
    /// docs\spec\IBM3270\VARIANTS.md section 1.2): the 3279 models 2 to 5, the 3277-2, the
    /// 3179-2 and the 3180-2. What each announces, its screen, its character matrix, and the
    /// 3277's three indicator lights (GA23-0061-2 p. 2-18, appendix C).
    /// </summary>
    public class Ibm3270DisplayVariantsTests
    {
        [Theory]
        [InlineData("IBM-3278-2", "IBM-3278-2-E", 80, 24)]
        [InlineData("IBM-3278-5", "IBM-3278-5-E", 132, 27)]
        [InlineData("IBM-3279-2", "IBM-3279-2-E", 80, 24)]
        [InlineData("IBM-3279-3", "IBM-3279-3-E", 80, 32)]
        [InlineData("IBM-3279-4", "IBM-3279-4-E", 80, 43)]
        [InlineData("IBM-3279-5", "IBM-3279-5-E", 132, 27)]
        [InlineData("IBM-3277-2", "IBM-3277-2", 80, 24)]
        [InlineData("IBM-3179-2", "IBM-3179-2", 80, 24)]
        [InlineData("IBM-3180-2", "IBM-3180-2", 132, 27)]
        public void EachDisplayAnnouncesHerculesNameOnItsOwnScreen(string display, string terminalType, int columns, int rows)
        {
            // Hercules' table has "-E" forms for the 3278 and 3279 only and refuses an IBM- name
            // it does not list; the 3180-2 is 27 x 132 there ("Yes, '5' !!").
            var emulator = new Ibm3270Emulator(display);

            Assert.Equal(terminalType, emulator.TerminalType);
            Assert.Equal(display, emulator.DisplayName);
            Assert.Equal(columns, emulator.AlternateScreenColumns);
            Assert.Equal(rows, emulator.AlternateScreenRows);

            // The connection sends the same name: both come from TerminalTypeFor.
            var connection = (Tn3270Connection)ConnectionFactory.CreateConnection(new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.TN3270,
                Host = "localhost",
                Port = 3270,
                EmulatorType = display,
            });
            Assert.Equal(terminalType, connection.TerminalType);
        }

        [Fact]
        public void A3279LargerThanItsModelIsIbmDynamicButA3277CannotBeLarger()
        {
            Assert.Equal(Ibm3270Emulator.DynamicTerminalType, new Ibm3270Emulator("IBM-3279-2", 100, 40).TerminalType);

            // A larger screen is told to the host in the Query Reply, and a host queries only a
            // terminal that says -E.
            string? problem = Ibm3270Emulator.CheckScreenSize("IBM-3277-2", 100, 40);
            Assert.NotNull(problem);
            Assert.Contains("-E", problem, StringComparison.Ordinal);
            Assert.Throws<ArgumentOutOfRangeException>(() => new Ibm3270Emulator("IBM-3180-2", 140, 30));
            Assert.Null(Ibm3270Emulator.CheckScreenSize("IBM-3180-2", 132, 27));
        }

        [Fact]
        public void AnUnknownDisplayIsRefusedByName()
        {
            var e = Assert.Throws<ArgumentException>(() => new Ibm3270Emulator("IBM-3278-9"));
            Assert.Contains("IBM-3279-2", e.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("IBM-3278-2", 16)]
        [InlineData("IBM-3278-4", 12)]
        [InlineData("IBM-3279-2", 12)]
        [InlineData("IBM-3279-5", 12)]
        public void TheCharacterSetsReplyGivesTheDisplaysMatrix(string display, int points)
        {
            // GA33-3056-0 p. 6-1: "3278 Model 4 and all 3279 models have matrices of 9 points
            // horizontally by 12 points vertically".
            var e = new Ibm3270Emulator(display);
            byte[]? record = null;
            e.DataToSend += r => record = r;

            e.ProcessData(new byte[] { Command3270.WriteStructuredField, 0x00, 0x05, 0x01, 0xFF, 0x02 });

            Assert.NotNull(record);
            int at = 1;
            while (record[at + 3] != 0x85)
            {
                at += (record[at] << 8) | record[at + 1];
            }

            Assert.Equal(9, record[at + 6]);
            Assert.Equal(points, record[at + 7]);
        }

        [Fact]
        public void A3277IsOneColour()
        {
            // docs\spec\IBM3270\MODELS.md: the 3277 is "Mono" [I71].
            Assert.False(new Ibm3270Emulator("IBM-3277-2").Display.Color);
            Assert.True(new Ibm3270Emulator("IBM-3279-2").Display.Color);
        }

        [Fact]
        public async Task A3277ShowsItsLightsAndUpperCaseOnly()
        {
            var (session, _, emulator) = await Open3277();

            // Connected and the keyboard free: only SYSTEM AVAILABLE is on.
            Assert.Equal("SYSTEM AVAILABLE", await session.RunOnSessionThreadAsync(() => emulator.DrawnStatusLine));

            // Lower-case codes from the host are shown as capitals (GA23-0061-2 p. 2-18).
            string row0 = await session.RunOnSessionThreadAsync(() => Core.Terminal.Buffer.ScreenReader.GetRowText(emulator.GetBuffer(), 0));
            Assert.StartsWith("READY ABC", row0, StringComparison.Ordinal);

            // INSERT MODE (p. C-5).
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("INSERT", out _));
            await session.FlushAsync();
            Assert.Equal("SYSTEM AVAILABLE INSERT MODE", await session.RunOnSessionThreadAsync(() => emulator.DrawnStatusLine));

            // A program attention key "disables the keyboard, lights the INPUT INHIBITED indicator,
            // and extinguishes the SYSTEM AVAILABLE indicator" (p. C-7).
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("ENTER", out _));
            await session.FlushAsync();
            Assert.Equal("INPUT INHIBITED", await session.RunOnSessionThreadAsync(() => emulator.DrawnStatusLine));

            // READSCREEN reads the lit lamps from the status row (drawn beside the screen, but the
            // row's text is what a script reads), and the renderer reads the same frame.
            string lights = await session.RunOnSessionThreadAsync(() => Core.Terminal.Buffer.ScreenReader.GetRowText(emulator.GetBuffer(), emulator.StatusRow));
            Assert.StartsWith("INPUT INHIBITED", lights, StringComparison.Ordinal);
            Assert.DoesNotContain("SYSTEM AVAILABLE", lights, StringComparison.Ordinal);
        }

        [Fact]
        public async Task A3277HasItsLampsBesideTheScreenAtIbmsRows()
        {
            // SY27-2314-5 section 6.2.1 and Diagram 6-1: top to bottom SYSTEM AVAILABLE (character
            // row 10 on a Model 2), INSERT MODE (row 12), INPUT INHIBITED (row 14).
            var (session, _, emulator) = await Open3277();
            Assert.Equal(3, emulator.LampCount);
            Assert.Equal(new[] { "SYSTEM AVAILABLE", "INSERT MODE", "INPUT INHIBITED" },
                new[] { emulator.GetLampLabel(0), emulator.GetLampLabel(1), emulator.GetLampLabel(2) });
            Assert.Equal(new[] { 9, 11, 13 }, new[] { emulator.GetLampRow(0), emulator.GetLampRow(1), emulator.GetLampRow(2) });

            // Lit or not comes from the published frame, which the renderer draws.
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("INSERT", out _));
            await session.FlushAsync();
            var frame = await session.RunOnSessionThreadAsync(() =>
            {
                emulator.PublishFrame();
                return emulator.LatestFrame!;
            });
            Assert.True(emulator.IsLampLit(frame, 0));
            Assert.True(emulator.IsLampLit(frame, 1));
            Assert.False(emulator.IsLampLit(frame, 2));

            // No line 25 on a 3277, so no rule above it; a 3278 has no lamps.
            Assert.Equal(-1, emulator.RuleAboveRow);
            Assert.Equal(0, new Ibm3270Emulator("IBM-3278-2").LampCount);
        }

        [Fact]
        public void A3277WithNoConnectionHasEveryLightOff()
        {
            // "If the SYSTEM AVAILABLE light still does not turn on, the terminal is not connected
            // to the system" (GA23-0061-2 p. 5-38).
            var emulator = new Ibm3270Emulator("IBM-3277-2");
            Assert.Equal(string.Empty, emulator.DrawnStatusLine);
        }

        [Fact]
        public void TheModelArgumentTakesEveryDisplay()
        {
            Assert.Equal(ConnectionFactory.Ibm3270Displays, Ibm3270ConnectionSettings.ModelParameter().AllowedValues);
        }

        // A connected 3277 showing READY and "abc" in lower-case EBCDIC (X'81' to X'83'),
        // the keyboard restored and the cursor on row 1.
        internal static async Task<(TerminalSession Session, InMemoryConnection Connection, Ibm3270Emulator Emulator)> Open3277()
        {
            var emulator = new Ibm3270Emulator("IBM-3277-2");
            var session = new TerminalSession(emulator, "Test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            connection.SimulateReceive(new byte[]
            {
                Command3270.EraseWrite, 0xC3,
                Order3270.SetBufferAddress, 0x40, 0x40,
                0xD9, 0xC5, 0xC1, 0xC4, 0xE8, 0x40, 0x81, 0x82, 0x83,
                Order3270.SetBufferAddress, 0xC1, 0x50,
                Order3270.InsertCursor,
            });
            await session.FlushAsync();
            return (session, connection, emulator);
        }
    }
}
