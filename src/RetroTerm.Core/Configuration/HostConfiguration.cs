//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// Represents a saved host configuration with all connection and emulator parameters
/// </summary>
public class HostConfiguration
{
    /// <summary>
    /// Unique identifier for this configuration
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Display name for this configuration
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Host address or hostname
    /// </summary>
    public string Host { get; set; } = "localhost";

    /// <summary>
    /// Port number
    /// </summary>
    public int Port { get; set; } = 23;

    /// <summary>
    /// Connection protocol (Telnet, SSH, etc.)
    /// </summary>
    public string Protocol { get; set; } = "Telnet";

    /// <summary>
    /// Username for authentication (SSH only)
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// Password for authentication (SSH only)
    /// </summary>
    [JsonIgnore] // Don't serialize passwords for security
    public string? Password { get; set; }

    /// <summary>
    /// Terminal emulator type
    /// </summary>
    public string EmulatorType { get; set; } = "VT100";

    /// <summary>
    /// Terminal width in columns
    /// </summary>
    public int Width { get; set; } = 80;

    /// <summary>
    /// Terminal height in rows
    /// </summary>
    public int Height { get; set; } = 24;

    /// <summary>
    /// Whether the window decides how many columns and rows there are, or null to let the
    /// terminal's own profile decide.
    /// </summary>
    /// <remarks>
    /// Null is the normal value: a VT or an xterm follows the window, an ND or TDV keeps the
    /// geometry its hardware had and is zoomed instead. Set it to override that for one saved
    /// connection - false with a width of 132 is how a TDV gets SINTRAN's 132-column mode.
    /// </remarks>
    public bool? FollowWindowSize { get; set; }

    /// <summary>
    /// The EBCDIC code page of a 3270 connection by its IBM number (277 for Denmark and Norway),
    /// or null for the terminal's own default, 037. Ignored by every other terminal.
    /// </summary>
    public int? CodePage { get; set; }

    /// <summary>
    /// The screen of a 3278 connection when it is larger than its model's, as columns x rows
    /// ("100x50"), or null for the model's own. Such a screen announces IBM-DYNAMIC to the host
    /// (RFC 2355 section 7.1) and gives its size in the Query Reply. The limits are the emulator's
    /// (Ibm3270Emulator.CheckScreenSize: each dimension at least the model's, at most 16383 cells).
    /// Ignored by every other terminal.
    /// </summary>
    public string? Ibm3270ScreenSize { get; set; }

    /// <summary>
    /// What a double click on a 3270 screen does: true or null moves the cursor there and presses
    /// Enter (as IBM's tnz does), false selects the word (as wc3270 and x3270 do). Ronny,
    /// 23 November 2026: a setting per connection. Ignored by every other terminal.
    /// </summary>
    public bool? DoubleClickPressesEnter { get; set; }

    /// <summary>
    /// The font the screen is drawn in, by the name TerminalFontChoices gives it ("TrueType",
    /// "IBM 3191", "TDV 2200 ROM", "TDV 2215 ROM"), or null for the terminal's default: TrueType,
    /// except a TDV 2200 or 2215, which draws in its own ROM font. Ronny, 29 November 2026: a
    /// setting per connection for every terminal type. A 3270 connection saved before the setting
    /// existed is given "IBM 3191" once, by the settings migration to version 2, so it keeps the
    /// look it had.
    /// </summary>
    public string? Font { get; set; }

    /// <summary>
    /// The colour scheme a 3270 display is drawn in, by its name in Ibm3270ColourSchemes ("IBM 3279 bright", "IBM 3279 soft",
    /// "Reverse", "Green screen two-tone", "Green screen shaded", "Amber", "Background only", or a user scheme; the old names "IBM 3279" and "Green screen" still read as bright and two-tone), or null for the rule in
    /// Ibm3270ColourSchemes.Choose: IBM 3279, or Background only when the connection saved a
    /// background of its own. Ronny, 30 November 2026. Ignored by every other terminal.
    /// </summary>
    public string? ColourScheme { get; set; }

