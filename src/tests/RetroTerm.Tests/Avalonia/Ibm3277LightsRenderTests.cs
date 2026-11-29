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
/// The 3277's three indicator lights as drawn: the status row of a 3277 tab (GA23-0061-2 p.
/// 2-18), written to images\rendered\ibm3277-lights.png.
/// </summary>
[Collection("Avalonia")]
public class Ibm3277LightsRenderTests
{
    [AvaloniaFact]
    public async System.Threading.Tasks.Task TheLightThatIsOnIsDrawnAndTheOthersAreDim()
    {
        var (session, _, emulator) = await Ibm3270DisplayVariantsTests.Open3277();
        await session.FlushAsync();

        using var shot = RenderedScreenshot.Capture(emulator, "ibm3277-lights");

        // SYSTEM AVAILABLE is on: reverse video, so its blank between the words is lit too.
        int row = emulator.StatusRow;
        // A blank cell is one flat colour, so it has no "ink"; its colour is what tells. The
        // brightest pixel is no use here: the white line above the status row runs through
        // these cells, so the colour that fills most of the cell is used instead.
        var lit = shot.DominantColorInCell(row, 7);
        Assert.True(lit.Red + lit.Green + lit.Blue > 300, "the blank inside SYSTEM AVAILABLE is lit when the light is on");

        // INPUT INHIBITED is off: its letters are drawn (dim) on dark, the blank between its
        // words is dark.
        Assert.True(shot.CellHasInk(row, 21));
        var behind = shot.DominantColorInCell(row, 21);
        Assert.True(behind.Red + behind.Green + behind.Blue < 100, "a light that is off is not reverse video");
        var dark = shot.DominantColorInCell(row, 26);
        Assert.True(dark.Red + dark.Green + dark.Blue < 100, "the blank inside INPUT INHIBITED is dark when the light is off");

        // The host's text, in capitals.
        Assert.True(shot.CellHasInk(0, 0));
    }
}
