//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Helpers;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// Asks for a protocol, what that protocol needs and an emulator, and connects.
/// </summary>
/// <remarks>
/// <para><b>What this replaced, and why</b></para>
/// Until 25 August 2026 Quick Connect showed a search box over the SAVED connections. That is what
/// Manage Connections is for, so the one thing the window was named after - reaching something that
/// is not saved, quickly - was the one thing it could not do. Ronny's words: "it should be a ui
/// where it asks for what to connect to, protocol, emulator and then connect. no load/save".
/// <para><b>Nothing is saved and nothing is loaded</b></para>
/// No configuration manager is touched. The only thing that outlives the dialog is what was typed
/// last, kept in memory so a second connection to the same machine is one keypress - and that dies
/// with the process.
/// <para><b>The protocol is first and decides the rest</b></para>
/// Ronny, 14 December 2026. Telnet, SSH and TN3270 ask for a host and a port (the port follows the
/// protocol until somebody types over it), SSH for a user name and password too. Serial offers the
/// ports this computer has and the line settings. The gateway and the OPCOM simulator ask for
/// nothing.
/// <para><b>No line printer here</b></para>
/// An IBM 1403 line printer is a setting of a saved TN3270 connection (Manage Connections, Printer
/// tab), never something to connect to on its own from this window (Ronny, 14 December 2026).
/// </remarks>
public partial class QuickConnectWindow : Window
{
    /// <summary>
    /// The protocols offered, in the order they are offered.
    /// </summary>
    /// <remarks>
    /// Written out rather than taken from the enum so the ORDER is a decision. Telnet first because
    /// it is what nearly every machine on Ronny's bench speaks; the simulator last because it takes
    /// no address at all.
    /// </remarks>
    private static readonly ConnectionFactory.ProtocolType[] Protocols =
    {
        ConnectionFactory.ProtocolType.Telnet,
        ConnectionFactory.ProtocolType.SSH,
        ConnectionFactory.ProtocolType.Serial,
        ConnectionFactory.ProtocolType.TN3270,
        ConnectionFactory.ProtocolType.Gateway,
        ConnectionFactory.ProtocolType.OpcomSimulator,
    };

    /// <summary>
    /// What was typed the last time this dialog was used, for the rest of this session.
    /// </summary>
    /// <remarks>
    /// NOT saved to disk, and deliberately so - Ronny asked for no load and no save. This is only
    /// so that reconnecting to the machine you just left does not mean typing it again. The
    /// password is not among these: keeping one in memory for the life of the process, for a dialog
    /// that never asked to hold it, is not a trade worth making for a keystroke.
    /// </remarks>
    private static string _lastHost = string.Empty;

    private static ConnectionFactory.ProtocolType _lastProtocol = ConnectionFactory.ProtocolType.Telnet;

    private static string _lastEmulator = string.Empty;

    private static string _lastUser = string.Empty;

    private static string _lastSerialPort = string.Empty;

    // The serial line settings used last, as positions in the lists below: 9600 8N1, no flow
    // control, to begin with (the defaults of ConnectionFactory.ConnectionParameters).
    private static readonly int[] DefaultLineSettings = { 4, 3, 0, 0, 0 };

    private static int[] _lastLineSettings = DefaultLineSettings;

    private static readonly string[] BaudRates = { "300", "1200", "2400", "4800", "9600", "19200", "38400", "57600", "115200" };

    private static readonly string[] DataBitChoices = { "5", "6", "7", "8" };

    // In the order of ConnectionParameters.ParityValue and HandshakeValue, so the position is the value.
    private static readonly string[] ParityChoices = { "None", "Odd", "Even", "Mark", "Space" };

    private static readonly string[] FlowControlChoices = { "None", "XOn/XOff", "RTS/CTS", "Both" };

    private static readonly string[] StopBitChoices = { "1", "1.5", "2" };

