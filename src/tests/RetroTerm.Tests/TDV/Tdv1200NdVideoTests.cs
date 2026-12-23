//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Rendering;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// NDVIDEO on the TDV 1200: <c>CSI n DEL</c>, alpha video on and off.
/// </summary>
/// <remarks>
/// ND-12054-1 section 2.8 table: "CSI n/p | &lt;7F&gt; | NDVIDEO | Alpha video on/off". Section
/// 5.59: "HEX SEQUENCE: 7F ... DEFAULT: n=0 ... 0 Turn on alpha video, 1 Turn off alpha video".
/// Until 23 December 2026 a DEL inside a CSI ruined the sequence (and swallowed the byte after it
/// up to the next final), and the alpha picture could not be switched off (docs/BUGS.md B36).
/// </remarks>
public class Tdv1200NdVideoTests
{
    private const char Escape = (char)0x1B;
    private const char Del = (char)0x7F;

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    private static char PublishedChar(TDVEmulatorBase emulator, int row, int column)
    {
        ScreenFrame? frame = emulator.AcquireFrame();
        Assert.NotNull(frame);
        try
        {
            return (char)frame[row, column].Codepoint;
        }
        finally
        {
            emulator.ReleaseFrame(frame);
        }
    }

    [Fact]
    public void Ndvideo1TurnsTheAlphaPictureOffAndKeepsTheText()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, "HELLO" + Escape + "[1" + Del);

        Assert.True(emulator.AlphaVideoOff);
        Assert.Equal('H', (char)emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.NotEqual('H', PublishedChar(emulator, 0, 0));
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("")]
    public void Ndvideo0OrNoNumberTurnsItOnAgain(string parameter)
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, "HELLO" + Escape + "[1" + Del + Escape + "[" + parameter + Del);

        Assert.False(emulator.AlphaVideoOff);
        Assert.Equal('H', PublishedChar(emulator, 0, 0));
    }

    [Fact]
    public void TheByteAfterTheDelIsTextAgain()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, Escape + "[0" + Del + "AB");

        Assert.Equal('A', (char)emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal('B', (char)emulator.Buffer.GetCell(0, 1).Codepoint);
    }

    [Fact]
    public void ANumberTheManualDoesNotDefineIsNotActedOn()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, Escape + "[2" + Del);

        Assert.False(emulator.AlphaVideoOff);
        Assert.NotEmpty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void ResetTurnsTheAlphaVideoOn()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, Escape + "[1" + Del);

        emulator.ResetToInitialState();

        Assert.False(emulator.AlphaVideoOff);
    }
}
