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
/// Each TDV model obeys only the SM/RM modes its own documentation gives (Ronny, 20 December 2026);
/// a mode it does not own is counted as unrecognised.
/// </summary>
/// <remarks>
/// The sources, per model:
///  - TDV 2215: Functional Specifications section 8.7.1.
///  - TDV 2200/9 S: its firmware's own mode table, U32 91BA (read by the SM/RM code at U93 3AD2),
///    which lists 7, 31, 32, 36, 40, 42, 43, 47, 53, 54, 55, 56, 60, 61, 62, 66, 67, 68, 69, 72, 79,
///    80 and 86; plus the User's Guide 11.2 for mode 80.
///  - TDV 1200: ND-12054-1 section 5.64 (the '>' modes 1 to 7, plain modes 7 and 66).
/// </remarks>
public class TdvModeTablePerModelTests
{
    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    [Fact]
    public void TheTdv1200DoesNotObeyThe2215sBeginningOfLineWrapMode()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);

        Send(emulator, "\u001b[31h");

        Assert.NotEmpty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void TheTdv1200ObeysItsOwnBeginningOfLineWrapMode()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);

        Send(emulator, "\u001b[>1h");

        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void TheTdv2200ObeysMode31FromItsFirmwareTable()
    {
        var emulator = new TDV2200Emulator(80, 25, 100);

        Send(emulator, "\u001b[31h");

        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void TheTdv2215DoesNotObeyThe2200sNumericPadMode()
    {
        var emulator = new TDV2215Emulator(80, 25, 100);

        Send(emulator, "\u001b[80h");

        Assert.NotEmpty(emulator.UnrecognisedSequences);
    }
}
