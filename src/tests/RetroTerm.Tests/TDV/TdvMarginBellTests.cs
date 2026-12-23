//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The margin bell on a single-width line (PLAN T-B1d).
/// </summary>
/// <remarks>
/// Measured 23 December 2026 on the real TDV 2200/9 S firmware in RetroCore
/// (Nuget/RetroCore.Machines.TDV2200/tests/Tdv2200MarginBellTests.cs): with the factory set-up the
/// bell rings once, on the 72nd character of a line; after CSI 54 h it does not ring; after
/// CSI 54 l it rings on the 72nd again. The TDV 2215 has the same switch: 2215 manual 8.7.1, mode
/// 54 MB, RM = ON and SM = OFF, default ON (4.1, the factory list). The double-width case (2215
/// manual 7.8.7: position 32; 2200 firmware notes: cell 65) is not measured and not built
/// (BUGS.md B85).
/// </remarks>
public class TdvMarginBellTests
{
    private static void Send(TerminalEmulatorBase emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    private static TerminalEmulatorBase Make(string model)
        => model == "2215" ? new TDV2215Emulator(80, 24) : new TDV2200Emulator(80, 24);

    // Sends 80 characters one at a time and lists the ones after which the bell rang.
    private static string RingsAt(TerminalEmulatorBase emulator, ref int bells)
    {
        var at = new StringBuilder();
        for (int n = 1; n <= 80; n++)
        {
            int before = bells;
            Send(emulator, "a");
            if (bells != before) at.Append(n).Append(' ');
        }

        return at.ToString();
    }

    [Theory]
    [InlineData("2200")]
    [InlineData("2215")]
    public void TheBellRingsOnThe72ndCharacter(string model)
    {
        var emulator = Make(model);
        int bells = 0;
        emulator.Bell += () => bells++;

        Assert.Equal("72 ", RingsAt(emulator, ref bells));
    }

    [Theory]
    [InlineData("2200")]
    [InlineData("2215")]
    public void Mode54SetTurnsItOff_AndResetTurnsItOn(string model)
    {
        var emulator = Make(model);
        int bells = 0;
        emulator.Bell += () => bells++;

        Send(emulator, "\x1b[66h\x1b[54h\r\n");
        Assert.Equal(string.Empty, RingsAt(emulator, ref bells));

        Send(emulator, "\x1b[54l\r\n");
        Assert.Equal("72 ", RingsAt(emulator, ref bells));
    }
}
