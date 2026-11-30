//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.Oracle;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Commands
{
    /// <summary>
    /// WAITSCREEN, the script and MCP command that waits for a named host screen (Ronny,
    /// 30 November 2026). The host's side is the records TK5 sent in the tso-ready recording
    /// (23 November 2026), handed to a session one at a time; no s3270 and no machine.
    /// </summary>
    /// <remarks>
    /// Nothing here sleeps and then looks. A wait that must succeed is started first and the
    /// records are fed until it ends; a wait that must fail is run with timeout=0, which checks
    /// the screen once and then gives up, so its answer does not depend on the clock.
    /// </remarks>
    public class WaitScreenCommandTests
    {
        // The 3270 records the host sent in a recording, in order.
        private static List<byte[]> HostRecords(string name)
        {
            HostRecording recording = HostRecording.Load(Path.Combine(AppContext.BaseDirectory, "Oracle", "Recordings", name + ".txt"));
            var records = new List<byte[]>();
            for (int i = 0; i < recording.Lines.Count; i++)
            {
                RecordingLine line = recording.Lines[i];
                if (line.Kind == RecordingLineKind.Host && line.Unit!.Kind == TelnetUnitKind.Record)
                {
                    records.Add(line.Unit.Payload);
                }
            }

            return records;
        }

        private static async Task<(TerminalSession Session, InMemoryConnection Connection)> OpenAsync()
        {
            var session = new TerminalSession(new Ibm3270Emulator(2), "Test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            return (session, connection);
        }

        private static async Task FeedAsync(TerminalSession session, InMemoryConnection connection, byte[] record)
        {
            connection.SimulateReceive(record);
            await session.FlushAsync();
        }

        // What the screen is now, by the same recogniser, read the way a test reads it.
        private static async Task<HostScreen> ScreenNowAsync(TerminalSession session)
        {
            ScreenSnapshot snapshot = await session.ReadScreenAsync(stripTrailingBlanks: false);
            string[] all = snapshot.Text.Split('\n');
            var rows = new List<string>();
            for (int r = 0; r < all.Length - 1; r++)
            {
                rows.Add(all[r]); // the last row is line 25, the terminal's own
            }

            return HostScreenRecogniser.Recognise(rows, snapshot.CursorRow);
        }

        private static Task<CommandResult> WaitScreen(TerminalSession session, string screen, int timeoutMs) =>
            new WaitScreenCommand().ExecuteAsync(session,
                new CommandArgs().Set("screen", screen).Set("timeout", timeoutMs.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                TestContext.Current.CancellationToken);

        [Fact]
        public async Task WaitScreenReadyEndsWhenTheRecordedReadyArrives()
        {
            var (session, connection) = await OpenAsync();
            List<byte[]> records = HostRecords("tso-ready");

            Task<CommandResult> run = WaitScreen(session, "READY", 20_000);
            int fed = 0;
            while (!run.IsCompleted && fed < records.Count)
            {
                await FeedAsync(session, connection, records[fed]);
                fed++;

                // One more round on the pump: the wait checks the screen there after each change.
                await session.RunOnSessionThreadAsync(() => 0);
            }

            CommandResult result = await run;
            Assert.True(result.Success, result.Error);
            Assert.Equal("READY", result.CaptureValue);
            // The screen returned is the one that passed: READY on a row of its own (after the
            // blank of its field attribute), not a screen the host wrote after it.
            string[] lines = result.Output!.Split('\n');
            bool ready = false;
            for (int i = 0; i < lines.Length; i++)
            {
                ready |= lines[i].Trim() == "READY";
            }

            Assert.True(ready, result.Output);
        }

        [Fact]
        public async Task AtTheIspfMenuWaitScreenReadyFailsAndSaysIspf()
        {
            var (session, connection) = await OpenAsync();
            List<byte[]> records = HostRecords("tso-ready");
            int fed = 0;
            while (await ScreenNowAsync(session) != HostScreen.Ispf)
            {
                Assert.True(fed < records.Count, "the recording never showed the ISPF menu");
                await FeedAsync(session, connection, records[fed]);
                fed++;
            }

            CommandResult notReady = await WaitScreen(session, "READY", 0);
            Assert.False(notReady.Success);
            Assert.True(notReady.TimedOut);
            Assert.Contains("waiting for the READY screen; the screen showing is ISPF.", notReady.Error);

            CommandResult ispf = await WaitScreen(session, "ispf", 0);
            Assert.True(ispf.Success, ispf.Error);
            Assert.Equal("ISPF", ispf.CaptureValue);
        }

        [Fact]
        public async Task OnTheHerculesBannerTheFailureSaysUnknown()
        {
            var (session, connection) = await OpenAsync();
            await FeedAsync(session, connection, HostRecords("tso-ready")[0]);

            CommandResult result = await WaitScreen(session, "LOGON", 0);
            Assert.False(result.Success);
            Assert.Contains("the screen showing is UNKNOWN.", result.Error);
        }

        [Fact]
        public void TheScriptParserRefusesAnUnknownScreenAndListsTheNames()
        {
            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);

            ParsedScript bad = new ScriptParser(registry).Parse("WAITSCREEN READDY");
            Assert.NotEmpty(bad.Errors);
            Assert.Contains("'screen' must be one of READY, MORE, LOGON, PASSWORD, ISPF, RFE, RPF, BLANK, got 'READDY'", bad.Errors[0].ToString());

            ParsedScript good = new ScriptParser(registry).Parse("WAITSCREEN READY timeout=5000 ontimeout=lost\nLABEL lost");
            Assert.Empty(good.Errors);
        }

        [Fact]
        public async Task ATabThatIsNotA3270IsRefusedInWords()
        {
            var session = new TerminalSession(new VT100Emulator(80, 24), "Test");
            CommandResult result = await WaitScreen(session, "READY", 0);
            Assert.False(result.Success);
            Assert.Contains("needs an IBM 3270 tab", result.Error);
        }
    }
}
