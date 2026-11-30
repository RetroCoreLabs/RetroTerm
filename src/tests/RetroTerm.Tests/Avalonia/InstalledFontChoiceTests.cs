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
using System.Text.Json;
using System.Threading.Tasks;

using Avalonia.Headless.XUnit;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Fonts;
using RetroTerm.Desktop.Rendering;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// Any installed monospaced font, a loaded font file, and a size, per connection, for every
    /// terminal type (Ronny, 30 November 2026), through the real render chain. The installed list
    /// is measured on this machine; Consolas and Segoe UI ship with Windows (and with the GitHub
    /// Windows runner). The loaded file is a copy of Windows' own consola.ttf in a folder of the
    /// test's own under %TEMP%, deleted afterwards; no font file is in the repository. Pictures
    /// are saved in <c>images\rendered\</c> as <c>installed-font-*.png</c>.
    /// </summary>
    [Collection("Avalonia")]
    public sealed class InstalledFontChoiceTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "RetroTermFonts-" + Guid.NewGuid().ToString("N"));
        private readonly IInstalledFontCatalogue? _before = TerminalFontChoices.Catalogue;

        private static string WindowsFont(string file)
            => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", file);

        public void Dispose()
        {
            TerminalFontChoices.Catalogue = _before;
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private InstalledFonts UseOwnCatalogue()
        {
            var fonts = new InstalledFonts(Path.Combine(_dir, "fonts"));
            TerminalFontChoices.Catalogue = fonts;
            return fonts;
        }

        private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

        [AvaloniaFact]
        public void TheListHasConsolasAndNotSegoeUi()
        {
            InstalledFonts fonts = UseOwnCatalogue();
            IReadOnlyList<string> families = fonts.MonospacedFamilies;
            Assert.Contains("Consolas", families);
            Assert.DoesNotContain("Segoe UI", families);
            Assert.Null(fonts.CheckFont("consolas", out string? canonical));
            Assert.Equal("Consolas", canonical);
            Assert.Contains("not monospaced", fonts.CheckFont("Segoe UI", out _), StringComparison.Ordinal);
            Assert.Contains("no font of that name", fonts.CheckFont("No Such Font 123", out _), StringComparison.Ordinal);
        }

        [AvaloniaFact]
        public void AnInstalledFontIsOfferedToEveryTerminalTypeAndAProportionalOneIsRefused()
        {
            UseOwnCatalogue();
            string[] types = { "VT100", "TDV2200", "IBM-3278-2", "TEK4014" };
            for (int i = 0; i < types.Length; i++)
            {
                Assert.Null(TerminalFontChoices.Check(types[i], "Courier New", out string? font));
                Assert.Equal("Courier New", font);
                Assert.Equal("Courier New", TerminalFontChoices.Resolve(types[i], "Courier New"));
            }

            Assert.Contains("not monospaced", TerminalFontChoices.Check("VT100", "Segoe UI", out _), StringComparison.Ordinal);
        }

        [AvaloniaFact]
        public void ChoosingAFontChangesTheCellsAndThePixels()
        {
            UseOwnCatalogue();
            var emulator = new VT100Emulator(40, 6);
            emulator.ProcessData(Ascii("The quick brown fox 0123456789"));
            using RenderedScreenshot consolas = RenderedScreenshot.Capture(emulator, "installed-font-vt100-consolas");

            emulator.FontName = "Courier New";
            var renderer = (SystemFontRenderer)emulator.CreateFontRenderer();
            using RenderedScreenshot courier = RenderedScreenshot.Capture(emulator, "installed-font-vt100-courier-new");

            // A different cell size already makes a different picture; compare pixels only when equal.
            if (courier.Width == consolas.Width && courier.Height == consolas.Height)
            {
                Assert.True(courier.FractionDifferentFrom(consolas) > 0.001, "the picture did not change");
            }
            else
            {
                Assert.NotEqual(consolas.CellHeight * 1000 + consolas.CellWidth, courier.CellHeight * 1000 + courier.CellWidth);
            }

            Assert.True(courier.CellHasInk(0, 0));
            Assert.NotEqual(consolas.CellWidth, renderer.GetCharWidth());
        }

        [AvaloniaFact]
        public void TheSizeChangesTheCellAndTheDotFontsHaveNone()
        {
            UseOwnCatalogue();
            var emulator = new VT100Emulator(40, 6);
            emulator.ProcessData(Ascii("Size"));
            using RenderedScreenshot normal = RenderedScreenshot.Capture(emulator, "installed-font-size-14");
            emulator.FontSize = 28;
            using RenderedScreenshot large = RenderedScreenshot.Capture(emulator, "installed-font-size-28");
            Assert.True(large.CellHeight > normal.CellHeight * 1.8, normal.CellHeight + " to " + large.CellHeight);
            Assert.True(large.CellWidth > normal.CellWidth * 1.8, normal.CellWidth + " to " + large.CellWidth);

            Assert.Null(TerminalFontChoices.CheckSize("Consolas", "18", out double? size));
            Assert.Equal(18, size);
            Assert.Contains("dot for dot", TerminalFontChoices.CheckSize(TerminalFontChoices.Ibm3191, "18", out _), StringComparison.Ordinal);
            Assert.Contains("6 to 72", TerminalFontChoices.CheckSize("Consolas", "200", out _), StringComparison.Ordinal);
        }

        [AvaloniaFact]
        public async Task TheFontCommandChangesAnOpenTabAtOnceWithItsSize()
        {
            UseOwnCatalogue();
            var emulator = new VT100Emulator(40, 6);
            var session = new TerminalSession(emulator, "Test");
            int changes = 0;
            emulator.FontChanged += () => changes++;
            var args = new CommandArgs(new Dictionary<string, string> { ["name"] = "courier new", [TerminalFontChoices.SizeArgument] = "20" });
            CommandResult result = await new FontCommand().ExecuteAsync(session, args, TestContext.Current.CancellationToken);
            Assert.True(result.Success, result.Error);
            Assert.Equal("font is now Courier New, size 20", result.Output);
            Assert.Equal("Courier New", emulator.Font);
            Assert.Equal(20, emulator.FontSize);
            Assert.True(changes > 0);

            // A size for a dot font is refused by name.
            var tdv = EmulatorFactory.CreateEmulator("TDV2200", 80, 25);
            var tdvSession = new TerminalSession(tdv, "Test");
            args = new CommandArgs(new Dictionary<string, string> { [TerminalFontChoices.SizeArgument] = "20" });
            result = await new FontCommand().ExecuteAsync(tdvSession, args, TestContext.Current.CancellationToken);
            Assert.False(result.Success);
            Assert.Contains("TDV 2200 ROM font is drawn dot for dot", result.Error, StringComparison.Ordinal);
        }

        [AvaloniaFact]
        public void ALoadedFontFileIsCopiedInAndDrawsAfterTheOriginalIsGone()
        {
            InstalledFonts fonts = UseOwnCatalogue();
            string original = Path.Combine(_dir, "picked", "consola.ttf");
            Directory.CreateDirectory(Path.GetDirectoryName(original)!);
            File.Copy(WindowsFont("consola.ttf"), original);

            Assert.Null(fonts.TryLoadFile(original, out string? stored));
            Assert.Equal("file:consola.ttf", stored);
            Assert.True(File.Exists(Path.Combine(fonts.Folder, "consola.ttf")));
            File.Delete(original);

            // A connection round trip, then the tab draws in it.
            var config = new HostConfiguration { Name = "f", Protocol = "Telnet", EmulatorType = "VT100", Font = stored, FontSize = 18 };
            HostConfiguration back = JsonSerializer.Deserialize<HostConfiguration>(JsonSerializer.Serialize(config))!;
            Assert.Equal("file:consola.ttf", back.ToConnectionParameters().Font);
            Assert.Equal(18, back.ToConnectionParameters().FontSize);

            var emulator = new VT100Emulator(40, 6);
            var session = new TerminalSession(emulator, "Test");
            Ibm3270ConnectionSettings.ApplyToSession(session, back.ToConnectionParameters());
            Assert.Equal("file:consola.ttf", emulator.Font);
            Assert.Equal(18, emulator.FontSize);
            Assert.Contains("file:consola.ttf", fonts.LoadedFiles);
            Assert.StartsWith(InstalledFonts.CollectionUri.ToString(), fonts.AvaloniaFamilyFor(emulator.Font), StringComparison.Ordinal);
            emulator.ProcessData(Ascii("Loaded from a file"));
            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "installed-font-loaded-file");
            Assert.True(shot.CellHasInk(0, 0));
        }

        [AvaloniaFact]
        public void AProportionalFontFileIsRefusedAndNotCopied()
        {
            InstalledFonts fonts = UseOwnCatalogue();
            string? problem = fonts.TryLoadFile(WindowsFont("segoeui.ttf"), out string? stored);
            Assert.Null(stored);
            Assert.Contains("not monospaced", problem, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(fonts.Folder, "segoeui.ttf")));
            Assert.Contains("not a .ttf or .otf", fonts.TryLoadFile(Path.Combine(_dir, "notes.txt"), out _), StringComparison.Ordinal);
        }

        [AvaloniaFact]
        public void AFontThatIsGoneFallsBackToTheDefaultAndSaysSo()
        {
            UseOwnCatalogue();

            // A file never loaded here (deleted since), and a family that is not installed.
            Assert.Equal(TerminalFontChoices.TrueType, TerminalFontChoices.Resolve("VT100", "file:gone.ttf"));
            Assert.Contains("is gone", TerminalFontChoices.MissingNote("VT100", "file:gone.ttf"), StringComparison.Ordinal);
            Assert.Equal(TerminalFontChoices.Tdv2200Rom, TerminalFontChoices.Resolve("TDV2200", "Uninstalled Mono"));
            string? note = TerminalFontChoices.MissingNote("TDV2200", "Uninstalled Mono");
            Assert.Contains("TDV 2200 ROM, the terminal's default", note, StringComparison.Ordinal);

            var emulator = new VT100Emulator(40, 6) { FontName = "file:gone.ttf" };
            Assert.Equal(TerminalFontChoices.TrueType, emulator.Font);
            Assert.IsType<SystemFontRenderer>(emulator.CreateFontRenderer());
            Assert.Null(TerminalFontChoices.MissingNote("VT100", "Consolas"));
        }

        [AvaloniaFact]
        public void ConnectTakesAFamilyAndASizeAndRefusesASizeForADotFont()
        {
            UseOwnCatalogue();
            var args = new CommandArgs(new Dictionary<string, string> { ["font"] = "Consolas", [TerminalFontChoices.SizeArgument] = "16" });
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices));
            Assert.Equal("Consolas", choices.Font);
            Assert.Equal(16, choices.FontSize);

            args = new CommandArgs(new Dictionary<string, string> { ["font"] = "IBM 3191", [TerminalFontChoices.SizeArgument] = "16" });
            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);
            Assert.Contains("IBM 3191 font is drawn dot for dot", problem, StringComparison.Ordinal);
        }
    }
}
