//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols.TelnetServer.Telnet;

namespace RetroTerm.TestServer.App;

/// <summary>
/// A drawing demo for the TDV 2200 graphic option, made here rather than captured: four pages,
/// each explained in text first and then drawn.
/// </summary>
/// <remarks>
/// The pictures carry no labels on purpose. On a TDV 2200 the text screen is hidden while a
/// picture is shown, and RetroTerm does not yet draw text sent in graphics mode into the picture
/// (BUGS.md B59), so a label would be invisible. Each page is erased the way NOTIS-BG erases its
/// charts (US ESC FF CAN), which brings the text back.
/// </remarks>
public partial class TestServerApp
{
    /// <summary>
    /// Runs the four demo pages.
    /// </summary>
    private async Task RunGfx_TdvDrawingDemoAsync(TelnetSession session)
    {
        await DemoPageAsync(session, "1 of 4 - Tektronix line styles",
            "Five lines from the top: solid (ESC `), dotted (ESC a), dot-dash (ESC b),\r\n" +
            "short dash (ESC c) and long dash (ESC d). A dashed line keeps its rhythm\r\n" +
            "round the corner of the zig-zag under them.",
            DemoLineStyles());

        await DemoPageAsync(session, "2 of 4 - filled boxes (ESC \"8)",
            "A bar chart of six filled boxes, each with an outline, on a base line.\r\n" +
            "The boxes are ESC \"8;x1;y1;x2;y2h in Tektronix units.",
            DemoFilledBars());

        await DemoPageAsync(session, "3 of 4 - board dots (ESC \"5;1h)",
            "Scaling off: the coordinates are the board's own dots, 720 across and 336 up.\r\n" +
            "A border on the outermost dots, a grid every 60 x 28 dots and both diagonals.\r\n" +
            "The border must touch all four edges of the picture.",
            DemoBoardDots());

        await DemoPageAsync(session, "4 of 4 - a curve from short lines",
            "A Lissajous figure (3:2) of 360 short lines inside a frame. A smooth closed\r\n" +
            "curve with no stray line back to the start.",
            DemoLissajous());
    }

    /// <summary>
    /// Explains a page, draws it, waits, then erases it as NOTIS-BG does.
    /// </summary>
    private static async Task DemoPageAsync(TelnetSession session, string title, string explanation, string picture)
    {
        await BeginTestAsync(session, "TDV 2200 drawing demo, page " + title);
        await session.WriteAsync(explanation);
        await session.WriteAsync("\r\n\r\nThe picture is drawn over the text, as on the real terminal.\r\n");
        await session.WriteAsync("Press Enter to draw, then Enter again for the next page...");
        await session.WaitForEnterAsync();

        await session.WriteAsync(picture);
        await session.WaitForEnterAsync();

        // Back to text: erase the picture and turn scaling on again, then a clean screen, since
        // the text cursor is left at the last plotted point.
        await session.WriteAsync("\x1f\x1b\x0c\x18\x1f\x1b\"5;0h\x18\x1b[2J\x1b[H");
    }

    /// <summary>
    /// Five horizontal lines in the five line styles, and a zig-zag in long dash.
    /// </summary>
    internal static string DemoLineStyles()
    {
        var plot = new StringBuilder();
        // \u001b, never \x1b: the C# hex escape is greedy and "\x1ba" is the ONE character 0x1BA.
        string[] styles = { "\u001b`", "\u001ba", "\u001bb", "\u001bc", "\u001bd" };
        for (int i = 0; i < styles.Length; i++)
        {
            int y = 700 - (i * 110);
            plot.Append(styles[i]);
            plot.Append('\x1d');
            plot.Append(TekPoint(100, y));
            plot.Append(TekPoint(920, y));
        }

        plot.Append("\u001bd\u001d");
        for (int i = 0; i <= 8; i++)
        {
            plot.Append(TekPoint(100 + (i * 102), (i % 2 == 0) ? 60 : 140));
        }

        plot.Append("\x1b`\x1f");
        return plot.ToString();
    }

    /// <summary>
    /// Six filled bars with outlines on a base line.
    /// </summary>
    internal static string DemoFilledBars()
    {
        int[] heights = { 180, 320, 260, 560, 420, 640 };
        var plot = new StringBuilder();

        // US first: the TDV 2200 drops ESC " in its own text and shows the rest as characters
        // (main board ROM U93 2718, decided 8 December 2026), so the first box was printed as
        // "8;120;80;210;260h" and never filled. NOTIS-BG also starts with US (1F 1B 22 ...).
        plot.Append('\x1f');
        for (int i = 0; i < heights.Length; i++)
        {
            int left = 120 + (i * 140);
            int right = left + 90;
            int top = 80 + heights[i];
            plot.Append($"\x1b\"8;{left};80;{right};{top}h");

            // The outline a few units outside the box, so both must show.
            plot.Append('\x1d');
            plot.Append(TekPoint(left - 8, 80));
            plot.Append(TekPoint(left - 8, top + 8));
            plot.Append(TekPoint(right + 8, top + 8));
            plot.Append(TekPoint(right + 8, 80));
        }

        plot.Append('\x1d');
        plot.Append(TekPoint(60, 80));
        plot.Append(TekPoint(980, 80));
        plot.Append('\x1f');
        return plot.ToString();
    }

    /// <summary>
    /// A border, a grid and the diagonals in board dots, with scaling off.
    /// </summary>
    internal static string DemoBoardDots()
    {
        var plot = new StringBuilder();
        plot.Append("\x1f\x1b\"5;1h");

        plot.Append('\x1d');
        plot.Append(TekPoint(0, 0));
        plot.Append(TekPoint(719, 0));
        plot.Append(TekPoint(719, 335));
        plot.Append(TekPoint(0, 335));
        plot.Append(TekPoint(0, 0));

        for (int x = 60; x < 720; x += 60)
        {
            plot.Append('\x1d');
            plot.Append(TekPoint(x, 0));
            plot.Append(TekPoint(x, 335));
        }

        for (int y = 28; y < 336; y += 28)
        {
            plot.Append('\x1d');
            plot.Append(TekPoint(0, y));
            plot.Append(TekPoint(719, y));
        }

        plot.Append('\x1d');
        plot.Append(TekPoint(0, 0));
        plot.Append(TekPoint(719, 335));
        plot.Append('\x1d');
        plot.Append(TekPoint(0, 335));
        plot.Append(TekPoint(719, 0));
        plot.Append('\x1f');
        return plot.ToString();
    }

    /// <summary>
    /// A 3:2 Lissajous figure of 360 short lines inside a frame.
    /// </summary>
    internal static string DemoLissajous()
    {
        var plot = new StringBuilder();
        plot.Append('\x1d');
        plot.Append(TekPoint(112, 40));
        plot.Append(TekPoint(912, 40));
        plot.Append(TekPoint(912, 740));
        plot.Append(TekPoint(112, 740));
        plot.Append(TekPoint(112, 40));

        plot.Append('\x1d');
        for (int i = 0; i <= 360; i++)
        {
            double t = i * Math.PI / 180.0;
            int x = 512 + (int)Math.Round(380 * Math.Sin(3 * t + (Math.PI / 2)));
            int y = 390 + (int)Math.Round(330 * Math.Sin(2 * t));
            plot.Append(TekPoint(x, y));
        }

        plot.Append('\x1f');
        return plot.ToString();
    }
}
