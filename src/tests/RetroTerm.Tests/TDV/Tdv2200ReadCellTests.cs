//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// ESC P T A ESC \ and ESC P T C ESC \ (read the cell at the cursor) on the TDV 2200: the real
/// 9 S firmware answers nothing and changes nothing (PLAN T-B1c, BUGS.md B84).
/// </summary>
/// <remarks>
/// Measured 23 December 2026 on the real firmware in RetroCore
/// (Nuget/RetroCore.Machines.TDV2200/tests/Tdv2200ReadCellTests.cs): U32 8C72 reads the cell, then
/// waits for ESC with 21F1, which only ordinary characters reach; ESC goes the control way, so the
/// check at 8C8D always fails and the three digits (8B8C) are never sent. The ESC that ends the
/// string then starts an ESC sequence of its own, and ESC \ is ignored by the dispatch at 2718.
/// </remarks>
public class Tdv2200ReadCellTests
{
    private static void Send(TDV2200Emulator emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    [Theory]
    [InlineData('A')]
    [InlineData('C')]
    public void ReadCell_SendsNothing_AndLeavesTheScreen(char what)
    {
        var emulator = new TDV2200Emulator(80, 24);
        var responses = new List<string>();
        emulator.OnResponseReady += r => responses.Add(r);

        Send(emulator, "\x1b[66h");
        Send(emulator, "Q\b");
        responses.Clear();
        uint nextCellBefore = emulator.Buffer.GetCell(0, 1).Codepoint;

        Send(emulator, "\x1bPT" + what + "\x1b\\");

        Assert.Empty(responses);
        Assert.Equal((uint)'Q', emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal(nextCellBefore, emulator.Buffer.GetCell(0, 1).Codepoint);
        Assert.Equal(0, emulator.Cursor.Row);
        Assert.Equal(0, emulator.Cursor.Column);
    }
}
