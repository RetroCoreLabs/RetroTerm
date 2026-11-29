//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using RetroTerm.Core.Session;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// WAITFOR where=tail (the default, on the script and MCP surfaces alike: both run
    /// TerminalSession.WaitForScreenAsync) on a 3270 tab: the tail is the host's screen, never
    /// line 25.
    /// </summary>
    /// <remarks>
    /// Reported 29 November 2026 by a session driving TK5 over MCP: the screen showed READY on
    /// row 0 and nothing else, and terminal_waitfor READY timed out; the dump's last line was line
    /// 25. Line 25 is drawn inside the buffer and is never blank, so the last non-blank row of
    /// the buffer was always line 25.
    /// </remarks>
    public class Ibm3270WaitForTailTests
    {
        [Fact]
        public async Task TsosReadyIsTheTailOfA3270Screen()
        {
            var (session, _, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);

            ScreenWaitResult result = await session.WaitForScreenAsync(new ScreenWaitOptions
            {
                Pattern = "READY",
                MatchType = ScreenMatchType.Literal,
                Where = ScreenMatchWhere.ScreenTail,
                TailRows = 1,
                TimeoutMs = 2000,
            }, TestContext.Current.CancellationToken);

            Assert.True(result.Matched, "the tail was not READY; the screen was:\n" + result.Screen.Text);
        }

        [Fact]
        public async Task Line25IsNotPartOfTheTail()
        {
            var (session, _, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);

            // Whatever line 25 shows now; a tail that included line 25 would match it.
            string line25 = await session.RunOnSessionThreadAsync(() => emulator.DrawnStatusLine.Trim());
            Assert.NotEqual(string.Empty, line25);
            ScreenWaitResult result = await session.WaitForScreenAsync(new ScreenWaitOptions
            {
                Pattern = line25,
                MatchType = ScreenMatchType.Literal,
                Where = ScreenMatchWhere.ScreenTail,
                TailRows = 1,
                TimeoutMs = 300,
            }, TestContext.Current.CancellationToken);

            Assert.False(result.Matched);
        }
    }
}
