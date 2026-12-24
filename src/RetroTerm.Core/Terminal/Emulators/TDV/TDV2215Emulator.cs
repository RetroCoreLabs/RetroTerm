//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators.TDV.Components;
using RetroTerm.Core.Terminal.Parsing;

namespace RetroTerm.Core.Terminal.Emulators.TDV;

/// <summary>
/// TDV2215 emulator with extended mode features
/// Implements dual-mode: 2115 compatibility + extended mode
/// Supports extended C0/C1 controls, three-character ESC sequences, and DCS sequences
/// Uses composition to reuse TDV2200 functionality and add TDV2215-specific features
///
/// Character Sets (TDV2215/TDV2115 - different from TDV2200!):
/// - Set 1 (fontNum=0,1): ASCII standard characters
/// - Set 2 (fontNum=2): Line drawing, histogram, plotting (accessed via SS2/LS2)
/// - Set 3 (fontNum=3): Subscript/superscript (accessed via SS3/LS3)
/// - Set 4 (fontNum=4): Control code display for transparent mode
/// </summary>
public class TDV2215Emulator : TDVEmulatorBase
{
    /// <inheritdoc/>
    public override TdvModels Model => TdvModels.Tdv2215;

    /// <inheritdoc/>
    public override Profiles.TerminalProfile Profile => TdvProfile;

    /// <inheritdoc/>
    public override Input.TerminalModes GetActiveModes()
    {
        var modes = base.GetActiveModes();
        modes |= Is2115CompatibilityMode ? Input.TerminalModes.TDV2115Mode : Input.TerminalModes.TDV2215Mode;
        return modes;
    }

    /// <summary>
    /// The TDV2215's identity. DA reply matches HandleDeviceAttributesQuery below.
    /// </summary>
    public static readonly Profiles.TerminalProfile TdvProfile =
        Profiles.TerminalProfile.ForTdv("TDV2215", "\x1b[?1;2c");

    // Component-based handlers (reusing TDV2200 functionality)

    // TDV2215-specific features
    private readonly TDV2215Features _features;

    // Single shift state: 0=none, 2=SS2 (next char from G2/Set2), 3=SS3 (next char from G3/Set3)
    private byte _pendingSingleShift;

    // Locking shift state: tracks which character set is currently locked
    // 0=G0, 1=G1, 2=G2 (via LS2), 3=G3 (via LS3)
    private byte _lockedCharacterSet;

    /// <summary>
    /// Whether the terminal is in extended operation - the Extended Control switch on.
    /// </summary>
    /// <remarks>
    /// This is ONE switch with two names, so it is now one flag with two readings. TDV 2215
    /// Functional Specifications section 3.1: "Whether the TDV 2215 should be limited to the TDV
    /// 2115 compatible mode, or take advantage of its full capability, is controlled by a
    /// Soft-switch called the Extended Control switch (4.2.12). When this switch is set to OFF, the
    /// terminal works like a TDV 2115 from the host computer&#39;s point of view."
    ///
    /// Extended operation is therefore exactly "not 2115-compatible", and section 8.7.1 gives the
    /// host control of it as mode 66, EC, with RM = OFF and SM = ON. TDVEmulatorBase already
    /// handles that number.
    ///
    /// Until 11 September 2026 this was a separate flag switched by <c>CSI ? 1 h</c> and
    /// <c>CSI ? 1 l</c>, which are DECCKM - application cursor keys. A host turning application
    /// cursor keys on put this emulator into "extended mode" and changed nothing about the cursor
    /// keys, which is two defects in one sequence.
    /// </remarks>
    public bool IsExtendedMode => !Is2115CompatibilityMode;

    /// <summary>
    /// Whether the terminal is in transparent operation.
    /// </summary>
    /// <remarks>
    /// NO HOST SEQUENCE SETS THIS, and none should be added. Transparent operation is the
    /// TRANSPARENT setting of the Send-Receive Mode soft-switch, section 4.3.1, reached from the
    /// keyboard - and the manual is explicit that it is also the only way out: "The only exit
    /// possible from this mode is obtained by depressing the MODE key twice, which gives access to
    /// the Soft-switch menu." Section 8.7.1 lists every mode the host may set and SRM is not one.
    ///
    /// It used to answer <c>CSI ? 2 h</c>, a DEC private number the ND-1200 mode table lists among
    /// those the terminal IGNORES.
    /// </remarks>
    public bool IsTransparentMode => _features.IsTransparentMode;

