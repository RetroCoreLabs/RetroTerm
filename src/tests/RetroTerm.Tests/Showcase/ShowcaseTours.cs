//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.Avalonia;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Showcase;

/// <summary>
/// The frames for the animated pictures in the README and the tour pages (Ronny, 20 December
/// 2026): each tour drives the real main window, headless, and writes numbered PNGs to
/// <c>Avalonia\images\showcase\TOUR\</c>. <c>tools\make-showcase-gifs.ps1</c> runs these and turns
/// each folder into <c>docs\images\tour\TOUR.gif</c> with ffmpeg.
/// </summary>
/// <remarks>
/// Category "Showcase", so <c>make-showcase-gifs.ps1</c> can run just these. They also run in both
/// test gates and on GitHub (about a second each), which keeps them working as the window
/// changes. The DEC tour needs the vt340test and vt340regis corpora, fetched on demand by
/// <c>tools\fetch-conformance-corpora.ps1</c> (the GitHub workflow fetches them first). A tour
/// whose input is missing FAILS and says what to fetch; it never makes a GIF with a scene left out.
/// </remarks>
[Collection("Avalonia")]
[Trait("Category", "Showcase")]
public sealed class ShowcaseTours
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;

    private static string TestsFolder => Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(typeof(ShowcaseTours).Assembly.Location) ?? "", "..", "..", ".."));

    /// <summary>
    /// DEC graphics: Sixel pictures and ReGIS drawings on a VT340, then the Galileo probe and a
    /// DNA strand turning, the Hubble telescope and the world map on a Tektronix 4014.
    /// </summary>
    /// <returns>A task that completes when every frame is written.</returns>
    [AvaloniaFact]
    public async Task DecAndTektronixGraphics()
    {
        string vt340 = Path.Combine(TestsFolder, "Conformance", "vt340test");
        string regis = Path.Combine(TestsFolder, "Conformance", "vt340regis");
        string tek = Path.Combine(TestsFolder, "Showcase", "tek");
        Assert.True(File.Exists(Path.Combine(vt340, "colorwheel.six")),
            "The vt340test corpus is not fetched: run tools\\fetch-conformance-corpora.ps1 first.");
        Assert.True(File.Exists(Path.Combine(regis, "hersheydemo.regis")),
            "The vt340regis samples are not fetched: run tools\\fetch-conformance-corpora.ps1 first.");

        var tour = new Tour("dec-graphics");
        MainWindow window = NewWindow();
        try
        {
            TabSession dec = window.AddTabForTesting("vt340 graphics", "VT340");
            var decLine = new InMemoryConnection();
            await dec.Session.ConnectAsync(decLine);
            window.SelectTabForTesting(dec);

            // A Sixel or ReGIS picture may set colour register 0, the screen background, and on a
            // VT340 that stays set for the next picture. The corpus's own resetpalette.regis puts
            // the default colours back before each one, so no picture inherits the last one's.
            byte[] resetPalette = File.ReadAllBytes(Path.Combine(regis, "resetpalette.regis"));
            string[] sixels = { "colorwheel.six", "steiner.six", "cat-vt340.six", "enigma.six" };
            for (int i = 0; i < sixels.Length; i++)
            {
                await Show(dec, decLine, resetPalette);
                await Show(dec, decLine, ClearScreen);
                await Show(dec, decLine, File.ReadAllBytes(Path.Combine(vt340, sixels[i])));
                tour.Frame(window, hold: 3);
            }

            // hersheydemo.regis was made with "plotutils hersheydemo -T regis --rotation 90"
            // (vt340regis README), so its text is sideways in the file itself.
            await Show(dec, decLine, resetPalette);
            await Show(dec, decLine, ClearScreen);
            await Show(dec, decLine, File.ReadAllBytes(Path.Combine(regis, "hersheydemo.regis")));
            tour.Frame(window, hold: 4);

            // A ReGIS test card from the same corpus (registest.sh): a plaid of filled colour bars.
            await Show(dec, decLine, resetPalette);
            await Show(dec, decLine, ClearScreen);
            await Show(dec, decLine, File.ReadAllBytes(Path.Combine(regis, "registest-plaid.regis")));
            tour.Frame(window, hold: 3);

            TabSession tek4014 = window.AddTabForTesting("tek4014 graphics", "TEK4014");
            var tekLine = new InMemoryConnection();
            await tek4014.Session.ConnectAsync(tekLine);
            window.SelectTabForTesting(tek4014);

            // GALSPIN and DNASPIN hold twelve pictures each, every one starting with ESC FF (erase):
            // one frame each, so the probe and the strand turn.
            string[] spins = { "GALSPIN.PLT", "DNASPIN.PLT" };
            for (int f = 0; f < spins.Length; f++)
            {
                byte[] spin = File.ReadAllBytes(Path.Combine(tek, spins[f]));
                int start = 0;
                for (int i = 1; i <= spin.Length; i++)
                {
                    bool end = i == spin.Length || (spin[i] == 0x1B && i + 1 < spin.Length && spin[i + 1] == 0x0C);
                    if (!end) continue;
                    await Show(tek4014, tekLine, spin.AsSpan(start, i - start).ToArray());
                    tour.Frame(window, hold: 1);
                    start = i;
                }
            }

            await Show(tek4014, tekLine, File.ReadAllBytes(Path.Combine(tek, "HUBBLE.PLT")));
            tour.Frame(window, hold: 3);

            await Show(tek4014, tekLine, File.ReadAllBytes(Path.Combine(tek, "WORLD.PLT")));
            tour.Frame(window, hold: 4);
        }
        finally
        {
            window.Close();
        }

        Assert.True(tour.Count > 15, "the tour wrote " + tour.Count + " frames");
    }

    /// <summary>
    /// Look and feel: the welcome screen in every built-in theme, then the connection sidebar
    /// open, cut to a strip of icons, and hidden.
    /// </summary>
    [AvaloniaFact]
    /// <returns>A task that completes when every frame is written.</returns>
    public async Task LookAndFeel()
    {
        var tour = new Tour("look-and-feel");
        MainWindow window = NewWindow();
        try
        {
            ThemeDefinition[] themes = BuiltInThemes.All;
            for (int i = 0; i < themes.Length; i++)
            {
                ThemeManager.Instance.ApplyTheme(themes[i], persist: false);
                tour.Frame(window, hold: 2);
            }

            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            string[] sidebar = { "narrow", "hidden", "open" };
            for (int i = 0; i < sidebar.Length; i++)
            {
                Assert.True((await window.RunUiCommandAsync("ui.sidepanel", "state", sidebar[i])).Success, "side panel " + sidebar[i]);
                tour.Frame(window, hold: 2);
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            window.Close();
        }

        Assert.True(tour.Count >= 2 * BuiltInThemes.All.Length, "the tour wrote " + tour.Count + " frames");
    }

    /// <summary>
    /// The virtual keyboard: the TDV 2200 keyboard in several national layouts, then the IBM 3278
    /// keyboard when an IBM tab is in front. Frames are of the keyboard window itself.
    /// </summary>
    /// <returns>A task that completes when every frame is written.</returns>
    [AvaloniaFact]
    public async Task VirtualKeyboard()
    {
        var tour = new Tour("virtual-keyboard");
        MainWindow window = NewWindow();
        VirtualKeyboardWindow? keyboard = null;
        try
        {
            TabSession tdv = window.AddTabForTesting("sintran", "TDV2200");
            await tdv.Session.ConnectAsync(new InMemoryConnection());
            window.SelectTabForTesting(tdv);
            Dispatcher.UIThread.RunJobs();
            keyboard = window.ToggleVirtualKeyboardForTesting();
            Dispatcher.UIThread.RunJobs();

            string[] layouts = { "Norwegian", "Swedish", "German", "USASCII" };
            for (int i = 0; i < layouts.Length; i++)
            {
                keyboard.SetLayout(layouts[i]);
                tour.Frame(keyboard, hold: 2);
            }

            TabSession ibm = window.AddTabForTesting("tk5", "IBM-3279-2");
            await ibm.Session.ConnectAsync(new InMemoryConnection());
            window.SelectTabForTesting(ibm);
            Dispatcher.UIThread.RunJobs();
            Assert.True(keyboard.ShowsDescribedKeyboard, "the IBM tab shows its own keyboard");
            tour.Frame(keyboard, hold: 3);
        }
        finally
        {
            if (keyboard != null)
            {
                keyboard.AllowClose = true;
                keyboard.Close();
            }

            window.Close();
        }

        Assert.True(tour.Count >= 10, "the tour wrote " + tour.Count + " frames");
    }

    /// <summary>
    /// Printing from MVS, from a recording: a real TK5 job (JES2 printer 00E, IEBGENER, recorded
    /// 29 November 2026) arrives on an IBM 1403 line printer tab, the print preview shows its
    /// sheets on green tractor-feed paper, and then each sheet as the PDF gets it.
    /// </summary>
    /// <returns>A task that completes when every frame is written.</returns>
    [AvaloniaFact]
    public async Task MvsPrintingFromARecording()
    {
        byte[] recorded = File.ReadAllBytes(Path.Combine(TestsFolder, "Ibm3270", "Recordings", "tk5-1403-jes2-job.bin"));
        var tour = new Tour("mvs-printing");
        // The job is written when the tab's connection closes: into a folder of the tour's own,
        // never the user's real printer folder (the first run of this tour wrote one there).
        string before = ThemeManager.Instance.PrintFolder;
        string printFolder = Path.Combine(Path.GetTempPath(), "retroterm-showcase-print-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(printFolder);
        ThemeManager.Instance.SetPrintFolder(printFolder, persist: false);
        MainWindow window = NewWindow();
        PrintPreviewWindow? preview = null;
        try
        {
            TabSession printer = window.AddTabForTesting("tk5 printer 00E", "IBM-1403");
            var line = new InMemoryConnection();
            await printer.Session.ConnectAsync(line);
            window.SelectTabForTesting(printer);
            await Show(printer, line, recorded);
            tour.Frame(window, hold: 3);

            var paper = new RetroTerm.Ibm3270.LinePrinterPaper();
            paper.Write(recorded);
            RetroTerm.Core.Terminal.Printing.PrintJob? job = paper.TakeJob();
            Assert.NotNull(job);
            var sheets = RetroTerm.Desktop.Printing.PrintPreview.For(job!,
                new RetroTerm.Desktop.Printing.PdfPaperOptions(null, true, RetroTerm.Core.Protocols.ConnectionFactory.TractorPaperColours.Green));
            preview = new PrintPreviewWindow("LPRTEST, job 43", sheets, () => Task.CompletedTask);
            preview.Show();
            Dispatcher.UIThread.RunJobs();
            tour.Frame(preview, hold: 3);

            for (int i = 0; i < sheets.SheetCount; i++)
            {
                tour.Picture(sheets.RenderPng(i, 1f), hold: 2);
            }
        }
        finally
        {
            preview?.Close();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            ThemeManager.Instance.SetPrintFolder(before, persist: false);
            Directory.Delete(printFolder, recursive: true);
        }

        Assert.True(tour.Count >= 20, "the tour wrote " + tour.Count + " frames");
    }

    private static readonly byte[] ClearScreen = { 0x1B, (byte)'[', (byte)'H', 0x1B, (byte)'[', (byte)'2', (byte)'J' };

    private static MainWindow NewWindow()
    {
        var window = new MainWindow { Width = WindowWidth, Height = WindowHeight };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static async Task Show(TabSession tab, InMemoryConnection line, byte[] data)
    {
        line.SimulateReceive(data);
        await tab.Session.FlushAsync();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// One tour's frame folder: numbered PNGs, a frame held for a few ticks by writing it again.
    /// </summary>
    private sealed class Tour
    {
        private readonly string _folder;

        public Tour(string name)
        {
            _folder = Path.Combine(RenderedScreenshot.ImagesFolder, "..", "showcase", name);
            _folder = Path.GetFullPath(_folder);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
            Directory.CreateDirectory(_folder);
        }

        public int Count { get; private set; }

        /// <summary>
        /// A picture the tour made itself (a printed sheet), written as the next frame.
        /// </summary>
        public void Picture(byte[] png, int hold)
        {
            for (int i = 0; i < hold; i++)
            {
                File.WriteAllBytes(Path.Combine(_folder, Count.ToString("D3") + ".png"), png);
                Count++;
            }
        }

        public void Frame(global::Avalonia.Controls.Window window, int hold)
        {
            Dispatcher.UIThread.RunJobs();
            using var frame = HeadlessWindowExtensions.CaptureRenderedFrame(window);
            Assert.NotNull(frame);
            string first = Path.Combine(_folder, Count.ToString("D3") + ".png");
            using (var file = File.Create(first))
            {
                frame!.Save(file, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }
            Count++;
            for (int i = 1; i < hold; i++)
            {
                File.Copy(first, Path.Combine(_folder, Count.ToString("D3") + ".png"));
                Count++;
            }
        }
    }
}
