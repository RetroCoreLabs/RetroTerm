//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// View, Printed Files: the PDFs in the RetroTerm print folder and in every connection's own
/// printer folder, in a sortable grid with the host, file, kind, time printed, pages and size;
/// a filter box and a host dropdown; Open, Preview, Print, Show in folder and Delete (which asks
/// first). For every terminal type (Ronny, 30 November 2026; rebuilt as a themed grid 1 December
/// 2026, after the first version was a plain black-and-white list).
/// </summary>
/// <remarks>
/// What is listed, and the host, kind and time read from each file name, are decided in Core
/// (PrintedFileList); this window only shows them. Every colour comes from the active theme, and
/// follows a theme change while the window is open (ApplyGridBrushes).
/// </remarks>
public partial class PrintedFilesWindow : Window
{
    // The host dropdown's first entry, which shows every host.
    private const string AllHosts = "All hosts";

    private readonly IReadOnlyList<string> _folders;
    private readonly IPrintedFileActions _actions;
    private readonly DataGrid _grid;
    private readonly TextBox _filterBox;
    private readonly ComboBox _hostCombo;
    private readonly TextBlock _status;
    private readonly TextBlock _countText;
    private readonly Border _confirm;
    private readonly TextBlock _confirmText;
    private readonly StackPanel _emptyState;
    private readonly Button[] _selectionButtons;
    private List<PrintedFile> _all = new List<PrintedFile>();
    private DataGridCollectionView? _view;
    private bool _fillingHosts;

    /// <summary>
    /// Builds the window for the folders View, Printed Files lists when nothing else is known:
    /// the RetroTerm print folder only. Also what the XAML loader needs.
    /// </summary>
    public PrintedFilesWindow()
        : this(PrintedFileList.FoldersToList(null), new PrintedFiles())
    {
    }

    /// <summary>
    /// Builds the window for one folder.
    /// </summary>
    /// <param name="folder">
    /// The folder.
    /// </param>
    /// <param name="actions">
    /// What Open, Print and Show in folder do.
    /// </param>
    public PrintedFilesWindow(string folder, IPrintedFileActions actions)
        : this(new[] { folder ?? throw new ArgumentNullException(nameof(folder)) }, actions)
    {
    }

