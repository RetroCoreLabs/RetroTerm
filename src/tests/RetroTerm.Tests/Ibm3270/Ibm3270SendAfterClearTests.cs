//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// SENDKEY IBM.CLEAR and then SEND of a TSO command on a 3270 tab, the steps a session driving
    /// TK5 over MCP ran on 29 November 2026 when terminal_send did not return within 120 s.
    /// </summary>
    /// <remarks>
    /// Each step has a deadline, so a hang fails the test instead of stopping the run.
    /// </remarks>
    public class Ibm3270SendAfterClearTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task SendAfterClearReturnsAtOnceNamingTheLockedKeyboardWhileTheHostIsSilent()
        {
            var (session, connection, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);

            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("CLEAR", out _));
            await Within(session.FlushAsync(), "the flush after CLEAR");

            // The host has not answered the Clear (TK5 on the ISPF menu stays silent for minutes,
            // BUGS.md B29): the keyboard waits for it and would refuse every typed key. SEND must
            // return at once, say nothing was typed and name the lock, and put nothing on the line.
            int sentBefore = connection.GetSentData().Count;
            string? refused = await WithinResult(session.SendInputAsync("LISTC LVL(HERC02)\r", TestContext.Current.CancellationToken), "SEND after CLEAR");
            Assert.NotNull(refused);
            Assert.Contains("keyboard is locked (waiting for the host)", refused, StringComparison.Ordinal);
            Assert.Contains("nothing was typed", refused, StringComparison.Ordinal);
            Assert.Equal(sentBefore, connection.GetSentData().Count);
        }

        [Fact]
        public async Task SendStopsAtTheLockItsOwnEnterCausedAndSaysHowMuchWentIn()
        {
            // "A\rB": the Enter sends A and locks the keyboard; B would be refused, so SEND stops
            // there and says the first two characters went in.
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            int sentBefore = connection.GetSentData().Count;

            string? refused = await WithinResult(session.SendInputAsync("A\rB", TestContext.Current.CancellationToken), "SEND A, Enter, B");
            Assert.NotNull(refused);
            Assert.Contains("only the first 2 characters were typed", refused, StringComparison.Ordinal);
            Assert.Equal(sentBefore + 1, connection.GetSentData().Count);
        }

        [Fact]
        public async Task SendThroughTheRegistryFailsInWordsOnALockedKeyboard()
        {
            // The same rule for MCP and scripts: both run SEND through the registry.
            var (session, _, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            var registry = new RetroTerm.Core.Commands.CommandRegistry();
            RetroTerm.Core.Commands.Builtin.BuiltinCommands.RegisterAll(registry);
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("CLEAR", out _));

            var send = await WithinResult(registry.ExecuteAsync("SEND", session, new RetroTerm.Core.Commands.CommandArgs().Set("text", "LISTC\r"), TestContext.Current.CancellationToken), "SEND");
            Assert.False(send.Success);
            Assert.Contains("3270 keyboard is locked", send.Error, StringComparison.Ordinal);
        }

        [Fact]
        public async Task SendAfterClearAndTheHostsBlankScreenReachesTheHost()
        {
            var (session, connection, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);

            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("CLEAR", out _));
            await Within(session.FlushAsync(), "the flush after CLEAR");
            int sentBefore = connection.GetSentData().Count;

            // TSO answers Clear with a blank screen and the keyboard restored (EW, WCC restore,
            // IC; measured on TK5, HostFilesTests.Cleared).
            connection.SimulateReceive(HostFileTransferCommandTests.Hex("F5 C3 13"));
            await Within(session.FlushAsync(), "the flush after the host's blank screen");

            string? refused = await WithinResult(session.SendInputAsync("LISTC LVL(HERC02)\r", TestContext.Current.CancellationToken), "SEND after CLEAR");
            Assert.Null(refused);
            Assert.True(connection.GetSentData().Count > sentBefore, "Enter sent nothing to the host");
        }

        [Fact]
        public async Task TheReportedStepsThroughTheCommandRegistryAllReturn()
        {
            // The registry is where the MCP tools and the script runner meet (terminal_x runs
            // command X there), so these are the reported MCP calls minus the JSON.
            var (session, _, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            var registry = new RetroTerm.Core.Commands.CommandRegistry();
            RetroTerm.Core.Commands.Builtin.BuiltinCommands.RegisterAll(registry);

            var wait = await WithinResult(registry.ExecuteAsync("WAITFOR", session, new RetroTerm.Core.Commands.CommandArgs().Set("pattern", "READY").Set("timeout", "2000"), TestContext.Current.CancellationToken), "WAITFOR READY");
            Assert.True(wait.Success, wait.Error);

            var clear = await WithinResult(registry.ExecuteAsync("SENDKEY", session, new RetroTerm.Core.Commands.CommandArgs().Set("key", "IBM.CLEAR"), TestContext.Current.CancellationToken), "SENDKEY IBM.CLEAR");
            Assert.True(clear.Success, clear.Error);

            var send = await WithinResult(registry.ExecuteAsync("SEND", session, new RetroTerm.Core.Commands.CommandArgs().Set("text", "LISTC LVL(HERC02)\r"), TestContext.Current.CancellationToken), "SEND");
            Assert.NotNull(send);

            // TK5 has not answered the Clear (HostFilesTests.Ready has no reply queued): the SEND
            // fails in words instead of claiming text went in.
            Assert.False(send.Success);
        }

        private static async Task<T> WithinResult<T>(Task<T> task, string what)
        {
            await Within(task, what);
            return await task;
        }

        private static async Task Within(Task task, string what)
        {
            Task first = await Task.WhenAny(task, Task.Delay(Deadline, TestContext.Current.CancellationToken));
            Assert.True(first == task, what + " did not return within " + Deadline);
            await task;
        }
    }
}
