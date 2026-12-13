//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// One printer in the printer setup grid (View, Printers): the saved printer, the address being
/// edited, and its live status.
/// </summary>
public sealed class PrinterRow : INotifyPropertyChanged
{
    private string _host;
    private string _portText;
    private bool _isOn;
    private PrinterStatus _status;

    /// <summary>
    /// Initializes a new instance of the <see cref="PrinterRow"/> class.
    /// </summary>
    /// <param name="config">
    /// The saved printer.
    /// </param>
    /// <param name="status">
    /// Its status now.
    /// </param>
    public PrinterRow(HostConfiguration config, PrinterStatus status)
    {
        Config = config;
        _host = config.Host;
        _portText = config.Port.ToString(CultureInfo.InvariantCulture);
        _isOn = PrinterConnections.IsOn(config);
        _status = status;
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets the saved printer.
    /// </summary>
    public HostConfiguration Config { get; }

    /// <summary>
    /// Gets the printer's name.
    /// </summary>
    public string Name => Config.Name;

    /// <summary>
    /// Gets the kind of printer, in words.
    /// </summary>
    public string Kind => string.Equals(Config.EmulatorType, ConnectionFactory.Ibm3287, System.StringComparison.OrdinalIgnoreCase)
        ? "IBM 3287 (TN3270)"
        : "Line printer (TCP)";

    /// <summary>
    /// Gets or sets the host address as edited.
    /// </summary>
    public string Host
    {
        get => _host;
        set { if (_host != value) { _host = value ?? string.Empty; Changed(); Changed(nameof(IsEdited)); } }
    }

    /// <summary>
    /// Gets or sets the port as edited, as text.
    /// </summary>
    public string PortText
    {
        get => _portText;
        set { if (_portText != value) { _portText = value ?? string.Empty; Changed(); Changed(nameof(IsEdited)); } }
    }

    /// <summary>
    /// Gets a value indicating whether the address differs from the saved one.
    /// </summary>
    public bool IsEdited => !string.Equals(_host.Trim(), Config.Host, System.StringComparison.Ordinal)
        || _portText.Trim() != Config.Port.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets or sets a value indicating whether the printer is switched on (as shown).
    /// </summary>
    public bool IsOn
    {
        get => _isOn;
        set { if (_isOn != value) { _isOn = value; Changed(); } }
    }

    /// <summary>
    /// Gets or sets the live status.
    /// </summary>
    public PrinterStatus Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            Changed();
            Changed(nameof(StateText));
            Changed(nameof(Reason));
            Changed(nameof(IsOff));
            Changed(nameof(IsTrying));
            Changed(nameof(IsConnected));
            Changed(nameof(IsFailed));
        }
    }

    /// <summary>
    /// Gets the state in one word, for the badge.
    /// </summary>
    public string StateText => _status.State switch
    {
        PrinterState.Connected => "Connected",
        PrinterState.Trying => "Trying",
        PrinterState.Failed => "Failed",
        _ => "Off",
    };

    /// <summary>
    /// Gets why, in words.
    /// </summary>
    public string Reason => _status.Reason;

    /// <summary>Gets a value indicating whether the printer is off (badge class).</summary>
    public bool IsOff => _status.State == PrinterState.Off;

    /// <summary>Gets a value indicating whether it is trying (badge class).</summary>
    public bool IsTrying => _status.State == PrinterState.Trying;

    /// <summary>Gets a value indicating whether it is connected (badge class).</summary>
    public bool IsConnected => _status.State == PrinterState.Connected;

    /// <summary>Gets a value indicating whether it failed (badge class).</summary>
    public bool IsFailed => _status.State == PrinterState.Failed;

    /// <summary>
    /// Read the edited address.
    /// </summary>
    /// <param name="host">
    /// The host, trimmed.
    /// </param>
    /// <param name="port">
    /// The port.
    /// </param>
    /// <returns>
    /// Null when it is usable, else what is wrong.
    /// </returns>
    public string? ReadAddress(out string host, out int port)
    {
        host = _host.Trim();
        port = 0;
        if (host.Length == 0) return "the host address is empty";
        if (!int.TryParse(_portText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535)
            return "the port must be a number from 1 to 65535";
        return null;
    }

    /// <summary>
    /// Show the saved address again (after it was applied or thrown away).
    /// </summary>
    public void ResetAddress()
    {
        Host = Config.Host;
        PortText = Config.Port.ToString(CultureInfo.InvariantCulture);
    }

    private void Changed([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
