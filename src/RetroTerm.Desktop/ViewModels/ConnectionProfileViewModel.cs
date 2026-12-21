//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Desktop.ViewModels;

/// <summary>
/// ViewModel for a single connection profile. Wraps all HostConfiguration fields
/// with change notification and dirty tracking via snapshot comparison.
/// </summary>
public class ConnectionProfileViewModel : INotifyPropertyChanged
{
    // Snapshot for dirty tracking
    private string _snapshotName = "";
    private string _snapshotProtocol = "Telnet";
    private string _snapshotHost = "localhost";
    private int _snapshotPort = 23;
    private string _snapshotUsername = "";
    private string _snapshotPassword = "";
    private string _snapshotEmulatorType = "VT100";
    private string _snapshotSize = "80x24";
    private string _snapshotPortName = "";
    private int _snapshotBaudRate = 9600;
    private int _snapshotDataBits = 8;
    private int _snapshotStopBitsValue = 1;
    private int _snapshotParityValue;
    private int _snapshotHandshakeValue;
    private bool _snapshotGatewaySelectFirstFree;
    private string _snapshotForegroundColor = "";
    private string _snapshotBackgroundColor = "";
    private bool _snapshotSinglePhosphor;
    private bool? _snapshotFollowWindowSize;
    private string _snapshotLanguage = "Norwegian";
    private string? _snapshotOnConnectScript;

    // The connection's automatic replies: edited on the form's Automatic Replies tab (and in
    // Connection, Automatic Replies for a live tab), carried through LoadFrom and saved with the rest.
    private List<RetroTerm.Core.Protocols.AutoReplyRule> _autoReplies = new();

    // The rules as text when the snapshot was taken, so a change to any rule makes the form dirty.
    private string _snapshotAutoReplies = string.Empty;
    private string? _snapshotOnDisconnectScript;
    private int? _snapshotCodePage;
    private int? _codePage;
    private string? _snapshotIbm3270ScreenSize;
    private string? _ibm3270ScreenSize;
    private bool? _snapshotDoubleClickPressesEnter;
    private bool? _doubleClickPressesEnter;
    private string? _snapshotFont;
    private string? _font;
    private string? _snapshotColourScheme;
    private string? _colourScheme;
    private string? _snapshotKeyMap;
    private string? _keyMap;
    private double? _snapshotFontSize;
    private double? _fontSize;
    private string? _snapshotCardReaderHost;
    private string? _cardReaderHost;
    private int? _snapshotCardReaderPort;
    private int? _cardReaderPort;
    private string? _snapshotPrinterOutput;
    private string? _printerOutput;
    private string? _snapshotPrinterFolder;
    private string? _printerFolder;
    private bool? _snapshotPrinterDeletePdf;
    private bool? _printerDeletePdf;
    private string? _snapshotPrintAction;
    private string? _printAction;
    private int? _snapshotPrinterQuietSeconds;
    private int? _printerQuietSeconds;
    private int? _snapshotPrinterLinesPerPage;
    private int? _printerLinesPerPage;
    private bool? _snapshotPrinterTractorPaper;
    private bool? _printerTractorPaper;
    private string? _snapshotPrinterTractorColour;
    private string? _printerTractorColour;

    // Switched on in the printer setup (Preferences, Printers); not edited here, only carried
    // through so saving the connection in Manage Connections keeps it.
    private bool? _printerEnabled;
    private bool? _snapshotPrinterEnabled;
    private int? _linePrinterPort;
    private int? _snapshotLinePrinterPort;
    private string? _linePrinterHost;
    private string? _snapshotLinePrinterHost;

    // The TN3270E ASSOCIATE display LU (CONNSAVE printer_associate, RFC 2355 section 7.1.1):
    // the display whose partner printer a 3287 connection asks for. Set on the Printer tab.
    private string? _snapshotPrinterAssociate;
    private string? _printerAssociate;

    // TN3270: true refuses TN3270E (plain TN3270 only); null takes it when offered.
    private bool? _snapshotPlainTn3270Only;
    private bool? _plainTn3270Only;

    // TN3270: the LU or device asked for (type@name), or null for any free one.
    private string? _snapshotIbm3270LuName;

    // TN3270 display: mvsMF beside the terminal (tick, address, login user ID). Set on the
    // Protocol tab.
    private bool? _snapshotMvsMfEnabled;
    private bool? _mvsMfEnabled;
    private string? _snapshotMvsMfUrl;
    private string? _mvsMfUrl;
    private string? _snapshotMvsMfUser;
    private bool? _snapshotUnderlineEmptyInputFields;
    private bool? _underlineEmptyInputFields;

    // TN3270 display: true keeps keys typed while the keyboard is locked; null throws them away.
    private bool? _snapshotKeepKeysTypedWhileLocked;
    private bool? _keepKeysTypedWhileLocked;
    private bool? _snapshotTdv2200GraphicsBoardFitted;
    private bool? _tdv2200GraphicsBoardFitted;
    private string? _snapshotTdv2215PrinterMode;
    private string? _tdv2215PrinterMode;
    private int? _snapshotTransferBufferSize;
    private int? _transferBufferSize;
    // TN3270 display: the IND$FILE host type, "cms" or "cics"; null is TSO.
    private string? _snapshotFileTransferHost;
    private string? _fileTransferHost;
    private string? _mvsMfUser;
    private string? _ibm3270LuName;

    // Telnet and TN3270: TLS from the first byte, and whether a certificate that fails the check
    // is accepted. Unticked is null, as with the other ticks.
    private bool? _snapshotUseTls;
    private bool? _useTls;
    private bool? _snapshotTlsAcceptInvalidCertificate;

    // With TLS: true starts as plain telnet and switches by STARTTLS (telnet option 46).
    private bool? _snapshotTlsStartTls;
    private bool? _tlsStartTls;

    // Telnet and TN3270: seconds between telnet NOPs; null is off, as stored.
    private int? _snapshotKeepaliveSeconds;
    private int? _keepaliveSeconds;
    private bool? _tlsAcceptInvalidCertificate;
    private bool _snapshotDeleteSendsDel;
    private string _snapshotNewLineReceive = ConnectionFactory.NewLineModes.Auto;
    private string _snapshotNewLineTransmit = ConnectionFactory.NewLineModes.Cr;
    private bool _snapshotLocalEcho;
    private int _snapshotTransmitDelayPerCharMs;
    private int _snapshotTransmitDelayPerLineMs;

