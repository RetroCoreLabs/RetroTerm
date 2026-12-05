//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.IO;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols.TelnetServer.Telnet;

namespace RetroTerm.TestServer.App;

/// <summary>
/// The TDV 2200 graphic option (the TD720 board) from a host: ask the terminal what graphics it
/// has, and play back a real NOTIS-BG chart.
/// </summary>
/// <remarks>
/// Both entries send exactly what NOTIS-BG C04 sends, so a terminal that passes here passes the
/// same way on a SINTRAN machine. The chart is the byte stream NOTIS-BG sent on 5 December 2026
/// (NDInsight Installation/Software/ND-210793/captures/2026-12-05/bg-chart-run2.hex.txt, from the
/// first byte after SHIFT+PRINT to the last vector), kept as App/Data/notis-bg-car-sales.bin.
/// </remarks>
public partial class TestServerApp
{
    /// <summary>
    /// The embedded resource holding the captured NOTIS-BG column chart (BG-EX01/EX02).
    /// </summary>
    internal const string NotisChartResource = "RetroTerm.TestServer.App.Data.notis-bg-car-sales.bin";

    /// <summary>
    /// The embedded resource holding the captured NOTIS-BG pie chart (BG-EX03/EX04).
    /// </summary>
    internal const string NotisPieResource = "RetroTerm.TestServer.App.Data.notis-bg-animal-farm-pie.bin";

    /// <summary>
    /// The embedded resource holding the captured NOTIS-BG line chart (BG-EX05/EX06).
    /// </summary>
    internal const string NotisLineResource = "RetroTerm.TestServer.App.Data.notis-bg-smoothed-curve-line.bin";

    /// <summary>
    /// Asks the terminal for its graphics board and its graphics cursor, and shows the replies.
    /// </summary>
    /// <remarks>
    /// Board ROM: ESC " 17 h answers with the board's name and the end bytes (CR after a reset);
    /// ESC ENQ answers a status byte (31h graphics, 35h text), x and y as two bytes each, then the
    /// end bytes. NOTIS-BG sends ESC " 17 h behind a US and waits about two seconds; no answer
    /// means "no graphic option" for the whole session.
    /// </remarks>
    private async Task RunGfx_TdvGraphicsQueryAsync(TelnetSession session)
    {
        await BeginTestAsync(session, "TDV 2200 graphic option - what does the terminal have?");

        await AskBoardAndShowAsync(session, "Identify the graphics board (what NOTIS-BG asks at start-up)",
            "\x1f\x1b\"17h",
            "TD720 FW067 V1.4 (C) Copyright Digital Engineering, Inc. 1984 then CR. Nothing = no graphic option");

        await AskBoardAndShowAsync(session, "Graphics cursor and status (ESC ENQ)",
            "\x1b\x05",
            "status 35h (text mode) or 31h, x as 2 bytes, y as 2 bytes, then CR");

        // A point first, so the position in the reply is a known one: Tektronix (512, 390), the
        // middle of the 1024 x 780 picture. The board's rounded round trip through dots gives
        // back (512, 391): 390 -> dot 168 -> 391.
        // A page of its own: US leaves the text cursor at the plotted point (the middle of the
        // screen), so anything printed after it would land on top of the replies above. And the
        // dot hides the text on a TDV 2200 until the erase at the end.
        await session.WriteAsync("\x1b[32mPress Enter for the cursor test...\x1b[0m");
        await session.WaitForEnterAsync();
        await BeginTestAsync(session, "TDV 2200 graphic option - graphics cursor");
        await session.WriteAsync("\x1d\x2c\x66\x30\x40\x1f\x1b[3;1H");
        await AskBoardAndShowAsync(session, "Graphics cursor after a move to the middle (512, 390)",
            "\x1b\x05",
            "35 30 20 2C 27 0D: x = 512 (30 20), y = 391 (2C 27) after the board's rounding");

        // Erase the dot again, as NOTIS-BG does on its way back to text.
        await session.WriteAsync("\x1f\x1b\x0c\x18");

        await EndTestAsync(session);
    }

    /// <summary>
    /// Plays the NOTIS-BG "Car sales overview" chart exactly as NOTIS-BG sent it, then returns to
    /// text the way NOTIS-BG does.
    /// </summary>
    /// <remarks>
    /// Into the chart: US, ESC "5;1h (board dots), ESC "7;1h, ESC /0d, ESC "1d, two ESC / line
    /// patterns, ESC FF, CAN, then about 8,800 bytes of vectors ending US CAN. Back to text after a
    /// key: US ESC FF CAN (erase the picture), US ESC "5;0h CAN (scaling on again).
    /// </remarks>
    private Task RunGfx_NotisChartAsync(TelnetSession session)
        => PlayNotisChartAsync(session, NotisChartResource, "NOTIS-BG column chart, as captured from a SINTRAN machine",
            "The bytes NOTIS-BG C04 sent for its example chart BG-EX01 (Car sales overview),\r\n" +
            "on a TDV 2200 with the graphic option. A title, an axis from 4 to 24, three\r\n" +
            "groups of bars (open, hatched, vertical lines) and a legend.");