    /// <summary>
    /// Gets whether 2115 compatibility mode is active
    /// </summary>

    public TDV2215Emulator(int width = 80, int height = 24, int maxScrollback = 10000)
        : base(width, height, maxScrollback)
    {
        // Initialize character sets in base class
        _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
        _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
        _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;
        _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.Math;

        // Initialize component handlers (reusing TDV2200 functionality)
        // Default to International (US) per TDV2115 spec 9.1.1

        // Initialize TDV2215-specific features
        _features = new TDV2215Features();
    }

    /// <summary>
    /// Gets the maximum scrollback lines for TDV2215 (10000 lines)
    /// </summary>
    public override int MaxScrollback => 10000;

    public override void ResetToInitialState()
    {
        base.ResetToInitialState();

        // Key Click On: the factory soft-switch list, manual 5.3 ("Key Click On"). The base starts it
        // off for the TDV 1200, whose manual gives no power-on value.
        KeyClickEnabled = true;

        // The stored set-up's printer mode, not Local/Rem.: the connection's choice survives a reset.
        PrinterModeSwitch = (int)_storedPrinterMode;

        // Reset single shift and locking shift state
        _pendingSingleShift = 0;
        _lockedCharacterSet = 0;

        // Reset TDV2200 component handlers (may be null during base constructor call)
        CompatibilityHandler?.Reset();
        CharacterSetManager?.Reset();
        Iso646Handler?.Reset();
        InputProcessor?.Reset();

        // Reset TDV2215 features (may be null during base constructor call)
        _features?.Reset();
    }

    protected override void HandleCsiSequence(EscapeSequenceParser parser)
    {
        var final = (char)parser.FinalByte;
        var parameters = parser.Parameters;
        var privateMarker = parser.PrivateMarker;

        // Handle query sequences FIRST (before mode sequences)
        // This ensures DA, CPR, DSR, and mode queries are processed
        if (HandleQuerySequence(final, parameters, privateMarker, parser))
        {
            return;
        }

        // THE PRIVATE-MODE BLOCK THAT USED TO BE HERE IS GONE, 11 September 2026.
        //
        // It claimed three DEC private numbers for this model and every one of them was invented:
        //
        //   CSI ? 1 h   "extended mode"     - is DECCKM, application cursor keys
        //   CSI ? 2 h   "transparent mode"  - ND-1200 section 5.64 lists 2 among the numbers the
        //                                     terminal IGNORES, and transparent operation is a
        //                                     keyboard soft-switch the host cannot reach at all
        //   CSI ? 40 h  "2115 compatibility" - 40 is PCF, the printer code format, and the real
        //                                     2115 switch is ANSI mode 66 with no marker, which
        //                                     TDVEmulatorBase has handled since the mode work
        //
        // So a host asking a TDV2215 for application cursor keys got extended mode and no cursor
        // key change. With the block gone all three fall through to the ordinary DEC private path,
        // where they mean what DEC says they mean. Extended mode now reads off the EC switch - see
        // the remarks on IsExtendedMode.

        // Handle extended mode sequences
        if (IsExtendedMode && _features.ExtendedMode.HandleCsiSequence(final, parameters, privateMarker, this))
        {
            return;
        }

        // Handle transparent mode sequences
        if (IsTransparentMode && _features.TransparentMode.HandleCsiSequence(final, parameters, privateMarker, this))
        {
            return;
        }

        // The rectangle and work-area finals, shared with the other models (TDVEmulatorBase).
        if (HandleRectangleSequence(final, parameters))
        {
            return;
        }

        // Fall back to base TDV handling
        base.HandleCsiSequence(parser);
    }

    // Note: Extended mode and transparent mode sequences are now handled by TDV2215Features components

    /// <summary>
    /// The TDV 2215 decodes NDRAR ('|') and NDFC ('}') but not NDAAR ('{'), as its own copy of the
    /// rectangle switch did until 4 December 2026. See
    /// <see cref="TDVEmulatorBase.ExtraRectangleFinals"/>.
    /// </summary>
    /// <remarks>
    /// &lt;7D&gt; is NDFC, not NDRAR. The two were swapped here and in TDVSequenceBuilder.
    /// </remarks>
    protected override TdvRectangleFinals ExtraRectangleFinals =>
        TdvRectangleFinals.RemoveAttribute | TdvRectangleFinals.FillCharacter;