    // ConnectionParameters.StopBitsValue for each entry of StopBitChoices.
    private static readonly int[] StopBitValues = { 1, 3, 2 };

    /// <summary>
    /// True once the port has been typed in by hand, so changing protocol stops overwriting it.
    /// </summary>
    private bool _portEdited;

    /// <summary>
    /// True while the code is writing the port box, so its own change is not read as a person
    /// typing.
    /// </summary>
    private bool _settingPort;

    public QuickConnectWindow()
    {
        InitializeComponent();
        Build();
    }

    /// <summary>
    /// Kept so the call site does not have to change; nothing here reads the configuration.
    /// </summary>
    /// <param name="configManager">
    /// Ignored. Quick Connect neither loads nor saves.
    /// </param>
    /// <remarks>
    /// The saved connections belong to Manage Connections. Taking the manager and not using it
    /// would normally be worth deleting - it is kept only because removing it changes the call in
    /// MainWindow for no gain, and because the parameter name says plainly what it is not for.
    /// </remarks>
    public QuickConnectWindow(ConfigurationManager configManager)
        : this()
    {
        _ = configManager;
    }

    /// <summary>
    /// Fills the lists in, restores what was typed last, and wires the buttons.
    /// </summary>
    private void Build()
    {
        var hostBox = this.FindControl<TextBox>("HostBox");
        var protocolBox = this.FindControl<ComboBox>("ProtocolBox");
        var emulatorBox = this.FindControl<ComboBox>("EmulatorBox");
        var portBox = this.FindControl<TextBox>("PortBox");
        var userBox = this.FindControl<TextBox>("UserBox");
        var cancelBtn = this.FindControl<Button>("CancelBtn");
        var connectBtn = this.FindControl<Button>("ConnectBtn");

        // Protocols, by their own names.
        if (protocolBox != null)
        {
            var names = new string[Protocols.Length];
            for (int i = 0; i < Protocols.Length; i++)
            {
                names[i] = Protocols[i].ToString();
            }

            protocolBox.ItemsSource = names;
            protocolBox.SelectedIndex = IndexOfProtocol(_lastProtocol);
            protocolBox.SelectionChanged += (_, _) => OnProtocolChanged();
        }

        // Emulators, read from the factory rather than written out, so a new terminal appears here
        // the day it is added rather than the day somebody remembers this list exists.
        if (emulatorBox != null)
        {
            var emulators = EmulatorFactory.AvailableEmulators;
            emulatorBox.ItemsSource = emulators;

            int selected = 0;
            for (int i = 0; i < emulators.Length; i++)
            {
                if (string.Equals(emulators[i], _lastEmulator, StringComparison.OrdinalIgnoreCase))
                {
                    selected = i;
                    break;
                }
            }

            emulatorBox.SelectedIndex = selected;

            // The font box follows the emulator: the fonts it offers, its default selected.
            emulatorBox.SelectionChanged += (_, _) => RefreshFontBox();
        }

        if (hostBox != null)
        {
            hostBox.Text = _lastHost;

            // THE PROPERTY, not the TextChanged event. TextChanged does not fire when the text is
            // set from code, which is how the headless tests drive the form - so the Connect button
            // stayed grey with a perfectly good address in the box, and the port below stayed
            // "unedited" no matter what was put in it. Both were caught by the tests on the first
            // run. Watching the property is right in the app too: it cannot miss a change whatever
            // caused it.
            hostBox.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty) UpdateConnectEnabled();
            };
        }

        if (userBox != null) userBox.Text = _lastUser;

        FillSerialBoxes();

        if (portBox != null)
        {
            portBox.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty && !_settingPort) _portEdited = true;
            };
        }

        if (cancelBtn != null) cancelBtn.Click += (_, _) => Close(null);
        if (connectBtn != null) connectBtn.Click += (_, _) => OnConnect();

        OnProtocolChanged();

        // A 3278 model is not in the stream list above, so the box could not select it there;
        // OnProtocolChanged has now put the models in, and the remembered one goes back.
        if (emulatorBox != null && System.Array.IndexOf(ConnectionFactory.Ibm3270Displays, _lastEmulator) >= 0)
        {
            emulatorBox.SelectedItem = _lastEmulator;
        }

        RefreshFontBox();
        UpdateConnectEnabled();

        // ENTER CONNECTS FROM ANYWHERE, which is most of what "quick" means here. Handled on the
        // window rather than on each box so a field added later gets it for nothing.
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);

        Opened += (_, _) =>
        {
            if (SelectedProtocol() == ConnectionFactory.ProtocolType.Serial) this.FindControl<ComboBox>("SerialPortBox")?.Focus();
            else hostBox?.Focus();
        };
    }

    /// <summary>
    /// Enter connects, Escape closes.
    /// </summary>
    /// <param name="sender">
    /// Unused.
    /// </param>
    /// <param name="e">
    /// The key that was pressed.
    /// </param>
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // With a list open, Enter chooses the entry and Escape closes the list. Taking them here
        // would connect with the entry that was chosen before.
        for (int i = 0; i < ListBoxNames.Length; i++)
        {
            if (this.FindControl<ComboBox>(ListBoxNames[i])?.IsDropDownOpen == true) return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OnConnect();
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(null);
        }
    }

    // Every dropdown on the form.
    private static readonly string[] ListBoxNames =
    {
        "ProtocolBox", "SerialPortBox", "BaudBox", "DataBitsBox", "ParityBox", "StopBitsBox",
        "FlowControlBox", "EmulatorBox", "FontBox",
    };

    // The serial dropdowns that hold a line setting, in the order of _lastLineSettings.
    private static readonly string[] LineSettingBoxes = { "BaudBox", "DataBitsBox", "ParityBox", "StopBitsBox", "FlowControlBox" };

    /// <summary>
    /// Fills the serial dropdowns: the ports this computer has, and the line settings used last.
    /// </summary>
    private void FillSerialBoxes()
    {
        string[][] choices = { BaudRates, DataBitChoices, ParityChoices, StopBitChoices, FlowControlChoices };
        for (int i = 0; i < LineSettingBoxes.Length; i++)
        {
            var box = this.FindControl<ComboBox>(LineSettingBoxes[i]);
            if (box == null) continue;
            box.ItemsSource = choices[i];
            box.SelectedIndex = _lastLineSettings[i];
        }

        var refresh = this.FindControl<Button>("RefreshPortsBtn");
        if (refresh != null) refresh.Click += (_, _) => RefreshSerialPorts();
        var portList = this.FindControl<ComboBox>("SerialPortBox");
        if (portList != null) portList.SelectionChanged += (_, _) => UpdateConnectEnabled();
        RefreshSerialPorts();

        // A USB adapter plugged in or pulled out while this window is open shows up in the list
        // by itself (Ronny, 17 December 2026); before, only Refresh or a new window read it again.
        Action portsChanged = RefreshSerialPorts;
        SerialPortList.Changed += portsChanged;
        Closed += (_, _) => SerialPortList.Changed -= portsChanged;
    }

    /// <summary>
    /// Reads the serial ports again. Keeps the chosen port, else the one used last, else the first.
    /// </summary>
    private void RefreshSerialPorts()
    {
        var box = this.FindControl<ComboBox>("SerialPortBox");
        if (box == null) return;

        string wanted = box.SelectedItem as string ?? _lastSerialPort;
        string[] ports = SerialPortList.Read(out string? problem);
        box.ItemsSource = ports;
        int index = Array.IndexOf(ports, wanted);
        box.SelectedIndex = index >= 0 ? index : ports.Length > 0 ? 0 : -1;
        ShowError(problem);
        UpdateConnectEnabled();
    }

    /// <summary>
    /// Where a protocol sits in the list.
    /// </summary>
    /// <param name="protocol">
    /// The protocol to find.
    /// </param>
    /// <returns>
    /// Its index, or 0 when it is not offered.
    /// </returns>
    private static int IndexOfProtocol(ConnectionFactory.ProtocolType protocol)
    {
        for (int i = 0; i < Protocols.Length; i++)
        {
            if (Protocols[i] == protocol) return i;
        }

        return 0;
    }

    /// <summary>
    /// The protocol currently chosen.
    /// </summary>
    /// <returns>
    /// The protocol.
    /// </returns>
    private ConnectionFactory.ProtocolType SelectedProtocol()
    {
        var protocolBox = this.FindControl<ComboBox>("ProtocolBox");
        int index = protocolBox?.SelectedIndex ?? 0;
        if (index < 0 || index >= Protocols.Length) return ConnectionFactory.ProtocolType.Telnet;
        return Protocols[index];
    }

    // The protocol's terminal rule, and the choice made before TN3270 (Core, shared).
    private readonly TerminalChoiceTracker _terminalChoice = new();

    /// <summary>
    /// Reshapes the form for the protocol that was picked.
    /// </summary>
    /// <remarks>
    /// A serial line has a port NAME and no host or number, so it gets the list of ports and the
    /// line settings instead of the address. SSH gains the two fields it cannot start without. The
    /// gateway and the simulator have no address, and a line of text says what they do instead.
    /// </remarks>
    private void OnProtocolChanged()
    {
        ConnectionFactory.ProtocolType protocol = SelectedProtocol();

        var networkPanel = this.FindControl<Grid>("NetworkPanel");
        var serialPanel = this.FindControl<Grid>("SerialPanel");
        var noAddress = this.FindControl<TextBlock>("NoAddressText");
        var credentials = this.FindControl<Grid>("CredentialsPanel");
        var portBox = this.FindControl<TextBox>("PortBox");

        bool serial = protocol == ConnectionFactory.ProtocolType.Serial;

        string? noAddressWords = protocol switch
        {
            ConnectionFactory.ProtocolType.Gateway =>
                "No address needed. The emulator connects to RetroTerm's gateway (Preferences, Gateway), and you choose one of its terminals in the new tab.",
            ConnectionFactory.ProtocolType.OpcomSimulator =>
                "No address needed. This is the ND-100 OPCOM simulator built into RetroTerm.",
            _ => null,
        };

        if (networkPanel != null) networkPanel.IsVisible = !serial && noAddressWords == null;
        if (serialPanel != null) serialPanel.IsVisible = serial;
        if (noAddress != null)
        {
            noAddress.Text = noAddressWords ?? string.Empty;
            noAddress.IsVisible = noAddressWords != null;
        }

        // What was wrong with the last protocol's fields says nothing about this one's. Serial
        // reads its ports again, so one plugged in since the window opened is listed.
        ShowError(null);
        if (serial) RefreshSerialPorts();
        if (credentials != null) credentials.IsVisible = protocol == ConnectionFactory.ProtocolType.SSH;

        // The terminal box follows the protocol: TN3270 offers the IBM 3278 models, and leaving it
        // puts the earlier choice back. One rule, shared with Manage Connections.
        var emulatorChoice = this.FindControl<ComboBox>("EmulatorBox");
        if (emulatorChoice != null)
        {
            TerminalChoiceBox.Apply(emulatorChoice, _terminalChoice, protocol);
        }

        // The port follows the protocol only while nobody has typed one. Overwriting a number
        // somebody chose, because they then changed a dropdown, is the kind of helpfulness that
        // makes a form untrustworthy.
        if (portBox != null && !_portEdited)
        {
            _settingPort = true;
            portBox.Text = ConnectionFactory.DefaultPortFor(protocol).ToString();
            _settingPort = false;
        }

        UpdateConnectEnabled();
    }

    /// <summary>
    /// Fills the font box with the fonts the chosen emulator offers (TerminalFontChoices, the
    /// rule every surface uses) and selects its default. A new connection, so always the default.
    /// </summary>
    private void RefreshFontBox()
    {
        var fontBox = this.FindControl<ComboBox>("FontBox");
        var emulatorBox = this.FindControl<ComboBox>("EmulatorBox");
        if (fontBox == null) return;
        string emulator = ConnectionFactory.EmulatorTypeFor(SelectedProtocol(), emulatorBox?.SelectedItem as string);
        // Listed, not Offered: the installed monospaced fonts and the loaded font files too, the
        // same list as the connection window and the View, Font menu.
        string[] offered = TerminalFontChoices.Listed(emulator);
        fontBox.ItemsSource = offered;
        fontBox.SelectedIndex = 0;
        fontBox.IsEnabled = offered.Length > 1;
    }

    /// <summary>
    /// Greys the Connect button out until there is something to connect to.
    /// </summary>
    private void UpdateConnectEnabled()
    {
        var hostBox = this.FindControl<TextBox>("HostBox");
        var connectBtn = this.FindControl<Button>("ConnectBtn");
        if (connectBtn == null) return;

        connectBtn.IsEnabled = SelectedProtocol() switch
        {
            // The simulator is a program, not a machine, and the gateway's emulator connects to us:
            // neither needs an address.
            ConnectionFactory.ProtocolType.OpcomSimulator => true,
            ConnectionFactory.ProtocolType.Gateway => true,
            ConnectionFactory.ProtocolType.Serial => this.FindControl<ComboBox>("SerialPortBox")?.SelectedItem != null,
            _ => !string.IsNullOrWhiteSpace(hostBox?.Text),
        };
    }

    /// <summary>
    /// Shows why the dialog will not connect yet.
    /// </summary>
    /// <param name="message">
    /// What is wrong, or null to clear it.
    /// </param>
    private void ShowError(string? message)
    {
        var errorText = this.FindControl<TextBlock>("ErrorText");
        if (errorText == null) return;

        errorText.Text = message ?? string.Empty;
        errorText.IsVisible = !string.IsNullOrEmpty(message);
    }

    /// <summary>
    /// Builds the parameters and closes with them.
    /// </summary>
    private void OnConnect()
    {
        var parameters = BuildParameters(out string? error);
        if (parameters == null)
        {
            ShowError(error);
            return;
        }

        Close(parameters);
    }

    /// <summary>
    /// Turns what is on the form into connection parameters.
    /// </summary>
    /// <param name="error">
    /// Receives why it could not be done, or null when it could.
    /// </param>
    /// <returns>
    /// The parameters, or null when the form is not ready.
    /// </returns>
    /// <remarks>
    /// Internal rather than private so the headless tests can drive it. The alternative is a test
    /// that clicks a button and reads a dialog result, which cannot say WHICH field was wrong.
    /// </remarks>
    internal ConnectionFactory.ConnectionParameters? BuildParameters(out string? error)
    {
        error = null;

        ConnectionFactory.ProtocolType protocol = SelectedProtocol();
        var hostBox = this.FindControl<TextBox>("HostBox");
        var portBox = this.FindControl<TextBox>("PortBox");
        var emulatorBox = this.FindControl<ComboBox>("EmulatorBox");
        var userBox = this.FindControl<TextBox>("UserBox");
        var passwordBox = this.FindControl<TextBox>("PasswordBox");

        string typed = hostBox?.Text ?? string.Empty;
        // TN3270 always gets the IBM 3278 model 2 - the shared rule, also used by MCP. The dropdown
        // (stream terminals) does not apply to it and is greyed out.
        string emulator = ConnectionFactory.EmulatorTypeFor(protocol, emulatorBox?.SelectedItem as string);

        // The terminal's own screen: this dialog used to leave the 80 by 24 default in place, so
        // a TDV opened here was one row short.
        var (width, height) = RetroTerm.Core.Configuration.EmulatorFactory.GetRecommendedSize(emulator);
        var parameters = new ConnectionFactory.ConnectionParameters
        {
            Protocol = protocol,
            EmulatorType = emulator,
            Width = width,
            Height = height,
            // Quick Connect never sends a telnet keepalive (Ronny, 21 December 2026: "quick
            // connect should ALWAYS be default off"). Set here, not left to the default, so a
            // later change of TelnetKeepalive.DefaultSeconds cannot turn it on for this dialog.
            KeepaliveSeconds = RetroTerm.Core.Protocols.TelnetKeepalive.Off,
        };

        // The font, checked by the same rule as every other surface; the default is no choice.
        var fontBox = this.FindControl<ComboBox>("FontBox");
        if (fontBox?.SelectedItem is string chosenFont
            && TerminalFontChoices.Check(emulator, chosenFont, out string? font) == null
            && !string.Equals(font, TerminalFontChoices.DefaultFor(emulator), StringComparison.Ordinal))
        {
            parameters.Font = font;
        }

        if (protocol == ConnectionFactory.ProtocolType.Serial)
        {
            if (this.FindControl<ComboBox>("SerialPortBox")?.SelectedItem is not string portName)
            {
                error = "No serial port is chosen. Plug one in and press Refresh.";
                return null;
            }

            var line = new int[LineSettingBoxes.Length];
            for (int i = 0; i < line.Length; i++)
            {
                line[i] = this.FindControl<ComboBox>(LineSettingBoxes[i])!.SelectedIndex;
            }

            parameters.PortName = portName;
            parameters.BaudRate = int.Parse(BaudRates[line[0]], CultureInfo.InvariantCulture);
            parameters.DataBits = int.Parse(DataBitChoices[line[1]], CultureInfo.InvariantCulture);
            parameters.ParityValue = line[2];
            parameters.StopBitsValue = StopBitValues[line[3]];
            parameters.HandshakeValue = line[4];
            _lastSerialPort = portName;
            _lastLineSettings = line;
        }
        else if (protocol == ConnectionFactory.ProtocolType.OpcomSimulator
            || protocol == ConnectionFactory.ProtocolType.Gateway)
        {
            // Neither takes an address, and the form shows no box for one.
        }
        else
        {
            if (!ConnectionFactory.SplitHostAndPort(typed, out string host, out int portFromHost))
            {
                error = "Type a host to connect to.";
                return null;
            }

            parameters.Host = host;

            // A port typed INTO THE ADDRESS wins over the box: it is the more specific thing, and
            // it is what somebody who pastes "machine:2323" means.
            if (portFromHost >= 0)
            {
                parameters.Port = portFromHost;
            }
            else if (!int.TryParse(portBox?.Text, out int port) || port <= 0 || port > 65535)
            {
                error = "The port has to be a number from 1 to 65535.";
                return null;
            }
            else
            {
                parameters.Port = port;
            }
        }

        if (protocol == ConnectionFactory.ProtocolType.SSH)
        {
            parameters.Username = userBox?.Text ?? string.Empty;
            parameters.Password = passwordBox?.Text ?? string.Empty;

            if (string.IsNullOrWhiteSpace(parameters.Username))
            {
                error = "SSH needs a username.";
                return null;
            }
        }

        _lastHost = typed;
        _lastProtocol = protocol;
        _lastEmulator = emulator;
        _lastUser = parameters.Username ?? string.Empty;

        return parameters;
    }

    /// <summary>
    /// Forgets what was typed last. For tests, so one does not lean on another.
    /// </summary>
    internal static void ForgetLastUsed()
    {
        _lastHost = string.Empty;
        _lastProtocol = ConnectionFactory.ProtocolType.Telnet;
        _lastEmulator = string.Empty;
        _lastUser = string.Empty;
        _lastSerialPort = string.Empty;
        _lastLineSettings = DefaultLineSettings;
    }
}
