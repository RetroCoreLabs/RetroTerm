//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Desktop.Printing;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// View, Printers (Ronny, 13 December 2026): the printer setup. Lists every saved printer that
/// connects out, with on/off, its host address and port, and a live status badge (connected,
/// trying, failed with the reason, off).
/// </summary>
/// <remarks>
/// What a printer is, whether it is on and its status live in Core (<see cref="PrinterConnections"/>);
/// connecting, reconnecting and saving are the main window's (MainWindow.Printers.cs). This window
/// only shows them and passes the user's changes on.
/// </remarks>
public partial class PrintersWindow : Window
{
    private readonly MainWindow? _owner;
    private readonly ObservableCollection<PrinterRow> _rows = new ObservableCollection<PrinterRow>();
    private bool _loading;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrintersWindow"/> class. For the XAML loader only.
    /// </summary>
    public PrintersWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PrintersWindow"/> class.
    /// </summary>
    /// <param name="owner">
    /// The main window, which owns the printers.
    /// </param>
    /// <param name="configurations">
    /// Every saved connection.
    /// </param>
    internal PrintersWindow(MainWindow owner, IReadOnlyList<HostConfiguration> configurations)
        : this()
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        DataGrid grid = this.FindControl<DataGrid>("PrinterGrid")!;
        grid.ItemsSource = _rows;
        grid.LoadingRow += (_, e) => e.Row.Classes.Set("alt", e.Row.Index % 2 == 1);
        grid.SelectionChanged += (_, _) => UpdateButtons();
        Load(configurations);
        owner.Printers.StatusChanged += OnStatusChanged;
        Closed += (_, _) => owner.Printers.StatusChanged -= OnStatusChanged;
    }

    /// <summary>
    /// Gets the rows. For tests.
    /// </summary>
    internal IReadOnlyList<PrinterRow> Rows => _rows;

    /// <summary>
    /// Switch a row's printer on or off, as the switch in the grid does. For tests too.
    /// </summary>
    /// <param name="row">
    /// The row.
    /// </param>
    /// <param name="on">
    /// True for on.
    /// </param>
    /// <returns>
    /// When it is done.
    /// </returns>
    internal async Task SwitchAsync(PrinterRow row, bool on)
    {
        if (_owner == null) return;
        row.IsOn = on;
        await _owner.SetPrinterOnAsync(row.Config, on);
        SetStatusText(row.Name + (on ? " switched on" : " switched off"));
    }

    /// <summary>
    /// Save the edited address of a row, as Apply address does. For tests too.
    /// </summary>
    /// <param name="row">
    /// The row.
    /// </param>
    /// <returns>
    /// Null when saved, else what is wrong.
    /// </returns>
    internal async Task<string?> ApplyAddressAsync(PrinterRow row)
    {
        if (_owner == null) return "no main window";
        string? error = row.ReadAddress(out string host, out int port);
        if (error != null)
        {
            SetStatusText(row.Name + ": " + error);
            return error;
        }

        await _owner.SetPrinterAddressAsync(row.Config, host, port);
        row.ResetAddress();
        SetStatusText(row.Name + ": address saved, " + host + ":" + port);
        UpdateButtons();
        return null;
    }

    private void Load(IReadOnlyList<HostConfiguration> configurations)
    {
        _loading = true;
        _rows.Clear();
        List<HostConfiguration> printers = PrinterConnections.Printers(configurations);
        for (int i = 0; i < printers.Count; i++)
        {
            var row = new PrinterRow(printers[i], _owner!.Printers.StatusOf(printers[i]));
            row.PropertyChanged += (_, _) => UpdateButtons();
            _rows.Add(row);
        }

        this.FindControl<StackPanel>("EmptyState")!.IsVisible = _rows.Count == 0;
        _loading = false;
        UpdateButtons();
    }

    private void OnStatusChanged(string id)
    {
        Dispatcher.UIThread.Post(() =>
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Config.Id == id)
                {
                    _rows[i].Status = _owner!.Printers.StatusOf(_rows[i].Config);
                }
            }
        });
    }

    private PrinterRow? Selected => this.FindControl<DataGrid>("PrinterGrid")?.SelectedItem as PrinterRow;

    private void UpdateButtons()
    {
        PrinterRow? row = Selected;
        bool edited = row != null && row.IsEdited;
        this.FindControl<Button>("ApplyButton")!.IsEnabled = edited;
        this.FindControl<Button>("UndoButton")!.IsEnabled = edited;
    }

    private void SetStatusText(string text) => this.FindControl<TextBlock>("StatusText")!.Text = text;

    private async void OnToggleChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading || sender is not ToggleSwitch toggle || toggle.Tag is not PrinterRow row) return;
        bool on = toggle.IsChecked == true;
        if (on == row.IsOn) return;
        await SwitchAsync(row, on);
    }

    private async void OnApplyClick(object? sender, RoutedEventArgs e)
    {
        PrinterRow? row = Selected;
        if (row != null) await ApplyAddressAsync(row);
    }

    private void OnUndoClick(object? sender, RoutedEventArgs e)
    {
        Selected?.ResetAddress();
        UpdateButtons();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
