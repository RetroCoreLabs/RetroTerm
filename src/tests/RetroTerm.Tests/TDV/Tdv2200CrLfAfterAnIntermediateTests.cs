//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// TDV 2200: CR or LF after an intermediate byte inside ESC [ ends the sequence and does nothing
/// else (PLAN.md Q2a).
/// </summary>
/// <remarks>
/// Measured 24 December 2026 on the real 9 S firmware in RetroCore (Tdv2200CrLfAfterIntermediateTests):
/// with Extended Control on, "HELLO", then ESC [ SP CR, ESC [ SP LF, ESC [ 1 SP CR, ESC [ 1 SP LF or
/// ESC [ ! CR, then "X": every case gives row 1 "HELLOX", row 2 empty, the cursor at row 1 column 7.
/// So the CR or LF neither moves the cursor nor is kept, and the X after it is ordinary text.
/// </remarks>
public class Tdv2200CrLfAfterAnIntermediateTests
{
    [Theory]
    [InlineData("\u001b[ \r")]
    [InlineData("\u001b[ \n")]
    [InlineData("\u001b[1 \r")]
    [InlineData("\u001b[1 \n")]
    [InlineData("\u001b[!\r")]
    public void TheCrOrLfEndsTheSequenceAndDoesNothing(string caseBytes)
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b[66h\u0019HELLO" + caseBytes + "X"));

        Assert.Equal((uint)'X', emulator.Buffer[0, 5].Codepoint);
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(6, emulator.Cursor.Column);
        for (int c = 0; c < 10; c++) Assert.Equal(0u, emulator.Buffer[1, c].Codepoint);
    }
}
