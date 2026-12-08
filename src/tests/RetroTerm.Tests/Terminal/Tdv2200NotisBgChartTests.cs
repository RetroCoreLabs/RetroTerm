//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// The exact bytes NOTIS-BG sent around a chart in ndinsight's test of 5 December 2026
/// (captures\2026-12-05\bg-identify-answered.hex.txt in NDInsight), and what the TD720 board's ROM
/// does with them.
/// </summary>
/// <remarks>
/// Two defects that test found:
///  - ESC "5;1h (board flag F09F, coordinates are dots 0-719 x 0-335) was not handled, so the
///    chart was drawn as if in Tektronix units, squeezed into the lower left of the screen.
///  - ESC / sequences were not parsed, so "d;4a;4;4;4b" was printed on the text screen.
/// </remarks>
public class Tdv2200NotisBgChartTests
{
    // US, ESC "5;1h, ESC "7;1h, ESC /0d, ESC "1d, ESC /1;4a, ESC /1;4;4;4b, ESC FF, CAN.
    private static readonly byte[] BgPrelude =
    {
        0x1F, 0x1B, 0x22, 0x35, 0x3B, 0x31, 0x68, 0x1B, 0x22, 0x37, 0x3B, 0x31, 0x68,
        0x1B, 0x2F, 0x30, 0x64, 0x1B, 0x22, 0x31, 0x64, 0x1B, 0x2F, 0x31, 0x3B, 0x34, 0x61,
        0x1B, 0x2F, 0x31, 0x3B, 0x34, 0x3B, 0x34, 0x3B, 0x34, 0x62, 0x1B, 0x0C, 0x18,
    };

    private static TDV2200Emulator Build() => new TDV2200Emulator(80, 25);

    // GS, a move to (x0, y0), a line to (x1, y1), US.
    private static byte[] Line(int x0, int y0, int x1, int y1)
    {
        return new byte[]
        {
            0x1D,
            (byte)(0x20 | (y0 >> 5)), (byte)(0x60 | (y0 & 31)), (byte)(0x20 | (x0 >> 5)), (byte)(0x40 | (x0 & 31)),
            (byte)(0x20 | (y1 >> 5)), (byte)(0x60 | (y1 & 31)), (byte)(0x20 | (x1 >> 5)), (byte)(0x40 | (x1 & 31)),
            0x1F,
        };
    }

    private static bool InkAt(TDV2200Emulator emulator, int surfaceX, int surfaceY)
    {
        emulator.Graphics!.Composite();
        return emulator.Graphics.Output.GetPixel(surfaceX, surfaceY).A != 0;
    }

    [Fact]
    public void ThePreludeLeavesNoTextOnTheScreen()
    {
        var emulator = Build();

        emulator.ProcessData(BgPrelude);

        var buffer = emulator.GetBuffer();
        var row = new StringBuilder();
        for (int r = 0; r < buffer.Height; r++)
        {
            for (int c = 0; c < buffer.Width; c++)
            {
                var cell = buffer.GetCell(r, c);
                if (!cell.IsEmpty && cell.Codepoint != ' ')
                {
                    row.Append((char)cell.Codepoint);
                }
            }
        }

        Assert.Equal(string.Empty, row.ToString());
    }

    [Fact]
    public void WithScalingOffTheTopRightDotIsTheTopRightOfThePicture()
    {
        // Dot (719, 335) is the board's top-right corner; on RetroTerm's 1024 x 780 plane that is
        // x 1023, surface row 0. Scaled as Tektronix units it would land at about 70% across and
        // 43% up, which is what the live chart showed.
        var emulator = Build();
        emulator.ProcessData(BgPrelude);

        emulator.ProcessData(Line(0, 335, 719, 335));

        Assert.True(InkAt(emulator, 1023, 0), "the line must reach the top-right corner");
        Assert.True(InkAt(emulator, 512, 0), "the line must run along the top edge");
    }

    [Fact]
    public void ScalingOnAgainTakesTektronixUnits()
    {
        // US ESC "5;0h CAN, which BG sends after the chart (capture line 1387:
        // 1F 1B 22 35 3B 30 68 18). Without the US the main board keeps the text and drops ESC "
        // (main board ROM U93 2718).
        var emulator = Build();
        emulator.ProcessData(BgPrelude);
        emulator.ProcessData(Encoding.ASCII.GetBytes("\u001f\u001b\"5;0h\u0018"));

        emulator.ProcessData(Line(0, 335, 719, 335));

        // Tektronix y 335 is surface row 779 - 335 = 444; x 719 stays 719.
        Assert.True(InkAt(emulator, 719, 444));
        Assert.False(InkAt(emulator, 1023, 0));
    }

    [Fact]
    public void TheSlashSequencesAreActedOnOrCountedNotPrinted()
    {
        var emulator = Build();

        emulator.ProcessData(BgPrelude);

        // ESC /1;4a and ESC /1;4;4;4b define the board's user line patterns (6 December 2026),
        // so they are no longer counted; nor is ESC /0d, the writing mode (draw), since the same day.
        var unhandled = emulator.GraphicsModule!.UnhandledSequences;
        Assert.False(unhandled.ContainsKey("/0:d"));
        Assert.False(emulator.GraphicsModule.Erasing);
        Assert.False(unhandled.ContainsKey("/1:a"));
        Assert.False(unhandled.ContainsKey("/1:b"));
        Assert.False(unhandled.ContainsKey("5:h"));
    }
    [Fact]
    public void WithScalingOffTheStatusReplyGivesDots()
    {
        // Board ROM 0741/0752: with F09F set the position is sent as dots, not scaled back.
        // A point at dot (12, 10), then ESC ENQ. Those two do not survive the Tektronix round trip
        // (12 -> 8 -> 11, 10 -> 4 -> 9), so a reply that scaled them would differ.
        var emulator = Build();
        var sent = new System.Collections.Generic.List<byte[]>();
        emulator.DataToSend += bytes => sent.Add(bytes);
        emulator.ProcessData(BgPrelude);
        emulator.ProcessData(Line(12, 10, 12, 10));

        emulator.ProcessData(new byte[] { 0x1B, 0x05 });

        var reply = sent[sent.Count - 1];
        int x = ((reply[1] - 0x20) << 5) | (reply[2] - 0x20);
        int y = ((reply[3] - 0x20) << 5) | (reply[4] - 0x20);
        Assert.Equal(12, x);
        Assert.Equal(10, y);
    }
}
