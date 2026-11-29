//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia.Headless.XUnit;

using RetroTerm.Tests.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The 3277's three indicators as drawn: small boxes at the right edge of the tube, level with
/// character rows 10, 12 and 14, with their labels on the bezel beside them (SY27-2314-5 section
/// 6.2.1 and Diagram 6-1). Written to images\rendered\ibm3277-lights.png.
/// </summary>
[Collection("Avalonia")]
public class Ibm3277LightsRenderTests
{
    [AvaloniaFact]
    public async System.Threading.Tasks.Task TheLampThatIsOnIsABlipBesideTheScreenAndLine25IsEmpty()
    {
        var (session, _, emulator) = await Ibm3270DisplayVariantsTests.Open3277();
        await session.FlushAsync();

        using var shot = RenderedScreenshot.Capture(emulator, "ibm3277-lights");

        // The picture is wider than the 80 columns by the lamp panel.
        Assert.True(shot.Width > 80 * shot.CellWidth + 1, "a panel is drawn beside the screen");

        // The column just right of the screen is the tube's edge, where the blips are. SYSTEM
        // AVAILABLE (row index 9) is on, INSERT MODE (11) and INPUT INHIBITED (13) are off.
        var on = shot.BrightestColorInCell(9, 80);
        Assert.True(on.Red + on.Green + on.Blue > 150, "SYSTEM AVAILABLE's blip is lit");
        Assert.True(shot.CellHasInk(9, 80), "the blip is a box inside the cell, not the whole cell");
        var off = shot.BrightestColorInCell(13, 80);
        Assert.True(off.Red + off.Green + off.Blue < 100, "INPUT INHIBITED's blip is dark");

        // The labels are printed on the bezel.
        Assert.True(shot.CellHasInk(9, 82), "the label beside SYSTEM AVAILABLE");

        // Line 25 draws nothing on a 3277: the lit lamps' names there are for READSCREEN only.
        for (int column = 0; column < 20; column++)
        {
            Assert.False(shot.CellHasInk(emulator.StatusRow, column), "line 25 column " + column);
        }

        // The host's text, in capitals.
        Assert.True(shot.CellHasInk(0, 0));
    }
}
