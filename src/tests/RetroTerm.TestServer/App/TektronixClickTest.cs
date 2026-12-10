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
/// This page asks for picks with ESC SUB until two in a row are at the same point, reads each GIN report (key, HiX, LoX, HiY, LoY; no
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
            "The page enters Tektronix mode (CSI ? 38 h on XTERM and VT340) and draws a frame with\r\n" +
            "five small squares. Click anywhere, as often as you like: each click is drawn as a\r\n" +
            "cross at the point the terminal reported, with the numbers beside it. A cross should\r\n" +
            "sit under the mouse. Click two times in the same place to finish.\r\n\r\n" +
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

        // The instruction, as Tektronix text at the top left (GS move, then US for alpha).
        frame.Append('\x1d').Append(TekPoint(20, 740)).Append('\x1f');
        frame.Append("Click two times the same place to exit");
        await session.WriteAsync(frame.ToString());

        int lastX = -1;
        int lastY = -1;
        int picks = 0;
        while (picks < 200)
        {
            await session.WriteAsync("\x1f" + Esc + (char)0x1A);
            string reply = await ReadGinReplyAsync(session);

            // The report ends with HiX LoX HiY LoY (no end mark, xterm's default). The key in front
            // of them is one byte, but a mouse button's has the top bit set, and the server's input
            // reader drops every byte from 128 up (InputParser.ProcessNormal), so a click arrives as
            // the four position characters alone. Count the four from the end.
            if (reply.Length == 0) break;
            if (reply.Length < 4) continue;
            int n = reply.Length;
            int x = ((reply[n - 4] & 0x1F) << 5) | (reply[n - 3] & 0x1F);
            int y = ((reply[n - 2] & 0x1F) << 5) | (reply[n - 1] & 0x1F);
            picks++;

            var mark = new StringBuilder("\x1d");
            mark.Append(TekPoint(x - 20, y)).Append(TekPoint(x + 20, y)).Append('\x1d');
            mark.Append(TekPoint(x, y - 20)).Append(TekPoint(x, y + 20));
            mark.Append('\x1d').Append(TekPoint(x + 8, y + 8)).Append('\x1f');
            mark.Append(x).Append(',').Append(y);
            await session.WriteAsync(mark.ToString());

            if (x == lastX && y == lastY) break;
            lastX = x;
            lastY = y;
        }

        await session.WriteAsync("\x1f" + Esc + (char)0x03 + "\x1b[2J\x1b[H");
        await session.WriteAsync($"{picks} clicks. Targets were (100,100) (923,100) (923,679) (100,679) (512,390).\r\n");
        await session.WriteAsync("\r\nPress Enter for the menu...");
        await session.WaitForEnterAsync();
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
    /// Reads one GIN report: everything that arrives until the line has been quiet for 300 ms, or
    /// nothing if no pick comes within ten minutes.
    /// </summary>
    private static async Task<string> ReadGinReplyAsync(TelnetSession session)
    {
        var reply = new StringBuilder();
        ParsedInput? first = await session.TryReadInputAsync(600000);
        if (first == null) return string.Empty;
        reply.Append(first.Value.Value);
        while (true)
        {
            ParsedInput? input = await session.TryReadInputAsync(300);
            if (input == null) break;
            reply.Append(input.Value.Value);
        }

        return reply.ToString();
    }
}
