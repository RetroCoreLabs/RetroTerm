//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Threading;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The printers that connect out (Ronny, 13 December 2026): every saved printer that is switched
/// on in the printer setup is opened in its own tab when RetroTerm starts, and connected again
/// when the host drops it or the connect fails. Its status is kept on <see cref="Printers"/>, which
/// the printer setup and the Printers window show.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// How long a printer that is on waits before it tries again after a failed connect or a host
    /// that dropped it: 5 seconds, a chosen value.
    /// </summary>
    internal static readonly TimeSpan PrinterRetryDelay = TimeSpan.FromSeconds(5);

    // The printer tab of each printer connection id, while it has one.
    private readonly Dictionary<string, TabSession> _printerTabs = new Dictionary<string, TabSession>(StringComparer.Ordinal);

    // Printers waiting to try again, by connection id. Cleared by RetryPrintersNow.
    private readonly HashSet<string> _printersToRetry = new HashSet<string>(StringComparer.Ordinal);

    private DispatcherTimer? _printerRetryTimer;

    /// <summary>
    /// Gets the printer list and the live status of each printer.
    /// </summary>
    internal PrinterConnections Printers { get; } = new PrinterConnections();

    /// <summary>
    /// Switch a printer on or off and save it. On opens and connects it now; off disconnects it
    /// and closes its tab. UI thread.
    /// </summary>
    /// <param name="config">
    /// The saved printer.
    /// </param>
    /// <param name="on">
    /// True for on.
    /// </param>
    /// <returns>
    /// When the change is saved and, for on, the first connect has been tried.
    /// </returns>
    internal async Task SetPrinterOnAsync(HostConfiguration config, bool on)
    {
        if (config == null) throw new ArgumentNullException(nameof(config));
        config.PrinterEnabled = on;
        await SavePrinterAsync(config, owner => owner.PrinterEnabled = on);
        _printersToRetry.Remove(config.Id);
        if (on)
        {
            await StartPrinterAsync(config);
        }
        else
        {
            await StopPrinterAsync(config.Id);
            Printers.SetStatus(config.Id, new PrinterStatus(PrinterState.Off, string.Empty));
        }
    }

    /// <summary>
    /// Change a printer's host address and port and save it. A printer that is on is connected
    /// again at the new address. UI thread.
    /// </summary>
    /// <param name="config">
    /// The saved printer.
    /// </param>
    /// <param name="host">
    /// The host name or address.
    /// </param>
    /// <param name="port">
    /// The TCP port, 1 to 65535.
    /// </param>
    /// <returns>
    /// When it is saved and, for a printer that is on, the reconnect has been tried.
    /// </returns>
    internal async Task SetPrinterAddressAsync(HostConfiguration config, string host, int port)
    {
        if (config == null) throw new ArgumentNullException(nameof(config));
        if (string.IsNullOrWhiteSpace(host)) throw new ArgumentException("the host address is empty", nameof(host));
        if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port), port, "a TCP port is 1 to 65535");
        config.Host = host.Trim();
        config.Port = port;
        await SavePrinterAsync(config, owner =>
        {
            owner.LinePrinterPort = port;

            // The 3270's own host is stored as nothing, so the printer follows it if it changes.
            owner.LinePrinterHost = string.Equals(config.Host, owner.Host, StringComparison.OrdinalIgnoreCase) ? null : config.Host;
        });
        if (PrinterConnections.IsOn(config))
        {
            await StopPrinterAsync(config.Id);
            await StartPrinterAsync(config);
        }
    }

    /// <summary>
    /// Try every printer that is waiting to try again, now. The retry timer calls this; so do tests.
    /// </summary>
    /// <returns>
    /// When every retry has been tried.
    /// </returns>
    internal async Task RetryPrintersNowAsync()
    {
        if (_printersToRetry.Count == 0) return;
        var ids = new string[_printersToRetry.Count];
        _printersToRetry.CopyTo(ids);
        _printersToRetry.Clear();
        IReadOnlyList<HostConfiguration> all = PrinterConnections.Printers(_configManager.Configurations);
        for (int i = 0; i < ids.Length; i++)
        {
            for (int c = 0; c < all.Count; c++)
            {
                if (all[c].Id == ids[i] && PrinterConnections.IsOn(all[c]))
                {
                    await StartPrinterAsync(all[c]);
                }
            }
        }
    }

    /// <summary>
    /// Every printer job logged, newest first, from the job log (print-jobs.log) in each folder a
    /// saved printer or an open printer tab prints to. The Printers window's Job log page and
    /// ui.printers.jobs both read it here.
    /// </summary>
    /// <param name="problems">
    /// Gets one line for each folder whose log could not be read.
    /// </param>
    /// <returns>
    /// The jobs.
    /// </returns>
    internal List<RetroTerm.Core.Terminal.Printing.PrinterJobLogLine> ReadPrinterJobLog(List<string> problems)
    {
        var folders = new List<string>();
        List<HostConfiguration> printers = PrinterConnections.Printers(_configManager.Configurations);
        for (int i = 0; i < printers.Count; i++)
        {
            AddJobLogFolder(folders, RetroTerm.Core.Terminal.Printing.PrinterJobLog.FolderFor(printers[i].PrinterFolder));
        }

        List<TabSession> tabs = PrinterTabs();
        for (int i = 0; i < tabs.Count; i++)
        {
            AddJobLogFolder(folders, RetroTerm.Core.Terminal.Printing.PrinterJobLog.FolderFor(tabs[i].LastConnectionParameters?.PrinterFolder));
        }

        var all = new List<RetroTerm.Core.Terminal.Printing.PrinterJobLogLine>();
        for (int f = 0; f < folders.Count; f++)
        {
            try
            {
                all.AddRange(RetroTerm.Core.Terminal.Printing.PrinterJobLog.Read(folders[f]));
            }
            catch (System.IO.IOException ex)
            {
                problems.Add("Job log in " + folders[f] + " could not be read: " + ex.Message);
            }
        }

        all.Sort((a, b) => b.Job.LocalTime.CompareTo(a.Job.LocalTime));
        return all;
    }

    private static void AddJobLogFolder(List<string> folders, string folder)
    {
        for (int i = 0; i < folders.Count; i++)
        {
            if (string.Equals(folders[i], folder, StringComparison.OrdinalIgnoreCase)) return;
        }

        folders.Add(folder);
    }

    /// <summary>
    /// The saved printer connection with this name, for ui.printers.switch and ui.printers.address.
    /// Case is ignored, as a person typing it would expect.
    /// </summary>
    /// <param name="name">
    /// The connection's name.
    /// </param>
    /// <param name="error">
    /// Why there is none, naming the printers there are; null when found.
    /// </param>
    /// <returns>
    /// The printer, or null.
    /// </returns>
    internal HostConfiguration? PrinterNamed(string name, out string? error)
    {
        List<HostConfiguration> printers = PrinterConnections.Printers(_configManager.Configurations);
        var names = new System.Text.StringBuilder();
        for (int i = 0; i < printers.Count; i++)
        {
            if (string.Equals(printers[i].Name, name?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                error = null;
                return printers[i];
            }

            if (names.Length > 0) names.Append(", ");
            names.Append(printers[i].Name);
        }

        error = printers.Count == 0
            ? "there is no printer " + name + "; no printer connections are saved"
            : "there is no printer " + name + "; there are " + names;
        return null;
    }

    /// <summary>
    /// Gets the printer tab of a connection id, or null. For tests.
    /// </summary>
    /// <param name="id">
    /// The connection id.
    /// </param>
    /// <returns>
    /// The tab, or null.
    /// </returns>
    internal TabSession? PrinterTabOf(string id) => _printerTabs.TryGetValue(id, out TabSession? tab) ? tab : null;

    /// <summary>
    /// Gets whether a printer waits to try again. For tests.
    /// </summary>
    /// <param name="id">
    /// The connection id.
    /// </param>
    /// <returns>
    /// True when it waits.
    /// </returns>
    internal bool PrinterWaitsToRetry(string id) => _printersToRetry.Contains(id);

    // At start, once the saved connections are loaded: open every printer that is on.
    private async void StartPrintersThatAreOn()
    {
        IReadOnlyList<HostConfiguration> all = PrinterConnections.Printers(_configManager.Configurations);
        var on = new List<HostConfiguration>();
        _printersReadAtStart = true;
        for (int i = 0; i < all.Count; i++)
        {
            _printerSettingsInUse[all[i].Id] = SettingsOf(all[i]);
            if (PrinterConnections.IsOn(all[i])) on.Add(all[i]);
        }

        for (int i = 0; i < on.Count; i++)
        {
            await StartPrinterAsync(on[i]);
        }
    }

    // The settings each printer was last opened or left with, by connection id, so a saved change
    // (Manage Connections, CONNSAVE, CONNDEL) is told from a save that changed nothing about it.
    private readonly Dictionary<string, string> _printerSettingsInUse = new Dictionary<string, string>(StringComparer.Ordinal);

    private bool _printersReadAtStart;

    /// <summary>
    /// Gets a value indicating whether the start-up pass over the saved printers has begun. For tests.
    /// </summary>
    internal bool PrintersReadAtStartForTesting => _printersReadAtStart;

    /// <summary>
    /// Gets the saved connections this window uses. For tests.
    /// </summary>
    internal ConfigurationManager ConfigurationsForTesting => _configManager;

    // Everything about a printer that its open tab depends on, as one text to compare.
    private static string SettingsOf(HostConfiguration printer)
        => string.Join("\n", new object?[]
        {
            PrinterConnections.IsOn(printer), printer.Host, printer.Port, printer.PrinterOutput, printer.PrinterFolder,
            printer.PrinterDeletePdf, printer.PrintAction, printer.PrinterQuietSeconds, printer.PrinterLinesPerPage,
            printer.PrinterTractorPaper, printer.PrinterTractorColour,
        });

    // Save a change to a printer: into the 3270 connection when it is that connection's line
    // printer, else into the printer's own saved connection. Remembered first, so the change
    // notice of this save does not open or close the printer a second time.
    private async Task SavePrinterAsync(HostConfiguration printer, Action<HostConfiguration> changeOwner)
    {
        _printerSettingsInUse[printer.Id] = SettingsOf(printer);
        HostConfiguration? owner = PrinterConnections.OwnerOf(printer, _configManager.Configurations);
        if (owner != null) changeOwner(owner);
        await _configManager.UpdateAsync(owner ?? printer);
    }

    /// <summary>
    /// Follow the saved connections after any of them changed: a printer switched on there is
    /// opened, one switched off or deleted is closed, and one with other settings is opened again
    /// with them. UI thread; the manager's change notice calls it, and so do tests.
    /// </summary>
    /// <returns>
    /// When every changed printer has been opened or closed.
    /// </returns>
    internal async Task FollowSavedPrintersAsync()
    {
        // Before the start-up pass the saved connections are still being read; it opens them.
        if (!_printersReadAtStart) return;

        List<HostConfiguration> all = PrinterConnections.Printers(_configManager.Configurations);
        var changed = new List<HostConfiguration>();
        var gone = new List<string>(_printerSettingsInUse.Keys);
        for (int i = 0; i < all.Count; i++)
        {
            gone.Remove(all[i].Id);
            string now = SettingsOf(all[i]);
            if (_printerSettingsInUse.TryGetValue(all[i].Id, out string? before) && before == now) continue;
            _printerSettingsInUse[all[i].Id] = now;
            changed.Add(all[i]);
        }

        for (int i = 0; i < gone.Count; i++)
        {
            _printerSettingsInUse.Remove(gone[i]);
            _printersToRetry.Remove(gone[i]);
            await StopPrinterAsync(gone[i]);
        }

        for (int i = 0; i < changed.Count; i++)
        {
            _printersToRetry.Remove(changed[i].Id);
            await StopPrinterAsync(changed[i].Id);
            if (PrinterConnections.IsOn(changed[i])) await StartPrinterAsync(changed[i]);
            else Printers.SetStatus(changed[i].Id, new PrinterStatus(PrinterState.Off, string.Empty));
        }
    }

    // Open (or reuse) the printer's tab and connect it. A failure is a status, then a retry.
    private async Task StartPrinterAsync(HostConfiguration config)
    {
        if (_printerTabs.TryGetValue(config.Id, out TabSession? existing) && existing.IsConnected)
        {
            Printers.SetStatus(config.Id, new PrinterStatus(PrinterState.Connected, config.Host + ":" + config.Port));
            return;
        }

        Printers.SetStatus(config.Id, new PrinterStatus(PrinterState.Trying, "connecting to " + config.Host + ":" + config.Port));
        ConnectionFactory.ConnectionParameters parameters = config.ToConnectionParameters();
        parameters.EmulatorType = ConnectionFactory.EmulatorTypeFor(parameters.Protocol, parameters.EmulatorType);
        TabSession tab = existing ?? CreateTab(parameters.EmulatorType, parameters.Width, parameters.Height);
        try
        {
            tab = await ConnectToHostCore(tab, parameters);
        }
        catch (Exception ex)
        {
            string reason = ex.InnerException != null ? ex.Message + " - " + ex.InnerException.Message : ex.Message;
            KeepPrinterTab(config.Id, tab);
            Printers.SetStatus(config.Id, new PrinterStatus(PrinterState.Failed, reason + "; trying again in " + PrinterRetryDelay.TotalSeconds + " s"));
            ScheduleRetry(config.Id);
            UpdateTabStatusDot(tab);
            return;
        }

        KeepPrinterTab(config.Id, tab);
        Printers.SetStatus(config.Id, new PrinterStatus(PrinterState.Connected, config.Host + ":" + config.Port));
        UpdateTabStatusDot(tab);
        UpdateStatusDisplay();
    }

    // Remember the tab and follow its connection: a drop by the host means try again; the tab
    // closed by hand means the printer stays down until it is switched off and on.
    private void KeepPrinterTab(string id, TabSession tab)
    {
        if (_printerTabs.TryGetValue(id, out TabSession? old) && ReferenceEquals(old, tab)) return;
        _printerTabs[id] = tab;
        tab.Session.ConnectionLost += reason => Dispatcher.UIThread.Post(() => OnPrinterLost(id, tab, reason));
        tab.Disposed += () =>
        {
            if (_printerTabs.TryGetValue(id, out TabSession? now) && ReferenceEquals(now, tab))
            {
                _printerTabs.Remove(id);
                _printersToRetry.Remove(id);
                HostConfiguration? config = FindConfig(id);
                if (config != null && PrinterConnections.IsOn(config))
                {
                    Printers.SetStatus(id, new PrinterStatus(PrinterState.Failed, "its tab was closed; switch it off and on to open it again"));
                }
            }
        };
    }

    private void OnPrinterLost(string id, TabSession tab, string reason)
    {
        if (!_printerTabs.TryGetValue(id, out TabSession? now) || !ReferenceEquals(now, tab)) return;
        HostConfiguration? config = FindConfig(id);
        if (config == null || !PrinterConnections.IsOn(config)) return;
        Printers.SetStatus(id, new PrinterStatus(PrinterState.Trying,
            "the host dropped it (" + reason + "); trying again in " + PrinterRetryDelay.TotalSeconds + " s"));
        ScheduleRetry(id);
    }

    private void ScheduleRetry(string id)
    {
        _printersToRetry.Add(id);
        if (_printerRetryTimer == null)
        {
            _printerRetryTimer = new DispatcherTimer { Interval = PrinterRetryDelay };
            _printerRetryTimer.Tick += async (_, _) =>
            {
                _printerRetryTimer!.Stop();
                await RetryPrintersNowAsync();
            };
        }

        if (!_printerRetryTimer.IsEnabled) _printerRetryTimer.Start();
    }

    private async Task StopPrinterAsync(string id)
    {
        if (!_printerTabs.TryGetValue(id, out TabSession? tab)) return;
        _printerTabs.Remove(id);
        if (tab.Session.IsConnected)
        {
            await tab.Session.DisconnectAsync();
        }

        CloseTab(tab);
    }

    private HostConfiguration? FindConfig(string id)
    {
        IReadOnlyList<HostConfiguration> all = PrinterConnections.Printers(_configManager.Configurations);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id == id) return all[i];
        }

        return null;
    }

    /// <summary>
    /// Gets the last Printers window opened. For tests.
    /// </summary>
    internal Views.PrintersWindow? LastPrintersWindowForTesting { get; private set; }

    private void OnPrintersClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => RunUiCommand("ui.tool.open", "tool", "printers");

    // What ui.tool.open tool=printers does. One Printers window: a second open brings it to the front.
    private void OpenPrinters()
    {
        ShowToolWindow("printers", () =>
        {
            var window = new Views.PrintersWindow(this, _configManager.Configurations);
            LastPrintersWindowForTesting = window;
            return window;
        });
    }

    /// <summary>
    /// The open printer tabs (any printer terminal, set up here or opened by hand), with their
    /// titles, for the Traffic page. UI thread.
    /// </summary>
    /// <returns>
    /// The tabs, in tab order.
    /// </returns>
    internal List<TabSession> PrinterTabs()
    {
        var tabs = new List<TabSession>();
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i].Session.Emulator is Core.Terminal.Printing.IPrinterTerminal) tabs.Add(_tabs[i]);
        }

        return tabs;
    }
}