    /// <summary>
    /// Start of a DCS sequence (PUSH-key, PROGRAM-key loading).
    /// </summary>
    /// <param name="parser">
    /// The parser, positioned at the end of the DCS introducer.
    /// </param>
    protected override void HandleDCSSequence(EscapeSequenceParser parser)
    {
        _features.DCSHandler.StartDCS();
    }

    /// <summary>
    /// A chunk of DCS payload.
    /// </summary>
    /// <param name="data">
    /// Payload bytes; valid only for this call.
    /// </param>
    protected override void HandleDCSData(ReadOnlySpan<byte> data)
    {
        _features.DCSHandler.AppendData(data);
    }

    /// <summary>
    /// End of the DCS sequence - apply whatever was programmed.
    /// </summary>
    protected override void HandleDCSEnd()
    {
        _features.DCSHandler.EndDCS(this);
    }

    /// <summary>
    /// Handles extended C0/C1 controls, including TDV2115 compatibility mode controls
    /// </summary>
    protected override void HandleExecute(byte control)
    {
        // CRITICAL: If single shift is pending, treat control codes as display characters
        // from the shifted character set (charset 3 for subscript/superscript).
        // The parser calls HandleExecute for C0 codes (0x00-0x1F), but when SS3 is active,
        // these codes map to subscript digits (0x00-0x09) and superscript digits (0x10-0x19).
        if (_pendingSingleShift != 0)
        {
            HandleCharacter(control);
            return;
        }

        // First check for DLE mode (binary cursor positioning) - this takes priority
        if (CompatibilityHandler.IsDLEMode)
        {
            if (CompatibilityHandler.HandleDLE(control))
            {
                return;
            }
        }

        // Printer Mode LOG, before the control acts, whichever path below carries it: the firmware
        // has one control table for every host byte (ctrl_code_table 2973). LF (2AA1) and FF (2AC9)
        // print the cursor row first (36D1); FF then also sends FF to the printer (2ACC-2AD3); CR
        // with the CRLF set-up goes to LF (2ADC -> 2AA1). After the DLE check above: a DLE address
        // takes control bytes as its row and column.
        if (control == 0x0A || (control == 0x0D && NewLineMode))
        {
            LogRow();
        }
        else if (control == 0x0C)
        {
            LogRow();
            if (PrinterModeSwitch == 2) PrintSink?.FormFeed();
        }

        // Handle extended mode controls
        if (IsExtendedMode)
        {
            if (_features.ExtendedMode.HandleControl(control, this))
            {
                return;
            }
        }

        // Handle transparent mode controls
        if (IsTransparentMode)
        {
            if (_features.TransparentMode.HandleControl(control, this))
            {
                return;
            }
        }

        // In TDV2115 compatibility mode, handle the special C0 codes
        // These codes are specific to TDV2115 mode and differ from standard VT100 handling
        if (CompatibilityHandler.Is2115CompatibilityMode)
        {
            if (CompatibilityHandler.ProcessTDV2115ControlCharacter((char)control))
            {
                OnInvalidated();
                return;
            }
        }

        base.HandleExecute(control);
    }

    /// <summary>
    /// Handles ESC sequences including SS2/SS3/LS2/LS3 for character set switching
    /// </summary>
    protected override void HandleEscapeSequence(EscapeSequenceParser parser)
    {
        var final = (char)parser.FinalByte;
        var intermediates = parser.Intermediates;

        // Handle single-character ESC sequences (no intermediates)
        if (intermediates.Length == 0)
        {
            switch (final)
            {
                case 'Q': // ESC Q - Exit 2115 compatibility mode, which IS enabling extended mode
                    // One call, not two: IsExtendedMode is now "not 2115-compatible", so turning
                    // the EC switch on is the whole action. 2215 sections 3.1 and 7.9.2.
                    CompatibilityHandler.Set2115CompatibilityMode(false);
                    return;

                case 'N': // ESC N - SS2 (Single Shift 2)
                    // Next character from G2 (character set 2 - line drawing)
                    _pendingSingleShift = 2;
                    return;

                case 'O': // ESC O - SS3 (Single Shift 3)
                    // Next character from G3 (character set 3 - subscript/superscript)
                    _pendingSingleShift = 3;
                    return;

                case 'n': // ESC n - LS2 (Locking Shift 2)
                    // Lock to G2 (character set 2 - line drawing)
                    _lockedCharacterSet = 2;
                    InvokeCharacterSet(2);
                    return;

                case 'o': // ESC o - LS3 (Locking Shift 3)
                    // Lock to G3 (character set 3 - subscript/superscript)
                    _lockedCharacterSet = 3;
                    InvokeCharacterSet(3);
                    return;

                case '~': // ESC ~ - LS1R (Locking Shift 1 Right) - not commonly used
                case '}': // ESC } - LS2R (Locking Shift 2 Right) - not commonly used
                case '|': // ESC | - LS3R (Locking Shift 3 Right) - not commonly used
                    // These are 8-bit mode locking shifts, rarely used
                    return;
            }
        }

        // Handle three-character sequences using the feature component
        if (intermediates.Length == 2)
        {
            if (_features.ThreeCharacterSequences.HandleThreeCharacterSequence(final, intermediates, this))
            {
                return;
            }
        }

        // Handle SI (0x0F) / SO (0x0E) via escape sequence for explicit G0/G1 switch
        // These are typically handled as control codes but can also appear after ESC
        if (intermediates.Length == 0)
        {
            switch (final)
            {
                case '\x0F': // SI - Shift In (back to G0)
                    _lockedCharacterSet = 0;
                    InvokeCharacterSet(0);
                    return;

                case '\x0E': // SO - Shift Out (to G1)
                    _lockedCharacterSet = 1;
                    InvokeCharacterSet(1);
                    return;
            }
        }

        base.HandleEscapeSequence(parser);
    }

