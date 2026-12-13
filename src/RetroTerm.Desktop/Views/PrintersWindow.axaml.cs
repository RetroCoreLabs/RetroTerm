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
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Desktop.Models;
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
    // Traffic page: what is recorded, for which printer tab, and whether the tracer was already
    // on before Record switched it on (so stopping does not switch off a capture something else
    // such as the Protocol Monitor started).
    private const int MaxTrafficRows = 20000;
    private readonly ObservableCollection<TrafficRow> _trafficRows = new ObservableCollection<TrafficRow>();
    private readonly ObservableCollection<JobLogRow> _jobRows = new ObservableCollection<JobLogRow>();
    private readonly List<TabSession> _trafficTabs = new List<TabSession>();
    private TabSession? _trafficTab;
    private bool _recording;
    private bool _tracerWasEnabled;
    private bool _reloadingTrafficPrinters;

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
        Closed += (_, _) =>
        {
            owner.Printers.StatusChanged -= OnStatusChanged;
            StopRecording();
        };

        DataGrid traffic = this.FindControl<DataGrid>("TrafficGrid")!;
        traffic.ItemsSource = _trafficRows;
        traffic.LoadingRow += (_, e) => e.Row.Classes.Set("alt", e.Row.Index % 2 == 1);
        DataGrid jobs = this.FindControl<DataGrid>("JobGrid")!;
        jobs.ItemsSource = _jobRows;
        jobs.LoadingRow += (_, e) => e.Row.Classes.Set("alt", e.Row.Index % 2 == 1);
        ComboBox combo = this.FindControl<ComboBox>("TrafficPrinterCombo")!;
        combo.SelectionChanged += (_, _) => ChooseTrafficPrinter(combo.SelectedIndex);
        TabControl pages = this.FindControl<TabControl>("Pages")!;
        pages.SelectionChanged += (_, e) =>
        {
            // SelectionChanged bubbles: the printer chooser on the Traffic page raises it too, and
            // reloading the chooser from here would raise it again, for ever (a stack overflow,
            // found 13 December 2026 by PrintersWindowTests). Only the page tabs' own change counts.
            if (!ReferenceEquals(e.Source, pages)) return;
            this.FindControl<StackPanel>("AddressButtons")!.IsVisible = this.FindControl<TabItem>("PrintersPage")!.IsSelected;
            if (this.FindControl<TabItem>("TrafficPage")!.IsSelected) LoadTrafficPrinters();
            if (this.FindControl<TabItem>("JobLogPage")!.IsSelected) LoadJobLog();
        };
        LoadTrafficPrinters();
        LoadJobLog();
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

    /// <summary>
    /// Gets the Traffic page's rows. For tests.
    /// </summary>
    internal IReadOnlyList<TrafficRow> TrafficRows => _trafficRows;

    /// <summary>
    /// Gets the Job log page's rows. For tests.
    /// </summary>
    internal IReadOnlyList<JobLogRow> JobRows => _jobRows;

    /// <summary>
    /// Start or stop recording the chosen printer's traffic, as the Record button does. For tests too.
    /// </summary>
    /// <param name="tab">
    /// The printer tab to record; null keeps the one chosen.
    /// </param>
    /// <param name="on">
    /// True to record.
    /// </param>
    internal void Record(TabSession? tab, bool on)
    {
        if (tab != null)
        {
            LoadTrafficPrinters();
            int index = _trafficTabs.IndexOf(tab);
            this.FindControl<ComboBox>("TrafficPrinterCombo")!.SelectedIndex = index;
            _trafficTab = tab;
        }

        this.FindControl<ToggleButton>("RecordButton")!.IsChecked = on;
        if (on) StartRecording();
        else StopRecording();
    }

    /// <summary>
    /// Read every printer's job log again, newest first. For tests too.
    /// </summary>
    internal void LoadJobLog()
    {
        _jobRows.Clear();
        if (_owner == null) return;
        var folders = new List<string>();
        for (int i = 0; i < _rows.Count; i++)
        {
            AddFolder(folders, PrinterJobLog.FolderFor(_rows[i].Config.PrinterFolder));
        }

        List<TabSession> tabs = _owner.PrinterTabs();
        for (int i = 0; i < tabs.Count; i++)
        {
            AddFolder(folders, PrinterJobLog.FolderFor(tabs[i].LastConnectionParameters?.PrinterFolder));
        }

        var all = new List<JobLogRow>();
        for (int f = 0; f < folders.Count; f++)
        {
            List<PrinterJobLogLine> lines;
            try
            {
                lines = PrinterJobLog.Read(folders[f]);
            }
            catch (System.IO.IOException ex)
            {
                SetStatusText("Job log in " + folders[f] + " could not be read: " + ex.Message);
                continue;
            }

            for (int i = 0; i < lines.Count; i++) all.Add(new JobLogRow(lines[i]));
        }

        all.Sort((a, b) => b.Time.CompareTo(a.Time));
        for (int i = 0; i < all.Count; i++) _jobRows.Add(all[i]);
        this.FindControl<TextBlock>("JobsEmpty")!.IsVisible = _jobRows.Count == 0;
        this.FindControl<TextBlock>("JobCountText")!.Text = _jobRows.Count == 1 ? "1 job" : _jobRows.Count + " jobs";
    }

    private static void AddFolder(List<string> folders, string folder)
    {
        for (int i = 0; i < folders.Count; i++)
        {
            if (string.Equals(folders[i], folder, StringComparison.OrdinalIgnoreCase)) return;
        }

        folders.Add(folder);
    }

    private void LoadTrafficPrinters()
    {
        if (_owner == null) return;
        ComboBox combo = this.FindControl<ComboBox>("TrafficPrinterCombo")!;
        _trafficTabs.Clear();
        _trafficTabs.AddRange(_owner.PrinterTabs());
        var names = new List<string>(_trafficTabs.Count);
        for (int i = 0; i < _trafficTabs.Count; i++) names.Add(_trafficTabs[i].Title);
        // Replacing the list empties the selection for a moment; that must not count as the user
        // choosing no printer, or the chosen printer and its recorded traffic would be dropped.
        TabSession? keep = _trafficTab;
        _reloadingTrafficPrinters = true;
        combo.ItemsSource = names;
        _reloadingTrafficPrinters = false;
        int index = keep == null ? -1 : _trafficTabs.IndexOf(keep);
        if (index < 0 && _trafficTabs.Count > 0 && keep == null) index = 0;
        combo.SelectedIndex = index;
        ChooseTrafficPrinter(index);
        UpdateTrafficButtons();
    }

    private void ChooseTrafficPrinter(int index)
    {
        if (_reloadingTrafficPrinters) return;
        TabSession? chosen = index >= 0 && index < _trafficTabs.Count ? _trafficTabs[index] : null;
        if (ReferenceEquals(chosen, _trafficTab)) return;
        _trafficTab = chosen;
        _trafficRows.Clear();
        UpdateTrafficButtons();
    }

    private void StartRecording()
    {
        if (_recording || _trafficTab == null) return;
        _recording = true;
        _tracerWasEnabled = ProtocolTracer.Enabled;
        ProtocolTracer.Enabled = true;
        ProtocolTracer.TraceAdded += OnTraceAdded;
        SetStatusText("Recording the traffic of " + _trafficTab.Title);
        UpdateTrafficButtons();
    }

    private void StopRecording()
    {
        if (!_recording) return;
        _recording = false;
        ProtocolTracer.TraceAdded -= OnTraceAdded;
        ProtocolTracer.Enabled = _tracerWasEnabled;
        SetStatusText("Recording stopped: " + _trafficRows.Count + " entries kept");
        UpdateTrafficButtons();
    }

    // On the session thread (the tracer raises it where the bytes are traced): only the chosen
    // printer's entries are kept, posted to the window's thread.
    private void OnTraceAdded(ProtocolTraceEntry entry)
    {
        TabSession? tab = _trafficTab;
        if (tab == null || entry.SessionId != tab.Session.ProtocolTrace.SessionId) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_recording) return;
            if (_trafficRows.Count >= MaxTrafficRows) _trafficRows.RemoveAt(0);
            _trafficRows.Add(new TrafficRow(entry));
            UpdateTrafficButtons();
        });
    }

    private void UpdateTrafficButtons()
    {
        this.FindControl<Button>("ClearTrafficButton")!.IsEnabled = _trafficRows.Count > 0;
        this.FindControl<Button>("SaveTrafficButton")!.IsEnabled = _trafficRows.Count > 0 && _trafficTab != null;
        this.FindControl<ToggleButton>("RecordButton")!.IsEnabled = _trafficTab != null;
        this.FindControl<TextBlock>("TrafficEmpty")!.IsVisible = _trafficRows.Count == 0;
        this.FindControl<TextBlock>("TrafficCountText")!.Text = (_recording ? "recording, " : string.Empty)
            + (_trafficRows.Count == 1 ? "1 entry" : _trafficRows.Count + " entries")
            + (_trafficRows.Count >= MaxTrafficRows ? " (the newest " + MaxTrafficRows + " are kept)" : string.Empty);
    }

    private void OnRecordChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton button) return;
        if (button.IsChecked == true) StartRecording();
        else StopRecording();
    }

    private void OnClearTrafficClick(object? sender, RoutedEventArgs e)
    {
        _trafficRows.Clear();
        UpdateTrafficButtons();
    }

    /// <summary>
    /// Write the recorded traffic to a text file in the printer's folder, as Save does. For tests too.
    /// </summary>
    /// <returns>
    /// The file written, or null when there was nothing to write or it failed (the status line says why).
    /// </returns>
    internal string? SaveTraffic()
    {
        if (_trafficTab == null || _trafficRows.Count == 0) return null;
        string folder = PrinterJobLog.FolderFor(_trafficTab.LastConnectionParameters?.PrinterFolder);
        string name = "traffic-" + PrintJobFiles.SafeSource(_trafficTab.Title) + "-"
            + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".txt";
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < _trafficRows.Count; i++) sb.Append(_trafficRows[i].Entry.Format(includeHex: true)).Append('\n');
        try
        {
            System.IO.Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, name);
            System.IO.File.WriteAllText(path, sb.ToString());
            SetStatusText("Traffic saved to " + path);
            return path;
        }
        catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
        {
            SetStatusText("Traffic not saved: " + ex.Message);
            return null;
        }
    }

    private void OnSaveTrafficClick(object? sender, RoutedEventArgs e) => SaveTraffic();

    private void OnRefreshJobsClick(object? sender, RoutedEventArgs e) => LoadJobLog();
}
