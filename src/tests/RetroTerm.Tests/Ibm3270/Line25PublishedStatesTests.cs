//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Rendering;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// Every line 25 a 3270 tab publishes, recorded frame by frame (one entry per Invalidated, which
/// is raised once per published frame), through Enter and the host's reply. Written for the
/// line-25 blink Ronny saw on 29 November 2026; BUGS.md B30 says what was found and what is open.
/// </summary>
public class Line25PublishedStatesTests
{
    [Fact]
    public void EnterThenAWriteWithKeyboardRestorePublishesTheClockThenTheClearedLineAndNothingBetween()
    {
        // The states the manuals agree on: Enter sets TWAIT, shown X and the clock (GA23-0059-4
        // p. 3-20, GA27-2890-4 p. 2-21); a Write with keyboard restore ends it (p. 3-3). One host
        // record is one published frame, so nothing else may appear between the two.
        var (emulator, frames) = Connected();
        emulator.PressNamedKey("ENTER", out _);
        emulator.ProcessData(new byte[] { Command3270.Write, 0x02 });

        Assert.Equal(2, frames.Count);
        Assert.Contains("[X", frames[0], System.StringComparison.Ordinal);
        Assert.DoesNotContain("[X", frames[1], System.StringComparison.Ordinal);
        AssertTheFixedSymbolsNeverGoOut(frames);
    }

    [Fact]
    public void TheReadyAndOnlineSymbolsAreInEveryPublishedFrame()
    {
        // The boxed 4 and the A/B over a bar (GA27-2890-4 p. 2-20) are on while the terminal is
        // connected; no frame of an Enter, a reply without restore, a reply with restore, an
        // Erase/Write and a TN3270E change may show line 25 without them.
        var (emulator, frames) = Connected();
        emulator.PressNamedKey("ENTER", out _);
        emulator.ProcessData(new byte[] { Command3270.Write, 0x00, Order3270.SetBufferAddress, 0x40, 0x50, 0xC1 });
        emulator.ProcessData(new byte[] { Command3270.Write, 0x02 });
        emulator.ProcessData(new byte[] { Command3270.EraseWrite, 0x02, Order3270.StartField, 0x40, Order3270.InsertCursor });
        emulator.Tn3270EChanged(true, "TCP00001", true, false, true);
        emulator.PressNamedKey("ENTER", out _);
        emulator.ProcessData(new byte[] { Command3270.EraseWrite, 0x02 });
        Assert.True(frames.Count >= 7, string.Join("\n", frames));
        AssertTheFixedSymbolsNeverGoOut(frames);
    }

    // A connected model 2 with an unprotected field, recording from here on.
    private static (Ibm3270Emulator Emulator, List<string> Frames) Connected()
    {
        var emulator = new Ibm3270Emulator(2);
        emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
        emulator.ProcessData(new byte[] { Command3270.EraseWrite, 0x02, Order3270.StartField, 0x40, Order3270.InsertCursor });
        var frames = new List<string>();
        emulator.Invalidated += () => frames.Add(Line25(emulator));
        return (emulator, frames);
    }

    private static void AssertTheFixedSymbolsNeverGoOut(List<string> frames)
    {
        for (int i = 0; i < frames.Count; i++)
        {
            Assert.True(frames[i].StartsWith("[4", System.StringComparison.Ordinal), "frame " + i + " lost the boxed 4:\n" + string.Join("\n", frames));
            Assert.True(frames[i].Contains("[A", System.StringComparison.Ordinal) || frames[i].Contains("[B", System.StringComparison.Ordinal),
                "frame " + i + " lost the A/B:\n" + string.Join("\n", frames));
        }
    }

    // Line 25 of the published frame: a plain cell as its letter, a picture cell as
    // [letter + character set].
    internal static string Line25(Ibm3270Emulator emulator)
    {
        ScreenFrame frame = emulator.LatestFrame!;
        var sb = new StringBuilder();
        int row = frame.Height - 1;
        for (int c = 0; c < frame.Width; c++)
        {
            TerminalCell cell = frame[row, c];
            char ch = cell.Codepoint < 32 ? '.' : (char)cell.Codepoint;
            if (cell.CharacterSet == 0)
            {
                sb.Append(ch);
            }
            else
            {
                sb.Append('[').Append(ch).Append(cell.CharacterSet).Append(']');
            }
        }

        return sb.ToString().TrimEnd();
    }
}
