//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2200 answers the host's questions as its firmware does, and the VT, ANSI and xterm
/// terminals keep answering theirs.
/// </summary>
/// <remarks>
/// Ronny's decision, 7 December 2026, after the shared TDV 2200 spec (measured on the firmware)
/// showed the real terminal sends nothing for CSI c, ESC Z, CSI 5 n and CSI x, and answers CSI 6 n
/// with two digits a number. The replies RetroTerm used to send were VT and xterm style. He asked
/// that the VT, ANSI and xterm emulations still respond, which is the second half of this file.
/// </remarks>
public class Tdv2200RepliesFollowTheFirmwareTests
{
    [Theory]
    [InlineData("\u001b[c")]
    [InlineData("\u001b[0c")]
    [InlineData("\u001bZ")]
    [InlineData("\u001b[5n")]
    [InlineData("\u001b[x")]
    [InlineData("\u001b[1x")]
    public void TheTdv2200SendsNothingForTheQuestionsItsFirmwareLeavesUnanswered(string query)
    {
        string sent = Send("TDV2200", query);

        Assert.Equal(string.Empty, sent);
    }

    [Fact]
    public void TheTdv2200ReportsTheCursorWithTwoDigitsANumber()
    {
        // Spec case B-csi-6n-r3c7: three VT, seven spaces, CSI 6 n gives ESC [ 04 ; 08 R.
        string sent = Send("TDV2200", "\u000b\u000b\u000b       \u001b[6n");

        Assert.Equal("\u001b[04;08R", sent);
    }

    [Theory]
    [InlineData("VT100")]
    [InlineData("VT102")]
    [InlineData("VT220")]
    [InlineData("VT320")]
    [InlineData("VT420")]
    [InlineData("ANSI")]
    [InlineData("XTERM")]
    public void TheVtAnsiAndXtermTerminalsStillAnswer(string terminal)
    {
        Assert.StartsWith("\u001b[?", Send(terminal, "\u001b[c"));
        Assert.Equal("\u001b[0n", Send(terminal, "\u001b[5n"));
        Assert.Equal("\u001b[1;1R", Send(terminal, "\u001b[6n"));
    }

    private static string Send(string terminal, string bytes)
    {
        TerminalEmulatorBase emulator = EmulatorFactory.CreateEmulator(terminal, 80, 25);
        var sent = new List<byte>();
        emulator.DataToSend += data => sent.AddRange(data);
        emulator.ProcessData(Encoding.ASCII.GetBytes(bytes));
        return Encoding.ASCII.GetString(sent.ToArray());
    }
}
