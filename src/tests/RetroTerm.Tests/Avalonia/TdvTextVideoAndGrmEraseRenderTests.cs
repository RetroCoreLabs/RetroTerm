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
/// What the real renderer draws for three TDV host controls: a change of the Graphic Rendition
/// Mode switch on the 2215, STX / ETX on the 2215, and NDVIDEO on the 1200.
/// </summary>
/// <remarks>
/// TDV 2215 Functional Specifications 4.2.3: "When the GRM switch is changed, the screen will be
/// erased." Its firmware: after the CSI h / l list, "If 5F24 changed, the screen is cleared (0109)"
/// (clear_screen_and_home; docs/spec/TDV1200/ROM/ghidra-command-lists.md). 8.4: STX "Blanks the
/// screen without erasing the display memory", ETX "makes the text reappear". ND-12054-1 5.59:
/// NDVIDEO <c>CSI n DEL</c>, "1 Turn off alpha video", "0 Turn on alpha video".
/// </remarks>
[Collection("Avalonia")]
public class TdvTextVideoAndGrmEraseRenderTests
{
    private const char Escape = (char)0x1B;

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [AvaloniaFact]
    public void Tdv2215ChangingTheGrmSwitchErasesTheScreenAndHomesTheCursor()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        Send(emulator, Escape + "[5;1H" + "HELLO");

        using (var before = RenderedScreenshot.Capture(emulator, "tdv2215-grm-before-change"))
        {
            Assert.True(before.CellHasInk(4, 0), "HELLO must be drawn before the switch changes");
        }

        Send(emulator, Escape + "[62l");   // SGR -> ATTR: the switch changed

        using var after = RenderedScreenshot.Capture(emulator, "tdv2215-grm-after-change");
        Assert.False(after.CellHasInk(4, 0), "the screen must be erased when GRM changes");
        Assert.False(after.CellHasInk(4, 4));
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(0, emulator.Cursor.Column);
    }

    [AvaloniaFact]
    public void Tdv2215SettingTheGrmSwitchToWhereItAlreadyIsErasesNothing()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        Send(emulator, Escape + "[62l" + Escape + "[5;1H" + "HELLO");

        Send(emulator, Escape + "[62l");   // already ATTR: no change

        using var shot = RenderedScreenshot.Capture(emulator, "tdv2215-grm-no-change");
        Assert.True(shot.CellHasInk(4, 0));
        Assert.Equal(4, emulator.Cursor.Row);
    }

    [AvaloniaFact]
    public void Tdv2215StxBlanksTheScreenAndEtxBringsItBack()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);
        Send(emulator, "HELLO" + "\u0002");

        using (var off = RenderedScreenshot.Capture(emulator, "tdv2215-stx-video-off"))
        {
            Assert.False(off.CellHasInk(0, 0), "STX must blank the screen");
        }

        Send(emulator, "\u0003");

        using var on = RenderedScreenshot.Capture(emulator, "tdv2215-etx-video-on");
        Assert.True(on.CellHasInk(0, 0), "ETX must make the text reappear");
    }

    [AvaloniaFact]
    public void Tdv1200Ndvideo1HidesTheTextAndNdvideo0ShowsIt()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);
        Send(emulator, "HELLO" + Escape + "[1" + (char)0x7F);

        using (var off = RenderedScreenshot.Capture(emulator, "tdv1200-ndvideo-off"))
        {
            Assert.False(off.CellHasInk(0, 0), "NDVIDEO 1 must turn the alpha video off");
        }

        Send(emulator, Escape + "[0" + (char)0x7F);

        using var on = RenderedScreenshot.Capture(emulator, "tdv1200-ndvideo-on");
        Assert.True(on.CellHasInk(0, 0), "NDVIDEO 0 must turn the alpha video on");
    }
}
