//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.Text;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Graphics;

namespace RetroTerm.Core.Terminal.Rendering;

/// <summary>
/// Writes a screen as one self-contained HTML page: every cell's colours, underline, reverse
/// video, blink, italic, strike-through and bold, in the colours the tab is drawn in.
/// </summary>
/// <remarks>
/// <para><b>Why this is in Core and not in the window</b></para>
/// SNAPSHOT format=html reaches it from a script and from MCP as well as from the menu, and none
/// of those has a window to ask (VISTA-TN3270-ANALYSIS.md section 2.9, PLAN.md). It reads a
/// <see cref="ScreenFrame"/>, the same plain picture of the screen the renderer draws from, so
/// every terminal type (VT, TDV, 3270, Tektronix text) comes out the same way.
///
/// <para><b>The colours are the ones the renderer paints</b></para>
/// The rules below are TerminalRenderer.GetCellForeground, GetCellBackground and DrawRow,
/// followed in the same order: a ReGIS plane value first, then the theme's base colour or the
/// canonical palette for an indexed colour, then Dim at half brightness (Dim wins over Bold), then
/// Bold 40 per cent nearer white; reverse video is an exclusive-or of the cell's Reverse and the
/// whole-screen DECSCNM, swapping the two finished colours. A change there must be made here too;
/// ScreenHtmlWriterTests pins the numbers.
///
/// <para><b>What is left out</b></para>
/// Graphics planes (Sixel, ReGIS drawings, Tektronix vectors), the cursor, the selection and
/// double-height lines: this is the TEXT of the screen. A double-width line is drawn stretched to
/// twice its width, as on screen, showing only the left half of the buffer row as the renderer does.
/// A 3270 field attribute position is already a blank cell in the buffer (Ibm3270Emulator.CellFor,
/// GA23-0059-4 p. 4-13), so it comes out as a blank here with nothing extra to do.
/// </remarks>
public static class ScreenHtmlWriter
{
    /// <summary>
    /// The colours the renderer starts with when nobody has given it a theme (TerminalRenderer's
    /// own default, phosphor green on near-black). Used when the emulator was never told a theme,
    /// which is the case for a session with no window, so a saved page matches what a window would
    /// have shown.
    /// </summary>
    public static TerminalTheme DefaultTheme { get; } = TerminalTheme.Colour("Default", (0, 255, 136), (0, 25, 17));

    // Style flags of one run of cells. Colours are kept apart as packed 0xRRGGBB.
    private const int FlagUnderline = 1;
    private const int FlagBlink = 2;
    private const int FlagItalic = 4;
    private const int FlagStrike = 8;
    private const int FlagBold = 16;

    /// <summary>
    /// Writes the screen as an HTML page.
    /// </summary>
    /// <param name="frame">
    /// The screen, captured on the session pump.
    /// </param>
    /// <param name="theme">
    /// The colours the tab is drawn in, or null for <see cref="DefaultTheme"/>.
    /// </param>
    /// <param name="regisColours">
    /// The emulator's graphics colour map, for text ReGIS has recoloured; null when there is none.
    /// </param>
    /// <param name="title">
    /// The page title; escaped here.
    /// </param>
    /// <returns>
    /// The whole page.
    /// </returns>
    public static string Write(ScreenFrame frame, TerminalTheme? theme, GraphicsColorMap? regisColours, string title)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        theme ??= DefaultTheme;
        Defaults(frame, theme, out int defaultForeground, out int defaultBackground);

        // Under DECSCNM the ground itself is the foreground colour.
        int pageForeground = frame.ReverseScreen ? defaultBackground : defaultForeground;
        int pageBackground = frame.ReverseScreen ? defaultForeground : defaultBackground;

        var html = new StringBuilder(frame.Width * frame.Height * 8 + 1024);
        html.Append("<!DOCTYPE html>\n<html>\n<head>\n<meta charset=\"utf-8\">\n<title>");
        AppendEscaped(html, title ?? "");
        html.Append("</title>\n<style>\n");
        html.Append("body { margin: 0; background: ").Append(Hex(pageBackground)).Append("; }\n");
        html.Append("pre { margin: 0; padding: 12px; font-family: \"Cascadia Mono\", Consolas, \"DejaVu Sans Mono\", \"Courier New\", monospace; ");
        html.Append("font-size: 16px; line-height: 1.25em; color: ").Append(Hex(pageForeground));
        html.Append("; background: ").Append(Hex(pageBackground)).Append("; }\n");
        // inline-block with the line's full height, so a coloured background fills the whole line
        // and two coloured lines touch, as cells do on screen.
        html.Append("pre span { display: inline-block; height: 1.25em; vertical-align: top; }\n");
        html.Append(".w { transform: scaleX(2); transform-origin: left; }\n");
        html.Append(".u { text-decoration: underline; }\n");
        html.Append(".s { text-decoration: line-through; }\n");
        html.Append(".u.s { text-decoration: underline line-through; }\n");
        html.Append(".i { font-style: italic; }\n");
        html.Append(".b { font-weight: bold; }\n");
        // Blink takes the glyph away and keeps the background, as TerminalRenderer does.
        html.Append(".k { animation: rt-blink 1s step-end infinite; }\n");
        html.Append("@keyframes rt-blink { 50% { color: transparent; } }\n");
        html.Append("</style>\n</head>\n<body>\n<pre>");