    /// <summary>
    /// The 3270 key map, which PC key presses which 3270 key, by its name in Ibm3270KeyMaps
    /// ("RetroTerm default", "x3270 / wc3270 style", or a user map), or null for RetroTerm
    /// default. Ronny, 30 November 2026. Ignored by every other terminal.
    /// </summary>
    public string? KeyMap { get; set; }

    /// <summary>
    /// The size the outline font is drawn at, in pixels, or null for TerminalFontChoices.DefaultSize.
    /// Ronny, 30 November 2026. Not used by the dot fonts (IBM 3191, the TDV ROMs), which are
    /// scaled by whole pixels.
    /// </summary>
    public double? FontSize { get; set; }

    /// <summary>
    /// The host of the card reader that SUBMIT sends a job to, or null for the connection's own
    /// host. Hercules has a card reader that listens on a TCP port (on TK5, device 00C, port
    /// 3505); the text that arrives there is read as a deck of cards and run by MVS as a job.
    /// Ronny, 22 November 2026.
    /// </summary>
    public string? CardReaderHost { get; set; }

    /// <summary>
    /// The TCP port of the card reader that SUBMIT sends a job to, or null when this connection
    /// has none; SUBMIT then refuses and says where to set it. There is no default port: it is
    /// whatever the Hercules configuration says, and that differs between systems.
    /// </summary>
    public int? CardReaderPort { get; set; }

    /// <summary>
    /// IBM 3287 printer connections only: where each print job goes, "Text", "PDF" or "Printer"
    /// (the PDF handed to the system print command). Null is a text file. Ronny, 23 November 2026.
    /// </summary>
    public string? PrinterOutput { get; set; }

    /// <summary>
    /// IBM 3287 printer connections only: the folder for the job files; null for the RetroTerm
    /// print folder set in Preferences (PrintJobFiles.DefaultFolder).
    /// </summary>
    public string? PrinterFolder { get; set; }

    /// <summary>
    /// IBM 3287 printer connections with printer output only: true deletes the PDF after it was
    /// handed to the printer; null or false keeps it in the folder.
    /// </summary>
    public bool? PrinterDeletePdf { get; set; }

    /// <summary>
    /// What happens once a print PDF is made, for every terminal type: Ask (a window offers Open,
    /// Print and Cancel), PdfOnly or PdfAndPrint (ConnectionFactory.PrintActions). Null is Ask, the
    /// default (Ronny, 30 November 2026).
    /// </summary>
    public string? PrintAction { get; set; }

    /// <summary>
    /// IBM 3287 printer connections only: seconds with no data that end a print job (as pr3287
    /// -eojtimeout); null for 5, 0 for never.
    /// </summary>
    public int? PrinterQuietSeconds { get; set; }

    /// <summary>
    /// IBM 3287 printer connections only: the display LU whose partner printer TN3270E asks for
    /// (RFC 2355 section 7.1.3, ASSOCIATE); null to ask for any printer.
    /// </summary>
    public string? PrinterAssociate { get; set; }

    /// <summary>
    /// TN3270 connections only: true refuses TN3270E and speaks plain TN3270 only (RFC 1576), for
    /// a host whose TN3270E is broken; null, the default, takes TN3270E when the host offers it.
    /// Stored as true or null, the way the window's other ticks are.
    /// </summary>
    public bool? PlainTn3270Only { get; set; }

    /// <summary>
    /// TN3270 connections only: the LU or device the display or printer asks for, sent as
    /// type@name (RFC 1646; a Hercules device number or group name on TK5) and in TN3270E as
    /// CONNECT (RFC 2355 section 7.1.2); null for any free one.
    /// </summary>
    public string? Ibm3270LuName { get; set; }

    /// <summary>
    /// Telnet and TN3270 connections: true makes the connection TLS from its first byte
    /// (implicit TLS, as on port 992); null or false for a plain connection.
    /// </summary>
    public bool? UseTls { get; set; }

