//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;

using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Session;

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
        public async Task SendAfterClearReturnsWhileTheHostHasNotAnswered()
        {
            var (session, _, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);

            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("CLEAR", out _));
            await Within(session.FlushAsync(), "the flush after CLEAR");

            // The host has not answered the Clear: the keyboard waits for it, and the typed text
            // is refused by the 3270 rules. SEND must still return.
            await Within(session.SendInputAsync("LISTC LVL(HERC02)\r", TestContext.Current.CancellationToken), "SEND after CLEAR");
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

            await Within(session.SendInputAsync("LISTC LVL(HERC02)\r", TestContext.Current.CancellationToken), "SEND after CLEAR");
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
