//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The 3270 colour schemes (Ronny, 30 November 2026): IBM 3279 (the default, drawn exactly as
/// before schemes existed), Reverse, Green screen, Amber and Background only; the rule for which
/// one a connection gets, the settings migration, COLOURSCHEME, the connection dialog's list,
/// and the rendered pixels of each.
/// </summary>
[Collection("Avalonia")]
public class Ibm3270ColourSchemeTests
{
    // The colours the 3270 cells were drawn in before colour schemes (commit c01678e,
    // Ibm3270Emulator's fixed table): X'F1' to X'F7', then the four base colours. Written out
    // here, not read from the scheme, so a change to IBM 3279 fails this test.
    private static readonly string[] ColoursBeforeSchemes =
    {
        "#1E90FF", "#FF0000", "#FF00FF", "#32CD32", "#00FFFF", "#FFFF00", "#FFFFFF",
    };

    private static readonly string[] BaseColoursBeforeSchemes = { "#32CD32", "#FF0000", "#1E90FF", "#FFFFFF" };

    // ------------------------------------------------------------------ the schemes themselves

    [Fact]
    public void EverySchemeHasAColourForEveryHostAndBaseColour()
    {
        IReadOnlyList<Ibm3270ColourScheme> all = Ibm3270ColourSchemes.BuiltIn;
        Assert.Equal(new[] { "IBM 3279 bright", "IBM 3279 soft", "Reverse", "Green screen two-tone", "Green screen shaded", "Amber", "Slate", "Clay", "Pine", "Plum", "Background only" }, Ibm3270ColourSchemes.Names);
        for (int i = 0; i < all.Count; i++)
        {
            Ibm3270ColourScheme scheme = all[i];
            Assert.True(TerminalColourMath.TryParseHex(scheme.Background, out _), scheme.Name + " background");
            Assert.True(TerminalColourMath.TryParseHex(scheme.Foreground, out _), scheme.Name + " foreground");
            for (byte value = 0xF1; value <= 0xF7; value++)
            {
                Assert.True(TerminalColourMath.TryParseHex(scheme.HostColour(value), out _), scheme.Name + " X'" + value.ToString("X2") + "'");
            }

            Assert.Equal(Ibm3270ColourScheme.BaseColourCount, scheme.BaseColours.Count);
            for (int b = 0; b < scheme.BaseColours.Count; b++)
            {
                Assert.True(TerminalColourMath.TryParseHex(scheme.BaseColours[b], out _), scheme.Name + " base " + b);
            }

            // X'F0' and X'F8' have no slot: the field keeps its colour.
            Assert.Null(scheme.HostColour(0xF0));
            Assert.Null(scheme.HostColour(0xF8));
        }
    }

    [Theory]
    [InlineData("Slate")]
    [InlineData("Clay")]
    [InlineData("Pine")]
    [InlineData("Plum")]
    public void RetroTermsOwnSchemesAreReadableInEveryColour(string name)
    {
        // Every host colour, every base colour and the default text colour at least 3 to 1
        // against the background (WCAG 2 contrast ratio, TerminalColourMath.ContrastRatio), the
        // rule these four were chosen by on 30 November 2026.
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Find(name)!;
        Assert.True(TerminalColourMath.TryParseHex(scheme.Background, out var ground));
        var colours = new List<string>(scheme.HostColours);
        colours.AddRange(scheme.BaseColours);
        colours.Add(scheme.Foreground);
        for (int i = 0; i < colours.Count; i++)
        {
            Assert.True(TerminalColourMath.TryParseHex(colours[i], out var ink));
            double ratio = TerminalColourMath.ContrastRatio(ink, ground);
            Assert.True(ratio >= 3.0, name + ": " + colours[i] + " on " + scheme.Background + " is only " + ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to 1");
        }

        // The text-terminal preset of the same name has the same background and text colour.
        TerminalColourPreset? preset = null;
        for (int i = 0; i < TerminalColourPresets.BuiltIn.Count; i++)
        {
            if (TerminalColourPresets.BuiltIn[i].Name == name) preset = TerminalColourPresets.BuiltIn[i];
        }

        Assert.NotNull(preset);
        Assert.Equal(scheme.Background, preset!.Background);
        Assert.Equal(scheme.Foreground, preset.Foreground);
    }

    [Fact]
    public void Ibm3279IsTheColoursTheScreenHadBeforeSchemes()
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Ibm3279;
        Assert.Equal("#000000", scheme.Background);
        Assert.Equal("#F8F8F8", scheme.Foreground);
        for (int i = 0; i < 7; i++)
        {
            Assert.Equal(ColoursBeforeSchemes[i], scheme.HostColours[i]);
        }

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(BaseColoursBeforeSchemes[i], scheme.BaseColours[i]);
        }