        for (int row = 0; row < frame.Height; row++)
        {
            bool doubleWidth = frame.Width > 0 && frame[row, 0].DoubleWidth;
            int lastColumn = doubleWidth ? frame.Width / 2 - 1 : frame.Width - 1;
            if (doubleWidth)
            {
                html.Append("<span class=\"w\">");
            }

            bool runOpen = false;
            int runForeground = 0, runBackground = 0, runFlags = 0;
            for (int col = 0; col <= lastColumn; col++)
            {
                TerminalCell cell = frame[row, col];
                if (cell.IsWideTrail)
                {
                    // The right half of a wide character draws nothing of its own.
                    continue;
                }

                CellLook(frame, cell, theme, defaultForeground, defaultBackground, regisColours,
                    out int foreground, out int background, out int flags);

                if (!runOpen || foreground != runForeground || background != runBackground || flags != runFlags)
                {
                    if (runOpen)
                    {
                        html.Append("</span>");
                    }

                    OpenSpan(html, foreground, background, flags);
                    runOpen = true;
                    runForeground = foreground;
                    runBackground = background;
                    runFlags = flags;
                }

                AppendCellText(html, cell);
            }

            if (runOpen)
            {
                html.Append("</span>");
            }
            if (doubleWidth)
            {
                html.Append("</span>");
            }
            if (row < frame.Height - 1)
            {
                html.Append('\n');
            }
        }