    /// <summary>
    /// Handles function key programming
    /// </summary>
    public void ProgramFunctionKey(int keyNumber, string sequence)
    {
        if (keyNumber >= 1 && keyNumber <= 24)
        {
            ProgramPushKey(keyNumber, sequence);
        }
    }

    // HandleExtendedModeInput and HandleTransparentModeInput were deleted on 11 September 2026.
    // Nothing called either of them - they were a second, hand-rolled byte scanner looking for the
    // invented ESC [ ? 1 h and ESC [ ? 2 h, sitting beside the real parser and never reached.

    /// <summary>
    /// Gets the terminal type identifier
    /// </summary>
    public override string GetTerminalType()
    {
        var type = "TDV2215";

        // The string names the DEPARTURE from the ordinary state, not the ordinary state itself.
        // Extended operation IS the ordinary state of this emulator - it accepts CSI from the first
        // byte, which is only true with the Extended Control switch on - so a plain "TDV2215" means
        // extended, and 2115-compatible operation is the thing worth saying. Before 11 September
        // 2026 extended mode was a separate flag that started off, so a terminal happily obeying
        // CSI reported itself as not extended.
        if (!IsExtendedMode)
        {
            type += "+2115";
        }

        if (IsTransparentMode)
        {
            type += "+TRANSPARENT";
        }

        return type;
    }

    /// <summary>
    /// Gets the terminal capabilities
    /// </summary>
    public override string GetTerminalCapabilities()
    {
        var capabilities = new StringBuilder();
        capabilities.Append("TDV2215");

        // See GetTerminalType: the departure is what gets named.
        if (!IsExtendedMode)
        {
            capabilities.Append("+2115");
        }

        if (IsTransparentMode)
        {
            capabilities.Append("+TRANSPARENT");
        }

        capabilities.Append("+NDGRAPHICS");
        capabilities.Append("+NDWORKAREA");
        capabilities.Append("+NDPROTECTED");
        capabilities.Append("+NDLEDS");
        capabilities.Append("+NDPUSHKEYS");
        capabilities.Append("+DCS");
        capabilities.Append("+THREECHAR");

        return capabilities.ToString();
    }

    // Maximum scrollback: TDV2215 takes it from the constructor parameter, so there is no
    // member here to document - this used to be an XML comment on nothing at all.
    // TDV2215 uses the constructor parameter for MaxScrollback



    #region Character Set Switching (SS2/SS3/LS2/LS3)

