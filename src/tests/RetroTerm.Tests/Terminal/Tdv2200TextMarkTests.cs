//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The TD720 board's blinking graphics-text mark: nine dots inverted at the text point while the
/// board waits in its text loop, read in board ROM 067141 (0103-0128, 09A5-09D0) on 7 December 2026.
/// </summary>
/// <remarks>
/// The ticks are the board's NMI. How often the NMI comes is not known (BUGS.md B65), so these
/// tests call <see cref="NorskDataGraphicsModule.BoardTick"/> themselves.
/// </remarks>
public class Tdv2200TextMarkTests
{
    // GS, move to Tektronix (0, 384), US: the board's point is dot (0, 165).
    private static readonly byte[] MoveThenAlpha = { 0x1D, 0x2C, 0x60, 0x20, 0x40, 0x1F };

    private static (TDV2200Emulator Emulator, NorskDataGraphicsModule Module) Build()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(new byte[] { 0x1F, 0x1B, 0x0C });   // US ESC FF, as NOTIS-BG starts
        emulator.ProcessData(MoveThenAlpha);
        return (emulator, emulator.GraphicsModule!);
    }

    private static void Ticks(NorskDataGraphicsModule module, int count)
    {
        for (int i = 0; i < count; i++) module.BoardTick();
    }

    private static bool MarkDotsLit(NorskDataGraphicsModule module)
    {
        for (int i = 0; i < 9; i++)
        {
            if (!module.Picture.IsLit(i, 165)) return false;
        }

        return !module.Picture.IsLit(9, 165);
    }

    [Fact]
    public void TheMarkComesTwoTicksAfterTheBoardTakesTheText()
    {
        // 00FA stores 2 in F048; the loop flips the mark when the NMI has counted it to 0.
        var (_, module) = Build();
        module.BoardTick();
        Assert.False(module.TextMarkShown);

        module.BoardTick();
        Assert.True(module.TextMarkShown);
        Assert.True(MarkDotsLit(module));
    }

    [Fact]
    public void TheMarkFlipsEveryTwentyTicks()
    {
        // 0120 stores 14h after each flip.
        var (_, module) = Build();
        Ticks(module, 2);
        Ticks(module, 19);
        Assert.True(module.TextMarkShown);

        module.BoardTick();
        Assert.False(module.TextMarkShown);
        Assert.False(module.Picture.IsLit(0, 165));

        Ticks(module, 20);
        Assert.True(module.TextMarkShown);
    }

    [Fact]
    public void AByteTakesTheMarkAwayBeforeItIsHandled()
    {
        // 0128 calls 09A5 for every byte the text loop takes, then 0103 starts the count at 2.
        var (emulator, module) = Build();
        Ticks(module, 2);
        Assert.True(module.TextMarkShown);

        emulator.ProcessData(new byte[] { 0x0D });
        Assert.False(module.TextMarkShown);
        Assert.False(module.Picture.IsLit(4, 165));

        Ticks(module, 2);
        Assert.True(module.TextMarkShown);
    }

    [Fact]
    public void TheMarkInvertsWhatIsUnderIt()
    {
        // 0ACB is the XOR writer: under a dot already on, the mark turns it off, and the flip back
        // puts it on again.
        var (_, module) = Build();
        module.Picture.WriteDot(3, 165);
        Ticks(module, 2);
        Assert.False(module.Picture.IsLit(3, 165));
        Assert.True(module.Picture.IsLit(2, 165));

        Ticks(module, 20);
        Assert.True(module.Picture.IsLit(3, 165));
        Assert.False(module.Picture.IsLit(2, 165));
    }

    [Fact]
    public void WithTheMarkSwitchedOffNothingBlinks()
    {
        // ESC " 10 ; 0 h stores 0 in F062; the loop then never calls 09B0.
        var (emulator, module) = Build();
        emulator.ProcessData(new byte[] { 0x1B, 0x22, 0x31, 0x30, 0x3B, 0x30, 0x68 });
        Ticks(module, 100);
        Assert.False(module.TextMarkShown);
    }

    [Fact]
    public void NothingBlinksWhileTheBoardIsDrawing()
    {
        // The drawing loop (00E3) has no blink; only the text loop does.
        var (emulator, module) = Build();
        emulator.ProcessData(new byte[] { 0x1D });
        Ticks(module, 100);
        Assert.False(module.TextMarkShown);
    }
}