        html.Append("</pre>\n</body>\n</html>\n");
        return html.ToString();
    }

    /// <summary>
    /// Writes how the screen LOOKS, as text: one line per run of cells with the same colours and
    /// style, with the colours the renderer paints (the same rules as <see cref="Write"/>), and on
    /// a screen made of fields whether each run is protected or input.
    /// </summary>
    /// <remarks>
    /// For READSCREEN attributes=true (Ronny, 26 December 2026: an MCP screen read that reports
    /// colours and protected fields, not only text). Rows and columns are counted from 1. On a
    /// screen without fields, runs in the page's own colours with no style are left out, so a plain
    /// screen gives no lines; on a field screen every run is listed, because protected or input is
    /// the point there. A line reads, for example,
    /// "row 3 col 1-10: #00ff88 on #001911 bold underline protected".
    /// </remarks>
    /// <param name="frame">
    /// The screen, captured on the session pump.
    /// </param>
    /// <param name="theme">
    /// The colours the tab is drawn in, or null for <see cref="DefaultTheme"/>.
    /// </param>
    /// <param name="regisColours">
    /// The emulator's graphics colour map, for text ReGIS has recoloured; null when there is none.
    /// </param>
    /// <param name="isProtected">
    /// For a screen made of fields (a 3270): whether the cell at a row and column (from 0) is in a
    /// protected field, or null when the screen has no fields. Null for any other terminal.
    /// </param>
    /// <returns>
    /// The lines, joined by newlines; empty when there is nothing to report.
    /// </returns>
    public static string WriteLook(ScreenFrame frame, TerminalTheme? theme, GraphicsColorMap? regisColours,
        Func<int, int, bool?>? isProtected)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        theme ??= DefaultTheme;
        Defaults(frame, theme, out int defaultForeground, out int defaultBackground);
        int pageForeground = frame.ReverseScreen ? defaultBackground : defaultForeground;
        int pageBackground = frame.ReverseScreen ? defaultForeground : defaultBackground;

        var text = new StringBuilder(1024);
        for (int row = 0; row < frame.Height; row++)
        {
            bool doubleWidth = frame.Width > 0 && frame[row, 0].DoubleWidth;
            int lastColumn = doubleWidth ? frame.Width / 2 - 1 : frame.Width - 1;
            int runStart = -1;
            int runForeground = 0, runBackground = 0, runFlags = 0;
            bool? runProtected = null;
            for (int col = 0; col <= lastColumn + 1; col++)
            {
                bool end = col > lastColumn;
                int foreground = 0, background = 0, flags = 0;
                bool? cellProtected = null;
                if (!end)
                {
                    TerminalCell cell = frame[row, col];
                    CellLook(frame, cell, theme, defaultForeground, defaultBackground, regisColours,
                        out foreground, out background, out flags);
                    cellProtected = isProtected?.Invoke(row, col);
                }

                if (runStart >= 0 && (end || foreground != runForeground || background != runBackground
                    || flags != runFlags || cellProtected != runProtected))
                {
                    bool plain = runForeground == pageForeground && runBackground == pageBackground
                        && runFlags == 0 && runProtected == null;
                    if (!plain)
                    {
                        AppendLookLine(text, row, runStart, col - 1, runForeground, runBackground, runFlags, runProtected);
                    }

                    runStart = -1;
                }

                if (!end && runStart < 0)
                {
                    runStart = col;
                    runForeground = foreground;
                    runBackground = background;
                    runFlags = flags;
                    runProtected = cellProtected;
                }
            }
        }

        return text.ToString();
    }

    // One line of WriteLook.
    private static void AppendLookLine(StringBuilder text, int row, int first, int last,
        int foreground, int background, int flags, bool? protectedField)
    {
        if (text.Length > 0)
        {
            text.Append('\n');
        }

        text.Append("row ").Append(row + 1).Append(" col ").Append(first + 1);
        if (last > first)
        {
            text.Append('-').Append(last + 1);
        }

        text.Append(": ").Append(Hex(foreground)).Append(" on ").Append(Hex(background));
        if ((flags & FlagBold) != 0) text.Append(" bold");
        if ((flags & FlagItalic) != 0) text.Append(" italic");
        if ((flags & FlagUnderline) != 0) text.Append(" underline");
        if ((flags & FlagStrike) != 0) text.Append(" strikethrough");
        if ((flags & FlagBlink) != 0) text.Append(" blink");
        if (protectedField == true) text.Append(" protected");
        else if (protectedField == false) text.Append(" input");
    }

    // The page's two colours: the theme's pair, or a Sixel image's colour map standing in for it
    // (TerminalRenderer.ApplyImageColours).
    private static void Defaults(ScreenFrame frame, TerminalTheme theme, out int foreground, out int background)
    {
        foreground = frame.ImageForeground.HasValue
            ? Pack(frame.ImageForeground.Value.R, frame.ImageForeground.Value.G, frame.ImageForeground.Value.B)
            : Pack(theme.DefaultForeground.R, theme.DefaultForeground.G, theme.DefaultForeground.B);
        background = frame.ImageBackground.HasValue
            ? Pack(frame.ImageBackground.Value.R, frame.ImageBackground.Value.G, frame.ImageBackground.Value.B)
            : Pack(theme.DefaultBackground.R, theme.DefaultBackground.G, theme.DefaultBackground.B);
    }

    // The finished colours and style flags of one cell, by the renderer's rules (see the remarks on
    // this class): the ONE place both Write and WriteLook take them from.
    private static void CellLook(ScreenFrame frame, in TerminalCell cell, TerminalTheme theme,
        int defaultForeground, int defaultBackground, GraphicsColorMap? regisColours,
        out int foreground, out int background, out int flags)
    {
        foreground = CellForeground(cell, theme, defaultForeground, regisColours);
        background = CellBackground(cell, theme, defaultBackground);
        if (cell.Attributes.HasAttribute(CharacterAttributes.Reverse) != frame.ReverseScreen)
        {
            (foreground, background) = (background, foreground);
        }

        flags = 0;
        if (cell.Attributes.HasAttribute(CharacterAttributes.Underline)
            || cell.CharacterSet == Emulators.TerminalEmulatorBase.UnderlinedBlankCharacterSet)
        {
            flags |= FlagUnderline;
        }
        if (cell.Attributes.HasAttribute(CharacterAttributes.Blink)
            || cell.Attributes.HasAttribute(CharacterAttributes.RapidBlink))
        {
            flags |= FlagBlink;
        }
        if (cell.Attributes.HasAttribute(CharacterAttributes.Italic)) flags |= FlagItalic;
        if (cell.Attributes.HasAttribute(CharacterAttributes.Strikethrough)) flags |= FlagStrike;
        if (cell.Attributes.HasAttribute(CharacterAttributes.Bold)) flags |= FlagBold;
    }

    /// <summary>
    /// Escapes the three characters that mean something in HTML text: ampersand, less-than and
    /// greater-than. Quotes are left alone; nothing written here is inside an attribute.
    /// </summary>
    /// <param name="html">
    /// Where to write.
    /// </param>
    /// <param name="text">
    /// The text.
    /// </param>
    internal static void AppendEscaped(StringBuilder html, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            AppendEscapedChar(html, text[i]);
        }
    }

    private static void AppendEscapedChar(StringBuilder html, char c)
    {
        switch (c)
        {
            case '&': html.Append("&amp;"); break;
            case '<': html.Append("&lt;"); break;
            case '>': html.Append("&gt;"); break;
            default: html.Append(c); break;
        }
    }

    private static void AppendCellText(StringBuilder html, in TerminalCell cell)
    {
        uint code = cell.Codepoint;

        // Hidden (SGR 8, a 3270 nondisplay field is already blank) keeps its background and loses
        // its glyph, as on screen. Control codes are not text a page can hold, and an empty cell
        // (code 0) is a blank.
        if (cell.Attributes.HasAttribute(CharacterAttributes.Hidden)
            || code < 0x20 || (code >= 0x7F && code < 0xA0)
            || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF))
        {
            html.Append(' ');
            return;
        }

        if (code <= 0xFFFF)
        {
            AppendEscapedChar(html, (char)code);
            return;
        }

        html.Append(char.ConvertFromUtf32((int)code));
    }

    private static void OpenSpan(StringBuilder html, int foreground, int background, int flags)
    {
        html.Append("<span");
        if (flags != 0)
        {
            html.Append(" class=\"");
            bool first = true;
            AppendClass(html, flags, FlagUnderline, "u", ref first);
            AppendClass(html, flags, FlagStrike, "s", ref first);
            AppendClass(html, flags, FlagItalic, "i", ref first);
            AppendClass(html, flags, FlagBold, "b", ref first);
            AppendClass(html, flags, FlagBlink, "k", ref first);
            html.Append('"');
        }

        html.Append(" style=\"color:").Append(Hex(foreground)).Append(";background:").Append(Hex(background)).Append("\">");
    }

    private static void AppendClass(StringBuilder html, int flags, int flag, string name, ref bool first)
    {
        if ((flags & flag) == 0) return;
        if (!first) html.Append(' ');
        html.Append(name);
        first = false;
    }

    // TerminalRenderer.GetCellForeground, step for step.
    private static int CellForeground(in TerminalCell cell, TerminalTheme theme, int defaultForeground, GraphicsColorMap? regisColours)
    {
        // A plane value ReGIS wrote takes its colour from the graphics map and nothing else.
        if (cell.HasRegisColor && regisColours != null)
        {
            GraphicsColor mapped = regisColours.Register(cell.RegisColorIndex);
            return Pack(mapped.R, mapped.G, mapped.B);
        }

        int colour = Resolve(cell.Foreground, theme, defaultForeground);
        int r = (colour >> 16) & 0xFF, g = (colour >> 8) & 0xFF, b = colour & 0xFF;

        // Dim: half brightness, and the renderer returns before Bold is looked at.
        if (cell.Attributes.HasAttribute(CharacterAttributes.Dim))
        {
            return Pack((byte)(r * 0.5), (byte)(g * 0.5), (byte)(b * 0.5));
        }

        // Bold: 40 per cent nearer white, the phosphor reinforcement the renderer draws.
        if (cell.Attributes.HasAttribute(CharacterAttributes.Bold))
        {
            return Pack(
                (byte)Math.Min(255, r + (255 - r) * 0.4),
                (byte)Math.Min(255, g + (255 - g) * 0.4),
                (byte)Math.Min(255, b + (255 - b) * 0.4));
        }

        return colour;
    }

    // TerminalRenderer.GetCellBackground.
    private static int CellBackground(in TerminalCell cell, TerminalTheme theme, int defaultBackground)
        => Resolve(cell.Background, theme, defaultBackground);

    private static int Resolve(TerminalColor colour, TerminalTheme theme, int defaultColour)
    {
        if (colour.IsIndexed)
        {
            // The theme gets first refusal on each index, then the canonical palette
            // (TerminalRenderer.InitializeColorPalette).
            if (!theme.TryGetBaseColour(colour.Index, out var themed))
            {
                themed = TerminalPalette.GetRgb(colour.Index);
            }
            return Pack(themed.R, themed.G, themed.B);
        }

        if (colour.IsRgb)
        {
            var (r, g, b) = colour.ToRgb();
            return Pack(r, g, b);
        }

        return defaultColour;
    }

    private static int Pack(byte r, byte g, byte b) => (r << 16) | (g << 8) | b;

    private static string Hex(int colour) => "#" + colour.ToString("X6", CultureInfo.InvariantCulture);
}