    /// <summary>
    /// Override HandleCharacter to apply single shift and set FontNumber for TDV2215 bitmap fonts.
    /// </summary>
    protected override void HandleCharacter(uint codepoint)
    {
        // Determine which font/character set to use
        byte fontNumber = 0;
        bool isShifted = false;

        if (_pendingSingleShift != 0)
        {
            // Single shift: use the shifted character set for this one character only
            fontNumber = _pendingSingleShift;
            _pendingSingleShift = 0; // Clear after one character
            isShifted = true;
        }
        else if (_lockedCharacterSet > 0)
        {
            // Locking shift: use the locked character set
            fontNumber = _lockedCharacterSet;
            isShifted = true;
        }

        // When shifted to charset 3 (subscript) or charset 4 (control display),
        // characters 0x00-0x1F are valid glyph positions - don't treat as control codes
        if (!isShifted && codepoint < 0x20)
        {
            // Not shifted - treat as control code
            base.HandleCharacter(codepoint);
            return;
        }

        // For transparent mode, display control codes using character set 4
        if (IsTransparentMode && codepoint < 0x20)
        {
            fontNumber = 4;
        }

        // Perform the wrap the previous character deferred, before anything is written.
        ResolveDeferredWrap();

        // Insert mode handling
        if (InsertMode && !Cursor.AtLastColumn)
        {
            ShiftCharactersRight(Cursor.Row, Cursor.Column, 1);
        }

        // Write character to buffer with correct font number
        int writtenRow = Cursor.Row;
        int writtenColumn = Cursor.Column;
        ref var cell = ref Buffer[Cursor.Row, Cursor.Column];
        // The character-generator address (set and code) for the ROM font, and the Unicode
        // character it shows for everything that reads the screen as text. See
        // TdvCharacterGenerator.
        TdvCharacterGenerator.Write(ref cell, TdvCharacterRom.Tdv2215, fontNumber, codepoint, CharacterSetVariant);
        // Carry the line-size bits across — they belong to the line, not to this character.
        cell.Attributes = CurrentAttributes | (cell.Attributes & LineSizeAttributes) | ProtectedAttribute;
        cell.Foreground = CurrentForeground;
        cell.Background = CurrentBackground;

        // At the last USABLE column — half the screen on a double-width line — this arms the Last
        // Column Flag instead of moving. The wrap and any scroll then happen in
        // ResolveDeferredWrap at the top of the NEXT character — one implementation shared with
        // the base class, because this method having its own copy of the wrap rule is exactly how
        // 2215 came to never scroll at the bottom of a scrolling region while 2200 did.
        Cursor.AdvanceWithin(LastUsableColumn(Cursor.Row));

        // The margin bell, after every character written (2215 8.7.1 mode 54; measured on the 2200).
        CheckMarginBell(writtenRow, writtenColumn);

        OnInvalidated();
    }

    /// <summary>
    /// Gets whether a single shift is pending
    /// </summary>
    public bool HasPendingSingleShift => _pendingSingleShift != 0;

    /// <summary>
    /// Gets the pending single shift value (2=SS2, 3=SS3, 0=none)
    /// </summary>
    public byte PendingSingleShift => _pendingSingleShift;

    /// <summary>
    /// Gets the current locked character set (0=G0, 1=G1, 2=G2/LS2, 3=G3/LS3)
    /// </summary>
    public byte LockedCharacterSet => _lockedCharacterSet;

    #endregion

    #region TDV2215-Specific Query Responses

    /// <summary>
    /// Handles device attributes query for TDV2215
    /// </summary>
    protected override string HandleDeviceAttributesQuery()
    {
        if (CompatibilityHandler.Is2115CompatibilityMode)
        {
            return "\x1b[?1;0c"; // TDV2115 compatible response
        }
        return "\x1b[?1;2c"; // TDV2215 response
    }

    /// <summary>
    /// Handles secondary device attributes query for TDV2215
    /// Format: ESC [ > Ps ; Pv ; Pc c where Ps is firmware ID (115 for TDV2215)
    /// </summary>
    protected override string HandleSecondaryDeviceAttributesQuery()
    {
        if (CompatibilityHandler.Is2115CompatibilityMode)
        {
            return "\x1b[>115;0;0c"; // TDV2115 firmware ID
        }
        return "\x1b[>115;0;0c"; // TDV2215 firmware ID (same as 2115)
    }

    /// <summary>
    /// Handles terminal identification query for TDV2215
    /// </summary>
    protected override string HandleTerminalIdentification()
    {
        if (CompatibilityHandler.Is2115CompatibilityMode)
        {
            return "\x1b[?1;0c"; // TDV2115 identification
        }
        return "\x1b[?1;2c"; // TDV2215 identification
    }

    /// <summary>
    /// TDV 2215 Functional Specifications 3.1: in 2115 compatible mode the ESC of every sequence
    /// except ESC Q is ignored and the rest is displayed.
    /// </summary>
    public override bool ShowsSequencesAsTextIn2115Mode => true;

    /// <summary>
    /// The TDV 2215 obeys SGR only in the GRM switch's SGR position: Functional Specifications
    /// section 4.2.3 and section 8.7 (SGR). See <see cref="TDVEmulatorBase.ObeysSgrOnlyInSgrPosition"/>.
    /// </summary>
    public override bool ObeysSgrOnlyInSgrPosition => true;