    /// <summary>
    /// With <see cref="UseTls"/>: true starts as plain telnet on the ordinary port and switches to
    /// TLS when the host agrees (telnet STARTTLS, option 46); null or false for TLS from the first
    /// byte. A connection saved before 1 December 2026 has no value here, so its tls=true keeps
    /// meaning TLS from the first byte.
    /// </summary>
    public bool? TlsStartTls { get; set; }

    /// <summary>
    /// With <see cref="UseTls"/>: true goes on with a certificate that fails the check
    /// (self-signed, expired, another name); null or false refuses it with the reason and the
    /// fingerprint.
    /// </summary>
    public bool? TlsAcceptInvalidCertificate { get; set; }

    /// <summary>
    /// Telnet and TN3270 connections: seconds between telnet NOPs (IAC NOP, RFC 854) while the
    /// connection is open, 10 to 3600, or 0 for no keepalive. Null means nothing was chosen and
    /// the connection gets TelnetKeepalive.DefaultSeconds (240, Ronny's decision of 30 November
    /// 2026); off is therefore stored as 0, so it survives a save and a load.
    /// </summary>
    public int? KeepaliveSeconds { get; set; }

    /// <summary>
    /// TN3270 display connections only: true when this host also has mvsMF (the z/OSMF-style REST
    /// service for MVS 3.8J, docs\spec\IBM3270\MVSMF.md) for files and jobs; null when it has not.
    /// Stored as true or null, the way the window's other ticks are.
    /// </summary>
    public bool? MvsMfEnabled { get; set; }

    /// <summary>
    /// The mvsMF address, for example http://localhost:8080 (the scheme, host and port only, no
    /// path); null when none is set.
    /// </summary>
    public string? MvsMfUrl { get; set; }

    /// <summary>
    /// The user ID mvsMF logs in with. Only the name is kept: no password is ever saved here, it is
    /// asked for when mvsMF is used. Null when none is set.
    /// </summary>
    public string? MvsMfUser { get; set; }

    /// <summary>
    /// TN3270 displays only: true draws the underscore across the empty (blank or null) positions
    /// of an unprotected field whose highlight is underscore, not only under its characters
    /// (Ronny, 30 November 2026; Ibm3270Emulator, IUnderlineEmptyInputTerminal). Protected fields
    /// are unchanged. Null, the default, is off, so an older saved connection draws as before.
    /// </summary>
    public bool? Ibm3270UnderlineEmptyInputFields { get; set; }

    /// <summary>
    /// TN3270 displays only: the IND$FILE transfer buffer size in bytes, 2048 to 32639
    /// (HostFileTransferSettings; Ronny, 30 November 2026). Null, the default, is 16384, what
    /// RetroTerm always used before it was a setting.
    /// </summary>
    public int? Ibm3270TransferBufferSize { get; set; }

    /// <summary>
    /// TN3270 displays only: the kind of host IND$FILE runs on, "tso", "cms" or "cics"
    /// (RetroTerm.Core.Transfer.HostFileTransferHosts; Ronny, 30 November 2026). It decides how a
    /// file transfer writes its command and which screen counts as ready. Null, the default, is
    /// TSO, what RetroTerm always used before it was a setting.
    /// </summary>
    public string? Ibm3270FileTransferHost { get; set; }

    /// <summary>
    /// TN3270 displays only: true keeps the keys typed while the keyboard waits on the host and
    /// types them, in order, when it unlocks (Ronny, 30 November 2026; Ibm3270Emulator,
    /// ITypeAheadTerminal). Null, the default, throws them away as a real 3278 does, so an older
    /// saved connection behaves as before.
    /// </summary>
    public bool? Ibm3270KeepKeysTypedWhileLocked { get; set; }

    /// <summary>
    /// TDV 2200 only: false makes the terminal behave as one without the graphics board (the TD720
    /// option), so it does not answer the board's identify request ESC " 17 h. Null, the default,
    /// means fitted (Ronny, 5 December 2026; TDV2200Emulator.GraphicsBoardFitted).
    /// </summary>
    public bool? Tdv2200GraphicsBoardFitted { get; set; }

