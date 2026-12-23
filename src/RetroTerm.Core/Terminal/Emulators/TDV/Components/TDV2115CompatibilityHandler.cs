//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Rendering;

namespace RetroTerm.Core.Terminal.Emulators.TDV.Components;

/// <summary>
/// Handles TDV 2115 compatibility mode features:
/// - C0 control codes (21 codes for basic terminal operations)
/// - Video control (on/off)
/// - LED control (3 LEDs)
/// - Screen operations (erase line/page)
/// - Cursor movement
/// - DLE (Direct Line Entry) binary cursor positioning
/// </summary>
public class TDV2115CompatibilityHandler
{
    private readonly TDVEmulatorBase _emulator;
    private bool _is2115CompatibilityMode = false;
    private bool _videoOn = true;
    private bool[] _leds = new bool[3]; // LEDs 1-3
    private bool _isDLEMode = false;
    private int _dleByteCount = 0;
    private int _dleLine = 0;
    private int _dleColumn = 0;

    public TDV2115CompatibilityHandler(TDVEmulatorBase emulator)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
    }

    /// <summary>
    /// Gets whether 2115 compatibility mode is active
    /// </summary>
    public bool Is2115CompatibilityMode => _is2115CompatibilityMode;

    /// <summary>
    /// Gets whether video is on
    /// </summary>
    public bool VideoOn => _videoOn;

    /// <summary>
    /// Gets the LED states (3 LEDs)
    /// </summary>
    public bool[] Leds => _leds;

    /// <summary>
    /// Gets whether DLE mode is active
    /// </summary>
    public bool IsDLEMode => _isDLEMode;

    /// <summary>
    /// Current state of the three keyboard indicator lamps (L1, L2, L3).
    /// </summary>
    public (bool L1, bool L2, bool L3) Lamps => (_leds[0], _leds[1], _leds[2]);

    /// <summary>
    /// Sets one lamp and notifies the emulator only when the state actually changes,
    /// so a host that re-asserts lamps on every refresh does not spam the UI thread.
    /// </summary>
    /// <param name="index">
    /// Lamp index, 0-2.
    /// </param>
    /// <param name="state">
    /// True to light the lamp.
    /// </param>
    private void SetLamp(int index, bool state)
    {
        if (_leds[index] == state)
            return;

        _leds[index] = state;
        _emulator.RaiseLedStateChanged();
    }

    /// <summary>
    /// Turns all three keyboard lamps off, for the CLEAR key (TDV 2215 6.3.6 and 4.2.10). The
    /// caller decides from the Clear Lamps switch whether the key clears them.
    /// </summary>
    public void ClearLampsForTheClearKey()
    {
        ClearLamps();
    }

    /// <summary>
    /// Turns lamps 1, 2 and 3 of the TDV 2200's lamp byte off and leaves lamp 4, as its SYN and
    /// its CLEAR key code FBh do.
    /// </summary>
    /// <param name="emulator">
    /// The terminal whose lamps go out.
    /// </param>
    internal static void ClearMessageLampsOneToThree(TDVEmulatorBase emulator)
    {
        for (int lamp = 1; lamp <= 3; lamp++)
        {
            if (emulator.MessageLEDs.GetState(lamp) != TDVMessageLampState.Off) emulator.MessageLEDs.ClearLamp(lamp);
        }
    }

    /// <summary>
    /// Turns all three keyboard lamps off (SYN).
    /// </summary>
    private void ClearLamps()
    {
        if (!_leds[0] && !_leds[1] && !_leds[2])
            return;

        _leds[0] = false;
        _leds[1] = false;
        _leds[2] = false;
        _emulator.RaiseLedStateChanged();
    }

    /// <summary>
    /// Enable or disable 2115 compatibility mode
    /// </summary>
    public void Set2115CompatibilityMode(bool enable)
    {
        _is2115CompatibilityMode = enable;
    }

    /// <summary>
    /// Whether a C0 code carries its TDV meaning in NATIVE mode (not just 2115 mode).
    /// </summary>
    /// <param name="b">
    /// The control byte.
    /// </param>
    /// <returns>
    /// True if the code should be handled even when 2115 mode is off.
    /// </returns>
    /// <remarks>
    /// <para><b>Where this comes from</b></para>
    /// Two sources, and they agree:
    ///  - The TDV 2215 manual, <c>spec\TDV2115\TDV2115.md</c> section 8.4 "Accepted Codes in the
    ///    C0-set". It lists the whole set and marks exactly two entries "Affected by the EC
    ///    switch" - HT and ESC. Everything else is accepted whether extended control is on or off.
    ///    Compare section 3.1, which lists what a terminal accepts with EC OFF: the same set minus
    ///    those two. So turning extended control on ADDS escape sequences; it does not take the C0
    ///    meanings away.
    ///  - <c>docs\TDV-KEYBOARD-COMPLETE-REFERENCE.md</c>, the "Control Keys" table (the keyboard
    ///    side of the same C0 set), which says the same thing: the arrow keys send C0 codes
    ///    (0x08, 0x0B, 0x18, 0x1C, 0x1D) in every mode, never escape sequences. The code table
    ///    itself is the switch in <see cref="ProcessTDV2115ControlCharacter"/> below.
    ///
    /// <para><b>What changed, and what it replaced</b></para>
    /// Only the four lamp codes used to be live in native mode. A comment here recorded that the
    /// documentation and a test disagreed and left it alone. Going back to the manual settled it:
    /// the test asserting that CAN must not move the cursor outside 2115 mode carried no citation,
    /// and both documents say it does. The keyboard is the third witness - a TDV2200's arrow keys
    /// send these very bytes in every mode, so a host echoing them back has to move the cursor.
    ///
    /// <para><b>Still excluded, on purpose</b></para>
    ///  - 0x0E SO / 0x0F SI. Here they mean Underline / Normal, a 2115 attribute feature. Outside
    ///    2115 mode they are Shift Out / Shift In - G1/G0 invocation - which the emulator already
    ///    handles. Routing them here would silently break character-set switching.
    ///  - 0x02 STX / 0x03 ETX (video off/on) and 0x04 EOT (erase line), on every model but its own.
    ///    The TDV 2215 takes them in both states (8.4 and its firmware; see
    ///    <see cref="ProcessTDV2115ControlCharacter"/>), and the TDV 2200 takes all three in both
    ///    (EOT from its ROM, STX and ETX measured on its firmware 23 December 2026). Nothing
    ///    settles them for the TDV 1200 outside 2115 mode.
    ///  - 0x0C FF. Documented as ROLL UP with the cursor left where it is, which is not what a
    ///    form feed does in the base emulator. Changing it is a separate question from cursor
    ///    movement and is not smuggled in with it.
    ///  - 0x08 BS, 0x0A LF, 0x0D CR - already correct in the base emulator with the same meaning.
    ///    Handling them here would add a video-on gate the base layer does not have.
    ///
    /// <para><b>The TDV2200 keeps its graphics</b></para>
    /// GS and FS are on this list as cursor home and cursor up, and on a TDV2200 they are also the
    /// Tektronix graph-mode and point-plot codes. Nothing had to be special-cased for that: the
    /// graphics side gets first refusal on every byte and takes those two unconditionally, so they
    /// never reach here on a 2200. They reach here on a 1200 or a 2215, which have no graphics.
    /// </remarks>
    private static bool IsNativeModeControlCode(byte b)
    {
        switch (b)
        {
            // Keyboard indicator lamps.
            case 0x05: // ENQ - Light 1 on
            case 0x06: // ACK - Light 2 on
            case 0x15: // NAK - Light 3 on
            case 0x16: // SYN - Clear all lamps
                return true;

            // Cursor movement. This is how a TDV moves the cursor - by C0 code, not by escape
            // sequence - and it is what its own arrow keys send in every mode.
            case 0x0B: // VT  - cursor down
            case 0x18: // CAN - cursor right
            case 0x1C: // FS  - cursor up
            case 0x1D: // GS  - cursor home
                return true;

            // Whole-screen operations from the same table.
            case 0x17: // ETB - roll down
            case 0x19: // EM  - erase page
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Process a TDV 2115 C0 control character
    /// Returns true if the character was handled
    /// </summary>
    public bool ProcessTDV2115ControlCharacter(char c)
    {
        // In 2115 compatibility mode the whole set is active. In TDV-native mode only the
        // codes documented as "All Models" are - see IsNativeModeControlCode.
        // The TDV 2200's own ROM acts on EOT in both set-up states (U93 24C0, measured by the
        // shared spec, A/B-c0-top-04), so on that model EOT is live outside 2115 mode too.
        bool is2200 = _emulator.Model == TdvModels.Tdv2200;
        bool is2215 = _emulator.Model == TdvModels.Tdv2215;

        // The TDV 2215 takes STX, ETX and EOT with Extended Control on as well. Functional
        // Specifications 8.4 lists them with no EC gate (only HT and ESC are "Affected by the EC
        // switch"), and its firmware agrees: every code 00h-1Fh goes through ctrl_code_table 2973
        // whatever 5F22 says, and only HT (2A6C) tests Extended Control
        // (docs/spec/TDV1200/ROM/ghidra-command-lists.md, "Control characters (TDV 2215)").
        // A pending SS2 / SS3 keeps the byte for the shifted set (a subscript or superscript
        // digit), as before: TDV2215Emulator.HandleExecute.
        bool live2215 = is2215 && !_emulator.SingleShiftPending
            && (c == (char)0x02 || c == (char)0x03 || c == (char)0x04);
        // The TDV 2200 takes STX and ETX in both states too. Measured on its real 9 S firmware,
        // 23 December 2026 (docs/spec/TDV1200/ROM/measured-open-cases-2026-12-23.txt, case 3):
        // in state A and in state B, STX switches the video off (VOF on, 5E19 = 01) with the
        // character RAM and the cursor unchanged, and ETX switches it back on (5E19 = 00). The
        // byte the main board also puts in the latch to the graphics board (86h) is not modelled.
        bool live2200 = is2200 && (c == (char)0x02 || c == (char)0x03 || c == (char)0x04);
        if (!_is2115CompatibilityMode && !IsNativeModeControlCode((byte)c) && !live2200 && !live2215)
            return false;

        switch ((byte)c)
        {
            // Video Control
            case 0x02: // STX - Video off
                _videoOn = false;
                return true;
            case 0x03: // ETX - Video on
                _videoOn = true;
                return true;

            // Screen Operations
            case 0x04: // EOT - Erase line
                // TDV 2215 8.4: "Erases the active line, moves the cursor to the beginning of the
                // line." Its firmware (29BF): column 1, then clear_row_h on the cursor row. The
                // 2200 (U93 24C0) does the same. Before 23 December 2026 the 2215 erased only
                // from the cursor to the end of the row and left the cursor where it was.
                if (is2200 || is2215)
                {
                    // TDV 2200 (U93 24C0): cursor to column 1, then clear_row_h on the cursor row,
                    // the whole row back to the erased state. Not erase-to-end with spaces.
                    if (!_videoOn) return true;
                    _emulator.Cursor.Column = 0;
                    _emulator.Buffer.ClearLine(_emulator.Cursor.Row);
                    return true;
                }

                EraseCurrentLine();
                return true;
            case 0x19: // EM - Erase page
                ErasePage();

                // TDV 2200 (U93 26C2): jump_clear_screen_and_home - the cursor goes home too.
                if (is2200 && _videoOn)
                {
                    _emulator.Cursor.Row = 0;
                    _emulator.Cursor.Column = 0;
                }

                return true;

            // LED Control. The TDV 2200 has ONE lamp byte: ENQ, ACK and NAK set its bits 0, 1 and 2,
            // the same bits CSI 1, 2 and 3 S set, so SYN and Ctrl+CLEAR put them out whichever lit
            // them. Measured on the 9 S firmware, 23 December 2026 (RetroCore
            // Tdv2200EnqAckNakLampTests: start 10, ENQ 11, ACK 13, NAK 17, SYN 10; BUGS.md B81).
            // The 1200 and 2215 keep the three lamps here; nothing has been measured for them.
            case 0x05: // ENQ - Light 1 on
                if (is2200) _emulator.MessageLEDs.Light(1);
                else SetLamp(0, true);
                return true;
            case 0x06: // ACK - Light 2 on
                if (is2200) _emulator.MessageLEDs.Light(2);
                else SetLamp(1, true);
                return true;
            case 0x15: // NAK - Light 3 on
                if (is2200) _emulator.MessageLEDs.Light(3);
                else SetLamp(2, true);
                return true;
            case 0x16: // SYN - Keyboard lights off, unless the Clear Lamps switch (mode 61) is in
                       // KEY, where only the CLEAR key clears them (TDV 2215 section 4.2.10). SYN is
                       // still this terminal's code in KEY: it is taken and does nothing.
                if (_emulator.SynClearsLamps)
                {
                    ClearLamps();

                    // The TDV 2200 keeps its four keyboard lamps in one byte (5855), the one
                    // CSI n S, T and R set; SYN clears lamps 1 to 3 there and never lamp 4.
                    // Measured on its 9 S firmware, 23 December 2026
                    // (docs/spec/TDV1200/ROM/measured-open-cases-2026-12-23.txt, case 5, state B):
                    // after CSI 1;2;3;4 S, host 16 took 5855 from 0F to 08 with Clear Lamps
                    // Both or Syn, and left it at 0F with Key.
                    if (is2200) ClearMessageLampsOneToThree(_emulator);
                }

                return true;

            // Attributes
            // The TDV 2200 in ATTR. mode runs its attribute loop on SO and SI (U93 25AB, 265D),
            // not the 2115 underline: left to TDV2200Emulator.HandleExecute.
            case 0x0E when is2200 && _emulator.GraphicRenditionMode == TDVEmulatorBase.TDVGraphicRenditionMode.Attribute:
            case 0x0F when is2200 && _emulator.GraphicRenditionMode == TDVEmulatorBase.TDVGraphicRenditionMode.Attribute:
                return false;
            case 0x0E: // SO - Underline
                if (_videoOn)
                {
                    var currentAttrs = _emulator.Buffer.GetCell(_emulator.Cursor.Row, _emulator.Cursor.Column).Attributes;
                    currentAttrs |= CharacterAttributes.Underline;
                    var cell = _emulator.Buffer.GetCell(_emulator.Cursor.Row, _emulator.Cursor.Column);
                    cell.Attributes = currentAttrs;
                    _emulator.Buffer.SetCell(_emulator.Cursor.Row, _emulator.Cursor.Column, cell);
                }
                return true;
            case 0x0F: // SI - Normal (clear underline)
                if (_videoOn)
                {
                    var currentAttrs = _emulator.Buffer.GetCell(_emulator.Cursor.Row, _emulator.Cursor.Column).Attributes;
                    currentAttrs &= ~CharacterAttributes.Underline;
                    var cell = _emulator.Buffer.GetCell(_emulator.Cursor.Row, _emulator.Cursor.Column);
                    cell.Attributes = currentAttrs;
                    _emulator.Buffer.SetCell(_emulator.Cursor.Row, _emulator.Cursor.Column, cell);
                }
                return true;

            // Cursor Movement
            case 0x08: // BS - Backspace (cursor left)
                if (_videoOn && _emulator.Cursor.Column > 0)
                {
                    _emulator.Cursor.Column--;
                }
                return true;
            case 0x0A: // LF - Line feed (cursor down)
                if (_videoOn)
                {
                    if (_emulator.Cursor.Row < _emulator.Height - 1)
                    {
                        _emulator.Cursor.Row++;
                    }
                    else if (!_emulator.PageMode)
                    {
                        // TDV 2215 4.2.8: in PAGE "no roll-up will take place"; the cursor stays.
                        RollUp();
                    }
                }
                return true;
            case 0x0B: // VT - Cursor down
                if (_videoOn)
                {
                    if (_emulator.Cursor.Row < _emulator.Height - 1)
                    {
                        _emulator.Cursor.Row++;
                    }
                    else
                    {
                        RollUp();
                    }
                }
                return true;
            case 0x0C: // FF - Roll up (page up/scroll up)
                RollUp();
                return true;
            case 0x0D when is2200 && _emulator.CarriageReturnSetUpIsCrLf:
                // The TDV 2200 with its Carriage Return set-up at CRLF: a received CR goes to
                // column 1 of the NEXT row, in state A as in state B. Measured on the real
                // TDV 2200/9 S firmware, 22 December 2026
                // (docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt, Q1 b and e,
                // set-ups A CRLF and A CRLF Echo Internal). Not changed for the 2215 and 1200:
                // nothing has been measured on them.
                CursorToStartOfLine();
                return ProcessTDV2115ControlCharacter((char)0x0A);
            case 0x0D: // CR - Cursor return (cursor to start of line)
                CursorToStartOfLine();
                return true;
            case 0x18: // CAN - Cursor right
                if (_videoOn && _emulator.Cursor.Column < _emulator.Width - 1)
                {
                    _emulator.Cursor.Column++;
                }
                return true;
            case 0x1C: // FS - Cursor up
                if (_videoOn && _emulator.Cursor.Row > 0)
                {
                    _emulator.Cursor.Row--;
                }
                return true;
            case 0x1D: // GS - Cursor home
                CursorHome();
                return true;

            // Roll Operations
            case 0x17: // ETB - Roll down (page down/scroll down)
                RollDown();
                return true;

            // DLE - Direct Line Entry (binary cursor positioning)
            case 0x10: // DLE - Cursor load (start)
                _isDLEMode = true;
                _dleByteCount = 0;
                return true;

            // Standard codes - let base class handle
            case 0x07: // BEL - Bell
            case 0x09: // HT - Tab
                return false; // Let base class handle
        }

        // If in DLE mode, handle position bytes
        if (_isDLEMode)
        {
            HandleDLEByte((byte)c);
            return true;
        }

        return false; // Let base class handle
    }

    /// <summary>
    /// Handle DLE binary cursor positioning
    /// DLE uses a two-byte binary positioning system per TDV spec:
    /// 1. First byte: Line number (0-24, 0-based) with 5-bit mask (0b11111)
    /// 2. Second byte: Column number (0-79, 0-based) with 7-bit mask (0b1111111)
    /// Per spec: "Line number 0-24 and column number 0-79"
    /// </summary>
    /// <remarks>
    /// <para>
    /// The masks make this tolerant of BOTH observed encodings, which is why no arithmetic
    /// change was needed when native-mode DLE was enabled:
    /// </para>
    ///   Unbiased: coordinates sent as raw 0-based values, e.g. <c>DLE 0x05 0x0A</c> = row 5, col 10.
    ///   Biased: coordinates sent as <c>0x7F + n</c> (1-based), as SINTRAN terminal type 53 does,
    ///   e.g. <c>DLE 0x83 0x82</c> = row 4, col 3 (1-based) = row 3, col 2 (0-based).
    ///   Masking off the 0x80 bias yields the same 0-based value.
    /// <para>
    /// NOTE: an earlier reference document, now retired, stated a 5-bit column mask; the manual
    /// (<c>spec\TDV2215\TDV2215.md</c> line 2186, columns 0 to 79) and the measured bytes say
    /// 7-bit. 5 bits cannot express the documented column range 0-79, so the 7-bit mask used
    /// here is retained. Row genuinely is 5 bits (0-24 fits in 0-31).
    /// </para>
    /// </remarks>
    public void HandleDLEByte(byte b)
    {
        if (_dleByteCount == 0)
        {
            // Row: 5-bit mask (0-31, but typically 0-24); 7 bits on the TDV 2200 (see below).
            _dleLine = _emulator.Model == TdvModels.Tdv2200 ? b & 0x7F : b & 0b11111;
            _dleByteCount++;
        }
        else
        {
            // Column: 7-bit mask (0-127, but typically 0-79)
            _dleColumn = b & 0b1111111;

            // THE TDV 2200 masks the ROW to 7 bits as well and moves only when BOTH are on the
            // screen (U93 266A: each byte AND 7Fh plus 1; set_cursor_checked 2442: row 1-25 and
            // column 1-80, else nothing). So DLE 20h 20h is row 33 and is ignored, where the
            // 5-bit mask below would make it row 1. Spec cases A/B-dle-2020, -4040, -386F,
            // -3920, -252A (BUGS.md B61). The 1200 and 2215 keep the old reading; their ROMs
            // are not read for this.
            if (_emulator.Model == TdvModels.Tdv2200)
            {
                int row = _dleLine;
                if (row < _emulator.Height && _dleColumn < _emulator.Width)
                {
                    _emulator.Cursor.Row = row;
                    _emulator.Cursor.Column = _dleColumn;
                }

                _isDLEMode = false;
                _dleByteCount = 0;
                return;
            }

            // Validate and set cursor position
            if (_dleLine < _emulator.Height)
                _emulator.Cursor.Row = _dleLine;
            if (_dleColumn < _emulator.Width)
                _emulator.Cursor.Column = _dleColumn;

            _isDLEMode = false;
            _dleByteCount = 0;
        }
    }

    /// <summary>
    /// Check if DLE mode is active and handle the byte if so
    /// Returns true if the byte was handled
    /// </summary>
    public bool HandleDLE(byte b)
    {
        if (!_isDLEMode)
            return false;

        HandleDLEByte(b);
        return true;
    }

    /// <summary>
    /// Begins DLE (Direct Line Entry) cursor addressing: the next two bytes are the
    /// row and column coordinates.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Deliberately NOT gated on <see cref="Is2115CompatibilityMode"/>. DLE is part of the
    /// TDV native C0 set - the TDV 2215 manual, <c>spec\TDV2215\TDV2215.md</c> section 8.4
    /// "Accepted Codes in the C0-set" (line 2388), lists "DLE CURSOR LOAD 10: lead-in for direct
    /// cursor addressing; next two characters are line (0-24) and column (0-79)".
    /// </para>
    /// <para>
    /// Before this method existed, 0x10 was only recognised inside
    /// <see cref="ProcessTDV2115ControlCharacter"/>, which returns early when 2115
    /// compatibility mode is off. SINTRAN terminal type 53 (TDV-2200/9) drives the terminal
    /// in native mode with 2115 mode OFF, so cursor addressing was silently dropped and the
    /// two coordinate bytes were rendered as high-bit garbage text.
    /// </para>
    /// </remarks>
    public void BeginDLE()
    {
        _isDLEMode = true;
        _dleByteCount = 0;
    }

    /// <summary>
    /// Erase current line from cursor to end (with video check)
    /// </summary>
    private void EraseCurrentLine()
    {
        if (!_videoOn) return;
        _emulator.EraseCurrentLine();
    }

    /// <summary>
    /// Erase entire page/screen (with video check)
    /// </summary>
    private void ErasePage()
    {
        if (!_videoOn) return;
        _emulator.ErasePage();
    }

    /// <summary>
    /// Roll up (scroll up/page up) (with video check)
    /// </summary>
    private void RollUp()
    {
        if (!_videoOn) return;
        _emulator.RollUp();
    }

    /// <summary>
    /// Roll down (scroll down/page down) (with video check)
    /// </summary>
    private void RollDown()
    {
        if (!_videoOn) return;
        _emulator.RollDown();
    }

    /// <summary>
    /// Move cursor to start of current line (with video check)
    /// </summary>
    private void CursorToStartOfLine()
    {
        if (!_videoOn) return;
        _emulator.CursorToStartOfLine();
    }

    /// <summary>
    /// Move cursor to home position (0,0) (with video check)
    /// </summary>
    private void CursorHome()
    {
        if (!_videoOn) return;
        _emulator.CursorHome();
    }

    /// <summary>
    /// Reset handler to initial state
    /// </summary>
    public void Reset()
    {
        _is2115CompatibilityMode = false;
        _videoOn = true;
        _leds[0] = _leds[1] = _leds[2] = false;
        _isDLEMode = false;
        _dleByteCount = 0;
        _dleLine = 0;
        _dleColumn = 0;
    }
}

