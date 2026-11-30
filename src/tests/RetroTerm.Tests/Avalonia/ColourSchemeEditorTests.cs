//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Rendering;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The colour scheme editor (Ronny, 30 November 2026): make a scheme from scratch or as a copy,
/// change a colour, see it saved; built-in schemes read-only; a user scheme chosen on a
/// connection changes the rendered pixels; deleting a scheme in use falls back and says so.
/// Every test works on a store in a folder of its own under %TEMP%.
/// </summary>
[Collection("Avalonia")]
public sealed class ColourSchemeEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "RetroTermSchemeEditor-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private ColourSchemeStore NewStore() => new(Path.Combine(_dir, "colour-schemes"));

    [AvaloniaFact]
    public void ANewSchemeFromScratchIsMadeEditedAndSaved()
    {
        var store = NewStore();
        var window = new ColourSchemeEditorWindow(store);
        window.Show();

        window.SelectForTesting(ColourSchemeFamily.Text, "White");
        window.TypeName("Night");
        Click(window, "NewButton");

        Assert.Equal("Night", window.Selected!.Name);
        Assert.False(window.Selected.IsBuiltIn);
        Assert.True(window.SlotBoxes[0].IsEnabled);
        Assert.Equal("#000000", window.SlotBoxes[0].Text);
        Assert.Equal("#FFFFFF", window.SlotBoxes[1].Text);

        // Change ANSI red (slot 3) by typing, as a person would; the file follows at once.
        window.SlotBoxes[3].Text = "#C00000";
        Assert.Equal("#C00000", new ColourSchemeStore(store.Folder).Find("Night")!.Value("red"));
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(ColourSchemeFamily.Ibm3270, "Reverse")]
    [InlineData(ColourSchemeFamily.Text, "Amber")]
    public void ThePreviewFillsItsBoxAndIsCentred(ColourSchemeFamily family, string scheme)
    {
        // Ronny, 30 November 2026: the sample was drawn tiny, in the left part of a big box. Read
        // off the rendered window: the box of everything inked in the preview (any pixel that is
        // not the preview's background) must be most of the preview, and its middle must be the
        // preview's middle. Cells alone cannot show it: a VT that grew empty columns to fill the
        // box filled it with cells while its text sat on the left.
        var window = new ColourSchemeEditorWindow(NewStore());
        window.Show();
        window.SelectForTesting(family, scheme);
        using RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(window, "colour-scheme-editor-measure-" + family);
        Assert.NotNull(shot);

        double pixelsPerUnit = shot!.Width / window.Bounds.Width;
        Point origin = window.Preview.TranslatePoint(new Point(0, 0), window) ?? new Point(0, 0);
        int boxLeft = (int)Math.Ceiling(origin.X * pixelsPerUnit);
        int boxTop = (int)Math.Ceiling(origin.Y * pixelsPerUnit);
        int boxWidth = (int)Math.Floor(window.Preview.Bounds.Width * pixelsPerUnit);
        int boxHeight = (int)Math.Floor(window.Preview.Bounds.Height * pixelsPerUnit);
        SKColor background = shot.PixelAt(boxLeft + 2, boxTop + 2);

        int inkLeft = int.MaxValue, inkRight = -1, inkTop = int.MaxValue, inkBottom = -1;
        for (int y = 0; y < boxHeight; y++)
        {
            for (int x = 0; x < boxWidth; x++)
            {
                if (!RenderedScreenshot.ApproximatelyEqual(shot.PixelAt(boxLeft + x, boxTop + y), background, 40))
                {
                    inkLeft = Math.Min(inkLeft, x);
                    inkRight = Math.Max(inkRight, x);
                    inkTop = Math.Min(inkTop, y);
                    inkBottom = Math.Max(inkBottom, y);
                }
            }
        }

        string where = family + ": ink from " + inkLeft + "," + inkTop + " to " + inkRight + "," + inkBottom
            + " in a " + boxWidth + " x " + boxHeight + " preview: " + shot.SavedPath;
        Assert.True(inkRight > inkLeft, "nothing drawn - " + where);
        Assert.True(inkRight - inkLeft + 1 >= boxWidth * 0.6, "the sample is narrower than most of the box - " + where);
        double middle = (inkLeft + inkRight) / 2.0;
        Assert.True(Math.Abs(middle - (boxWidth / 2.0)) <= boxWidth * 0.1, "the sample is not in the middle - " + where);
        window.Close();
    }

    [AvaloniaFact]
    public void TheEditorDrawsTheSchemeInItsPreview()
    {
        var store = NewStore();
        var window = new ColourSchemeEditorWindow(store);
        window.Show();
        window.SelectForTesting(ColourSchemeFamily.Ibm3270, "Reverse");
        using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(window, "colour-scheme-editor-3270"))
        {
            Assert.NotNull(shot);
        }

        window.SelectForTesting(ColourSchemeFamily.Text, "Amber");
        using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(window, "colour-scheme-editor-text"))
        {
            Assert.NotNull(shot);
        }

        window.Close();
    }

    [AvaloniaFact]
    public void ACopyOfABuiltInCanBeChangedButTheBuiltInIsReadOnlyInTheEditor()
    {
        var store = NewStore();
        var window = new ColourSchemeEditorWindow(store);
        window.Show();

        window.SelectForTesting(ColourSchemeFamily.Ibm3270, "Reverse");
        Assert.True(window.Selected!.IsBuiltIn);
        Assert.Equal("Built-in - copy it to change it.", window.NoteShown);
        for (int i = 0; i < window.SlotBoxes.Count; i++)
        {
            Assert.False(window.SlotBoxes[i].IsEnabled);
            Assert.False(window.SlotPickers[i].IsEnabled);
        }

        Assert.False(Find<Button>(window, "RenameButton").IsEnabled);
        Assert.False(Find<Button>(window, "DeleteButton").IsEnabled);

        window.TypeName("My reverse");
        Click(window, "CopyButton");
        Assert.Equal("My reverse", window.Selected!.Name);
        Assert.True(window.SlotBoxes[2].IsEnabled);
        window.SlotBoxes[2].Text = "#000080";      // host colour blue
        Assert.Equal("#000080", store.Find("My reverse")!.ToIbm3270().HostColour(0xF1));
        Assert.Equal("#0000FF", Ibm3270ColourSchemes.Reverse.HostColour(0xF1));   // the built-in is untouched
        window.Close();
    }

    [AvaloniaFact]
    public void AUserSchemeOnAConnectionChangesTheRenderedPixels()
    {
        var store = NewStore();
        ColourScheme mine = store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Text, "White")!, "Red text", out _)!;
        mine = store.TrySetSlot(mine, ColourScheme.SlotIndex(ColourSchemeFamily.Text, "red"), "#00FF00", out _)!;

        ThemeDefinition theme = ThemeManager.Instance.CurrentTheme;
        ResolvedTerminalColours plain = TerminalColourResolver.Resolve(null, null, false, null, null, false, theme, "VT100", "White", store);
        ResolvedTerminalColours chosen = TerminalColourResolver.Resolve(null, null, false, null, null, false, theme, "VT100", "Red text", store);
        Assert.Null(plain.AnsiColours);
        Assert.NotNull(chosen.AnsiColours);

        SKColor before = RedCell(plain, "scheme-text-before");
        SKColor after = RedCell(chosen, "scheme-text-after");
        Assert.Equal(SKColor.Parse(ColourSchemeFamilies.CanonicalAnsi(1)), before);   // the canonical red (TerminalPalette)
        Assert.Equal(new SKColor(0x00, 0xFF, 0x00), after);
    }

    [AvaloniaFact]
    public void DeletingASchemeInUseFallsBackAndTheConnectionDialogSaysSo()
    {
        var store = NewStore();
        ColourScheme mine = store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Ibm3270, "Green screen")!, "Mine", out _)!;
        Assert.Same(Ibm3270ColourSchemes.Ibm3279.GetType(), Ibm3270ColourSchemes.Choose("Mine", null, store).GetType());
        Assert.Equal("Mine", Ibm3270ColourSchemes.Choose("Mine", null, store).Name);

        var editor = new ColourSchemeEditorWindow(store);
        editor.Show();
        editor.SelectForTesting(ColourSchemeFamily.Ibm3270, "Mine");
        Click(editor, "DeleteButton");
        Assert.Contains("now draws in IBM 3279 bright", editor.MessageShown, StringComparison.Ordinal);
        editor.Close();
        Assert.Same(Ibm3270ColourSchemes.Ibm3279, Ibm3270ColourSchemes.Choose("Mine", null, store));

        string path = Path.Combine(_dir, "connections.json");
        var window = new ManageConnectionsWindow(new ConfigurationManager(path), store);
        window.ShowTerminalTabForTesting();
        window.Show();
        window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2", ColourScheme = "Mine" });
        Assert.Equal("IBM 3279 bright", Find<ComboBox>(window, "ColourCombo").SelectedItem);
        TextBlock warning = Find<TextBlock>(window, "ColourWarning");
        Assert.True(warning.IsVisible);
        Assert.Contains("\"Mine\" no longer exists", warning.Text, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaFact]
    public void TheConnectionDialogOffersTheUsersSchemesOfTheTerminalsFamily()
    {
        var store = NewStore();
        store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Ibm3270, "Amber")!, "My amber 3270", out _);
        store.TryCopy(ColourSchemeCatalogue.FindBuiltIn(ColourSchemeFamily.Text, "Amber")!, "My amber text", out _);

        string path = Path.Combine(_dir, "connections.json");
        var window = new ManageConnectionsWindow(new ConfigurationManager(path), store);
        window.ShowTerminalTabForTesting();
        window.Show();

        window.LoadProfileForTesting(new HostConfiguration { Name = "tk5", Protocol = "TN3270", Host = "localhost", Port = 3270, EmulatorType = "IBM-3278-2" });
        ComboBox box = Find<ComboBox>(window, "ColourCombo");
        var items = new List<string>((string[])box.ItemsSource!);
        Assert.Contains("My amber 3270", items);
        Assert.DoesNotContain("My amber text", items);
        box.SelectedItem = "My amber 3270";
        Assert.Equal("My amber 3270", window.ProfileForTesting.ToHostConfiguration().ColourScheme);

        window.LoadProfileForTesting(new HostConfiguration { Name = "nd", Protocol = "Telnet", Host = "localhost", Port = 23, EmulatorType = "VT100" });
        box = Find<ComboBox>(window, "ColourCombo");
        items = new List<string>((string[])box.ItemsSource!);
        Assert.Contains("My amber text", items);
        Assert.DoesNotContain("My amber 3270", items);
        box.SelectedItem = "My amber text";
        HostConfiguration saved = window.ProfileForTesting.ToHostConfiguration();
        Assert.Equal("My amber text", saved.ColourScheme);
        Assert.Equal("#FFBF00", saved.ForegroundColor);
        window.Close();
    }

    // Renders a VT100 with four cells on a red background (SGR 41: ANSI colour 1, the same entry
    // red text takes) in the given colours, saves the picture, and gives the colour inside one.
    private static SKColor RedCell(ResolvedTerminalColours colours, string name)
    {
        var emulator = new VT100Emulator(20, 3);
        emulator.ProcessData(System.Text.Encoding.ASCII.GetBytes("\u001b[41m    \u001b[0m"));
        using var shot = RenderedScreenshot.Capture(emulator, name,
            configureCanvas: c => c.SetTheme(MainWindow.BuildTerminalTheme(colours.Foreground, colours.Background, false, "", colours.AnsiColours)));
        return shot.PixelAt((int)(1.5 * shot.CellWidth), (int)(0.5 * shot.CellHeight));
    }

    private static void Click(Window window, string name)
    {
        Button button = Find<Button>(window, name);
        button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }

    private static T Find<T>(Window window, string name)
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