    /// <summary>
    /// IBM 3287 printer connections, PDF only: a new sheet after this many lines as well as on a
    /// Form Feed; null for a new sheet only on a Form Feed. TK5 needs 56 (Ronny, 23 November 2026).
    /// </summary>
    public int? PrinterLinesPerPage { get; set; }

    /// <summary>
    /// Printer only: switched on in the printer setup, so RetroTerm opens it at start and connects
    /// it again when the host drops it (Ronny, 13 December 2026). Null or false is off.
    /// </summary>
    /// <remarks>
    /// On a TN3270 display connection this is the switch of its IBM 1403 line printer
    /// (<see cref="LinePrinterPort"/>); the display itself is never opened by it.
    /// </remarks>
    public bool? PrinterEnabled { get; set; }

    /// <summary>
    /// TN3270 displays only: the TCP port of the IBM 1403 line printer that belongs to this
    /// connection's host, or null when it has none. A Hercules or RetroCore System/370 printer
    /// listens on that port (docs\spec\IBM3270\LINE-PRINTER.md). Ronny, 14 December 2026: the line
    /// printer is a property of the saved 3270 connection, not a connection of its own.
    /// </summary>
    public int? LinePrinterPort { get; set; }

    /// <summary>
    /// The host of the line printer of <see cref="LinePrinterPort"/>, or null for the connection's
    /// own host.
    /// </summary>
    public string? LinePrinterHost { get; set; }

    /// <summary>
    /// IBM 3287 printer connections, PDF only: true draws each sheet as tractor feed paper.
    /// </summary>
    public bool? PrinterTractorPaper { get; set; }

    /// <summary>
    /// IBM 3287 printer connections, PDF only: "Blue" or "Green" bands; null is blue.
    /// </summary>
    public string? PrinterTractorColour { get; set; }

    /// <summary>
    /// Maximum scrollback lines
    /// </summary>
    public int MaxScrollback { get; set; } = 1000;

    /// <summary>
    /// Additional emulator-specific settings
    /// </summary>
    public Dictionary<string, object> EmulatorSettings { get; set; } = new();

    /// <summary>
    /// Additional connection-specific settings
    /// </summary>
    public Dictionary<string, object> ConnectionSettings { get; set; } = new();

    /// <summary>
    /// When this configuration was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this configuration was last used
    /// </summary>
    public DateTime LastUsedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Number of times this configuration has been used
    /// </summary>
    public int UseCount { get; set; } = 0;

    /// <summary>
    /// Whether this configuration is marked as favorite
    /// </summary>
    public bool IsFavorite { get; set; } = false;

    /// <summary>
    /// Tags for categorizing configurations
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// Notes about this configuration
    /// </summary>
    public string? Notes { get; set; }

    // Per-connection terminal colors (hex strings like "#00FF88")
    public string? ForegroundColor { get; set; }
    public string? BackgroundColor { get; set; }

    /// <summary>
    /// Whether this connection draws as a SINGLE-PHOSPHOR screen: the sixteen ANSI colours
    /// collapsed onto one hue, arriving as sixteen brightnesses the way a one-gun CRT had no
    /// choice but to show them.
    ///
    /// A SEPARATE FIELD RATHER THAN SOMETHING INFERRED FROM THE COLOURS, because it cannot be
    /// inferred: "Amber" and "Amber (single phosphor)" carry byte-for-byte identical foreground
    /// and background hex. The only thing that separates them is this flag.
    ///
    /// Defaults to false, so every connection saved before this existed keeps drawing exactly as
    /// it did. That is what makes reading an old file safe without a migration step.
    /// </summary>
    public bool SinglePhosphor { get; set; }


    // Terminal language for character set selection
    public string Language { get; set; } = "Norwegian";

