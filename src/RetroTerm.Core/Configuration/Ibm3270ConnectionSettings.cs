//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Configuration
{
    /// <summary>
    /// The two 3270 choices a script or an MCP call can make for a connection - which IBM 3278
    /// model, and which EBCDIC code page - declared once for CONNECT, CONNSAVE and terminal_open.
    /// </summary>
    /// <remarks>
    /// The allowed words come from the tables the Manage Connections window uses:
    /// ConnectionFactory.Ibm3270Displays (the terminal and size boxes' displays) and
    /// ConnectionFactory.Ibm3270CodePageNumbers (RetroIO's CodePage.All, the code page box).
    /// The screen size of a 3278 is its model (RFC 1576 section 4), so the model is also the
    /// screen-size choice; width and height do not apply to one. A screen LARGER than the model's
    /// is the screen_size argument (<see cref="CheckScreenSize"/>, 24 November 2026), held to the
    /// emulator's own limits; the host is then told IBM-DYNAMIC (RFC 2355 section 7.1).
    /// </remarks>
    public static class Ibm3270ConnectionSettings
    {
        /// <summary>
        /// The name of the model argument.
        /// </summary>
        public const string ModelArgument = "model";

        /// <summary>
        /// The name of the code page argument.
        /// </summary>
        public const string CodePageArgument = "codepage";

        /// <summary>
        /// The model argument, with every 3270 display as its words (ConnectionFactory.Ibm3270Displays).
        /// </summary>
        /// <returns>
        /// A new parameter description.
        /// </returns>
        public static CommandParameter ModelParameter()
        {
            return new CommandParameter(ModelArgument, CommandParameterType.String, required: false, defaultValue: null,
                "TN3270 only: the IBM 3270 display, which also fixes the screen - IBM-3278-2 or IBM-3279-2 (80x24), "
                + "IBM-3278-3 or IBM-3279-3 (80x32), IBM-3278-4 or IBM-3279-4 (80x43), IBM-3278-5 or IBM-3279-5 (132x27), "
                + "IBM-3277-2 (80x24, the 1971 display with three indicator lights and upper case only), IBM-3179-2 (80x24) "
                + "or IBM-3180-2 (132x27). The 3278 and 3279 tell the host their name with -E (the extended data stream); "
                + "the 3277, 3179 and 3180 cannot, and TK5's TSO is known to misbehave without -E. The default is IBM-3278-2",
                allowedValues: ConnectionFactory.Ibm3270Displays);
        }

        /// <summary>
        /// The code page argument, with every base code page RetroIO knows as its words.
        /// </summary>
        /// <returns>
        /// A new parameter description.
        /// </returns>
        public static CommandParameter CodePageParameter()
        {
            return new CommandParameter(CodePageArgument, CommandParameterType.String, required: false, defaultValue: null,
                "TN3270 only: the EBCDIC code page by its IBM number (277 for Denmark and Norway); "
                + "the default is 37 (USA, Canada). One of: " + string.Join(", ", ConnectionFactory.Ibm3270CodePageNumbers),
                allowedValues: ConnectionFactory.Ibm3270CodePageNumbers);
        }

        /// <summary>
        /// The name of the screen size argument.
        /// </summary>
        public const string ScreenSizeArgument = "screen_size";

        /// <summary>
        /// The screen size argument: a 3278 screen larger than its model's, as columns x rows.
        /// </summary>
        /// <returns>
        /// A new parameter description.
        /// </returns>
        public static CommandParameter ScreenSizeParameter()
        {
            return new CommandParameter(ScreenSizeArgument, CommandParameterType.String, required: false, defaultValue: null,
                "TN3270 display only: a screen larger than the model's, as columns x rows, such as 100x50; "
                + "the host is then told IBM-DYNAMIC and reads the size from the Query Reply. Each side at least "
                + "the model's, at most " + MaximumScreenCells.ToString(CultureInfo.InvariantCulture)
                + " cells; empty or the model's own size means the model's own screen (the default)");
        }

        // The emulator's cell limit, Ibm3270Emulator.MaximumCells (14-bit buffer addresses), for
        // the help text only; the check itself is the emulator's (ConnectionFactory.CheckIbm3270ScreenSize).
        private const int MaximumScreenCells = 0x3FFF;

        /// <summary>
        /// Checks a screen size against the protocol, the terminal and the emulator's own limits
        /// (ConnectionFactory.CheckIbm3270ScreenSize, which asks Ibm3270Emulator.CheckScreenSize),
        /// and works out what to store. The one rule for terminal_open, CONNECT and CONNSAVE.
        /// </summary>
        /// <param name="protocol">
        /// The protocol the connection uses.
        /// </param>
        /// <param name="terminal">
        /// The terminal the connection uses (a 3278 model, or IBM-3287-1), or null for the
        /// protocol's default, the model 2.
        /// </param>
        /// <param name="text">
        /// The screen_size argument, or null when it was not given.
        /// </param>
        /// <param name="screenSize">
        /// What to store: such as "100x50", or null for the model's own screen (the argument was
        /// empty, or the model's own size).
        /// </param>
        /// <returns>
        /// Null when it fits, else what is wrong, naming the argument.
        /// </returns>
        public static string? CheckScreenSize(ConnectionFactory.ProtocolType protocol, string? terminal, string? text, out string? screenSize)
        {
            screenSize = null;
            if (text == null)
            {
                return null;
            }

            if (protocol != ConnectionFactory.ProtocolType.TN3270)
            {
                return "'" + ScreenSizeArgument + "' only applies with protocol=tn3270";
            }

            if (string.Equals(terminal, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
            {
                return "'" + ScreenSizeArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
            }

            if (text.Trim().Length == 0)
            {
                return null;
            }

            string model = ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, terminal);
            string? problem = ConnectionFactory.CheckIbm3270ScreenSize(model, text, out int columns, out int rows);
            if (problem != null)
            {
                return "'" + ScreenSizeArgument + "' " + text.Trim() + " for " + model + ": " + problem;
            }

            string size = TerminalSizeChoices.Format(columns, rows);
            screenSize = size == ModelScreen(model) ? null : size;
            return null;
        }

        /// <summary>
        /// A tab's 3278 written the way a connection stores it: the model's name and, when the
        /// screen is larger than the model's, that screen. CONNECT keeps the tab's terminal, so
        /// this is what it tells the host and what a model or screen_size it is given must match.
        /// </summary>
        /// <param name="terminal">
        /// The tab's terminal.
        /// </param>
        /// <param name="model">
        /// Such as "IBM-3278-2".
        /// </param>
        /// <param name="screenSize">
        /// Such as "100x50", or null for the model's own screen.
        /// </param>
        public static void Describe(IModelScreenTerminal terminal, out string model, out string? screenSize)
        {
            if (terminal == null) throw new ArgumentNullException(nameof(terminal));
            model = terminal.DisplayName;
            screenSize = terminal.IsOversize ? TerminalSizeChoices.Format(terminal.AlternateScreenColumns, terminal.AlternateScreenRows) : null;
        }

        /// <summary>
        /// A screen as a person reads it: "100x50" or "80x24 (the model's own)".
        /// </summary>
        /// <param name="model">
        /// The model, such as "IBM-3278-2".
        /// </param>
        /// <param name="screenSize">
        /// The larger screen, or null for the model's own.
        /// </param>
        /// <returns>
        /// The text.
        /// </returns>
        public static string ScreenText(string model, string? screenSize)
        {
            return screenSize ?? ModelScreen(model) + " (the model's own)";
        }

        // A 3278 model's own screen, columns x rows, from the model table.
        private static string ModelScreen(string model)
        {
            int index = Array.IndexOf(ConnectionFactory.Ibm3270Displays, model);
            return index < 0 ? string.Empty : ConnectionFactory.Ibm3270DisplaySizes[index];
        }

        /// <summary>
        /// Checks a model and a code page against the protocol and the chosen terminal, and
        /// works out what they mean.
        /// </summary>
        /// <param name="protocol">
        /// The protocol the connection will use.
        /// </param>
        /// <param name="emulator">
        /// The terminal named with the emulator argument, or null when none was given.
        /// </param>
        /// <param name="model">
        /// The model argument, or null. Already one of the allowed words.
        /// </param>
        /// <param name="codePage">
        /// The code page argument, or null. Already one of the allowed words.
        /// </param>
        /// <param name="terminal">
        /// The terminal to use: the model in its own spelling when one was given, else the emulator.
        /// </param>
        /// <param name="codePageNumber">
        /// The code page as a number, or null when none was given.
        /// </param>
        /// <returns>
        /// Null when they fit together, else what is wrong, naming the argument.
        /// </returns>
        public static string? Check(ConnectionFactory.ProtocolType protocol, string? emulator, string? model, string? codePage,
            out string? terminal, out int? codePageNumber)
        {
            terminal = emulator;
            codePageNumber = null;
            if (model == null && codePage == null)
            {
                return null;
            }

            if (protocol != ConnectionFactory.ProtocolType.TN3270)
            {
                return "'" + (model != null ? ModelArgument : CodePageArgument) + "' only applies with protocol=tn3270";
            }

            if (model != null)
            {
                // The model names the terminal; an emulator argument that names another one is a
                // contradiction to refuse, not a choice to make for the caller.
                string spelled = ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, model);
                if (emulator != null && !string.Equals(emulator, spelled, StringComparison.OrdinalIgnoreCase))
                {
                    return "'" + ModelArgument + "' is " + spelled + " but 'emulator' is " + emulator + " - give one of them";
                }

                terminal = spelled;
            }

            if (codePage != null)
            {
                if (string.Equals(terminal, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
                {
                    return "'" + CodePageArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                codePageNumber = int.Parse(codePage, NumberStyles.None, CultureInfo.InvariantCulture);
            }

            return null;
        }

        /// <summary>
        /// Puts a connection's code page on a session's terminal, on the session's thread
        /// (SessionPump.cs, the thread rule), through the same ICodePageTerminal.SetCodePage the
        /// CODEPAGE command uses.
        /// </summary>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <param name="codePage">
        /// The code page number, or null to leave the terminal on its own default (37).
        /// </param>
        /// <returns>
        /// Null when it was set or there was nothing to set, else the terminal's reason for refusing.
        /// </returns>
        public static Task<string?> ApplyCodePageAsync(TerminalSession session, int? codePage)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (codePage is not int number)
            {
                return Task.FromResult<string?>(null);
            }

            if (session.Emulator is not ICodePageTerminal terminal)
            {
                return Task.FromResult<string?>("this terminal (" + session.Emulator.GetType().Name + ") has no EBCDIC code page");
            }

            return session.RunOnSessionThreadAsync(() => terminal.SetCodePage(number));
        }

        // ------------------------------------------------------------------------------------
        // The rest of the per-connection 3270 settings (PLAN.md, "Every 3270 feature reachable
        // over MCP"): what a double click does, the card reader SUBMIT sends to, and the 3287
        // printer's Printer tab. Declared here once, for CONNECT, CONNSAVE and terminal_open, with
        // the words and ranges the Manage Connections window takes.
        // ------------------------------------------------------------------------------------

        /// <summary>
        /// The name of the double-click argument.
        /// </summary>
        public const string DoubleClickArgument = "doubleclick";

        /// <summary>
        /// The double-click word for moving the cursor there and pressing Enter (the default).
        /// </summary>
        public const string DoubleClickEnter = "enter";

        /// <summary>
        /// The double-click word for selecting the word under the pointer.
        /// </summary>
        public const string DoubleClickSelect = "select";

        /// <summary>
        /// The double-click words, in the order the window's double-click box lists its two
        /// entries (ManageConnectionsWindow.DoubleClickPressesEnterText, then DoubleClickSelectsWordText).
        /// </summary>
        public static readonly string[] DoubleClickWords = { DoubleClickEnter, DoubleClickSelect };

        /// <summary>
        /// The name of the card reader port argument.
        /// </summary>
        public const string ReaderPortArgument = "reader_port";

        /// <summary>
        /// The name of the card reader host argument.
        /// </summary>
        public const string ReaderHostArgument = "reader_host";

        /// <summary>
        /// The name of the printer output argument.
        /// </summary>
        public const string PrinterOutputArgument = "printer_output";

        /// <summary>
        /// The name of the printer folder argument.
        /// </summary>
        public const string PrinterFolderArgument = "printer_folder";

        /// <summary>
        /// The name of the argument that deletes the PDF after printing.
        /// </summary>
        public const string PrinterDeletePdfArgument = "printer_delete_pdf";

        /// <summary>
        /// The name of the argument for what happens once a print PDF is made (every terminal
        /// type): Ask, PdfOnly or PdfAndPrint.
        /// </summary>
        public const string PrintActionArgument = "print_action";

        /// <summary>
        /// The name of the argument for the seconds with no data that end a print job.
        /// </summary>
        public const string PrinterQuietSecondsArgument = "printer_quiet_seconds";

        /// <summary>
        /// The name of the PDF lines per page argument.
        /// </summary>
        public const string PrinterLinesPerPageArgument = "printer_lines_per_page";

        /// <summary>
        /// The name of the tractor paper argument.
        /// </summary>
        public const string PrinterTractorArgument = "printer_tractor";

        /// <summary>
        /// The name of the tractor paper band colour argument.
        /// </summary>
        public const string PrinterBandColourArgument = "printer_band_colour";

        /// <summary>
        /// The name of the argument naming the display LU whose partner printer TN3270E asks for.
        /// </summary>
        public const string PrinterAssociateArgument = "printer_associate";

        /// <summary>
        /// The name of the argument that makes a TN3270 connection refuse TN3270E.
        /// </summary>
        public const string PlainTn3270Argument = "plain_tn3270";

        /// <summary>
        /// The name of the argument naming the LU or device a TN3270 display or printer asks for.
        /// </summary>
        public const string LuNameArgument = "lu_name";

        /// <summary>
        /// The name of the argument that says whether and how a Telnet or TN3270 connection uses
        /// TLS: off, on (TLS from its first byte, implicit TLS as on port 992) or starttls (plain
        /// telnet that switches to TLS by telnet option 46). TlsTransport does both.
        /// </summary>
        public const string TlsArgument = "tls";

        /// <summary>
        /// The tls value for a plain connection.
        /// </summary>
        public const string TlsOff = "off";

        /// <summary>
        /// The tls value for TLS from the first byte (implicit TLS).
        /// </summary>
        public const string TlsOn = "on";

        /// <summary>
        /// The tls value for plain telnet that switches to TLS by STARTTLS (telnet option 46).
        /// </summary>
        public const string TlsStartTls = "starttls";

        /// <summary>
        /// Every word the tls argument takes. "true" and "false" are kept because tls was a
        /// true/false setting until 1 December 2026: true still means on, false off.
        /// </summary>
        public static readonly string[] TlsChoices = { TlsOff, TlsOn, TlsStartTls, "true", "false" };

        /// <summary>
        /// The name of the argument that makes a TLS connection go on with a certificate that
        /// fails the check (self-signed, expired, another name).
        /// </summary>
        public const string TlsAcceptInvalidArgument = "tls_accept_invalid";

        /// <summary>
        /// The name of the argument that sets the telnet keepalive of a Telnet or TN3270
        /// connection: seconds between telnet NOPs, 0 for none (TelnetKeepalive).
        /// </summary>
        public const string KeepaliveArgument = "keepalive";

        /// <summary>
        /// The name of the argument that says a TN3270 display's host also has mvsMF (the
        /// z/OSMF-style REST service for MVS 3.8J, docs\spec\IBM3270\MVSMF.md).
        /// </summary>
        public const string MvsMfArgument = "mvsmf";

        /// <summary>
        /// The name of the argument holding the mvsMF address (scheme, host and port).
        /// </summary>
        public const string MvsMfUrlArgument = "mvsmf_url";

        /// <summary>
        /// The name of the argument holding the user ID mvsMF logs in with (no password is kept).
        /// </summary>
        public const string MvsMfUserArgument = "mvsmf_user";

        /// <summary>
        /// The name of the argument that draws the underscore across the empty positions of an
        /// underlined input field (HostConfiguration.Ibm3270UnderlineEmptyInputFields).
        /// </summary>
        public const string UnderlineEmptyFieldsArgument = "underline_empty_fields";

        /// <summary>
        /// The name of the argument that keeps the keys typed while the keyboard waits on the host
        /// and plays them back when it unlocks (HostConfiguration.Ibm3270KeepKeysTypedWhileLocked).
        /// </summary>
        public const string KeepLockedKeysArgument = "keep_locked_keys";

        /// <summary>
        /// The name of the argument that says whether a TDV 2200 has its graphics board fitted
        /// (HostConfiguration.Tdv2200GraphicsBoardFitted).
        /// </summary>
        public const string GraphicsBoardArgument = "graphics_board";

        /// <summary>
        /// The name of the argument that sets a TDV 2215's Printer Mode switch
        /// (HostConfiguration.Tdv2215PrinterMode): local, remote or log.
        /// </summary>
        public const string PrinterModeArgument = "printer_mode";

        /// <summary>
        /// The name of the argument setting the IND$FILE transfer buffer size
        /// (HostConfiguration.Ibm3270TransferBufferSize).
        /// </summary>
        public const string TransferBufferSizeArgument = "transfer_buffer_size";

        /// <summary>
        /// The name of the argument setting the kind of host IND$FILE runs on
        /// (HostConfiguration.Ibm3270FileTransferHost).
        /// </summary>
        public const string TransferHostArgument = "transfer_host";

        /// <summary>
        /// The name of the argument naming the colour scheme a connection is drawn in
        /// (HostConfiguration.ColourScheme): a built-in scheme or one of the user's own, of the
        /// terminal's family (ColourSchemeCatalogue).
        /// </summary>
        public const string ColourSchemeArgument = "colour_scheme";

        // RFC 2355 7.1.1: "The length of device-names and resource-names should not exceed 8
        // bytes", NVT ASCII.
        private const int LuNameLength = 8;

        /// <summary>
        /// Reads a printer_associate value: the display LU whose partner printer TN3270E asks for.
        /// CONNSAVE and the Manage Connections window both go through here, so both refuse the
        /// same names with the same words.
        /// </summary>
        /// <param name="text">
        /// The value as typed; blank means none.
        /// </param>
        /// <param name="lu">
        /// The trimmed LU name, or null when the value is blank or refused.
        /// </param>
        /// <returns>
        /// Null when the value is usable, otherwise what is wrong with it.
        /// </returns>
        public static string? CheckPrinterAssociate(string? text, out string? lu) => CheckLuName(PrinterAssociateArgument, text, out lu);

        /// <summary>
        /// Reads an LU name: the printer_associate display, or the lu_name a display or printer
        /// asks for (type@name, RFC 1646; on Hercules a device number such as 00C2 or a group
        /// name). CONNSAVE and the Manage Connections window both go through here.
        /// </summary>
        /// <param name="argument">
        /// The argument name the messages say.
        /// </param>
        /// <param name="text">
        /// The value as typed; blank means none.
        /// </param>
        /// <param name="lu">
        /// The trimmed LU name, or null when the value is blank or refused.
        /// </param>
        /// <returns>
        /// Null when the value is usable, otherwise what is wrong with it.
        /// </returns>
        public static string? CheckLuName(string argument, string? text, out string? lu)
        {
            lu = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string name = text.Trim();
            if (name.Length > LuNameLength)
            {
                return "'" + argument + "' is an LU name of at most 8 characters (RFC 2355 section 7.1.1), got " + name;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool letterOrDigit = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
                if (!letterOrDigit && c != '@' && c != '#' && c != '$')
                {
                    // Letters, digits and the three national characters: what an SNA
                    // network name is made of (GA23-0061-2 does not hold the rule; the
                    // RFC says only "NVT ASCII"). A space or a control byte would end or
                    // break the subnegotiation.
                    return "'" + argument + "' may hold letters, digits, @, # and $ only, got " + name;
                }
            }

            lu = name;
            return null;
        }
        /// <summary>
        /// The name of the argument for the port of a 3270 connection's IBM 1403 line printer.
        /// </summary>
        public const string LinePrinterPortArgument = "line_printer_port";

        /// <summary>
        /// The name of the argument for the host of a 3270 connection's IBM 1403 line printer.
        /// </summary>
        public const string LinePrinterHostArgument = "line_printer_host";

        /// <summary>
        /// The name of the argument that switches a 3270 connection's line printer on or off.
        /// </summary>
        public const string LinePrinterArgument = "line_printer";

        /// <summary>
        /// The IBM 1403 line printer of a saved TN3270 display connection. CONNSAVE only: the
        /// printer setup of the RetroTerm window opens it, so it means nothing on a tab or a
        /// connection that is not saved.
        /// </summary>
        /// <returns>
        /// New parameter descriptions.
        /// </returns>
        public static CommandParameter[] LinePrinterParameters()
        {
            return new[]
            {
                new CommandParameter(LinePrinterPortArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "TN3270 display only: the TCP port of the host's IBM 1403 line printer, 1 to 65535; 0 means none (the default)"),
                new CommandParameter(LinePrinterHostArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 display only: the line printer's host; empty means the connection's own host (the default)"),
                new CommandParameter(LinePrinterArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TN3270 display only: true keeps the line printer connected in a tab of its own whenever the RetroTerm window is open; "
                    + "false is off (the default). Needs " + LinePrinterPortArgument),
            };
        }

        // Reads the three line printer arguments. Returns null, or what is wrong.
        private static string? ReadLinePrinter(CommandArgs args, bool isDisplay, bool hasLinePrinter, Ibm3270Choices choices)
        {
            string[] names = { LinePrinterPortArgument, LinePrinterHostArgument, LinePrinterArgument };
            for (int i = 0; i < names.Length; i++)
            {
                if (args.Contains(names[i]) && !isDisplay)
                {
                    return "'" + names[i] + "' is for a 3270 display connection (protocol=tn3270 with a display, not the "
                        + ConnectionFactory.Ibm3287 + " printer)";
                }
            }

            if (args.Contains(LinePrinterPortArgument))
            {
                int port = args.GetInt(LinePrinterPortArgument, -1);
                if (port < 0 || port > HighestPort)
                {
                    return "'" + LinePrinterPortArgument + "' must be 1 to " + HighestPort.ToString(CultureInfo.InvariantCulture)
                        + ", or 0 for no line printer, got " + args.GetString(LinePrinterPortArgument);
                }

                choices.LinePrinterPortGiven = true;
                choices.LinePrinterPort = port == 0 ? null : port;
                hasLinePrinter = port != 0;
            }

            if (args.Contains(LinePrinterHostArgument))
            {
                string? host = args.GetString(LinePrinterHostArgument);
                choices.LinePrinterHostGiven = true;
                choices.LinePrinterHost = string.IsNullOrWhiteSpace(host) ? null : host!.Trim();
            }

            if (args.Contains(LinePrinterArgument))
            {
                bool on = args.GetBool(LinePrinterArgument, false);
                if (on && !hasLinePrinter)
                {
                    return "'" + LinePrinterArgument + "' needs the printer's port: give " + LinePrinterPortArgument;
                }

                choices.LinePrinterOnGiven = true;

                // Stored the way the window's tick stores it: unticked is null.
                choices.LinePrinterOn = on ? true : null;
            }

            return null;
        }

        // The highest TCP port; the window's card reader port box takes 1 to this.
        private const int HighestPort = 65535;

        /// <summary>
        /// The settings that work on a tab that is already open (CONNECT may give them): the
        /// double click and the card reader.
        /// </summary>
        /// <returns>
        /// New parameter descriptions.
        /// </returns>
        public static CommandParameter[] TabParameters()
        {
            return new[]
            {
                new CommandParameter(DoubleClickArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 display only: what a double click does - enter (move the cursor there and press Enter, "
                    + "the default) or select (select the word)",
                    allowedValues: DoubleClickWords),
                new CommandParameter(ReaderPortArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "Telnet or TN3270: the TCP port of the host's card reader that SUBMIT sends a job to, 1 to 65535; "
                    + "0 means no card reader (the default)"),
                new CommandParameter(ReaderHostArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Telnet or TN3270: the card reader's host; empty means the connection's own host (the default)"),

                // The font, for every terminal type: the one rule is TerminalFontChoices.
                TerminalFontChoices.FontParameter(),
                TerminalFontChoices.SizeParameter(),

                // The 3270 key map (Ronny, 30 November 2026): Ibm3270KeyMaps.
                Ibm3270KeyMaps.KeyMapParameter(),

                // The colour scheme, for every terminal (Ronny, 30 November 2026). The names are
                // not an AllowedValues list: the user's own schemes come and go, and the names
                // differ by terminal family, so ReadChoices checks them against the terminal.
                new CommandParameter(ColourSchemeArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Any terminal: the colour scheme by name, built in or one of your own (Preferences, Colour schemes). "
                    + "A 3270 display takes the 3270 schemes (IBM 3279 bright, the default, IBM 3279 soft, Reverse, Green screen two-tone, "
                    + "Green screen shaded, Amber, Background only); every other terminal takes the text schemes. A name the terminal "
                    + "does not have is refused with the list"),

                // Plain TN3270 only: the connection is new on every CONNECT, so this works on an
                // open tab too.
                new CommandParameter(PlainTn3270Argument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TN3270 only, display or printer: true refuses TN3270E (answers the host's DO TN3270E with WONT, RFC 2355 section 4) "
                    + "and speaks plain TN3270 (RFC 1576) only, for a host whose TN3270E is broken; false takes TN3270E when the host offers it (the default)"),

                // The LU or device asked for, sent as type@name (RFC 1646; TK5 takes a Hercules
                // device number or group name) and as TN3270E CONNECT (RFC 2355 section 7.1.2).
                new CommandParameter(LuNameArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 only, display or printer: the LU or device to ask for, sent as type@name (RFC 1646) and in TN3270E as CONNECT "
                    + "(RFC 2355); on Hercules/TK5 a device number such as 00C2 or a group name. 1 to 8 letters or digits; empty takes any free one (the default)"),

                // TLS (Ronny, 30 November 2026): implicit TLS, the connection is TLS from its first
                // byte as on port 992, below telnet, so TN3270E and the 3287 printer get it too.
                // The connection is new on every CONNECT, so these work on an open tab as well.
                // STARTTLS (1 December 2026): the same TLS, started on the ordinary telnet port
                // by telnet option 46 (draft-altman-telnet-starttls-02) before anything else.
                new CommandParameter(TlsArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Telnet or TN3270 (display or printer): on makes the connection TLS from its first byte (implicit TLS, as on port 992); "
                    + "starttls starts as plain telnet on the ordinary port and switches to TLS when the host agrees (telnet STARTTLS, option 46), "
                    + "and fails the connect if the host refuses; off for a plain connection (the default). true and false are the old words for on and off. "
                    + "With on or starttls the host's certificate is checked against this computer's trusted authorities and the host name",
                    allowedValues: TlsChoices),
                new CommandParameter(TlsAcceptInvalidArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "With tls=true: true goes on with a certificate that fails the check (self-signed, expired, issued to another name); "
                    + "STATUS then shows its SHA-256 fingerprint and why it failed. False refuses such a certificate with the reason and the fingerprint (the default)"),

                // Telnet keepalive (PLAN item from the Vista TN3270 comparison, 30 November 2026):
                // below the 3270 layer, like TLS, so Telnet and every TN3270 connection take it.
                new CommandParameter(KeepaliveArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "Telnet or TN3270 (display or printer): seconds between telnet NOPs (IAC NOP, RFC 854) while connected, which keep an idle "
                    + "connection open through a firewall and find a dead line early. 10 to 3600, or 0 for none; "
                    + "none when not given (the default since 21 December 2026: the telnet on an ND machine does not like the NOPs)"),

                // mvsMF beside the terminal (the Protocol tab's tick, address and user ID, added
                // 30 November 2026). Declared here so CONNECT, CONNSAVE and terminal_open all take
                // them from one place (the two-surface rule in CLAUDE.md).
                new CommandParameter(MvsMfArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TN3270 display only: true says this host also has mvsMF (the z/OSMF-style REST service of MVS 3.8J) for files and jobs; "
                    + "false says it has not (the default)"),
                new CommandParameter(MvsMfUrlArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 display only: the mvsMF address, http:// or https:// with host and port only, no path (for example http://localhost:8080); "
                    + "empty means none (the default)"),
                new CommandParameter(MvsMfUserArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 display only: the user ID mvsMF logs in with; no password is ever saved, it is asked for when mvsMF is used. "
                    + "Empty means none (the default)"),

                // Underline empty input fields (Ronny, 30 November 2026): declared here with the
                // others so CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(UnderlineEmptyFieldsArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TN3270 display only: true draws the underscore across the empty (blank or null) positions of an unprotected field "
                    + "the host marked underscored, not only under its characters; protected fields are unchanged. False draws it under characters only (the default)"),

                // Keep keys typed while the keyboard is locked (Ronny, 30 November 2026): declared
                // here with the others so CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(KeepLockedKeysArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TN3270 display only: true keeps the keys typed while the keyboard waits on the host (X and the clock) and types them, "
                    + "in order, when the host unlocks it; Reset throws the kept keys away. False throws such keys away, as a real 3278 does (the default)"),

                // TDV 2200 graphics board fitted (Ronny, 5 December 2026): declared here with the
                // others so CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(GraphicsBoardArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "TDV 2200 only: true (the default) has the graphics board (TD720) fitted, so the terminal answers its identify "
                    + "request ESC \" 17 h as NOTIS-BG expects; false behaves as a terminal without the board"),

                // TDV 2215 Printer Mode (Ronny, 20 December 2026): declared here with the others so
                // CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(PrinterModeArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TDV 2215 only: the Printer Mode set-up switch, what the PRINT key does. local (the default, LOCAL/REM): PRINT "
                    + "prints the screen here and sends nothing; remote: PRINT sends CSI i and Ctrl+PRINT CSI 4 i to the host "
                    + "(with Extended Control on); log: PRINT is ignored"),

                // IND$FILE transfer buffer size (Ronny, 30 November 2026): declared here with the
                // others so CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(TransferBufferSizeArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "TN3270 display only: the IND$FILE transfer buffer size in bytes, the largest block a host file transfer moves at once, "
                    + "2048 to 32639 (IBM gives 2K to 32K; TK5 lost data at 32767). 16384 when not set (the default)"),

                // IND$FILE host type (Ronny, 30 November 2026): declared here with the others so
                // CONNECT, CONNSAVE and terminal_open take it from one place.
                new CommandParameter(TransferHostArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "TN3270 display only: the kind of host IND$FILE runs on: tso (MVS/TSO, the default), cms (VM/CMS) or cics. "
                    + "It decides how HOSTSEND, HOSTRECEIVE and the Host Files window write the command and which screen counts as ready",
                    allowedValues: RetroTerm.Core.Transfer.HostFileTransferHosts.Names)
            };
        }

        /// <summary>
        /// Reads an mvsMF address: an absolute http or https address with a host and at most a
        /// port, no path, query, fragment or login (the form the Find button writes,
        /// MvsMfDiscovery.BaseUrl).
        /// </summary>
        /// <param name="text">
        /// The value as typed; blank means none.
        /// </param>
        /// <param name="url">
        /// The trimmed address without a closing slash, or null when blank or refused.
        /// </param>
        /// <returns>
        /// Null when the value is usable, otherwise what is wrong with it.
        /// </returns>
        public static string? CheckMvsMfUrl(string? text, out string? url)
        {
            url = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string trimmed = text.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrEmpty(uri.Host))
            {
                return "'" + MvsMfUrlArgument + "' is an http:// or https:// address such as http://localhost:8080, got " + trimmed;
            }

            if (uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.UserInfo.Length != 0)
            {
                return "'" + MvsMfUrlArgument + "' takes the scheme, host and port only, no path, query or login, got " + trimmed;
            }

            url = trimmed.EndsWith('/') ? trimmed.Substring(0, trimmed.Length - 1) : trimmed;
            return null;
        }

        /// <summary>
        /// Reads an mvsMF user ID. Only a space or a control character inside it is refused: the
        /// user ID is typed on one line and goes into a login. No length rule is applied, because
        /// none was measured on mvsMF.
        /// </summary>
        /// <param name="text">
        /// The value as typed; blank means none.
        /// </param>
        /// <param name="user">
        /// The trimmed user ID, or null when blank or refused.
        /// </param>
        /// <returns>
        /// Null when the value is usable, otherwise what is wrong with it.
        /// </returns>
        public static string? CheckMvsMfUser(string? text, out string? user)
        {
            user = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string trimmed = text.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (char.IsWhiteSpace(trimmed[i]) || char.IsControl(trimmed[i]))
                {
                    return "'" + MvsMfUserArgument + "' is one word with no spaces, got " + trimmed;
                }
            }

            user = trimmed;
            return null;
        }

        /// <summary>
        /// What CONNSHOW says for a stored print action: "ask (Open, Print or Cancel)", "PDF only"
        /// or "PDF and print".
        /// </summary>
        /// <param name="stored">
        /// The stored value; null is Ask.
        /// </param>
        /// <returns>
        /// The words.
        /// </returns>
        public static string PrintActionWords(string? stored)
        {
            string action = ConnectionFactory.PrintActions.Normalise(stored);
            if (action == ConnectionFactory.PrintActions.PdfOnly) return "PDF only";
            if (action == ConnectionFactory.PrintActions.PdfAndPrint) return "PDF and print";
            return "ask (Open, Print or Cancel)";
        }

        /// <summary>
        /// The IBM 3287 printer settings, the window's Printer tab. CONNECT does not take them:
        /// see <see cref="PrinterArgumentNames"/>.
        /// </summary>
        /// <returns>
        /// New parameter descriptions.
        /// </returns>
        public static CommandParameter[] PrinterParameters()
        {
            return new[]
            {
                new CommandParameter(PrinterOutputArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer): where each print job goes - Text (a text file, the default), PDF, "
                    + "or Printer (a PDF handed to the system's print command)",
                    allowedValues: ConnectionFactory.PrinterOutputs.Choices),
                new CommandParameter(PrinterFolderArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer): the folder for the job files; empty means the RetroTerm print folder set in Preferences, Printing (the default)"),
                new CommandParameter(PrinterDeletePdfArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer), with printer_output=Printer: true deletes the PDF once it has been "
                    + "handed to the printer; false keeps it (the default)"),
                new CommandParameter(PrintActionArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Any connection: what happens once a print PDF is made (PRINTSCREEN or the View menu, a 3270 host's Start Print, "
                    + "a printer job written as PDF) - Ask (a small window offers Open, Print and Cancel; the default), "
                    + "PdfOnly (keep the PDF), or PdfAndPrint (keep it and send it to the system printer). "
                    + "Scripts and MCP never see the window: for them Ask is PdfOnly",
                    allowedValues: ConnectionFactory.PrintActions.Choices),
                new CommandParameter(PrinterQuietSecondsArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer): seconds with no data from the host that end a print job, 0 for never; "
                    + "the default is 5"),
                new CommandParameter(PrinterLinesPerPageArgument, CommandParameterType.Int, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer), PDF: start a new sheet after this many lines as well as on a form feed "
                    + "(TK5 needs 56); 0 means a new sheet only on a form feed (the default)"),
                new CommandParameter(PrinterTractorArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer), PDF: true draws each sheet as tractor feed paper (bands and sprocket holes); "
                    + "false is plain paper (the default)"),
                new CommandParameter(PrinterBandColourArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "Printer only (IBM-3287-1 or a line printer), PDF with printer_tractor: the colour of the bands - Blue (the default) or Green",
                    allowedValues: ConnectionFactory.TractorPaperColours.Choices),
                new CommandParameter(PrinterAssociateArgument, CommandParameterType.String, required: false, defaultValue: null,
                    "IBM-3287-1 printer only, TN3270E: the LU name of a display (the name the server gave that display, "
                    + "shown on its line 25); the printer asks for that display's partner printer (RFC 2355 ASSOCIATE). "
                    + "1 to 8 letters or digits; empty asks for any printer (the default). Plain TN3270 hosts ignore it")
            };
        }

        /// <summary>
        /// The printer argument names. CONNECT does not declare them, so it refuses them as unknown:
        /// a 3287 tab builds where its jobs go when the tab opens (the desktop's TabSession, from
        /// the connection), and CONNECT, which keeps the tab it runs in, cannot rebuild that from
        /// this layer. Saying "connected" with the printer still writing to the old place would be
        /// a success that is not one. Save them with CONNSAVE, or give them to terminal_open.
        /// </summary>
        public static readonly string[] PrinterArgumentNames =
        {
            PrinterOutputArgument, PrinterFolderArgument, PrinterDeletePdfArgument, PrinterQuietSecondsArgument,
            PrinterLinesPerPageArgument, PrinterTractorArgument, PrinterBandColourArgument, PrinterAssociateArgument
        };

        /// <summary>
        /// Several parameter lists as one, in order.
        /// </summary>
        /// <param name="lists">
        /// The lists.
        /// </param>
        /// <returns>
        /// A new array holding every parameter of every list.
        /// </returns>
        public static CommandParameter[] Join(params CommandParameter[][] lists)
        {
            if (lists == null) throw new ArgumentNullException(nameof(lists));
            int count = 0;
            for (int i = 0; i < lists.Length; i++)
            {
                count += lists[i].Length;
            }

            var all = new CommandParameter[count];
            int at = 0;
            for (int i = 0; i < lists.Length; i++)
            {
                Array.Copy(lists[i], 0, all, at, lists[i].Length);
                at += lists[i].Length;
            }

            return all;
        }

        /// <summary>
        /// Reads and checks the double-click, card reader and printer arguments: the ranges the
        /// window's boxes take, and whether each one fits the protocol and the terminal.
        /// </summary>
        /// <param name="args">
        /// The arguments. Types and words are already checked against the declarations.
        /// </param>
        /// <param name="protocol">
        /// The protocol the connection uses.
        /// </param>
        /// <param name="terminal">
        /// The terminal the connection uses (IBM-3287-1 for a printer), or null when not known.
        /// </param>
        /// <param name="choices">
        /// What was given, for <see cref="Ibm3270Choices.ApplyTo(HostConfiguration)"/> and
        /// <see cref="Ibm3270Choices.ApplyTo(ConnectionFactory.ConnectionParameters)"/>.
        /// </param>
        /// <param name="schemeStore">
        /// The user's own colour schemes, for colour_scheme; null for ColourSchemeStore.Default.
        /// Tests pass their own.
        /// </param>
        /// <param name="hasLinePrinter">
        /// Whether the saved connection already has an IBM 1403 line printer (LinePrinterPort), so
        /// the printer settings fit it although its terminal is a display.
        /// </param>
        /// <returns>
        /// Null when every argument fits, else what is wrong, naming the argument.
        /// </returns>
        public static string? ReadChoices(CommandArgs args, ConnectionFactory.ProtocolType protocol, string? terminal,
            out Ibm3270Choices choices, ColourSchemeStore? schemeStore = null, bool hasLinePrinter = false)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            choices = new Ibm3270Choices();
            bool isTn3270 = protocol == ConnectionFactory.ProtocolType.TN3270;
            bool isLinePrinter = protocol == ConnectionFactory.ProtocolType.LinePrinter;
            bool isPrinter = isTn3270 && string.Equals(terminal, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase);

            if (args.Contains(DoubleClickArgument))
            {
                if (!isTn3270)
                {
                    return "'" + DoubleClickArgument + "' only applies with protocol=tn3270";
                }
                if (isPrinter)
                {
                    return "'" + DoubleClickArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                choices.DoubleClickGiven = true;

                // Stored the way the window's box stores it: the default (press Enter) is null.
                choices.DoubleClickPressesEnter = string.Equals(args.GetString(DoubleClickArgument), DoubleClickSelect, StringComparison.OrdinalIgnoreCase)
                    ? false
                    : null;
            }

            // The window shows the card reader boxes on a Telnet and a TN3270 connection only.
            if (args.Contains(ReaderPortArgument) || args.Contains(ReaderHostArgument))
            {
                if (protocol != ConnectionFactory.ProtocolType.Telnet && !isTn3270)
                {
                    return "'" + (args.Contains(ReaderPortArgument) ? ReaderPortArgument : ReaderHostArgument)
                        + "' only applies with protocol=telnet or tn3270";
                }
            }

            if (args.Contains(ReaderPortArgument))
            {
                int port = args.GetInt(ReaderPortArgument, -1);
                if (port < 0 || port > HighestPort)
                {
                    return "'" + ReaderPortArgument + "' must be 1 to " + HighestPort.ToString(CultureInfo.InvariantCulture)
                        + ", or 0 for no card reader, got " + args.GetString(ReaderPortArgument);
                }

                choices.ReaderPortGiven = true;
                choices.ReaderPort = port == 0 ? null : port;
            }

            if (args.Contains(ReaderHostArgument))
            {
                string? host = args.GetString(ReaderHostArgument);
                choices.ReaderHostGiven = true;
                choices.ReaderHost = string.IsNullOrWhiteSpace(host) ? null : host!.Trim();
            }

            // The key map: a TN3270 display only, and a map that exists (built in or the user's).
            // Stored in the map's own spelling; RetroTerm default is stored as no choice (null).
            if (args.Contains(Ibm3270KeyMaps.KeyMapArgument))
            {
                if (!isTn3270)
                {
                    return "'" + Ibm3270KeyMaps.KeyMapArgument + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + Ibm3270KeyMaps.KeyMapArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                string? wanted = args.GetString(Ibm3270KeyMaps.KeyMapArgument);
                Ibm3270KeyMap? map = Ibm3270KeyMaps.Find(wanted);
                if (map == null)
                {
                    return "'" + Ibm3270KeyMaps.KeyMapArgument + "' " + (wanted ?? "(none)") + " is not a key map; there are "
                        + string.Join(", ", Ibm3270KeyMaps.Names());
                }

                choices.KeyMapGiven = true;
                choices.KeyMap = ReferenceEquals(map, Ibm3270KeyMaps.RetroTermDefault) ? null : map.Name;
            }

            // The colour scheme: any terminal, held to the schemes of that terminal's family,
            // built in or the user's own (ColourSchemeCatalogue). Stored in the scheme's own
            // spelling, as the Manage Connections window stores it.
            if (args.Contains(ColourSchemeArgument))
            {
                if (isPrinter || isLinePrinter)
                {
                    return "'" + ColourSchemeArgument + "' is for a terminal screen, not a printer";
                }

                ColourSchemeFamily family = ColourSchemeFamilies.FamilyOf(terminal);

                string? wanted = args.GetString(ColourSchemeArgument);
                ColourScheme? scheme = ColourSchemeCatalogue.Find(family, wanted, schemeStore);
                if (scheme == null)
                {
                    return "'" + ColourSchemeArgument + "' " + (string.IsNullOrWhiteSpace(wanted) ? "(none)" : wanted!.Trim())
                        + " is not a " + (family == ColourSchemeFamily.Ibm3270 ? "3270" : "text terminal") + " colour scheme; there are "
                        + string.Join(", ", ColourSchemeCatalogue.Names(family, schemeStore));
                }

                choices.ColourSchemeGiven = true;
                choices.ColourScheme = scheme.Name;
                if (family == ColourSchemeFamily.Text)
                {
                    // A text scheme's two colours are saved too, as the window saves them, so the
                    // connection keeps them if the scheme is ever deleted.
                    choices.ColourSchemeForeground = scheme.Foreground;
                    choices.ColourSchemeBackground = scheme.Background;
                }
            }

            // The font: any terminal, held to the fonts that terminal offers (TerminalFontChoices).
            // Stored in the program's spelling, so a CONNSAVE and the window's Font box write the
            // same file.
            if (args.Contains(TerminalFontChoices.FontArgument))
            {
                string? fontProblem = TerminalFontChoices.Check(terminal, args.GetString(TerminalFontChoices.FontArgument), out string? font);
                if (fontProblem != null)
                {
                    return fontProblem;
                }

                choices.FontGiven = true;
                choices.Font = font;
            }

            // The size, checked against the font it is for (the one given, else the terminal's
            // default): a dot font has no size and says why.
            if (args.Contains(TerminalFontChoices.SizeArgument))
            {
                string resolved = TerminalFontChoices.Resolve(terminal, choices.Font);
                string? sizeProblem = TerminalFontChoices.CheckSize(resolved, args.GetString(TerminalFontChoices.SizeArgument), out double? size);
                if (sizeProblem != null)
                {
                    return sizeProblem;
                }

                choices.FontSizeGiven = true;
                choices.FontSize = size;
            }

            if (args.Contains(PlainTn3270Argument))
            {
                if (!isTn3270)
                {
                    return "'" + PlainTn3270Argument + "' only applies with protocol=tn3270";
                }

                // Stored the way the window's tick stores it: unticked is null.
                choices.PlainTn3270Given = true;
                choices.PlainTn3270Only = args.GetBool(PlainTn3270Argument, false) ? true : null;
            }

            if (args.Contains(LuNameArgument))
            {
                if (!isTn3270)
                {
                    return "'" + LuNameArgument + "' only applies with protocol=tn3270";
                }

                string? luProblem = CheckLuName(LuNameArgument, args.GetString(LuNameArgument), out string? luName);
                if (luProblem != null)
                {
                    return luProblem;
                }

                choices.LuNameGiven = true;
                choices.LuName = luName;
            }

            // TLS: below telnet, so a Telnet connection and every TN3270 connection (display,
            // TN3270E, printer) take it; nothing else runs telnet over TCP.
            bool takesTls = protocol == ConnectionFactory.ProtocolType.Telnet || isTn3270;
            if (args.Contains(TlsArgument))
            {
                if (!takesTls)
                {
                    return "'" + TlsArgument + "' only applies with protocol=telnet or tn3270";
                }

                // Stored the way the window stores it: unticked is null. STARTTLS is TLS too
                // (UseTls true) with TlsStartTls set, so an old saved tls=true keeps meaning TLS
                // from the first byte.
                string mode = args.GetString(TlsArgument, TlsOff) ?? TlsOff;
                bool on = string.Equals(mode, TlsOn, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "true", StringComparison.OrdinalIgnoreCase);
                bool startTls = string.Equals(mode, TlsStartTls, StringComparison.OrdinalIgnoreCase);
                bool off = string.Equals(mode, TlsOff, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "false", StringComparison.OrdinalIgnoreCase);
                if (!on && !startTls && !off)
                {
                    return "'" + TlsArgument + "' must be one of off, on, starttls, got '" + mode + "'";
                }

                choices.TlsGiven = true;
                choices.UseTls = on || startTls ? true : null;
                choices.TlsStartTls = startTls ? true : null;
            }

            if (args.Contains(TlsAcceptInvalidArgument))
            {
                if (!takesTls)
                {
                    return "'" + TlsAcceptInvalidArgument + "' only applies with protocol=telnet or tn3270";
                }

                bool accept = args.GetBool(TlsAcceptInvalidArgument, false);
                if (accept && choices.TlsGiven && choices.UseTls != true)
                {
                    return "'" + TlsAcceptInvalidArgument + "' needs tls=on or tls=starttls: there is no certificate on a plain connection";
                }

                choices.TlsAcceptInvalidGiven = true;
                choices.TlsAcceptInvalidCertificate = accept ? true : null;
            }

            // Keepalive: a telnet NOP, so only where telnet runs (the same rule as TLS).
            if (args.Contains(KeepaliveArgument))
            {
                if (!takesTls)
                {
                    return "'" + KeepaliveArgument + "' only applies with protocol=telnet or tn3270: it is a telnet NOP, and this connection has no telnet";
                }

                int seconds = args.GetInt(KeepaliveArgument, RetroTerm.Core.Protocols.TelnetKeepalive.Off);
                string? badSeconds = RetroTerm.Core.Protocols.TelnetKeepalive.CheckSeconds(seconds);
                if (badSeconds != null)
                {
                    return badSeconds;
                }

                // Stored as given, 0 included: nothing stored means the default
                // (TelnetKeepalive.DefaultSeconds, off since 21 December 2026), and a chosen off
                // is written down as 0 so it stays off if the default ever changes again.
                choices.KeepaliveGiven = true;
                choices.KeepaliveSeconds = seconds;
            }

            // mvsMF: a display setting (HostConfiguration.MvsMfEnabled); the printer has no files
            // or jobs view to use it.
            string[] mvsMfNames = { MvsMfArgument, MvsMfUrlArgument, MvsMfUserArgument };
            for (int i = 0; i < mvsMfNames.Length; i++)
            {
                if (!args.Contains(mvsMfNames[i]))
                {
                    continue;
                }

                if (!isTn3270)
                {
                    return "'" + mvsMfNames[i] + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + mvsMfNames[i] + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }
            }

            if (args.Contains(UnderlineEmptyFieldsArgument))
            {
                if (!isTn3270)
                {
                    return "'" + UnderlineEmptyFieldsArgument + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + UnderlineEmptyFieldsArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                // Stored the way the window's tick stores it: unticked is null.
                choices.UnderlineEmptyFieldsGiven = true;
                choices.UnderlineEmptyFields = args.GetBool(UnderlineEmptyFieldsArgument, false) ? true : null;
            }

            if (args.Contains(KeepLockedKeysArgument))
            {
                if (!isTn3270)
                {
                    return "'" + KeepLockedKeysArgument + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + KeepLockedKeysArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                // Stored the way the window's tick stores it: unticked is null.
                choices.KeepLockedKeysGiven = true;
                choices.KeepLockedKeys = args.GetBool(KeepLockedKeysArgument, false) ? true : null;
            }

            if (args.Contains(GraphicsBoardArgument))
            {
                if (!string.Equals(terminal, "TDV2200", StringComparison.OrdinalIgnoreCase))
                {
                    return "'" + GraphicsBoardArgument + "' only applies with terminal=TDV2200";
                }

                // Stored the way the window's tick stores it: fitted is null.
                choices.GraphicsBoardGiven = true;
                choices.GraphicsBoard = args.GetBool(GraphicsBoardArgument, true) ? null : false;
            }

            if (args.Contains(PrinterModeArgument))
            {
                if (!string.Equals(terminal, "TDV2215", StringComparison.OrdinalIgnoreCase))
                {
                    return "'" + PrinterModeArgument + "' only applies with terminal=TDV2215";
                }

                string? word = args.GetString(PrinterModeArgument);
                if (!RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.TryParse(word, out var mode))
                {
                    return RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.Refusal(word);
                }

                // Stored the way the window stores it: the default, local, is null.
                choices.PrinterModeGiven = true;
                choices.PrinterMode = mode == RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterMode.LocalRemote
                    ? null
                    : RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.Name(mode);
            }

            if (args.Contains(TransferBufferSizeArgument))
            {
                if (!isTn3270)
                {
                    return "'" + TransferBufferSizeArgument + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + TransferBufferSizeArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                int size = args.GetInt(TransferBufferSizeArgument, RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize);
                string? badSize = RetroTerm.Core.Transfer.HostFileTransferSettings.CheckBufferSize(size);
                if (badSize != null)
                {
                    return badSize;
                }

                // Stored the way the window stores it: the default is null.
                choices.TransferBufferSizeGiven = true;
                choices.TransferBufferSize = size == RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize ? null : size;
            }

            if (args.Contains(TransferHostArgument))
            {
                if (!isTn3270)
                {
                    return "'" + TransferHostArgument + "' only applies with protocol=tn3270";
                }

                if (isPrinter)
                {
                    return "'" + TransferHostArgument + "' is for a 3278 display, not the " + ConnectionFactory.Ibm3287 + " printer";
                }

                string? word = args.GetString(TransferHostArgument);
                if (!RetroTerm.Core.Transfer.HostFileTransferHosts.TryParse(word, out RetroTerm.Core.Transfer.HostFileTransferHost host))
                {
                    return RetroTerm.Core.Transfer.HostFileTransferHosts.Refusal(word);
                }

                // Stored the way the window stores it: TSO, the default, is null.
                choices.TransferHostGiven = true;
                choices.TransferHost = host == RetroTerm.Core.Transfer.HostFileTransferHost.Tso ? null : RetroTerm.Core.Transfer.HostFileTransferHosts.Name(host);
            }

            if (args.Contains(MvsMfArgument))
            {
                // Stored the way the window's tick stores it: unticked is null.
                choices.MvsMfGiven = true;
                choices.MvsMfEnabled = args.GetBool(MvsMfArgument, false) ? true : null;
            }

            if (args.Contains(MvsMfUrlArgument))
            {
                string? urlProblem = CheckMvsMfUrl(args.GetString(MvsMfUrlArgument), out string? mvsMfUrl);
                if (urlProblem != null)
                {
                    return urlProblem;
                }

                choices.MvsMfUrlGiven = true;
                choices.MvsMfUrl = mvsMfUrl;
            }

            if (args.Contains(MvsMfUserArgument))
            {
                string? userProblem = CheckMvsMfUser(args.GetString(MvsMfUserArgument), out string? mvsMfUser);
                if (userProblem != null)
                {
                    return userProblem;
                }

                choices.MvsMfUserGiven = true;
                choices.MvsMfUser = mvsMfUser;
            }

            // RFC 2355 7.1.1: a request names a device with CONNECT or ASSOCIATE, not both.
            if (args.Contains(LuNameArgument) && args.Contains(PrinterAssociateArgument)
                && !string.IsNullOrWhiteSpace(args.GetString(LuNameArgument)) && !string.IsNullOrWhiteSpace(args.GetString(PrinterAssociateArgument)))
            {
                return "'" + LuNameArgument + "' and '" + PrinterAssociateArgument + "' cannot both be given: a TN3270E request names a device with CONNECT or ASSOCIATE, not both (RFC 2355 section 7.1.1)";
            }

            string? linePrinterProblem = ReadLinePrinter(args, isTn3270 && !isPrinter, hasLinePrinter, choices);
            if (linePrinterProblem != null)
            {
                return linePrinterProblem;
            }

            if (choices.LinePrinterPortGiven)
            {
                hasLinePrinter = choices.LinePrinterPort != null;
            }

            for (int i = 0; i < PrinterArgumentNames.Length; i++)
            {
                if (!args.Contains(PrinterArgumentNames[i]))
                {
                    continue;
                }
                // A line printer takes every printer setting but the TN3270E partner display:
                // it has no TN3270E (it is a plain socket) and so nothing to ASSOCIATE with.
                if (isLinePrinter)
                {
                    if (PrinterArgumentNames[i] == PrinterAssociateArgument)
                    {
                        return "'" + PrinterAssociateArgument + "' is for the " + ConnectionFactory.Ibm3287
                            + " printer on TN3270E, not a line printer (a line printer socket has no TN3270E)";
                    }

                    continue;
                }
                if (!isTn3270)
                {
                    return "'" + PrinterArgumentNames[i] + "' only applies with protocol=tn3270 or protocol=lineprinter";
                }
                // A display with a line printer takes the settings its printer uses.
                if (!isPrinter && !(hasLinePrinter && PrinterArgumentNames[i] != PrinterAssociateArgument))
                {
                    return "'" + PrinterArgumentNames[i] + "' is for the " + ConnectionFactory.Ibm3287 + " printer, and this "
                        + "connection's terminal is " + (terminal ?? "not a printer") + " - give emulator=" + ConnectionFactory.Ibm3287;
                }
            }

            // Every printer value is stored the way the window's Printer tab stores it, so a
            // connection saved here and one set up in the window are the same file: the first
            // entry of a box, an unticked box and an empty text box are all null.
            if (args.Contains(PrinterOutputArgument))
            {
                string output = ConnectionFactory.PrinterOutputs.Normalise(args.GetString(PrinterOutputArgument));
                choices.PrinterOutputGiven = true;
                choices.PrinterOutput = output == ConnectionFactory.PrinterOutputs.Text ? null : output;
            }

            if (args.Contains(PrinterFolderArgument))
            {
                string? folder = args.GetString(PrinterFolderArgument);
                choices.PrinterFolderGiven = true;
                choices.PrinterFolder = string.IsNullOrWhiteSpace(folder) ? null : folder!.Trim();
            }

            // Every terminal can print its screen, so this one is not a printer-only setting and
            // is taken on any connection. Stored the window's way: Ask, the default, is null.
            if (args.Contains(PrintActionArgument))
            {
                string action = ConnectionFactory.PrintActions.Normalise(args.GetString(PrintActionArgument));
                choices.PrintActionGiven = true;
                choices.PrintAction = action == ConnectionFactory.PrintActions.Ask ? null : action;
            }

            if (args.Contains(PrinterDeletePdfArgument))
            {
                choices.PrinterDeletePdfGiven = true;
                choices.PrinterDeletePdf = args.GetBool(PrinterDeletePdfArgument, false) ? true : null;
            }

            if (args.Contains(PrinterQuietSecondsArgument))
            {
                // The window's box takes a whole number with no sign: 0 and up.
                int seconds = args.GetInt(PrinterQuietSecondsArgument, -1);
                if (seconds < 0)
                {
                    return "'" + PrinterQuietSecondsArgument + "' must be 0 (never) or more seconds, got "
                        + args.GetString(PrinterQuietSecondsArgument);
                }

                choices.PrinterQuietSecondsGiven = true;
                choices.PrinterQuietSeconds = seconds;
            }

            if (args.Contains(PrinterLinesPerPageArgument))
            {
                // The window's box takes 1 and up, and empty for none; 0 stands for the empty box.
                int lines = args.GetInt(PrinterLinesPerPageArgument, -1);
                if (lines < 0)
                {
                    return "'" + PrinterLinesPerPageArgument + "' must be 1 or more lines, or 0 for a new sheet only on a form feed, got "
                        + args.GetString(PrinterLinesPerPageArgument);
                }

                choices.PrinterLinesPerPageGiven = true;
                choices.PrinterLinesPerPage = lines == 0 ? null : lines;
            }

            if (args.Contains(PrinterTractorArgument))
            {
                choices.PrinterTractorGiven = true;
                choices.PrinterTractorPaper = args.GetBool(PrinterTractorArgument, false) ? true : null;
            }

            if (args.Contains(PrinterBandColourArgument))
            {
                string colour = ConnectionFactory.TractorPaperColours.Normalise(args.GetString(PrinterBandColourArgument));
                choices.PrinterBandColourGiven = true;
                choices.PrinterTractorColour = colour == ConnectionFactory.TractorPaperColours.Blue ? null : colour;
            }

            if (args.Contains(PrinterAssociateArgument))
            {
                string? problem = CheckPrinterAssociate(args.GetString(PrinterAssociateArgument), out string? lu);
                if (problem != null)
                {
                    return problem;
                }

                choices.PrinterAssociateGiven = true;
                choices.PrinterAssociate = lu;
            }

            return null;
        }

        /// <summary>
        /// Puts a connection's double click and card reader on a session, by the one rule every way
        /// of opening uses: the desktop tab (TabSession.LastConnectionParameters), the headless host
        /// and CONNECT. No card reader port means no reader, and SUBMIT refuses; no double-click
        /// choice means the terminal's default, press Enter.
        /// </summary>
        /// <param name="session">
        /// The session.
        /// </param>
        /// <param name="parameters">
        /// The connection, or null.
        /// </param>
        /// <remarks>
        /// The double-click choice is a plain flag the canvas reads on the UI thread; it is not
        /// screen or buffer state, so it is set here directly, as the desktop tab always has, and
        /// not posted to the session thread.
        /// </remarks>
        public static void ApplyToSession(TerminalSession session, ConnectionFactory.ConnectionParameters? parameters)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            (session.CardReaderHost, session.CardReaderPort) = ConnectionFactory.CardReaderAddress(parameters);

            // The connection's automatic replies, for every terminal (PLAN.md item 23). Here
            // because this is the one place all three ways of opening a tab pass through; a
            // connection with none clears whatever the tab had before.
            // Checked against the screen at once, on the session thread: a host may already be at
            // its prompt when this runs (the window applies it after the connection opens).
            _ = session.SetAutoRepliesAsync(parameters?.AutoReplies);

            if (session.Emulator is IPointerCursorTerminal pointer)
            {
                pointer.DoubleClickPressesEnter = parameters?.DoubleClickPressesEnter ?? true;
            }

            // Underline empty input fields: always set, so a connection that does not ask turns it
            // off. It changes what the screen shows, so the repaint runs on the session thread
            // (SessionPump.cs, the thread rule).
            if (session.Emulator is RetroTerm.Core.Terminal.Emulators.IUnderlineEmptyInputTerminal underline)
            {
                bool wanted = parameters?.Ibm3270UnderlineEmptyInputFields ?? false;
                if (underline.UnderlineEmptyInputFields != wanted)
                {
                    underline.UnderlineEmptyInputFields = wanted;
                    _ = session.RunOnSessionThreadAsync(underline.RepaintForUnderlineSetting);
                }
            }

            // The font, for every terminal: always set, so a connection that chose none draws in
            // its terminal's default and not in the font the tab had before. An open tab redraws
            // at once (TerminalEmulatorBase.FontChanged).
            session.Emulator.FontName = parameters?.Font;
            session.Emulator.FontSize = parameters?.FontSize;

            // A font that is gone since it was chosen (uninstalled, its file deleted): the tab
            // draws in the terminal's default, and the log says so (FONT and the connection
            // window say so too).
            string? missing = TerminalFontChoices.MissingNote(session.Emulator.Profile.Name, parameters?.Font);
            if (missing != null)
            {
                RetroTerm.Core.Logging.ApplicationLogger.Log(RetroTerm.Core.Logging.LogCategory.UI, RetroTerm.Core.Logging.LogLevel.Warn, "Fonts", missing);
            }

            // The 3270 colour scheme (Ibm3270ColourSchemes.Choose), always set for the same reason:
            // a connection that chose none draws in the default and not in what the tab had. The
            // cells are drawn again on the session thread (Ibm3270ColourSchemeApplier).
            if (session.Emulator is IColourSchemeTerminal)
            {
                Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Choose(parameters?.ColourScheme, parameters?.BackgroundColor);
                _ = Ibm3270ColourSchemeApplier.ApplyAsync(session, scheme, parameters?.BackgroundColor);
            }

            // The 3270 key map, always set for the same reason. A plain reference the UI thread
            // reads at every key press, so it is set directly like the double-click choice.
            if (session.Emulator is IKeyMapTerminal keyMapTerminal)
            {
                keyMapTerminal.KeyMap = Ibm3270KeyMaps.Choose(parameters?.KeyMap);
            }

            // Keep keys typed while the keyboard is locked, always set for the same reason: a
            // connection that does not ask throws them away. A plain flag the session thread reads
            // at each key, so it is set directly like the key map.
            if (session.Emulator is RetroTerm.Core.Terminal.Emulators.ITypeAheadTerminal typeAhead)
            {
                typeAhead.KeepKeysTypedWhileLocked = parameters?.Ibm3270KeepKeysTypedWhileLocked ?? false;
            }

            // TDV 2200 graphics board fitted, always set for the same reason: a connection that does
            // not say has the board (Ronny, 5 December 2026). A plain flag the session thread reads
            // when the host asks, so it is set directly.
            if (session.Emulator is RetroTerm.Core.Terminal.Emulators.TDV.TDV2200Emulator tdv2200)
            {
                tdv2200.GraphicsBoardFitted = parameters?.Tdv2200GraphicsBoardFitted ?? true;
            }

            // TDV 2215 Printer Mode, always set, so a connection that does not say gets the
            // manual's default LOCAL/REM. A plain value the session thread reads at a PRINT key.
            if (session.Emulator is RetroTerm.Core.Terminal.Emulators.TDV.TDV2215Emulator tdv2215)
            {
                tdv2215.PrinterMode = RetroTerm.Core.Terminal.Emulators.TDV.Tdv2215PrinterModes.FromStored(parameters?.Tdv2215PrinterMode);
            }

            // The IND$FILE transfer buffer size, always set, so a connection that does not ask
            // gets the default. A number the host reads at its next query, so it is set directly.
            if (session.Emulator is RetroTerm.Core.Transfer.IHostFileTransferSettings transfer)
            {
                int size = parameters?.Ibm3270TransferBufferSize ?? RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize;
                transfer.TransferBufferSize = RetroTerm.Core.Transfer.HostFileTransferSettings.CheckBufferSize(size) == null
                    ? size
                    : RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize;

                // The host type, always set too, so a connection that does not ask gets TSO.
                transfer.HostType = RetroTerm.Core.Transfer.HostFileTransferHosts.FromStored(parameters?.Ibm3270FileTransferHost);
            }
        }

        /// <summary>
        /// Writes the double click, card reader and printer settings of a stored connection, the
        /// lines CONNSHOW prints, each only where it means something.
        /// </summary>
        /// <param name="config">
        /// The stored connection.
        /// </param>
        /// <param name="sb">
        /// Where to write.
        /// </param>
        public static void Describe(HostConfiguration config, System.Text.StringBuilder sb)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (sb == null) throw new ArgumentNullException(nameof(sb));
            var protocol = ConnectionFactory.ParseProtocolType(config.Protocol);
            bool isTn3270 = protocol == ConnectionFactory.ProtocolType.TN3270;
            bool isLinePrinter = protocol == ConnectionFactory.ProtocolType.LinePrinter;
            bool isPrinter = (isTn3270 && string.Equals(config.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
                || isLinePrinter;

            if (isTn3270 && !isPrinter)
            {
                // The screen the host gets on Erase/Write Alternate, and the name it is told.
                string model = ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, config.EmulatorType);
                if (string.IsNullOrWhiteSpace(config.Ibm3270ScreenSize))
                {
                    sb.Append("screen: ").Append(ModelScreen(model)).Append(" (the model's own)\n");
                }
                else
                {
                    sb.Append("screen: ").Append(config.Ibm3270ScreenSize!.Trim())
                      .Append(" (larger than the model's ").Append(ModelScreen(model)).Append(", announced as IBM-DYNAMIC)\n");
                }

                Ibm3270ColourScheme scheme = Ibm3270ColourSchemes.Choose(config.ColourScheme, config.BackgroundColor);
                sb.Append("colour scheme: ").Append(scheme.Name);
                if (scheme.UsesConnectionBackground)
                {
                    sb.Append(" (background ").Append(Ibm3270ColourSchemes.ScreenColours(scheme, config.BackgroundColor).Background).Append(')');
                }

                sb.Append('\n');

                Ibm3270KeyMap keyMap = Ibm3270KeyMaps.Choose(config.KeyMap);
                sb.Append("key map: ").Append(keyMap.Name);
                if (!string.IsNullOrWhiteSpace(config.KeyMap) && Ibm3270KeyMaps.Find(config.KeyMap) == null)
                {
                    sb.Append(" (\"").Append(config.KeyMap!.Trim()).Append("\" is gone)");
                }

                sb.Append('\n');

                sb.Append("double click: ")
                  .Append(config.DoubleClickPressesEnter == false ? DoubleClickSelect + " (select the word)" : DoubleClickEnter + " (move the cursor there and press Enter)")
                  .Append('\n');
            }

            // A text terminal's colour scheme (a 3270's is written above). A name that is gone
            // (the user deleted the scheme) is said, and the saved pair draws instead.
            if (!isPrinter && !isTn3270)
            {
                sb.Append("colour scheme: ");
                if (string.IsNullOrWhiteSpace(config.ColourScheme))
                {
                    sb.Append("none (the connection's colours, the Preferences default or the theme)");
                }
                else if (ColourSchemeCatalogue.Find(ColourSchemeFamily.Text, config.ColourScheme) == null)
                {
                    sb.Append('"').Append(config.ColourScheme!.Trim()).Append("\" is gone; the saved colours draw instead");
                }
                else
                {
                    sb.Append(ColourSchemeCatalogue.Find(ColourSchemeFamily.Text, config.ColourScheme)!.Name);
                }

                sb.Append('\n');
            }

            // The font, for every terminal (TerminalFontChoices).
            sb.Append("font: ").Append(TerminalFontChoices.Resolve(config.EmulatorType, config.Font));
            if (string.IsNullOrWhiteSpace(config.Font))
            {
                sb.Append(" (the terminal's default)");
            }

            sb.Append('\n');

            // The size, only for an outline font, and only when one was chosen.
            if (config.FontSize is double fontSize && !TerminalFontChoices.IsDotFont(TerminalFontChoices.Resolve(config.EmulatorType, config.Font)))
            {
                sb.Append("font size: ").Append(fontSize.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            if (isTn3270)
            {
                sb.Append("TN3270E: ").Append(config.PlainTn3270Only == true ? "refused (plain TN3270 only)" : "used when the host offers it").Append('\n');
                sb.Append("LU or device asked for: ").Append(config.Ibm3270LuName ?? "none (any free one)").Append('\n');
                if (!string.Equals(config.EmulatorType, ConnectionFactory.Ibm3287, StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append("mvsMF: ").Append(config.MvsMfEnabled == true ? "yes" : "no")
                      .Append(", address ").Append(config.MvsMfUrl ?? "none")
                      .Append(", user ID ").Append(config.MvsMfUser ?? "none").Append('\n');
                    sb.Append("underline empty input fields: ").Append(config.Ibm3270UnderlineEmptyInputFields == true ? "yes" : "no").Append('\n');
                    sb.Append("keys typed while locked: ").Append(config.Ibm3270KeepKeysTypedWhileLocked == true ? "kept and typed when the keyboard unlocks" : "thrown away, as on a real 3278").Append('\n');
                    sb.Append("transfer buffer size: ").Append((config.Ibm3270TransferBufferSize ?? RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize).ToString(CultureInfo.InvariantCulture)).Append(" bytes\n");
                    sb.Append("file transfer host: ").Append(RetroTerm.Core.Transfer.HostFileTransferHosts.DisplayNames[(int)RetroTerm.Core.Transfer.HostFileTransferHosts.FromStored(config.Ibm3270FileTransferHost)]).Append('\n');
                }
            }

            if (protocol == ConnectionFactory.ProtocolType.Telnet || isTn3270)
            {
                sb.Append("TLS: ");
                if (config.UseTls != true)
                {
                    sb.Append("no (a plain connection)");
                }
                else
                {
                    // "yes" is TLS from the first byte, as CONNSHOW has said since 30 November 2026.
                    sb.Append(config.TlsStartTls == true
                        ? "STARTTLS (plain telnet that switches to TLS when the host agrees, telnet option 46), "
                        : "yes, ");
                    sb.Append(config.TlsAcceptInvalidCertificate == true
                        ? "and a certificate that fails the check is accepted (self-signed, expired or another name)"
                        : "the certificate is checked");
                }

                sb.Append('\n');

                sb.Append("keepalive: ");
                // Nothing stored is the default (TelnetKeepalive.DefaultSeconds, off since 21 December 2026).
                int keepalive = config.KeepaliveSeconds ?? RetroTerm.Core.Protocols.TelnetKeepalive.DefaultSeconds;
                if (keepalive > 0)
                {
                    sb.Append("a telnet NOP every ").Append(keepalive.ToString(CultureInfo.InvariantCulture)).Append(" seconds");
                }
                else
                {
                    sb.Append("off");
                }

                if (!config.KeepaliveSeconds.HasValue)
                {
                    sb.Append(" (the default)");
                }

                sb.Append('\n');

                sb.Append("card reader: ");
                var (host, port) = ConnectionFactory.CardReaderAddress(config.ToConnectionParameters());
                if (port is int p)
                {
                    sb.Append(host).Append(':').Append(p.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append("none");
                }
                sb.Append('\n');
            }

            sb.Append("after a print PDF is made: ").Append(PrintActionWords(config.PrintAction)).Append('\n');

            HostConfiguration? linePrinter = PrinterConnections.LinePrinterOf(config);
            if (linePrinter != null)
            {
                sb.Append("IBM 1403 line printer: ").Append(linePrinter.Host).Append(':')
                  .Append(linePrinter.Port.ToString(CultureInfo.InvariantCulture))
                  .Append(linePrinter.PrinterEnabled == true ? " (on)" : " (off)").Append('\n');
            }

            if (isPrinter || linePrinter != null)
            {
                sb.Append("printer output: ").Append(ConnectionFactory.PrinterOutputs.Normalise(config.PrinterOutput)).Append('\n');
                sb.Append("printer folder: ").Append(config.PrinterFolder ?? RetroTerm.Core.Terminal.Printing.PrintJobFiles.DefaultFolderWords).Append('\n');
                sb.Append("delete the PDF after printing: ").Append(config.PrinterDeletePdf == true ? "yes" : "no").Append('\n');
                sb.Append("seconds with no data that end a job: ")
                  .Append(config.PrinterQuietSeconds?.ToString(CultureInfo.InvariantCulture) ?? "the printer's default (5)").Append('\n');
                sb.Append("PDF lines per page: ")
                  .Append(config.PrinterLinesPerPage?.ToString(CultureInfo.InvariantCulture) ?? "none (a new sheet only on a form feed)").Append('\n');
                sb.Append("tractor paper: ").Append(config.PrinterTractorPaper == true ? "yes" : "no").Append('\n');
                sb.Append("band colour: ").Append(ConnectionFactory.TractorPaperColours.Normalise(config.PrinterTractorColour)).Append('\n');
                if (!isLinePrinter && linePrinter == null)
                {
                    sb.Append("TN3270E partner printer of display: ").Append(config.PrinterAssociate ?? "none (any printer)").Append('\n');
                }
            }
        }
    }

    /// <summary>
    /// The double click, card reader and printer arguments one call gave, read and checked by
    /// <see cref="Ibm3270ConnectionSettings.ReadChoices"/>. Each value is already in the form the
    /// window stores (null for the default), and each has a flag saying whether it was given, so
    /// a CONNSAVE update changes only what it was told to.
    /// </summary>
    public sealed class Ibm3270Choices
    {
        /// <summary>
        /// Whether keymap was given.
        /// </summary>
        public bool KeyMapGiven { get; set; }

        /// <summary>
        /// Whether colour_scheme was given.
        /// </summary>
        public bool ColourSchemeGiven { get; set; }

        /// <summary>
        /// The colour scheme's name, in its own spelling.
        /// </summary>
        public string? ColourScheme { get; set; }

        /// <summary>
        /// A text scheme's foreground, saved beside its name; null for a 3270 scheme.
        /// </summary>
        public string? ColourSchemeForeground { get; set; }

        /// <summary>
        /// A text scheme's background, saved beside its name; null for a 3270 scheme.
        /// </summary>
        public string? ColourSchemeBackground { get; set; }

        /// <summary>
        /// Whether font_size was given.
        /// </summary>
        public bool FontSizeGiven { get; set; }

        /// <summary>
        /// The font size, or null for the default.
        /// </summary>
        public double? FontSize { get; set; }

        /// <summary>
        /// The key map name, or null for RetroTerm default (Ibm3270KeyMaps).
        /// </summary>
        public string? KeyMap { get; set; }

        /// <summary>
        /// Whether doubleclick was given.
        /// </summary>
        public bool DoubleClickGiven { get; set; }

        /// <summary>
        /// False for select the word; null for the default, press Enter.
        /// </summary>
        public bool? DoubleClickPressesEnter { get; set; }

        /// <summary>
        /// Whether font was given.
        /// </summary>
        public bool FontGiven { get; set; }

        /// <summary>
        /// The font, in the program's spelling (TerminalFontChoices).
        /// </summary>
        public string? Font { get; set; }

        /// <summary>
        /// Whether reader_port was given.
        /// </summary>
        public bool ReaderPortGiven { get; set; }

        /// <summary>
        /// The card reader port, or null for none.
        /// </summary>
        public int? ReaderPort { get; set; }

        /// <summary>
        /// Whether reader_host was given.
        /// </summary>
        public bool ReaderHostGiven { get; set; }

        /// <summary>
        /// The card reader host, or null for the connection's own.
        /// </summary>
        public string? ReaderHost { get; set; }

        /// <summary>
        /// Whether line_printer_port was given.
        /// </summary>
        public bool LinePrinterPortGiven { get; set; }

        /// <summary>
        /// The line printer's port, or null for no line printer.
        /// </summary>
        public int? LinePrinterPort { get; set; }

        /// <summary>
        /// Whether line_printer_host was given.
        /// </summary>
        public bool LinePrinterHostGiven { get; set; }

        /// <summary>
        /// The line printer's host, or null for the connection's own.
        /// </summary>
        public string? LinePrinterHost { get; set; }

        /// <summary>
        /// Whether line_printer was given.
        /// </summary>
        public bool LinePrinterOnGiven { get; set; }

        /// <summary>
        /// True when the line printer is switched on, null when it is off.
        /// </summary>
        public bool? LinePrinterOn { get; set; }

        /// <summary>
        /// Whether printer_output was given.
        /// </summary>
        public bool PrinterOutputGiven { get; set; }

        /// <summary>
        /// PDF or Printer, or null for a text file.
        /// </summary>
        public string? PrinterOutput { get; set; }

        /// <summary>
        /// Whether printer_folder was given.
        /// </summary>
        public bool PrinterFolderGiven { get; set; }

        /// <summary>
        /// The job folder, or null for the default.
        /// </summary>
        public string? PrinterFolder { get; set; }

        /// <summary>
        /// Whether printer_delete_pdf was given.
        /// </summary>
        public bool PrinterDeletePdfGiven { get; set; }

        /// <summary>
        /// True to delete the PDF after printing, null to keep it.
        /// </summary>
        public bool? PrinterDeletePdf { get; set; }

        /// <summary>
        /// Whether print_action was given.
        /// </summary>
        public bool PrintActionGiven { get; set; }

        /// <summary>
        /// What happens once a print PDF is made; null for Ask.
        /// </summary>
        public string? PrintAction { get; set; }

        /// <summary>
        /// Whether printer_quiet_seconds was given.
        /// </summary>
        public bool PrinterQuietSecondsGiven { get; set; }

        /// <summary>
        /// The seconds with no data that end a job.
        /// </summary>
        public int? PrinterQuietSeconds { get; set; }

        /// <summary>
        /// Whether printer_lines_per_page was given.
        /// </summary>
        public bool PrinterLinesPerPageGiven { get; set; }

        /// <summary>
        /// The PDF lines per page, or null for a new sheet only on a form feed.
        /// </summary>
        public int? PrinterLinesPerPage { get; set; }

        /// <summary>
        /// Whether printer_tractor was given.
        /// </summary>
        public bool PrinterTractorGiven { get; set; }

        /// <summary>
        /// True for tractor feed paper, null for plain.
        /// </summary>
        public bool? PrinterTractorPaper { get; set; }

        /// <summary>
        /// Whether printer_band_colour was given.
        /// </summary>
        public bool PrinterBandColourGiven { get; set; }

        /// <summary>
        /// Green, or null for blue.
        /// </summary>
        public string? PrinterTractorColour { get; set; }

        /// <summary>
        /// Whether printer_associate was given.
        /// </summary>
        public bool PrinterAssociateGiven { get; set; }

        /// <summary>
        /// The display LU for TN3270E ASSOCIATE, or null for any printer.
        /// </summary>
        public string? PrinterAssociate { get; set; }

        /// <summary>
        /// Whether plain_tn3270 was given.
        /// </summary>
        public bool PlainTn3270Given { get; set; }

        /// <summary>
        /// True to refuse TN3270E, null to take it when offered.
        /// </summary>
        public bool? PlainTn3270Only { get; set; }

        /// <summary>
        /// Whether lu_name was given.
        /// </summary>
        public bool LuNameGiven { get; set; }

        /// <summary>
        /// The LU or device name to ask for, or null for any free one.
        /// </summary>
        public string? LuName { get; set; }

        /// <summary>
        /// Whether tls was given.
        /// </summary>
        public bool TlsGiven { get; set; }

        /// <summary>
        /// True for TLS from the first byte, null for a plain connection.
        /// </summary>
        public bool? UseTls { get; set; }

        /// <summary>
        /// True when TLS starts by STARTTLS (telnet option 46), null for TLS from the first byte
        /// or no TLS. Set together with <see cref="UseTls"/> whenever tls is given.
        /// </summary>
        public bool? TlsStartTls { get; set; }

        /// <summary>
        /// Whether tls_accept_invalid was given.
        /// </summary>
        public bool TlsAcceptInvalidGiven { get; set; }

        /// <summary>
        /// True to accept a certificate that fails the check, null to refuse it.
        /// </summary>
        public bool? TlsAcceptInvalidCertificate { get; set; }

        /// <summary>
        /// Whether keepalive was given.
        /// </summary>
        public bool KeepaliveGiven { get; set; }

        /// <summary>
        /// Seconds between telnet NOPs, 0 for none, null for the default (none, TelnetKeepalive.DefaultSeconds).
        /// </summary>
        public int? KeepaliveSeconds { get; set; }

        /// <summary>
        /// Whether mvsmf was given.
        /// </summary>
        public bool MvsMfGiven { get; set; }

        /// <summary>
        /// True when the host also has mvsMF, null when not.
        /// </summary>
        public bool? MvsMfEnabled { get; set; }

        /// <summary>
        /// Whether mvsmf_url was given.
        /// </summary>
        public bool MvsMfUrlGiven { get; set; }

        /// <summary>
        /// The mvsMF address, or null for none.
        /// </summary>
        public string? MvsMfUrl { get; set; }

        /// <summary>
        /// Whether mvsmf_user was given.
        /// </summary>
        public bool MvsMfUserGiven { get; set; }

        /// <summary>
        /// The mvsMF user ID, or null for none.
        /// </summary>
        public string? MvsMfUser { get; set; }

        /// <summary>
        /// Whether underline_empty_fields was given.
        /// </summary>
        public bool UnderlineEmptyFieldsGiven { get; set; }

        /// <summary>
        /// True when empty positions of an underlined input field draw the underscore, null when not.
        /// </summary>
        public bool? UnderlineEmptyFields { get; set; }

        /// <summary>
        /// Whether keep_locked_keys was given.
        /// </summary>
        public bool KeepLockedKeysGiven { get; set; }

        /// <summary>
        /// True when keys typed while the keyboard is locked are kept, null when they are thrown away.
        /// </summary>
        public bool? KeepLockedKeys { get; set; }

        /// <summary>
        /// Whether graphics_board was given.
        /// </summary>
        public bool GraphicsBoardGiven { get; set; }

        /// <summary>
        /// False when the TDV 2200 has no graphics board, null when it is fitted.
        /// </summary>
        public bool? GraphicsBoard { get; set; }

        /// <summary>
        /// Whether printer_mode was given.
        /// </summary>
        public bool PrinterModeGiven { get; set; }

        /// <summary>
        /// The TDV 2215 Printer Mode word, remote or log; null is the default, local.
        /// </summary>
        public string? PrinterMode { get; set; }

        /// <summary>
        /// Whether transfer_buffer_size was given.
        /// </summary>
        public bool TransferBufferSizeGiven { get; set; }

        /// <summary>
        /// The transfer buffer size given, or null for the default.
        /// </summary>
        public int? TransferBufferSize { get; set; }

        /// <summary>
        /// Whether transfer_host was given.
        /// </summary>
        public bool TransferHostGiven { get; set; }

        /// <summary>
        /// The file transfer host type given ("cms" or "cics"), or null for TSO.
        /// </summary>
        public string? TransferHost { get; set; }

        /// <summary>
        /// Puts what was given on a stored connection, leaving the rest as it is (CONNSAVE).
        /// </summary>
        /// <param name="config">
        /// The stored connection.
        /// </param>
        public void ApplyTo(HostConfiguration config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (DoubleClickGiven) config.DoubleClickPressesEnter = DoubleClickPressesEnter;
            if (FontGiven) config.Font = Font;
            if (KeyMapGiven) config.KeyMap = KeyMap;
            if (ColourSchemeGiven)
            {
                config.ColourScheme = ColourScheme;
                if (ColourSchemeForeground != null)
                {
                    config.ForegroundColor = ColourSchemeForeground;
                    config.BackgroundColor = ColourSchemeBackground;
                }
            }
            if (FontSizeGiven) config.FontSize = FontSize;
            if (ReaderPortGiven) config.CardReaderPort = ReaderPort;
            if (ReaderHostGiven) config.CardReaderHost = ReaderHost;
            if (LinePrinterPortGiven) config.LinePrinterPort = LinePrinterPort;
            if (LinePrinterHostGiven) config.LinePrinterHost = LinePrinterHost;
            if (LinePrinterOnGiven) config.PrinterEnabled = LinePrinterOn;
            if (PrinterOutputGiven) config.PrinterOutput = PrinterOutput;
            if (PrinterFolderGiven) config.PrinterFolder = PrinterFolder;
            if (PrinterDeletePdfGiven) config.PrinterDeletePdf = PrinterDeletePdf;
            if (PrintActionGiven) config.PrintAction = PrintAction;
            if (PrinterQuietSecondsGiven) config.PrinterQuietSeconds = PrinterQuietSeconds;
            if (PrinterLinesPerPageGiven) config.PrinterLinesPerPage = PrinterLinesPerPage;
            if (PrinterTractorGiven) config.PrinterTractorPaper = PrinterTractorPaper;
            if (PrinterBandColourGiven) config.PrinterTractorColour = PrinterTractorColour;
            if (PrinterAssociateGiven) config.PrinterAssociate = PrinterAssociate;
            if (PlainTn3270Given) config.PlainTn3270Only = PlainTn3270Only;
            if (LuNameGiven) config.Ibm3270LuName = LuName;
            if (TlsGiven)
            {
                config.UseTls = UseTls;
                config.TlsStartTls = TlsStartTls;
            }

            if (TlsAcceptInvalidGiven) config.TlsAcceptInvalidCertificate = TlsAcceptInvalidCertificate;
            if (KeepaliveGiven) config.KeepaliveSeconds = KeepaliveSeconds;
            if (MvsMfGiven) config.MvsMfEnabled = MvsMfEnabled;
            if (MvsMfUrlGiven) config.MvsMfUrl = MvsMfUrl;
            if (MvsMfUserGiven) config.MvsMfUser = MvsMfUser;
            if (UnderlineEmptyFieldsGiven) config.Ibm3270UnderlineEmptyInputFields = UnderlineEmptyFields;
            if (KeepLockedKeysGiven) config.Ibm3270KeepKeysTypedWhileLocked = KeepLockedKeys;
            if (GraphicsBoardGiven) config.Tdv2200GraphicsBoardFitted = GraphicsBoard;
            if (PrinterModeGiven) config.Tdv2215PrinterMode = PrinterMode;
            if (TransferBufferSizeGiven) config.Ibm3270TransferBufferSize = TransferBufferSize;
            if (TransferHostGiven) config.Ibm3270FileTransferHost = TransferHost;
        }

        /// <summary>
        /// Puts the values on a connection about to be opened (terminal_open, CONNECT). What was
        /// not given stays null, the default.
        /// </summary>
        /// <param name="parameters">
        /// The connection.
        /// </param>
        public void ApplyTo(ConnectionFactory.ConnectionParameters parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            parameters.DoubleClickPressesEnter = DoubleClickPressesEnter;
            parameters.Font = Font;
            parameters.KeyMap = KeyMap;
            if (ColourSchemeGiven)
            {
                parameters.ColourScheme = ColourScheme;
                if (ColourSchemeForeground != null)
                {
                    parameters.ForegroundColor = ColourSchemeForeground;
                    parameters.BackgroundColor = ColourSchemeBackground;
                }
            }
            parameters.FontSize = FontSize;
            parameters.CardReaderPort = ReaderPort;
            parameters.CardReaderHost = ReaderHost;
            parameters.PrinterOutput = PrinterOutput;
            parameters.PrinterFolder = PrinterFolder;
            parameters.PrinterDeletePdf = PrinterDeletePdf;
            parameters.PrintAction = PrintAction;
            parameters.PrinterQuietSeconds = PrinterQuietSeconds;
            parameters.PrinterLinesPerPage = PrinterLinesPerPage;
            parameters.PrinterTractorPaper = PrinterTractorPaper;
            parameters.PrinterTractorColour = PrinterTractorColour;
            parameters.PrinterAssociate = PrinterAssociate;
            parameters.PlainTn3270Only = PlainTn3270Only == true;
            parameters.Ibm3270LuName = LuName;
            parameters.UseTls = UseTls == true;
            parameters.TlsAcceptInvalidCertificate = UseTls == true && TlsAcceptInvalidCertificate == true;
            parameters.TlsStartTls = UseTls == true && TlsStartTls == true;
            parameters.KeepaliveSeconds = KeepaliveSeconds ?? RetroTerm.Core.Protocols.TelnetKeepalive.DefaultSeconds;
            parameters.MvsMfEnabled = MvsMfEnabled == true;
            parameters.MvsMfUrl = MvsMfUrl;
            parameters.MvsMfUser = MvsMfUser;
            parameters.Ibm3270UnderlineEmptyInputFields = UnderlineEmptyFields == true;
            parameters.Ibm3270KeepKeysTypedWhileLocked = KeepLockedKeys == true;
            parameters.Tdv2200GraphicsBoardFitted = GraphicsBoard != false;
            parameters.Tdv2215PrinterMode = PrinterMode ?? "local";
            parameters.Ibm3270TransferBufferSize = TransferBufferSize ?? RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize;
            parameters.Ibm3270FileTransferHost = TransferHost ?? "tso";
        }
    }
}
