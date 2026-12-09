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
/// The TDV 2200's 16 national positions drawn through the real renderer, in the default
/// nationality (Norwegian) and after CSI 5 U (US ASCII), as the firmware's national table gives
/// them (main board ROM U93 2A2C; Ronny, 9 December 2026: follow the ROM).
/// </summary>
[Collection("Avalonia")]
public class Tdv2200NationalRenderTests
{
    private const string Positions = "#$%&'@[\\]^_`{|}~";

    [AvaloniaFact]
    public void NorwegianAndUsAsciiDrawTheirOwnPictures()
    {
        var emulator = new TDV2200Emulator(40, 4);

        // Row 0 in the set-up nationality, Norwegian; row 1 after CSI 5 U, US ASCII.
        emulator.ProcessData(Encoding.ASCII.GetBytes(Positions + "\r\n\u001b[5U" + Positions));

        using var shot = RenderedScreenshot.Capture(emulator, "tdv2200-national-no-us");

        // Every position draws something in both rows.
        for (int col = 0; col < Positions.Length; col++)
        {
            Assert.True(shot.CellHasInk(0, col), "Norwegian column " + col + " drew nothing");
            Assert.True(shot.CellHasInk(1, col), "US ASCII column " + col + " drew nothing");
        }

        // [ \ ] are AE, O slash and A ring in Norwegian and brackets in US ASCII, so their
        // pictures differ; $ is the same page 1 code (2Bh) in both, so its picture is the same.
        for (int col = 6; col <= 8; col++)
        {
            Assert.NotEqual(shot.InkPixelsInCell(1, col), shot.InkPixelsInCell(0, col));
        }

        Assert.Equal(shot.InkPixelsInCell(1, 1), shot.InkPixelsInCell(0, 1));
    }
}