    // Event hook scripts (names from the script library, scripts in the settings folder, RetroTerm.Core.Storage.DataFolders).
    // OnConnectScript runs against the session right after this connection is
    // established (auto-login); OnDisconnectScript runs when the connection DROPS
    // (remote close/failure — not on a deliberate disconnect), e.g. to reconnect.
    public string? OnConnectScript { get; set; }
    public string? OnDisconnectScript { get; set; }

    /// <summary>
    /// Automatic replies: when a rule's text appears on the screen its reply is typed (ZOC's auto
    /// reply, PLAN.md item 23). Edited in Connection, Automatic Replies; empty for none.
    /// </summary>
    public List<Protocols.AutoReplyRule> AutoReplies { get; set; } = new();

    // Gateway-specific properties
    public bool GatewaySelectFirstFree { get; set; }

    /// <summary>
    /// Whether the Backspace key sends DEL (0x7F) instead of BS (0x08).
    /// </summary>
    /// <remarks>
    /// The same choice TeraTerm offers as "Transmit DEL by: Backspace key". Which one a host wants
    /// is not guessable - it is a property of the host's line discipline, not of the keyboard - so
    /// it lives on the connection, where a SINTRAN line and a Unix login can disagree.
    /// Null means the connection has not chosen and the terminal's own default applies: DEL on
    /// a TDV, BS on a VT (TerminalProfile.BackspaceSendsDel). Until 27 September 2026 this was a
    /// plain bool defaulting to false, so every TDV connection sent BS unless somebody found the
    /// checkbox; files written before then hold false for every connection and are migrated to
    /// null once by ConfigurationManager (see SettingsVersion).
    /// </remarks>
    public bool? BackspaceSendsDel { get; set; }

    /// <summary>
    /// Which set of defaults this record was last saved under.
    /// </summary>
    /// <remarks>
    /// The numbers:
    ///  - 0 is anything written before 27 September 2026.
    ///  - 1 means the Backspace choice is null when unset, and a fixed-screen terminal has been given its own row count.
    ///  - 2 means a 3270 saved before the font setting has been given the font it was drawn in.
    ///  - 3 means a 3270 that saved a background of its own has been given the "Background only" colour scheme.
    /// ConfigurationManager.MigrateSettings raises it on load, and every save writes the current number.
    /// </remarks>
    public int SettingsVersion { get; set; }

    /// <summary>
    /// Whether the Delete key sends DEL (0x7F) instead of its escape sequence.
    /// </summary>
    /// <remarks>
    /// TeraTerm's "Transmit DEL by: Delete key". Defaults to false, so a VT-style Delete keeps
    /// sending the sequence its terminal defines.
    /// </remarks>
    public bool DeleteSendsDel { get; set; }

    /// <summary>
    /// How an incoming line ending is treated: CR, CR+LF, LF, or AUTO.
    /// </summary>
    /// <remarks>
    /// AUTO is the default and means "do what the terminal already does", which is the behaviour
    /// every existing connection has. The other three force one reading, for a host that sends a
    /// bare CR where the terminal expects both, or the reverse - the case where a listing prints
    /// down the right-hand edge or overwrites itself on one line.
    /// </remarks>
    public string NewLineReceive { get; set; } = "AUTO";

    /// <summary>
    /// What the Enter key puts on the wire: CR, CR+LF, or LF.
    /// </summary>
    /// <remarks>
    /// CR is the default and is what SINTRAN and the TDV terminals expect. A host that wants LF
    /// alone, or both, is told here rather than by changing what the key means everywhere.
    /// </remarks>
    public string NewLineTransmit { get; set; } = "CR";

    /// <summary>
    /// Whether typed characters are echoed to this terminal locally.
    /// </summary>
    /// <remarks>
    /// For a host that does not echo. Defaults to false: a host that DOES echo would otherwise
    /// show every character twice, which is the more common case here.
    /// </remarks>
    public bool LocalEcho { get; set; }