    /// <summary>
    /// TDV 2215 4.2.3: "When the GRM switch is changed, the screen will be erased." See the base.
    /// </summary>
    protected override bool ErasesTheScreenWhenGraphicRenditionModeChanges => true;

    /// <inheritdoc/>
    public override bool SingleShiftPending => _pendingSingleShift != 0;

    /// <summary>
    /// STX has switched the video off: TDV 2215 8.4, STX VIDEO OFF "Blanks the screen without
    /// erasing the display memory"; ETX "Cancels the STX action, makes the text reappear on the
    /// screen". The firmware's STX (29B3) sets bit 3 of port 60, the video-off line.
    /// </summary>
    protected override bool TextVideoOff => !CompatibilityHandler.VideoOn;

    /// <summary>
    /// The TDV 2215 has PM, the privacy message: Functional Specifications 8.5 and 7.9.2.
    /// See <see cref="TDVEmulatorBase.SupportsPrivacyMessage"/>.
    /// </summary>
    public override bool SupportsPrivacyMessage => true;

    // MODE (F8h) was the last key: the firmware set 5804 to 249E (2494), so the next code is looked
    // at by that routine first.
    private bool _modeWasPressed;

    // BREAK (F9h) was pressed: the firmware waits for the next key code and uses it up (24BD).
    private bool _breakTakesTheNextKey;

    /// <summary>
    /// The 2215's keyboard, the 4024: whether LOCK is latched and CAPS is on. Read and changed by
    /// TerminalSession.PressTdv2215KeyAsync on the session thread only.
    /// Since 21 December 2026 no key surface presses keys through it: the 4024 had no photo or
    /// manual behind it, photos of a TDV 2215 keyboard (the Tandberg hardware folder) show the 4580
    /// shape, and a 2215 types through the TDV 2200's path again (Ronny; BUGS.md B53).
    /// </summary>
    /// <remarks>
    /// Not cleared by a terminal reset: the keyboard is a unit of its own with its own processor
    /// (the 8048 running 961292 2). Whether the 2215's reset sends the keyboard a command that
    /// changes LOCK or CAPS is not read, so a terminal reset leaves them as they are.
    /// </remarks>
    public Tdv4024KeyboardState Keyboard4024 { get; } = new Tdv4024KeyboardState();

    /// <summary>
    /// The Printer Mode set-up switch (PM, switch 69): what the PRINT key does, and LOG. The default is
    /// LOCAL/REM (TDV 2215 Functional Specifications 4.2.14: "The default setting is LOCAL/REM.").
    /// </summary>
    /// <remarks>
    /// One value, <see cref="TDVEmulatorBase.PrinterModeSwitch"/> (5F28): the host's SM/RM of mode
    /// 69 steps it (firmware table 3E9A; 7.4.3), and setting this property (the connection's printer
    /// mode, HostConfiguration.Tdv2215PrinterMode) is the stored set-up, which a reset loads again.
    /// </remarks>
    public Tdv2215PrinterMode PrinterMode
    {
        get => (Tdv2215PrinterMode)PrinterModeSwitch;
        set
        {
            _storedPrinterMode = value;
            PrinterModeSwitch = (int)value;
        }
    }

    // The connection's printer mode: the set-up a reset loads.
    private Tdv2215PrinterMode _storedPrinterMode = Tdv2215PrinterMode.LocalRemote;

    // FCh and FDh, PRINT (24F8 and 2517, read by Printer Mode 5F28, docs/spec/TDV1200/ROM/
    // ghidra-command-lists.md rows FCh and FDh). FCh: Local/Rem. prints the screen (print_screen
    // 3EF0) and sends nothing; Remote sends CSI i with Extended Control on; Log does nothing. FDh:
    // Remote only, CSI 4 i with Extended Control on; otherwise nothing. The manual says the same in
    // 4.2.14: in REMOTE "The PRINT key generates the code MC and no action is taken locally", in
    // LOCAL/REMOTE "the PRINT key ... initiates a local printout of the screen contents, and the MC
    // code is not sent", in LOG "The PRINT key will be ignored in this mode."
    private Tdv2215KeyOutcome PressPrintKey(int code, System.Collections.Generic.List<byte> output)
    {
        switch (PrinterMode)
        {
            case Tdv2215PrinterMode.LocalRemote:
                if (code != 0xFC) return Tdv2215KeyOutcome.Nothing;

                // print_screen 3EF0 through RetroTerm's own local print: the same path as a host
                // CSI 0 i (MC 0), so the printout goes wherever the session's printer goes.
                PrintScreen();
                FinishHostPrint();
                return Tdv2215KeyOutcome.Nothing;

            case Tdv2215PrinterMode.Remote:
                if (!IsExtendedMode) return Tdv2215KeyOutcome.Nothing;
                output.Add(0x1B);
                output.Add(0x5B);
                if (code == 0xFD) output.Add(0x34);
                output.Add(0x69);
                return Tdv2215KeyOutcome.Sent;

            default:
                return Tdv2215KeyOutcome.Nothing;
        }
    }

