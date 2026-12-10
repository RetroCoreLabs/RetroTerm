//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Graphics;

using Xunit;

namespace RetroTerm.Tests.Terminal.Graphics;

/// <summary>
/// Text written in xterm/VT340 Tektronix mode goes into the picture at the alpha cursor, at the size
/// in force, not into the VT text grid (decided 10 December 2026, TektronixTextLayer). vttest's
/// "Hello World in each font" showed nothing before: the text went into the grid at one size and
/// vttest's CSI 2 J erased it.
/// </summary>
public class TektronixTextLayerTests
{
    private static TerminalEmulatorBase TekXterm()
    {
        var e = (TerminalEmulatorBase)EmulatorFactory.CreateEmulator("XTERM", 80, 24, 1000);
        e.ProcessData(new byte[] { 0x1B, 0x5B, 0x3F, 0x33, 0x38, 0x68, 0x1B, 0x0C });   // CSI ? 38 h, ESC FF
        return e;
    }

    [Fact]
    public void PrintedCharactersGoIntoThePictureAtTheAlphaCursor()
    {
        var e = TekXterm();
        e.ProcessData(Encoding.ASCII.GetBytes("AB"));

        var copy = new TektronixCharacter[4];
        Assert.Equal(2, e.TektronixText!.CopyTo(ref copy));
        Assert.Equal((uint)'A', copy[0].Codepoint);
        Assert.Equal(0, copy[0].X);
        Assert.Equal(34 * 88, copy[0].Y);
        Assert.Equal(56, copy[1].X);
        Assert.NotEqual((uint)'A', e.GetBuffer().GetCell(0, 0).Codepoint);
    }

    [Fact]
    public void EachCharacterKeepsTheSizeItWasWrittenIn()
    {
        var e = TekXterm();
        e.ProcessData(new byte[] { (byte)'L', 0x1B, (byte)';', (byte)'s' });

        var copy = new TektronixCharacter[4];
        e.TektronixText!.CopyTo(ref copy);
        Assert.Equal(0, copy[0].Size);
        Assert.Equal(3, copy[1].Size);
    }

    [Fact]
    public void PageErasesTheText()
    {
        var e = TekXterm();
        e.ProcessData(Encoding.ASCII.GetBytes("AB"));
        e.ProcessData(new byte[] { 0x1B, 0x0C });
        Assert.Equal(0, e.TektronixText!.Count);
    }
}
