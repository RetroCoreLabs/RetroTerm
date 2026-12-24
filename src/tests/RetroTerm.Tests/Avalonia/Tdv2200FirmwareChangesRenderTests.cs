//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// What the real renderer draws for the TDV 2200 changes of 22 and 23 December 2026, which were
/// tested on the cells but never drawn: STX and ETX, a mode 62 change, and CSI n X over a row end.
/// </summary>
/// <remarks>
/// All three come from the measurement on the 9 S firmware in RetroCore
/// (docs/spec/TDV1200/ROM/measured-open-cases-2026-12-23.txt; BUGS.md B80 and B81): STX switches
/// the video off (5E19 = 01) and ETX on again; a change of mode 62 erases the screen and homes the
/// cursor; CSI n X erases over the end of the row into the next.
/// </remarks>
[Collection("Avalonia")]
public class Tdv2200FirmwareChangesRenderTests
{
    private const char Escape = (char)0x1B;

    private static void Send(TDV2200Emulator emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [AvaloniaFact]
    public void StxBlanksTheDrawnScreenAndEtxBringsTheSameTextBack()
    {
        var emulator = new TDV2200Emulator(80, 25);
        Send(emulator, "HELLO" + "\u0002");

        using (var off = RenderedScreenshot.Capture(emulator, "tdv2200-stx-video-off"))
        {
            Assert.False(off.CellHasInk(0, 0), "STX must blank the screen (9 S: 5E19 = 01)");
            Assert.False(off.CellHasInk(0, 4));
        }

        Send(emulator, "\u0003");

        using var on = RenderedScreenshot.Capture(emulator, "tdv2200-etx-video-on");
        Assert.True(on.CellHasInk(0, 0), "ETX must make the kept text reappear");
        Assert.True(on.CellHasInk(0, 4));
        Assert.False(on.CellHasInk(0, 5));
    }

    [AvaloniaFact]
    public void AModeSixtyTwoChangeErasesTheDrawnScreen()
    {
        var emulator = new TDV2200Emulator(80, 25);
        Send(emulator, Escape + "[5;1H" + "HELLO");

        using (var before = RenderedScreenshot.Capture(emulator, "tdv2200-mode62-before"))
        {
            Assert.True(before.CellHasInk(4, 0), "HELLO must be drawn before the change");
        }

        Send(emulator, Escape + "[62l");   // RetroTerm's 2200 starts with 62 set (state B), so RM is the change

        using var after = RenderedScreenshot.Capture(emulator, "tdv2200-mode62-after");
        Assert.False(after.CellHasInk(4, 0), "a mode 62 change must erase the screen");
        Assert.False(after.CellHasInk(4, 4));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(0, emulator.Cursor.Column);
    }

    [AvaloniaFact]
    public void CsiXErasesOverTheRowEndIntoTheNextRow()
    {
        var emulator = new TDV2200Emulator(80, 25);
        Send(emulator, Escape + "[1;1H" + new string('A', 80));
        Send(emulator, Escape + "[2;1H" + "BBBBBB");
        Send(emulator, Escape + "[1;79H" + Escape + "[5X");   // columns 79, 80, then 1 to 3 of row 2
        Send(emulator, Escape + "[10;40H");   // the cursor off the erased cells, so its block is not read as ink

        using var shot = RenderedScreenshot.Capture(emulator, "tdv2200-csi-x-over-row-end");
        Assert.True(shot.CellHasInk(0, 77), "column 78 is before the erase");
        Assert.False(shot.CellHasInk(0, 78));
        Assert.False(shot.CellHasInk(0, 79));
        Assert.False(shot.CellHasInk(1, 0), "the erase runs on into row 2");
        Assert.False(shot.CellHasInk(1, 2));
        Assert.True(shot.CellHasInk(1, 3), "it stops after five cells");
    }
}