        // And the same pair the 3270 default was before (TerminalColourPresets.DefaultFor).
        TerminalColourPreset before = TerminalColourPresets.DefaultFor("IBM-3278-2")!;
        Assert.Equal(before.Background, scheme.Background);
        Assert.Equal(before.Foreground, scheme.Foreground);
    }

    [Fact]
    public void TheTwoWeb3270SchemesHaveWeb3270sColours()
    {
        // moshix web3270 terminal.js THEMES "3279" and "Green Screen", host colours F1 to F7.
        Ibm3270ColourScheme soft = Ibm3270ColourSchemes.Ibm3279Soft;
        Assert.Equal("#000000", soft.Background);
        Assert.Equal("#00C000", soft.Foreground);
        Assert.Equal(new[] { "#7890F0", "#F07070", "#FF00FF", "#00C000", "#00E0E0", "#E0E000", "#FFFFFF" }, soft.HostColours);
        Assert.Equal(new[] { "#00C000", "#F07070", "#7890F0", "#FFFFFF" }, soft.BaseColours);

        Ibm3270ColourScheme shaded = Ibm3270ColourSchemes.GreenScreenShaded;
        Assert.Equal("#001100", shaded.Background);
        Assert.Equal("#00BB00", shaded.Foreground);
        Assert.Equal(new[] { "#009900", "#007700", "#00BB00", "#00BB00", "#005500", "#007700", "#00FF00" }, shaded.HostColours);
        // Unprotected intensified is the bright #00FF00, not web3270's red slot #007700: intensify
        // is a colour only now (BUGS.md B31), and the red slot would make it dimmer than normal.
        Assert.Equal(new[] { "#00BB00", "#00FF00", "#009900", "#00FF00" }, shaded.BaseColours);
    }

    [Fact]
    public void TheOldNamesFindTheSchemesThatTookThemOver()
    {
        Assert.Same(Ibm3270ColourSchemes.Ibm3279, Ibm3270ColourSchemes.Choose("IBM 3279", null));
        Assert.Same(Ibm3270ColourSchemes.GreenScreen, Ibm3270ColourSchemes.Choose("green screen", "#203040"));
        Assert.Equal("IBM 3279 bright", ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Ibm3270, "IBM 3279")!.Name);
        Assert.Equal("Green screen two-tone", ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Ibm3270, "Green screen")!.Name);

        // An old name is not offered in the lists; it is only read.
        Assert.DoesNotContain("IBM 3279", Ibm3270ColourSchemes.Names);
        Assert.DoesNotContain("Green screen", Ibm3270ColourSchemes.Names);
    }

    [Fact]
    public void ReverseIsWhiteWithBlackForNeutral()
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Reverse;
        Assert.Equal("#FFFFFF", scheme.Background);
        Assert.Equal("#000000", scheme.HostColour(0xF7));
        Assert.Equal("#000000", scheme.BaseColours[3]);
        Assert.Equal("#000000", scheme.Foreground);
    }

    [Fact]
    public void BackgroundOnlyKeepsEveryIbmColourAndTakesTheConnectionsBackground()
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.BackgroundOnly;
        for (int i = 0; i < 7; i++)
        {
            Assert.Equal(Ibm3270ColourSchemes.Ibm3279.HostColours[i], scheme.HostColours[i]);
        }

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(Ibm3270ColourSchemes.Ibm3279.BaseColours[i], scheme.BaseColours[i]);
        }

        Assert.Equal("#203040", Ibm3270ColourSchemes.ScreenColours(scheme, "#203040").Background);
        Assert.Equal("#000000", Ibm3270ColourSchemes.ScreenColours(scheme, null).Background);

        // Every other scheme keeps its own background whatever the connection saved.
        Assert.Equal("#FFFFFF", Ibm3270ColourSchemes.ScreenColours(Ibm3270ColourSchemes.Reverse, "#203040").Background);
    }

    [Fact]
    public void TheResolverGivesA3270ItsSchemesColours()
    {
        ThemeDefinition theme = ThemeManager.Instance.CurrentTheme;
        var reverse = TerminalColourResolver.Resolve(null, null, false, "#FFBF00", "#0A0800", false, theme, "IBM-3278-2", "Reverse");
        Assert.Equal("#FFFFFF", reverse.Background);
        Assert.Equal("#000000", reverse.Foreground);

        var backgroundOnly = TerminalColourResolver.Resolve("#00FF00", "#203040", false, null, null, false, theme, "IBM-3279-2", "Background only");
        Assert.Equal("#203040", backgroundOnly.Background);
        Assert.Equal(TerminalColourSource.Connection, backgroundOnly.Source);

        // A saved background with a scheme that has its own: the scheme wins.
        var green = TerminalColourResolver.Resolve("#00FF00", "#203040", false, null, null, false, theme, "IBM-3278-2", "Green screen two-tone");
        Assert.Equal("#1A1A1A", green.Background);
    }

    // ------------------------------------------------------------------ which scheme a connection gets

    [Fact]
    public void ANamedSchemeWinsAndWithNoneASavedBackgroundMeansBackgroundOnly()
    {
        Assert.Same(Ibm3270ColourSchemes.Reverse, Ibm3270ColourSchemes.Choose("reverse", "#203040"));
        Assert.Same(Ibm3270ColourSchemes.Ibm3279, Ibm3270ColourSchemes.Choose("IBM 3279 bright", "#203040"));
        Assert.Same(Ibm3270ColourSchemes.BackgroundOnly, Ibm3270ColourSchemes.Choose(null, "#203040"));
        Assert.Same(Ibm3270ColourSchemes.Ibm3279, Ibm3270ColourSchemes.Choose(null, null));
        Assert.Same(Ibm3270ColourSchemes.Ibm3279, Ibm3270ColourSchemes.Choose("no such scheme", null));
    }

    [Fact]
    public void OldConnectionsAreGivenBackgroundOnlyWhenTheySavedABackground()
    {
        var coloured = new HostConfiguration { EmulatorType = "IBM-3278-2", SettingsVersion = 2, ForegroundColor = "#00BFFF", BackgroundColor = "#000A14" };
        var plain = new HostConfiguration { EmulatorType = "IBM-3279-2", SettingsVersion = 2 };
        var vt = new HostConfiguration { EmulatorType = "VT100", SettingsVersion = 2, ForegroundColor = "#00BFFF", BackgroundColor = "#000A14" };
        var chosen = new HostConfiguration { EmulatorType = "IBM-3278-2", SettingsVersion = 2, BackgroundColor = "#000A14", ColourScheme = "Reverse" };
        var list = new List<HostConfiguration> { coloured, plain, vt, chosen };

        Assert.True(ConfigurationManager.MigrateSettings(list));

        Assert.Equal(Ibm3270ColourSchemes.BackgroundOnlyName, coloured.ColourScheme);
        Assert.Equal("#000A14", coloured.BackgroundColor);
        Assert.Null(plain.ColourScheme);
        Assert.Null(vt.ColourScheme);
        Assert.Equal("Reverse", chosen.ColourScheme);

        // Once only.
        Assert.False(ConfigurationManager.MigrateSettings(list));
    }

    [Fact]
    public async Task TheSchemeIsSavedAndReadBack()
    {
        string path = Path.Combine(Path.GetTempPath(), "RetroTermScheme-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var manager = new ConfigurationManager(path);
            await manager.LoadAsync();
            await manager.AddAsync(new HostConfiguration
            {
                Name = "tk5",
                Protocol = "TN3270",
                Host = "localhost",
                Port = 3270,
                EmulatorType = "IBM-3278-2",
                ColourScheme = "Green screen two-tone",
            });

            var again = new ConfigurationManager(path);
            await again.LoadAsync();
            HostConfiguration saved = ConnectionCommands.FindByName(again, "tk5")!;
            Assert.Equal("Green screen two-tone", saved.ColourScheme);
            Assert.Equal("Green screen two-tone", saved.Clone().ColourScheme);
            Assert.Equal("Green screen two-tone", saved.ToConnectionParameters().ColourScheme);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    // ------------------------------------------------------------------ the emulator and the command

    [Fact]
    public async Task TheConnectionsSchemeRecoloursTheCells()
    {
        var emulator = new Ibm3270Emulator();
        using var session = new TerminalSession(emulator, "test");
        emulator.ProcessData(Screen());
        Assert.Equal(Colour("#1E90FF"), emulator.GetBuffer().GetCell(2, 2).Foreground);

        Ibm3270ConnectionSettings.ApplyToSession(session, new RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters { ColourScheme = "Reverse" });
        await session.FlushAsync();

        Assert.Equal(Colour("#0000FF"), emulator.GetBuffer().GetCell(2, 2).Foreground);
        Assert.Equal(Colour("#000000"), emulator.GetBuffer().GetCell(8, 2).Foreground);
        Assert.Same(Ibm3270ColourSchemes.Reverse, emulator.ColourScheme);
    }

    [Fact]
    public async Task ColourSchemeChangesAnOpenTabAndRefusesWhatItCannotDo()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var emulator = new Ibm3270Emulator();
        int changes = 0;
        emulator.ColourSchemeChanged += () => changes++;
        using var session = new TerminalSession(emulator, "test");
        emulator.ProcessData(Screen());

        var listed = await registry.ExecuteAsync("COLOURSCHEME", session, new CommandArgs(), TestContext.Current.CancellationToken);
        Assert.True(listed.Success, listed.Error);
        Assert.StartsWith("colour scheme: IBM 3279 bright (", listed.Output, StringComparison.Ordinal);

        var changed = await registry.ExecuteAsync("COLOURSCHEME", session, new CommandArgs().Set("name", "Green screen two-tone"), TestContext.Current.CancellationToken);
        Assert.True(changed.Success, changed.Error);
        Assert.Equal(1, changes);
        Assert.Equal(Colour("#21A021"), emulator.GetBuffer().GetCell(2, 2).Foreground);

        var withBackground = await registry.ExecuteAsync("COLOURSCHEME", session, new CommandArgs().Set("name", "Background only").Set("background", "#203040"), TestContext.Current.CancellationToken);
        Assert.True(withBackground.Success, withBackground.Error);
        Assert.Equal("#203040", emulator.ColourSchemeBackground);
        Assert.Equal(Colour("#1E90FF"), emulator.GetBuffer().GetCell(2, 2).Foreground);

        var badBackground = await registry.ExecuteAsync("COLOURSCHEME", session, new CommandArgs().Set("name", "Reverse").Set("background", "#203040"), TestContext.Current.CancellationToken);
        Assert.False(badBackground.Success);

        using var vtSession = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "vt");
        var refused = await registry.ExecuteAsync("COLOURSCHEME", vtSession, new CommandArgs().Set("name", "Reverse"), TestContext.Current.CancellationToken);
        Assert.False(refused.Success);
        Assert.Contains("3270", refused.Error, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ rendered pixels

    [AvaloniaTheory]
    [InlineData("IBM 3279 bright", null)]
    [InlineData("IBM 3279 soft", null)]
    [InlineData("Reverse", null)]
    [InlineData("Green screen two-tone", null)]
    [InlineData("Green screen shaded", null)]
    [InlineData("Amber", null)]
    [InlineData("Slate", null)]
    [InlineData("Clay", null)]
    [InlineData("Pine", null)]
    [InlineData("Plum", null)]
    [InlineData("Background only", "#203040")]
    public void EachSchemeDrawsItsColoursAndTheBorderIsTheCellBackground(string name, string? background)
    {
        Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Find(name)!;
        var emulator = new Ibm3270Emulator();
        emulator.FontName = TerminalFontChoices.Ibm3191;   // a dot font: every ink pixel is the exact colour
        emulator.ChooseColourScheme(scheme, background);
        emulator.RepaintInColourScheme();
        emulator.ProcessData(Screen());

        var (fg, bg) = Ibm3270ColourSchemes.ScreenColours(scheme, background);
        using SKBitmap bitmap = RenderWide(emulator, fg, bg, "ibm3270-scheme-" + name.Replace(' ', '-').ToLowerInvariant(),
            out double cellWidth, out double cellHeight, out int left);

        SKColor ground = Sk(bg);
        Assert.Equal(ground, bitmap.GetPixel(3, bitmap.Height / 2));                                   // border
        Assert.Equal(ground, bitmap.GetPixel(left + (int)(60.5 * cellWidth), (int)(15.5 * cellHeight))); // empty cell

        // Each host colour, row 2 to 8, and the four base colours on row 0.
        for (int i = 0; i < 7; i++)
        {
            Assert.True(CellHasColour(bitmap, left, cellWidth, cellHeight, 2 + i, 2, Sk(scheme.HostColours[i])),
                name + ": X'F" + (i + 1) + "' not drawn in " + scheme.HostColours[i]);
        }

        // The four base colours, in the cells AND in the pixels. Intensified included: a 3279 shows
        // intensify as a colour, not brighter (GA33-3056-0 p. 3-5, 4-12; BUGS.md B31), so an
        // intensified field is drawn in exactly its scheme colour - an intensified IBM 3279 red
        // field is red, not the pink it was while the renderer brightened bold cells.
        int[] baseColumns = { 2, 12, 22, 32 };
        for (int b = 0; b < 4; b++)
        {
            Assert.Equal(Colour(scheme.BaseColours[b]), emulator.GetBuffer().GetCell(0, baseColumns[b]).Foreground);
            Assert.True(CellHasColour(bitmap, left, cellWidth, cellHeight, 0, baseColumns[b], Sk(scheme.BaseColours[b])),
                name + ": base colour " + b + " not drawn in " + scheme.BaseColours[b]);
        }

        // With brightening gone, the scheme is the only thing that tells an intensified field from
        // a normal one, so it must draw them differently: unprotected normal against unprotected
        // intensified, protected normal against protected intensified.
        Assert.NotEqual(scheme.BaseColours[0], scheme.BaseColours[1]);
        Assert.NotEqual(scheme.BaseColours[2], scheme.BaseColours[3]);
        Assert.False(CellHasColour(bitmap, left, cellWidth, cellHeight, 0, baseColumns[1], Sk(scheme.BaseColours[0])),
            name + ": the unprotected intensified field shows the normal field's colour");
        Assert.False(CellHasColour(bitmap, left, cellWidth, cellHeight, 0, baseColumns[3], Sk(scheme.BaseColours[2])),
            name + ": the protected intensified field shows the normal field's colour");
    }

    /// <summary>
    /// A VT100's bold text stays brighter than its colour: the B31 change is the 3270's alone.
    /// </summary>
    [AvaloniaFact]
    public void AVt100KeepsDrawingBoldBrighter()
    {
        var emulator = new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24);
        // SGR 31 red, then SGR 1 bold red, on row one. Red is palette index 1.
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[31mHMWHMW\u001b[1mHMWHMW\u001b[0m"));
        using SKBitmap bitmap = RenderWide(emulator, "#F8F8F8", "#000000", "vt100-bold-is-brighter",
            out double cellWidth, out double cellHeight, out int left);

        SKColor normal = BrightestRed(bitmap, left, cellWidth, cellHeight, 0, 6);
        SKColor bold = BrightestRed(bitmap, left, cellWidth, cellHeight, 6, 12);
        Assert.True(bold.Green > normal.Green + 20,
            "bold red " + bold + " is not brighter than red " + normal);
    }

    // The ink pixel with the most red in it across columns [from, to) of row 0.
    private static SKColor BrightestRed(SKBitmap bitmap, int left, double cellWidth, double cellHeight, int from, int to)
    {
        SKColor best = SKColors.Black;
        for (int y = 0; y < (int)cellHeight; y++)
        {
            for (int x = left + (int)(from * cellWidth); x < left + (int)(to * cellWidth); x++)
            {
                SKColor c = bitmap.GetPixel(x, y);
                if (c.Red > best.Red || (c.Red == best.Red && c.Green > best.Green))
                {
                    best = c;
                }
            }
        }

        return best;
    }

    // ------------------------------------------------------------------ the connection dialog

    [AvaloniaFact]
    public void TheConnectionDialogListsTheSchemesForA3270AndSavesTheChoice()
    {
        WithWindow(window =>
        {
            window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2" });
            ComboBox box = Find<ComboBox>(window, "ColourCombo");
            Assert.Equal(Ibm3270ColourSchemes.Names, (string[])box.ItemsSource!);
            Assert.Equal("IBM 3279 bright", box.SelectedItem);
            Assert.False(window.ProfileForTesting.IsDirty);

            box.SelectedItem = "Reverse";
            Assert.Equal("Reverse", window.ProfileForTesting.ToHostConfiguration().ColourScheme);
            Assert.Equal("Reverse", window.ProfileForTesting.ToConnectionParameters().ColourScheme);

            // An old connection with its own background shows as Background only, with the warning.
            window.LoadProfileForTesting(new HostConfiguration { Name = "old", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2", ForegroundColor = "#00BFFF", BackgroundColor = "#000A14" });
            box = Find<ComboBox>(window, "ColourCombo");
            Assert.Equal("Background only", box.SelectedItem);
            TextBlock warning = Find<TextBlock>(window, "ColourWarning");
            Assert.True(warning.IsVisible);
            Assert.Contains("hard to read", warning.Text, StringComparison.Ordinal);

            // A VT100 keeps the colour presets.
            window.LoadProfileForTesting(new HostConfiguration { Name = "vt", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "VT100" });
            box = Find<ComboBox>(window, "ColourCombo");
            Assert.DoesNotContain("Reverse", (string[])box.ItemsSource!);
            Assert.Contains("Amber", (string[])box.ItemsSource!);
        });
    }

    // ------------------------------------------------------------------ helpers

    // The test screen. Row 0: one field of each base kind (unprotected normal, unprotected
    // intensified, protected normal, protected intensified), no colour of their own. Rows 2 to 8:
    // a protected field in each host colour X'F1' to X'F7' (Start Field Extended with a colour
    // pair, GA23-0059-4 p. 4-9).
    private static byte[] Screen()
    {
        var bytes = new List<byte> { Command3270.EraseWrite, 0xC3 };
        byte[] kinds = { 0x40, 0xC8, 0x60, 0xE8 };
        string[] words = { "UNPROT", "UNPINT", "PROT", "PRTINT" };
        for (int k = 0; k < 4; k++)
        {
            Address(bytes, 0, 1 + (k * 10));
            bytes.Add(Order3270.StartField);
            bytes.Add(kinds[k]);
            Text(bytes, words[k]);
            bytes.Add(Order3270.StartField);
            bytes.Add(0x60);
        }

        for (int i = 0; i < 7; i++)
        {
            Address(bytes, 2 + i, 1);
            bytes.Add(Order3270.StartFieldExtended);
            bytes.Add(2);
            bytes.Add(0xC0);
            bytes.Add(0x60);
            bytes.Add(0x42);
            bytes.Add((byte)(0xF1 + i));
            Text(bytes, "HMWHMW COLOUR F" + (i + 1));
            bytes.Add(Order3270.StartField);
            bytes.Add(0x60);
        }

        return bytes.ToArray();
    }

    // The six-bit code table for 12-bit buffer addresses (GA23-0059-4 figure 3-6).
    private static readonly byte[] AddressCodes =
    {
        0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
        0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
        0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
        0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
    };

    internal static void Address(List<byte> bytes, int row, int column)
    {
        int address = (row * 80) + column;
        bytes.Add(Order3270.SetBufferAddress);
        bytes.Add(AddressCodes[(address >> 6) & 0x3F]);
        bytes.Add(AddressCodes[address & 0x3F]);
    }

    // Capital letters, digits and space in EBCDIC (code page 037).
    internal static void Text(List<byte> bytes, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= 'A' && c <= 'I') bytes.Add((byte)(0xC1 + (c - 'A')));
            else if (c >= 'J' && c <= 'R') bytes.Add((byte)(0xD1 + (c - 'J')));
            else if (c >= 'S' && c <= 'Z') bytes.Add((byte)(0xE2 + (c - 'S')));
            else if (c >= '0' && c <= '9') bytes.Add((byte)(0xF0 + (c - '0')));
            else bytes.Add(0x40);
        }
    }

    private static TerminalColor Colour(string hex)
    {
        TerminalColourMath.TryParseHex(hex, out var c);
        return TerminalColor.FromRgb(c.R, c.G, c.B);
    }

    private static SKColor Sk(string hex)
    {
        TerminalColourMath.TryParseHex(hex, out var c);
        return new SKColor(c.R, c.G, c.B);
    }

    // Whether any pixel of the cell is exactly the colour.
    private static bool CellHasColour(SKBitmap bitmap, int left, double cellWidth, double cellHeight, int row, int column, SKColor colour)
    {
        int x0 = left + (int)(column * cellWidth);
        int y0 = (int)(row * cellHeight);
        for (int y = y0; y < (int)((row + 1) * cellHeight); y++)
        {
            for (int x = x0; x < left + (int)((column + 1) * cellWidth); x++)
            {
                if (bitmap.GetPixel(x, y) == colour)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Renders the screen into a canvas 200 pixels wider than the screen, so there is a border at
    // each side, saves it under the name, and hands back the pixels.
    internal static SKBitmap RenderWide(RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase emulator, string foreground, string background, string name,
        out double cellWidth, out double cellHeight, out int left)
    {
        var canvas = new TerminalCanvas();
        canvas.SetEmulator(emulator);
        canvas.SetTheme(MainWindow.BuildTerminalTheme(foreground, background, false));

        var fontRenderer = emulator.CreateFontRenderer();
        cellWidth = fontRenderer.GetCharWidth();
        cellHeight = fontRenderer.GetCharHeight();
        var buffer = emulator.GetBuffer();
        int natural = (int)Math.Round(cellWidth * buffer.Width);
        int width = natural + 200;
        int height = (int)Math.Round(cellHeight * buffer.Height);
        left = 100;

        var size = new Size(width, height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));

        using var target = new global::Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        target.Render(canvas);
        byte[] png;
        using (var stream = new MemoryStream())
        {
            target.Save(stream, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            png = stream.ToArray();
        }

        Directory.CreateDirectory(RenderedScreenshot.ImagesFolder);
        File.WriteAllBytes(Path.Combine(RenderedScreenshot.ImagesFolder, name + ".png"), png);
        return SKBitmap.Decode(png);
    }

    private static void WithWindow(Action<ManageConnectionsWindow> test)
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = Path.Combine(Path.GetTempPath(), "RetroTermSchemeBox-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            window.ShowTerminalTabForTesting();
            window.Show();
            test(window);
            window.Close();
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static T Find<T>(ManageConnectionsWindow window, string name)
        where T : Control
    {
        var all = new List<ILogical>(window.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is T control && control.Name == name)
            {
                return control;
            }
        }

        throw new Xunit.Sdk.XunitException("no " + typeof(T).Name + " named " + name);
    }
}
