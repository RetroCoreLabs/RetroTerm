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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using RetroTerm.Desktop.Printing;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// View, Printed Files: the PDFs in a printer folder, newest first, with the host each came from,
/// its date and its size; Open, Print, Show in folder and Delete (which asks first). For every
/// terminal type (Ronny, 30 November 2026).
/// </summary>
/// <remarks>
/// The host is read from the file name (PrintJobFiles.SourceOf); a file named before 30 November
/// 2026, or by hand, shows an empty host. Delete asks in the window itself, so nothing is ever
/// deleted by one click.
/// </remarks>
public sealed class PrintedFilesWindow : Window
{
    private readonly string? _folder;
    private readonly IPrintedFileActions _actions;
    private readonly ListBox _list;
    private readonly TextBlock _status;
    private readonly StackPanel _confirm;
    private readonly TextBlock _confirmText;
    private List<PrintedFile> _files = new List<PrintedFile>();

    // The space round each row's text inside the list, set on every row here rather than left to
    // the theme, so the headings above can use the same number (see the constructor).
    private static readonly Thickness RowInset = new Thickness(12, 8);

    /// <summary>
    /// Builds the window for a folder.
    /// </summary>
    /// <param name="folder">
    /// The printer folder; null for the default (Documents\RetroTerm\Printer).
    /// </param>
    /// <param name="actions">
    /// What Open, Print and Show in folder do.
    /// </param>
    public PrintedFilesWindow(string? folder, IPrintedFileActions actions)
    {
        _folder = folder;
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        Title = "Printed Files";
        // Wide enough for the seven buttons in one row (Preview made it seven, 1 December 2026).
        Width = 860;
        Height = 460;
        MinWidth = 780;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var root = new DockPanel { Margin = new Thickness(12) };

        var folderText = Label("Folder: " + (string.IsNullOrWhiteSpace(folder) ? Core.Terminal.Printing.PrintJobFiles.DefaultFolder : folder));
        folderText.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(folderText, Dock.Top);
        root.Children.Add(folderText);

        // The buttons, then the delete question, at the bottom.
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        buttons.Children.Add(MakeButton("Open", "OpenButton", () => OnOpen()));
        buttons.Children.Add(MakeButton("Preview...", "PreviewButton", () => OnPreview()));
        buttons.Children.Add(MakeButton("Print", "PrintButton", () => OnPrint()));
        buttons.Children.Add(MakeButton("Show in folder", "ShowInFolderButton", () => OnShowInFolder()));
        buttons.Children.Add(MakeButton("Delete...", "DeleteButton", () => OnDeleteAsked()));
        buttons.Children.Add(MakeButton("Refresh", "RefreshButton", Refresh));
        buttons.Children.Add(MakeButton("Close", "CloseButton", Close));
        DockPanel.SetDock(buttons, Dock.Bottom);

        _confirmText = Label(string.Empty);
        _confirmText.Name = "ConfirmText";
        _confirmText.VerticalAlignment = VerticalAlignment.Center;
        _confirm = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), IsVisible = false, Name = "ConfirmPanel" };
        _confirm.Children.Add(_confirmText);
        _confirm.Children.Add(MakeButton("Delete", "ConfirmDeleteButton", OnDeleteConfirmed));
        _confirm.Children.Add(MakeButton("Keep", "KeepButton", () => _confirm.IsVisible = false));
        DockPanel.SetDock(_confirm, Dock.Bottom);

        _status = Label(string.Empty);
        _status.Name = "StatusText";
        DockPanel.SetDock(_status, Dock.Bottom);

        root.Children.Add(buttons);
        root.Children.Add(_confirm);
        root.Children.Add(_status);

        // The headings are indented by exactly the space each list row is indented by
        // (RowInset), so heading and row text start at the same x. Until 1 December 2026 the
        // header had a guessed 6 px while the theme gave each ListBoxItem 12 px (DarkTheme.axaml),
        // and every heading sat 6 px left of its column.
        var header = Row("Host", "File", "Printed", "Size");
        header.Name = "ColumnHeadings";
        header.Margin = new Thickness(RowInset.Left, 0, RowInset.Right, 4);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        _list = new ListBox { Name = "FileList", SelectionMode = SelectionMode.Single };
        _list.DoubleTapped += (_, _) => OnOpen();
        root.Children.Add(_list);

        Content = root;

        // Built in code, so no XAML registers the names: done here, so FindControl finds the
        // buttons by name as it does in every XAML window.
        RegisterNames(this);
        Refresh();
    }

    /// <summary>
    /// Gets the files shown, in the order shown.
    /// </summary>
    public IReadOnlyList<PrintedFile> Files => _files;

    /// <summary>
    /// Gets the print the last Print started, so a test can wait for it instead of sleeping.
    /// </summary>
    internal Task LastPrintForTesting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Selects a file by its place in the list, for the tests.
    /// </summary>
    /// <param name="index">
    /// The place, from 0.
    /// </param>
    internal void SelectForTesting(int index) => _list.SelectedIndex = index;

    /// <summary>
    /// Reads the folder again and shows what is there.
    /// </summary>
    public void Refresh()
    {
        _files = PrintedFiles.List(_folder);
        var rows = new List<Control>(_files.Count);
        for (int i = 0; i < _files.Count; i++)
        {
            PrintedFile file = _files[i];
            Grid row = Row(file.Source, file.Name, file.Written.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), SizeText(file.Bytes));
            rows.Add(new ListBoxItem { Content = row, Padding = RowInset });
        }

        _list.ItemsSource = rows;
        _status.Text = _files.Count == 0 ? "No PDF files here yet." : _files.Count.ToString(CultureInfo.InvariantCulture) + (_files.Count == 1 ? " file" : " files");
        _confirm.IsVisible = false;
    }

    /// <summary>
    /// A size in plain words: bytes below 1 KB, KB below 1 MB, then MB.
    /// </summary>
    /// <param name="bytes">
    /// The size.
    /// </param>
    /// <returns>
    /// For example "12 KB".
    /// </returns>
    public static string SizeText(long bytes)
    {
        if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
        if (bytes < 1024 * 1024) return ((bytes + 512) / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
        return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }

    private PrintedFile? Selected()
    {
        int index = _list.SelectedIndex;
        if (index < 0 || index >= _files.Count)
        {
            _status.Text = "Pick a file first.";
            return null;
        }

        return _files[index];
    }

    private void OnOpen()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        Try(() => _actions.Open(file.Path), "open");
    }

    /// <summary>
    /// Gets the preview window Preview last opened, for the tests.
    /// </summary>
    internal PrintPreviewWindow? LastPreviewForTesting { get; private set; }

    private void OnPreview()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        LastPreviewForTesting = PrintPreviewWindow.ShowForFile(file.Path, _actions, this);
    }

    private void OnPrint()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        LastPrintForTesting = _actions.PrintAsync(file.Path);
        _status.Text = file.Name + " sent to the printer.";
    }

    private void OnShowInFolder()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        Try(() => _actions.ShowInFolder(file.Path), "show");
    }

    private void OnDeleteAsked()
    {
        PrintedFile? file = Selected();
        if (file == null) return;
        _confirmText.Text = "Delete " + file.Name + "? It cannot be brought back.";
        _confirm.IsVisible = true;
    }

    private void OnDeleteConfirmed()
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

    private static Button MakeButton(string text, string name, Action click)
    {
        var button = new Button { Content = text, Name = name, Classes = { "dialog-secondary" } };
        button.Click += (_, _) => click();
        return button;
    }

    private static TextBlock Label(string text)
    {
        var label = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
        label[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        return label;
    }

    // One line of the list, or the header: host, file name, date and size in fixed columns.
    private static Grid Row(string host, string name, string written, string size)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("140,*,130,80") };
        string[] cells = { host, name, written, size };
        for (int i = 0; i < cells.Length; i++)
        {
            TextBlock cell = Label(cells[i]);
            cell.Margin = new Thickness(0, 0, 8, 0);
            if (i == 3) cell.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }

        return grid;
    }

    // Registers every named control under the window in a name scope of its own.
    private static void RegisterNames(Window window)
    {
        var scope = new NameScope();
        NameScope.SetNameScope(window, scope);
        var pending = new System.Collections.Generic.List<ILogical> { (ILogical)window.Content! };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is StyledElement element && !string.IsNullOrEmpty(element.Name))
            {
                scope.Register(element.Name, element);
            }

            var children = pending[i].LogicalChildren;
            for (int c = 0; c < children.Count; c++)
            {
                pending.Add(children[c]);
            }
        }

        scope.Complete();
    }
}
