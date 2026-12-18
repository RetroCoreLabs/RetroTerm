//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Emulators.TDV.Components;

/// <summary>
/// Processes input bytes for TDV terminals with TDV-specific mode handling
/// Orchestrates ISO646 variant selection, SS2/SS3, DLE mode, and 2115 compatibility mode
/// </summary>
public class TDVInputProcessor
{
    private readonly TDVEmulatorBase _emulator;
    private readonly TDVISO646VariantHandler _iso646Handler;
    private readonly TDVCharacterSetManager _characterSetManager;
    private readonly TDV2115CompatibilityHandler _compatibilityHandler;

    /// <summary>
    /// An ESC received in 2115 compatible mode, waiting for the next byte to show whether it is
    /// ESC Q (see ProcessInput).
    /// </summary>
    private bool _escHeldIn2115;

    public TDVInputProcessor(
        TDVEmulatorBase emulator,
        TDVISO646VariantHandler iso646Handler,
        TDVCharacterSetManager characterSetManager,
        TDV2115CompatibilityHandler compatibilityHandler)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _iso646Handler = iso646Handler ?? throw new ArgumentNullException(nameof(iso646Handler));
        _characterSetManager = characterSetManager ?? throw new ArgumentNullException(nameof(characterSetManager));
        _compatibilityHandler = compatibilityHandler ?? throw new ArgumentNullException(nameof(compatibilityHandler));
    }

    /// <summary>
    /// Process input data byte-by-byte with TDV-specific mode handling
    /// </summary>
    public void ProcessInput(ReadOnlySpan<byte> data)
    {
        for (int i = 0; i < data.Length; i++)
        {
            // A TDV 2200 board waiting for a light pen hit reads no host bytes (board loop 1F1C,
            // BUGS.md B69): the rest of the block is held and read after the hit.
            if (_emulator.TektronixGinActive)
            {
                _emulator.HoldWhileLightPenWaits(data.Slice(i));
                return;
            }

            // PRIVACY MESSAGE (TDV 2215 sections 8.5 and 7.9.2). Between PM and ST the bytes are
            // the message; from ST until the CLEAR key every byte is held unprocessed - "not be
            // processed until after the message has been cleared" - so this comes before
            // everything, relay printing included.
            if (_emulator.PrivacyMessage.TryConsume(data[i]))
            {
                continue;
            }

            // RELAY PRINTING (MC 5, TDV 2215 Functional Specifications section 7.4.2, ND-12054-1
            // section 5.35): "all data received from the line will be transferred directly to the
            // printer without affecting the screen contents. The only exception is MC(4)". So it
            // comes before everything else here, DLE and ISO 646 included; the rest of the chunk
            // after MC 4 goes round this loop as ordinary data.
            if (_emulator.PrinterControllerMode)
            {
                i += _emulator.RelayToPrinter(data.Slice(i)) - 1;
                continue;
            }

            char c = (char)data[i];

            // DLE coordinate bytes MUST be consumed before anything else looks at them.
            // They are raw binary coordinates (0x80-0xCF for the biased encoding used by
            // SINTRAN terminal type 53), not characters - letting the ISO646 variant handler
            // or a pending single shift interpret them first would corrupt the position.
            if (_compatibilityHandler.HandleDLE((byte)c))
                continue;

            // TDV 2200: A HOST BYTE OF 7Fh AND UP LOSES BIT 7 (U93 2320 -> 2333, 5814), in ground
            // state only (the byte handlers of a sequence in flight read their own bytes). Then by
            // Graphic Rendition Mode (5F24): in SGR mode 7Fh is dropped and any other byte goes
            // back to the ordinary byte handler as the 7-bit byte (2367 -> 2320), so 9Bh is an
            // ESC and E1h an 'a'; in attribute mode 7Fh is dropped and a control byte runs as that
            // control (25F2 -> 2361 -> 232D). A 7-bit byte 20h-7Eh in attribute mode writes an
            // attribute mark (25F2), below.
            // Spec cases B-high-*, A/B-high-FF, A-high-9B.
            if ((byte)c >= 0x7F
                && _emulator.Model == TdvModels.Tdv2200
                && _emulator.GetParser().State == Parsing.ParserState.Ground)
            {
                byte seven = (byte)(c & 0x7F);

                // IN A DRAWING 7Fh IS A COORDINATE BYTE (low Y = 31), not the DEL this rule drops.
                // Ask the drawing decoder first and drop it only when no drawing takes it. Found by
                // the notis-debug session on 14 December 2026: NOTIS-BG B04 chart BG-EX04 sends
                // 27 7F 39 40 = point (800,255), and dropping the 7Fh drew a line off the top of the
                // screen; the real TDV 2200 and TD720 firmware in RetroCore draw it correctly
                // (Tdv2200TektronixRenderingTests.AVectorWhoseLowYByteIs7FhIsDrawnWhereItWasSent).
                // FFh is the same coordinate 7Fh: measured 18 December 2026 through both unpatched
                // firmwares in RetroCore (Tdv2200DrawingHighByteTests, 6aa034301), the two draw the
                // same vector on the same dot line
                // (Tdv2200TektronixRenderingTests.AVectorWhoseLowYByteIsFFhIsDrawnAs7Fh).
                //
                // AND EVERY OTHER HIGH BYTE, IN EVERY GRAPHIC RENDITION MODE. Read 18 December 2026 in
                // the U93/U32 listing: US (26FA) points the host-byte handler at 97A9, which sends each
                // byte to the graphics board as 82h then (byte AND 7Fh) until CAN; the high-byte rule
                // at 2320 and the attribute mark at 235A below are never reached while the board has
                // the line (Tdv2200TektronixRenderingTests.InAttributeModeAHighByteInADrawingIsACoordinate).
                if (_emulator.TryConsumeAsGraphics(seven)) continue;
                if (seven == 0x7F) continue;

                bool sgr = _emulator.GraphicRenditionMode == TDVEmulatorBase.TDVGraphicRenditionMode.Sgr;
                bool attribute = _emulator.GraphicRenditionMode == TDVEmulatorBase.TDVGraphicRenditionMode.Attribute;
                if (sgr || (attribute && seven < 0x20))
                {
                    ProcessInput(stackalloc byte[] { seven });
                    continue;
                }

                // Attribute mode, 20h-7Eh: the byte is an attribute byte Y, as after SO
                // (U93 235A -> 25F2), whether or not SO came first.
                if (attribute && _emulator is TDV2200Emulator tdv2200)
                {
                    tdv2200.WriteAttributeMark(seven);
                    continue;
                }
            }

            // TDV 2200 attribute loop (after SO in ATTR. mode): ESC is skipped (U93 25CE).
            if ((byte)c == 0x1B
                && _emulator is TDV2200Emulator inLoop
                && inLoop.AttributeShiftOut
                && _emulator.GetParser().State == Parsing.ParserState.Ground)
            {
                continue;
            }

            // DLE introducer. Handled here rather than inside ProcessTDV2115ControlCharacter
            // because that method returns early when 2115 compatibility mode is off, which is
            // exactly the case in TDV-native mode where the host still uses DLE addressing.
            // See TDV2115CompatibilityHandler.BeginDLE for the full explanation.
            if ((byte)c == 0x10)
            {
                _compatibilityHandler.BeginDLE();
                continue;
            }

            // Handle ISO646 variant selection
            if (_iso646Handler.HandleVariantSelection(c))
                continue;

            // NOTE: SS2/SS3 single shifts are deliberately NOT intercepted here.
            //
            // This used to call _characterSetManager.HandleSingleShift and write the
            // ALREADY-MAPPED character via ProcessCharacterWithFont. That double-maps: the
            // TDV2200 bitmap renderer selects a glyph from the RAW character plus the cell's
            // FontNumber, so writing a pre-mapped Unicode codepoint produced a cell with the
            // right FontNumber but no drawable glyph - a blank on screen.
            //
            // The emulator's own parser path already handles ESC N / ESC O correctly,
            // including setting FontNumber. This branch was unreachable dead code until
            // TDVEmulatorBase.ProcessData was routed through ProcessInput, at which point it
            // immediately broke SS2 rendering (Screenshot_SS2_GraphicsI). Leaving single
            // shifts to the parser is both correct and simpler.

            // The Tektronix side gets first refusal, but only in Ground - a coordinate byte and an
            // escape sequence's parameter byte look identical, and the sequence in flight wins.
            //
            // This is where a drawing actually happens: GS puts the terminal in graph mode and the
            // bytes that follow are vectors, not text. Offering them to the parser first would
            // print a screenful of punctuation.
            if (_emulator.TryConsumeAsGraphics((byte)c))
            {
                continue;
            }

            // Handle 2115 compatibility mode control characters.
            //
            // ONLY WHEN THE PARSER IS NOT MID-SEQUENCE. A byte that belongs to a sequence already
            // in flight belongs to the PARSER, and stealing it here means the sequence can never
            // complete.
            //
            // The case that exposed this: on a TDV, a bare ENQ (0x05) lights keyboard lamp 1, and
            // it is active in native mode. On a Tektronix 4014 - which an ND graphic terminal also
            // is - ESC ENQ is the identification request. Same byte, two commands, told apart only
            // by whether an ESC came first. This filter runs BEFORE the parser and so cannot see
            // that; it swallowed the ENQ, the identification reply never happened, and a host
            // probing for graphics concluded there was no graphics terminal.
            //
            // Asking the parser for its state is the smallest honest fix. The architecture review
            // (section C.1) names this exact shape as the reason ground modes belong IN the parser
            // rather than in a filter ahead of it.
            // TDV 2215 in 2115 compatible mode (Extended Control OFF): "If control sequences are
            // received, the ESC code will be ignored, while the rest of the sequence will be
            // displayed ... The only exception from this rule is ESC Q" (TDV 2215 Functional
            // Specifications 3.1, again 7.9.2). The ESC is held until the next byte shows
            // whether it is ESC Q; held across chunks, since a read can end between the two.
            // PM, ESC ^, starts a privacy message on a model that has one. The ESC is already in
            // the parser (it is in Escape state with nothing else collected), so the parser is put
            // back to Ground and the message takes over. In 2115 compatible mode the ESC never
            // reached the parser (see below), so there PM is shown as text, as 3.1 says of every
            // sequence but ESC Q.
            if (c == '^'
                && _emulator.SupportsPrivacyMessage
                && _emulator.GetParser().State == Parsing.ParserState.Escape)
            {
                _emulator.GetParser().Reset();
                _emulator.PrivacyMessage.Begin();
                continue;
            }

            if (_escHeldIn2115)
            {
                _escHeldIn2115 = false;
                if (c == 'Q')
                {
                    _emulator.GetParser().ProcessBytes(stackalloc byte[] { 0x1B, (byte)'Q' });
                    continue;
                }

                // Any other byte: the ESC is dropped and this byte is handled as ordinary input.
            }
            else if (c == (char)0x1B
                && _emulator.ShowsSequencesAsTextIn2115Mode
                && _compatibilityHandler.Is2115CompatibilityMode
                && _emulator.GetParser().State == Parsing.ParserState.Ground)
            {
                _escHeldIn2115 = true;
                continue;
            }

            if (_emulator.GetParser().State == Parsing.ParserState.Ground
                && _compatibilityHandler.ProcessTDV2115ControlCharacter(c))
            {
                continue;
            }

            // Process through parser directly (bypasses ProcessInput override to avoid recursion)
            // This ensures parser events are dispatched correctly without HandleTDVSequences interference
            // We slice to single byte to handle TDV-specific modes, but the parser maintains state between calls
            _emulator.GetParser().ProcessBytes(data.Slice(i, 1));
        }
    }

    /// <summary>
    /// Reset all handlers to initial state
    /// </summary>
    public void Reset()
    {
        _escHeldIn2115 = false;
        _iso646Handler.Reset();
        _characterSetManager.Reset();
        _compatibilityHandler.Reset();
    }
}

