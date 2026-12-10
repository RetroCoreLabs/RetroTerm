//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;

using Xunit;

namespace RetroTerm.Tests.Terminal.Rendering;

/// <summary>
/// The frame the renderer is drawing must not be written while it draws. The published RetroTerm
/// crashed twice on 10 December 2026 (crash.log, TerminalRenderer.StoreCells, index outside the
/// array) the moment vttest started its Tektronix test on an ubuntu18 VT340 tab, whose size the
/// window decides.
/// </summary>
public class FrameHandoffTests
{
    [Fact]
    public void TwoPublishesWithAResizeBetweenLeaveTheFrameBeingDrawnAlone()
    {
        var emulator = (TerminalEmulatorBase)EmulatorFactory.CreateEmulator("VT340", 80, 24, 100);
        emulator.PublishFrame();

        var drawing = emulator.AcquireFrame();
        Assert.NotNull(drawing);
        int width = drawing!.Width;

        emulator.Resize(132, 40);
        emulator.PublishFrame();
        emulator.ProcessData(new byte[] { (byte)'x' });
        emulator.PublishFrame();
        emulator.PublishFrame();

        Assert.Equal(width, drawing.Width);
        emulator.ReleaseFrame(drawing);

    }
}