    /// <summary>
    /// Plays the NOTIS-BG pie chart "Animal farm" exactly as NOTIS-BG sent it.
    /// </summary>
    private Task RunGfx_NotisPieAsync(TelnetSession session)
        => PlayNotisChartAsync(session, NotisPieResource, "NOTIS-BG pie chart, as captured from a SINTRAN machine",
            "The bytes NOTIS-BG C04 sent for BG-EX03 with data BG-EX04 (Animal farm, Not from\r\n" +
            "Orwell): five slices, Cows 1234, Horses 432, Sheep 1100, Pigs 983, Goats 124.");

    /// <summary>
    /// Plays the NOTIS-BG line chart "Smoothed curve" exactly as NOTIS-BG sent it.
    /// </summary>
    private Task RunGfx_NotisLineAsync(TelnetSession session)
        => PlayNotisChartAsync(session, NotisLineResource, "NOTIS-BG line chart, as captured from a SINTRAN machine",
            "The bytes NOTIS-BG C04 sent for BG-EX05 with data BG-EX06 (Smoothed curve).\r\n" +
            "Title, axis titles, y axis 32 to 48 and the grid. NOTIS-BG sent NO curve and an\r\n" +
            "x axis of -1 to 1 (checked with xterm and the real firmware too), so none shows.");

    /// <summary>
    /// Explains a captured chart, plays its bytes, then returns to text as NOTIS-BG does.
    /// </summary>
    /// <remarks>
    /// Into a chart: US, ESC "5;1h (board dots), ESC "7;1h, ESC /0d, ESC "1d, ESC / line patterns,
    /// ESC FF, CAN, then the vectors ending US CAN. Back to text after a key: US ESC FF CAN (erase
    /// the picture and the text screen), US ESC "5;0h CAN (scaling on again).
    /// </remarks>
    private static async Task PlayNotisChartAsync(TelnetSession session, string resource, string title, string explanation)
    {
        await BeginTestAsync(session, title);

        await session.WriteAsync(explanation);
        await session.WriteAsync("\r\n\r\nESC FF in the chart's start erases this text, as on the real terminal.\r\n\r\n");
        await session.WriteAsync("Press Enter to draw, then Enter again to go back...");
        await session.WaitForEnterAsync();

        byte[]? chart = LoadNotisChart(resource);
        if (chart == null)
        {
            await session.WriteAsync("\r\n\x1b[31mThe chart is missing from this build.\x1b[0m\r\n");
            await EndTestAsync(session);
            return;
        }

        await session.WriteBytesAsync(chart);
        await session.WaitForEnterAsync();

        // Back to text, byte for byte what NOTIS-BG sends after the key.
        await session.WriteAsync("\x1f\x1b\x0c\x18\x1f\x1b\"5;0h\x18");

        // The text cursor is left at the chart's last point; NOTIS-BG repaints its whole screen
        // here, so the menu starts on a clean screen too.
        await session.WriteAsync("\x1b[2J\x1b[H");
    }

    /// <summary>
    /// Sends a query to the graphics board and shows every byte that comes back.
    /// </summary>
    /// <remarks>
    /// The board answers in plain characters ending in CR, not in an escape sequence, so the DEC
    /// suite's reader (which keeps only escape sequences) would throw the whole reply away. This one
    /// keeps every byte until the line has been quiet for 300 ms, or 2 seconds have passed: NOTIS-BG
    /// itself waits about 2 seconds for the identify reply.
    /// </remarks>
    private static async Task AskBoardAndShowAsync(TelnetSession session, string label, string query, string expected)
    {
        await session.WriteAsync($"\x1b[1;37m{label}\x1b[0m\r\n");
        await session.WriteAsync($"  sent    : {ToVisible(query)}\r\n");
        await session.DrainInputAsync();
        await session.WriteAsync(query);

        var reply = new StringBuilder();
        var deadline = System.DateTime.UtcNow.AddMilliseconds(2000);
        while (System.DateTime.UtcNow < deadline)
        {
            int wait = reply.Length == 0 ? (int)(deadline - System.DateTime.UtcNow).TotalMilliseconds : 300;
            if (wait <= 0) break;
            var input = await session.TryReadInputAsync(wait);
            if (input == null)
            {
                if (reply.Length > 0) break;
                continue;
            }

            // The input reader reports a CR (or an LF) as an Enter with the text CR LF; the board
            // sends a bare CR, so an Enter is recorded as CR to show the reply as it came.
            reply.Append(input.Value.Type == RetroTerm.Core.Protocols.TelnetServer.Parsing.InputType.Enter
                ? "\r"
                : input.Value.Value);
        }

        if (reply.Length == 0)
        {
            await session.WriteAsync("  reply   : \x1b[33m(nothing came back)\x1b[0m\r\n");
        }
        else
        {
            string text = reply.ToString();
            await session.WriteAsync($"  reply   : {ToVisible(text)}\r\n");
            await session.WriteAsync($"  hex     : {ToHex(text)}\r\n");
        }

        await session.WriteAsync($"  expected: {expected}\r\n\r\n");
    }

    /// <summary>
    /// Reads the captured chart out of the assembly.
    /// </summary>
    /// <returns>
    /// The chart bytes, or null when the resource is not in the build.
    /// </returns>
    internal static byte[]? LoadNotisChart(string resource = NotisChartResource)
    {
        using Stream? stream = typeof(TestServerApp).Assembly.GetManifestResourceStream(resource);
        if (stream == null) return null;
        var bytes = new byte[stream.Length];
        int read = 0;
        while (read < bytes.Length)
        {
            int n = stream.Read(bytes, read, bytes.Length - read);
            if (n == 0) break;
            read += n;
        }

        return bytes;
    }
}
