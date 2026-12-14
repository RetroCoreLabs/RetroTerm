//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// Where a printer connection stands.
/// </summary>
public enum PrinterState
{
    /// <summary>The printer is switched off in the printer setup: RetroTerm does not connect it.</summary>
    Off,

    /// <summary>RetroTerm is connecting, or waiting to connect again after the host dropped it.</summary>
    Trying,

    /// <summary>Connected to the host, ready for print jobs.</summary>
    Connected,

    /// <summary>The last try failed; the reason says why.</summary>
    Failed,
}

/// <summary>
/// The state of one printer connection, with the reason when it failed.
/// </summary>
public readonly struct PrinterStatus : IEquatable<PrinterStatus>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PrinterStatus"/> struct.
    /// </summary>
    /// <param name="state">
    /// The state.
    /// </param>
    /// <param name="reason">
    /// Why it failed or what it waits for, in plain words; empty when there is nothing to say.
    /// </param>
    public PrinterStatus(PrinterState state, string reason)
    {
        State = state;
        Reason = reason ?? string.Empty;
    }

    /// <summary>
    /// Gets the state.
    /// </summary>
    public PrinterState State { get; }

    /// <summary>
    /// Gets why it failed or what it waits for; empty when there is nothing to say.
    /// </summary>
    public string Reason { get; }

    /// <summary>
    /// Whether two statuses are the same.
    /// </summary>
    /// <param name="a">
    /// One.
    /// </param>
    /// <param name="b">
    /// The other.
    /// </param>
    /// <returns>
    /// True when state and reason match.
    /// </returns>
    public static bool operator ==(PrinterStatus a, PrinterStatus b) => a.Equals(b);

    /// <summary>
    /// Whether two statuses differ.
    /// </summary>
    /// <param name="a">
    /// One.
    /// </param>
    /// <param name="b">
    /// The other.
    /// </param>
    /// <returns>
    /// True when state or reason differ.
    /// </returns>
    public static bool operator !=(PrinterStatus a, PrinterStatus b) => !a.Equals(b);

    /// <inheritdoc/>
    public bool Equals(PrinterStatus other) => State == other.State && string.Equals(Reason, other.Reason, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PrinterStatus other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => ((int)State * 397) ^ StringComparer.Ordinal.GetHashCode(Reason ?? string.Empty);
}

/// <summary>
/// The printer setup (Ronny, 13 December 2026): which saved connections are printers that connect
/// out to a host - a line printer (Hercules or RetroCore System/370 1403/3211 on a TCP port) or an
/// IBM 3287 over TN3270 - whether each is switched on, and the live status of each.
/// </summary>
/// <remarks>
/// A printer that is on is opened when RetroTerm starts and connected again when the host drops
/// it; one that is off is left alone. The line printer is a setting of a saved TN3270 display
/// connection (Ronny, 14 December 2026); a line printer saved as a connection of its own before
/// that, or by CONNSAVE protocol=lineprinter, still works. The status board is written by the window that owns the
/// printer tabs and read by the printer setup and the Printers window, on any thread.
/// </remarks>
public sealed class PrinterConnections
{
    private readonly object _lock = new object();
    private readonly Dictionary<string, PrinterStatus> _status = new Dictionary<string, PrinterStatus>(StringComparer.Ordinal);

    /// <summary>
    /// Raised when a printer's status changes, with the connection id. On the thread that set it.
    /// </summary>
    public event Action<string>? StatusChanged;

