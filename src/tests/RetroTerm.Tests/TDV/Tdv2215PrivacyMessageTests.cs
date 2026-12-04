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
/// PM, the TDV 2215 privacy message, <c>ESC ^ text ESC \</c> (Functional Specifications 8.5 and
/// 7.9.2): the text replaces the last line, input after ST is held, CLEAR restores the line and
/// processes what was held.
/// </summary>
public class Tdv2215PrivacyMessageTests
{
    private const string Esc = "\u001b";
    private const string St = Esc + "\\";
    private const int LastRow = 24;

    private static TDV2215Emulator Tdv2215()
    {
        return new TDV2215Emulator(80, 25, 100);
    }

    private static void Send(TDVEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    private static string Row(TDVEmulatorBase emulator, int row)
    {
        var sb = new StringBuilder();
        var buffer = emulator.GetBuffer();
        for (int col = 0; col < buffer.Width; col++)
        {
            uint cp = buffer[row, col].Codepoint;
            sb.Append(cp == 0 ? ' ' : (char)cp);
        }

        return sb.ToString().TrimEnd();
    }

    [Fact]
    public void TheMessageReplacesTheLastLine()
    {
        var emulator = Tdv2215();
        Send(emulator, Esc + "[25;1HBOTTOM LINE");

        Send(emulator, Esc + "^PRIVATE" + St);

        Assert.Equal("PRIVATE", Row(emulator, LastRow));
        Assert.True(emulator.PrivacyMessage.IsHoldingInput);
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void ClearRestoresTheLastLine()
    {
        var emulator = Tdv2215();
        Send(emulator, Esc + "[25;1HBOTTOM LINE");
        Send(emulator, Esc + "^PRIVATE" + St);

        Assert.True(emulator.PressClearKey());

        Assert.Equal("BOTTOM LINE", Row(emulator, LastRow));
        Assert.False(emulator.PrivacyMessage.IsActive);
    }

    [Fact]
    public void TextAfterStIsHeldUntilClear()
    {
        var emulator = Tdv2215();
        Send(emulator, Esc + "[1;1H");
        Send(emulator, Esc + "^MSG" + St + "HELD");

        Assert.Equal("", Row(emulator, 0));
        Assert.Equal(4, emulator.PrivacyMessage.HeldByteCount);

        emulator.PressClearKey();

        Assert.Equal("HELD", Row(emulator, 0));
        Assert.Equal(0, emulator.PrivacyMessage.HeldByteCount);
    }

    [Fact]
    public void ControlCodesInTheMessageAreIgnored()
    {
        var emulator = Tdv2215();

        Send(emulator, Esc + "^A\r\nB\u0007C" + St);

        Assert.Equal("ABC", Row(emulator, LastRow));
    }

    [Fact]
    public void PastTheLastPositionEachCharacterOverwritesIt()
    {
        var emulator = Tdv2215();

        Send(emulator, Esc + "^" + new string('x', 79) + "YZ" + St);

        Assert.Equal(new string('x', 79) + "Z", Row(emulator, LastRow));
    }

    [Fact]
    public void AMessageSplitAcrossReadsStillWorks()
    {
        var emulator = Tdv2215();

        Send(emulator, Esc);
        Send(emulator, "^PR");
        Send(emulator, "IV" + Esc);
        Send(emulator, "\\after");

        Assert.Equal("PRIV", Row(emulator, LastRow));
        Assert.Equal(5, emulator.PrivacyMessage.HeldByteCount);
    }

    [Fact]
    public void ClearWithNoMessageDoesNothing()
    {
        var emulator = Tdv2215();
        Send(emulator, Esc + "[25;1HBOTTOM");

        Assert.False(emulator.PressClearKey());
        Assert.Equal("BOTTOM", Row(emulator, LastRow));
    }

    [Fact]
    public void TheTdv1200DoesNotStartAPrivacyMessage()
    {
        var emulator = new TDV1200Emulator(80, 25, 100);

        Send(emulator, Esc + "^MSG" + St);

        Assert.False(emulator.PrivacyMessage.IsActive);
    }
}
