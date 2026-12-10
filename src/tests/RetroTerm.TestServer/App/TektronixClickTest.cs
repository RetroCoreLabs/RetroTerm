//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols.TelnetServer.Parsing;
using RetroTerm.Core.Protocols.TelnetServer.Telnet;

namespace RetroTerm.TestServer.App;

/// <summary>
/// Tektronix mouse clicks, checked with sums we control. vttest's "lines between clicks" test
/// multiplies every click by 3072 / 726 (it takes the second text line for the screen height) and
/// wraps anything above 4095, so it draws a squashed box on a real xterm too (10 December 2026).
/// This page asks for five picks with ESC SUB, reads each GIN report (key, HiX, LoX, HiY, LoY; no
/// end mark, xterm's default) and draws a cross at exactly the reported 10-bit point, the same
/// space the frame is drawn in. A cross that lands under the click proves the report is right.
/// </summary>
public partial class TestServerApp
{
    /// <summary>
    /// Runs the Tektronix click page.
    /// </summary>
    private async Task RunGfx_TektronixClicksAsync(TelnetSession session)
    {
        await BeginTestAsync(session, "Tektronix - mouse clicks land where you click");
        await session.WriteAsync(
            "The page enters Tektronix mode (CSI ? 38 h on XTERM and VT340), draws a frame with\r\n" +
            "marks at the corners and centre, then asks for five picks. Click (or move the\r\n" +
            "cross-hair and press a key) on the marks; each pick is drawn as a cross at the\r\n" +
            "reported point. Every cross should sit under where you picked.\r\n\r\n" +
            "Press Enter to start...");
        await session.WaitForEnterAsync();

        const char Esc = (char)0x1B;
        var frame = new StringBuilder();
        frame.Append(Esc).Append("[?38h");
        frame.Append(Esc).Append((char)0x0C);
        frame.Append('\x1d');
        frame.Append(TekPoint(0, 0)).Append(TekPoint(1023, 0)).Append(TekPoint(1023, 779));
        frame.Append(TekPoint(0, 779)).Append(TekPoint(0, 0));
        int[] targetX = { 100, 923, 923, 100, 512 };
        int[] targetY = { 100, 100, 679, 679, 390 };
        for (int i = 0; i < targetX.Length; i++)
        {
            AppendBox(frame, targetX[i], targetY[i], 12);
        }

        frame.Append('\x1f');
        await session.WriteAsync(frame.ToString());

        var results = new StringBuilder();
        for (int pick = 1; pick <= 5; pick++)
        {
            await session.WriteAsync("\x1f" + Esc + (char)0x1A);
            string reply = await ReadGinReplyAsync(session, 5);
            if (reply.Length == 5)
            {
                int x = ((reply[1] & 0x1F) << 5) | (reply[2] & 0x1F);
                int y = ((reply[3] & 0x1F) << 5) | (reply[4] & 0x1F);
                results.Append($"Pick {pick}: key '{reply[0]}', x {x}, y {y}\r\n");
                var mark = new StringBuilder("\x1d");
                mark.Append(TekPoint(x - 20, y)).Append(TekPoint(x + 20, y)).Append('\x1d');
                mark.Append(TekPoint(x, y - 20)).Append(TekPoint(x, y + 20)).Append('\x1f');
                await session.WriteAsync(mark.ToString());
            }
            else
            {
                results.Append($"Pick {pick}: no GIN report (got {reply.Length} characters)\r\n");
            }
        }

        await session.WriteAsync("\x1f" + Esc + (char)0x03);
        await session.WriteAsync("\r\n" + results + "Targets: (100,100) (923,100) (923,679) (100,679) (512,390)\r\n");
        await session.WriteAsync("\r\nPress Enter for the menu...");
        await session.WaitForEnterAsync();
        await session.WriteAsync("\x1b[2J\x1b[H");
    }

    /// <summary>
    /// Draws a small square round a point, starting with a move.
    /// </summary>
    private static void AppendBox(StringBuilder plot, int x, int y, int half)
    {
        plot.Append('\x1d');
        plot.Append(TekPoint(x - half, y - half)).Append(TekPoint(x + half, y - half));
        plot.Append(TekPoint(x + half, y + half)).Append(TekPoint(x - half, y + half));
        plot.Append(TekPoint(x - half, y - half));
    }

    /// <summary>
    /// Reads a GIN report of a known length, or what came within a minute.
    /// </summary>
    private static async Task<string> ReadGinReplyAsync(TelnetSession session, int length)
    {
        var reply = new StringBuilder();
        while (reply.Length < length)
        {
            ParsedInput? input = await session.TryReadInputAsync(60000);
            if (input == null) break;
            reply.Append(input.Value.Value);
        }

        return reply.ToString();
    }
}