    /// <summary>
    /// Builds the window for a set of folders.
    /// </summary>
    /// <param name="folders">
    /// The folders, normally from PrintedFileList.FoldersToList: the RetroTerm print folder
    /// first, then the connections' own folders.
    /// </param>
    /// <param name="actions">
    /// What Open, Print and Show in folder do.
    /// </param>
    public PrintedFilesWindow(IReadOnlyList<string> folders, IPrintedFileActions actions)
    {
        _folders = folders ?? throw new ArgumentNullException(nameof(folders));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        AvaloniaXamlLoader.Load(this);

        _grid = this.FindControl<DataGrid>("FileGrid")!;
        _filterBox = this.FindControl<TextBox>("FilterBox")!;
        _hostCombo = this.FindControl<ComboBox>("HostCombo")!;
        _status = this.FindControl<TextBlock>("StatusText")!;
        _countText = this.FindControl<TextBlock>("CountText")!;
        _confirm = this.FindControl<Border>("ConfirmPanel")!;
        _confirmText = this.FindControl<TextBlock>("ConfirmText")!;
        _emptyState = this.FindControl<StackPanel>("EmptyState")!;
        _selectionButtons = new[]
        {
            this.FindControl<Button>("OpenButton")!,
            this.FindControl<Button>("PreviewButton")!,
            this.FindControl<Button>("PrintButton")!,
            this.FindControl<Button>("ShowInFolderButton")!,
            this.FindControl<Button>("DeleteButton")!,
        };

        this.FindControl<TextBlock>("FolderText")!.Text = FolderWords(_folders);

        // Every second row shaded (DataGridRow.alt in the XAML); rows are reused while
        // scrolling, so the class is set each time a row is loaded for an item.
        _grid.LoadingRow += (_, e) => e.Row.Classes.Set("alt", e.Row.Index % 2 == 1);
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        _grid.DoubleTapped += (_, _) => OnOpen();

        // TextChanged does not fire on a programmatic Text set (CLAUDE.md, Avalonia); the
        // property does, and a test sets the text that way.
        _filterBox.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) ApplyFilter();
        };
        _hostCombo.SelectionChanged += (_, _) =>
        {
            if (!_fillingHosts) ApplyFilter();
        };

        ApplyGridBrushes();
        ThemeManager.Instance.ThemeChanged += ApplyGridBrushes;
        Closed += (_, _) => ThemeManager.Instance.ThemeChanged -= ApplyGridBrushes;

        Refresh();
    }

    /// <summary>
    /// Gets the files shown, in the order shown (after the filter and any column sort).
    /// </summary>
    public IReadOnlyList<PrintedFile> Files
    {
        get
        {
            var shown = new List<PrintedFile>();
            if (_view == null) return shown;
            for (int i = 0; i < _view.Count; i++)
            {
                if (_view[i] is PrintedFileRow row) shown.Add(row.File);
            }

            return shown;
        }
    }

    /// <summary>
    /// Gets the folders listed.
    /// </summary>
    public IReadOnlyList<string> Folders => _folders;

    /// <summary>
    /// Gets the print the last Print started, so a test can wait for it instead of sleeping.
    /// </summary>
    internal Task LastPrintForTesting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets the preview window Preview last opened, for the tests.
    /// </summary>
    internal PrintPreviewWindow? LastPreviewForTesting { get; private set; }

    /// <summary>
    /// Selects a file by its place in the list as shown, for the tests; -1 selects nothing.
    /// </summary>
    /// <param name="index">
    /// The place, from 0.
    /// </param>
    internal void SelectForTesting(int index)
    {
        _grid.SelectedItem = index >= 0 && _view != null && index < _view.Count ? _view[index] : null;
        UpdateButtons();
    }

    /// <summary>
    /// Reads the folders again and shows what is there; the filter and host choice are kept when
    /// the host is still there.
    /// </summary>
    public void Refresh()
    {
        _all = PrintedFileList.List(_folders);
        var rows = new List<PrintedFileRow>(_all.Count);
        for (int i = 0; i < _all.Count; i++)
        {
            rows.Add(new PrintedFileRow(_all[i]));
        }

        FillHosts();
        _view = new DataGridCollectionView(rows) { Filter = Passes };
        _grid.ItemsSource = _view;

        // The grid picks the first row by itself when it gets a list; nothing is picked until a
        // person picks it, so no button acts on a file nobody chose.
        _grid.SelectedItem = null;
        _confirm.IsVisible = false;
        _status.Text = string.Empty;
        ShowCounts();
        UpdateButtons();
    }

    // The header line: which folders are listed, the print folder first.
    private static string FolderWords(IReadOnlyList<string> folders)
    {
        if (folders.Count == 0) return "No folders to list.";
        var text = new StringBuilder("Listing ").Append(folders[0]);
        if (folders.Count > 1)
        {
            text.Append(folders.Count == 2 ? "  and a connection's own folder: " : "  and connections' own folders: ");
            for (int i = 1; i < folders.Count; i++)
            {
                if (i > 1) text.Append(",  ");
                text.Append(folders[i]);
            }
        }

        return text.ToString();
    }

    private bool Passes(object item)
    {
        if (item is not PrintedFileRow row) return false;
        string? host = _hostCombo.SelectedItem as string;
        return PrintedFileList.Matches(row.File, _filterBox.Text, host == AllHosts ? null : host);
    }

    private void ApplyFilter()
    {
        _view?.Refresh();
        ShowCounts();
        UpdateButtons();
    }

    // The host dropdown: every host the files came from, after "All hosts".
    private void FillHosts()
    {
        string? chosen = _hostCombo.SelectedItem as string;
        List<string> hosts = PrintedFileList.HostsOf(_all);
        var items = new List<string>(hosts.Count + 1) { AllHosts };
        int keep = 0;
        for (int i = 0; i < hosts.Count; i++)
        {
            items.Add(hosts[i]);
            if (chosen != null && string.Equals(hosts[i], chosen, StringComparison.Ordinal)) keep = i + 1;
        }

        _fillingHosts = true;
        _hostCombo.ItemsSource = items;
        _hostCombo.SelectedIndex = keep;
        _fillingHosts = false;
    }

    // The count beside the filter, and the empty-state message over the grid.
    private void ShowCounts()
    {
        int shown = _view?.Count ?? 0;
        _countText.Text = shown == _all.Count
            ? Plural(_all.Count, "file")
            : shown.ToString(CultureInfo.InvariantCulture) + " of " + Plural(_all.Count, "file");
        _emptyState.IsVisible = shown == 0;
        _grid.IsVisible = shown != 0;
        TextBlock title = this.FindControl<TextBlock>("EmptyTitle")!;
        TextBlock hint = this.FindControl<TextBlock>("EmptyHint")!;
        if (_all.Count == 0)
        {
            title.Text = "No printed files yet";
            hint.Text = "Print a screen with View, Print Screen, or let a printer connection print a job. The PDFs appear here.";
        }
        else
        {
            title.Text = "Nothing matches the filter";
            hint.Text = "Clear the filter box or choose All hosts to see every file.";
        }
    }

    private static string Plural(int count, string word)
        => count.ToString(CultureInfo.InvariantCulture) + " " + word + (count == 1 ? string.Empty : "s");

    // Open, Preview, Print, Show in folder and Delete need a file picked.
    private void UpdateButtons()
    {
        bool picked = _grid.SelectedItem is PrintedFileRow && _grid.IsVisible;
        for (int i = 0; i < _selectionButtons.Length; i++)
        {
            _selectionButtons[i].IsEnabled = picked;
        }

        if (!picked) _confirm.IsVisible = false;
    }

    // The DataGrid's own theme draws selection and hover from resources of its own; they are
    // pointed at the active theme's brushes here, and again on every theme change.
    private void ApplyGridBrushes()
    {
        IBrush? selected = Brush("SelectedBackgroundBrush");
        IBrush? hover = Brush("HoverBackgroundBrush");
        IBrush? border = Brush("BorderBrush");
        if (selected != null)
        {
            Resources["DataGridRowSelectedBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedUnfocusedBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedHoveredBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedHoveredUnfocusedBackgroundBrush"] = selected;
        }

        Resources["DataGridRowSelectedBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedUnfocusedBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedHoveredBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedHoveredUnfocusedBackgroundOpacity"] = 1.0;
        if (hover is ISolidColorBrush solidHover)
        {
            Resources["DataGridRowHoveredBackgroundColor"] = solidHover.Color;
        }

        if (border != null)
        {
            Resources["DataGridGridLinesBrush"] = border;
        }

        IBrush? header = Brush("PanelBackgroundBrush");
        if (header != null)
        {
            Resources["DataGridColumnHeaderBackgroundBrush"] = header;
            Resources["DataGridColumnHeaderHoveredBackgroundBrush"] = hover ?? header;
            Resources["DataGridColumnHeaderPressedBackgroundBrush"] = selected ?? header;
        }

        IBrush? secondary = Brush("SecondaryTextBrush");
        if (secondary != null)
        {
            Resources["DataGridColumnHeaderForegroundBrush"] = secondary;
        }
    }

    private IBrush? Brush(string key)
        => this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;

    private PrintedFile? Selected()
    {
        if (_grid.SelectedItem is PrintedFileRow row) return row.File;
        _status.Text = "Pick a file first.";
        return null;
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e) => OnOpen();

    private void OnOpen()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        Try(() => _actions.Open(file.Path), "open");
    }

    private void OnPreviewClick(object? sender, RoutedEventArgs e)
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        LastPreviewForTesting = PrintPreviewWindow.ShowForFile(file.Path, _actions, this);
    }

    private void OnPrintClick(object? sender, RoutedEventArgs e)
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        LastPrintForTesting = _actions.PrintAsync(file.Path);
        _status.Text = file.Name + " sent to the printer.";
    }

    private void OnShowInFolderClick(object? sender, RoutedEventArgs e)
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        Try(() => _actions.ShowInFolder(file.Path), "show");
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        _confirmText.Text = "Delete " + file.Name + "? It cannot be brought back.";
        _confirm.IsVisible = true;
    }

    private void OnKeepClick(object? sender, RoutedEventArgs e) => _confirm.IsVisible = false;

    private void OnDeleteConfirmed(object? sender, RoutedEventArgs e)
    {
        PrintedFile? file = Selected();
        _confirm.IsVisible = false;
        if (file == null) return;
        try
        {
            File.Delete(file.Path);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            _status.Text = "Could not delete " + file.Name + ": " + ex.Message;
            return;
        }

        Refresh();
        _status.Text = file.Name + " deleted.";
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => Refresh();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void Try(Action action, string what)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception || ex is IOException)
        {
            _status.Text = "Could not " + what + " it: " + ex.Message;
        }
    }
}