    /// <summary>
    /// Whether a saved connection is a printer that connects out.
    /// </summary>
    /// <param name="configuration">
    /// The saved connection.
    /// </param>
    /// <returns>
    /// True for a line printer, or a TN3270 connection whose terminal is the IBM 3287.
    /// </returns>
    public static bool IsPrinter(HostConfiguration configuration)
    {
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));
        if (!Enum.TryParse(configuration.Protocol, true, out ConnectionFactory.ProtocolType protocol))
        {
            return false;
        }

        if (protocol == ConnectionFactory.ProtocolType.LinePrinter)
        {
            return true;
        }

        return protocol == ConnectionFactory.ProtocolType.TN3270
            && string.Equals(configuration.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase);
    }

    // Between a 3270 connection's id and the rest of its line printer's id.
    private const string LinePrinterIdEnding = "/1403";

    /// <summary>
    /// Whether a saved connection is one that can have a line printer of its own: a TN3270 display
    /// (not the 3287, which is a printer itself).
    /// </summary>
    /// <param name="protocol">
    /// The protocol, as stored.
    /// </param>
    /// <param name="terminal">
    /// The terminal, as stored.
    /// </param>
    /// <returns>
    /// True for a TN3270 display.
    /// </returns>
    public static bool CanHaveLinePrinter(string? protocol, string? terminal)
        => string.Equals(protocol, ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.TN3270), StringComparison.OrdinalIgnoreCase)
            && !string.Equals(terminal, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The IBM 1403 line printer of a saved TN3270 display connection, as a printer connection
    /// the printer setup can open: the port and host set on the 3270 connection, and its Printer
    /// tab settings.
    /// </summary>
    /// <param name="owner">
    /// The saved 3270 connection.
    /// </param>
    /// <returns>
    /// The printer, or null when the connection has none. It is made new on each call and is not
    /// itself saved: a change goes into the owner (<see cref="OwnerOf"/>).
    /// </returns>
    public static HostConfiguration? LinePrinterOf(HostConfiguration owner)
    {
        if (owner == null) throw new ArgumentNullException(nameof(owner));
        if (owner.LinePrinterPort is not int port || !CanHaveLinePrinter(owner.Protocol, owner.EmulatorType))
        {
            return null;
        }

        var (width, height) = EmulatorFactory.GetRecommendedSize(ConnectionFactory.LinePrinterTerminal);
        return new HostConfiguration
        {
            Id = owner.Id + LinePrinterIdEnding,
            Name = owner.Name + " 1403",
            Protocol = ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.LinePrinter),
            EmulatorType = ConnectionFactory.LinePrinterTerminal,
            Width = width,
            Height = height,
            Host = string.IsNullOrWhiteSpace(owner.LinePrinterHost) ? owner.Host : owner.LinePrinterHost!.Trim(),
            Port = port,
            PrinterEnabled = owner.PrinterEnabled,
            PrinterOutput = owner.PrinterOutput,
            PrinterFolder = owner.PrinterFolder,
            PrinterDeletePdf = owner.PrinterDeletePdf,
            PrintAction = owner.PrintAction,
            PrinterQuietSeconds = owner.PrinterQuietSeconds,
            PrinterLinesPerPage = owner.PrinterLinesPerPage,
            PrinterTractorPaper = owner.PrinterTractorPaper,
            PrinterTractorColour = owner.PrinterTractorColour,
        };
    }

    /// <summary>
    /// The saved 3270 connection a line printer belongs to.
    /// </summary>
    /// <param name="printer">
    /// The printer, as <see cref="Printers"/> gave it.
    /// </param>
    /// <param name="configurations">
    /// Every saved connection.
    /// </param>
    /// <returns>
    /// The 3270 connection, or null when the printer is a saved connection of its own.
    /// </returns>
    public static HostConfiguration? OwnerOf(HostConfiguration printer, IReadOnlyList<HostConfiguration> configurations)
    {
        if (printer == null) throw new ArgumentNullException(nameof(printer));
        if (configurations == null) throw new ArgumentNullException(nameof(configurations));
        for (int i = 0; i < configurations.Count; i++)
        {
            if (string.Equals(printer.Id, configurations[i].Id + LinePrinterIdEnding, StringComparison.Ordinal))
            {
                return configurations[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a printer is switched on. A printer saved before the setting existed is off, so
    /// nothing starts connecting on its own after an update.
    /// </summary>
    /// <param name="configuration">
    /// The saved connection.
    /// </param>
    /// <returns>
    /// True when it is a printer and switched on.
    /// </returns>
    public static bool IsOn(HostConfiguration configuration)
        => IsPrinter(configuration) && configuration.PrinterEnabled == true;

    /// <summary>
    /// The printers among the saved connections, in their saved order: the saved printers and the
    /// line printer of each 3270 connection that has one.
    /// </summary>
    /// <param name="configurations">
    /// Every saved connection.
    /// </param>
    /// <returns>
    /// The printers.
    /// </returns>
    public static List<HostConfiguration> Printers(IReadOnlyList<HostConfiguration> configurations)
    {
        if (configurations == null) throw new ArgumentNullException(nameof(configurations));
        var printers = new List<HostConfiguration>();
        for (int i = 0; i < configurations.Count; i++)
        {
            if (IsPrinter(configurations[i]))
            {
                printers.Add(configurations[i]);
                continue;
            }

            HostConfiguration? linePrinter = LinePrinterOf(configurations[i]);
            if (linePrinter != null)
            {
                printers.Add(linePrinter);
            }
        }

        return printers;
    }

    /// <summary>
    /// The status of a printer. One with no status set is off when switched off, else trying.
    /// </summary>
    /// <param name="configuration">
    /// The printer.
    /// </param>
    /// <returns>
    /// Its status.
    /// </returns>
    public PrinterStatus StatusOf(HostConfiguration configuration)
    {
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));
        lock (_lock)
        {
            if (_status.TryGetValue(configuration.Id, out PrinterStatus status))
            {
                return status;
            }
        }

        return IsOn(configuration)
            ? new PrinterStatus(PrinterState.Trying, "not connected yet")
            : new PrinterStatus(PrinterState.Off, string.Empty);
    }

    /// <summary>
    /// Set a printer's status. Any thread.
    /// </summary>
    /// <param name="id">
    /// The connection id.
    /// </param>
    /// <param name="status">
    /// The new status.
    /// </param>
    public void SetStatus(string id, PrinterStatus status)
    {
        if (id == null) throw new ArgumentNullException(nameof(id));
        lock (_lock)
        {
            if (_status.TryGetValue(id, out PrinterStatus old) && old == status)
            {
                return;
            }

            _status[id] = status;
        }

        StatusChanged?.Invoke(id);
    }
}
