//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;

using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Rendering;
using RetroTerm.Desktop;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// View, Save Screen as Text and Save Screen as HTML (VISTA-TN3270-ANALYSIS.md section 2.9): the
/// two items are there, and a click saves the active tab's screen through SNAPSHOT's own code.
/// </summary>
[Collection("Avalonia")]
public class SaveScreenMenuTests
{
    [AvaloniaFact]
    public async Task BothItemsSaveTheActiveTabsScreen()
    {
        string dir = Path.Combine(Path.GetTempPath(), "retroterm-savescreen-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var window = new MainWindow();
        try
        {
            MenuItem? textItem = window.FindControl<MenuItem>("SaveScreenAsTextMenuItem");
            MenuItem? htmlItem = window.FindControl<MenuItem>("SaveScreenAsHtmlMenuItem");
            Assert.NotNull(textItem);
            Assert.NotNull(htmlItem);
            Assert.Equal("Save Screen as Te_xt...", textItem.Header);
            Assert.Equal("Save Screen as _HTML...", htmlItem.Header);

            var tab = window.ActiveTabForTesting;
            Assert.NotNull(tab);
            await tab.Session.RunOnSessionThreadAsync(() =>
            {
                tab.Session.Emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b[31mmenu <save>\u001b[0m"));
            });

            string? askedFormat = null;
            window.ChooseScreenSaveFileForTesting = format =>
            {
                askedFormat = format;
                return Task.FromResult<string?>(Path.Combine(dir, "screen." + format));
            };

            htmlItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenSaveForTesting;
            Assert.Equal("html", askedFormat);
            string html = File.ReadAllText(Path.Combine(dir, "screen.html"));
            Assert.Contains(">menu &lt;save&gt;</span>", html, StringComparison.Ordinal);

            textItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenSaveForTesting;
            Assert.Equal("text", askedFormat);
            Assert.Contains("menu <save>", File.ReadAllText(Path.Combine(dir, "screen.text")), StringComparison.Ordinal);

            // Cancelling the picker writes nothing.
            window.ChooseScreenSaveFileForTesting = _ => Task.FromResult<string?>(null);
            htmlItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await window.LastScreenSaveForTesting;
            Assert.Equal(2, Directory.GetFiles(dir).Length);
        }
        finally
        {
            window.Close();
            Directory.Delete(dir, true);
        }
    }

    [AvaloniaFact]
    public void TheHtmlPageAndTheRenderedPictureOfOneScreenAreSavedSideBySide()
    {
        // Not an assertion on looks: the page and the rendered PNG of the same screen are written
        // next to each other in images\rendered so a person can open both and compare them.
        var emulator = new VT100Emulator(80, 24);
        string e = "\u001b";
        emulator.ProcessData(Encoding.ASCII.GetBytes(
            e + "[1;1HRetroTerm screen as HTML" +
            e + "[3;1H" + e + "[31mred " + e + "[32mgreen " + e + "[33myellow " + e + "[34mblue " + e + "[35mmagenta " + e + "[36mcyan" + e + "[0m" +
            e + "[4;1H" + e + "[41;37m white on red " + e + "[0m " + e + "[44;33m yellow on blue " + e + "[0m" +
            e + "[6;1H" + e + "[4munderlined" + e + "[0m " + e + "[7mreverse video" + e + "[0m " + e + "[1mbold" + e + "[0m " + e + "[2mdim" + e + "[0m " + e + "[5mblink" + e + "[0m" +
            e + "[8;1Hescaped: a < b && c > d"));

        using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "screen-html-sample");
        var frame = new ScreenFrame();
        emulator.CaptureLiveScreen(frame);
        string html = ScreenHtmlWriter.Write(frame, emulator.DisplayTheme, emulator.GraphicsColorMap, "screen-html-sample");
        Assert.NotNull(shot.SavedPath);
        File.WriteAllText(Path.ChangeExtension(shot.SavedPath, ".html"), html);
        Assert.Contains("a &lt; b &amp;&amp; c &gt; d", html, StringComparison.Ordinal);
    }
}