    /// <summary>
    /// Print screen as the 2215 firmware (print_screen 3EF0): FF first if Printer Form-feed bit 0, CR,
    /// every row by the row loop, FF last if bit 1.
    /// </summary>
    protected override void PrintScreen()
    {
        var sink = PrintSink;
        if (sink == null) return;

        if ((PrinterFormFeed & 1) != 0) sink.FormFeed();
        ReadOnlySpan<byte> cr = stackalloc byte[] { 0x0D };
        sink.Write(cr);
        for (int row = 0; row < Height; row++) PrintPrinterRow(sink, row);
        if ((PrinterFormFeed & 2) != 0) sink.FormFeed();
    }

    /// <summary>
    /// One row as the 2215's row loop sends it (3F1C-3F7A), then CR LF. Print screen and LOG (36D1
    /// -> 3EE5) both use it.
    /// </summary>
    /// <remarks>
    /// <para><b>Each cell (3F20-3F65)</b></para>
    /// Attribute 0Fh, hidden, is a blank. A code below 21h or from 80h up is a blank; the firmware
    /// writes every character of another set with bit 7 set (ESC N x writes x OR 80h, 2DC0; ESC O x
    /// writes x + 50h, 2DD2), so a cell with a font number other than 0 is a blank. Every other code
    /// goes out as it is. A blank is not sent at once: the count is kept and that many spaces go out
    /// before the next printed byte (3F86), so blanks at the end of a row are never sent.
    /// <para><b>Double width (3F49-3F65)</b></para>
    /// The firmware keeps a double-width row as 80 cells with attribute 0Eh and prints the first of
    /// each pair and a blank for the second, which is the manual's "printed as normal characters,
    /// but at double spacing" (7.4.1). RetroTerm keeps such a row as 40 cells, so each cell gives its
    /// character and then a blank.
    /// </remarks>
    /// <param name="sink">
    /// The printer.
    /// </param>
    /// <param name="row">
    /// The row, zero based.
    /// </param>
    protected override void PrintPrinterRow(RetroTerm.Core.Terminal.Printing.IPrintSink sink, int row)
    {
        Span<byte> line = stackalloc byte[(Width * 2) + 2];
        int length = 0;
        int heldBlanks = 0;

        for (int column = 0; column < Width; column++)
        {
            if (!Buffer.TryGetCell(row, column, out var cell))
            {
                heldBlanks++;
                continue;
            }

            int code = TdvCharacterGenerator.HasRomCode(cell) ? TdvCharacterGenerator.RomCode(cell) : (int)cell.Codepoint;
            bool blank = (cell.Attributes & CharacterAttributes.Hidden) != 0
                || cell.FontNumber != 0
                || code < 0x21
                || code >= 0x80;

            if (blank)
            {
                heldBlanks++;
            }
            else
            {
                for (; heldBlanks > 0; heldBlanks--) line[length++] = 0x20;
                line[length++] = (byte)code;
            }

            // The second half of a double-width character: one blank more (3F64).
            if ((cell.Attributes & CharacterAttributes.DoubleWidth) != 0) heldBlanks++;
        }

        line[length++] = 0x0D;
        line[length++] = 0x0A;
        sink.Write(line.Slice(0, length));
    }