    /// <summary>
    /// Smallest gap, in milliseconds, between two consecutive bytes sent to this connection.
    /// Zero means send at full speed, which is what this program has always done.
    /// </summary>
    /// <remarks>
    /// <para><b>Why a terminal ever needs to slow down</b></para>
    /// A real terminal is paced by a person's fingers; this one sends a whole line as one burst
    /// with no gap at all. Hardware that polls its UART in software, rather than taking an
    /// interrupt per character, can miss bytes at that rate - the character is overwritten before
    /// the poll comes round again. The ND-120's emulated period UART showed exactly this, and it
    /// is the reason a "li-fi" typed by a script arrived as "HF".
    /// <para><b>Per connection, not global</b></para>
    /// It belongs to the far end. One machine needing 20 ms a character is no reason to throttle
    /// a telnet session in the next tab, and both are normally open at once.
    /// </remarks>
    public int TransmitDelayPerCharMs { get; set; }

    /// <summary>
    /// Extra pause, in milliseconds, after a line ending is sent. Zero means no extra pause.
    /// </summary>
    /// <remarks>
    /// Added ON TOP of the per-character delay, and applied after a CR or an LF. This is the one
    /// that matters for a host which does real work when a line arrives - echoing a prompt,
    /// opening a file - and drops whatever is sent while it is busy.
    /// </remarks>
    public int TransmitDelayPerLineMs { get; set; }

    // Serial-specific properties
    public string? PortName { get; set; }
    public int BaudRate { get; set; } = 9600;
    public int DataBits { get; set; } = 8;
    public int StopBitsValue { get; set; } = 1;
    public int ParityValue { get; set; } = 0;
    public int HandshakeValue { get; set; } = 0;

    /// <summary>
    /// Creates a copy of this configuration with a new ID
    /// </summary>
    public HostConfiguration Clone()
    {
        return new HostConfiguration
        {
            Id = Guid.NewGuid().ToString(),
            Name = $"{Name} (Copy)",
            Host = Host,
            Port = Port,
            Protocol = Protocol,
            Username = Username,
            Password = Password,
            EmulatorType = EmulatorType,
            Width = Width,
            Height = Height,
            MaxScrollback = MaxScrollback,
            EmulatorSettings = new Dictionary<string, object>(EmulatorSettings),
            ConnectionSettings = new Dictionary<string, object>(ConnectionSettings),
            CreatedAt = DateTime.UtcNow,
            LastUsedAt = DateTime.UtcNow,
            UseCount = 0,
            IsFavorite = IsFavorite,
            Tags = new List<string>(Tags),
            Notes = Notes,
            ForegroundColor = ForegroundColor,
            BackgroundColor = BackgroundColor,
            SinglePhosphor = SinglePhosphor,
            Language = Language,
            GatewaySelectFirstFree = GatewaySelectFirstFree,
            AutoReplies = Protocols.AutoReplyRule.CopyList(AutoReplies) ?? new List<Protocols.AutoReplyRule>(),
            BackspaceSendsDel = BackspaceSendsDel,
            DeleteSendsDel = DeleteSendsDel,
            CodePage = CodePage,
            Ibm3270ScreenSize = Ibm3270ScreenSize,
            DoubleClickPressesEnter = DoubleClickPressesEnter,
            Font = string.IsNullOrWhiteSpace(Font) ? null : Font!.Trim(),
            ColourScheme = string.IsNullOrWhiteSpace(ColourScheme) ? null : ColourScheme!.Trim(),
            KeyMap = string.IsNullOrWhiteSpace(KeyMap) ? null : KeyMap!.Trim(),
            FontSize = FontSize,
            CardReaderHost = CardReaderHost,
            CardReaderPort = CardReaderPort,
            PrinterOutput = PrinterOutput,
            PrinterFolder = PrinterFolder,
            PrinterDeletePdf = PrinterDeletePdf,
            PrintAction = PrintAction,
            PrinterQuietSeconds = PrinterQuietSeconds,
            PrinterLinesPerPage = PrinterLinesPerPage,
            PrinterTractorPaper = PrinterTractorPaper,
            PrinterTractorColour = PrinterTractorColour,
            PrinterEnabled = PrinterEnabled,
            LinePrinterPort = LinePrinterPort,
            LinePrinterHost = LinePrinterHost,
            PrinterAssociate = PrinterAssociate,
            PlainTn3270Only = PlainTn3270Only,
            Ibm3270LuName = Ibm3270LuName,
            UseTls = UseTls,
            TlsStartTls = TlsStartTls,
            TlsAcceptInvalidCertificate = TlsAcceptInvalidCertificate,
            KeepaliveSeconds = KeepaliveSeconds,
            MvsMfEnabled = MvsMfEnabled,
            MvsMfUrl = MvsMfUrl,
            MvsMfUser = MvsMfUser,
            Ibm3270UnderlineEmptyInputFields = Ibm3270UnderlineEmptyInputFields,
            Ibm3270TransferBufferSize = Ibm3270TransferBufferSize,
            Ibm3270FileTransferHost = Ibm3270FileTransferHost,
            Ibm3270KeepKeysTypedWhileLocked = Ibm3270KeepKeysTypedWhileLocked,
            Tdv2200GraphicsBoardFitted = Tdv2200GraphicsBoardFitted,
            NewLineReceive = NewLineReceive,
            NewLineTransmit = NewLineTransmit,
            LocalEcho = LocalEcho,
            TransmitDelayPerCharMs = TransmitDelayPerCharMs,
            TransmitDelayPerLineMs = TransmitDelayPerLineMs,
            PortName = PortName,
            BaudRate = BaudRate,
            DataBits = DataBits,
            StopBitsValue = StopBitsValue,
            ParityValue = ParityValue,
            HandshakeValue = HandshakeValue
        };
    }

