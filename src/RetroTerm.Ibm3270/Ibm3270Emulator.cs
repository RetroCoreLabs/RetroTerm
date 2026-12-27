//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Core.Terminal.Profiles;
using RetroTerm.Core.Transfer;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// An IBM 3278/3279 display station shown through RetroTerm's normal cell buffer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A 3270 is not a stream terminal: the host sends whole records and the terminal edits its
    /// fields locally until the operator presses an attention key. So this class does not use the
    /// base class's escape-sequence parser at all. <see cref="ProcessData"/> takes ONE complete
    /// record (telnet framing already removed by the connection) and hands it to the RetroIO
    /// <see cref="Display3270"/>; the screen is then copied cell by cell into
    /// <see cref="TerminalEmulatorBase.Buffer"/>, which is what the renderer draws.
    /// </para>
    /// <para>
    /// What the terminal sends back (the reply to Enter, a PF key, a read command) leaves through
    /// the base class's DataToSend event as one record without telnet framing; the 3270 connection
    /// adds IAC EOR.
    /// </para>
    /// <para>
    /// The picture is 25 rows: the host's 24, and line 25, the operator information area, built
    /// by RetroIO's <see cref="StatusLine3270"/> in IBM's columns (SY27-2512-6 figures 2-4 to 2-12;
    /// Ronny chose them over x3270's on 29 November 2026). The host never writes line 25; the model 2 is still 24 by
    /// 80 to the host.
    /// </para>
    /// </remarks>
    public sealed class Ibm3270Emulator : TerminalEmulatorBase, ILocalKeyboard, INamedKeyTerminal, IHasOnScreenKeyboards, IConnectionStatusAware, IBreakSource, IStatusLineTerminal, IPointerCursorTerminal, IFieldPaste, IFieldScreen, IHostFileTransfer, ICodePageTerminal, ITn3270EAware, IRuledRowTerminal, IHostRecordOutcomeTerminal, IModelScreenTerminal, IIndicatorLampTerminal, IWindowStatusTerminal, RetroTerm.Core.Logging.IHiddenInputRedaction, IColourSchemeTerminal, ISpecialKeysTerminal, IKeyMapTerminal, IUnderlineEmptyInputTerminal, IStartCursorTerminal, ITypedInputTerminal, ICutTerminal, IIspfMenuKeyTerminal, ITypeAheadTerminal, RetroTerm.Core.Transfer.IHostFileTransferSettings, ILocalCopyTerminal
    {
        // The 3279 colours as x3270 draws them in RGB mode: Common\c3270\cscreen.c, rgbmap (the
        // table wc3270 also takes its blue from, remap_blue in wc3270\screen.c). Fixed RGB, not
        // the theme's palette: a 3279 has its own colours (Ronny, 22 November 2026: align the
        // colours with wc3270), and the theme's dark green background made the blue dim.
        //
        // The BACKGROUND is not one of them. Every cell takes the connection's own background
        // (TerminalColor.Default), so the cells and the border round them are one colour (Ronny,
        // 30 November 2026, after comparing with x3270). x3270's neutral black 0x101010 was
        // painted on every cell until then, while the border showed the theme's green-tinted
        // ground. A 3270 connection with no colours chosen gets black (TerminalColourPresets
        // .DefaultFor), which is where the dim-blue problem above is handled now.
        private static readonly TerminalColor Background = TerminalColor.Default;

        // The colours the cells are drawn in come from the connection's colour scheme (Ronny,
        // 30 November 2026; RetroTerm.Core.Configuration.Ibm3270ColourSchemes is the one place
        // they are defined, IBM 3279 the default, holding the values listed above). Index 1 to 7
        // is X'F1' to X'F7' (index 0 unused); the base colours are unprotected normal,
        // unprotected intensified, protected normal, protected intensified. Written only on the
        // session thread (RepaintInColourScheme), like the buffer they colour.
        private readonly TerminalColor[] _hostColours = new TerminalColor[8];
        private readonly TerminalColor[] _baseColours = new TerminalColor[Ibm3270ColourScheme.BaseColourCount];

        // X'F7' neutral in the scheme: the colour of blank cells and of line 25.
        private TerminalColor NeutralWhite => _hostColours[7];

        // The scheme the connection chose (IColourSchemeTerminal); stored on any thread, drawn
        // on the session thread.
        private volatile Ibm3270ColourScheme _colourScheme = Ibm3270ColourSchemes.Ibm3279;
        private volatile string? _colourSchemeBackground;

        // The 3278 cursor the operator chose: the normal underline (false) or the alternate,
        // reverse-image cursor (true), switched by ALT CURSR; and whether it blinks, switched by
        // CURSR BLINK (GA27-2890-4 p. 2-15 and p. 3-36). A 3278 starts with the normal cursor,
        // steady. Local to the terminal: neither key sends anything to the host.
        private bool _alternateCursor;
        private bool _cursorBlinks;

        // The operator information area: the row under the model's largest screen (line 25 on a
        // model 2, line 44 on a model 4).
        private readonly int _statusRow;

        // The alternate screen: the model's, or a larger one (the oversize constructor).
        private readonly int _alternateColumns;
        private readonly int _alternateRows;

        private readonly TerminalProfile _profile;

        // The largest file transfer structured field, both ways (Display3270.FileTransferLimit):
        // the connection's setting (IHostFileTransferSettings), 16384 until one is applied.
        private volatile int _fileTransferBufferSize = RetroTerm.Core.Transfer.HostFileTransferSettings.DefaultBufferSize;

        // The local ID the Character Sets query reply gives code page 310, the Graphic Escape set
        // (RetroIO Display3270, QueryCode.CharacterSets: "SET 1, flags 0, local ID X'F1'").
        private const byte GraphicEscapeSetId = 0xF1;

        // Not readonly: Reset puts a new one in place, a 3278 just switched on (see Reset).
        private Display3270 _display;

        // The renderer's copy of the programmed symbol sets (PublishProgrammedSymbols).
        private readonly DotSymbolStore _dotSymbols = new DotSymbolStore();

        // True while the connection runs TN3270E (set by the session through ITn3270EAware).
        private bool _inTn3270E;

        // The TN3270E functions agreed (RFC 2355 10.3, 10.5), and whether an SNA session is
        // bound now: a BIND-IMAGE came and no UNBIND after it.
        private bool _bindImageAgreed;
        private bool _sysReqAgreed;
        private bool _bound;

        // How the last host record went (set by ProcessData, read by the session for TN3270E
        // RESPONSES).
        private HostRecordOutcome _lastRecordOutcome = HostRecordOutcome.Applied;

        // The LU name the TN3270E host gave; null when there is none. IBM's line 25 has no place
        // for it (SY27-2512-6 figures 2-4 and 2-5), so it is shown in RetroTerm's window status
        // bar instead (WindowStatusText).
        private string? _luName;

        // The window status bar text (IWindowStatusTerminal), written whole by Paint on the pump
        // thread and read whole on the UI thread.
        private volatile string? _windowStatusText;

        // The PC side of IND$FILE (IHostFileTransfer). Fed by the display's X'D0' fields.
        // Not readonly: built again with each new display (Reset).
        private IndFileTransfer _transfer;

        // True from the moment StartHostFileTransfer types the IND$FILE command until the
        // transfer ends (EndTransfer). While it is, no key changes the screen (Local): a key
        // typed into the middle of a transfer would change the field TSO reads, or send a record
        // the host's IND$FILE does not expect. Volatile: set on the session thread, read by the
        // UI thread where a key press arrives.
        private volatile bool _transferRunning;

        // Where the connection is, for line 25. Set on the session thread by the session.
        private StatusLineConnection _connection = StatusLineConnection.NotConnected;

        /// <summary>
        /// Creates a model 2 (24 x 80) display, with line 25 under it.
        /// </summary>
        public Ibm3270Emulator()
            : this(2)
        {
        }

        /// <summary>
        /// Creates a 3278 of the given model, with its operator information area under it.
        /// </summary>
        /// <remarks>
        /// Every model starts on the default size, 24 by 80, and switches to its alternate size
        /// when the host sends Erase/Write Alternate (GA23-0059-4 p. 3-5; RFC 1576 section 4).
        /// The picture is always as large as the alternate size, with the status row under it;
        /// while the host uses the default size, the cells outside it are drawn blank.
        /// </remarks>
        /// <param name="model">
        /// The model: 2 (24 x 80), 3 (32 x 80), 4 (43 x 80) or 5 (27 x 132).
        /// </param>
        public Ibm3270Emulator(int model)
            : this(model, AlternateColumns(model), AlternateRows(model))
        {
        }

        /// <summary>
        /// Creates a 3278 of the given model whose alternate screen may be larger than the
        /// model's: the "oversize" screen of x3270 (its -oversize option), a size the host learns
        /// from the Query Reply instead of from the model number.
        /// </summary>
        /// <remarks>
        /// <para>
        /// RFC 2355 section 7.1 names the device type for it, IBM-DYNAMIC: "no pre-defined
        /// alternate display size; this value will be passed from the client to host
        /// applications as part of the Query Reply structured field, and it can represent any
        /// display size the client and the host application can support". So a screen larger than
        /// the model's announces <see cref="DynamicTerminalType"/> instead of IBM-3278-n-E
        /// (<see cref="TerminalType"/>), and the Usable Area and Implicit Partition replies carry
        /// the size (RetroIO Display3270). s3270 4.5 does the same: with -oversize 100x50 it
        /// answered TERMINAL-TYPE with IBM-DYNAMIC, and without it IBM-3278-2-E (measured 24
        /// November 2026 with a listener that sent IAC DO TERMINAL-TYPE and SEND).
        /// </para>
        /// <para>
        /// The limits are x3270's, measured on s3270 4.5 the same day: each dimension at least the
        /// model's ("Invalid oversize columns (70): Less than model 2 columns (80)"; 132x20 on a
        /// model 2 refused for its rows), and at most 16383 cells (129x127 taken, 128x128 refused
        /// as "Exceeds protocol limit"). 16383 is the largest 14-bit buffer address plus one: the
        /// implicit partition is "always set to 12/14-bit addressing" (GA23-0059-4 p. 4-4,
        /// 6-88), and 16-bit addresses exist only in a partition made by Create Partition
        /// (p. D-1), which is not built. A size equal to the model's is the model itself and
        /// announces the model's name; what s3270 sends for that case was not measured.
        /// </para>
        /// </remarks>
        /// <param name="model">
        /// The model: 2, 3, 4 or 5. Its default size is still 24 by 80 (GA23-0059-4 p. 3-5).
        /// </param>
        /// <param name="alternateColumns">
        /// Columns of the alternate screen, at least the model's.
        /// </param>
        /// <param name="alternateRows">
        /// Rows of the alternate screen, at least the model's.
        /// </param>
        public Ibm3270Emulator(int model, int alternateColumns, int alternateRows)
            : this(Ibm3278Name(model), alternateColumns, alternateRows)
        {
        }

        /// <summary>
        /// Creates a display by its name, one of ConnectionFactory.Ibm3270Displays (such as
        /// "IBM-3279-2" or "IBM-3277-2"), on its own screen.
        /// </summary>
        /// <param name="display">
        /// The display name.
        /// </param>
        public Ibm3270Emulator(string display)
            : this(display, ScreenColumnsOf(display), ScreenRowsOf(display))
        {
        }

        /// <summary>
        /// Creates a display by its name with an alternate screen that may be larger than its
        /// model's (see the three-number constructor); only a display that announces "-E" may
        /// (<see cref="CheckScreenSize(string, int, int)"/>).
        /// </summary>
        /// <param name="display">
        /// The display name, one of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <param name="alternateColumns">
        /// Columns of the alternate screen, at least the model's.
        /// </param>
        /// <param name="alternateRows">
        /// Rows of the alternate screen, at least the model's.
        /// </param>
        public Ibm3270Emulator(string display, int alternateColumns, int alternateRows)
            : base(CheckedColumns(display, alternateColumns, alternateRows), alternateRows + 1, maxScrollback: 0)
        {
            DisplayName = CanonicalDisplay(display);
            Family = ConnectionFactory.Ibm3270FamilyOf(DisplayName)!;
            int model = ConnectionFactory.Ibm3270ScreenModel(DisplayName);
            Model = model;
            _alternateColumns = alternateColumns;
            _alternateRows = alternateRows;
            _statusRow = alternateRows;
            TerminalType = TerminalTypeFor(DisplayName, alternateColumns, alternateRows);
            _profile = new TerminalProfile(
                name: TerminalType,
                primaryDeviceAttributes: Array.Empty<byte>(),
                secondaryDeviceAttributes: Array.Empty<byte>(),
                features: TerminalFeatures.None,
                recognisedPrivateModes: Array.Empty<int>(),
                keyboardLayout: "IBM3270",
                transportEncoding: TransportEncoding.EightBit,
                columns: alternateColumns,
                rows: _statusRow + 1);
            (_display, _transfer) = CreateDisplay();
            LoadSchemeColours();
            Paint();

            // Every parser message also goes into the protocol trace, right after the record it
            // is about, so the Protocol Monitor shows what the 3270 model made of the record.
            // Subscribed to our own event, so the messages raised here directly (local copy,
            // BIND-IMAGE) go in as well as the ones from Display3270.
            ProtocolError += NoteProtocolErrorInTrace;
        }

        /// <inheritdoc/>
        public Ibm3270ColourScheme ColourScheme => _colourScheme;

        /// <inheritdoc/>
        public string? ColourSchemeBackground => _colourSchemeBackground;

        /// <inheritdoc/>
        public event Action? ColourSchemeChanged;

        /// <inheritdoc/>
        public void ChooseColourScheme(Ibm3270ColourScheme scheme, string? background)
        {
            if (scheme == null) throw new ArgumentNullException(nameof(scheme));
            bool changed = !ReferenceEquals(scheme, _colourScheme)
                || !string.Equals(background, _colourSchemeBackground, StringComparison.OrdinalIgnoreCase);
            _colourSchemeBackground = background;
            _colourScheme = scheme;
            if (changed)
            {
                ColourSchemeChanged?.Invoke();
            }
        }

        /// <inheritdoc/>
        public void RepaintInColourScheme()
        {
            LoadSchemeColours();
            Paint();
        }

        /// <summary>
        /// Gets or sets the IND$FILE transfer buffer size in bytes (IHostFileTransferSettings), the
        /// LIMIN and LIMOUT of the DDM Query Reply. The caller checks it first
        /// (HostFileTransferSettings.CheckBufferSize). The host reads it at its next Read Partition
        /// Query; TK5 sends one when IND$FILE starts, so a change counts from the next transfer.
        /// </summary>
        public int TransferBufferSize
        {
            get => _fileTransferBufferSize;
            set
            {
                // One int, written whole: the session thread reads it when it builds the query
                // reply. Display3270 keeps it from here on, also across a model change.
                _fileTransferBufferSize = value;
                _display.FileTransferLimit = value;
            }
        }

        // The connection's IND$FILE host type (IHostFileTransferSettings.HostType), kept as an int
        // so a write from the UI or MCP thread is one whole store. TSO until a connection sets one.
        private volatile int _fileTransferHost;

        /// <summary>
        /// Gets or sets the kind of host IND$FILE runs on (IHostFileTransferSettings), set from the
        /// connection by Ibm3270ConnectionSettings.ApplyToSession. The emulator itself does nothing
        /// with it: HostFileTransfer reads it to write the command and check the screen.
        /// </summary>
        public RetroTerm.Core.Transfer.HostFileTransferHost HostType
        {
            get => (RetroTerm.Core.Transfer.HostFileTransferHost)_fileTransferHost;
            set => _fileTransferHost = (int)value;
        }

        // The connection's "underline empty input fields" setting; stored on any thread, read by
        // CellFor on the session thread.
        private volatile bool _underlineEmptyInputFields;

        /// <summary>
        /// Gets or sets whether the blank and null positions of an unprotected field with the
        /// underscore highlight draw the underscore too (IUnderlineEmptyInputTerminal). Off by
        /// default. Takes effect at the next paint; RepaintForUnderlineSetting paints at once.
        /// </summary>
        public bool UnderlineEmptyInputFields
        {
            get => _underlineEmptyInputFields;
            set => _underlineEmptyInputFields = value;
        }

        /// <summary>
        /// Paints the screen again with the current underline setting. Call on the session thread.
        /// </summary>
        public void RepaintForUnderlineSetting() => Paint();

        /// <summary>
        /// Sets the cursor this tab starts with, from the Preferences setting
        /// (IStartCursorTerminal). Without a call the terminal starts as the 3278 manual has it,
        /// a steady underline. CURSR BLINK and ALT CURSR switch it from here.
        /// </summary>
        /// <param name="start">
        /// The starting cursor.
        /// </param>
        public void SetStartCursor(Ibm3270StartCursor start)
        {
            _alternateCursor = start == Ibm3270StartCursor.BlinkingBlock;
            _cursorBlinks = start != Ibm3270StartCursor.SteadyUnderline;
            Cursor.Style = CursorStyleFor(_alternateCursor, _cursorBlinks);
        }

        // Copies the chosen scheme into the colour tables the cells are drawn from, and gives the
        // programmed symbol planes the same colours.
        private void LoadSchemeColours()
        {
            Ibm3270ColourScheme scheme = _colourScheme;
            for (int i = 0; i < Ibm3270ColourScheme.HostColourCount; i++)
            {
                _hostColours[i + 1] = FromHex(scheme.HostColours[i]);
            }

            for (int i = 0; i < Ibm3270ColourScheme.BaseColourCount; i++)
            {
                _baseColours[i] = FromHex(scheme.BaseColours[i]);
            }

            // The colours a programmed symbol dot shows for its plane mask: mask = the low three
            // bits of the colour value X'F1' to X'F7' (RetroIO ProgrammedSymbolSet remarks,
            // GA23-0059-4 p. 5-24), drawn in the same colours as the extended colour attribute.
            var planes = new TerminalColor[8];
            for (int mask = 1; mask < 8; mask++)
            {
                planes[mask] = ExtendedColour((byte)(0xF0 + mask), NeutralWhite);
            }

            _dotSymbols.SetPlaneColours(planes);
        }

        // A scheme colour is always valid hex: the schemes are defined in code.
        private static TerminalColor FromHex(string hex)
        {
            if (!TerminalColourMath.TryParseHex(hex, out var c))
            {
                throw new InvalidOperationException("colour scheme value '" + hex + "' is not a colour");
            }

            return TerminalColor.FromRgb(c.R, c.G, c.B);
        }

        /// <summary>
        /// Gets the copy of the programmed symbol sets the renderer draws from.
        /// </summary>
        public override DotSymbolStore? DotSymbols => _dotSymbols;

        /// <summary>
        /// The TERMINAL-TYPE of a screen larger than its model's: "IBM-DYNAMIC" (RFC 2355
        /// section 7.1, and what s3270 4.5 sends with -oversize, measured 24 November 2026).
        /// </summary>
        public const string DynamicTerminalType = "IBM-DYNAMIC";

        /// <summary>
        /// The largest screen, in cells, that 14-bit buffer addresses reach: 16383 (GA23-0059-4
        /// Appendix D). s3270 4.5 refuses 16384 too ("Exceeds protocol limit").
        /// </summary>
        public const int MaximumCells = 0x3FFF;

        /// <summary>
        /// Gets the TERMINAL-TYPE this terminal announces: the model's name, such as
        /// "IBM-3278-4-E", or <see cref="DynamicTerminalType"/> for a larger screen.
        /// </summary>
        public string TerminalType { get; }

        /// <summary>
        /// Gets the columns of the alternate screen, the one Erase/Write Alternate switches to.
        /// </summary>
        public int AlternateScreenColumns => _alternateColumns;

        /// <summary>
        /// Gets the rows of the alternate screen, the one Erase/Write Alternate switches to.
        /// </summary>
        public int AlternateScreenRows => _alternateRows;

        /// <summary>
        /// Gets whether the alternate screen is larger than the model's own.
        /// </summary>
        public bool IsOversize => _alternateColumns != AlternateColumns(Model) || _alternateRows != AlternateRows(Model);

        /// <summary>
        /// Checks an alternate screen size against x3270's limits (see the three-argument
        /// constructor): each dimension at least the model's, and at most
        /// <see cref="MaximumCells"/> cells. The ONE rule: the constructor refuses by it, and the
        /// screen_size argument of terminal_open, CONNECT and CONNSAVE and the Manage
        /// Connections size box are checked by it (through ConnectionFactory, by type name).
        /// </summary>
        /// <param name="model">
        /// The model: 2, 3, 4 or 5.
        /// </param>
        /// <param name="columns">
        /// Columns of the alternate screen.
        /// </param>
        /// <param name="rows">
        /// Rows of the alternate screen.
        /// </param>
        /// <returns>
        /// Null when the size can be built, else what is wrong, naming the limit.
        /// </returns>
        public static string? CheckScreenSize(int model, int columns, int rows)
        {
            int modelColumns = AlternateColumns(model);
            int modelRows = AlternateRows(model);
            if (columns < modelColumns)
            {
                return "a model " + model + " screen has at least " + modelColumns + " columns, got " + columns;
            }

            if (rows < modelRows)
            {
                return "a model " + model + " screen has at least " + modelRows + " rows, got " + rows;
            }

            if ((long)columns * rows > MaximumCells)
            {
                return columns + "x" + rows + " is " + ((long)columns * rows) + " cells, and a screen has at most " + MaximumCells
                    + ": 14-bit buffer addresses reach no further, and 16-bit ones exist only inside a partition the host makes with Create Partition, never in the terminal's own screen (GA23-0059-4 p. 4-4, D-1)";
            }

            return null;
        }

        /// <summary>
        /// The TERMINAL-TYPE a model with this alternate screen announces: the model's name
        /// (<see cref="TerminalTypeFor(int)"/>) when the screen is the model's own, else
        /// <see cref="DynamicTerminalType"/>. The constructor sets <see cref="TerminalType"/> from
        /// this, and ConnectionFactory builds the TN3270 connection's name from it, so the name
        /// on the wire and the screen the host gets cannot disagree.
        /// </summary>
        /// <param name="model">
        /// The model: 2, 3, 4 or 5.
        /// </param>
        /// <param name="columns">
        /// Columns of the alternate screen.
        /// </param>
        /// <param name="rows">
        /// Rows of the alternate screen.
        /// </param>
        /// <returns>
        /// Such as "IBM-3278-2-E" or "IBM-DYNAMIC".
        /// </returns>
        public static string TerminalTypeFor(int model, int columns, int rows)
        {
            return columns == AlternateColumns(model) && rows == AlternateRows(model)
                ? TerminalTypeFor(model)
                : DynamicTerminalType;
        }

        /// <summary>
        /// The points across one character matrix, the same on every 3278 and 3279: 9.
        /// </summary>
        /// <remarks>
        /// GA33-3056-0 (Color and Programmed Symbols, 1979) p. 6-1: "3278 Models 2 and 3 have
        /// matrices of 9 points horizontally by 16 points vertically; 3278 Model 4 and all 3279
        /// models have matrices of 9 points horizontally by 12 points vertically."
        /// </remarks>
        public const int SymbolMatrixWidth = 9;

        /// <summary>
        /// The points down one character matrix of a 3278 model: 16 on models 2 and 3, 12 on
        /// model 4 (GA33-3056-0 p. 6-1, see <see cref="SymbolMatrixWidth"/>). For a display by name
        /// see <see cref="SymbolMatrixHeight(string)"/>.
        /// </summary>
        /// <remarks>
        /// Model 5 is not in that sentence, and the programmed symbol features are offered on
        /// models 2, 3 and 4 only (the same page). No held manual gives the model 5 matrix, so it
        /// keeps 16, the value RetroTerm sent for every model before 29 November 2026; this is NOT
        /// verified (docs\PLAN.md).
        /// </remarks>
        /// <param name="model">
        /// The model, 2 to 5.
        /// </param>
        /// <returns>
        /// The points down.
        /// </returns>
        public static int SymbolMatrixHeight(int model) => model == 4 ? 12 : 16;

        /// <summary>
        /// The points down one character matrix of a display: every 3279 has 12 (GA33-3056-0 p.
        /// 6-1, "3278 Model 4 and all 3279 models have matrices of 9 points horizontally by 12
        /// points vertically"); a 3278 by its model (<see cref="SymbolMatrixHeight(int)"/>).
        /// </summary>
        /// <remarks>
        /// No held manual gives the matrix of the 3277, 3179 or 3180, so they keep 16, NOT
        /// verified (docs\PLAN.md). The value reaches a host only in the Query Reply, which a host
        /// sends only to a "-E" terminal, and none of the three announces "-E".
        /// </remarks>
        /// <param name="display">
        /// The display name, one of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <returns>
        /// The points down.
        /// </returns>
        public static int SymbolMatrixHeight(string display)
        {
            string name = CanonicalDisplay(display);
            string? family = ConnectionFactory.Ibm3270FamilyOf(name);
            if (family == "IBM-3279")
            {
                return 12;
            }

            return family == "IBM-3278" ? SymbolMatrixHeight(ConnectionFactory.Ibm3270ScreenModel(name)) : 16;
        }

        // Refuses a size outside x3270's limits (CheckScreenSize), naming the limit, and gives
        // back the columns for the base constructor.
        private static int CheckedColumns(string display, int columns, int rows)
        {
            string? problem = CheckScreenSize(display, columns, rows);
            if (problem != null)
            {
                throw new ArgumentOutOfRangeException(nameof(columns), columns + "x" + rows, problem);
            }

            return columns;
        }

        // A 3278 as it is when switched on, wired to this emulator: no fields, no data, the
        // keyboard free, the default size.
        private (Display3270 Display, IndFileTransfer Transfer) CreateDisplay()
        {
            var display = new Display3270(24, 80, _alternateRows, _alternateColumns);
            display.InboundRecord += OnInboundRecord;
            display.ProtocolError += OnProtocolError;
            display.Alarm += OnAlarm;

            // File transfer on: the Query Reply then carries DDM, which is what makes IND$FILE
            // pick DFT mode (docs/spec/IBM3270/IND-FILE-TRANSFER.md sections 1.3 and 5; TK5 uses
            // DFT, measured 22 November 2026). 16384 is the default size of section 9 item 1;
            // since 30 November 2026 a connection may set its own (TransferBufferSize).
            display.FileTransferLimit = _fileTransferBufferSize;

            // The character cell, which the Usable Area query reply gives as AW x AH and the
            // Character Sets reply as the programmed symbol slot SDW x SDH (GA23-0059-4 p. 6-87,
            // 6-22): the display's own (SymbolMatrixHeight).
            display.CellWidth = SymbolMatrixWidth;
            display.CellHeight = SymbolMatrixHeight(DisplayName);

            // Where the field outlining lines are drawn in a cell, in those same cell units, for
            // the Field Outlining query reply (GA23-0059-4 p. 6-49, 6-50): the vertical line on the
            // cell's left edge (VPOS 0) and the under/overline on its last pel row (HPOS). That is
            // where the renderer draws them (OutlineEdgesOf, TerminalRenderer.DrawOutlineEdges).
            display.OutlineVerticalPosition = 0;
            display.OutlineHorizontalPosition = display.CellHeight - 1;

            // The 3277 is a one-colour display (docs\spec\IBM3270\MODELS.md, "Mono" [I71]): every
            // colour value is shown as the default (RetroIO Display3270.Color). Every other display
            // keeps the colour RetroTerm has always shown (x3270's behaviour, VARIANTS.md 1.5).
            display.Color = !Is3277;
            var transfer = new IndFileTransfer(display);
            transfer.Finished += OnTransferFinished;
            transfer.Progress += OnTransferProgress;
            return (display, transfer);
        }

        /// <summary>
        /// Puts the terminal back as it is when switched on: a new 3270 screen model with no
        /// fields and no data, the keyboard not locked, the default size, no TN3270E.
        /// </summary>
        /// <remarks>
        /// MainWindow calls this before it reconnects a tab that keeps its emulator. Until 23
        /// November 2026 there was no override, so only the base buffer was cleared and the 3270
        /// model kept everything from the dropped session: measured by
        /// Tn3270ReconnectTests.AResetBeforeAReconnectUnlocksTheKeyboard, a keyboard left waiting
        /// for the host (Enter sent, no answer before the line went) was still waiting on the new
        /// connection. A new model, rather than clearing its fields one by one, cannot miss one.
        /// What the operator chose is not session state and is carried over: the code page and
        /// the screen settings the host reads from the Query Reply.
        /// </remarks>
        public override void Reset()
        {
            base.Reset();

            Display3270 old = _display;
            old.InboundRecord -= OnInboundRecord;
            old.ProtocolError -= OnProtocolError;
            old.Alarm -= OnAlarm;
            _transfer.Finished -= OnTransferFinished;
            _transfer.Progress -= OnTransferProgress;

            // A transfer still running belongs to the dropped session and can never end now:
            // its listener is told, so the file is closed and the tab takes keys again.
            EndTransfer(false, "the terminal was reset before the host finished the transfer");

            (_display, _transfer) = CreateDisplay();
            _display.CodePage = old.CodePage;
            _display.Color = old.Color;
            _display.CellWidth = old.CellWidth;
            _display.CellHeight = old.CellHeight;
            _display.FileTransferLimit = old.FileTransferLimit;

            _inTn3270E = false;
            _bindImageAgreed = false;
            _sysReqAgreed = false;
            _bound = false;
            _luName = null;
            _lastRecordOutcome = HostRecordOutcome.Applied;

            // The new model starts with empty programmed symbol sets, so the renderer's copy must
            // too, or it would draw the dropped session's symbols.
            PublishProgrammedSymbols();
            Paint();
        }

        /// <summary>
        /// Raised when the host sent something the 3270 model rejects or has not built. The text
        /// says what and cites the manual page. Never swallowed: the session shows or logs it.
        /// </summary>
        public event Ibm3270Message? ProtocolError;

        /// <summary>
        /// Raised when the WCC asks for the alarm (GA23-0059-4 p. 3-3).
        /// </summary>
        public event Ibm3270Alarm? Alarm;

        /// <summary>
        /// Raised by the Attn key after its PA1 short read, for the session to send the telnet
        /// break (IBreakSource).
        /// </summary>
        public event BreakRequestedHandler? BreakRequested;

        /// <summary>
        /// Raised for Sys Req and Attn under TN3270E, which go to the host as telnet commands (RFC
        /// 2355 sections 10.5.2 and 11), for the session to hand to the connection.
        /// </summary>
        public event Tn3270EKeyHandler? Tn3270EKeyPressed;

        /// <summary>
        /// The 3278 screen: the model's alternate size, and the status row under it.
        /// </summary>
        public override TerminalProfile Profile => _profile;

        /// <summary>
        /// Gets the 3278 model, 2 to 5.
        /// </summary>
        public int Model { get; }

        /// <summary>
        /// Gets the 3270 screen model, for the key handler and for MCP.
        /// </summary>
        public Display3270 Display => _display;

        /// <summary>
        /// Gets the buffer row line 25 is drawn on, under the alternate screen
        /// (IStatusLineTerminal.StatusRow).
        /// </summary>
        public int StatusRow => _statusRow;

        /// <summary>
        /// Gets why the keyboard is locked, or null when it is not (IStatusLineTerminal).
        /// </summary>
        /// <remarks>
        /// Every lock the operator caused (protected field, too much data, a mandatory field) is
        /// reported as an operator error: the host never lifts those, only Reset does
        /// (Display3270.Reset).
        /// <para>
        /// Since RetroIO 0.1.0-alpha.4 (24 November 2026) the conditions it added have words of
        /// their own, so a script can tell them apart: PWAIT, the active partition waits for the
        /// host while there is more than one partition (GA23-0059-4 p. 2-9, 3-20; the host lifts
        /// it, Reset does not); the invalid-field condition after the host refused a trigger field
        /// (p. 4-24) and a full keystroke queue (p. 4-25 note 4), which RetroIO clears with Reset.
        /// The query-reply TWAIT (RetroIO QueryReplySent, p. 3-20, 10-5) is "waiting for the
        /// host": the host's next write lifts it and Reset does not. Until that date it fell to
        /// the default and was reported as an operator error, which made WAITUNLOCK give up at
        /// once on a lock the host was about to lift.
        /// </para>
        /// </remarks>
        public string? KeyboardLockReason => _display.Lock switch
        {
            KeyboardLock.None => null,
            KeyboardLock.WaitingForHost => Ibm3270LockReasons.WaitingForHost,
            KeyboardLock.QueryReplySent => Ibm3270LockReasons.WaitingForHost,
            KeyboardLock.SystemLock => Ibm3270LockReasons.SystemLock,
            KeyboardLock.PartitionWait => Ibm3270LockReasons.PartitionWait,
            KeyboardLock.InvalidField => Ibm3270LockReasons.InvalidField,
            KeyboardLock.KeystrokeQueueFull => Ibm3270LockReasons.KeystrokeQueueFull,
            _ => Ibm3270LockReasons.OperatorError,
        };

        /// <summary>
        /// Gets the row the thin rule above line 25 is drawn on top of (IRuledRowTerminal), or -1
        /// when the buffer was cut below line 25 and there is no line 25 to set off.
        /// </summary>
        /// <remarks>
        /// A 3277 has no line 25 (its indicators are beside the screen, IIndicatorLampTerminal), so
        /// nothing is set off and there is no rule.
        /// </remarks>
        public int RuleAboveRow => !Is3277 && Buffer.Height > _statusRow ? _statusRow : -1;

        /// <summary>
        /// Gets line 25 as drawn (IStatusLineTerminal), built by the same StatusLine3270 call the
        /// screen is painted from.
        /// </summary>
        public string DrawnStatusLine
        {
            get
            {
                if (Is3277)
                {
                    return LitLights3277();
                }

                Span<char> line = stackalloc char[_alternateColumns];
                StatusLine3270.Build(_display, _connection, _inTn3270E, ExtendedDataStream, line);
                WriteCursorPosition(line);
                return new string(line);
            }
        }

        /// <summary>
        /// Applies ONE complete outbound 3270 record and repaints.
        /// </summary>
        /// <param name="data">
        /// The record, command byte first, no telnet framing.
        /// </param>
        public override void ProcessData(ReadOnlySpan<byte> data)
        {
            BeginBatch();
            try
            {
                // 3270 data takes the screen back from the SSCP (RFC 2355 10.5.2) or from NVT
                // mode, which erases it first (RFC 2355 9.1).
                _display.LeaveSscpLuMode();
                _display.LeaveNvtMode();
                bool applied = _display.ProcessOutbound(data);
                _lastRecordOutcome = applied ? HostRecordOutcome.Applied : ErrorKind(data);

                // A Load PS changes the dots even when a later field fails (p. 5-22: an error
                // found while the RWS is being changed keeps what was loaded), so the copy is made
                // whether or not the record applied.
                if (HoldsLoadProgrammedSymbols(data))
                {
                    PublishProgrammedSymbols();
                }

                // A write with keyboard restore unlocks the keyboard (GA23-0059-4 p. 3-20): the
                // keys kept while it was locked are typed now, before the screen is drawn.
                DrainTypeAhead();
                Paint();

                // The WCC Start Print bit: "initiates a local-copy operation of the display
                // surface at the completion of the write operation" (GA23-0059-4 p. 3-3, Table
                // 3-2 bit 4), and "the screen will be updated prior to print execution" (p. 8-3),
                // so it is printed here, after Paint, from what the screen now shows. A rejected
                // record prints nothing: the write did not complete.
                if (applied && AsksForLocalCopy(data))
                {
                    LocalCopy();
                }

                OnInvalidated();
            }
            finally
            {
                EndBatch();
            }
        }

        /// <summary>
        /// Gets or sets what prints the screen when the host's WCC asks for a local copy
        /// (ILocalCopyTerminal). The session sets it to the one shared print path
        /// (ScreenPrinter), so a host's print and the user's print are the same print.
        /// </summary>
        public Func<string>? LocalCopyPrinter { get; set; }

        /// <summary>
        /// The screen's lines as a local copy prints them: every row of the host's screen as drawn,
        /// leaving out a row that holds only nulls (GA23-0059-4 p. 8-3: "Display lines containing
        /// all nulls are suppressed"). The characters are the ones drawn, so a hidden field prints
        /// blank, as it shows. Line 25 (the operator information area) is not part of the display
        /// surface the host wrote and is not printed.
        /// </summary>
        /// <returns>
        /// The lines, top to bottom.
        /// </returns>
        public override List<string> PrintableScreenLines()
        {
            int rows = _display.Rows;
            int columns = _display.Columns;
            var lines = new List<string>(rows);
            var line = new System.Text.StringBuilder(columns);
            for (int row = 0; row < rows; row++)
            {
                bool allNulls = true;
                line.Clear();
                for (int column = 0; column < columns; column++)
                {
                    int address = (row * columns) + column;
                    if (_display.IsFieldAttribute(address) || _display.GetByte(address) != FormatControl.Null)
                    {
                        allNulls = false;
                    }

                    // A cell drawn as nothing (an empty string) still takes its column on paper.
                    string drawn = Buffer.GetCell(row, column).GetString();
                    line.Append(drawn.Length == 0 ? " " : drawn);
                }

                if (!allNulls)
                {
                    lines.Add(line.ToString());
                }
            }

            return lines;
        }

        /// <summary>
        /// Whether a record carries the WCC Start Print bit (X'08'): a Write, an Erase/Write or an
        /// Erase/Write Alternate (WCC in byte 1, GA23-0059-4 p. 3-3), or a Write Structured Field
        /// holding an Outbound 3270DS structured field (L L X'40' PID, then the command and the
        /// WCC, p. 5-46) for one of those three. Erase All Unprotected has no WCC.
        /// </summary>
        /// <param name="record">
        /// The record, command byte first.
        /// </param>
        /// <returns>
        /// True when the host asked for a local copy.
        /// </returns>
        public static bool AsksForLocalCopy(ReadOnlySpan<byte> record)
        {
            if (record.Length < 2)
            {
                return false;
            }

            byte command = record[0];
            if (command == Command3270.Write || command == Command3270.EraseWrite || command == Command3270.EraseWriteAlternate)
            {
                return (record[1] & Wcc.StartPrinter) != 0;
            }

            if (command != Command3270.WriteStructuredField)
            {
                return false;
            }

            // The structured fields one after another; a length of 0 means "to the end of the
            // record".
            int i = 1;
            while (i + 3 <= record.Length)
            {
                int length = (record[i] << 8) | record[i + 1];
                if (length == 0)
                {
                    length = record.Length - i;
                }

                if (length < 3 || i + length > record.Length)
                {
                    return false;
                }

                if (record[i + 2] == 0x40 && length >= 6)
                {
                    byte inner = record[i + 4];
                    if ((inner == Command3270.Write || inner == Command3270.EraseWrite || inner == Command3270.EraseWriteAlternate)
                        && (record[i + 5] & Wcc.StartPrinter) != 0)
                    {
                        return true;
                    }
                }

                i += length;
            }

            return false;
        }

        // The host's Start Print. On a partitioned screen a local copy prints one partition's
        // viewport (GA23-0059-4 p. 8-6 and 8-7); that is not built, so it is said, not guessed.
        // A failed print is said too: the host does not hear about it here (a real display answers
        // X'0801' when no printer is available, p. 3-3), so the user must.
        private void LocalCopy()
        {
            if (_display.ExplicitPartitioned)
            {
                ProtocolError?.Invoke("The host asked for a local copy (WCC Start Print, GA23-0059-4 p. 3-3) on a partitioned screen; printing one partition's viewport (p. 8-6, 8-7) is not built, so nothing was printed.");
                return;
            }

            Func<string>? printer = LocalCopyPrinter;
            if (printer == null)
            {
                ProtocolError?.Invoke("The host asked for a local copy (WCC Start Print, GA23-0059-4 p. 3-3); this terminal is not in a session that can print, so nothing was printed.");
                return;
            }

            try
            {
                printer();
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                ProtocolError?.Invoke("The host asked for a local copy (WCC Start Print, GA23-0059-4 p. 3-3) and the screen could not be printed: " + ex.Message);
            }
        }

        /// <summary>
        /// Gets how the record given to the last <see cref="ProcessData"/> call went, for a TN3270E
        /// response (RFC 2355 section 10.4.1).
        /// </summary>
        public HostRecordOutcome LastRecordOutcome => _lastRecordOutcome;

        /// <summary>
        /// What the host asked to hear about the next record. A display applies every record the
        /// same way whatever the host wants to hear (RFC 2355 10.4.1: "the receiver must attempt
        /// to process the data"), so it keeps nothing; the connection alone decides what to send.
        /// </summary>
        /// <param name="request">
        /// The record's response flag.
        /// </param>
        public void HostRecordResponseRequested(HostRecordResponseRequest request)
        {
            // Nothing to keep: see the summary.
        }

        /// <summary>
        /// Says which error a refused record is.
        /// </summary>
        /// <remarks>
        /// GA23-0059-4 Appendix A: "For non-SNA environments, all 3270 data stream errors are
        /// rejected with an Op-Check (OC) except for invalid commands. Unsupported commands are
        /// rejected with Command Reject (CR)." So the one question is whether the command byte is
        /// a command at all. The list is the eight commands Display3270.ProcessOutbound takes
        /// (GA23-0059-4 p. 3-2); a command code it does not take is the only command error it
        /// raises, and every other error it raises comes from inside a known command.
        /// </remarks>
        /// <param name="record">
        /// The refused record, command byte first.
        /// </param>
        /// <returns>
        /// Command Reject for an unknown command, Operation Check for everything else.
        /// </returns>
        private static HostRecordOutcome ErrorKind(ReadOnlySpan<byte> record)
        {
            if (record.Length == 0)
            {
                // ProcessOutbound accepts an empty record, so this is not reached; kept so the
                // method never reads past the end.
                return HostRecordOutcome.OperationCheck;
            }

            switch (record[0])
            {
                case Command3270.Write:
                case Command3270.EraseWrite:
                case Command3270.EraseWriteAlternate:
                case Command3270.EraseAllUnprotected:
                case Command3270.ReadBuffer:
                case Command3270.ReadModified:
                case Command3270.ReadModifiedAll:
                case Command3270.WriteStructuredField:
                    return HostRecordOutcome.OperationCheck;
                default:
                    return HostRecordOutcome.CommandReject;
            }
        }

        /// <summary>
        /// Shows the new connection state on line 25.
        /// </summary>
        /// <param name="status">
        /// The connection's new state.
        /// </param>
        public void ConnectionStatusChanged(ConnectionStatus status)
        {
            _connection = status switch
            {
                ConnectionStatus.Connected => StatusLineConnection.Connected,
                ConnectionStatus.Connecting => StatusLineConnection.Connecting,
                _ => StatusLineConnection.NotConnected,
            };

            // The connection is gone, so the host's closing message can never come: the
            // transfer ends here, or its file stays open and the tab refuses keys for ever.
            // IndFileTransfer has no way to stop a transfer the host has opened; the model is
            // replaced by Reset before a reconnect.
            if (status == ConnectionStatus.Disconnected || status == ConnectionStatus.Error)
            {
                EndTransfer(false, "the connection ended before the host finished the transfer");

                // No host will unlock the keyboard now: kept keys are thrown away, as x3270 does
                // when the connection goes (Common\kybd.c, kybd_connect: flush_ta).
                _typeAhead.Clear();
            }

            Refresh();
        }

        /// <summary>
        /// Gets a value indicating whether the connection runs TN3270E, which changes Attn and
        /// Sys Req.
        /// </summary>
        public bool InTn3270E => _inTn3270E;

        /// <summary>
        /// The connection's TN3270E state changed.
        /// </summary>
        /// <param name="on">
        /// True when TN3270E is in force.
        /// </param>
        /// <param name="luName">
        /// The LU name the host gave, or null.
        /// </param>
        /// <param name="bindImage">
        /// True when the BIND-IMAGE function was agreed.
        /// </param>
        /// <param name="sysReq">
        /// True when the SYSREQ function was agreed.
        /// </param>
        /// <param name="responses">
        /// Not used by a display: its responses are the connection's business.
        /// </param>
        public void Tn3270EChanged(bool on, string? luName, bool bindImage, bool sysReq, bool responses)
        {
            _inTn3270E = on;
            _luName = on ? luName : null;
            _bindImageAgreed = on && bindImage;
            _sysReqAgreed = on && sysReq;
            _bound = false;
            Refresh();
        }

        /// <summary>
        /// A TN3270E BIND image, UNBIND, SSCP-LU text or NVT text from the host, on the pump
        /// thread, in order with the 3270 records.
        /// </summary>
        /// <remarks>
        /// BIND-IMAGE: the screen sizes of the BIND are read (RetroIO BindImage, GA23-0061-2
        /// Figure 1-11) and used (Display3270.ApplyBind). UNBIND: the model's sizes come back
        /// (Display3270.Unbind). SSCP-LU and NVT text are shown on the screen
        /// (Display3270.ProcessSscpLuData, ProcessNvtData). Whatever is refused is said through
        /// <see cref="ProtocolError"/>.
        /// </remarks>
        /// <param name="kind">
        /// What the message is.
        /// </param>
        /// <param name="data">
        /// Its data part.
        /// </param>
        public void Tn3270EHostMessageReceived(Tn3270EHostMessage kind, ReadOnlySpan<byte> data)
        {
            BeginBatch();
            try
            {
                switch (kind)
                {
                    case Tn3270EHostMessage.BindImage:
                        _bound = true;
                        if (BindImage.TryRead(data, out BindImage bind, out string? error))
                        {
                            _display.ApplyBind(bind);
                        }
                        else
                        {
                            ProtocolError?.Invoke("TN3270E BIND-IMAGE not used: " + error);
                        }

                        break;
                    case Tn3270EHostMessage.Unbind:
                        _bound = false;
                        _display.Unbind();
                        break;
                    case Tn3270EHostMessage.SscpLuData:
                        _display.ProcessSscpLuData(data);
                        break;
                    case Tn3270EHostMessage.NvtData:
                        _display.ProcessNvtData(data);
                        break;
                }

                // Any of these can leave the keyboard unlocked: kept keys are typed now.
                DrainTypeAhead();
                Paint();
                OnInvalidated();
            }
            finally
            {
                EndBatch();
            }
        }

        /// <summary>
        /// Copies the operator's local change (typing, cursor moves) to the screen.
        /// Call after any key that the 3270 handles locally.
        /// </summary>
        public void Refresh()
        {
            BeginBatch();
            try
            {
                Paint();
                OnInvalidated();
            }
            finally
            {
                EndBatch();
            }
        }

        /// <summary>
        /// Raised when the operator pressed a 3270 key whose function is not built yet (the text
        /// names it). The key is still taken, so it never reaches the host as stray bytes.
        /// </summary>
        public event Ibm3270Message? KeyNotBuilt;

        // The ISPF shortcut's modifiers (IIspfMenuKeyTerminal), kept as an int so the UI thread
        // can set it while the session thread reads it.
        private int _ispfMenuKey = (int)Ibm3270IspfMenuKeys.ForThisSystem();

        // What the last ISPF shortcut could not do, for the window status bar; null when nothing.
        private volatile string? _keyNotice;

        /// <summary>
        /// Gets or sets which modifiers, held with a letter, pick an ISPF action-bar choice
        /// (IIspfMenuKeyTerminal). The app sets it on each new tab from Preferences; without that
        /// it is this system's default (Ibm3270IspfMenuKeys.ForThisSystem).
        /// </summary>
        public Ibm3270IspfMenuKey IspfMenuKey
        {
            get => (Ibm3270IspfMenuKey)System.Threading.Volatile.Read(ref _ispfMenuKey);
            set => System.Threading.Volatile.Write(ref _ispfMenuKey, (int)value);
        }

        // The ISPF shortcut on the session thread: the first character on the screen's first row
        // that is the letter (either case) and shown underlined - extended highlight X'F4'
        // underscore, the character's own or else its field's, as CellFor draws it (GA23-0059-4
        // p. 4-18) - gets the cursor, and Enter is pressed. This is what tnz does on Alt+letter
        // (zti.py, read only; KEYBOARD.md section 7.1): on an ISPF screen the first row is the
        // action bar. Only cells of the active partition count, since the cursor lives there
        // (p. 2-5). No such letter: nothing is sent, and the window status bar says why.
        private void PickActionBarLetter(char letter)
        {
            int columns = _display.Columns;
            for (int column = 0; column < columns; column++)
            {
                if (!_display.TryGetScreenPosition(0, column, out Partition3270? partition, out int address)
                    || partition == null || partition != _display.ActivePartition
                    || partition.IsFieldAttribute(address))
                {
                    continue;
                }

                int fa = partition.GetFieldAttributeFor(address);
                byte attribute = fa >= 0 ? partition.GetByte(fa) : (byte)0;
                if ((attribute & FieldAttribute.DisplayMask) == FieldAttribute.NonDisplay)
                {
                    continue;
                }

                byte highlight = partition.GetCharacterHighlight(address);
                if (highlight == 0 && fa >= 0)
                {
                    highlight = partition.GetFieldHighlight(fa);
                }

                // Any value with the underscore bit (X'F4', X'F5', ...), as drawn in CellFor.
                if ((highlight & 0x04) == 0)
                {
                    continue;
                }

                // Only a character of the screen's own code page can be a letter of a word; a
                // code page 310 or programmed symbol cell is skipped, as CellFor draws it apart.
                byte charset = Display3270.GetCharacterSetAt(partition, address);
                if (charset == GraphicEscapeSetId || (charset >= 0x40 && charset <= 0xEF))
                {
                    continue;
                }

                char c = _display.CodePage.ToUnicode(partition.GetByte(address));
                if (char.ToUpperInvariant(c) != letter)
                {
                    continue;
                }

                CursorPlaced(address, pressEnter: true);
                _display.MoveCursor(address);
                _display.Attention(Aid.Enter);
                return;
            }

            _keyNotice = Ibm3270IspfMenuKeys.Describe(IspfMenuKey) + "+" + letter
                + ": no underlined " + letter + " on the first row, nothing sent";
        }

        // The connection's key map (Ronny, 30 November 2026); see KeyMap.
        private Ibm3270KeyMap _keyMap = Ibm3270KeyMaps.RetroTermDefault;

        /// <summary>
        /// Gets or sets the key map the PC keyboard goes through: which PC key presses which 3270
        /// key. The connection chooses it (Ibm3270KeyMaps.Choose); RetroTerm default unless it
        /// chose another. Read at every key press, so a change takes effect at the next key.
        /// </summary>
        public Ibm3270KeyMap KeyMap
        {
            get => System.Threading.Volatile.Read(ref _keyMap);
            set => System.Threading.Volatile.Write(ref _keyMap, value ?? Ibm3270KeyMaps.RetroTermDefault);
        }

        /// <summary>
        /// A PC key press: turned into a 3270 key name through the key map (<see cref="KeyMap"/>)
        /// and pressed through the one name table (PressNamedKey) that SENDKEY, MCP and the
        /// on-screen keyboard also use.
        /// </summary>
        /// <param name="keyName">
        /// The Avalonia key name.
        /// </param>
        /// <param name="shift">
        /// Shift held.
        /// </param>
        /// <param name="control">
        /// Ctrl held.
        /// </param>
        /// <param name="alt">
        /// Alt held.
        /// </param>
        /// <returns>
        /// True when taken.
        /// </returns>
        public bool HandleKey(string keyName, bool shift, bool control, bool alt)
        {
            // RetroTerm's own keys (zoom, copy, paste, find, the tab keys) are never the 3270's,
            // whatever the map says: left untaken, so they reach the canvas and the window.
            // Before 30 November 2026 Ctrl+T, Ctrl+W and Ctrl+Tab were swallowed here on a 3270
            // tab (taken as an unused Ctrl key), so they did nothing there.
            if (Ibm3270KeyMaps.IsReserved(new PcKeyChord(keyName, shift, control, alt), out _))
            {
                return false;
            }

            // A note left on the window status bar by the last ISPF shortcut goes at the next key.
            _keyNotice = null;

            // The ISPF action-bar shortcut (IIspfMenuKeyTerminal; KEYBOARD.md section 7.1 and
            // section 8.1 clash 1). A key the map gives a 3270 key of its own, exactly as pressed,
            // stays that key: Alt+Shift+B is ALT CURSR and is not the shortcut for B. The Shift
            // rule's fallback (Alt+Shift+C pressing what Alt+C presses) gives way to the shortcut.
            if (Ibm3270IspfMenuKeys.IsShortcut(IspfMenuKey, keyName, shift, control, alt, out char letter)
                && KeyMap.Lookup(new PcKeyChord(keyName, shift, control, alt)) == null)
            {
                Local(() => PickActionBarLetter(letter));
                return true;
            }

            string? name = KeyMap.Resolve(keyName, shift, control, alt);

            // Ctrl+Shift belongs to RetroTerm itself (copy, paste, find, previous tab), except the
            // keys the map gives a 3270 name (the default map: jump, scroll up, scroll down;
            // Ronny, 29 November 2026). Any other Ctrl+Shift key is left untaken.
            if (control && shift && name == null)
            {
                return false;
            }

            if (name == null)
            {
                // Ctrl+Alt with no 3270 key is left untaken. On Windows that is how the AltGr key
                // arrives (Avalonia reports it as Ctrl and Alt both held), and AltGr+key types a
                // character on many layouts (Norwegian AltGr+2 @, AltGr+E the euro sign). Avalonia
                // drops the typed character when the key press is taken (Win32 WindowImpl ignores
                // the WM_CHAR after a handled WM_KEYDOWN, Avalonia 12.1.3), so taking it here lost
                // every AltGr character on a 3270 tab. Untaken, the character comes back through
                // HandleText; a Ctrl+Alt key that types nothing simply does nothing.
                if (control && alt)
                {
                    return false;
                }

                // Taken but unused: a Ctrl or Alt key is not typed text. Untaken plain keys
                // (letters, digits) come back through HandleText.
                return control || alt;
            }

            if (PressNamedKey(name, out string? reason) == NamedKeyResult.NotBuilt)
            {
                KeyNotBuilt?.Invoke(reason!);
            }

            return true;
        }

        /// <summary>
        /// The 3270 key a PC key gives in the RetroTerm default map (Ibm3270KeyMaps.RetroTermDefault:
        /// docs\spec\IBM3270\KEYBOARD.md section 7, what x3270 and tnz map, with Ronny's choices of
        /// 22 November 2026: Alt+letter gives 3270 keys as in x3270, and PgUp/PgDn are PF7/PF8 as
        /// in tnz). A tab goes through its own map (<see cref="KeyMap"/>).
        /// </summary>
        /// <param name="keyName">
        /// The Avalonia key name.
        /// </param>
        /// <param name="shift">
        /// Shift held.
        /// </param>
        /// <param name="control">
        /// Ctrl held.
        /// </param>
        /// <param name="alt">
        /// Alt held.
        /// </param>
        /// <returns>
        /// The 3270 key name, or null when the PC key is not a 3270 key.
        /// </returns>
        public static string? PcKeyToName(string keyName, bool shift, bool control, bool alt)
            => Ibm3270KeyMaps.RetroTermDefault.Resolve(keyName, shift, control, alt);

        /// <summary>
        /// Whether a 3270 key goes to the host (an attention key: Enter, Clear, PA, PF, Attn, Sys Req,
        /// Cursor Select) rather than only changing the screen (GA23-0059-4 p. 3-12, the AID list).
        /// </summary>
        /// <param name="name">
        /// The key name, as in <see cref="KeyNames"/>.
        /// </param>
        /// <returns>
        /// True for an attention key.
        /// </returns>
        public static bool IsAttentionKey(string name)
        {
            return name is "ENTER" or "CLEAR" or "PA1" or "PA2" or "PA3" or "ATTN" or "SYSREQ" or "CURSORSELECT"
                || (name.Length > 2 && name[0] == 'P' && name[1] == 'F');
        }

        /// <summary>
        /// The keyboards the on-screen keyboard window offers for this terminal: the 3278 and the 3270 PC.
        /// </summary>
        public IReadOnlyList<KeyboardDescription> OnScreenKeyboards => Ibm3270Keyboards.All;

        /// <summary>
        /// The prefix scripts and MCP use for this terminal's keys, as in IBM.PF3.
        /// </summary>
        public string KeyFamily => "IBM";

        /// <summary>
        /// Every key name this terminal knows, built or not.
        /// </summary>
        public IReadOnlyList<string> KeyNames => AllKeyNames;

        /// <summary>
        /// Every key name, without an emulator, for the Key Reference window.
        /// </summary>
        public static IReadOnlyList<string> AllKeyNamesForReference => AllKeyNames;

        // Every 3270 key RetroTerm knows by name: the one list in Core (Ibm3270KeyNames), which
        // the key maps and the key map editor use too.
        private static readonly IReadOnlyList<string> AllKeyNames = Ibm3270KeyNames.All;

        /// <summary>
        /// The 3270 keys for the special-keys bar (Ronny, 30 November 2026): the AID keys
        /// PF1 to PF24, PA1 to PA3 and Clear, then Attn and SysReq, then the local editing keys
        /// Reset, Erase EOF, Erase Input, Dup and Field Mark. Every name is one of KeyNames, so a
        /// button goes through PressNamedKey exactly as SENDKEY IBM.name does.
        /// </summary>
        private static readonly SpecialKey[] Ibm3270SpecialKeys = BuildSpecialKeys();

        /// <inheritdoc/>
        public IReadOnlyList<SpecialKey> SpecialKeys => Ibm3270SpecialKeys;

        /// <summary>
        /// Builds the bar's key list.
        /// </summary>
        /// <returns>
        /// The keys in the order the bar shows them.
        /// </returns>
        private static SpecialKey[] BuildSpecialKeys()
        {
            var keys = new SpecialKey[24 + 11];
            for (int i = 0; i < 24; i++)
            {
                string pf = "PF" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                keys[i] = new SpecialKey(pf, "IBM." + pf);
            }

            keys[24] = new SpecialKey("PA1", "IBM.PA1");
            keys[25] = new SpecialKey("PA2", "IBM.PA2");
            keys[26] = new SpecialKey("PA3", "IBM.PA3");
            keys[27] = new SpecialKey("Clear", "IBM.CLEAR");
            keys[28] = new SpecialKey("Attn", "IBM.ATTN");
            keys[29] = new SpecialKey("SysReq", "IBM.SYSREQ");
            keys[30] = new SpecialKey("Reset", "IBM.RESET");
            keys[31] = new SpecialKey("Erase EOF", "IBM.ERASEEOF");
            keys[32] = new SpecialKey("Erase Input", "IBM.ERASEINPUT");
            keys[33] = new SpecialKey("Dup", "IBM.DUP");
            keys[34] = new SpecialKey("Field Mark", "IBM.FIELDMARK");
            return keys;
        }

        /// <summary>
        /// Presses a 3270 key by its name.
        /// </summary>
        /// <param name="name">
        /// The key name without the family, such as PF3 or ENTER.
        /// </param>
        /// <param name="notBuiltReason">
        /// Set to the reason when the key is known but not built yet.
        /// </param>
        /// <returns>
        /// Whether the key was pressed, is unknown, or is not built yet.
        /// </returns>
        public NamedKeyResult PressNamedKey(string name, out string? notBuiltReason)
        {
            notBuiltReason = null;
            string key = name.ToUpperInvariant();

            if (key.Length >= 3 && key.StartsWith("PF", StringComparison.Ordinal)
                && int.TryParse(key.AsSpan(2), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int pf))
            {
                if (pf < 1 || pf > 24)
                {
                    return NamedKeyResult.UnknownName;
                }

                Attention(key, Aid.Pf(pf));
                return NamedKeyResult.Pressed;
            }

            switch (key)
            {
                case "ENTER": Attention(key, Aid.Enter); return NamedKeyResult.Pressed;
                case "CLEAR": Attention(key, Aid.Clear); return NamedKeyResult.Pressed;
                case "PA1": Attention(key, Aid.PA1); return NamedKeyResult.Pressed;
                case "PA2": Attention(key, Aid.PA2); return NamedKeyResult.Pressed;
                case "PA3": Attention(key, Aid.PA3); return NamedKeyResult.Pressed;
                case "RESET": Local(() => { KeyTyped(key); ResetKey(); }); return NamedKeyResult.Pressed;
                case "TAB": Keyed(key, () => _display.Tab()); return NamedKeyResult.Pressed;
                case "HOME": Keyed(key, () => _display.Home()); return NamedKeyResult.Pressed;
                case "LEFT": Keyed(key, () => _display.MoveCursorBy(-1, 0)); return NamedKeyResult.Pressed;
                case "RIGHT": Keyed(key, () => _display.MoveCursorBy(1, 0)); return NamedKeyResult.Pressed;
                case "UP": Keyed(key, () => _display.MoveCursorBy(0, -1)); return NamedKeyResult.Pressed;
                case "DOWN": Keyed(key, () => _display.MoveCursorBy(0, 1)); return NamedKeyResult.Pressed;
                case "BACKTAB": Keyed(key, () => _display.BackTab()); return NamedKeyResult.Pressed;
                case "NEWLINE": Keyed(key, () => _display.NewLine()); return NamedKeyResult.Pressed;
                case "BACKSPACE": Keyed(key, () => _display.Erase()); return NamedKeyResult.Pressed; // erase left, as wc3270 (Ronny, 23 November 2026)
                case "DELETE": Keyed(key, () => _display.Delete()); return NamedKeyResult.Pressed;
                case "INSERT": Keyed(key, () => _display.ToggleInsert()); return NamedKeyResult.Pressed;
                case "END": Keyed(key, () => _display.FieldEnd()); return NamedKeyResult.Pressed;
                case "ERASEEOF": Keyed(key, () => _display.EraseEndOfField()); return NamedKeyResult.Pressed;
                case "ERASEINPUT": Keyed(key, () => _display.EraseInput()); return NamedKeyResult.Pressed;
                case "DUP": Keyed(key, () => _display.Dup()); return NamedKeyResult.Pressed;
                case "FIELDMARK": Keyed(key, () => _display.FieldMark()); return NamedKeyResult.Pressed;
                case "ATTN":
                    Local(() =>
                    {
                        KeyTyped(key);
                        if (_inTn3270E)
                        {
                            // x3270 Attn_action, TN3270E: IAC IP only when an SNA session is
                            // bound (net_bound: a BIND-IMAGE came), otherwise Minus Function.
                            // RFC 2355 section 11: "the client should transmit a Telnet IP".
                            if (_bound)
                            {
                                // The Attn key locks the keyboard with the clock until the host
                                // answers with a keyboard restore (GA27-2890-4 p. 3-32,
                                // GA23-0059-4 p. 3-20). In TN3270E the key itself goes out as
                                // telnet IP and never reaches Display3270.Attn, so the lock is
                                // set here without sending anything.
                                _display.LockForAttention();
                                Tn3270EKeyPressed?.Invoke(Tn3270EKey.Attention);
                            }
                            else
                            {
                                _display.RefuseFunction();
                            }

                            return;
                        }

                        // x3270 Attn_action in plain TN3270: PA1, then TELNET BREAK.
                        _display.Attn();
                        BreakRequested?.Invoke();
                    });
                    return NamedKeyResult.Pressed;
                case "SYSREQ":
                    // Plain TN3270: the test request read (Display3270.SysReq, GA23-0059-4 p. 9-3),
                    // as x3270 SysReq_action sends AID_SYSREQ. TN3270E: telnet Abort Output when
                    // the SYSREQ function was agreed (RFC 2355 10.5.2), which the connection sends;
                    // without it nothing, as x3270 net_abort does nothing.
                    Local(() =>
                    {
                        KeyTyped(key);
                        if (!_inTn3270E)
                        {
                            _display.SysReq();
                        }
                        else if (_sysReqAgreed)
                        {
                            Tn3270EKeyPressed?.Invoke(Tn3270EKey.SysReq);
                        }
                    });

                    return NamedKeyResult.Pressed;
                case "CURSORSELECT": Keyed(key, () => _display.CursorSelect()); return NamedKeyResult.Pressed;

                // The partition keys, all in RetroIO's Display3270, which holds the rules: Jump
                // does nothing in implicit partition state or with a single partition (TWAIT,
                // p. 3-20), and a scroll at the end of the presentation space does nothing with no
                // indicator (p. 7-17).
                case "JUMP": Local(() => { KeyTyped(key); _display.JumpPartition(); }); return NamedKeyResult.Pressed;
                case "SCROLLUP": Local(() => { KeyTyped(key); _display.ScrollUp(); }); return NamedKeyResult.Pressed;
                case "SCROLLDOWN": Local(() => { KeyTyped(key); _display.ScrollDown(); }); return NamedKeyResult.Pressed;

                // GA27-2890-4 p. 3-36: CURSR BLINK starts or stops the blinking, ALT CURSR switches
                // between the normal (underline) and the alternate (reverse image) cursor. Both
                // work on either cursor and never reach the host. Through Local, so they are
                // refused like any other key while a file transfer owns the screen.
                case "CURSORBLINK": Local(() => { KeyTyped(key); _cursorBlinks = !_cursorBlinks; }); return NamedKeyResult.Pressed;
                case "ALTCURSOR": Local(() => { KeyTyped(key); _alternateCursor = !_alternateCursor; }); return NamedKeyResult.Pressed;
                default: return NamedKeyResult.UnknownName;
            }
        }

        /// <summary>
        /// Types text into the field at the cursor. A refused character (protected field, keyboard
        /// locked, not in code page 037) is dropped, as on the real terminal.
        /// </summary>
        /// <param name="text">
        /// The typed text.
        /// </param>
        /// <returns>
        /// Always true: no typed text may reach the host directly.
        /// </returns>
        public bool HandleText(string text)
        {
            return Local(() =>
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\r' || c == '\n')
                    {
                        continue;
                    }

                    // Kept, in order with the keys, while the keyboard waits on the host and the
                    // connection keeps keys typed while locked (KeepKeysTypedWhileLocked).
                    if (_keepKeysTypedWhileLocked && (_typeAhead.Count > 0 || IsHostWait(_display.Lock)))
                    {
                        _typeAhead.Enqueue(() => TypeAndReport(c));
                        continue;
                    }

                    TypeAndReport(c);
                }
            });
        }

        /// <summary>
        /// Where a key's effect on the screen runs: the session's pump thread, set by TerminalSession.
        /// Null (no session, a test) runs the change at once.
        /// </summary>
        public SessionThreadRunner? SessionThread { get; set; }

        /// <summary>
        /// Gets or sets whether a double click presses Enter (true, the default, as tnz does) or
        /// selects the word (false, as wc3270 and x3270 do).
        /// </summary>
        public bool DoubleClickPressesEnter { get; set; } = true;

        /// <summary>
        /// A mouse click on the screen: the cursor goes to that cell; a double click also presses
        /// Enter (IPointerCursorTerminal, as tnz does).
        /// </summary>
        /// <remarks>
        /// Line 25 and anything below the host's rows is not a buffer address, so a click there is
        /// not taken. While the keyboard is locked Display3270.MoveCursor refuses the move, as it
        /// refuses the arrow keys, and the Enter is refused the same way.
        /// </remarks>
        /// <param name="row">
        /// The row, from 0.
        /// </param>
        /// <param name="column">
        /// The column, from 0.
        /// </param>
        /// <param name="doubleClick">
        /// True for the second click of a double click.
        /// </param>
        /// <returns>
        /// True when the click was on the host's screen.
        /// </returns>
        public bool PointerClick(int row, int column, bool doubleClick)
        {
            // The screen position is looked up through the viewports (RetroIO TryGetScreenPosition,
            // which accounts for a scrolled window), so a click lands on the character drawn
            // there. A click in a partition that is not the active one is not taken: the cursor
            // lives in the active partition (GA23-0059-4 p. 2-5), and the only key that changes it
            // is the jump key (p. 2-5), which a mouse click is not.
            if (!_display.TryGetScreenPosition(row, column, out Partition3270? partition, out int address)
                || partition == null || partition != _display.ActivePartition)
            {
                return false;
            }

            // Double click set to select the word (wc3270, x3270): not taken, so the canvas keeps
            // its word selection and the cursor stays where the first click put it.
            if (doubleClick && !DoubleClickPressesEnter)
            {
                return false;
            }

            Local(() =>
            {
                CursorPlaced(address, doubleClick);
                _display.MoveCursor(address);
                if (doubleClick)
                {
                    _display.Attention(Aid.Enter);
                }
            });
            return true;
        }

        /// <summary>
        /// Pastes into the fields as x3270's paste does (Display3270.Paste): a line break goes to
        /// the input field on the next row and never presses Enter (IFieldPaste).
        /// </summary>
        /// <param name="text">
        /// The pasted text.
        /// </param>
        public void PasteIntoFields(string text)
        {
            Local(() =>
            {
                InputTyped?.Invoke(TypedInput.Paste(text));
                _display.Paste(text);
            });
        }
        /// <summary>
        /// Blanks the selected cells of the active partition that the operator may type into, as
        /// x3270's Cut does (ICutTerminal; RetroIO Display3270.CutCharacter). Call it on the
        /// session thread. A cell drawn from another partition is left alone: the keyboard works
        /// on the active partition only (GA23-0059-4 p. 2-5).
        /// </summary>
        /// <param name="runs">
        /// The selected cells, one run per row, rows and columns counted from 0 on the screen.
        /// </param>
        /// <returns>
        /// How many cells were blanked.
        /// </returns>
        public int CutCells(IReadOnlyList<CellRun> runs)
        {
            if (runs == null) throw new ArgumentNullException(nameof(runs));

            // An IND$FILE transfer owns the screen, as it does for every key (Local).
            if (_transferRunning)
            {
                return 0;
            }

            int blanked = 0;
            for (int i = 0; i < runs.Count; i++)
            {
                CellRun run = runs[i];
                for (int column = run.FirstColumn; column <= run.LastColumn; column++)
                {
                    // Through the viewports, as a click is, so the cell is the one drawn there.
                    if (_display.TryGetScreenPosition(run.Row, column, out Partition3270? partition, out int address)
                        && partition != null && partition == _display.ActivePartition
                        && _display.CutCharacter(address))
                    {
                        blanked++;
                    }
                }
            }

            Refresh();
            return blanked;
        }


        /// <summary>
        /// Lists every field for the FIELDS command (IFieldScreen).
        /// </summary>
        /// <remarks>
        /// One line per field, in buffer order:
        ///  - its number from 1, then the row and column of its first character (counted from 1),
        ///    and its length, the positions up to the next field attribute.
        ///  - its kind: protected or input, then numeric, hidden (nondisplay), bright
        ///    (intensified) and modified (MDT set) when they apply (GA23-0059-4 p. 4-13).
        ///  - its extended colour by name (GA23-0061-2 p. 2-10), when the host set one.
        ///  - its text as drawn, in quotes. A hidden field is drawn blank, so its text is never
        ///    given, whatever the host put in it (a password).
        /// Called on the session thread, after Paint, so the drawn text is the current screen.
        /// </remarks>
        /// <returns>
        /// The lines, or "no fields (unformatted screen)".
        /// </returns>
        public bool? IsProtectedAt(int row, int column)
        {
            int size = _display.Size;
            int columns = _display.Columns;
            if (row < 0 || column < 0 || column >= columns || row * columns + column >= size)
            {
                return null;
            }

            // The field a cell belongs to is the one whose attribute comes before it, wrapping
            // round the end of the buffer (GA23-0059-4, the field attribute starts a field that
            // runs to the next one). A field attribute position belongs to its own field.
            int address = row * columns + column;
            for (int step = 0; step < size; step++)
            {
                int a = (address - step + size) % size;
                if (_display.IsFieldAttribute(a))
                {
                    return FieldAttribute.IsProtected(_display.GetByte(a));
                }
            }

            return null; // no field attribute anywhere: an unformatted screen
        }

        public string DescribeFields()
        {
            int size = _display.Size;
            int columns = _display.Columns;
            var text = new System.Text.StringBuilder(size + 256);
            int number = 0;
            for (int fa = 0; fa < size; fa++)
            {
                if (!_display.IsFieldAttribute(fa))
                {
                    continue;
                }

                number++;
                byte attribute = _display.GetByte(fa);
                int first = (fa + 1) % size;
                int length = 0;
                var content = new System.Text.StringBuilder(columns);
                for (int a = first; !_display.IsFieldAttribute(a) && length < size; a = (a + 1) % size)
                {
                    content.Append(Buffer.GetCell(a / columns, a % columns).GetString());
                    length++;
                }

                bool hidden = (attribute & FieldAttribute.DisplayMask) == FieldAttribute.NonDisplay;
                text.Append("field ").Append(number)
                    .Append(" row ").Append((first / columns) + 1)
                    .Append(" col ").Append((first % columns) + 1)
                    .Append(" length ").Append(length)
                    .Append(FieldAttribute.IsProtected(attribute) ? " protected" : " input");
                if ((attribute & FieldAttribute.Numeric) != 0)
                {
                    text.Append(" numeric");
                }

                if (hidden)
                {
                    text.Append(" hidden");
                }
                else if ((attribute & FieldAttribute.DisplayMask) == FieldAttribute.Intensified)
                {
                    text.Append(" bright");
                }

                if ((attribute & FieldAttribute.Mdt) != 0)
                {
                    text.Append(" modified");
                }

                string? colour = ColourName(_display.GetFieldColor(fa));
                if (colour != null)
                {
                    text.Append(" colour ").Append(colour);
                }

                text.Append(" \"").Append(content.ToString().TrimEnd()).Append("\"\n");
            }

            return number == 0 ? "no fields (unformatted screen)" : text.ToString().TrimEnd('\n');
        }

        /// <summary>
        /// Replaces one input field's text (IFieldScreen): cursor to its first position, Erase
        /// EOF, then the text typed through Display3270.Type, the operator's own path, so the
        /// field's rules (numeric, overflow) apply as they would to a person typing.
        /// </summary>
        /// <param name="number">
        /// The field number from DescribeFields, from 1.
        /// </param>
        /// <param name="text">
        /// The text.
        /// </param>
        /// <returns>
        /// Null when done, or the reason it was refused.
        /// </returns>
        public string? FillField(int number, string text)
        {
            if (_display.Lock != KeyboardLock.None)
            {
                return "the keyboard is locked (" + KeyboardLockReason + ")";
            }

            int size = _display.Size;
            int found = 0;
            for (int fa = 0; fa < size; fa++)
            {
                if (!_display.IsFieldAttribute(fa) || ++found != number)
                {
                    continue;
                }

                if (FieldAttribute.IsProtected(_display.GetByte(fa)))
                {
                    return "field " + number + " is protected";
                }

                int first = (fa + 1) % size;
                int length = 0;
                for (int a = first; !_display.IsFieldAttribute(a) && length < size; a = (a + 1) % size)
                {
                    length++;
                }

                if (text.Length > length)
                {
                    return "field " + number + " holds " + length + " characters, the text has " + text.Length;
                }

                _display.MoveCursor(first);
                _display.EraseEndOfField();
                for (int i = 0; i < text.Length; i++)
                {
                    if (!_display.Type(text[i]))
                    {
                        return "the field refused '" + text[i] + "' (keyboard now " + (KeyboardLockReason ?? "unlocked") + ")";
                    }
                }

                Refresh();
                return null;
            }

            return "there is no field " + number + " (the screen has " + found + ")";
        }

        /// <summary>
        /// Moves the cursor to a cell (IFieldScreen), refused while the keyboard is locked.
        /// </summary>
        /// <param name="row">
        /// The row, from 1.
        /// </param>
        /// <param name="column">
        /// The column, from 1.
        /// </param>
        /// <returns>
        /// Null when moved, or the reason it was refused.
        /// </returns>
        public string? MoveCursorTo(int row, int column)
        {
            int columns = _display.Columns;
            int rows = _display.Size / columns;
            if (row < 1 || row > rows || column < 1 || column > columns)
            {
                return "row " + row + " column " + column + " is not on the " + rows + " by " + columns + " screen";
            }

            if (_display.Lock != KeyboardLock.None)
            {
                return "the keyboard is locked (" + KeyboardLockReason + ")";
            }

            _display.MoveCursor(((row - 1) * columns) + column - 1);
            Refresh();
            return null;
        }

        /// <summary>
        /// The base code pages a connection can be set to, as their IBM numbers in RetroIO's
        /// order ("37", "273", "277", ...): the words the script and MCP <c>codepage</c> argument
        /// accepts (ConnectionFactory.Ibm3270CodePageNumbers reads this by name).
        /// </summary>
        /// <remarks>
        /// Made from CodePage.All, the same list the Manage Connections code page box is filled
        /// from, so the window and the commands can never offer different pages. Code page 310 is
        /// not in it: it is the Graphic Escape set beside every base page, never one itself.
        /// </remarks>
        /// <returns>
        /// One number per base page.
        /// </returns>
        public static string[] CodePageNumbers()
        {
            IReadOnlyList<CodePage> all = CodePage.All;
            var numbers = new string[all.Count];
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = all[i].Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return numbers;
        }

        /// <summary>
        /// The TERMINAL-TYPE a model announces: "IBM-3278-" and the model, with "-E" for the
        /// extended data stream, as x3270 builds it (telnet.c, the Asprintf of "IBM-%s%s").
        /// </summary>
        /// <param name="model">
        /// The model, 2 to 5.
        /// </param>
        /// <returns>
        /// For example "IBM-3278-4-E".
        /// </returns>
        public static string TerminalTypeFor(int model)
        {
            return TerminalTypeFor(Ibm3278Name(model));
        }

        /// <summary>
        /// The TERMINAL-TYPE a display announces on its own screen: its name, with "-E" for the
        /// 3278 and 3279 (the extended data stream: Query, colour, highlighting).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Hercules' table of terminal types (SDL Hyperion console.c, tttab; VARIANTS.md section
        /// 1.2) has "-E" forms for the 3278 and 3279 only. The 3277-2, 3179-2 and 3180-2 are listed
        /// without one, and Hercules refuses an IBM- name it does not list, so those three go on
        /// the wire as they are. A real 3277 had no extended attributes at all (GA23-0061-2 p.
        /// 2-18: three indicator lights, upper case only).
        /// </para>
        /// <para>
        /// Without the "-E" TK5's TSO sends no Query, and it answers the first Enter at the logon
        /// panel with IKT00405I SCREEN ERASURE CAUSED BY ERROR RECOVERY PROCEDURE (measured on TK5
        /// with a plain IBM-3278-2, 22 November 2026, Tn3270Protocol.DefaultTerminalType). That
        /// the same happens with these three names is NOT measured.
        /// </para>
        /// </remarks>
        /// <param name="display">
        /// The display name, one of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <returns>
        /// Such as "IBM-3279-2-E" or "IBM-3277-2".
        /// </returns>
        public static string TerminalTypeFor(string display)
        {
            string name = CanonicalDisplay(display);
            return AnnouncesExtendedDataStream(name) ? name + "-E" : name;
        }

        /// <summary>
        /// The TERMINAL-TYPE a display with this alternate screen announces: the display's own
        /// (<see cref="TerminalTypeFor(string)"/>) when the screen is its own, else
        /// <see cref="DynamicTerminalType"/>.
        /// </summary>
        /// <param name="display">
        /// The display name, one of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <param name="columns">
        /// Columns of the alternate screen.
        /// </param>
        /// <param name="rows">
        /// Rows of the alternate screen.
        /// </param>
        /// <returns>
        /// Such as "IBM-3279-2-E" or "IBM-DYNAMIC".
        /// </returns>
        public static string TerminalTypeFor(string display, int columns, int rows)
        {
            return columns == ScreenColumnsOf(display) && rows == ScreenRowsOf(display)
                ? TerminalTypeFor(display)
                : DynamicTerminalType;
        }

        /// <summary>
        /// Checks a display's alternate screen size: the 3278 rules of
        /// <see cref="CheckScreenSize(int, int, int)"/> on the model whose screen the display has,
        /// and no larger screen at all for a display that does not announce "-E".
        /// </summary>
        /// <remarks>
        /// A larger screen is announced as IBM-DYNAMIC, whose size "will be passed from the client
        /// to host applications as part of the Query Reply" (RFC 2355 section 7.1). A host only
        /// sends the Query to a terminal that says "-E", so a 3277, 3179 or 3180 can have only its
        /// own screen.
        /// </remarks>
        /// <param name="display">
        /// The display name, one of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <param name="columns">
        /// Columns of the alternate screen.
        /// </param>
        /// <param name="rows">
        /// Rows of the alternate screen.
        /// </param>
        /// <returns>
        /// Null when the size can be built, else what is wrong.
        /// </returns>
        public static string? CheckScreenSize(string display, int columns, int rows)
        {
            if (ConnectionFactory.Ibm3270FamilyOf(display) == null || display.Length < 3 || display[display.Length - 2] != '-')
            {
                return "'" + display + "' is not a 3270 display; the displays are " + string.Join(", ", ConnectionFactory.Ibm3270Displays);
            }

            string name = CanonicalDisplay(display);
            if (!AnnouncesExtendedDataStream(name) && (columns != ScreenColumnsOf(name) || rows != ScreenRowsOf(name)))
            {
                return "a " + name + " has only its own " + ScreenColumnsOf(name) + "x" + ScreenRowsOf(name)
                    + " screen: a larger one is announced as IBM-DYNAMIC and told to the host in the Query Reply, and a host sends the Query only to a terminal that announces -E, which a " + name + " does not";
            }

            return CheckScreenSize(ConnectionFactory.Ibm3270ScreenModel(name), columns, rows);
        }

        /// <summary>
        /// Gets the display this terminal is, one of ConnectionFactory.Ibm3270Displays, such as
        /// "IBM-3279-2".
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Gets the display's family, one of ConnectionFactory.Ibm3270DisplayFamilies, such as
        /// "IBM-3279".
        /// </summary>
        public string Family { get; }

        /// <summary>
        /// Gets whether this is the 1971 IBM 3277: three indicator lights instead of the operator
        /// information area, upper case only, one colour (GA23-0061-2 p. 2-18).
        /// </summary>
        public bool Is3277 => Family == Ibm3277Family;

        // The family name of the 3277.
        private const string Ibm3277Family = "IBM-3277";

        // Whether a display announces "-E" (see TerminalTypeFor(string)).
        private static bool AnnouncesExtendedDataStream(string display)
        {
            string? family = ConnectionFactory.Ibm3270FamilyOf(display);
            return family == "IBM-3278" || family == "IBM-3279";
        }

        // The program's spelling of a display name, or an exception naming the displays.
        private static string CanonicalDisplay(string display)
        {
            for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
            {
                if (string.Equals(display, ConnectionFactory.Ibm3270Displays[i], StringComparison.OrdinalIgnoreCase))
                {
                    return ConnectionFactory.Ibm3270Displays[i];
                }
            }

            throw new ArgumentException("'" + display + "' is not a 3270 display; the displays are " + string.Join(", ", ConnectionFactory.Ibm3270Displays), nameof(display));
        }

        // The 3278 name of a model, refusing a model that is not 2 to 5.
        private static string Ibm3278Name(int model)
        {
            AlternateRows(model);
            return "IBM-3278-" + model.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // A display's own screen.
        private static int ScreenColumnsOf(string display) => AlternateColumns(ConnectionFactory.Ibm3270ScreenModel(CanonicalDisplay(display)));

        private static int ScreenRowsOf(string display) => AlternateRows(ConnectionFactory.Ibm3270ScreenModel(CanonicalDisplay(display)));

        /// <summary>
        /// A model's alternate screen, the one an Erase/Write Alternate switches to, as columns x
        /// rows: such as "132x27" for model 5.
        /// </summary>
        /// <param name="model">
        /// 2, 3, 4 or 5.
        /// </param>
        /// <returns>
        /// The size, written the way a connection stores it.
        /// </returns>
        public static string AlternateScreenSize(int model)
        {
            return AlternateColumns(model).ToString(System.Globalization.CultureInfo.InvariantCulture) + "x"
                + AlternateRows(model).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // The alternate screen sizes (RFC 1576 section 4; x3270 include\3270ds.h, MODEL_n_ROWS).
        private static int AlternateRows(int model) => model switch
        {
            2 => 24,
            3 => 32,
            4 => 43,
            5 => 27,
            _ => throw new ArgumentOutOfRangeException(nameof(model), model, "a 3278 is model 2, 3, 4 or 5"),
        };

        private static int AlternateColumns(int model) => model == 5 ? 132 : AlternateRows(model) > 0 ? 80 : 0;

        // The extended colour values (GA23-0061-2 p. 2-10); X'00' is the default, so no name.
        private static string? ColourName(byte colour) => colour switch
        {
            0xF1 => "blue",
            0xF2 => "red",
            0xF3 => "pink",
            0xF4 => "green",
            0xF5 => "turquoise",
            0xF6 => "yellow",
            0xF7 => "neutral",
            0x00 => null,
            _ => "X'" + colour.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + "'",
        };

        /// <summary>
        /// Raised when an IND$FILE transfer ends (IHostFileTransfer), on the session thread.
        /// </summary>
        public event HostFileTransferFinished? HostFileTransferFinished;

        /// <summary>
        /// Arms an IND$FILE transfer and types its command into the input field under the cursor,
        /// then presses Enter, as x3270 does (IND-FILE-TRANSFER.md section 2.5).
        /// </summary>
        /// <remarks>
        /// <para>
        /// The field is emptied first: x3270 clears it, and TSO would otherwise read whatever was
        /// left after the command. Refused when the keyboard is locked, when the cursor is on a
        /// protected field, or when the command does not fit: a command cut off at the field's
        /// end would run on the host with a different meaning (section 2.5).
        /// </para>
        /// <para>
        /// On a screen without fields (TSO after Clear) the input runs from the cursor to the
        /// end of the screen.
        /// </para>
        /// </remarks>
        /// <param name="upload">
        /// True for IND$FILE PUT (PC to host), false for GET.
        /// </param>
        /// <param name="file">
        /// The PC file's stream. Not closed here.
        /// </param>
        /// <param name="command">
        /// The whole command, for example "IND$FILE PUT HELLO.TEXT ASCII CRLF".
        /// </param>
        /// <returns>
        /// Null when the command was sent, or the reason nothing was started.
        /// </returns>
        public string? StartHostFileTransfer(bool upload, System.IO.Stream file, string command)
        {
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(command);
            if (_transfer.State != FileTransferState.Idle)
            {
                return "a file transfer is already " + _transfer.State;
            }

            if (_display.Lock != KeyboardLock.None)
            {
                return "the keyboard is locked (" + KeyboardLockReason + ")";
            }

            // The input field under the cursor: from after its attribute to the next attribute.
            int size = _display.Size;
            int cursor = _display.CursorAddress;
            int attribute = -1;
            for (int i = 0; i < size; i++)
            {
                int a = (cursor - i + size) % size;
                if (_display.IsFieldAttribute(a))
                {
                    attribute = a;
                    break;
                }
            }

            int first;
            int length;
            if (attribute < 0)
            {
                first = cursor;
                length = size - cursor;
            }
            else
            {
                if (attribute == cursor || FieldAttribute.IsProtected(_display.GetByte(attribute)))
                {
                    return "the cursor is not in an input field";
                }

                first = (attribute + 1) % size;
                length = 0;
                for (int a = first; !_display.IsFieldAttribute(a) && length < size; a = (a + 1) % size)
                {
                    length++;
                }
            }

            if (command.Length > length)
            {
                return "the command has " + command.Length + " characters and the input field holds " + length;
            }

            _display.MoveCursor(first);
            _display.EraseEndOfField();
            for (int i = 0; i < command.Length; i++)
            {
                if (!_display.Type(command[i]))
                {
                    Refresh();
                    return "the field refused '" + command[i] + "' (keyboard now " + (KeyboardLockReason ?? "unlocked") + ")";
                }
            }

            if (upload)
            {
                _transfer.ExpectUpload(file);
            }
            else
            {
                _transfer.ExpectDownload(file);
            }

            _transferRunning = true;
            _display.Attention(Aid.Enter);
            Refresh();
            return null;
        }

        /// <inheritdoc/>
        int ICodePageTerminal.CodePage => _display.CodePage.Number;

        /// <inheritdoc/>
        IReadOnlyList<string> ICodePageTerminal.CodePages
        {
            get
            {
                IReadOnlyList<CodePage> all = CodePage.All;
                var names = new List<string>(all.Count);
                for (int i = 0; i < all.Count; i++)
                {
                    names.Add(all[i].Number.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + all[i].Name);
                }

                return names;
            }
        }

        /// <inheritdoc/>
        string? ICodePageTerminal.SetCodePage(int number)
        {
            // Code page 310 is the Graphic Escape set beside every base page, never a base page
            // itself (Display3270.CodePage refuses it), and CodePage.All holds base pages only.
            if (number == CodePage.Cp310.Number || !CodePage.TryGet(number, out CodePage page))
            {
                return "no base code page " + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + "; CODEPAGE with no number lists them";
            }

            _display.CodePage = page;
            Refresh();
            return null;
        }

        /// <summary>
        /// Gives up on a transfer the host has not opened yet (IHostFileTransfer). One the host
        /// has opened ends with the host's message, which is the only way IND$FILE ends (section
        /// 3.13).
        /// </summary>
        /// <remarks>
        /// This summary sat on ICodePageTerminal.CodePage until 28 November 2026, left there
        /// when the code page members were put between it and this method.
        /// </remarks>
        public void CancelHostFileTransfer()
        {
            if (_transfer.State == FileTransferState.Armed)
            {
                _transfer.Disarm();
                EndTransfer(false, "cancelled before the host started the transfer");
            }
        }

        /// <summary>
        /// Raised each time the running IND$FILE transfer moves a data record (IHostFileTransfer),
        /// on the session thread. The argument is the file bytes moved so far.
        /// </summary>
        public event Action<long>? HostFileTransferProgress;

        private void OnTransferFinished(bool success, string message)
        {
            EndTransfer(success, message);
        }

        private void OnTransferProgress(long bytes)
        {
            HostFileTransferProgress?.Invoke(bytes);
        }

        // The one way a transfer ends, whoever ends it: the host's message, a cancel before the
        // host opened it, a reset or a lost connection. Raises HostFileTransferFinished once per
        // started transfer and gives the keys back. Does nothing when no transfer is running.
        private void EndTransfer(bool success, string message)
        {
            if (!_transferRunning)
            {
                return;
            }

            _transferRunning = false;
            HostFileTransferFinished?.Invoke(success, message);
        }

        /// <summary>
        /// The Protocol Monitor reads a 3270 session with the 3270 record decoder: commands,
        /// orders, addresses on this screen, and text in this session's code page.
        /// </summary>
        /// <param name="direction">
        /// Which way the bytes travel.
        /// </param>
        /// <param name="stream">
        /// Which stream of the session the bytes belong to. A display has no SCS stream; one that
        /// arrives anyway is still shown, with the SCS decoder.
        /// </param>
        /// <param name="emit">
        /// Called with every entry the decoder makes.
        /// </param>
        /// <returns>
        /// A new decoder.
        /// </returns>
        public override RetroTerm.Core.Logging.IProtocolTraceDecoder CreateTraceDecoder(
            RetroTerm.Core.Logging.TraceDirection direction,
            RetroTerm.Core.Logging.TraceStreamKind stream,
            Action<RetroTerm.Core.Logging.ProtocolTraceEntry> emit)
        {
            if (stream == RetroTerm.Core.Logging.TraceStreamKind.ScsPrint)
            {
                return new ScsTraceDecoder(direction, emit, () => _display.CodePage);
            }

            var decoder = new Ibm3270TraceDecoder(direction, emit, new TraceScreen(this));
            if (direction == RetroTerm.Core.Logging.TraceDirection.Rx)
            {
                // The newest host-to-terminal decoder is where parser messages go
                // (NoteProtocolErrorInTrace). The session's trace channel makes a new one after a
                // Clear or an emulator change, and this keeps the newest.
                System.Threading.Volatile.Write(ref _rxTraceDecoder, decoder);
            }

            return decoder;
        }

        // The decoder of the host's records, set by CreateTraceDecoder; null until the session
        // has traced its first record.
        private Ibm3270TraceDecoder? _rxTraceDecoder;

        // Puts a parser message into the protocol trace when the trace is on.
        private void NoteProtocolErrorInTrace(string message)
        {
            if (!RetroTerm.Core.Logging.ProtocolTracer.Enabled)
            {
                return;
            }

            System.Threading.Volatile.Read(ref _rxTraceDecoder)?.AddParserMessage(message);
        }

        // Reads the display as it is when each record is decoded: _display is replaced when the
        // screen size changes, so it is looked up every time rather than held.
        private sealed class TraceScreen : IIbm3270TraceScreen
        {
            private readonly Ibm3270Emulator _owner;

            public TraceScreen(Ibm3270Emulator owner)
            {
                _owner = owner;
            }

            public int DefaultColumns => _owner._display.DefaultColumns;

            public int AlternateColumns => _owner._display.AlternateColumns;

            public int CurrentColumns => _owner._display.Columns;

            public CodePage CodePage => _owner._display.CodePage;

            public bool NvtMode => _owner._display.NvtMode;

            public bool SscpLuMode => _owner._display.SscpLuMode;
        }

        /// <summary>
        /// Gives the bytes to log for one outbound record, with every character the operator
        /// typed into a non-display field replaced by an asterisk (IHiddenInputRedaction).
        /// </summary>
        /// <remarks>
        /// <para>
        /// The record is walked the way the 3270 builds it (RetroIO Display3270, SendReadModified
        /// and SendReadBuffer; GA23-0059-4 p. 3-11 to 3-13, 4-2): an AID and the cursor address,
        /// then data with SBA, SF, SFE, SA and GE orders between. Each data byte's buffer address
        /// is kept, and the byte is replaced when the field it is in is non-display (field
        /// attribute bits B'11' in X'0C', p. 4-13). From a partition with a PID other than 0 the
        /// record is an Inbound 3270DS structured field (AID X'88', p. 6-7), whose data is walked
        /// the same way against that partition; any other structured field (a Query Reply, an
        /// IND$FILE data record) holds no field data and is left as it is. A SysReq test request
        /// starts with SOH % / STX instead of the AID and cursor (p. 9-3).
        /// </para>
        /// <para>
        /// The field is looked up on the screen as it is now; this is called straight after the
        /// record was built, before the host can change anything. X'5C' is the asterisk in every
        /// EBCDIC code page RetroTerm has.
        /// </para>
        /// </remarks>
        /// <param name="outbound">
        /// The record as it goes to the connection.
        /// </param>
        /// <returns>
        /// The same array when nothing in it is hidden, otherwise a changed copy.
        /// </returns>
        public byte[] RedactHiddenInput(byte[] outbound)
        {
            ArgumentNullException.ThrowIfNull(outbound);
            byte[]? copy = null;
            if (outbound.Length == 0)
            {
                return outbound;
            }

            if (outbound[0] == Aid.StructuredField)
            {
                int at = 1;
                while (at + 3 <= outbound.Length)
                {
                    // Display3270 always fills in the length (Send); one that does not fit
                    // ends the walk, and what is left is logged as it is.
                    int length = (outbound[at] << 8) | outbound[at + 1];
                    if (length < 3 || at + length > outbound.Length)
                    {
                        break;
                    }

                    // Inbound 3270DS: length, X'80', PID, then AID and cursor and data.
                    if (outbound[at + 2] == 0x80 && length >= 7)
                    {
                        Partition3270? partition = _display.GetPartition(outbound[at + 3]);
                        if (partition != null)
                        {
                            RedactData(outbound, ref copy, at + 7, at + length, partition);
                        }
                    }

                    at += length;
                }

                return copy ?? outbound;
            }

            Partition3270 plain = _display.GetPartition(0) ?? _display.ActivePartition;
            int start = outbound[0] == 0x01 ? 4 : 3;
            RedactData(outbound, ref copy, start, outbound.Length, plain);
            return copy ?? outbound;
        }

        // Walks the data part of one inbound record, from "from" up to "to", and blanks out the
        // characters that sit in a non-display field of the partition.
        private static void RedactData(byte[] record, ref byte[]? copy, int from, int to, Partition3270 partition)
        {
            int size = partition.Size;
            if (size <= 0)
            {
                return;
            }

            // Read Buffer and an unformatted Read Modified start at address 0 with no SBA.
            int address = 0;
            bool hidden = HiddenAt(partition, address);
            for (int i = from; i < to; i++)
            {
                byte b = record[i];
                switch (b)
                {
                    case Order3270.SetBufferAddress:
                        if (i + 2 >= to)
                        {
                            return;
                        }

                        if (partition.SixteenBitAddressing)
                        {
                            address = (record[i + 1] << 8) | record[i + 2];
                        }
                        else if (!BufferAddress.TryDecode(record[i + 1], record[i + 2], out address))
                        {
                            return;
                        }

                        address %= size;
                        hidden = HiddenAt(partition, address);
                        i += 2;
                        continue;
                    case Order3270.StartField:
                        i += 1;
                        hidden = HiddenAt(partition, address);
                        address = (address + 1) % size;
                        continue;
                    case Order3270.StartFieldExtended:
                        if (i + 1 >= to)
                        {
                            return;
                        }

                        i += 1 + (2 * record[i + 1]);
                        hidden = HiddenAt(partition, address);
                        address = (address + 1) % size;
                        continue;
                    case Order3270.SetAttribute:
                        i += 2;
                        continue;
                    case Order3270.GraphicEscape:
                        i += 1;
                        if (i >= to)
                        {
                            return;
                        }

                        break;
                }

                if (hidden)
                {
                    copy ??= (byte[])record.Clone();
                    copy[i] = 0x5C;
                }

                address = (address + 1) % size;
            }
        }

        // Whether the field that holds an address is non-display: the nearest field attribute at
        // or before it, going round the buffer. An unformatted screen has none: nothing hidden.
        private static bool HiddenAt(Partition3270 partition, int address)
        {
            int size = partition.Size;
            for (int k = 0; k < size; k++)
            {
                int a = (address - k + size) % size;
                if (partition.IsFieldAttribute(a))
                {
                    return (partition.GetByte(a) & FieldAttribute.NonDisplay) == FieldAttribute.NonDisplay;
                }
            }

            return false;
        }

        private bool Attention(string name, byte aid)
        {
            return Keyed(name, () => _display.Attention(aid));
        }

        /// <summary>
        /// Raised on the session thread for each piece of input the screen takes, at the moment it
        /// takes it (ITypedInputTerminal): a macro recorder listens here.
        /// </summary>
        public event Action<TypedInput>? InputTyped;

        // A named key reached the screen: tell a recorder, by the name SENDKEY IBM.name presses.
        private void KeyTyped(string name)
        {
            InputTyped?.Invoke(TypedInput.Key(name, IsAttentionKey(name)));
        }

        // Types one character and tells a recorder, with whether the field it went into is one the
        // screen does not show (a password field). The field is read before typing, at the cursor,
        // which is where the character goes. A character the screen refused (a protected field, a
        // locked keyboard) is not reported: a macro holds what was typed in.
        private void TypeAndReport(char c)
        {
            Action<TypedInput>? typed = InputTyped;
            bool hidden = typed != null && HiddenAt(_display.ActivePartition, _display.ActivePartition.CursorAddress);
            if (_display.Type(c))
            {
                typed?.Invoke(TypedInput.Character(c, hidden));
            }
        }

        // The cursor put on an address of the active partition, and Enter after it when asked:
        // told to a recorder as the row and column CURSOR takes, which CURSOR turns back into the
        // same address ((row - 1) * Columns + column - 1, MoveCursorTo).
        private void CursorPlaced(int address, bool pressEnter)
        {
            int columns = _display.Columns;
            InputTyped?.Invoke(TypedInput.Cursor((address / columns) + 1, (address % columns) + 1, pressEnter));
        }

        // The keys kept while the keyboard waits on the host (KeepKeysTypedWhileLocked), oldest
        // first. Touched on the session thread only: by Keyed, by DrainTypeAhead and by Reset.
        private readonly Queue<SessionJob> _typeAhead = new Queue<SessionJob>();

        // The connection's setting (ITypeAheadTerminal); written on any thread, read on the
        // session thread.
        private volatile bool _keepKeysTypedWhileLocked;

        /// <summary>
        /// Gets or sets whether keys typed while the keyboard waits on the host are kept and typed,
        /// in order, when the host unlocks it (Ronny, 30 November 2026; ITypeAheadTerminal). Off by
        /// default: such keys are thrown away, as on a real 3278.
        /// </summary>
        public bool KeepKeysTypedWhileLocked
        {
            get => _keepKeysTypedWhileLocked;
            set => _keepKeysTypedWhileLocked = value;
        }

        /// <summary>
        /// Gets how many keys are kept now, waiting for the keyboard to unlock. Read it on the
        /// session thread (a test with no session reads it directly).
        /// </summary>
        public int KeptKeyCount => _typeAhead.Count;

        // A lock that the host ends, and so a lock keys may wait out: TWAIT (an enter action not
        // yet answered, GA23-0059-4 p. 3-20), PWAIT (the same with several partitions, p. 3-20),
        // System Lock (raised with TWAIT by every enter action, p. 3-21) and the TWAIT of a query
        // reply. Every other lock is an operator error the operator must Reset; x3270 throws its
        // type-ahead away on those (Common\kybd.c, operator_error: flush_ta) and so does this.
        private static bool IsHostWait(KeyboardLock keyboardLock)
        {
            return keyboardLock == KeyboardLock.WaitingForHost || keyboardLock == KeyboardLock.PartitionWait
                || keyboardLock == KeyboardLock.SystemLock || keyboardLock == KeyboardLock.QueryReplySent;
        }

        // A key typed by the operator: kept when the setting is on and the keyboard waits on the
        // host (or keys are already kept, so the order holds), otherwise pressed at once. Keys that
        // work on a locked keyboard (Reset, Attn, Sys Req, the cursor look, the partition keys)
        // do not come through here and are never kept, as x3270 never queues Reset or Attn.
        private bool Keyed(string name, SessionJob key)
        {
            // The key is told to a recorder when it reaches the screen: now, or when a kept key is
            // typed after the host unlocks the keyboard.
            SessionJob typed = () =>
            {
                KeyTyped(name);
                key();
            };
            return Local(() =>
            {
                if (_keepKeysTypedWhileLocked && (_typeAhead.Count > 0 || IsHostWait(_display.Lock)))
                {
                    _typeAhead.Enqueue(typed);
                    return;
                }

                typed();
            });
        }

        // Types the kept keys once the host has unlocked the keyboard, oldest first, on the session
        // thread after every host record and every key. A kept enter action locks the keyboard
        // again, and the keys behind it then wait for the next unlock, as in x3270 (Common\kybd.c,
        // run_ta runs one entry at a time while the keyboard is unlocked). An operator error throws
        // the rest away (operator_error: flush_ta). The setting turned off throws them away too.
        private void DrainTypeAhead()
        {
            if (_typeAhead.Count == 0)
            {
                return;
            }

            if (!_keepKeysTypedWhileLocked)
            {
                _typeAhead.Clear();
                return;
            }

            while (_typeAhead.Count > 0)
            {
                KeyboardLock keyboardLock = _display.Lock;
                if (IsHostWait(keyboardLock))
                {
                    return;
                }

                if (keyboardLock != KeyboardLock.None)
                {
                    _typeAhead.Clear();
                    return;
                }

                _typeAhead.Dequeue()();
            }
        }

        // The Reset key. With keys kept it only throws them away, as x3270's explicit Reset does
        // (Common\kybd.c, do_reset: "If explicit (from the keyboard) and there is typeahead ...
        // simply flush it"); a second Reset then resets. With none kept it is the 3278's Reset.
        private void ResetKey()
        {
            if (_typeAhead.Count > 0)
            {
                _typeAhead.Clear();
                return;
            }

            _display.Reset();
        }

        private bool Local(SessionJob action)
        {
            // An IND$FILE transfer owns the screen: the key is taken and does nothing, so it can
            // neither reach the host nor change the field TSO reads. The tab shows the transfer
            // (the XFR indicator, TerminalSession.IsTransferActive), and scripts and MCP are told
            // in words by CommandRegistry (TerminalSession.HostFileTransferRunningMessage).
            if (_transferRunning)
            {
                return true;
            }

            // The decision (this key is ours) was made on the UI thread; the change runs on the
            // session thread (ILocalKeyboard.SessionThread).
            SessionThreadRunner? sessionThread = SessionThread;
            // After the key, any kept keys the keyboard now takes are typed (DrainTypeAhead): a
            // Reset that cleared System Lock, for one, unlocks it.
            if (sessionThread == null)
            {
                action();
                DrainTypeAhead();
                Refresh();
            }
            else
            {
                sessionThread(() =>
                {
                    action();
                    DrainTypeAhead();
                    Refresh();
                });
            }

            return true;
        }

        // Draws every screen position from the partition whose viewport covers it (RetroIO
        // TryGetScreenPosition: in implicit partition state the one implicit partition, in explicit
        // partitioned state each partition's window at its viewport, GA23-0059-4 p. 2-3, 2-7).
        // Until 24 November 2026 only the active partition was drawn, from (0, 0), whatever its
        // viewport - a second partition never showed at all.
        private void Paint()
        {
            int width = _alternateColumns;
            int screenRows = _display.ScreenRows;
            int screenColumns = _display.ScreenColumns;
            var blank = new TerminalCell(' ', CharacterAttributes.None, NeutralWhite, Background);
            for (int row = 0; row < _statusRow; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    // Outside the size the host is using (the default 24 x 80 on a larger model),
                    // and screen positions no viewport covers: "a destroyed partition's viewport is
                    // cleared" (p. 5-14), so nothing is shown there.
                    TerminalCell cell = blank;
                    if (row < screenRows && column < screenColumns
                        && _display.TryGetScreenPosition(row, column, out Partition3270? partition, out int address)
                        && partition != null)
                    {
                        cell = CellFor(partition, address);
                        cell.OutlineEdges = OutlineEdgesFor(partition)[address];

                        // "The 3277 displays uppercase alphabetic characters" (GA23-0061-2 p.
                        // 2-18): a lower-case code is shown as its capital. Only a to z: the
                        // 3277's code chart (GA23-0061-2 Figure 1-1, p. 1-5) has no accented
                        // letters at all, and its note 1 says that for a code outside the chart
                        // "the character that will be displayed or printed is not specified".
                        // So no manual says an accented letter showed as its capital, and none is
                        // made up here (checked 30 November 2026).
                        if (Is3277 && cell.CharacterSet == 0 && cell.Codepoint >= 'a' && cell.Codepoint <= 'z')
                        {
                            cell.Codepoint -= 'a' - 'A';
                        }
                    }

                    Buffer.SetCell(row, column, cell);
                }
            }

            MoveOverlinesToTheRowAbove(width);
            _outlinePartitionCount = 0;
            PaintStatusLine(width);
            PlaceCursor(width);
            _windowStatusText = BuildWindowStatusText();
        }

        // FIELD OUTLINING (type X'C2', GA23-0059-4 p. 4-19, 4-20). The manual's rules, and where
        // each one lands in a cell:
        //  - "The vertical line on the left edge of the field is drawn in the field attribute
        //    position. The vertical line on the right edge of the field is drawn in the next field
        //    attribute position." Both are drawn at VPOS across the cell; RetroTerm draws them on the
        //    cell's left edge, so VPOS is 0 (set in CreateDisplay). A field's right line and the next
        //    field's left line then land on the same pixels, which the manual asks for ("these two
        //    vertical lines must be overlaid").
        //  - "The length of both horizontal lines is from the left vertical line to the right
        //    vertical line": from the left edge of the field attribute position to the left edge
        //    of the next one, so every cell of the field including its attribute position.
        //  - "The underline is drawn between the current row and the next row", "the overline ...
        //    between the previous row and the current row", and the two must be overlaid. HPOS is
        //    where the underline is drawn down a cell, and "when the overline is drawn above the
        //    cell, the location of the underline, which is the same as the location of the overline
        //    in the next row, is used" (p. 6-49). So an overline is the bottom line of the row
        //    above (MoveOverlinesToTheRowAbove), and HPOS is the cell's last pel row.
        // A field that runs on to the next row is underlined and overlined on every row it covers:
        // the manual says only "from the left vertical line to the right vertical line" and draws
        // no wrapped field. An unformatted screen has no fields and so no outlining.
        private readonly Partition3270?[] _outlinePartitions = new Partition3270?[8];
        private readonly byte[]?[] _outlineEdges = new byte[]?[8];
        private int _outlinePartitionCount;

        // The outline edges of every buffer address of a partition, worked out once per paint.
        // Paint asks for each cell; the per-paint cache keeps that to one walk of the buffer per
        // partition (there are at most a few partitions, p. 2-3).
        private byte[] OutlineEdgesFor(Partition3270 partition)
        {
            for (int i = 0; i < _outlinePartitionCount; i++)
            {
                if (ReferenceEquals(_outlinePartitions[i], partition))
                {
                    return _outlineEdges[i]!;
                }
            }

            byte[] edges = OutlineEdgesOf(partition);
            if (_outlinePartitionCount < _outlinePartitions.Length)
            {
                _outlinePartitions[_outlinePartitionCount] = partition;
                _outlineEdges[_outlinePartitionCount] = edges;
                _outlinePartitionCount++;
            }

            return edges;
        }

        /// <summary>
        /// Works out, for every buffer address of a partition, which cell edges carry a field
        /// outlining line (GA23-0059-4 p. 4-19, 4-20), before overlines are moved to the row above.
        /// </summary>
        /// <param name="partition">
        /// The partition.
        /// </param>
        /// <returns>
        /// One <see cref="TerminalCell.OutlineEdges"/> value per buffer address.
        /// </returns>
        internal static byte[] OutlineEdgesOf(Partition3270 partition)
        {
            int size = partition.Size;
            var edges = new byte[size];

            // The last field attribute in the buffer: its field runs round the end of the buffer
            // to the first one, which is where its right line is drawn.
            int last = -1;
            for (int a = size - 1; a >= 0; a--)
            {
                if (partition.IsFieldAttribute(a))
                {
                    last = a;
                    break;
                }
            }

            if (last < 0)
            {
                return edges;
            }

            byte current = partition.GetFieldOutlining(last);
            int start = (last + 1) % size;
            for (int k = 0; k < size; k++)
            {
                int a = (start + k) % size;
                byte edge = 0;
                if (partition.IsFieldAttribute(a))
                {
                    byte previous = current;
                    current = partition.GetFieldOutlining(a);
                    if ((current & FieldOutlining.Left) != 0 || (previous & FieldOutlining.Right) != 0)
                    {
                        edge |= TerminalCell.OutlineLeftEdge;
                    }
                }

                if ((current & FieldOutlining.Underline) != 0)
                {
                    edge |= TerminalCell.OutlineBottomEdge;
                }

                if ((current & FieldOutlining.Overline) != 0)
                {
                    edge |= TerminalCell.OutlineTopEdge;
                }

                edges[a] = edge;
            }

            return edges;
        }

        // An overline is drawn where the row above draws its underline (p. 6-49, see above), so it
        // becomes a bottom line of the cell above. On the top row there is no row above; the line
        // stays on the cell's own top edge, the nearest place on the screen to the boundary the
        // manual names.
        private void MoveOverlinesToTheRowAbove(int width)
        {
            for (int row = 1; row < _statusRow; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    ref TerminalCell cell = ref Buffer[row, column];
                    byte edges = cell.OutlineEdges;
                    if ((edges & TerminalCell.OutlineTopEdge) != 0)
                    {
                        cell.OutlineEdges = (byte)(edges & ~TerminalCell.OutlineTopEdge);
                        ref TerminalCell above = ref Buffer[row - 1, column];
                        above.OutlineEdges = (byte)(above.OutlineEdges | TerminalCell.OutlineBottomEdge);
                    }
                }
            }
        }

        /// <summary>
        /// Gets the LU name and the cursor position for RetroTerm's window status bar
        /// (IWindowStatusTerminal), such as "LU TCP00042 | 012/034". IBM's line 25 shows neither
        /// (SY27-2512-6 p. 2-3), so RetroIO's StatusLine3270 no longer draws them there. Safe to
        /// read on any thread: it is a snapshot written by the last paint.
        /// </summary>
        public string? WindowStatusText => _windowStatusText;

        // Row and column from 1, three digits each, as x3270 wrote them on line 25 before
        // 29 November 2026 (Display3270.CursorRow and CursorColumn).
        private string BuildWindowStatusText()
        {
            string position = _display.CursorRow.ToString("D3", System.Globalization.CultureInfo.InvariantCulture)
                + "/" + _display.CursorColumn.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
            string text = string.IsNullOrEmpty(_luName) ? position : "LU " + _luName + " | " + position;
            string? notice = _keyNotice;
            return notice == null ? text : text + " | " + notice;
        }

        // Whether this display takes the extended data stream (it announces "-E", a 3278 or 3279):
        // RetroIO's StatusLine3270 then puts insert mode at position 52 (SY27-2512-6 figure 2-5)
        // instead of among the shifts and modes (figure 2-4).
        private bool ExtendedDataStream => AnnouncesExtendedDataStream(DisplayName);

        // The cursor is shown at the active partition's cursor position (p. 2-5), which is drawn
        // at its viewport, row moved by the window origin (p. 2-3). With every window of zero
        // extent "the screen cursor is placed at the right-hand end of the indicator row"
        // (p. 5-34, 5-14; RetroIO CursorOnIndicatorRow), which here is line 25.
        private void PlaceCursor(int width)
        {
            // The shape is set on every paint, so nothing that resets the base cursor (which goes
            // back to a block) can leave a 3270 tab with a shape the operator did not choose.
            Cursor.Style = CursorStyleFor(_alternateCursor, _cursorBlinks);

            if (_display.CursorOnIndicatorRow)
            {
                if (Buffer.Height > _statusRow)
                {
                    Cursor.MoveTo(_statusRow, width - 1);
                }

                return;
            }

            Partition3270 active = _display.ActivePartition;
            int columns = active.Columns;
            int cursor = active.CursorAddress;
            int row = cursor / columns;
            int column = cursor % columns;
            if (_display.ExplicitPartitioned)
            {
                row = row - active.WindowRow + active.ViewportRow;
                column += active.ViewportColumn;
            }

            Cursor.MoveTo(row, column);
        }

        /// <summary>
        /// The cursor shape a 3278 shows for the operator's two choices (GA27-2890-4 p. 2-15): the
        /// normal cursor "appears on the screen as an underline", the alternate cursor "is a reverse
        /// image of the character", and either may blink (p. 3-36).
        /// </summary>
        /// <param name="alternate">
        /// True after ALT CURSR chose the alternate cursor.
        /// </param>
        /// <param name="blinks">
        /// True after CURSR BLINK turned blinking on.
        /// </param>
        /// <returns>
        /// Underline or reverse image, steady or blinking.
        /// </returns>
        public static CursorStyle CursorStyleFor(bool alternate, bool blinks)
        {
            if (alternate)
            {
                return blinks ? CursorStyle.BlinkingReverseImage : CursorStyle.ReverseImage;
            }

            return blinks ? CursorStyle.BlinkingUnderline : CursorStyle.Underline;
        }

        /// <summary>
        /// The width of the cursor position at the right end of line 25: "002/015".
        /// </summary>
        public const int CursorPositionWidth = 7;

        // The cursor position, row and column from 1, three digits each, at the right end of line
        // 25, as x3270 draws it and as RetroTerm did before 29 November 2026. A real 3278 did not
        // show it there (SY27-2512-6 p. 2-3); Ronny put it back on 30 November 2026 so screenshots
        // and films of the terminal show it. The window status bar keeps its copy too. IBM's layout
        // ends at position 64 (StatusLine3270.MinimumWidth, the printer status), so on an 80 or
        // 132 column line the last seven columns are free; a line too narrow for both gets none.
        // Painted on every Paint, which every local key runs through Local, so it follows every
        // cursor move with or without host traffic.
        //
        // DECIDED BY RONNY, 2 December 2026, FINAL: the cursor position stays HERE, on line 25, in
        // the last seven columns. Do not move it, remove it, shift it to wc3270's column, or ask
        // him about it. A comparison that differs only by its place is fixed in the comparison
        // (BUGS.md B38). Pinned by Ibm3270CursorPositionStaysOnLine25Tests.
        private void WriteCursorPosition(Span<char> line)
        {
            int start = line.Length - CursorPositionWidth;
            if (start <= StatusLine3270.MinimumWidth)
            {
                return;
            }

            int row = _display.CursorRow;
            int column = _display.CursorColumn;
            line[start] = (char)('0' + row / 100 % 10);
            line[start + 1] = (char)('0' + row / 10 % 10);
            line[start + 2] = (char)('0' + row % 10);
            line[start + 3] = '/';
            line[start + 4] = (char)('0' + column / 100 % 10);
            line[start + 5] = (char)('0' + column / 10 % 10);
            line[start + 6] = (char)('0' + column % 10);
        }

        // Line 25. wc3270 draws the "4" and the box in reverse video and the "A" underlined
        // (wc3270\screen.c, draw_oia); the rest is plain. A buffer cut below 25 rows (a resize
        // from outside) has no line 25 to draw.
        private void PaintStatusLine(int columns)
        {
            if (Buffer.Height <= _statusRow)
            {
                return;
            }

            if (Is3277)
            {
                PaintLights3277(columns);
                return;
            }

            Span<char> line = stackalloc char[columns];
            StatusLine3270.Build(_display, _connection, _inTn3270E, ExtendedDataStream, line);
            WriteCursorPosition(line);

            // IBM's pictures for line 25 (GA27-2890-4 p. 2-19 to 2-27), one per column, drawn from
            // the 3191 ROM glyphs (Ibm3191Glyphs.PictureCode). Since RetroIO 0.1.0-alpha.5 the
            // text itself is IBM's layout (SY27-2512-6 figures 2-4 to 2-12) with one stand-in
            // character per picture (StatusLine3270.OperatorSymbol, ClockSymbol), so a screen read
            // and a copy give those stand-ins; STATUSLINE also names the lock in words
            // (KeyboardLockReason), one rule for scripts and MCP.
            Span<OiaPicture> pictures = stackalloc OiaPicture[columns];
            PlaceStatusPictures(line, pictures);

            for (int column = 0; column < columns; column++)
            {
                // The System Operator symbol (the SSCP-LU session owns the screen) is an outlined
                // stick figure, not a reverse-video box (GA23-0061-2 p. B-2), and no font has it:
                // the renderer draws it (TerminalEmulatorBase.SystemOperatorSymbolCharacterSet).
                if (column == StatusLine3270.BoxColumn && line[column] == StatusLine3270.SystemOperatorSymbol)
                {
                    Buffer.SetCell(_statusRow, column, new TerminalCell(line[column], CharacterAttributes.None, NeutralWhite, Background,
                        TerminalEmulatorBase.SystemOperatorSymbolCharacterSet));
                    continue;
                }

                if (pictures[column] != OiaPicture.None)
                {
                    Buffer.SetCell(_statusRow, column, new TerminalCell(line[column], CharacterAttributes.None, NeutralWhite, Background,
                        OiaPictures.CharacterSetOf(pictures[column])));
                    continue;
                }

                // My Job, the solid box (p. 2-20), stays a reverse-video blank: that IS a solid box.
                CharacterAttributes flags = column == StatusLine3270.BoxColumn ? CharacterAttributes.Reverse : CharacterAttributes.None;
                Buffer.SetCell(_statusRow, column, new TerminalCell(line[column], flags, NeutralWhite, Background));
            }
        }

        // The 3277's three indicators, by their names in GA23-0061-2 (p. 2-18: "The 3277 has three
        // operator indicator lights, located on the right side of the display tube"). Where they
        // are and what they look like is SY27-2314-5 (3277 Display Station Models 1 and 2
        // Troubleshooting Guide, July 1975), section 6.2.1 and Diagram 6-1: "displayed as small
        // boxes (blips) generated by analog circuitry ... at the right edge of the CRT. Each
        // indicator has its function identified by a label on the CRT bezel, adjacent to the
        // indicator." Top to bottom: SYSTEM AVAILABLE at character row 10, INSERT MODE at row 12,
        // INPUT INHIBITED at row 14 on a Model 2 (rows 4, 6 and 8 on a Model 1). That those row
        // numbers count from 1 is a reading, not stated: it puts both models' lamps around the
        // middle of the screen alike. The renderer draws them beside the screen
        // (IIndicatorLampTerminal); Ronny's decision, 29 November 2026.
        internal const string SystemAvailableLight = "SYSTEM AVAILABLE";
        internal const string InputInhibitedLight = "INPUT INHIBITED";
        internal const string InsertModeLight = "INSERT MODE";

        // The lamps top to bottom, and the 0-based screen row of each on a Model 2.
        private static readonly string[] LampLabels3277 = { SystemAvailableLight, InsertModeLight, InputInhibitedLight };
        private static readonly int[] LampRows3277 = { 9, 11, 13 };

        /// <summary>
        /// Gets how many indicator lamps are beside the screen (IIndicatorLampTerminal): three on a
        /// 3277, none on the later displays, which show line 25 instead.
        /// </summary>
        public int LampCount => Is3277 ? LampLabels3277.Length : 0;

        /// <summary>
        /// Gets the label beside one lamp (IIndicatorLampTerminal).
        /// </summary>
        /// <param name="index">
        /// The lamp, from 0, top to bottom.
        /// </param>
        /// <returns>
        /// The label, as on the 3277's bezel.
        /// </returns>
        public string GetLampLabel(int index) => LampLabels3277[index];

        /// <summary>
        /// Gets the screen row a lamp is level with (IIndicatorLampTerminal).
        /// </summary>
        /// <param name="index">
        /// The lamp, from 0, top to bottom.
        /// </param>
        /// <returns>
        /// The 0-based row.
        /// </returns>
        public int GetLampRow(int index) => LampRows3277[index];

        /// <summary>
        /// Gets whether a lamp is lit in a published frame (IIndicatorLampTerminal).
        /// </summary>
        /// <param name="frame">
        /// The frame being drawn.
        /// </param>
        /// <param name="index">
        /// The lamp, from 0, top to bottom.
        /// </param>
        /// <returns>
        /// True when the frame's status row names the lamp.
        /// </returns>
        /// <remarks>
        /// The status row of a 3277 holds the names of the lit lamps (PaintLights3277), so this
        /// reads the frame, never the emulator's live state: the renderer calls it on the UI thread.
        /// </remarks>
        public bool IsLampLit(RetroTerm.Core.Terminal.Rendering.ScreenFrame frame, int index)
        {
            if (!Is3277 || frame.Height <= _statusRow)
            {
                return false;
            }

            string label = LampLabels3277[index];
            int last = frame.Width - label.Length;
            for (int start = 0; start <= last; start++)
            {
                int i = 0;
                while (i < label.Length && frame[_statusRow, start + i].Codepoint == label[i])
                {
                    i++;
                }

                if (i == label.Length)
                {
                    return true;
                }
            }

            return false;
        }

        // When each light is on, from GA23-0061-2 appendix C:
        //  - INPUT INHIBITED: the keyboard is disabled. "Operation of any program attention key
        //    disables the keyboard, lights the INPUT INHIBITED indicator, and extinguishes the
        //    SYSTEM AVAILABLE indicator" (p. C-7); "Keyboard Disabled (INPUT INHIBITED Indicator
        //    Is On)" is the heading for every keyboard lock (p. C-17). So it is on for any lock.
        //  - SYSTEM AVAILABLE: on while the terminal is connected and not waiting for the host;
        //    off from a program attention key until the host answers ("Wait for the SYSTEM
        //    AVAILABLE light to turn back on. This indicates that the 3274 has received a positive
        //    response", "System Logon (3277 Attached to 3274)", p. 5-37 to 5-38). Off while not connected ("If the SYSTEM AVAILABLE light still
        //    does not turn on, the terminal is not connected to the system", the same page).
        //  - INSERT MODE: on in insert mode ("INSERT MODE is indicated on 3277 displays", p. C-5).
        private bool SystemAvailableLit => _connection == StatusLineConnection.Connected
            && _display.Lock != KeyboardLock.WaitingForHost && _display.Lock != KeyboardLock.QueryReplySent;

        private bool InputInhibitedLit => _display.Lock != KeyboardLock.None;

        private bool InsertModeLit => _display.InsertMode;

        // The 3277's status row: nothing is drawn there (a 3277 has no line 25; its lamps are drawn
        // beside the screen, IIndicatorLampTerminal). The row holds the names of the lit lamps as
        // covered cells, which draw nothing, so READSCREEN and a script still read the state
        // (Ronny, 29 November 2026), and the renderer reads the lamps from the same frame.
        private void PaintLights3277(int columns)
        {
            string lit = LitLights3277();
            byte covered = OiaPictures.CharacterSetOf(OiaPicture.Covered);
            for (int column = 0; column < columns; column++)
            {
                char c = column < lit.Length ? lit[column] : ' ';
                Buffer.SetCell(_statusRow, column, new TerminalCell(c, CharacterAttributes.None, NeutralWhite, Background, covered));
            }
        }

        // The lights that are on, by name, top to bottom, for scripts and MCP (DrawnStatusLine),
        // and written into the status row for READSCREEN and the renderer.
        private string LitLights3277()
        {
            string lit = string.Empty;
            if (SystemAvailableLit)
            {
                lit = SystemAvailableLight;
            }

            if (InsertModeLit)
            {
                lit = lit.Length == 0 ? InsertModeLight : lit + " " + InsertModeLight;
            }

            if (InputInhibitedLit)
            {
                lit = lit.Length == 0 ? InputInhibitedLight : lit + " " + InputInhibitedLight;
            }

            return lit;
        }

        // Which IBM picture each column of line 25 shows. Decided from the STATE (connection and
        // keyboard lock), not by reading the text back.
        //
        // The columns are RetroIO's StatusLine3270 (SY27-2512-6 p. 2-3, figures 2-4 to 2-12): the
        // boxed 4 at position 1, A or B over a bar at 2 (only while connected: IBM turns it off
        // without host communication, figure 2-6), the ? in a box at 3 while not connected, the
        // Do Not Enter X at 9 and its reason from 11, insert at 52 (extended data stream) or 41.
        //
        // What is drawn, all from GA27-2890-4: X for Do Not Enter (p. 2-21); X and the clock for
        // Time (p. 2-21; the clock is TWO cells, codes F4 F5, in lowobservable/oec display.py,
        // which drives a real 3278 over coax; the text has one stand-in, U+231A, and a blank after
        // it); X, arrow, operator, arrow for Go Elsewhere and X, operator, > for Too Much Data
        // (p. 2-22; the operator is ROM X'DB', the text's stand-in U+263A); the caret for Insert
        // (p. 2-27). Partition wait is X, then the clock between two arrows pointing outwards
        // (GA23-0059-4 p. 3-20): four cells for a five-character text, the clock's right half on
        // the text's right arrow and the right arrow on the blank after it. SYSTEM and -f are
        // IBM's own letters (p. 2-21, 2-23), so they stay text.
        private void PlaceStatusPictures(ReadOnlySpan<char> line, Span<OiaPicture> pictures)
        {
            pictures.Clear();
            pictures[StatusLine3270.ReadyColumn] = OiaPicture.Ready4;
            bool connected = _connection == StatusLineConnection.Connected;
            if (connected)
            {
                pictures[StatusLine3270.OnlineColumn] = _inTn3270E ? OiaPicture.OnlineB : OiaPicture.OnlineA;
            }
            else
            {
                pictures[StatusLine3270.BoxColumn] = OiaPicture.Unowned;
            }

            int x = StatusLine3270.InputInhibitedColumn;
            if (line[x] == 'X')
            {
                pictures[x] = OiaPicture.DoNotEnter;
            }

            if (!connected)
            {
                return;
            }

            int r = StatusLine3270.ReasonColumn;
            switch (_display.Lock)
            {
                case KeyboardLock.WaitingForHost:
                case KeyboardLock.QueryReplySent:
                    pictures[r] = OiaPicture.ClockLeft;
                    pictures[r + 1] = OiaPicture.ClockRight;
                    break;
                case KeyboardLock.PartitionWait:
                    pictures[r] = OiaPicture.ArrowLeft;
                    pictures[r + 1] = OiaPicture.ClockLeft;
                    pictures[r + 2] = OiaPicture.ClockRight;
                    pictures[r + 3] = OiaPicture.ArrowRight;
                    break;
                case KeyboardLock.OperatorError:
                    pictures[r] = OiaPicture.ArrowLeft;
                    pictures[r + 1] = OiaPicture.Operator;
                    pictures[r + 2] = OiaPicture.ArrowRight;
                    break;
                case KeyboardLock.TooMuchData:
                    pictures[r] = OiaPicture.Operator;
                    pictures[r + 1] = OiaPicture.MoreThan;
                    break;
            }

            int insert = ExtendedDataStream ? StatusLine3270.InsertColumnExtended : StatusLine3270.InsertColumnBasic;
            if (line[insert] == StatusLine3270.InsertSymbol)
            {
                pictures[insert] = OiaPicture.Insert;
            }
        }
        private TerminalCell CellFor(Partition3270 partition, int address)
        {
            int fa = partition.GetFieldAttributeFor(address);
            byte attribute = fa >= 0 ? partition.GetByte(fa) : (byte)0;

            TerminalColor foreground = BaseColour(fa, attribute);
            CharacterAttributes flags = CharacterAttributes.None;

            // A field attribute position shows as a blank (GA23-0059-4 p. 4-13).
            if (partition.IsFieldAttribute(address))
            {
                return new TerminalCell(' ', flags, foreground, Background);
            }

            // Nondisplay fields show nothing - a password field. "Non-display ... will override any
            // extended field or character attribute" (GA23-0059-4 p. 4-16; also p. 1-7), so no
            // underscore, colour or reverse either: the cell is a plain blank.
            if ((attribute & FieldAttribute.DisplayMask) == FieldAttribute.NonDisplay)
            {
                return new TerminalCell(' ', flags, foreground, Background);
            }

            // INTENSIFIED IS A COLOUR, NOT A BOLD CELL (BUGS.md B31). A 3279 shows intensify by
            // choosing the base colour - protected+intensified white, unprotected+intensified red
            // (GA33-3056-0 p. 3-5 and 4-12), white in monochrome mode (p. 3-6, 4-14) - and that
            // choice is already made by BaseColour above, from the scheme's four base colours. The
            // cell used to be marked Bold as well, and the renderer draws every Bold colour 40 per
            // cent nearer white, so an intensified red field came out pink. No held manual says a
            // 3279 draws the colour brighter on top. A 3278's brighter level (GA23-0059-4 p. 1-7)
            // comes from the scheme too: the one-colour schemes give intensified their bright shade.

            // Extended colour: the character attribute wins over the field's (p. 4-15).
            byte colour = partition.GetCharacterColor(address);
            if (colour == 0 && fa >= 0)
            {
                colour = partition.GetFieldColor(fa);
            }

            if (colour != 0)
            {
                foreground = ExtendedColour(colour, foreground);
            }

            byte highlight = partition.GetCharacterHighlight(address);
            if (highlight == 0 && fa >= 0)
            {
                highlight = partition.GetFieldHighlight(fa);
            }

            // Highlight values X'F1' blink, X'F2' reverse, X'F4' underscore (GA23-0059-4 p. 4-18).
            // Each low bit is drawn on its own, as the reference TN3270 terminal does, so a value
            // with more than one bit (X'F3' blink and reverse) shows both and X'F8' is intensified.
            // The display has already masked any other value down to these bits.
            if (highlight != 0)
            {
                if ((highlight & 0x01) != 0)
                {
                    flags |= CharacterAttributes.Blink;
                }

                if ((highlight & 0x02) != 0)
                {
                    flags |= CharacterAttributes.Reverse;
                }

                if ((highlight & 0x04) != 0)
                {
                    flags |= CharacterAttributes.Underline;
                }

                if ((highlight & 0x08) != 0)
                {
                    flags |= CharacterAttributes.Bold;
                }
            }

            // A character the host sent behind a Graphic Escape order is from code page 310 (APL,
            // box pieces; GA23-0059-4 p. 4-9), every other one from the screen's own base page.
            // Whether the font has a glyph for it is a separate question (docs\PLAN.md, the font item).
            // The same set is also reached WITHOUT Graphic Escape, by the character set attribute
            // (type X'43', SA or SFE) naming local ID X'F1', which our Character Sets query reply
            // gives code page 310 (Display3270, QueryCode.CharacterSets). The character attribute
            // wins over the field's, X'00' meaning "take the field's" (GA23-0059-4 p. 4-19). TK5's
            // M.7 TERMTEST writes its APL sample line and its symbol set 1 table this way
            // (SA 43 F1, measured 24 November 2026); until then only GE was looked at here.
            // Since RetroIO 0.1.0-alpha.4 the rule is RetroIO's own GetCharacterSetAt (GE first,
            // then the character's LCID, then the field's, then the base set X'F0'; p. 4-9 note 1,
            // 4-19), so this drawing and RetroIO's skip suppression cannot disagree about a set.
            byte charset = Display3270.GetCharacterSetAt(partition, address);
            byte code = partition.GetByte(address);

            // A loadable set's LCID, X'40' to X'EF' (p. 4-19): a programmed symbol, drawn from the
            // dots the host loaded (Load PS, p. 5-18 to 5-33).
            if (charset >= 0x40 && charset <= 0xEF)
            {
                return ProgrammedSymbolCell(charset, code, flags, foreground);
            }

            bool alternate = charset == GraphicEscapeSetId;
            char c = alternate ? CodePage.Cp310.ToUnicode(code) : _display.CodePage.ToUnicode(code);

            // Code page 310 X'81' "Double Vertical, Bar Graphic" and X'82' "Double Horizontal, Bar
            // Graphic" (IBM registry CP00310.txt) are lines on the cell EDGES - left and right, top
            // and bottom (GA27-2837-9 fig. 10-41, p. 10-42). No Unicode character has that shape, so
            // the table gives nothing and the renderer draws the lines itself
            // (TerminalEmulatorBase.EdgeBarCharacterSet). The cell keeps ║ / ═ (what tnz shows) so
            // a copy to the clipboard is readable. Until 24 November 2026 both drew as a blank
            // (docs\BUGS.md B24).
            // The copy text comes from AlternateCharacterText, the one rule the printers use too.
            if (alternate && (code == AlternateCharacterText.DoubleVerticalBar || code == AlternateCharacterText.DoubleHorizontalBar))
            {
                return new TerminalCell(AlternateCharacterText.ToUnicode(code), flags, foreground, Background,
                    TerminalEmulatorBase.EdgeBarCharacterSet);
            }

            // A 3277 shows five control codes as characters: "The NL, EM, and FF order codes are
            // displayed as 5, 9, and < respectively on a 3277", and "The DUP and FM characters are
            // displayed as * and ; on 3277 displays" (GA23-0061-2 p. 2-18; also Figure 1-1 note 3,
            // p. 1-5). A 3278 does not display NL, EM and FF and draws DUP and FM overscored, so
            // only the 3277 gets these.
            if (Is3277 && !alternate)
            {
                switch (code)
                {
                    case FormatControl.NewLine: c = '5'; break;
                    case FormatControl.EndOfMedium: c = '9'; break;
                    case FormatControl.FormFeed: c = '<'; break;
                    case FormatControl.Dup: c = '*'; break;
                    case FormatControl.FieldMark: c = ';'; break;
                }
            }

            // A 3278 or 3279 shows DUP and FM as an asterisk and a semicolon with a bar over them
            // "in dual-case mode", and as a plain * and ; "in mono-case mode" (GA27-2837-9 fig.
            // 10-1 note 2, p. 10-2; GA23-0059-4 p. 4-10 "overscore asterisk", "overscore
            // semicolon"). RetroTerm has no mono-case switch, so the screen is always in dual-case
            // mode and the bar is always drawn (TerminalEmulatorBase.OverscoreCharacterSet). Until
            // 30 November 2026 both showed as blanks.
            if (!Is3277 && !alternate && (code == FormatControl.Dup || code == FormatControl.FieldMark))
            {
                return new TerminalCell(code == FormatControl.Dup ? '*' : ';', flags, foreground, Background,
                    TerminalEmulatorBase.OverscoreCharacterSet);
            }

            if (c == '\0')
            {
                c = ' ';
            }

            // "Underline empty input fields" (the connection's setting, IUnderlineEmptyInputTerminal;
            // off by default): a blank or null in an UNPROTECTED field with the underscore
            // highlight keeps its bar. The renderer draws no glyph for a blank, and the bar goes
            // with the glyph, so the cell is marked to be drawn anyway. A protected field is not
            // changed; a non-display field never reaches here (p. 4-16, above).
            if (c == ' ' && _underlineEmptyInputFields && (flags & CharacterAttributes.Underline) != 0
                && fa >= 0 && !FieldAttribute.IsProtected(attribute))
            {
                return new TerminalCell(' ', flags, foreground, Background, TerminalEmulatorBase.UnderlinedBlankCharacterSet);
            }

            // The 50 code page 310 characters the screen font lacks are drawn by RetroTerm itself,
            // at the font's own size (RetroTerm.Core.Fonts.AplGlyphs; Ronny, 28 November 2026).
            // Before that Windows filled them in from Segoe UI Symbol at its own size.
            if (alternate && RetroTerm.Core.Fonts.AplGlyphs.Has(c))
            {
                return new TerminalCell(c, flags, foreground, Background, TerminalEmulatorBase.AplGlyphCharacterSet);
            }

            // Code page 310's only capital letters are its underscored ones, X'41'-X'69' ("A Line
            // Below Capital/A Underscore (APL)" in IBM's registry CP00310.txt; GA27-2837-9 fig.
            // 10-41 draws each with the line under it). The table gives the plain letter, as x3270
            // does, so the line under it is drawn here; without it an underscored A looked exactly
            // like a plain A (seen in the rendered code page 310 table, 24 November 2026; TK5's
            // M.7 TERMTEST writes A P L this way). docs\spec\IBM3270\EBCDIC.md, code page 310.
            if (alternate && c >= 'A' && c <= 'Z')
            {
                flags |= CharacterAttributes.Underline;
            }

            return new TerminalCell(c, flags, foreground, Background);
        }

        // A cell from a loaded set: the renderer draws the slot's dots (SystemFontRenderer,
        // DrawDotSymbol) from the copy in _dotSymbols. The X'40' slot "is never loaded and always
        // holds a blank" (p. 5-18), and a code outside X'41' to X'FE' has no slot, so both show a
        // blank. An LCID that is on no set any more (released by a later Load PS, p. 5-22: "any
        // subsequent reference to this released LCID will be an error condition") also shows a
        // blank: the manual does not say what such a position shows, and a blank is this
        // terminal's choice.
        private TerminalCell ProgrammedSymbolCell(byte lcid, byte code, CharacterAttributes flags, TerminalColor foreground)
        {
            ProgrammedSymbolSet? set = _display.ProgrammedSymbols.Find(lcid);
            if (set == null || code <= ProgrammedSymbolSet.FirstCode || code > ProgrammedSymbolSet.LastCode)
            {
                return new TerminalCell(' ', flags, foreground, Background);
            }

            int number = set.Rws - ProgrammedSymbolStore.FirstRws;
            return new TerminalCell(DotSymbolStore.CodepointFor(number, code), flags, foreground, Background, DotSymbolStore.CharacterSet);
        }

        // Copies every loadable set into _dotSymbols, for the renderer on the UI thread (see
        // DotSymbolStore for why a copy). Called after a record that held a Load PS.
        private void PublishProgrammedSymbols()
        {
            ProgrammedSymbolStore store = _display.ProgrammedSymbols;
            for (int i = 0; i < store.Count && i < DotSymbolStore.MaximumSets; i++)
            {
                ProgrammedSymbolSet set = store[i];
                if (set.SlotWidth <= 0 || set.SlotHeight <= 0)
                {
                    _dotSymbols.Publish(i, null);
                    continue;
                }

                int size = set.SlotWidth * set.SlotHeight;
                byte[] dots = new byte[DotSymbolSet.SlotCount * size];
                for (int slot = 0; slot < DotSymbolSet.SlotCount; slot++)
                {
                    ReadOnlySpan<byte> symbol = set.GetSymbol((byte)(ProgrammedSymbolSet.FirstCode + slot));
                    if (symbol.Length == size)
                    {
                        symbol.CopyTo(dots.AsSpan(slot * size, size));
                    }
                }

                // RetroIO's set does not say which plane form it was loaded in; it stores mask 7
                // for every lit dot when loaded single-plane (ProgrammedSymbolSet remarks) and
                // loads triple-plane when Display3270.Color is true, which this terminal never
                // changes. So Color is the form here.
                _dotSymbols.Publish(i, new DotSymbolSet(set.SlotWidth, set.SlotHeight, _display.Color, dots));
            }
        }

        // True when a record is a Write Structured Field holding a Load Programmed Symbols field,
        // ID X'06' (GA23-0059-4 p. 5-18). Structured fields are a 2-byte length counting itself, then
        // the ID; length 0 means "the rest of the record" (p. 5-2). Only X'F3' is taken as a WSF,
        // as RetroIO's ProcessOutbound takes only Command3270.WriteStructuredField.
        private static bool HoldsLoadProgrammedSymbols(ReadOnlySpan<byte> record)
        {
            if (record.Length < 1 || record[0] != Command3270.WriteStructuredField)
            {
                return false;
            }

            int at = 1;
            while (at + 3 <= record.Length)
            {
                int length = (record[at] << 8) | record[at + 1];
                if (record[at + 2] == 0x06)
                {
                    return true;
                }

                if (length == 0)
                {
                    return false;
                }

                if (length < 3)
                {
                    return false;
                }

                at += length;
            }

            return false;
        }

        /// <summary>
        /// The 3279 "base colour" for a field with no extended colour: unprotected normal green,
        /// unprotected intensified red, protected normal blue, protected intensified white.
        /// </summary>
        /// <remarks>
        /// The IBM page for this table has not been found yet (not verified against GA23-0059-4); x3270
        /// shows the same four colours. Uses the palette indexes so the theme still applies.
        /// Unformatted screen: green.
        /// </remarks>
        private TerminalColor BaseColour(int fa, byte attribute)
        {
            // wc3270\screen.c, field_colors: green, red, blue, neutral white in IBM 3279; the
            // scheme's four base colours in the same order (Ibm3270ColourScheme.BaseColours).
            if (fa < 0)
            {
                return _baseColours[0];
            }

            bool isProtected = FieldAttribute.IsProtected(attribute);
            bool intensified = (attribute & FieldAttribute.DisplayMask) == FieldAttribute.Intensified;
            return _baseColours[(isProtected ? 2 : 0) + (intensified ? 1 : 0)];
        }

        /// <summary>
        /// Extended colour values X'F1'-X'F7' (GA23-0059-4 p. 4-18): blue, red, pink, green,
        /// turquoise, yellow, white. X'F0' and X'00' mean default.
        /// </summary>
        private TerminalColor ExtendedColour(byte value, TerminalColor fallback)
        {
            // In the scheme's colours (Ibm3270ColourScheme.HostColours).
            if (value >= 0xF1 && value <= 0xF7)
            {
                return _hostColours[value - 0xF0];
            }

            return fallback;
        }

        private void OnInboundRecord(ReadOnlySpan<byte> record)
        {
            SendResponse(record);
        }

        private void OnProtocolError(string message)
        {
            ProtocolError?.Invoke(message);
        }

        private void OnAlarm()
        {
            Alarm?.Invoke();
        }
    }
}
