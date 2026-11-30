//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Rendering;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Rendering;

/// <summary>
/// SNAPSHOT format=html and the page it writes (ScreenHtmlWriter; VISTA-TN3270-ANALYSIS.md
/// section 2.9): the colours the renderer paints, underline, reverse video, blink, escaping, a
/// 3270 screen with fields, and the format word checked by name.
/// </summary>
public class ScreenHtmlWriterTests
{
    private static string Html(TerminalEmulatorBase emulator)
    {
        var frame = new ScreenFrame();
        emulator.CaptureLiveScreen(frame);
        return ScreenHtmlWriter.Write(frame, emulator.DisplayTheme, emulator.GraphicsColorMap, "test");
    }

    private static void Feed(TerminalEmulatorBase emulator, string text)
        => emulator.ProcessData(Encoding.Latin1.GetBytes(text.Replace("ESC", "\u001b", StringComparison.Ordinal)));

    [Fact]
    public void SgrColoursAreTheOnesTheRendererPaints()
    {
        // SGR 31 is palette index 1; SGR 44 is index 4. Both are the canonical palette under the
        // default theme, which is TerminalRenderer's own default too.
        var emulator = new VT100Emulator(80, 24);
        Feed(emulator, "ESC[31;44mRED ON BLUEESC[0m plain");
        string html = Html(emulator);

        var (r, g, b) = TerminalPalette.GetRgb(1);
        var (br, bg, bb) = TerminalPalette.GetRgb(4);
        string expected = $"style=\"color:#{r:X2}{g:X2}{b:X2};background:#{br:X2}{bg:X2}{bb:X2}\">RED ON BLUE</span>";
        Assert.Contains(expected, html, StringComparison.Ordinal);

        // Plain text is the default pair, phosphor green on near-black.
        Assert.Contains("style=\"color:#00FF88;background:#001911\"> plain", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ATabsThemeDecidesTheDefaultColours()
    {
        var emulator = new VT100Emulator(80, 24)
        {
            DisplayTheme = TerminalTheme.Colour("amber", (0xFF, 0xB0, 0x00), (0x10, 0x08, 0x00)),
        };
        Feed(emulator, "amber");
        string html = Html(emulator);

        Assert.Contains("style=\"color:#FFB000;background:#100800\">amber", html, StringComparison.Ordinal);
        Assert.Contains("body { margin: 0; background: #100800; }", html, StringComparison.Ordinal);
    }

    [Fact]
    public void UnderlineBlinkItalicAndBoldAreKept()
    {
        var emulator = new VT100Emulator(80, 24);
        Feed(emulator, "ESC[4mUNDERESC[0m ESC[5mBLINKESC[0m ESC[1mBOLDESC[0m");
        string html = Html(emulator);

        Assert.Contains("<span class=\"u\" style=\"color:#00FF88;background:#001911\">UNDER</span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"k\" style=\"color:#00FF88;background:#001911\">BLINK</span>", html, StringComparison.Ordinal);

        // Bold is drawn 40 per cent nearer white: 0 + 255 * 0.4 = 102 (0x66), 136 + 119 * 0.4 = 183 (0xB7).
        Assert.Contains("<span class=\"b\" style=\"color:#66FFB7;background:#001911\">BOLD</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ReverseVideoSwapsTheColoursAndAReversedScreenSwapsThemBack()
    {
        var emulator = new VT100Emulator(80, 24);
        Feed(emulator, "ESC[7mREVERSEDESC[0m");
        string html = Html(emulator);
        Assert.Contains("style=\"color:#001911;background:#00FF88\">REVERSED</span>", html, StringComparison.Ordinal);

        // DECSCNM: the page is inverted, and the cell marked reverse comes out normal.
        Feed(emulator, "ESC[?5h");
        html = Html(emulator);
        Assert.Contains("style=\"color:#00FF88;background:#001911\">REVERSED</span>", html, StringComparison.Ordinal);
        Assert.Contains("body { margin: 0; background: #00FF88; }", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AmpersandLessThanAndGreaterThanAreEscaped()
    {
        var emulator = new VT100Emulator(80, 24);
        Feed(emulator, "a<b> & c");
        string html = Html(emulator);

        Assert.Contains(">a&lt;b&gt; &amp; c", html, StringComparison.Ordinal);
        Assert.DoesNotContain("a<b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTitleIsEscapedToo()
    {
        var frame = new ScreenFrame();
        new VT100Emulator(10, 2).CaptureLiveScreen(frame);
        string html = ScreenHtmlWriter.Write(frame, null, null, "<b>&");
        Assert.Contains("<title>&lt;b&gt;&amp;</title>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryRowIsOneLineOfTheScreenWidth()
    {
        var emulator = new VT100Emulator(20, 3);
        Feed(emulator, "top\r\nmiddle\r\nend");
        string html = Html(emulator);

        int start = html.IndexOf("<pre>", StringComparison.Ordinal) + 5;
        int end = html.IndexOf("</pre>", StringComparison.Ordinal);
        string[] lines = html.Substring(start, end - start).Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Contains(">top                 <", lines[0], StringComparison.Ordinal);
        Assert.Contains(">end                 <", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void A3270FieldAttributeIsABlankAndTheFieldKeepsItsColourAndUnderscore()
    {
        // Row 0, column 0: Start Field Extended - unprotected, colour red (X'F2'), highlighting
        // underscore (X'F4') (GA23-0059-4 p. 4-9) - then the text A<B&C>.
        var emulator = new Ibm3270Emulator(2);
        var data = new List<byte>
        {
            Command3270.EraseWrite, 0xC3,
            Order3270.SetBufferAddress, 0x40, 0x40,
            Order3270.StartFieldExtended, 3, 0xC0, 0x40, 0x42, 0xF2, 0x41, 0xF4,
        };
        string text = "A<B&C>";
        for (int i = 0; i < text.Length; i++)
        {
            Assert.True(CodePage.Cp037.TryFromUnicode(text[i], out byte b));
            data.Add(b);
        }
        data.Add(Order3270.StartField);
        data.Add(0x60);
        emulator.ProcessData(data.ToArray());

        TerminalCell attributeCell = emulator.GetBuffer().GetCell(0, 0);
        TerminalCell textCell = emulator.GetBuffer().GetCell(0, 1);
        Assert.Equal((uint)' ', attributeCell.Codepoint);
        Assert.True(textCell.Attributes.HasAttribute(CharacterAttributes.Underline));

        string html = Html(emulator);
        int pre = html.IndexOf("<pre>", StringComparison.Ordinal);

        // The attribute position: a blank in the default colours, at the very start of the screen.
        Assert.StartsWith("<pre><span style=\"color:#", html.Substring(pre), StringComparison.Ordinal);
        string firstRun = html.Substring(pre, html.IndexOf("</span>", pre, StringComparison.Ordinal) - pre);
        Assert.EndsWith("\"> ", firstRun, StringComparison.Ordinal);

        // The field: its own colour, underlined, the text escaped.
        string colour = HexOf(textCell.Foreground, emulator);
        Assert.Contains("<span class=\"u\" style=\"color:" + colour, html, StringComparison.Ordinal);
        Assert.Contains("\">A&lt;B&amp;C&gt;</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SnapshotSavesHtmlAndRefusesAnUnknownFormatByName()
    {
        string dir = Path.Combine(Path.GetTempPath(), "retroterm-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var emulator = new VT100Emulator(80, 24);
            Feed(emulator, "ESC[32mgreen&");
            using var session = new TerminalSession(emulator, "SnapshotHtml");
            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);

            string page = Path.Combine(dir, "screen.html");
            var saved = await registry.ExecuteAsync("SNAPSHOT", session,
                new CommandArgs(new Dictionary<string, string> { ["file"] = page, ["format"] = "html" }), CancellationToken.None);
            Assert.True(saved.Success, saved.Error);
            string html = File.ReadAllText(page);
            Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
            Assert.Contains(">green&amp;", html, StringComparison.Ordinal);

            // Text is still the default, and still the characters only.
            string plain = Path.Combine(dir, "screen.txt");
            var text = await registry.ExecuteAsync("SNAPSHOT", session,
                new CommandArgs(new Dictionary<string, string> { ["file"] = plain }), CancellationToken.None);
            Assert.True(text.Success, text.Error);
            Assert.StartsWith("green&", File.ReadAllText(plain), StringComparison.Ordinal);

            // Any other word is refused by name and nothing is written.
            string other = Path.Combine(dir, "screen.pdf");
            var refused = await registry.ExecuteAsync("SNAPSHOT", session,
                new CommandArgs(new Dictionary<string, string> { ["file"] = other, ["format"] = "pdf" }), CancellationToken.None);
            Assert.False(refused.Success);
            Assert.Contains("pdf", refused.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(other));

            var direct = await SnapshotCommand.SaveAsync(session, other, "pdf");
            Assert.False(direct.Success);
            Assert.Contains("'pdf'", direct.Error, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    // The hex the page should carry for a 3270 cell's foreground: the 3270 colours are RGB or
    // indexed, resolved as the renderer resolves them under the default theme.
    private static string HexOf(TerminalColor colour, TerminalEmulatorBase emulator)
    {
        (byte R, byte G, byte B) rgb;
        if (colour.IsRgb)
        {
            rgb = colour.ToRgb();
        }
        else if (colour.IsIndexed)
        {
            rgb = TerminalPalette.GetRgb(colour.Index);
        }
        else
        {
            rgb = (emulator.DisplayTheme ?? ScreenHtmlWriter.DefaultTheme).DefaultForeground;
        }

        return $"#{rgb.R:X2}{rgb.G:X2}{rgb.B:X2}";
    }
}
