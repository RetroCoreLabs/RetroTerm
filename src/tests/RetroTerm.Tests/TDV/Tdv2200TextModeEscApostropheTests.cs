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
/// ESC ' while the text is the terminal's own (no US before it): the main board's escape handler
/// drops it, and the bytes after it are ordinary text (main board ROM U93 965090).
/// </summary>
/// <remarks>
/// Read 8 December 2026. Control byte 1Bh goes through the table at 2473 (3EDB) to 26D2. With
/// 5F22 set (ESC Q sets it, 26E1) 26E7 reads one byte and dispatches it at 2718, which knows
/// [, A-L, N, O, P, ^, H and # and returns for anything else, so ESC ' is dropped. Nothing goes to
/// the graphics board: only US (26FA) points the byte handler at the board's forwarder 97A9.
/// </remarks>
public class Tdv2200TextModeEscApostropheTests
{
    private static string Row0(TDV2200Emulator emulator)
    {
        var sb = new StringBuilder();
        for (int col = 0; col < 10; col++)
        {
            sb.Append((char)emulator.Buffer.GetCell(0, col).Codepoint);
        }

        return sb.ToString().TrimEnd(' ', '\0');
    }

    [Fact]
    public void EscApostropheIsDroppedAndTheBytesAfterItAreText()
    {
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001bQ\u001b'AB."));

        Assert.Equal("AB.", Row0(emulator));
        Assert.False(emulator.GraphicsModule != null && emulator.GraphicsModule.DefiningCharacter);
    }

    [Fact]
    public void In2115ModeTheEscIsDroppedAndTheNextByteIsShown()
    {
        // 26D2 with 5F22 clear: the byte after ESC goes to the ordinary byte handler 2320.
        var emulator = new TDV2200Emulator(80, 25);
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b[66l"));   // CSI 66 l: 2115 mode on (measured, B-csi-66l-then-csi-c)
        Assert.True(emulator.Is2115CompatibilityMode);
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001bKA"));

        Assert.Equal("KA", Row0(emulator));
    }
}