    /// <summary>
    /// Handles one keyboard code the way the 2215 firmware does, and sends to the host what it sends.
    /// </summary>
    /// <remarks>
    /// <para><b>Where it comes from</b></para>
    /// The table is <see cref="Tdv2215KeyCodes"/> (key_code_dispatch 21BA). This method adds what
    /// depends on the key before: after ESC \ of a privacy message the firmware loops on the
    /// keyboard until it gets FBh, CLEAR, and every other code is used up (28F5-297F, section 5b of
    /// docs/spec/TDV1200/ROM/ghidra-command-lists.md); BREAK uses up the next code (24BD); MODE
    /// pressed twice runs code that is not read (249E).
    ///
    /// <para><b>Runs on the session thread</b></para>
    /// The bytes are handed back, not sent: the session puts them on the line through its typed-input
    /// path (TerminalSession.PressTdv2215KeyAsync), so the protocol trace and the session log see
    /// them as typed. The reply channel is not used because it may turn ESC [ into one 8-bit CSI
    /// byte, which the 2215 never sends from its keyboard (2589 sends 1B 5B).
    /// </remarks>
    /// <param name="code">
    /// The keyboard code, from <see cref="Tdv4024Keyboard.KeyboardCode(string, bool, bool, bool, bool)"/>.
    /// </param>
    /// <param name="output">
    /// The bytes for the host are added here.
    /// </param>
    /// <param name="reason">
    /// For <see cref="Tdv2215KeyOutcome.NotKnown"/>: why, in words. Otherwise null.
    /// </param>
    /// <returns>
    /// What happened. <see cref="Tdv2215KeyOutcome.Sent"/> asks the caller to send the output;
    /// <see cref="Tdv2215KeyOutcome.Break"/> asks the caller to put a break on the
    /// connection.
    /// </returns>
    public Tdv2215KeyOutcome PressKeyboardCode(int code, System.Collections.Generic.List<byte> output, out string? reason)
    {
        reason = null;

        // send_byte_to_host 2557 calls 3675 with A = 3 first when Send Receive Mode is Transparent;
        // 3675 is not read.
        if (IsTransparentMode)
        {
            reason = "in transparent operation the 2215 calls 3675 before it sends a key's byte, and 3675 is not read";
            return Tdv2215KeyOutcome.NotKnown;
        }

        if (_breakTakesTheNextKey)
        {
            _breakTakesTheNextKey = false;
            return Tdv2215KeyOutcome.Nothing;
        }

        if (PrivacyMessage.IsActive)
        {
            if (code != Tdv4024Keyboard.ClearCode) return Tdv2215KeyOutcome.Nothing;
            PressClearKey();
            return Tdv2215KeyOutcome.Clear;
        }

        if (_modeWasPressed)
        {
            // 249E: 5804 := 21BA again; a code other than F8h is handled as usual.
            _modeWasPressed = false;
            if (code == Tdv2215KeyCodes.ModeCode)
            {
                reason = "MODE pressed twice runs 36DE, 0040, 25B4 and 3755 in the 2215 firmware, which are not read";
                return Tdv2215KeyOutcome.NotKnown;
            }
        }

        if (code == 0xFC || code == 0xFD) return PressPrintKey(code, output);

        Tdv2215KeyOutcome outcome = Tdv2215KeyCodes.Translate(code, IsExtendedMode, PushKeys, output, out reason);

        if (code == Tdv2215KeyCodes.ModeCode && outcome == Tdv2215KeyOutcome.Nothing) _modeWasPressed = true;
        if (outcome == Tdv2215KeyOutcome.Break) _breakTakesTheNextKey = true;

        // CLEAR with no privacy message up (24CF): the keyboard lamps L1 to L3 go out unless the
        // Clear Lamps switch is at SYN (4.2.10; the firmware runs clear_lamps 3607 unless
        // 5F20 = 2). The ERROR lamp (code 08h to the keyboard), the printer routines (5815, 013C
        // not read) are not modelled (BUGS.md B53).
        if (outcome == Tdv2215KeyOutcome.Clear)
        {
            if (ClearKeyClearsLamps) CompatibilityHandler.ClearLampsForTheClearKey();
            PressClearKey();
        }

        return outcome;
    }

    // GetModeState used to sit here, answering DECRQM about "mode 1 = extended mode" and
    // "mode 2 = transparent mode". It is gone, 11 September 2026.
    //
    // No TDV manual has DECRQM at all - TDV 2215 Functional Specifications section 8.7 is a
    // complete list of the CSI sequences this terminal accepts and there is no '$' intermediate
    // anywhere in it, while section 8.3.2 lists everything it ever sends and that is one sequence,
    // CPR. Mode numbers 1 and 2 came from a document in docs\ that cites no source; on the real
    // machine, extended operation is the EC switch, mode 66, and RESET is the 2115 side of it
    // (sections 3.1 and 8.7.1). Transparent mode is section 3.3 and is not a mode number.
    //
    // See docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md.

    #endregion

    #region Character Set Variant (TDV2115 Spec Section 9.1)

    #endregion
}
