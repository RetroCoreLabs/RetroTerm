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
/// TDV 2215: STX, ETX and EOT with Extended Control on, and what STX does to the picture.
/// </summary>
/// <remarks>
/// TDV 2215 Functional Specifications 8.4, "Accepted Codes in the C0-set": STX VIDEO OFF "Blanks the
/// screen without erasing the display memory"; ETX VIDEO ON "Cancels the STX action, makes the text
/// reappear on the screen"; EOT ERASE LINE "Erases the active line, moves the cursor to the
/// beginning of the line". Only HT and ESC are marked "Affected by the EC switch". The 2215
/// firmware agrees: codes 00h-1Fh all go through ctrl_code_table 2973 and only HT tests Extended
/// Control; STX 29B3 sets the video-off bit, EOT 29BF goes to column 1 and clears the whole row
/// (docs/spec/TDV1200/ROM/ghidra-command-lists.md). Until 23 December 2026 the three were taken
/// only in 2115 mode, STX did not blank anything, and EOT erased from the cursor to the end.
/// </remarks>
public class Tdv2215VideoAndEraseLineOutside2115ModeTests
{
    private const char Escape = (char)0x1B;

    private static TDV2215Emulator Build()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        Assert.False(emulator.Is2115CompatibilityMode);
        return emulator;
    }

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
    public void EotWithExtendedControlOnErasesTheWholeRowAndGoesToColumnOne()
    {
        var emulator = Build();
        Send(emulator, Escape + "[3;1H" + "HELLO WORLD" + Escape + "[3;6H" + "\u0004");

        Assert.Equal(2, emulator.Cursor.Row);
        Assert.Equal(0, emulator.Cursor.Column);
        for (int col = 0; col < 11; col++)
        {
            uint code = emulator.Buffer.GetCell(2, col).Codepoint;
            Assert.True(code == 0 || code == ' ', "column " + col + " still holds " + (char)code);
        }
    }

    [Fact]
    public void StxWithExtendedControlOnBlanksThePictureAndKeepsTheText()
    {
        var emulator = Build();
        Send(emulator, "HELLO" + "\u0002");

        Assert.Equal('H', (char)emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.NotEqual('H', PublishedChar(emulator, 0, 0));
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void EtxWithExtendedControlOnBringsTheTextBack()
    {
        var emulator = Build();
        Send(emulator, "HELLO" + "\u0002" + "\u0003");

        Assert.Equal('H', PublishedChar(emulator, 0, 0));
    }

    [Fact]
    public void StxIn2115ModeBlanksThePictureToo()
    {
        var emulator = Build();
        Send(emulator, "HELLO" + Escape + "[66l");
        Assert.True(emulator.Is2115CompatibilityMode);

        Send(emulator, "\u0002");

        Assert.NotEqual('H', PublishedChar(emulator, 0, 0));
        Assert.Equal('H', (char)emulator.Buffer.GetCell(0, 0).Codepoint);
    }
}
