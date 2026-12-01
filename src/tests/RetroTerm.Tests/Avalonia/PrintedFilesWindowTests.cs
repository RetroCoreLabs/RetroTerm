//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using SkiaSharp;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Printed Files window as rebuilt on 1 December 2026 (Ronny: the first one was black and
/// white and plain): a themed grid with sortable columns, kind badges, a filter box and a host
/// dropdown, buttons that need a file picked, Delete that asks, an empty-state message, and the
/// folders it lists. Every folder is a new one in %TEMP%; no viewer, printer or Explorer starts.
/// </summary>
[Collection("Avalonia")]
public sealed class PrintedFilesWindowTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintedFiles." + Guid.NewGuid().ToString("N"));
    private readonly string _second = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintedFiles2." + Guid.NewGuid().ToString("N"));

    public PrintedFilesWindowTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        if (Directory.Exists(_second)) Directory.Delete(_second, true);
    }

    [AvaloniaFact]
    public void TheGridHasTheColumnsInOrder()
    {
        WriteSamples();
        var window = Open(new[] { _folder });
        try
        {
            DataGrid grid = window.FindControl<DataGrid>("FileGrid")!;
            string[] expected = { "Host", "File", "Kind", "Printed", "Pages", "Size" };
            Assert.Equal(expected.Length, grid.Columns.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], grid.Columns[i].Header);
                Assert.True(grid.Columns[i].CanUserSort);
            }

            Assert.Equal(4, window.Files.Count);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheRowsSayHostKindTimeAndPagesFromTheFile()
    {
        WriteSamples();
        var window = Open(new[] { _folder });
        try
        {
            // Newest first: the minute in the name decides.
            IReadOnlyList<PrintedFile> files = window.Files;
            Assert.Equal("unix-2026-12-01-0815-screen.pdf", files[0].Name);
            Assert.Equal("unix", files[0].Source);
            Assert.Equal(PrintedFileKind.Screen, files[0].Kind);
            Assert.Equal(2, files[0].Pages);
            Assert.Equal("2026-12-01 08:15", files[0].WrittenText);

            Assert.Equal(PrintedFileKind.Incomplete, files[1].Kind);
            Assert.Equal(PrintedFileKind.Job, files[2].Kind);
            Assert.Equal("TK5", files[2].Source);

            // A hand-named file: no host, no kind, the file's own time.
            Assert.Equal("notes.pdf", files[3].Name);
            Assert.Equal(PrintedFileKind.Other, files[3].Kind);
            Assert.Equal(string.Empty, files[3].Source);
            Assert.Null(files[3].Pages);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AColumnSortsBothWays()
    {
        WriteSamples();
        var window = Open(new[] { _folder });
        try
        {
            DataGrid grid = window.FindControl<DataGrid>("FileGrid")!;

            // Size, smallest first: the hand-named file is the smallest.
            SortBy(grid, 5, ListSortDirection.Ascending);
            Assert.Equal("notes.pdf", window.Files[0].Name);
            Assert.True(IsInOrder(window.Files, f => f.Bytes));

            SortBy(grid, 5, ListSortDirection.Descending);
            Assert.Equal("notes.pdf", window.Files[window.Files.Count - 1].Name);

            // Host, A to Z: the file with no host sorts as "-", before the letters.
            SortBy(grid, 0, ListSortDirection.Ascending);
            Assert.Equal(string.Empty, window.Files[0].Source);
            Assert.Equal("TK5", window.Files[1].Source);
            Assert.Equal("unix", window.Files[window.Files.Count - 1].Source);

            // Printed, oldest first.
            SortBy(grid, 3, ListSortDirection.Ascending);
            Assert.True(IsInOrder(window.Files, f => f.Written.Ticks));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheFilterBoxAndTheHostDropdownNarrowTheList()
    {
        WriteSamples();
        var window = Open(new[] { _folder });
        try
        {
            TextBox filter = window.FindControl<TextBox>("FilterBox")!;
            ComboBox hosts = window.FindControl<ComboBox>("HostCombo")!;
            TextBlock count = window.FindControl<TextBlock>("CountText")!;

            // The dropdown: All hosts, then each host once, sorted.
            var items = new List<string>();
            for (int i = 0; i < hosts.ItemCount; i++)
            {
                items.Add((string)hosts.Items[i]!);
            }

            Assert.Equal(new[] { "All hosts", "TK5", "unix" }, items);
            Assert.Equal(0, hosts.SelectedIndex);

            filter.Text = "incomplete";
            Assert.Single(window.Files);
            Assert.Equal(PrintedFileKind.Incomplete, window.Files[0].Kind);
            Assert.Equal("1 of 4 files", count.Text);

            filter.Text = "tk5";
            Assert.Equal(2, window.Files.Count);

            filter.Text = string.Empty;
            hosts.SelectedIndex = 2;
            Assert.Single(window.Files);
            Assert.Equal("unix", window.Files[0].Source);

            // Nothing matches: the empty-state message says so, and the grid is hidden.
            filter.Text = "no such thing";
            Assert.Empty(window.Files);
            Assert.True(window.FindControl<StackPanel>("EmptyState")!.IsVisible);
            Assert.Equal("Nothing matches the filter", window.FindControl<TextBlock>("EmptyTitle")!.Text);
            Assert.False(window.FindControl<DataGrid>("FileGrid")!.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheButtonsNeedAFilePickedAndDeleteAsksFirst()
    {
        WriteSamples();
        var actions = new RecordingActions();
        var window = new PrintedFilesWindow(new[] { _folder }, actions);
        window.Show();
        try
        {
            string[] names = { "OpenButton", "PreviewButton", "PrintButton", "ShowInFolderButton", "DeleteButton" };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.False(window.FindControl<Button>(names[i])!.IsEnabled, names[i] + " is on with nothing picked");
            }

            Assert.True(window.FindControl<Button>("RefreshButton")!.IsEnabled);
            Assert.True(window.FindControl<Button>("CloseButton")!.IsEnabled);

            window.SelectForTesting(2);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.True(window.FindControl<Button>(names[i])!.IsEnabled, names[i] + " is off with a file picked");
            }

            string picked = window.Files[2].Path;

            // Double-click opens.
            window.FindControl<DataGrid>("FileGrid")!.RaiseEvent(new global::Avalonia.Input.TappedEventArgs(global::Avalonia.Input.InputElement.DoubleTappedEvent, null!));
            Assert.Equal(new[] { "open " + picked }, actions.Done);

            // Delete asks; Keep keeps.
            Border confirm = window.FindControl<Border>("ConfirmPanel")!;
            Click(window, "DeleteButton");
            Assert.True(confirm.IsVisible);
            Assert.StartsWith("Delete " + Path.GetFileName(picked) + "?", window.FindControl<TextBlock>("ConfirmText")!.Text, StringComparison.Ordinal);
            Assert.True(File.Exists(picked));
            Click(window, "KeepButton");
            Assert.False(confirm.IsVisible);
            Assert.True(File.Exists(picked));

            // Delete, then Delete in the question: gone, the list read again, nothing picked.
            Click(window, "DeleteButton");
            Click(window, "ConfirmDeleteButton");
            Assert.False(File.Exists(picked));
            Assert.Equal(3, window.Files.Count);
            Assert.False(window.FindControl<Button>("DeleteButton")!.IsEnabled);
            Assert.Equal(Path.GetFileName(picked) + " deleted.", window.FindControl<TextBlock>("StatusText")!.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AnEmptyFolderSaysThereIsNothingYet()
    {
        var window = Open(new[] { _folder });
        try
        {
            Assert.Empty(window.Files);
            Assert.True(window.FindControl<StackPanel>("EmptyState")!.IsVisible);
            Assert.Equal("No printed files yet", window.FindControl<TextBlock>("EmptyTitle")!.Text);
            Assert.Equal("0 files", window.FindControl<TextBlock>("CountText")!.Text);
            Assert.NotNull(RenderedScreenshot.CaptureWindow(window, "printed-files-empty", saveZoom: 1));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThePrintFolderAndEveryConnectionFolderThatExistsAreListed()
    {
        string? before = PrintJobFiles.GlobalFolder;
        try
        {
            PrintJobFiles.GlobalFolder = _folder;
            Directory.CreateDirectory(_second);
            File.WriteAllText(Path.Combine(_folder, "TK5-2026-11-30-1000-job.pdf"), "%PDF-1.4 /Type /Page");
            File.WriteAllText(Path.Combine(_second, "unix-2026-11-30-1100-screen.pdf"), "%PDF-1.4 /Type /Page");
            string missing = Path.Combine(_second, "not-there");

            List<string> folders = PrintedFileList.FoldersToList(new string?[] { null, _second, missing, _folder, _second + Path.DirectorySeparatorChar });
            Assert.Equal(new[] { _folder, _second }, folders);

            var window = Open(folders);
            try
            {
                Assert.Equal(2, window.Files.Count);
                string header = window.FindControl<TextBlock>("FolderText")!.Text!;
                Assert.Contains(_folder, header, StringComparison.Ordinal);
                Assert.Contains(_second, header, StringComparison.Ordinal);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            PrintJobFiles.GlobalFolder = before;
        }
    }

    /// <summary>
    /// Renders the window in two themes and checks the pixels: the header row and the rows are
    /// drawn in the theme's own colours (not plain black or white), every second row is a
    /// different shade, and the incomplete badge is the theme's warning colour.
    /// </summary>
    [AvaloniaFact]
    public void TheWindowIsDrawnInTheThemesColours()
    {
        WriteSamples();
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "printed-files-dark", "printed-files-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            var window = Open(new[] { _folder });
            try
            {
                window.SelectForTesting(0);
                Dispatcher.UIThread.RunJobs();
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;

                DataGrid grid = window.FindControl<DataGrid>("FileGrid")!;
                var rows = new List<DataGridRow>();
                CollectRows(grid, rows);
                Assert.True(rows.Count >= 4, "the grid drew " + rows.Count + " rows");
                rows.Sort((a, b) => a.Index.CompareTo(b.Index));

                // Rows 2 and 3 (not selected): sampled near their right edge, past the text.
                SKColor second = PixelIn(window, shot, rows[2], rows[2].Bounds.Width - 4, rows[2].Bounds.Height / 2);
                SKColor third = PixelIn(window, shot, rows[3], rows[3].Bounds.Width - 4, rows[3].Bounds.Height / 2);
                Assert.Equal(Theme(window, "SectionBackgroundBrush"), second);
                Assert.Equal(Theme(window, "WindowBackgroundBrush"), third);
                Assert.NotEqual(second, third);
                // At least one of the two row shades is a real theme colour, not plain black or
                // white (the light theme's rows are white and #F3F3F3, the dark theme's two greys).
                Assert.True(!IsPlain(second) || !IsPlain(third), "both row shades are plain black or white");

                // Row 0 is selected: the theme's selection colour.
                SKColor selected = PixelIn(window, shot, rows[0], rows[0].Bounds.Width - 4, rows[0].Bounds.Height / 2);
                Assert.Equal(Theme(window, "SelectedBackgroundBrush"), selected);

                // The incomplete badge (row 1) is the theme's warning colour, sampled at its left
                // edge inside the rounded corner, clear of the word.
                Border badge = FindBadge(rows[1]);
                Assert.Contains("incomplete", badge.Classes);
                SKColor badgeColour = PixelIn(window, shot, badge, 3, badge.Bounds.Height / 2);
                Assert.Equal(Theme(window, "WarningBrush"), badgeColour);

                // The column headings: the theme's panel colour.
                DataGridColumnHeader heading = FindHeading(grid, "Kind");
                SKColor headingColour = PixelIn(window, shot, heading, heading.Bounds.Width - 20, 4);
                Assert.Equal(Theme(window, "PanelBackgroundBrush"), headingColour);
            }
            finally
            {
                window.Close();
            }
        }
    }

    private void WriteSamples()
    {
        // Two pages, the newest.
        Write("unix-2026-12-01-0815-screen.pdf", "%PDF-1.4\n1 0 obj << /Type /Pages /Count 2 >>\n2 0 obj << /Type /Page >>\n3 0 obj << /Type/Page >>\n%%EOF", new DateTime(2026, 12, 1, 8, 15, 30));
        Write("TK5-2026-11-30-1712-job-incomplete.pdf", "%PDF-1.4\n<< /Type /Page >>\n%%EOF padding padding padding", new DateTime(2026, 11, 30, 17, 12, 50));
        Write("TK5-2026-11-30-0900-job.pdf", "%PDF-1.4\n<< /Type /Page >> << /Type /Page >> << /Type /Page >>\n%%EOF and a good deal more text to be bigger", new DateTime(2026, 11, 30, 9, 0, 10));
        Write("notes.pdf", "%PDF", new DateTime(2026, 1, 2, 3, 4, 5));
        File.WriteAllText(Path.Combine(_folder, "not-a-pdf.txt"), "text");
    }

    private void Write(string name, string contents, DateTime time)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, contents);
        File.SetLastWriteTime(path, time);
    }

    private static PrintedFilesWindow Open(IReadOnlyList<string> folders)
    {
        var window = new PrintedFilesWindow(folders, new RecordingActions());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Click(Window window, string name)
        => window.FindControl<Button>(name)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static bool IsInOrder(IReadOnlyList<PrintedFile> files, Func<PrintedFile, long> key)
    {
        for (int i = 1; i < files.Count; i++)
        {
            if (key(files[i - 1]) > key(files[i])) return false;
        }

        return true;
    }

    private static void CollectRows(Visual root, List<DataGridRow> rows)
    {
        var pending = new List<Visual> { root };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is DataGridRow row && row.IsVisible) rows.Add(row);
            pending.AddRange(pending[i].GetVisualChildren());
        }
    }

    // The heading of one column (the grid also has headings with no column, such as the filler
    // at the right).
    private static DataGridColumnHeader FindHeading(Visual grid, string text)
    {
        var pending = new List<Visual> { grid };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is DataGridColumnHeader heading && (heading.Content as string) == text) return heading;
            pending.AddRange(pending[i].GetVisualChildren());
        }

        Assert.Fail("No heading " + text + ".");
        return null!;
    }

    private static Border FindBadge(Visual row)
    {
        var pending = new List<Visual> { row };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is Border border && border.Classes.Contains("kind")) return border;
            pending.AddRange(pending[i].GetVisualChildren());
        }

        Assert.Fail("No kind badge in the row.");
        return null!;
    }

    // The colour drawn at a point inside a control.
    private static SKColor PixelIn(Window window, RenderedScreenshot shot, Visual visual, double x, double y)
    {
        Point? at = visual.TranslatePoint(new Point(x, y), window);
        Assert.NotNull(at);
        return shot.PixelAt((int)at.Value.X, (int)at.Value.Y);
    }

    // A theme brush's colour, as the theme defines it.
    private static SKColor Theme(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value), key + " is not a resource");
        Color c = Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
        return new SKColor(c.R, c.G, c.B, c.A);
    }

    // A column sort, as a click on its heading makes it. The grid applies a sort on the next
    // turn of the window's message loop, so the loop is run before the order is read.
    private static void SortBy(DataGrid grid, int column, ListSortDirection direction)
    {
        grid.Columns[column].Sort(direction);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool IsPlain(SKColor colour)
        => (colour.Red == 0 && colour.Green == 0 && colour.Blue == 0)
        || (colour.Red == 255 && colour.Green == 255 && colour.Blue == 255);

    // Records what the window asked for; starts nothing.
    private sealed class RecordingActions : IPrintedFileActions
    {
        public List<string> Done { get; } = new List<string>();

        public void Open(string path) => Done.Add("open " + path);

        public Task PrintAsync(string path)
        {
            Done.Add("print " + path);
            return Task.CompletedTask;
        }

        public void ShowInFolder(string path) => Done.Add("show " + path);
    }
}