    /// <summary>
    /// Converts this HostConfiguration to ConnectionParameters for the ConnectionFactory.
    /// Single source of truth for HostConfiguration → ConnectionParameters mapping.
    /// </summary>
    public Protocols.ConnectionFactory.ConnectionParameters ToConnectionParameters()
    {
        return new Protocols.ConnectionFactory.ConnectionParameters
        {
            Protocol = Protocols.ConnectionFactory.ParseProtocolType(Protocol),
            Host = Host,
            Port = Port,
            Username = string.IsNullOrWhiteSpace(Username) ? null : Username,
            Password = string.IsNullOrWhiteSpace(Password) ? null : Password,
            EmulatorType = EmulatorType ?? "VT100",
            Width = Width,
            Height = Height,
            // Auto resize. Missing here until 28 November 2026, so a stored connection opened by
            // CONNECT name=..., terminal_open name=... or the favourites menu lost its setting;
            // only the Connect button in Manage Connections (which builds its parameters from the
            // form) honoured it.
            FollowWindowSize = FollowWindowSize,
            ConnectionName = Name,
            AutoReplies = AutoReplies.Count == 0 ? null : Protocols.AutoReplyRule.CopyList(AutoReplies),
            PortName = PortName,
            BaudRate = BaudRate,
            DataBits = DataBits,
            StopBitsValue = StopBitsValue,
            ParityValue = ParityValue,
            HandshakeValue = HandshakeValue,
            GatewaySelectFirstFree = GatewaySelectFirstFree,
            ForegroundColor = string.IsNullOrWhiteSpace(ForegroundColor) ? null : ForegroundColor,
            BackgroundColor = string.IsNullOrWhiteSpace(BackgroundColor) ? null : BackgroundColor,
            Language = Language,
            BackspaceSendsDel = BackspaceSendsDel,
            DeleteSendsDel = DeleteSendsDel,
            CodePage = CodePage,
            Ibm3270ScreenSize = string.IsNullOrWhiteSpace(Ibm3270ScreenSize) ? null : Ibm3270ScreenSize.Trim(),
            DoubleClickPressesEnter = DoubleClickPressesEnter,
            Font = string.IsNullOrWhiteSpace(Font) ? null : Font!.Trim(),
            ColourScheme = string.IsNullOrWhiteSpace(ColourScheme) ? null : ColourScheme!.Trim(),
            KeyMap = string.IsNullOrWhiteSpace(KeyMap) ? null : KeyMap!.Trim(),
            FontSize = FontSize,
            CardReaderHost = string.IsNullOrWhiteSpace(CardReaderHost) ? null : CardReaderHost.Trim(),
            CardReaderPort = CardReaderPort,
            PrinterOutput = PrinterOutput,
            PrinterFolder = PrinterFolder,
            PrinterDeletePdf = PrinterDeletePdf,
            PrintAction = PrintAction,
            PrinterQuietSeconds = PrinterQuietSeconds,
            PrinterLinesPerPage = PrinterLinesPerPage,
            PrinterTractorPaper = PrinterTractorPaper,
            PrinterTractorColour = PrinterTractorColour,
            PrinterAssociate = string.IsNullOrWhiteSpace(PrinterAssociate) ? null : PrinterAssociate.Trim(),
            PlainTn3270Only = PlainTn3270Only == true,
            Ibm3270LuName = string.IsNullOrWhiteSpace(Ibm3270LuName) ? null : Ibm3270LuName.Trim(),
            UseTls = UseTls == true,
            TlsAcceptInvalidCertificate = UseTls == true && TlsAcceptInvalidCertificate == true,
            TlsStartTls = UseTls == true && TlsStartTls == true,
            KeepaliveSeconds = KeepaliveSeconds ?? RetroTerm.Core.Protocols.TelnetKeepalive.DefaultSeconds,
            MvsMfEnabled = MvsMfEnabled == true,
            MvsMfUrl = string.IsNullOrWhiteSpace(MvsMfUrl) ? null : MvsMfUrl.Trim(),
            MvsMfUser = string.IsNullOrWhiteSpace(MvsMfUser) ? null : MvsMfUser.Trim(),
            Ibm3270UnderlineEmptyInputFields = Ibm3270UnderlineEmptyInputFields == true,
            Ibm3270TransferBufferSize = Ibm3270TransferBufferSize ?? RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize,
            Ibm3270FileTransferHost = RetroTerm.Core.Transfer.HostFileTransferHosts.Name(RetroTerm.Core.Transfer.HostFileTransferHosts.FromStored(Ibm3270FileTransferHost)),
            Ibm3270KeepKeysTypedWhileLocked = Ibm3270KeepKeysTypedWhileLocked == true,
            Tdv2200GraphicsBoardFitted = Tdv2200GraphicsBoardFitted != false,
            NewLineReceive = string.IsNullOrWhiteSpace(NewLineReceive) ? "AUTO" : NewLineReceive,
            NewLineTransmit = string.IsNullOrWhiteSpace(NewLineTransmit) ? "CR" : NewLineTransmit,
            LocalEcho = LocalEcho,
            // Negative is meaningless and would throw inside Task.Delay - clamp rather than trust
            // a hand-edited file.
            TransmitDelayPerCharMs = TransmitDelayPerCharMs < 0 ? 0 : TransmitDelayPerCharMs,
            TransmitDelayPerLineMs = TransmitDelayPerLineMs < 0 ? 0 : TransmitDelayPerLineMs,
            OnConnectScript = string.IsNullOrWhiteSpace(OnConnectScript) ? null : OnConnectScript,
            OnDisconnectScript = string.IsNullOrWhiteSpace(OnDisconnectScript) ? null : OnDisconnectScript
        };
    }

    /// <summary>
    /// Updates the last used timestamp and increments use count
    /// </summary>
    public void MarkAsUsed()
    {
        LastUsedAt = DateTime.UtcNow;
        UseCount++;
    }

    /// <summary>
    /// Gets a display string for this configuration
    /// </summary>
    public override string ToString()
    {
        return $"{Name} ({ToConnectionParameters().DisplayName} via {Protocol})";
    }
}
