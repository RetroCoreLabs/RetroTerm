//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The TDV 2200/9 S graphics board (TD720) answers <c>ESC " 17 h</c> with its ROM text and a CR,
/// and only when the board is fitted.
/// </summary>
/// <remarks>
/// The reply is read from the board's ROM (U61, 067141; Ghidra program TDV2200-graphics): the
/// <c>ESC " n h</c> table at <c>0430 + 2n</c> sends n = 17 to <c>04F3</c>, which sends the text at
/// <c>0EFE</c> up to its zero byte and then the CR set at reset. NOTIS-BG sends exactly the bytes
/// fed below at start-up and prints "This terminal has no graphic option" when nothing answers
/// (NDInsight session, from the BG-UI2 code and a capture).
/// RetroTerm sends the ROM text only up to the version; the copyright line after it is left out
/// (Ronny, 6 December 2026). NOTIS-BG C04 on D102 started with graphics on that shorter reply.
/// </remarks>
public class Tdv2200GraphicsBoardIdentifyTests
{
    private const string RomText = "TD720 FW067 V1.4";

    // US ESC " 1 7 h, as NOTIS-BG sends it.
    private static readonly byte[] NotisBgProbe = { 0x1F, 0x1B, 0x22, 0x31, 0x37, 0x68 };

    private static (TDV2200Emulator Emulator, List<byte[]> Sent) Build()
    {
        var emulator = new TDV2200Emulator(80, 24);
        var sent = new List<byte[]>();
        emulator.DataToSend += bytes => sent.Add(bytes);
        return (emulator, sent);
    }

    [Fact]
    public void WithTheBoardFittedTheProbeIsAnsweredWithTheRomTextAndCr()
    {
        var (emulator, sent) = Build();

        emulator.ProcessData(NotisBgProbe);

        Assert.Single(sent);
        Assert.Equal(RomText + "\r", Encoding.ASCII.GetString(sent[0]));
    }

    [Fact]
    public void TheBoardIsFittedByDefault()
    {
        var (emulator, _) = Build();

        Assert.True(emulator.GraphicsBoardFitted);
    }

    [Fact]
    public void WithoutTheBoardTheProbeIsNotAnswered()
    {
        var (emulator, sent) = Build();
        emulator.GraphicsBoardFitted = false;

        emulator.ProcessData(NotisBgProbe);

        Assert.Empty(sent);
    }

    [Fact]
    public void OtherNumbersAreNotAnsweredWithTheRomText()
    {
        // ESC " 16 h and ESC " 18 h sit on either side of 17 in the board's table; neither is the
        // identify request.
        var (emulator, sent) = Build();

        emulator.ProcessData(new byte[] { 0x1B, 0x22, 0x31, 0x36, 0x68, 0x1B, 0x22, 0x31, 0x38, 0x68 });

        for (int i = 0; i < sent.Count; i++)
        {
            Assert.DoesNotContain("TD720", Encoding.ASCII.GetString(sent[i]));
        }
    }
}
