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

using RetroTerm.Core.Commands.Builtin;

using Xunit;

namespace RetroTerm.Tests.Oracle
{
    /// <summary>
    /// The screen recogniser on the recorded TK5 screens: every recording is played to RetroTerm
    /// (HostStreamReplay, no s3270 needed) and the screen after each host record is named.
    /// </summary>
    /// <remarks>
    /// The expected names were set by reading each screen of the replay, not by running the
    /// recogniser first (30 November 2026).
    /// </remarks>
    public class HostScreenRecogniserTests
    {
        private static async Task<List<OracleScreen>> ScreensAsync(string name)
        {
            HostRecording recording = HostRecording.Load(Path.Combine(AppContext.BaseDirectory, "Oracle", "Recordings", name + ".txt"));
            await using var client = new RetroTermOracleClient(recording);
            ReplayResult result = await HostStreamReplay.RunAsync(recording, client);
            return result.Screens;
        }

        private static HostScreen Name(OracleScreen screen) =>
            HostScreenRecogniser.Recognise(screen.Lines, screen.CursorAddress / screen.Columns);

        [Fact]
        public async Task EveryScreenOfTheTsoReadyRecordingHasTheRightName()
        {
            List<OracleScreen> screens = await ScreensAsync("tso-ready");
            HostScreen[] expected =
            {
                HostScreen.Unknown,    // 0 the Hercules banner before the logon panel
                HostScreen.Logon,      // 1 "Logon ===>"
                HostScreen.Blank,      // 2
                HostScreen.Blank,      // 3 (keyboard locked: the query reply is outstanding)
                HostScreen.Password,   // 4 ENTER CURRENT PASSWORD FOR HERC03-
                HostScreen.MoreOutput, // 5 the welcome box, then ***
                HostScreen.Blank,      // 6
                HostScreen.Blank,      // 7
                HostScreen.Unknown,    // 8 the fortune text, before its ***
                HostScreen.MoreOutput, // 9 ***
                HostScreen.Blank,      // 10
                HostScreen.Ispf,       // 11 ISPF primary option menu
                HostScreen.Ready,      // 12 READY
                HostScreen.Blank,      // 13 after Clear
                HostScreen.Ready,      // 14 TIME, its answer, READY
                HostScreen.Blank,      // 15
                HostScreen.Ready,      // 16 LISTCAT output, READY
                HostScreen.Logon,      // 17 logged off: the logon panel again
            };

            var actual = new HostScreen[screens.Count];
            for (int i = 0; i < screens.Count; i++)
            {
                actual[i] = Name(screens[i]);
            }

            Assert.Equal(expected, actual);
        }

        [Fact]
        public async Task TheFullScreenProgramsOfTheIspfRecordingAreIspfRfeAndRpf()
        {
            List<OracleScreen> screens = await ScreensAsync("ispf-3278t");

            // Indexes read from the replay: 11 primary menu, 12 terminal settings, 18 RFE,
            // 19 RFE DSLIST, 23 Additional applications, 25 RPF Main menu, 26 RPF Browse,
            // 32 REVIEW entry panel, 33 a data set in REVIEW, 36 the tutorial, 29 the RPF
            // end message with ***, 43 READY.
            Assert.Equal(HostScreen.Ispf, Name(screens[11]));
            Assert.Equal(HostScreen.Ispf, Name(screens[12]));
            Assert.Equal(HostScreen.Rfe, Name(screens[18]));
            Assert.Equal(HostScreen.Rfe, Name(screens[19]));
            Assert.Equal(HostScreen.Ispf, Name(screens[23]));
            Assert.Equal(HostScreen.Rpf, Name(screens[25]));
            Assert.Equal(HostScreen.Rpf, Name(screens[26]));
            Assert.Equal(HostScreen.Rfe, Name(screens[32]));
            Assert.Equal(HostScreen.Ispf, Name(screens[36]));
            Assert.Equal(HostScreen.MoreOutput, Name(screens[29]));
            Assert.Equal(HostScreen.Ready, Name(screens[43]));
        }

        [Fact]
        public async Task TheRevEditScreensOfTheEditorRecordingAreRfe()
        {
            List<OracleScreen> screens = await ScreensAsync("ispf-editor");

            // 25 REVEDIT entry panel, 27 a member being edited, 28 DATA SAVED, 16 ATTRIB ... READY.
            Assert.Equal(HostScreen.Rfe, Name(screens[25]));
            Assert.Equal(HostScreen.Rfe, Name(screens[27]));
            Assert.Equal(HostScreen.Rfe, Name(screens[28]));
            Assert.Equal(HostScreen.Ready, Name(screens[16]));
        }

        [Fact]
        public async Task ScreensNoRuleCoversAreUnknown()
        {
            // The TSO 3270 VDU test program (termtest, screen 14) and the oversize test pattern.
            List<OracleScreen> termtest = await ScreensAsync("termtest");
            Assert.Equal(HostScreen.Unknown, Name(termtest[14]));
            List<OracleScreen> oversize = await ScreensAsync("oversize");
            Assert.Equal(HostScreen.Unknown, Name(oversize[0]));
        }

        [Fact]
        public void ReadyAboveTheCursorWinsAndTextUnderIsIgnored()
        {
            Assert.Equal(HostScreen.Ready, HostScreenRecogniser.Recognise(new[] { "READY", "IND$FILE", "" }, 1));
            Assert.Equal(HostScreen.Unknown, HostScreenRecogniser.Recognise(new[] { "NOT READY", "", "" }, 1));
            Assert.Equal(HostScreen.Blank, HostScreenRecogniser.Recognise(new[] { "", "  ", "" }, 0));
        }
    }
}