    // Backing fields
    private string _name = "";
    private string _protocol = "Telnet";
    private string _host = "localhost";
    private int _port = 23;
    private string _username = "";
    private string _password = "";
    private string _emulatorType = "VT100";
    private string _size = "80x24";
    private string _portName = "";
    private int _baudRate = 9600;
    private int _dataBits = 8;
    private int _stopBitsValue = 1;
    private int _parityValue;
    private int _handshakeValue;
    private bool _gatewaySelectFirstFree;
    private string _foregroundColor = "";
    private string _backgroundColor = "";
    private bool _singlePhosphor;
    private bool? _followWindowSize;
    private string _language = "Norwegian";
    // Connection event hooks: library script names run on connect / on dropped line.
    private string? _onConnectScript;
    private string? _onDisconnectScript;
    // Keyboard tab: what the keys send and how line endings are handled.
    private bool _deleteSendsDel;
    private string _newLineReceive = ConnectionFactory.NewLineModes.Auto;
    private string _newLineTransmit = ConnectionFactory.NewLineModes.Cr;
    private bool _localEcho;
    private int _transmitDelayPerCharMs;
    private int _transmitDelayPerLineMs;

    private bool _hasSnapshot;
    private string? _configId;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => _name;
        set { if (_name != value) { _name = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); OnPropertyChanged(nameof(CanSave)); } }
    }

    public string Protocol
    {
        get => _protocol;
        set { if (_protocol != value) { _protocol = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string Host
    {
        get => _host;
        set { if (_host != value) { _host = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int Port
    {
        get => _port;
        set { if (_port != value) { _port = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string Username
    {
        get => _username;
        set { if (_username != value) { _username = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string Password
    {
        get => _password;
        set { if (_password != value) { _password = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The terminal type. Choosing one also sets <see cref="Size"/> to that terminal's own screen.
    /// </summary>
    /// <remarks>
    /// The size is part of what the terminal is. A TDV2200 picked in the dialog used to keep
    /// whatever size the previous choice had, which was 80 by 24 for a new profile, and so lost its
    /// 25th row. Loading a saved profile does not go through this setter, so a saved size stays.
    /// </remarks>
    public string EmulatorType
    {
        get => _emulatorType;
        set
        {
            if (_emulatorType != value)
            {
                _emulatorType = value;
                var (width, height) = EmulatorFactory.GetRecommendedSize(value);
                Size = $"{width}x{height}";
                // A larger 3278 screen belongs to the model it was typed for; another terminal or
                // another model starts on its own screen. The size box sets it again after this.
                Ibm3270ScreenSize = null;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsDirty));
                // The Auto resize checkbox is shown or hidden by the terminal.
                OnPropertyChanged(nameof(OffersAutoResize));
            }
        }
    }

    public string Size
    {
        get => _size;
        set { if (_size != value) { _size = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string PortName
    {
        get => _portName;
        set { if (_portName != value) { _portName = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int BaudRate
    {
        get => _baudRate;
        set { if (_baudRate != value) { _baudRate = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int DataBits
    {
        get => _dataBits;
        set { if (_dataBits != value) { _dataBits = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int StopBitsValue
    {
        get => _stopBitsValue;
        set { if (_stopBitsValue != value) { _stopBitsValue = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int ParityValue
    {
        get => _parityValue;
        set { if (_parityValue != value) { _parityValue = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public int HandshakeValue
    {
        get => _handshakeValue;
        set { if (_handshakeValue != value) { _handshakeValue = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public bool GatewaySelectFirstFree
    {
        get => _gatewaySelectFirstFree;
        set { if (_gatewaySelectFirstFree != value) { _gatewaySelectFirstFree = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string ForegroundColor
    {
        get => _foregroundColor;
        set { if (_foregroundColor != value) { _foregroundColor = value ?? ""; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    public string BackgroundColor
    {
        get => _backgroundColor;
        set { if (_backgroundColor != value) { _backgroundColor = value ?? ""; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Whether this connection draws as a single-phosphor screen. Carried separately from the
    /// colours because it cannot be inferred from them: the two Amber presets store identical hex.
    /// </summary>
    public bool SinglePhosphor
    {
        get => _singlePhosphor;
        set { if (_singlePhosphor != value) { _singlePhosphor = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The Auto resize checkbox: true when the window decides the columns and rows and the host
    /// is told each new size, false when the size stays the one in the size box.
    /// </summary>
    /// <remarks>
    /// Ronny, 24 November 2026: "for 3270, the size is a setting. for some screens, like xterm and
    /// maybe others the host can ask for size we can allow auto resize, but then that is a
    /// checkbox in the connection setup."
    /// It replaced a three-way "Screen Size Mode" dropdown (Default for terminal, Follow window,
    /// Fixed size) on 28 November 2026. The stored value is still the null-means-default
    /// FollowWindowSize: a connection saved before the checkbox, or never touched, stays null and
    /// shows ticked for a terminal that follows the window by default, which is what it did
    /// before. Only a click writes true or false.
    /// Only shown for a terminal that is offered it (<see cref="OffersAutoResize"/>); for any other
    /// the stored value is ignored by TerminalSizeChoices.FollowsWindow.
    /// </remarks>
    public bool AutoResize
    {
        get => _followWindowSize ?? true;
        set
        {
            if (_followWindowSize == value) return;

            _followWindowSize = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDirty));
        }
    }

    /// <summary>
    /// The stored auto resize setting as it is: null when the connection says nothing.
    /// </summary>
    public bool? AutoResizeSetting => _followWindowSize;

    /// <summary>
    /// Whether this connection's terminal gets the Auto resize checkbox: a terminal whose size the
    /// host can be told (TerminalSizeChoices.OffersAutoResize), never a 3278 or a fixed-size TDV.
    /// </summary>
    public bool OffersAutoResize => TerminalSizeChoices.OffersAutoResize(_emulatorType);

    public string Language
    {
        get => _language;
        set { if (_language != value) { _language = value ?? "Norwegian"; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }


    /// <summary>
    /// The EBCDIC code page of a 3270 connection by its IBM number; null leaves the terminal on 037.
    /// </summary>
    public int? CodePage
    {
        get => _codePage;
        set { if (_codePage != value) { _codePage = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The screen of a 3278 connection when it is larger than its model's ("100x50"), or null for
    /// the model's own. Typed into the size box; checked there by TerminalSizeChoices.Read3278Size.
    /// </summary>
    public string? Ibm3270ScreenSize
    {
        get => _ibm3270ScreenSize;
        set { if (_ibm3270ScreenSize != value) { _ibm3270ScreenSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// What a double click does on a 3270: null or true presses Enter, false selects the word.
    /// </summary>
    public bool? DoubleClickPressesEnter
    {
        get => _doubleClickPressesEnter;
        set { if (_doubleClickPressesEnter != value) { _doubleClickPressesEnter = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The font the screen is drawn in (RetroTerm.Core.Configuration.TerminalFontChoices), or null
    /// for the terminal's default.
    /// </summary>
    public string? Font
    {
        get => _font;
        set { if (!string.Equals(_font, value, StringComparison.Ordinal)) { _font = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The 3270 colour scheme by name (RetroTerm.Core.Configuration.Ibm3270ColourSchemes), or null
    /// for its default rule.
    /// </summary>
    public string? ColourScheme
    {
        get => _colourScheme;
        set { if (!string.Equals(_colourScheme, value, StringComparison.Ordinal)) { _colourScheme = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }


    /// <summary>
    /// The font size, or null for the default (TerminalFontChoices.DefaultSize).
    /// </summary>
    public double? FontSize
    {
        get => _fontSize;
        set { if (_fontSize != value) { _fontSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The 3270 key map by name (RetroTerm.Core.Configuration.Ibm3270KeyMaps), or null for
    /// RetroTerm default.
    /// </summary>
    public string? KeyMap
    {
        get => _keyMap;
        set { if (!string.Equals(_keyMap, value, StringComparison.Ordinal)) { _keyMap = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }
    /// <summary>
    /// The host of the card reader SUBMIT sends to; null is the connection's own host.
    /// </summary>
    public string? CardReaderHost
    {
        get => _cardReaderHost;
        set { if (_cardReaderHost != value) { _cardReaderHost = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// The TCP port of the card reader SUBMIT sends to; null means none, and SUBMIT refuses.
    /// </summary>
    public int? CardReaderPort
    {
        get => _cardReaderPort;
        set { if (_cardReaderPort != value) { _cardReaderPort = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Whether the printer is switched on: the connection itself when it is a printer, else the
    /// IBM 1403 line printer of a TN3270 display. Null or false is off.
    /// </summary>
    public bool? PrinterEnabled
    {
        get => _printerEnabled;
        set { if (_printerEnabled != value) { _printerEnabled = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: the port of the host's IBM 1403 line printer; null means none.
    /// </summary>
    public int? LinePrinterPort
    {
        get => _linePrinterPort;
        set { if (_linePrinterPort != value) { _linePrinterPort = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: the line printer's host; null is the connection's own host.
    /// </summary>
    public string? LinePrinterHost
    {
        get => _linePrinterHost;
        set { if (_linePrinterHost != value) { _linePrinterHost = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer: where each job goes ("Text", "PDF" or "Printer"); null is a text file.
    /// </summary>
    public string? PrinterOutput
    {
        get => _printerOutput;
        set { if (_printerOutput != value) { _printerOutput = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer: the folder for the job files; null for the default folder.
    /// </summary>
    public string? PrinterFolder
    {
        get => _printerFolder;
        set { if (_printerFolder != value) { _printerFolder = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// What happens once a print PDF is made (Ask, PdfOnly, PdfAndPrint); null for Ask.
    /// </summary>
    public string? PrintAction
    {
        get => _printAction;
        set { if (_printAction != value) { _printAction = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer with printer output: true deletes the PDF after printing.
    /// </summary>
    public bool? PrinterDeletePdf
    {
        get => _printerDeletePdf;
        set { if (_printerDeletePdf != value) { _printerDeletePdf = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer: seconds with no data that end a job; null for 5, 0 for never.
    /// </summary>
    public int? PrinterQuietSeconds
    {
        get => _printerQuietSeconds;
        set { if (_printerQuietSeconds != value) { _printerQuietSeconds = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer, PDF only: a new sheet after this many lines too; null for Form Feeds only.
    /// </summary>
    public int? PrinterLinesPerPage
    {
        get => _printerLinesPerPage;
        set { if (_printerLinesPerPage != value) { _printerLinesPerPage = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer over TN3270E: the display LU whose partner printer to ask for (the ASSOCIATE
    /// form of RFC 2355 section 7.1.1); null to take any printer the host gives.
    /// </summary>
    public string? PrinterAssociate
    {
        get => _printerAssociate;
        set { if (_printerAssociate != value) { _printerAssociate = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270, display or printer: true refuses TN3270E and speaks plain TN3270 only; null
    /// takes TN3270E when the host offers it.
    /// </summary>
    public bool? PlainTn3270Only
    {
        get => _plainTn3270Only;
        set { if (_plainTn3270Only != value) { _plainTn3270Only = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Telnet and TN3270: true makes the connection TLS from its first byte (implicit TLS, as on
    /// port 992); null for a plain connection.
    /// </summary>
    public bool? UseTls
    {
        get => _useTls;
        set { if (_useTls != value) { _useTls = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Telnet and TN3270, with TLS: true goes on with a certificate that fails the check
    /// (self-signed, expired, another name); null refuses it.
    /// </summary>
    public bool? TlsAcceptInvalidCertificate
    {
        get => _tlsAcceptInvalidCertificate;
        set { if (_tlsAcceptInvalidCertificate != value) { _tlsAcceptInvalidCertificate = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Telnet and TN3270, with TLS: true starts as plain telnet on the ordinary port and switches
    /// to TLS when the host agrees (telnet STARTTLS, option 46); null for TLS from the first byte.
    /// </summary>
    public bool? TlsStartTls
    {
        get => _tlsStartTls;
        set { if (_tlsStartTls != value) { _tlsStartTls = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Telnet and TN3270: seconds between telnet NOPs while connected (HostConfiguration.KeepaliveSeconds);
    /// 0 for none, null for the default (TelnetKeepalive.DefaultSeconds, off since 21 December 2026).
    /// </summary>
    public int? KeepaliveSeconds
    {
        get => _keepaliveSeconds;
        set { if (_keepaliveSeconds != value) { _keepaliveSeconds = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270, display or printer: the LU or device to ask for (type@name, RFC 1646; TN3270E
    /// CONNECT); null for any free one.
    /// </summary>
    public string? Ibm3270LuName
    {
        get => _ibm3270LuName;
        set { if (_ibm3270LuName != value) { _ibm3270LuName = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: true when the host also has mvsMF for files and jobs; null when not.
    /// </summary>
    public bool? MvsMfEnabled
    {
        get => _mvsMfEnabled;
        set { if (_mvsMfEnabled != value) { _mvsMfEnabled = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: the mvsMF address (scheme, host and port), or null.
    /// </summary>
    public string? MvsMfUrl
    {
        get => _mvsMfUrl;
        set { if (_mvsMfUrl != value) { _mvsMfUrl = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: the user ID mvsMF logs in with (no password is kept), or null.
    /// </summary>
    public string? MvsMfUser
    {
        get => _mvsMfUser;
        set { if (_mvsMfUser != value) { _mvsMfUser = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display: true draws the underscore across the empty positions of an underlined
    /// input field (HostConfiguration.Ibm3270UnderlineEmptyInputFields); null is off.
    /// </summary>
    public bool? Ibm3270UnderlineEmptyInputFields
    {
        get => _underlineEmptyInputFields;
        set { if (_underlineEmptyInputFields != value) { _underlineEmptyInputFields = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display only: true keeps the keys typed while the keyboard waits on the host and
    /// types them when it unlocks (HostConfiguration.Ibm3270KeepKeysTypedWhileLocked); null is off.
    /// </summary>
    public bool? Ibm3270KeepKeysTypedWhileLocked
    {
        get => _keepKeysTypedWhileLocked;
        set { if (_keepKeysTypedWhileLocked != value) { _keepKeysTypedWhileLocked = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TDV 2200 only: false behaves as a terminal without the graphics board
    /// (HostConfiguration.Tdv2200GraphicsBoardFitted); null is fitted.
    /// </summary>
    public bool? Tdv2200GraphicsBoardFitted
    {
        get => _tdv2200GraphicsBoardFitted;
        set { if (_tdv2200GraphicsBoardFitted != value) { _tdv2200GraphicsBoardFitted = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TDV 2215 only: the Printer Mode word, remote or log (HostConfiguration.Tdv2215PrinterMode);
    /// null is the default, local.
    /// </summary>
    public string? Tdv2215PrinterMode
    {
        get => _tdv2215PrinterMode;
        set { if (_tdv2215PrinterMode != value) { _tdv2215PrinterMode = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display only: the IND$FILE transfer buffer size in bytes
    /// (HostConfiguration.Ibm3270TransferBufferSize); null is the default, 16384.
    /// </summary>
    public int? Ibm3270TransferBufferSize
    {
        get => _transferBufferSize;
        set { if (_transferBufferSize != value) { _transferBufferSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// TN3270 display only: the kind of host IND$FILE runs on, "cms" or "cics"
    /// (HostConfiguration.Ibm3270FileTransferHost); null is the default, TSO.
    /// </summary>
    public string? Ibm3270FileTransferHost
    {
        get => _fileTransferHost;
        set { if (_fileTransferHost != value) { _fileTransferHost = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer, PDF only: true draws each sheet as tractor feed paper.
    /// </summary>
    public bool? PrinterTractorPaper
    {
        get => _printerTractorPaper;
        set { if (_printerTractorPaper != value) { _printerTractorPaper = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// 3287 printer, PDF only: the tractor paper's band colour; null is blue.
    /// </summary>
    public string? PrinterTractorColour
    {
        get => _printerTractorColour;
        set { if (_printerTractorColour != value) { _printerTractorColour = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Whether Delete sends DEL (0x7F) instead of its terminal's own sequence.
    /// </summary>
    public bool DeleteSendsDel
    {
        get => _deleteSendsDel;
        set { if (_deleteSendsDel != value) { _deleteSendsDel = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// How an incoming line ending is treated: AUTO, CR, CR+LF or LF.
    /// </summary>
    public string NewLineReceive
    {
        get => _newLineReceive;
        set { if (_newLineReceive != value) { _newLineReceive = value ?? ConnectionFactory.NewLineModes.Auto; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// What the Enter key puts on the wire: CR, CR+LF or LF.
    /// </summary>
    public string NewLineTransmit
    {
        get => _newLineTransmit;
        set { if (_newLineTransmit != value) { _newLineTransmit = value ?? ConnectionFactory.NewLineModes.Cr; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Whether typed characters are echoed locally, for a host that does not echo.
    /// </summary>
    public bool LocalEcho
    {
        get => _localEcho;
        set { if (_localEcho != value) { _localEcho = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Smallest gap in milliseconds between two bytes sent. 0 sends at full speed.
    /// </summary>
    /// <remarks>
    /// Negatives are clamped to zero rather than rejected: the box takes typed text, and a stray
    /// minus sign should mean "no delay" rather than throw inside Task.Delay later.
    /// </remarks>
    public int TransmitDelayPerCharMs
    {
        get => _transmitDelayPerCharMs;
        set
        {
            int wanted = value < 0 ? 0 : value;
            if (_transmitDelayPerCharMs != wanted)
            {
                _transmitDelayPerCharMs = wanted;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsDirty));
            }
        }
    }

    /// <summary>
    /// Extra pause in milliseconds after a line ending is sent. 0 adds nothing.
    /// </summary>
    public int TransmitDelayPerLineMs
    {
        get => _transmitDelayPerLineMs;
        set
        {
            int wanted = value < 0 ? 0 : value;
            if (_transmitDelayPerLineMs != wanted)
            {
                _transmitDelayPerLineMs = wanted;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsDirty));
            }
        }
    }

    /// <summary>
    /// The connection's automatic replies (text on the screen, then a typed answer), as the form
    /// holds them now.
    /// </summary>
    public IReadOnlyList<RetroTerm.Core.Protocols.AutoReplyRule> AutoReplies => _autoReplies;

    // Every field of every rule, in order, as one text: equal text means equal rules. AUTOREPLY's
    // list text is used so there is one description of a rule, not two.
    private static string AutoRepliesText(IReadOnlyList<RetroTerm.Core.Protocols.AutoReplyRule> rules)
        => RetroTerm.Core.Commands.Builtin.AutoReplyCommand.Describe(rules);

    /// <summary>
    /// Replaces the connection's automatic replies (from the Automatic Replies tab); copied, so the
    /// tab's editor can go on changing its own list. Saved with the connection by Save.
    /// </summary>
    /// <param name="rules">
    /// The rules.
    /// </param>
    public void SetAutoReplies(IReadOnlyList<RetroTerm.Core.Protocols.AutoReplyRule> rules)
    {
        _autoReplies = RetroTerm.Core.Protocols.AutoReplyRule.CopyList(rules) ?? new List<RetroTerm.Core.Protocols.AutoReplyRule>();
        OnPropertyChanged(nameof(AutoReplies));
        OnPropertyChanged(nameof(IsDirty));
    }

    /// <summary>
    /// Library script run right after this connection is established (auto-login). Null = none.
    /// </summary>
    public string? OnConnectScript
    {
        get => _onConnectScript;
        set { if (_onConnectScript != value) { _onConnectScript = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// Library script run when the connection DROPS (never on deliberate disconnect). Null = none.
    /// </summary>
    public string? OnDisconnectScript
    {
        get => _onDisconnectScript;
        set { if (_onDisconnectScript != value) { _onDisconnectScript = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDirty)); } }
    }

    /// <summary>
    /// True when no snapshot exists (fresh/new profile).
    /// </summary>
    public bool IsNew => !_hasSnapshot;

    /// <summary>
    /// True when current values differ from the snapshot.
    /// </summary>
    public bool IsDirty
    {
        get
        {
            if (!_hasSnapshot) return !string.IsNullOrWhiteSpace(_name);

            return _name != _snapshotName
                || _protocol != _snapshotProtocol
                || _host != _snapshotHost
                || _port != _snapshotPort
                || _username != _snapshotUsername
                || _password != _snapshotPassword
                || _emulatorType != _snapshotEmulatorType
                || _size != _snapshotSize
                || _portName != _snapshotPortName
                || _baudRate != _snapshotBaudRate
                || _dataBits != _snapshotDataBits
                || _stopBitsValue != _snapshotStopBitsValue
                || _parityValue != _snapshotParityValue
                || _handshakeValue != _snapshotHandshakeValue
                || _gatewaySelectFirstFree != _snapshotGatewaySelectFirstFree
                || _foregroundColor != _snapshotForegroundColor
                || _backgroundColor != _snapshotBackgroundColor
                || _singlePhosphor != _snapshotSinglePhosphor
                || _followWindowSize != _snapshotFollowWindowSize
                || _language != _snapshotLanguage
                || _onConnectScript != _snapshotOnConnectScript
                || _onDisconnectScript != _snapshotOnDisconnectScript
                || !string.Equals(AutoRepliesText(_autoReplies), _snapshotAutoReplies, StringComparison.Ordinal)
                || _codePage != _snapshotCodePage
                || _ibm3270ScreenSize != _snapshotIbm3270ScreenSize
                || _doubleClickPressesEnter != _snapshotDoubleClickPressesEnter
                || !string.Equals(_font, _snapshotFont, StringComparison.Ordinal)
                || !string.Equals(_colourScheme, _snapshotColourScheme, StringComparison.Ordinal)
                || !string.Equals(_keyMap, _snapshotKeyMap, StringComparison.Ordinal)
                || _fontSize != _snapshotFontSize
                || _cardReaderHost != _snapshotCardReaderHost
                || _cardReaderPort != _snapshotCardReaderPort
                || (_printerEnabled == true) != (_snapshotPrinterEnabled == true)
                || _linePrinterPort != _snapshotLinePrinterPort
                || _linePrinterHost != _snapshotLinePrinterHost
                || _printerOutput != _snapshotPrinterOutput
                || _printerFolder != _snapshotPrinterFolder
                || _printerDeletePdf != _snapshotPrinterDeletePdf
                || _printAction != _snapshotPrintAction
                || _printerQuietSeconds != _snapshotPrinterQuietSeconds
                || _printerLinesPerPage != _snapshotPrinterLinesPerPage
                || _printerTractorPaper != _snapshotPrinterTractorPaper
                || _printerTractorColour != _snapshotPrinterTractorColour
                || _printerAssociate != _snapshotPrinterAssociate
                || _plainTn3270Only != _snapshotPlainTn3270Only
                || _ibm3270LuName != _snapshotIbm3270LuName
                || _useTls != _snapshotUseTls
                || _tlsAcceptInvalidCertificate != _snapshotTlsAcceptInvalidCertificate
                || _tlsStartTls != _snapshotTlsStartTls
                || _keepaliveSeconds != _snapshotKeepaliveSeconds
                || _mvsMfEnabled != _snapshotMvsMfEnabled
                || _mvsMfUrl != _snapshotMvsMfUrl
                || _mvsMfUser != _snapshotMvsMfUser
                || _underlineEmptyInputFields != _snapshotUnderlineEmptyInputFields
                || _keepKeysTypedWhileLocked != _snapshotKeepKeysTypedWhileLocked
                || _tdv2200GraphicsBoardFitted != _snapshotTdv2200GraphicsBoardFitted
                || _tdv2215PrinterMode != _snapshotTdv2215PrinterMode
                || _transferBufferSize != _snapshotTransferBufferSize
                || _fileTransferHost != _snapshotFileTransferHost
                || _deleteSendsDel != _snapshotDeleteSendsDel
                || _newLineReceive != _snapshotNewLineReceive
                || _newLineTransmit != _snapshotNewLineTransmit
                || _localEcho != _snapshotLocalEcho
                || _transmitDelayPerCharMs != _snapshotTransmitDelayPerCharMs
                || _transmitDelayPerLineMs != _snapshotTransmitDelayPerLineMs;
        }
    }

    /// <summary>
    /// True when there are dirty changes and the name is not empty.
    /// </summary>
    public bool CanSave => IsDirty && !string.IsNullOrWhiteSpace(_name);

    /// <summary>
    /// The configuration ID (null for new profiles).
    /// </summary>
    public string? ConfigId => _configId;

    /// <summary>
    /// Loads values from a HostConfiguration and takes a snapshot.
    /// </summary>
    public void LoadFromConfiguration(HostConfiguration config)
    {
        _configId = config.Id;

        _name = config.Name;
        // A file written before BUGS.md B25 was fixed may hold the protocol and terminal as a
        // command was given them ("tn3270", "vt220"). Read in the one spelling the window writes,
        // so the change check below compares like with like and Save stays dark until an edit.
        _protocol = ConnectionFactory.CanonicalProtocolName(config.Protocol);
        _host = config.Host;
        _port = config.Port;
        _username = config.Username ?? "";
        _password = config.Password ?? "";
        _emulatorType = EmulatorFactory.CanonicalName(config.EmulatorType) ?? "VT100";
        _size = $"{config.Width}x{config.Height}";
        _portName = config.PortName ?? "";
        _baudRate = config.BaudRate;
        _dataBits = config.DataBits;
        _stopBitsValue = config.StopBitsValue;
        _parityValue = config.ParityValue;
        _handshakeValue = config.HandshakeValue;
        _gatewaySelectFirstFree = config.GatewaySelectFirstFree;
        _foregroundColor = config.ForegroundColor ?? "";
        _backgroundColor = config.BackgroundColor ?? "";
        _singlePhosphor = config.SinglePhosphor;
        _followWindowSize = config.FollowWindowSize;
        _language = config.Language ?? "Norwegian";
        _onConnectScript = config.OnConnectScript;
        // Automatic replies are edited in their own window (Connection, Automatic Replies), not on
        // this form; they are carried through so saving the form never drops them.
        _autoReplies = RetroTerm.Core.Protocols.AutoReplyRule.CopyList(config.AutoReplies) ?? new List<RetroTerm.Core.Protocols.AutoReplyRule>();
        _onDisconnectScript = config.OnDisconnectScript;
        _codePage = config.CodePage;
        _ibm3270ScreenSize = config.Ibm3270ScreenSize;
        _doubleClickPressesEnter = config.DoubleClickPressesEnter;
        _font = config.Font;
        _colourScheme = config.ColourScheme;
        _keyMap = config.KeyMap;
        _fontSize = config.FontSize;
        _cardReaderHost = config.CardReaderHost;
        _cardReaderPort = config.CardReaderPort;
        _printerOutput = config.PrinterOutput;
        _printerFolder = config.PrinterFolder;
        _printerDeletePdf = config.PrinterDeletePdf;
        _printAction = config.PrintAction;
        _printerQuietSeconds = config.PrinterQuietSeconds;
        _printerLinesPerPage = config.PrinterLinesPerPage;
        _printerTractorPaper = config.PrinterTractorPaper;
        _printerTractorColour = config.PrinterTractorColour;
        _printerEnabled = config.PrinterEnabled;
        _linePrinterPort = config.LinePrinterPort;
        _linePrinterHost = config.LinePrinterHost;
        _printerAssociate = config.PrinterAssociate;
        _plainTn3270Only = config.PlainTn3270Only;
        _ibm3270LuName = config.Ibm3270LuName;
        _useTls = config.UseTls;
        _tlsAcceptInvalidCertificate = config.TlsAcceptInvalidCertificate;
        _tlsStartTls = config.TlsStartTls;
        _keepaliveSeconds = config.KeepaliveSeconds;
        _mvsMfEnabled = config.MvsMfEnabled;
        _mvsMfUrl = config.MvsMfUrl;
        _mvsMfUser = config.MvsMfUser;
        _underlineEmptyInputFields = config.Ibm3270UnderlineEmptyInputFields;
        _keepKeysTypedWhileLocked = config.Ibm3270KeepKeysTypedWhileLocked;
        _tdv2200GraphicsBoardFitted = config.Tdv2200GraphicsBoardFitted;
        _tdv2215PrinterMode = config.Tdv2215PrinterMode;
        _transferBufferSize = config.Ibm3270TransferBufferSize;
        _fileTransferHost = config.Ibm3270FileTransferHost;
        _deleteSendsDel = config.DeleteSendsDel;
        // A file written before these existed has null here, and the fallbacks are the
        // behaviour that build had - so an old connection opens behaving exactly as it did.
        _newLineReceive = string.IsNullOrWhiteSpace(config.NewLineReceive)
            ? ConnectionFactory.NewLineModes.Auto : config.NewLineReceive;
        _newLineTransmit = string.IsNullOrWhiteSpace(config.NewLineTransmit)
            ? ConnectionFactory.NewLineModes.Cr : config.NewLineTransmit;
        _localEcho = config.LocalEcho;
        _transmitDelayPerCharMs = config.TransmitDelayPerCharMs;
        _transmitDelayPerLineMs = config.TransmitDelayPerLineMs;

        TakeSnapshot();
        NotifyAllChanged();
    }

    /// <summary>
    /// Resets to default values for a new profile (no snapshot).
    /// </summary>
    public void LoadDefaults()
    {
        _configId = null;
        _hasSnapshot = false;

        _name = "";
        _protocol = "Telnet";
        _host = "localhost";
        _port = 23;
        _username = "";
        _password = "";
        _emulatorType = "VT100";
        _size = "80x24";
        _portName = "";
        _baudRate = 9600;
        _dataBits = 8;
        _stopBitsValue = 1;
        _parityValue = 0;
        _handshakeValue = 0;
        _gatewaySelectFirstFree = false;
        _foregroundColor = "";
        _backgroundColor = "";
        _singlePhosphor = false;
        _followWindowSize = null;
        _language = "Norwegian";
        _onConnectScript = null;
        _autoReplies = new List<RetroTerm.Core.Protocols.AutoReplyRule>();
        _onDisconnectScript = null;

        NotifyAllChanged();
    }

    /// <summary>
    /// Builds a HostConfiguration from the current values for saving.
    /// </summary>
    public HostConfiguration ToHostConfiguration()
    {
        ParseSize(out int width, out int height);

        return new HostConfiguration
        {
            Id = _configId ?? Guid.NewGuid().ToString(),
            Name = _name,
            Protocol = _protocol,
            Host = _host,
            Port = _port,
            Username = string.IsNullOrWhiteSpace(_username) ? null : _username,
            Password = string.IsNullOrWhiteSpace(_password) ? null : _password,
            EmulatorType = _emulatorType,
            Width = width,
            Height = height,
            PortName = string.IsNullOrWhiteSpace(_portName) ? null : _portName,
            BaudRate = _baudRate,
            DataBits = _dataBits,
            StopBitsValue = _stopBitsValue,
            ParityValue = _parityValue,
            HandshakeValue = _handshakeValue,
            ForegroundColor = string.IsNullOrWhiteSpace(_foregroundColor) ? null : _foregroundColor,
            BackgroundColor = string.IsNullOrWhiteSpace(_backgroundColor) ? null : _backgroundColor,
            SinglePhosphor = _singlePhosphor,
            FollowWindowSize = _followWindowSize,
            Language = _language,
            CodePage = _codePage,
            Ibm3270ScreenSize = _ibm3270ScreenSize,
            DoubleClickPressesEnter = _doubleClickPressesEnter,
            Font = string.IsNullOrWhiteSpace(_font) ? null : _font,
            ColourScheme = string.IsNullOrWhiteSpace(_colourScheme) ? null : _colourScheme,
            KeyMap = string.IsNullOrWhiteSpace(_keyMap) ? null : _keyMap,
            FontSize = _fontSize,
            CardReaderHost = string.IsNullOrWhiteSpace(_cardReaderHost) ? null : _cardReaderHost.Trim(),
            CardReaderPort = _cardReaderPort,
            PrinterOutput = _printerOutput,
            PrinterFolder = _printerFolder,
            PrinterDeletePdf = _printerDeletePdf,
            PrintAction = _printAction,
            PrinterQuietSeconds = _printerQuietSeconds,
            PrinterLinesPerPage = _printerLinesPerPage,
            PrinterTractorPaper = _printerTractorPaper,
            PrinterTractorColour = _printerTractorColour,
            PrinterEnabled = _printerEnabled,
            LinePrinterPort = _linePrinterPort,
            LinePrinterHost = string.IsNullOrWhiteSpace(_linePrinterHost) ? null : _linePrinterHost.Trim(),
            PrinterAssociate = _printerAssociate,
            PlainTn3270Only = _plainTn3270Only,
            Ibm3270LuName = _ibm3270LuName,
            UseTls = _useTls,
            TlsAcceptInvalidCertificate = _tlsAcceptInvalidCertificate,
            TlsStartTls = _tlsStartTls,
            KeepaliveSeconds = _keepaliveSeconds,
            MvsMfEnabled = _mvsMfEnabled,
            MvsMfUrl = _mvsMfUrl,
            MvsMfUser = _mvsMfUser,
            Ibm3270UnderlineEmptyInputFields = _underlineEmptyInputFields,
            Ibm3270KeepKeysTypedWhileLocked = _keepKeysTypedWhileLocked,
            Tdv2200GraphicsBoardFitted = _tdv2200GraphicsBoardFitted,
            Tdv2215PrinterMode = _tdv2215PrinterMode,
            Ibm3270TransferBufferSize = _transferBufferSize,
            Ibm3270FileTransferHost = _fileTransferHost,
            DeleteSendsDel = _deleteSendsDel,
            NewLineReceive = _newLineReceive,
            NewLineTransmit = _newLineTransmit,
            LocalEcho = _localEcho,
            TransmitDelayPerCharMs = _transmitDelayPerCharMs,
            TransmitDelayPerLineMs = _transmitDelayPerLineMs,
            GatewaySelectFirstFree = _gatewaySelectFirstFree,
            OnConnectScript = string.IsNullOrWhiteSpace(_onConnectScript) ? null : _onConnectScript,
            AutoReplies = RetroTerm.Core.Protocols.AutoReplyRule.CopyList(_autoReplies) ?? new List<RetroTerm.Core.Protocols.AutoReplyRule>(),
            OnDisconnectScript = string.IsNullOrWhiteSpace(_onDisconnectScript) ? null : _onDisconnectScript
        };
    }

    /// <summary>
    /// Builds ConnectionParameters from the current form values for connecting.
    /// </summary>
    public ConnectionFactory.ConnectionParameters ToConnectionParameters()
    {
        ParseSize(out int width, out int height);

        return new ConnectionFactory.ConnectionParameters
        {
            Protocol = ConnectionFactory.ParseProtocolType(_protocol),
            Host = _host,
            Port = _port,
            Username = string.IsNullOrWhiteSpace(_username) ? null : _username,
            Password = string.IsNullOrWhiteSpace(_password) ? null : _password,
            EmulatorType = _emulatorType,
            Width = width,
            Height = height,
            PortName = _portName,
            BaudRate = _baudRate,
            DataBits = _dataBits,
            StopBitsValue = _stopBitsValue,
            ParityValue = _parityValue,
            HandshakeValue = _handshakeValue,
            GatewaySelectFirstFree = _gatewaySelectFirstFree,
            ForegroundColor = string.IsNullOrWhiteSpace(_foregroundColor) ? null : _foregroundColor,
            BackgroundColor = string.IsNullOrWhiteSpace(_backgroundColor) ? null : _backgroundColor,
            SinglePhosphor = _singlePhosphor,
            FollowWindowSize = _followWindowSize,
            Language = _language,
            CodePage = _codePage,
            Ibm3270ScreenSize = _ibm3270ScreenSize,
            DoubleClickPressesEnter = _doubleClickPressesEnter,
            Font = string.IsNullOrWhiteSpace(_font) ? null : _font,
            ColourScheme = string.IsNullOrWhiteSpace(_colourScheme) ? null : _colourScheme,
            KeyMap = string.IsNullOrWhiteSpace(_keyMap) ? null : _keyMap,
            FontSize = _fontSize,
            CardReaderHost = string.IsNullOrWhiteSpace(_cardReaderHost) ? null : _cardReaderHost.Trim(),
            CardReaderPort = _cardReaderPort,
            PrinterOutput = _printerOutput,
            PrinterFolder = _printerFolder,
            PrinterDeletePdf = _printerDeletePdf,
            PrintAction = _printAction,
            PrinterQuietSeconds = _printerQuietSeconds,
            PrinterLinesPerPage = _printerLinesPerPage,
            PrinterTractorPaper = _printerTractorPaper,
            PrinterTractorColour = _printerTractorColour,
            PrinterAssociate = _printerAssociate,
            PlainTn3270Only = _plainTn3270Only == true,
            Ibm3270LuName = _ibm3270LuName,
            UseTls = _useTls == true,
            TlsAcceptInvalidCertificate = _useTls == true && _tlsAcceptInvalidCertificate == true,
            TlsStartTls = _useTls == true && _tlsStartTls == true,
            KeepaliveSeconds = _keepaliveSeconds ?? RetroTerm.Core.Protocols.TelnetKeepalive.DefaultSeconds,
            Ibm3270UnderlineEmptyInputFields = _underlineEmptyInputFields == true,
            Ibm3270KeepKeysTypedWhileLocked = _keepKeysTypedWhileLocked == true,
            Tdv2200GraphicsBoardFitted = _tdv2200GraphicsBoardFitted != false,
            Tdv2215PrinterMode = _tdv2215PrinterMode ?? "local",
            Ibm3270TransferBufferSize = _transferBufferSize ?? RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize,
            Ibm3270FileTransferHost = RetroTerm.Core.Transfer.HostFileTransferHosts.Name(RetroTerm.Core.Transfer.HostFileTransferHosts.FromStored(_fileTransferHost)),
            DeleteSendsDel = _deleteSendsDel,
            NewLineReceive = _newLineReceive,
            NewLineTransmit = _newLineTransmit,
            LocalEcho = _localEcho,
            TransmitDelayPerCharMs = _transmitDelayPerCharMs,
            TransmitDelayPerLineMs = _transmitDelayPerLineMs,
            OnConnectScript = string.IsNullOrWhiteSpace(_onConnectScript) ? null : _onConnectScript,
            AutoReplies = _autoReplies.Count == 0 ? null : RetroTerm.Core.Protocols.AutoReplyRule.CopyList(_autoReplies),
            // The stored connection's name, as HostConfiguration.ToConnectionParameters gives it, so a
            // tab opened from this form is known to be that connection (print file names, and
            // Connection, Automatic Replies saving back to it). Missing until 1 December 2026.
            ConnectionName = string.IsNullOrWhiteSpace(_name) ? null : _name.Trim(),
            OnDisconnectScript = string.IsNullOrWhiteSpace(_onDisconnectScript) ? null : _onDisconnectScript
        };
    }

    /// <summary>
    /// Marks the current state as clean (takes a new snapshot).
    /// </summary>
    public void MarkClean()
    {
        TakeSnapshot();
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(IsNew));
    }

    private void TakeSnapshot()
    {
        _hasSnapshot = true;
        _snapshotName = _name;
        _snapshotProtocol = _protocol;
        _snapshotHost = _host;
        _snapshotPort = _port;
        _snapshotUsername = _username;
        _snapshotPassword = _password;
        _snapshotOnConnectScript = _onConnectScript;
        _snapshotOnDisconnectScript = _onDisconnectScript;
        _snapshotAutoReplies = AutoRepliesText(_autoReplies);
        _snapshotEmulatorType = _emulatorType;
        _snapshotSize = _size;
        _snapshotPortName = _portName;
        _snapshotBaudRate = _baudRate;
        _snapshotDataBits = _dataBits;
        _snapshotStopBitsValue = _stopBitsValue;
        _snapshotParityValue = _parityValue;
        _snapshotHandshakeValue = _handshakeValue;
        _snapshotGatewaySelectFirstFree = _gatewaySelectFirstFree;
        _snapshotForegroundColor = _foregroundColor;
        _snapshotBackgroundColor = _backgroundColor;
        _snapshotSinglePhosphor = _singlePhosphor;
        _snapshotFollowWindowSize = _followWindowSize;
        _snapshotLanguage = _language;
        _snapshotCodePage = _codePage;
        _snapshotIbm3270ScreenSize = _ibm3270ScreenSize;
        _snapshotDoubleClickPressesEnter = _doubleClickPressesEnter;
        _snapshotFont = _font;
        _snapshotColourScheme = _colourScheme;
        _snapshotKeyMap = _keyMap;
        _snapshotFontSize = _fontSize;
        _snapshotCardReaderHost = _cardReaderHost;
        _snapshotCardReaderPort = _cardReaderPort;
        _snapshotPrinterEnabled = _printerEnabled;
        _snapshotLinePrinterPort = _linePrinterPort;
        _snapshotLinePrinterHost = _linePrinterHost;
        _snapshotPrinterOutput = _printerOutput;
        _snapshotPrinterFolder = _printerFolder;
        _snapshotPrinterDeletePdf = _printerDeletePdf;
        _snapshotPrintAction = _printAction;
        _snapshotPrinterQuietSeconds = _printerQuietSeconds;
        _snapshotPrinterLinesPerPage = _printerLinesPerPage;
        _snapshotPrinterAssociate = _printerAssociate;
        _snapshotPlainTn3270Only = _plainTn3270Only;
        _snapshotIbm3270LuName = _ibm3270LuName;
        _snapshotUseTls = _useTls;
        _snapshotTlsAcceptInvalidCertificate = _tlsAcceptInvalidCertificate;
        _snapshotTlsStartTls = _tlsStartTls;
        _snapshotKeepaliveSeconds = _keepaliveSeconds;
        _snapshotMvsMfEnabled = _mvsMfEnabled;
        _snapshotMvsMfUrl = _mvsMfUrl;
        _snapshotMvsMfUser = _mvsMfUser;
        _snapshotUnderlineEmptyInputFields = _underlineEmptyInputFields;
        _snapshotKeepKeysTypedWhileLocked = _keepKeysTypedWhileLocked;
        _snapshotTdv2200GraphicsBoardFitted = _tdv2200GraphicsBoardFitted;
        _snapshotTdv2215PrinterMode = _tdv2215PrinterMode;
        _snapshotTransferBufferSize = _transferBufferSize;
        _snapshotFileTransferHost = _fileTransferHost;
        _snapshotPrinterTractorPaper = _printerTractorPaper;
        _snapshotPrinterTractorColour = _printerTractorColour;
        _snapshotDeleteSendsDel = _deleteSendsDel;
        _snapshotNewLineReceive = _newLineReceive;
        _snapshotNewLineTransmit = _newLineTransmit;
        _snapshotLocalEcho = _localEcho;
        _snapshotTransmitDelayPerCharMs = _transmitDelayPerCharMs;
        _snapshotTransmitDelayPerLineMs = _transmitDelayPerLineMs;
    }

    private void ParseSize(out int width, out int height)
    {
        width = 80;
        height = 24;
        if (_size != null)
        {
            var parts = _size.Split('x');
            if (parts.Length == 2)
            {
                int.TryParse(parts[0], out width);
                int.TryParse(parts[1], out height);
            }
        }
    }

    private void NotifyAllChanged()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Protocol));
        OnPropertyChanged(nameof(Host));
        OnPropertyChanged(nameof(Port));
        OnPropertyChanged(nameof(Username));
        OnPropertyChanged(nameof(Password));
        OnPropertyChanged(nameof(EmulatorType));
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(PortName));
        OnPropertyChanged(nameof(BaudRate));
        OnPropertyChanged(nameof(DataBits));
        OnPropertyChanged(nameof(StopBitsValue));
        OnPropertyChanged(nameof(ParityValue));
        OnPropertyChanged(nameof(HandshakeValue));
        OnPropertyChanged(nameof(GatewaySelectFirstFree));
        OnPropertyChanged(nameof(ForegroundColor));
        OnPropertyChanged(nameof(BackgroundColor));
        OnPropertyChanged(nameof(Language));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(IsNew));
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
