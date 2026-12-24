//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Parsing;

namespace RetroTerm.Core.Terminal.Emulators.TDV;

/// <summary>
/// Base class for all TDV (Tandberg Data Video) terminal emulators providing:
/// - VT100 compatibility layer
/// - ND-specific CSI sequences
/// - Protected areas (SPA/EPA) management
/// - Work areas (NDDWA) support
/// - Message LEDs (NDCLED, NDSLED, NDBLED)
/// - Smooth scroll mode (NDSSM)
/// - Line wrap modes (NDBLWM, NDELWM - beginning and end of line wrap, NOT blink)
/// - Rectangle operations (NDILWA, NDDLWA, NDICHE, NDDCHE)
/// 
/// Derived classes implement specific TDV models (TDV1200, TDV2215, TDV2200).
/// </summary>
public abstract partial class TDVEmulatorBase : TerminalEmulatorBase, RetroTerm.Core.Terminal.Input.ISpecialKeysTerminal
{
    /// <summary>
    /// The TDV keys with no PC key, for the special-keys bar. Built from TDV2200KeyRegistry, the
    /// one table the real keyboard, the virtual keyboard and SENDKEY all read, so this list cannot
    /// name a key the registry does not have.
    /// </summary>
    private static readonly RetroTerm.Core.Terminal.Input.SpecialKey[] TdvSpecialKeys = BuildTdvSpecialKeys(onlyOnThe4024: false);

    // Every TDV model, the TDV 2215 included, gets the same bar from the 4580's registry. From 20
    // December 2026 the 2215 had a bar of its own with the "4024" keyboard's keys and legends
    // (BuildTdvSpecialKeys(onlyOnThe4024: true)); that keyboard had no photo or manual behind it,
    // photos of a TDV 2215 keyboard (the Tandberg hardware folder) show the 4580 shape, and the 2215
    // bar was unwired 21 December 2026 (Ronny; BUGS.md B53).

    /// <inheritdoc/>
    public System.Collections.Generic.IReadOnlyList<RetroTerm.Core.Terminal.Input.SpecialKey> SpecialKeys
        => TdvSpecialKeys;

    /// <summary>
    /// Picks the keys for the bar out of the registry: every key no PC key reaches (virtual-key
    /// code 0) that sends something fixed in extended control mode. That leaves out the PUSH keys
    /// (programmable, no fixed sequence), LOKAL (local only, sends nothing) and the numeric-pad
    /// space (it sends only in numeric pad function mode).
    /// </summary>
    /// <param name="onlyOnThe4024">
    /// True to leave out every position the "4024" keyboard does not have and to use its legends.
    /// Nothing passes true since 21 December 2026, when the TDV 2215 went back to the 4580's bar.
    /// </param>
    /// <returns>
    /// The keys in grid order, top row first.
    /// </returns>
    private static RetroTerm.Core.Terminal.Input.SpecialKey[] BuildTdvSpecialKeys(bool onlyOnThe4024)
    {
        // Grid rows top to bottom, as on the keyboard (G, F, E, D, C, B, A); within a row by the
        // grid number, so the bar reads in the order the keys sit.
        string rows = "GFEDCBA";
        var picked = new System.Collections.Generic.List<RetroTerm.Core.Terminal.Input.SpecialKey>(32);
        for (int r = 0; r < rows.Length; r++)
        {
            for (int n = 0; n <= 99; n++)
            {
                string grid = rows[r].ToString() + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!TDV2200KeyRegistry.TryGetKey(grid, out var key))
                {
                    continue;
                }

                if (key.VirtualKeyCode != 0 || key.ExtNormal == null
                    || (key.Flags & TDVKeyFlags.IsProgrammable) != 0)
                {
                    continue;
                }

                if (onlyOnThe4024 && !Tdv4024Keyboard.HasKey(grid))
                {
                    continue;
                }

                // G51 is on the 4024 (ROM 52Fh = 93h, found 20 December 2026), but the bar takes its
                // button from the 4580's G51, FUNK, which the 2215 does not have. Ronny, 20 December
                // 2026: the FUNK button stays off the 2215 row.
                if (onlyOnThe4024 && grid == "G51")
                {
                    continue;
                }

                // The button presses the key by its legend when SENDKEY resolves that legend to
                // this same key, and by its grid position otherwise (an alias can take a legend:
                // "TAB" names the TAB RIGHT key, A49, not F47).
                string name = TDV2200KeyRegistry.GetGridForName(key.Name) == grid ? key.Name : grid;
                if (onlyOnThe4024)
                {
                    // The 2215's button carries the 4024's legend from its layout file (CLEAR on
                    // G13, not the 4580's ORD), or the position for a key the file gives no name
                    // ("---"). It presses the key by its position, which SENDKEY on a 2215 takes
                    // straight to the 4024 (Tdv4024Keyboard.TryFindPosition).
                    string legend = Tdv4024KeyVisualLayout.CapLegend(grid);
                    string label = legend.Length == 0 || legend == "---" ? grid : legend;
                    picked.Add(new RetroTerm.Core.Terminal.Input.SpecialKey(label, "TDV." + grid));
                    continue;
                }

                picked.Add(new RetroTerm.Core.Terminal.Input.SpecialKey(key.Name, "TDV." + name));
            }
        }

        return picked.ToArray();
    }

    /// <summary>
    /// A TDV stream is traced with the TDV meanings: DLE row col as a cursor address, the C0
    /// cursor codes and the TDV private CSI finals. Only TDV sessions get them.
    /// </summary>
    /// <param name="direction">
    /// Which way the bytes travel.
    /// </param>
    /// <param name="stream">
    /// Which stream of the session the bytes belong to.
    /// </param>
    /// <param name="emit">
    /// Called with every entry the decoder makes.
    /// </param>
    /// <returns>
    /// A new TDV-aware scanner.
    /// </returns>
    public override IProtocolTraceDecoder CreateTraceDecoder(TraceDirection direction, TraceStreamKind stream, Action<ProtocolTraceEntry> emit)
    {
        return new WireScanner(direction, emit, clock: null, tdvMeanings: true);
    }

    // TDV-specific modes and state
    // SmoothScrollMode used to be declared here. It moved up to TerminalEmulatorBase when DECSCLM
    // was built, because a TDV's smooth scroll and a VT's private mode 4 are the SAME behaviour and
    // two fields for one behaviour is the trap this codebase keeps naming - a fix lands on one and
    // the other stays broken. The TDV mode sets the shared flag, and the animation the base class
    // drives works on a TDV for free.
    //
    // The TDV number for it is 60, RT "Roll Type", STEP or SMOOTH - TDV 2215 Functional
    // Specifications section 8.7.1. It was 67 here until 11 September 2026, which is HAN, the
    // XON/XOFF handshake. On the ND Display Terminal 1200 it is DEC's own CSI ? 4 h, which the base
    // class already answered, so that model needed nothing added.
    // BlinkMode and EnhancedBlinkMode used to be declared here, set by "CSI ? 68 h" and
    // "CSI ? 69 h", and read by nothing at all. They were named for ND-1200's NDBLWM and NDELWM,
    // which are the Beginning and End of Line WRAP modes (sections 4.10 and 4.11) - the manual's
    // eighteen modes include no blink mode of any kind. Both now route into the wrap flags the base
    // class already keeps. See docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md.

    /// <summary>
    /// True when the numeric pad is in "Function" mode rather than "Numeric".
    /// </summary>
    /// <remarks>
    /// TDV 2200/9 S User's Guide section 11.2: <c>CSI 80 h</c> selects Function, <c>CSI 80 l</c>
    /// selects Numeric. It is an ANSI mode with no private marker, so it does NOT collide with
    /// DEC private mode 80, DECSDM. Captured from a real host: PED's exit ritual on the D100 sends
    /// <c>CSI 66;62;80 l</c>.
    /// </remarks>
    protected bool NumericPadFunctionMode;

    // Character set management (G0-G3 designation and invocation)
    // Initialized to defaults per TDV spec: G0/G1=US ASCII, G2/G3=Graphics
    protected TDVCharacterSets.TDVCharacterSetType _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
    protected TDVCharacterSets.TDVCharacterSetType _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
    protected TDVCharacterSets.TDVCharacterSetType _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
    protected TDVCharacterSets.TDVCharacterSetType _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;
    protected byte _invokedCharacterSet = 0; // 0=G0, 1=G1, 2=G2, 3=G3

    // Work areas (NDDWA) support
    public readonly TDVWorkAreas WorkAreas;

    // Message LEDs
    public readonly TDVMessageLEDs MessageLEDs;

    // Rectangle operations
    public readonly TDVRectangleOperations RectangleOperations;

    // PUSH keys for programmable functionality
    public readonly TDVPushKeys PushKeys;

    // TDV character sets (10 different sets) - accessed via static methods

    /// <summary>
    /// Gets the current work area bounds
    /// </summary>
    public (int Left, int Top, int Right, int Bottom) CurrentWorkArea => WorkAreas.GetCurrentWorkArea();

    /// <summary>
    /// Gets the maximum scrollback lines for TDV terminals (2000 lines default)
    /// </summary>
    public override int MaxScrollback => 2000;

    /// <summary>
    /// The four message lamps, in parameter order: EXPAND, APPEND, BUSY, MESSAGE.
    /// </summary>
    /// <remarks>
    /// Each is off, lit or blinking. This used to be three booleans named after the three
    /// OPERATIONS - see the remarks on <see cref="TDVMessageLEDs"/>.
    /// </remarks>
    public (TDVMessageLampState Expand, TDVMessageLampState Append,
            TDVMessageLampState Busy, TDVMessageLampState Message) MessageLEDState
        => (MessageLEDs.GetState(1), MessageLEDs.GetState(2),
            MessageLEDs.GetState(3), MessageLEDs.GetState(4));

    /// <summary>
    /// Gets the three keyboard indicator lamps driven by the host C0 codes
    /// ENQ (L1 on), ACK (L2 on), NAK (L3 on) and SYN (all off).
    /// </summary>
    /// <remarks>
    /// Base returns all-off. Derived emulators that own a
    /// <c>TDV2115CompatibilityHandler</c> override this to expose its real lamp state.
    /// Declared here so the UI can read lamp state from any TDV emulator without
    /// downcasting to a specific model.
    /// </remarks>
    public virtual (bool L1, bool L2, bool L3) KeyboardLights => CompatibilityHandler.Lamps;

    /// <summary>
    /// Raised whenever any indicator lamp changes - message LEDs or keyboard lamps.
    /// The virtual keyboard subscribes to this to mirror the terminal's lamps.
    /// </summary>
    /// <remarks>
    /// Carries no payload deliberately: the subscriber re-reads
    /// <see cref="MessageLEDState"/> and <see cref="KeyboardLights"/>, which keeps the UI
    /// correct even if several lamps change in one host write.
    /// </remarks>
    public event Action? LedStateChanged;

    /// <summary>
    /// Raises <see cref="LedStateChanged"/>. Called by the components that own lamp state.
    /// </summary>
    public void RaiseLedStateChanged()
    {
        LedStateChanged?.Invoke();
    }

    protected TDVEmulatorBase(int width, int height, int maxScrollback = 10000)
        : base(width, height, maxScrollback)
    {
        WorkAreas = new TDVWorkAreas(width, height);
        MessageLEDs = new TDVMessageLEDs();

        // Message lamp changes are lamp changes: fold them into the single UI-facing event.
        MessageLEDs.StateChanged += RaiseLedStateChanged;
        RectangleOperations = new TDVRectangleOperations();
        PushKeys = new TDVPushKeys();

        // The four shared components. Every TDV model built these itself, with byte-identical
        // code in all three leaf constructors, and then re-implemented the same five members on
        // top of them. Built once here instead — see the shared members further down.
        //
        // Constructing them with `this` from the base constructor is safe: each one only stores
        // the reference (verified in Components\), so none of them touches derived state that has
        // not been initialised yet.
        Iso646Handler = new Components.TDVISO646VariantHandler(this);
        CharacterSetManager = new Components.TDVCharacterSetManager(this);
        CompatibilityHandler = new Components.TDV2115CompatibilityHandler(this);
        PrivacyMessage = new Components.TDVPrivacyMessageFeature(this);
        InputProcessor = new Components.TDVInputProcessor(this, Iso646Handler, CharacterSetManager, CompatibilityHandler);

        // Initialize TDV-specific modes
        SmoothScrollMode = false;
        NumericPadFunctionMode = false;
    }

    // ── Shared TDV components and the members built on them ───────────────────────────────────
    //
    // These were triplicated across TDV1200, TDV2215 and TDV2200: identical component fields,
    // identical construction, and five identical members reading them. They had not yet diverged
    // — checked line by line before this change — but three copies of a thing is three places a
    // future edit can land in only one of.

    /// <summary>
    /// ISO 646 national variant state (Norwegian, Swedish, German, International).
    /// </summary>
    protected readonly Components.TDVISO646VariantHandler Iso646Handler;

    /// <summary>
    /// Character set selection and single-shift state.
    /// </summary>
    protected readonly Components.TDVCharacterSetManager CharacterSetManager;

    /// <summary>
    /// TDV2115 compatibility mode and its keyboard lamps.
    /// </summary>
    protected readonly Components.TDV2115CompatibilityHandler CompatibilityHandler;

    /// <summary>
    /// The pre-parser byte filter (DLE coordinates, ESC % variants, 2115 C0 codes).
    /// </summary>
    protected readonly Components.TDVInputProcessor InputProcessor;

    /// <summary>
    /// PM, the privacy message on the last line (TDV 2215 Functional Specifications 8.5 and
    /// 7.9.2). Only a model whose <see cref="SupportsPrivacyMessage"/> is true ever starts one.
    /// </summary>
    public readonly Components.TDVPrivacyMessageFeature PrivacyMessage;

    /// <summary>
    /// Whether ESC ^ starts a privacy message on this model.
    /// </summary>
    /// <remarks>
    /// False here: only the TDV 2215 Functional Specifications describe PM (8.5, 7.9.2). Neither
    /// ND-12054-1 nor the TDV 2200/9 S User's Guide lists it, so on the 1200 and 2200 ESC ^ goes
    /// on to the parser as before.
    /// </remarks>
    public virtual bool SupportsPrivacyMessage => false;

    /// <summary>
    /// Whether the cursor goes onto the message line while a privacy message is written and stays
    /// there until CLEAR. Only the TDV 2200 is known to do so (its ROM writes the message through
    /// the cursor, U93 290A); the 2215 manual says nothing about it.
    /// </summary>
    public virtual bool PrivacyMessageMovesTheCursor => false;

    /// <summary>
    /// Whether an SS2 or SS3 is waiting for the next byte, which is then drawn from the shifted
    /// set even when it is a control code. Only the TDV 2215 keeps a pending single shift.
    /// </summary>
    public virtual bool SingleShiftPending => false;

    /// <summary>
    /// The CLEAR key, as far as it is built: removes a privacy message and replays the input
    /// held since its ST.
    /// </summary>
    /// <returns>
    /// True when a privacy message was removed.
    /// </returns>
    /// <remarks>
    /// TDV 2215 sections 6.3.6 and 6.3.9, CLEAR: "When a privacy message has been received, the CLEAR key
    /// will remove the message from the screen and normal operation will resume." The other
    /// things the same key does (the ERROR indicator, the printer routines, the lamps under the
    /// CLL switch) are not done, and no keyboard key calls this yet (BUGS.md B53).
    /// </remarks>
    public bool PressClearKey()
    {
        return PrivacyMessage.Clear();
    }

    /// <summary>
    /// Feeds input held by the privacy message back through the TDV input loop.
    /// </summary>
    /// <param name="data">
    /// The held bytes, in the order they arrived.
    /// </param>
    internal void ReplayHeldInput(ReadOnlySpan<byte> data)
    {
        InputProcessor.ProcessInput(data);
    }

    /// <summary>
    /// Tells the renderer the screen changed, for the components that write cells directly.
    /// </summary>
    internal void InvalidateScreen()
    {
        OnInvalidated();
    }

    /// <summary>
    /// Whether TDV2115 compatibility mode is active.
    /// </summary>
    public bool Is2115CompatibilityMode => CompatibilityHandler.Is2115CompatibilityMode;

    /// <summary>
    /// Whether the Carriage Return set-up switch is at CRLF (CSI 32 h; mode 32 in the mode table
    /// keeps it in NewLineMode), so a received CR also moves down a row on the models that do so.
    /// </summary>
    internal bool CarriageReturnSetUpIsCrLf => NewLineMode;

    public override void ResetToInitialState()
    {
        base.ResetToInitialState();

        // Reset TDV-specific state
        SmoothScrollMode = false;
        NumericPadFunctionMode = false;
        DecimalSeparatorMode = TDVDecimalSeparator.Period;   // ND private mode 7, RM position
        GraphicRenditionMode = TDVGraphicRenditionMode.Sgr;  // what this program actually does
        ClearLampsSwitch = TDVClearLampsSwitch.Both;          // mode 61 RESET, 2215 chapter 4 "Clear Lamps Both"
        PrinterFormFeed = 0;                                 // mode 72 RESET, None; 5F2F = 00 on a fresh 2200/9 S
        PrinterModeSwitch = 0;                               // mode 69 RESET, Local/Rem.; 5F28 = 00 on a fresh 2200/9 S
        PageMode = false;                                    // ND private 3 / ANSI 47: ROLL
        KeyClickEnabled = false;                             // ND private 4 RESET: DISABLE
        PushKeyLabelsHidden = false;                         // ND private 5 RESET: labels ON
        ProgramKeyLabelsHidden = false;                      // ND private 6 RESET: labels ON
        VerticalEditingPreceding = false;                    // mode 7 RESET: FOLLOWING (2215 4.1 power-on list)

        // Reset character sets to defaults per TDV specification
        // G0/G1: US ASCII by default (no character mapping, fontNum stays at 0)
        // G2/G3: Special character sets for when explicitly invoked via SS2/SS3
        _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
        _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
        _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
        _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;
        _invokedCharacterSet = 0;

        // Only reset TDV components if they are initialized
        WorkAreas?.Clear();
        MessageLEDs?.Clear();
        RectangleOperations?.Clear();
        PushKeys?.Clear();
        PrivacyMessage?.Reset();
    }


    /// <summary>
    /// Handles ND-specific CSI sequences
    /// </summary>
    protected virtual bool HandleNDSpecificSequence(char final, ReadOnlySpan<int> parameters, byte privateMarker)
    {
        // SM and RM carry a LIST of mode numbers, and the list may mix ND modes with ordinary
        // ones. That case is real: PED's exit ritual, captured from D100 on 28 August 2026, is
        // CSI 66;62;80 l - modes 66 and 80 are TDV modes, 62 is not. See PedExitCaptureTests.
        if (final == 'h' || final == 'l')
        {
            return HandleModeList(final, parameters, privateMarker);
        }

        // The message lamps are not modes at all - they are three sequences of their own that
        // happen to share the '?' marker.
        //
        //     CSI ? n1 ; n2 ... A   NDCLED   clear   ND-1200 section 5.38
        //     CSI ? n1 ; n2 ... B   NDSLED   light   ND-1200 section 5.52
        //     CSI ? n1 ; n2 ... C   NDBLED   blink   ND-1200 section 5.37
        //
        // The parameters name the lamp - 0 all, 1 EXPAND, 2 APPEND, 3 BUSY, 4 MESSAGE - and the
        // default is 0. Nothing decoded these until 11 September 2026: the lamp state existed and
        // the virtual keyboard drew it, but no host could reach it.
        //
        // Until 4 December 2026 every '?' sequence and every sequence with an ND final ('z', 'u',
        // 'v', '~', '<', '{', '|', '}', the old IsNDSpecificFinal) was sent on to
        // HandleNDPrivateSequence. That method acted only on the lamps and on 'h'/'l', so for every
        // other final it returned false and the sequence went on to the model's own handler or the
        // base class anyway - the route did nothing but give a '?' sequence with another final a
        // way into the mode switch (f75c53f, CSI ? 7 $ p). The ND finals are the models' own
        // (HandleTDV1200Sequence, HandleTDV2200Sequence, HandleTDV2215Sequence).
        if (privateMarker == (byte)'?' && final is 'A' or 'B' or 'C')
        {
            return HandleMessageLampSequence(final, parameters);
        }

        return false;
    }

    /// <summary>
    /// Routes each mode number of an SM or RM sequence to the handler that owns it.
    /// </summary>
    /// <param name="final">
    /// The final byte - 'h' to set, 'l' to reset.
    /// </param>
    /// <param name="parameters">
    /// The mode numbers, in the order the host sent them.
    /// </param>
    /// <param name="privateMarker">
    /// The private marker byte, or zero when the sequence carries none.
    /// </param>
    /// <returns>
    /// True when this method dealt with the sequence; false to leave it to the ordinary path.
    /// </returns>
    /// <remarks>
    /// <para><b>The defect this replaces</b></para>
    /// The previous code tested <c>parameters[0]</c> alone, and on a match handed the WHOLE
    /// sequence to HandleNDPrivateSequence (now the mode table), which also read only the first
    /// parameter. Every mode after the first was therefore neither acted on nor counted as
    /// unhandled - it vanished. Measured on <c>CSI 66;62;80 l</c>: mode 66 was handled, 62 and 80
    /// disappeared, while the same two numbers sent one at a time were counted correctly.
    ///
    /// That matters twice over. The modes are lost, and so is the EVIDENCE that they were lost -
    /// the unhandled counter is the instrument the whole ND work list is read off, and it was
    /// under-reporting exactly where a real host mixes the two kinds.
    ///
    /// <para><b>Why it returns false when no ND mode is present</b></para>
    /// So that an ordinary SM or RM behaves exactly as it did before. Only a list that actually
    /// contains an ND mode is taken over here, and then every OTHER number in it is passed to the
    /// handler it would have reached on its own.
    /// </remarks>
    protected bool HandleModeList(char final, ReadOnlySpan<int> parameters, byte privateMarker)
    {
        // A '>' list is ND-1200's private table and nothing else (ND-12054-1 section 5.64, pages
        // 105 and 106: modes 1 to 7). It never falls through to the plain modes, which until
        // 4 December 2026 made CSI > 20 h switch on LNM and counted the TDV 1200 start text's
        // CSI > 8;9 l as plain modes 8 and 9.
        if (privateMarker == (byte)'>')
        {
            HandleNdPrivateModeList(final, parameters);
            return true;
        }

        if (parameters.Length == 0)
        {
            return false;
        }

        // The unmarked form "CSI <mode> h/l" IS the ND form - it is not a tolerance.
        // TDV 2215 section 8.7.1 lists these as plain SM/RM parameter values, and the '>' form is
        // ND-1200's own private table. Restricted to the known ND mode numbers so that real ANSI
        // SM/RM modes (e.g. CSI 4 h = IRM) are NOT swallowed here.
        bool carriesAnNdMode = false;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (IsNDPrivateMode(final, parameters[i], privateMarker))
            {
                carriesAnNdMode = true;
                break;
            }
        }

        if (!carriesAnNdMode)
        {
            return false;
        }

        bool enable = final == 'h';
        TDVGraphicRenditionMode renditionBefore = GraphicRenditionMode;

        for (int i = 0; i < parameters.Length; i++)
        {
            // A TDV mode from the table (TDVEmulatorBase.ModeTable.cs) first; any other number in
            // the list goes where it would have gone on its own.
            if (ApplyTdvMode(final, parameters[i], privateMarker))
            {
                continue;
            }

            if (privateMarker == (byte)'?')
            {
                SetDecPrivateMode(parameters[i], enable);
            }
            else
            {
                SetAnsiMode(parameters[i], enable);
            }
        }

        // The GRM switch changed: the screen is erased, once, after the whole list.
        if (ErasesTheScreenWhenGraphicRenditionModeChanges && GraphicRenditionMode != renditionBefore)
        {
            ErasePage();
            CursorHome();
            OnInvalidated();
        }

        return true;
    }

    /// <summary>
    /// Acts on an ND private mode list, CSI &gt; n1 ; ... nn h or l.
    /// </summary>
    /// <param name="final">
    /// The final byte - 'h' to set, 'l' to reset.
    /// </param>
    /// <param name="parameters">
    /// The mode numbers, in the order the host sent them; possibly none.
    /// </param>
    /// <remarks>
    /// <para>
    /// ND-12054-1 section 5.64 gives RM and SM no default and says: "For undefined parameters the
    /// sequences are ignored and a parameter error occurs." So a number outside 1 to 7, and a list
    /// with no number at all, is not acted on and is counted, with its '&gt;', as
    /// "CSI &gt; mode n set" or "CSI &gt; mode (none) set". The parameter error itself is not
    /// latched: no error condition is latched anywhere yet (ErrorConditionBits, BUGS.md).
    /// </para>
    /// <para>
    /// A list that mixes a defined mode with an undefined one: the defined modes are obeyed, as
    /// before. Whether "the sequences are ignored" means the whole sequence is not stated plainly
    /// enough to act on (BUGS.md B47).
    /// </para>
    /// </remarks>
    private void HandleNdPrivateModeList(char final, ReadOnlySpan<int> parameters)
    {
        string action = final == 'h' ? " set" : " reset";
        if (parameters.Length == 0)
        {
            CountUnrecognisedSequence("CSI > mode (none)" + action);
            return;
        }

        for (int i = 0; i < parameters.Length; i++)
        {
            if (!ApplyTdvMode(final, parameters[i], NdPrivateMarker))
            {
                CountUnrecognisedSequence("CSI > mode " + parameters[i].ToString(System.Globalization.CultureInfo.InvariantCulture) + action);
            }
        }
    }


    /// <summary>
    /// NDCLED, NDSLED and NDBLED - the three operations on the four message lamps.
    /// </summary>
    /// <param name="final">
    /// 'A' to clear, 'B' to light, 'C' to blink.
    /// </param>
    /// <param name="parameters">
    /// The lamps: 1 EXPAND, 2 APPEND, 3 BUSY, 4 MESSAGE, or 0 for all. Empty means 0.
    /// </param>
    /// <returns>
    /// True - the sequence is always this terminal's.
    /// </returns>
    /// <remarks>
    /// EVERY parameter is acted on, not just the first. The manual's own shape is
    /// <c>CSI ? n1 ; n2 ... B</c>, a list, so "light lamps 3 and 4" is one sequence - and acting on
    /// the first number alone is the exact fault HandleModeList was written to fix elsewhere.
    ///
    /// A number outside 0 to 4 is ignored by TDVMessageLEDs. Section 5.52 says the whole sequence
    /// should be ignored and a parameter error raised; this program latches no error conditions
    /// anywhere yet, so the lamps that were named still change. That is a smaller lie than
    /// pretending the error was recorded.
    /// </remarks>
    private bool HandleMessageLampSequence(char final, ReadOnlySpan<int> parameters)
    {
        if (parameters.Length == 0)
        {
            ApplyLampOperation(final, 0);
            return true;
        }

        for (int i = 0; i < parameters.Length; i++)
        {
            ApplyLampOperation(final, parameters[i]);
        }

        return true;
    }

    /// <summary>
    /// Applies one lamp operation to one lamp number.
    /// </summary>
    /// <param name="final">
    /// 'A' to clear, 'B' to light, 'C' to blink.
    /// </param>
    /// <param name="lamp">
    /// The lamp number, 1 to 4, or 0 for all.
    /// </param>
    private void ApplyLampOperation(char final, int lamp)
    {
        switch (final)
        {
            case 'A':
                MessageLEDs.ClearLamp(lamp);
                break;

            case 'B':
                MessageLEDs.Light(lamp);
                break;

            case 'C':
                MessageLEDs.Blink(lamp);
                break;
        }
    }

    /// <summary>
    /// PAGE rather than ROLL: what the screen does when the cursor leaves the last line.
    /// </summary>
    /// <remarks>
    /// ND Display Terminal 1200 section 5.64 ND private mode 3, and the same switch again as 2215
    /// section 8.7.1's ANSI mode 47, RPM. Both give RESET as ROLL and SET as PAGE, so both
    /// sequences meet here without any polarity argument.
    ///
    /// <para><b>What PAGE does (since 23 December 2026)</b></para>
    /// The screen no longer rolls at the bottom line: see <see cref="RollsAtTheBottom"/>. TDV 2215
    /// Functional Specifications 4.2.8: "When the switch setting is PAGE, no roll-up will take
    /// place, and action on the bottom line will encounter the same effects as action on a line
    /// when the EOL switch (section 4.2.7) is set to STOP." The TDV 2200/9 S firmware does the
    /// same (LF 257F "at the bottom scrolls only in Roll mode"; End of Line Wrap on row 25 "in Page
    /// mode the cursor stays", docs/spec/TDV1200/ROM/TDV2200-9S-FIRMWARE-FINDINGS.md), and so does
    /// ND-12054-1 for the TDV 1200 (5.33 LF: "If page mode is set, the sequence is
    /// ignored"). FF and ETB still roll: 4.2.8, "The setting of the Roll/Page switch will not
    /// affect the execution of the ROLL UP or ROLL DOWN commands." The 1200's "parameter error"
    /// is not latched (no error condition is latched anywhere yet).
    /// </remarks>
    public bool PageMode { get; protected set; }

    /// <summary>
    /// False while the Roll/Page switch is at PAGE: a line feed or a wrap on the bottom line does
    /// not roll the screen. See <see cref="PageMode"/>.
    /// </summary>
    protected override bool RollsAtTheBottom => !PageMode;

    /// <summary>
    /// Whether the keyboard clicks when a key is pressed.
    /// </summary>
    /// <remarks>
    /// <para><b>Two manuals, one switch, opposite directions</b></para>
    /// ND-1200 section 5.64 gives ND private mode 4 as RESET = DISABLE, SET = ENABLE. TDV 2215
    /// section 8.7.1 gives ANSI mode 53, KC, as RM = ON, 1.SM = OFF. So <c>CSI > 4 h</c> turns
    /// the click ON and <c>CSI 53 h</c> turns it OFF, and both are correct for the terminal that
    /// documents them. Each handler is written with its own manual's polarity.
    ///
    /// <para><b>Nothing makes a sound</b></para>
    /// A key click is a local noise the keyboard makes; nothing here plays one, and whether a beep
    /// is even audible is on the list of things this program cannot verify without Ronny. The flag
    /// is held and reported.
    /// </remarks>
    public bool KeyClickEnabled { get; protected set; }

    /// <summary>
    /// The Margin Bell switch (mode 54): true rings the bell when a character is written in the
    /// 72nd position of a single-width line.
    /// </summary>
    /// <remarks>
    /// On by default (2215 manual 5.3, the factory list). Mode 54 runs like the key click:
    /// RM is ON, SM is OFF (2215 8.7.1). Measured 23 December 2026 on the real TDV 2200/9 S firmware
    /// in RetroCore (Tdv2200MarginBellTests): one ring, on the 72nd character; none after CSI 54 h.
    /// The firmware checks it after every character it writes (94C8, 9542). A double-width line is
    /// not built: the 2215 manual (7.8.7) says position 32 and the 2200 firmware notes say cell 65,
    /// and neither is measured (BUGS.md B85).
    /// </remarks>
    public bool MarginBellEnabled { get; protected set; } = true;

    /// <summary>
    /// Rings the margin bell when a character has just been written in the 72nd position of a
    /// single-width line and the switch is on.
    /// </summary>
    /// <param name="row">
    /// The row the character was written on.
    /// </param>
    /// <param name="column">
    /// The column it was written in, from 0.
    /// </param>
    protected void CheckMarginBell(int row, int column)
    {
        if (!MarginBellEnabled || column != 71) return;
        if (Buffer[row, column].DoubleWidth) return;
        RaiseBell();
    }

    /// <summary>
    /// The Vertical Editing Mode switch (VEM, mode 7): true is PRECEDING, false is FOLLOWING.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TDV 2215 Functional Specifications section 8.7.1 gives mode 7 as RM FOL, 1.SM PRE, and
    /// section 4.1's power-on list says "Vertical Editing Mode Following". ND-12054-1 section 5.64
    /// gives the same number and direction for the TDV 1200. The TDV 2200/9 S User's Guide lists
    /// the switch (Following / Preceding) but not its number; the 2215's number is used.
    /// </para>
    /// <para>
    /// The switch changes IL and DL only (2215 section 8.7, "affected by the setting of the GRM
    /// and VEM switches"); see <see cref="InsertLinesAtCursor"/> and
    /// <see cref="DeleteLinesAtCursor"/>.
    /// </para>
    /// </remarks>
    public bool VerticalEditingPreceding { get; protected set; }

    /// <summary>
    /// IL with the Vertical Editing Mode switch obeyed.
    /// </summary>
    /// <param name="count">
    /// How many lines to insert.
    /// </param>
    /// <remarks>
    /// FOLLOWING is the ordinary IL. PRECEDING, TDV 2215 section 8.7: "p1 erased lines are inserted
    /// at the active line and down/up-ward. The contents of the active line and all
    /// following/preceding lines are shifted away from the active line. The contents of p1 lines
    /// at the other end of the shifted part are removed." So the lines from the top of the
    /// scrolling region down to the active line move UP by count, the top count are lost, and the
    /// active line and the count-1 above it are blank - exactly a delete of count lines at the
    /// region top, bounded below by the active line. That the region top bounds the shifted part
    /// mirrors FOLLOWING, which is bounded by the region bottom; no manual says it in words.
    /// </remarks>
    protected override void InsertLinesAtCursor(int count)
    {
        if (!VerticalEditingPreceding)
        {
            base.InsertLinesAtCursor(count);
            return;
        }

        int row = Cursor.Row;
        if (row < ScrollTop || row > ScrollBottom)
        {
            return;
        }

        Buffer.DeleteLines(ScrollTop, Math.Max(1, count), row);
    }

    /// <summary>
    /// DL with the Vertical Editing Mode switch obeyed.
    /// </summary>
    /// <param name="count">
    /// How many lines to delete.
    /// </param>
    /// <remarks>
    /// PRECEDING, TDV 2215 section 8.7: "The contents of the active line and the p1-1 following or
    /// preceding lines are removed. The contents of all adjacent lines are shifted towards the
    /// active line. p1 lines at the other end of the shifted part are erased." So the lines above
    /// move DOWN onto the removed ones and count blank lines appear at the region top - an insert of
    /// count lines at the region top, bounded below by the active line.
    /// </remarks>
    protected override void DeleteLinesAtCursor(int count)
    {
        if (!VerticalEditingPreceding)
        {
            base.DeleteLinesAtCursor(count);
            return;
        }

        int row = Cursor.Row;
        if (row < ScrollTop || row > ScrollBottom)
        {
            return;
        }

        Buffer.InsertLines(ScrollTop, Math.Max(1, count), row);
    }

    /// <summary>
    /// Whether the PUSH-key labels are hidden.
    /// </summary>
    /// <remarks>
    /// ND-1200 section 5.64, ND private mode 5. Named for the DEPARTURE, like the keyboard mode
    /// flags: the manual's RESET is labels ON, which is the ordinary state, and SET hides them.
    /// A flag called "PushKeyLabels" would have to start true and read backwards in the report.
    ///
    /// Held and reported. The virtual keyboard draws the labels and is a standing DO-NOT, so
    /// nothing here reaches into it.
    /// </remarks>
    public bool PushKeyLabelsHidden { get; protected set; }

    /// <summary>
    /// Whether the PROGRAM-key labels are hidden.
    /// </summary>
    /// <remarks>
    /// ND-1200 section 5.64, ND private mode 6. Same shape as
    /// <see cref="PushKeyLabelsHidden"/> - RESET shows them, SET hides them.
    /// </remarks>
    public bool ProgramKeyLabelsHidden { get; protected set; }

    /// <summary>
    /// Which character the numeric pad's decimal key stands for.
    /// </summary>
    /// <remarks>
    /// ND Display Terminal 1200 section 5.64, ND private mode 7. It is one of the few TDV modes
    /// with THREE positions rather than two, and the manual draws the walk:
    /// <para>
    /// PERIOD - SM -> COMMA - SM -> SEQUENCE, and RM from any of them returns to PERIOD.
    /// </para>
    /// So a second <c>CSI > 7 h</c> does not repeat the first - it advances again. The 2215
    /// describes the same shape for its multi-position soft switches in section 8.7.1: "each SM
    /// increments the setting until it reaches its highest value, where it stays until RM".
    ///
    /// <para><b>What it does NOT do here</b></para>
    /// It holds the state and reports it, and nothing more. What the numeric pad's decimal key
    /// TRANSMITS lives in TDV2200KeyRegistry, which is keyboard territory - see
    /// <c>docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md</c> section 8, where the photographs of
    /// four real keyboards are read off. A host can set this mode and read it back, which is what
    /// NDRQ report 2 needs.
    /// </remarks>
    public enum TDVDecimalSeparator
    {
        /// <summary>
        /// A full stop. The power-up setting.
        /// </summary>
        Period = 0,

        /// <summary>
        /// A comma, which is what a Nordic machine wants.
        /// </summary>
        Comma = 1,

        /// <summary>
        /// The manual's third position, "SEQUENCE".
        /// </summary>
        Sequence = 2
    }

    /// <summary>
    /// The decimal separator the numeric pad stands for. ND private mode 7.
    /// </summary>
    public TDVDecimalSeparator DecimalSeparatorMode { get; protected set; }

    /// <summary>
    /// Walks the decimal-separator switch, or sends it home.
    /// </summary>
    /// <param name="set">
    /// True for SM, which advances one position and stops at SEQUENCE; false for RM, which
    /// returns to PERIOD from wherever it is.
    /// </param>
    private void StepDecimalSeparatorMode(bool set)
    {
        if (!set)
        {
            DecimalSeparatorMode = TDVDecimalSeparator.Period;
            return;
        }

        if (DecimalSeparatorMode == TDVDecimalSeparator.Period)
        {
            DecimalSeparatorMode = TDVDecimalSeparator.Comma;
        }
        else
        {
            // COMMA advances to SEQUENCE; SEQUENCE is the highest and stays there until RM.
            DecimalSeparatorMode = TDVDecimalSeparator.Sequence;
        }
    }

    /// <summary>
    /// How graphic rendition reaches the screen - the GRM switch.
    /// </summary>
    /// <remarks>
    /// TDV 2215 section 4.2.3 and the mode table in 8.7.1, where 62 has three positions: RM gives
    /// ATTR, the first SM gives UNDERLINE and the second gives SGR. ND-1200 section 5.64 lists the
    /// same number with only TWO, ATTRIBUTE and UNDERLINE - the models genuinely differ, and the
    /// three-position walk is kept because the 2215 and 2200 are what this program emulates.
    /// </remarks>
    public enum TDVGraphicRenditionMode
    {
        /// <summary>
        /// ATTR. Rendition changes are invisible attribute cells written with SO Y SI, each taking
        /// a screen position and governing everything up to the next one. SGR is IGNORED.
        /// </summary>
        Attribute = 0,

        /// <summary>
        /// UNDERLINE. The 2115's underline mode: SO underlines, SI returns to normal, and the
        /// Underline Representation switch picks what "underline" is drawn as.
        /// </summary>
        Underline = 1,

        /// <summary>
        /// SGR. Rendition is set the ECMA-48 way, with CSI Ps m.
        /// </summary>
        Sgr = 2
    }

    /// <summary>
    /// Which of the three ways graphic rendition is selected. See <see cref="TDVGraphicRenditionMode"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>It starts on SGR, which is NOT the 2215's factory setting</b></para>
    /// The 2215's own switch listing has Graphic Rendition Mode set to ATTR. from the factory. This
    /// program starts on SGR because SGR is what it actually does: it honours CSI Ps m and treats
    /// SO and SI as character-set shifts. Starting on ATTR. would make the switch report a position
    /// the terminal does not behave like, which is the fault this whole piece of work exists to
    /// undo.
    ///
    /// <para><b>The switch is held, and the semantics are NOT implemented</b></para>
    /// On a real 2215, ATTR. makes SGR do nothing and turns SO Y SI into an attribute cell that
    /// occupies a position on the screen; UNDERLINE turns SO and SI into underline on and off; and
    /// changing the switch at all ERASES THE SCREEN (section 4.2.3). The erase is done on the 2215
    /// since 23 December 2026 (<see cref="ErasesTheScreenWhenGraphicRenditionModeChanges"/>);
    /// the SO and SI meanings below are not.
    /// Doing it properly means deciding what SO and SI mean in each position - they already have
    /// two meanings, character-set shift in native operation and underline in 2115 operation - and
    /// that is a decision with a visible effect on every TDV session, so it is Ronny's rather than
    /// mine.
    ///
    /// One part IS done, since 4 December 2026, for the model whose manual states it: on the TDV
    /// 2215 SGR is obeyed only in the SGR position (<see cref="ObeysSgrOnlyInSgrPosition"/>).
    /// </remarks>
    public TDVGraphicRenditionMode GraphicRenditionMode { get; protected set; }
        = TDVGraphicRenditionMode.Sgr;

    /// <summary>
    /// Whether SGR is obeyed only while <see cref="GraphicRenditionMode"/> is in the SGR position.
    /// </summary>
    /// <remarks>
    /// True for the TDV 2215: Functional Specifications section 4.2.3, "In the ATTR. state the
    /// terminal will not react to the SGR code", and section 8.7, SGR, "This code has effect only
    /// if the GRM switch (4.2.3) is set to SGR." False here because neither the TDV 1200 manual
    /// (ND-12054-1 5.67, SGR; 5.64 gives mode 62 only two positions, ATTRIBUTE and UNDERLINE) nor
    /// the TDV 2200/9 S User's Guide states the rule (BUGS.md B50). The TDV 2200 overrides it to
    /// true from its ROM (csi_m, U93 3B3A, read 12 December 2026).
    /// </remarks>
    public virtual bool ObeysSgrOnlyInSgrPosition => false;

    /// <summary>
    /// Whether the Graphic Rendition Mode switch has an SGR position, so that SM walks ATTR,
    /// UNDERLINE, SGR. True for the TDV 2215 (Functional Specifications 8.7.1) and the TDV 2200
    /// (the 2200/9 S User's Guide lists the same three positions).
    /// </summary>
    /// <remarks>
    /// The TDV 1200 overrides it with false: ND-12054-1 5.64 gives mode 62 only RESET ATTRIBUTE and
    /// SET UNDERLINE. Ronny's decision, 4 December 2026 (BUGS.md B50). Where the 1200's switch
    /// starts after a reset is not given by its manual and is not changed here.
    /// </remarks>
    public virtual bool GraphicRenditionHasSgrPosition => true;

    /// <summary>
    /// Whether a change of the Graphic Rendition Mode switch by SM or RM erases the screen and
    /// homes the cursor. True for the TDV 2215 and the TDV 2200.
    /// </summary>
    /// <remarks>
    /// TDV 2215 Functional Specifications 4.2.3: "When the GRM switch is changed, the screen will
    /// be erased." The 2215 firmware agrees and says where the cursor goes: after the CSI h / l
    /// list, "If 5F24 changed, the screen is cleared (0109) and the receive routine is chosen
    /// again", 0109 being clear_screen_and_home (docs/spec/TDV1200/ROM/ghidra-command-lists.md,
    /// "CSI h / CSI l numbers"). Compared once, after the whole list, as the firmware does, so a
    /// list that walks the switch away and back again erases nothing. The TDV 2200 does it too,
    /// measured on its 9 S firmware 23 December 2026 (see its override). Not on the TDV 1200: its
    /// manual does not state one.
    /// </remarks>
    protected virtual bool ErasesTheScreenWhenGraphicRenditionModeChanges => false;

    /// <summary>
    /// SGR, with the Graphic Rendition Mode switch obeyed where the model's manual says so.
    /// </summary>
    /// <param name="parameters">
    /// The SGR parameters, as parsed.
    /// </param>
    /// <remarks>
    /// An ignored SGR is not counted as unhandled: the manual says the terminal "will not react",
    /// which is a defined behaviour, not an unknown sequence.
    /// </remarks>
    protected override void HandleSgr(ReadOnlySpan<int> parameters)
    {
        if (ObeysSgrOnlyInSgrPosition && GraphicRenditionMode != TDVGraphicRenditionMode.Sgr)
        {
            return;
        }

        base.HandleSgr(parameters);
    }

    /// <summary>
    /// Walks the GRM switch, or sends it home.
    /// </summary>
    /// <param name="set">
    /// True for SM, which advances one position and stops at SGR; false for RM, which returns to
    /// ATTR from wherever it is.
    /// </param>
    /// <remarks>
    /// Section 8.7.1: "for switches with more than two settings, each SM increments the setting
    /// until it reaches its highest value, where it stays until RM". Same shape as the decimal
    /// separator.
    /// </remarks>
    private void StepGraphicRenditionMode(bool set)
    {
        if (!set)
        {
            GraphicRenditionMode = TDVGraphicRenditionMode.Attribute;
            return;
        }

        if (GraphicRenditionMode == TDVGraphicRenditionMode.Attribute || !GraphicRenditionHasSgrPosition)
        {
            // A model with no SGR position (the TDV 1200) stops at UNDERLINE, its SET position.
            GraphicRenditionMode = TDVGraphicRenditionMode.Underline;
        }
        else
        {
            GraphicRenditionMode = TDVGraphicRenditionMode.Sgr;
        }
    }

    /// <summary>
    /// The three positions of the Clear Lamps switch, CLL (TDV 2215 section 4.2.10, mode 61).
    /// </summary>
    public enum TDVClearLampsSwitch
    {
        /// <summary>
        /// RM: both the CLEAR key and SYN clear the lamps. The power-on position.
        /// </summary>
        Both,

        /// <summary>
        /// 1.SM: only the CLEAR key clears the lamps.
        /// </summary>
        Key,

        /// <summary>
        /// 2.SM: only SYN clears the lamps.
        /// </summary>
        Syn,
    }

    /// <summary>
    /// Which of the CLEAR key and SYN clear keyboard lamps L1, L2 and L3.
    /// </summary>
    /// <remarks>
    /// TDV 2215 section 4.2.10: "The three lamps L1, L2, L3 on the keyboard can either be cleared by
    /// the CLEAR key, the SYN code or both." Section 8.7.1 mode 61: RM BOTH, 1.SM KEY, 2.SM SYN.
    /// The power-on list in chapter 4 gives "Clear Lamps Both". SYN obeys it on every model that
    /// has the switch (<see cref="SynClearsLamps"/>); the CLEAR key obeys it on the TDV 2215
    /// (<see cref="ClearKeyClearsLamps"/>, since 23 December 2026).
    /// </remarks>
    public TDVClearLampsSwitch ClearLampsSwitch { get; protected set; }

    /// <summary>
    /// Printer Mode LOG: prints the cursor's row; nothing in the other printer modes.
    /// </summary>
    /// <remarks>
    /// The firmware's LOG routine (TDV 2200/9 S U32 9587, TDV 2215 36D1) returns unless 5F28 = 2 and
    /// then prints the cursor's row. The models call this before LF, CR with the CRLF set-up and FF,
    /// as their control routines do.
    /// </remarks>
    protected void LogRow()
    {
        if (PrinterModeSwitch != 2) return;
        var sink = PrintSink;
        if (sink == null) return;
        PrintPrinterRow(sink, Cursor.Row);
    }

    /// <summary>
    /// The end-of-line wrap prints the full row in Printer Mode LOG.
    /// </summary>
    /// <remarks>
    /// TDV 2200/9 S U32 94F5 and 9507, TDV 2215 3659 and 366B: called only when End of Line Wrap is on
    /// (the wrap itself needs it), and not on the bottom row in Page mode, where the firmware returns
    /// before the call (9502, 366A) and the base wrap returns before this hook.
    /// </remarks>
    /// <param name="row">
    /// The full row being left.
    /// </param>
    protected override void OnRowWrapping(int row)
    {
        if (PrinterModeSwitch != 2) return;
        var sink = PrintSink;
        if (sink == null) return;
        PrintPrinterRow(sink, row);
    }

    /// <summary>
    /// Sends one row to the printer the way the model's LOG does, CR LF included.
    /// </summary>
    /// <remarks>
    /// Nothing here: a model with Printer Mode LOG gives its own (the 2200 and the 2215 print a row
    /// by their print-screen row loop).
    /// </remarks>
    /// <param name="sink">
    /// The printer.
    /// </param>
    /// <param name="row">
    /// The row, zero based.
    /// </param>
    protected virtual void PrintPrinterRow(RetroTerm.Core.Terminal.Printing.IPrintSink sink, int row)
    {
    }

    /// <summary>
    /// The Printer Mode set-up (5F28) of the TDV 2200 and 2215, 0 to 2: Local/Rem., Remote, Log.
    /// </summary>
    /// <remarks>
    /// A fresh 9 S terminal has 0 (measured 23 December 2026 in RetroCore,
    /// Tdv2200DefaultSetupTests); the 2215's factory list says Loc/Rem. Set by mode 69 on both
    /// (2200 table 91BA, 2215 table 3E9A); on the 2215 the connection's printer mode sets it too.
    /// </remarks>
    public int PrinterModeSwitch { get; protected set; }

    /// <summary>
    /// The TDV 2200's Printer Form-feed set-up (5F2F), 0 to 3: None, Before, After, Both.
    /// </summary>
    /// <remarks>
    /// Bit 0 sends a form feed before a screen print (U32 992C), bit 1 one after it (993E). A
    /// fresh 9 S terminal has 0, None (measured 23 December 2026 in RetroCore,
    /// Tdv2200DefaultSetupTests); the 2215's factory list says None. Set by mode 72 on both (2200
    /// table 91BA, 2215 table 3E9A; the 2215's print_screen 3EF0 reads bit 0 and bit 1 the same way).
    /// </remarks>
    public int PrinterFormFeed { get; protected set; }

    /// <summary>
    /// True when SYN clears the keyboard lamps: the Clear Lamps switch is in BOTH or SYN.
    /// </summary>
    public bool SynClearsLamps => ClearLampsSwitch != TDVClearLampsSwitch.Key;

    /// <summary>
    /// True when the CLEAR key clears the keyboard lamps: the Clear Lamps switch is in BOTH or KEY.
    /// </summary>
    /// <remarks>
    /// TDV 2215 4.2.10: "When the switch is in the KEY position, the lamps are cleared by the CLEAR
    /// key (6.3.9). The BOTH position combines the two above cases." The 2215 firmware's CLEAR
    /// (key code FBh, 24CF) does the same: with Clear Lamps = Syn only code 08h goes to the
    /// keyboard, otherwise it also runs clear_lamps 3607
    /// (docs/spec/TDV1200/ROM/ghidra-command-lists.md, "Keyboard codes").
    /// </remarks>
    public bool ClearKeyClearsLamps => ClearLampsSwitch != TDVClearLampsSwitch.Syn;

    /// <summary>
    /// One SM or RM of mode 61: RM goes to BOTH, each SM steps BOTH, KEY, SYN and stays at SYN.
    /// </summary>
    /// <param name="set">
    /// True for SM, false for RM.
    /// </param>
    /// <remarks>
    /// Section 8.7.1: "for switches with more than two settings, each SM increments the setting
    /// until it reaches its highest value, where it stays until RM". The same walk as GRM above.
    /// </remarks>
    private void StepClearLampsSwitch(bool set)
    {
        ClearLampsSwitch = !set
            ? TDVClearLampsSwitch.Both
            : ClearLampsSwitch == TDVClearLampsSwitch.Both ? TDVClearLampsSwitch.Key : TDVClearLampsSwitch.Syn;
    }

    /// <summary>
    /// Applies the 2215's Cursor Type switch, keeping the cursor's blink as it was.
    /// </summary>
    /// <param name="block">
    /// True for BLOCK, the SET position; false for LINE, the RESET position.
    /// </param>
    /// <remarks>
    /// TDV 2215 section 8.7.1 mode 68, CT: RM is LINE and 1.SM is BLOCK. LINE is drawn here as the
    /// underline cursor, which is the shape DEC's own DECSCUSR calls 4.
    ///
    /// Blink is deliberately untouched. The 2215 keeps the cursor blink among the convenience
    /// switches - the ones NDRQ report type 3 covers - so a host changing the TYPE should not
    /// silently stop or start the blinking.
    /// </remarks>
    private void SetCursorTypeFromModeSixtyEight(bool block)
    {
        bool blinking = Cursor.Style == CursorStyle.BlinkingBlock
            || Cursor.Style == CursorStyle.BlinkingUnderline
            || Cursor.Style == CursorStyle.BlinkingBar;

        if (block)
        {
            Cursor.Style = blinking ? CursorStyle.BlinkingBlock : CursorStyle.Block;
        }
        else
        {
            Cursor.Style = blinking ? CursorStyle.BlinkingUnderline : CursorStyle.Underline;
        }

        OnInvalidated();
    }

    /// <summary>
    /// Sets or clears end-of-line wrap, keeping the cursor's own copy of the flag in step.
    /// </summary>
    /// <param name="wrap">
    /// True to wrap at the right margin, false to stop there.
    /// </param>
    private void SetEndOfLineWrap(bool wrap)
    {
        AutoWrapMode = wrap;
        Cursor.AutoWrap = wrap;
    }

    /// <summary>
    /// Whether this model, in 2115 compatible mode, drops the ESC of every sequence except ESC Q
    /// and shows the rest as text.
    /// </summary>
    /// <remarks>
    /// Stated for the TDV 2215 only (Functional Specifications 3.1 and 7.9.2), so only that model
    /// says yes. The TDV 1200 and TDV 2200 manuals do not state it (BUGS.md B48).
    /// </remarks>
    public virtual bool ShowsSequencesAsTextIn2115Mode => false;

    /// <summary>
    /// Enters or leaves 2115 compatible mode (the Extended Control switch OFF or ON).
    /// </summary>
    /// <param name="enable">
    /// True to enter 2115 compatible mode, false to leave it.
    /// </param>
    /// <remarks>
    /// Every model keeps this state in the one <see cref="CompatibilityHandler"/> the base
    /// constructor makes. Until 4 December 2026 the base did nothing here and the TDV 1200, TDV 2200
    /// and TDV 2215 each overrode it with the same one line; the line now lives here once. Still
    /// virtual so a model with a different rule can say so.
    /// </remarks>
    protected virtual void Handle2115CompatibilityMode(bool enable)
    {
        CompatibilityHandler.Set2115CompatibilityMode(enable);
    }

    /// <summary>
    /// Reads the rectangle of NDSAR, NDAAR, NDRAR and NDFC: <c>CSI l1 ; c1 ; l2 ; c2 ; a1 ; ... an</c>.
    /// Returns false when the sequence is to be ignored.
    /// </summary>
    /// <param name="parameters">The CSI parameters, corners first.</param>
    /// <param name="left">The left column, 0-based.</param>
    /// <param name="top">The top row, 0-based.</param>
    /// <param name="right">The right column, 0-based.</param>
    /// <param name="bottom">The bottom row, 0-based.</param>
    /// <param name="rest">What follows the four corners: attribute numbers, or character codes for NDFC.</param>
    /// <returns>True when the corners are usable.</returns>
    /// <remarks>
    /// <para>Fixed 8 October 2026 (BUGS.md B1). These four handlers used to read the attribute or
    /// the character FIRST and then four 0-based corners. ND Display Terminal 1200 gives the corners
    /// first and the attributes or characters last (NDSAR 5.50, NDAAR 5.36, NDRAR 5.46, NDFC
    /// 5.43), and counts from 1: 5.41 calls the work area's upper left corner "the home position
    /// with coordinates 1,1".</para>
    /// <para>No parameters at all means the default, "full screen or whole work area", which is the
    /// current work area (the whole screen when none is defined). One to three parameters are
    /// ignored: the manual does not say what they mean (BUGS.md B3). A second corner above or left
    /// of the first is ignored, as each section's error handling says.</para>
    /// <para>The manual also says the coordinates are relative to the work area while 'Origin Mode'
    /// is on (private mode 6, <c>CSI ? 6 h</c>). The base class keeps that switch as DEC's DECOM,
    /// which is relative to the scroll region and not to the TDV work area, and these functions do
    /// not look at it, so their coordinates are always screen coordinates (BUGS.md B4).</para>
    /// </remarks>
    private bool TryReadRectangle(ReadOnlySpan<int> parameters, out int left, out int top, out int right, out int bottom, out ReadOnlySpan<int> rest)
    {
        left = 0;
        top = 0;
        right = 0;
        bottom = 0;
        rest = ReadOnlySpan<int>.Empty;

        if (parameters.Length == 0)
        {
            (left, top, right, bottom) = WorkAreas.GetCurrentWorkArea();
            return true;
        }

        // BUGS.md B3: one to three parameters. KNOWN: the manual's DEFAULT line for each of these
        // functions covers only a missing rectangle ("full screen or whole work area"; NDFC "fill
        // the current work area with space"; NDWA "the entire screen"). NOT KNOWN: what the terminal
        // does with a partial list - fill the missing corners from the defaults, treat it as an
        // error, or ignore it. No text held here says (see the note in HandleFillCharacter for
        // where was looked). Ignoring is the safe choice, not a reading of the manual.
        if (parameters.Length < 4) return false;

        // The manual counts from 1; the buffer from 0. A 0 (an omitted parameter) lands on the
        // first line or column, as it does for CUP.
        top = Math.Max(0, parameters[0] - 1);
        left = Math.Max(0, parameters[1] - 1);
        bottom = Math.Max(0, parameters[2] - 1);
        right = Math.Max(0, parameters[3] - 1);

        if (bottom < top || right < left) return false;

        rest = parameters.Slice(4);
        return true;
    }

    /// <summary>
    /// The rectangle finals that are not given by every TDV model here.
    /// </summary>
    /// <remarks>
    /// NDSAR (z), NDSREC (u), NDRREC (v), NDDWA (~) and NDVIDEO (&lt;) are decoded by every model.
    /// The three below are decoded only by a model that names them in
    /// <see cref="ExtraRectangleFinals"/>.
    /// </remarks>
    [Flags]
    protected enum TdvRectangleFinals
    {
        /// <summary>
        /// Only the five shared finals.
        /// </summary>
        None = 0,

        /// <summary>
        /// NDAAR, Add Attribute in Rectangle, final '{' (hex 7B).
        /// </summary>
        AddAttribute = 1,

        /// <summary>
        /// NDRAR, Remove Attribute in Rectangle, final '|' (hex 7C).
        /// </summary>
        RemoveAttribute = 2,

        /// <summary>
        /// NDFC, Fill Character(s) in Rectangle, final '}' (hex 7D).
        /// </summary>
        FillCharacter = 4,
    }

    /// <summary>
    /// Which of NDAAR, NDRAR and NDFC this model decodes, on top of the five shared finals.
    /// </summary>
    /// <remarks>
    /// Until 4 December 2026 each model had its own copy of the same switch, and these three
    /// finals were the only difference between the copies: the TDV 1200 decoded none of them, the
    /// TDV 2215 NDRAR and NDFC, the TDV 2200 all three. That is kept exactly as it was. Whether
    /// the 1200 and the 2215 should decode the others is not decided here: ND Display Terminal 1200
    /// section 2.8 lists all three for the family (see HandleAddAttributeInRectangle).
    /// </remarks>
    protected virtual TdvRectangleFinals ExtraRectangleFinals => TdvRectangleFinals.None;

    /// <summary>
    /// Decodes the rectangle and work-area finals: NDSAR, NDSREC, NDRREC, NDDWA, NDVIDEO, and the
    /// ones in <see cref="ExtraRectangleFinals"/>.
    /// </summary>
    /// <param name="final">
    /// The sequence's final byte.
    /// </param>
    /// <param name="parameters">
    /// The sequence's parameters.
    /// </param>
    /// <returns>
    /// True when the final is one of them and was acted on.
    /// </returns>
    /// <remarks>
    /// The private marker is not looked at, as in the three copies this replaces. Whether an
    /// intermediate byte stops the decode is the caller's choice: the TDV 2200 calls this only for
    /// a sequence without one, the TDV 1200 and the TDV 2215 always.
    /// </remarks>
    protected bool HandleRectangleSequence(char final, ReadOnlySpan<int> parameters)
    {
        TdvRectangleFinals extra = ExtraRectangleFinals;
        switch (final)
        {
            case 'z': // NDSAR - Set Attribute in Rectangle
                HandleSetAttributeInRectangle(parameters);
                return true;

            case 'u': // NDSREC - Save Rectangle
                HandleSaveRectangle(parameters);
                return true;

            case 'v': // NDRREC - Restore Rectangle
                HandleRestoreRectangle(parameters);
                return true;

            case '~': // NDDWA - Define Work Area
                HandleDefineWorkArea(parameters);
                return true;

            case '<': // NDVIDEO - Alpha/Graphics toggle
                HandleVideoToggle(parameters);
                return true;

            case '{' when (extra & TdvRectangleFinals.AddAttribute) != 0: // NDAAR, hex 7B
                HandleAddAttributeInRectangle(parameters);
                return true;

            case '|' when (extra & TdvRectangleFinals.RemoveAttribute) != 0: // NDRAR, hex 7C
                // NDRAR and NDFC were SWAPPED until 11 September 2026: NDRAR sat on '}' and NDFC
                // on '|'. ND Display Terminal 1200 section 2.8 and the TDV 2200 CSI table at
                // spec\TDV2200\Testing2200_9S\nd_csi_sequences.md both give 7C NDRAR, 7D NDFC.
                // The 2215 copy of this case used to hold an invented "extended mode specific"
                // handler that swallowed the sequence instead.
                HandleRemoveAttributeInRectangle(parameters);
                return true;

            case '}' when (extra & TdvRectangleFinals.FillCharacter) != 0: // NDFC, hex 7D
                HandleFillCharacter(parameters);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Handles NDAAR - Add Attribute in Rectangle, <c>CSI l1 ; c1 ; l2 ; c2 ; a1 ; ... an {</c>.
    /// </summary>
    /// <param name="parameters">
    /// The two corners, 1-based, then the attribute numbers of the SGR table.
    /// </param>
    /// <remarks>
    /// Adds the attributes to the cells without clearing the ones already there. Lifted out of
    /// TDV2200Emulator on 11 September 2026 so the 2215 gets it too - ND Display Terminal 1200
    /// section 2.8 lists NDAAR, NDRAR and NDFC for the family, not for one model. The parameter
    /// layout was corrected on 8 October 2026, see TryReadRectangle.
    /// </remarks>
    protected virtual void HandleAddAttributeInRectangle(ReadOnlySpan<int> parameters)
    {
        if (!TryReadRectangle(parameters, out var left, out var top, out var right, out var bottom, out var attributes)) return;

        RectangleOperations.AddAttributeInRectangle(Buffer, attributes, left, top, right, bottom);
        OnInvalidated();
    }

    /// <summary>
    /// Handles NDRAR - Remove Attribute in Rectangle, <c>CSI l1 ; c1 ; l2 ; c2 ; a1 ; ... an |</c>.
    /// </summary>
    /// <param name="parameters">
    /// The two corners, 1-based, then the attribute numbers of the SGR table.
    /// </param>
    /// <remarks>
    /// The final byte is <c>|</c>, hex 7C. It was <c>}</c> here until 11 September 2026, swapped
    /// with NDFC - both the ND-1200 table in section 2.8 and the TDV 2200 CSI table give 7C as
    /// NDRAR and 7D as NDFC. The parameter layout was corrected on 8 October 2026, see
    /// TryReadRectangle.
    /// </remarks>
    protected virtual void HandleRemoveAttributeInRectangle(ReadOnlySpan<int> parameters)
    {
        if (!TryReadRectangle(parameters, out var left, out var top, out var right, out var bottom, out var attributes)) return;

        RectangleOperations.RemoveAttributeInRectangle(Buffer, attributes, left, top, right, bottom);
        OnInvalidated();
    }

    /// <summary>
    /// Handles NDFC - Fill Character(s) in Rectangle, <c>CSI l1 ; c1 ; l2 ; c2 ; a1 ; ... an }</c>.
    /// </summary>
    /// <param name="parameters">
    /// The two corners, 1-based, then the character code or codes.
    /// </param>
    /// <remarks>
    /// <para>The final byte is <c>}</c>, hex 7D. See the remarks on HandleRemoveAttributeInRectangle
    /// for the swap this corrects. The parameter layout was corrected on 8 October 2026, see
    /// TryReadRectangle.</para>
    /// <para>With no character the rectangle is filled with a space (5.43, "Fill the current work
    /// area with space"). One character fills it. The manual allows a string of up to ten
    /// characters but does not say how a string is laid out over the rectangle, so a string is
    /// counted as an unrecognised sequence and draws nothing (BUGS.md B3).</para>
    /// </remarks>
    protected virtual void HandleFillCharacter(ReadOnlySpan<int> parameters)
    {
        if (!TryReadRectangle(parameters, out var left, out var top, out var right, out var bottom, out var characters)) return;

        if (characters.Length > 1)
        {
            // BUGS.md B3 - WHAT IS KNOWN, AND WHAT IS NOT. Checked 8 October 2026.
            //
            // KNOWN, from ND Display Terminal 1200 (ND-12054-1) section 5.43, spec\TDV1200:
            //   - The sequence is CSI l1 ; c1 ; l2 ; c2 ; a1 ; .... an }  (hex 7D).
            //   - FUNCTION: "NDFC is a sequence to fill the rectangle defined by l1, c1, l2, and c2
            //     with a character or a string of characters. The string of characters is
            //     restricted to the current G0 and G1 set and may not exceed 10 characters."
            //   - DEFAULT: "Fill the current work area with space."
            //   - PARAMETERS lists only the corners. It never says what a1 ... an are, so that they
            //     are character codes (decimal, one parameter each) is read from FUNCTION, not stated.
            //   - ERROR HANDLING: l2 >= l1 and c2 >= c1, otherwise ignored with a parameter error.
            //
            // NOT KNOWN, and not in any text held here:
            //   - How a string of 2 to 10 characters is laid out over the rectangle: repeated along
            //     each line, repeated across the whole rectangle in reading order, restarted on every
            //     line, or the first N cells of a line only.
            //   - What a string longer than ten characters does (the manual says only "may not
            //     exceed"). What a character outside the current G0 and G1 sets does.
            //   - Whether a1 ... an are character codes or something else.
            //
            // WHERE IT WAS LOOKED FOR, and is not: the TDV 2215, TDV 2115 and TDV 2200 files under
            // spec (the 2200 manuals there have no rectangle text at all), the CSI tables in
            // spec\TDV2200\Testing2200_9S (names and finals only, "CSI ms }"), docs, the retired
            // documents in garbage (they give the old attribute-first order and no layout), and the
            // web (no document defining NDFC turned up). The 2215 Functional Specifications, number
            // 385604, would be the next place, and a real terminal the final answer.
            //
            // So this does NOT guess a layout. Any layout drawn here would look plausible and be
            // wrong in an unknown way, and nothing would fail. It is counted as an unrecognised
            // sequence so a host that sends one shows up in the counter. The test
            // NdfcWithAStringOfSeveralCharactersIsNotImplementedYet pins this and must change with it.
            CountUnrecognisedSequence("NDFC with a string of characters");
            return;
        }

        uint codepoint = characters.Length == 0 ? (uint)' ' : (uint)characters[0];

        for (int row = top; row <= bottom && row < Height; row++)
        {
            for (int col = left; col <= right && col < Width; col++)
            {
                ref var cell = ref Buffer[row, col];
                cell.Codepoint = codepoint;
                cell.CharacterSet = 0;  // no ROM address left behind (TdvCharacterGenerator)
            }
        }

        OnInvalidated();
    }

    /// <summary>
    /// Handles NDSAR - Set Attribute in Rectangle, <c>CSI l1 ; c1 ; l2 ; c2 ; a1 ; ... an z</c>.
    /// </summary>
    /// <param name="parameters">
    /// The two corners, 1-based, then the attribute numbers of the SGR table.
    /// </param>
    /// <remarks>
    /// The aspects the cells had are reset and the ones given are set (5.50); no attribute number
    /// gives normal rendition. BUGS.md B1: this read the attribute first and the corners 0-based
    /// until 8 October 2026. See TryReadRectangle.
    /// </remarks>
    protected virtual void HandleSetAttributeInRectangle(ReadOnlySpan<int> parameters)
    {
        if (!TryReadRectangle(parameters, out var left, out var top, out var right, out var bottom, out var attributes)) return;

        RectangleOperations.SetAttributeInRectangle(Buffer, attributes, left, top, right, bottom);
        OnInvalidated();
    }

    /// <summary>
    /// Handles NDSREC - Save Rectangle
    /// CSI parameters are 1-indexed, converted to 0-indexed internally
    /// </summary>
    protected virtual void HandleSaveRectangle(ReadOnlySpan<int> parameters)
    {
        if (parameters.Length < 4) return;

        // CSI parameters are 1-indexed, convert to 0-indexed
        var row1 = Math.Max(0, parameters[0] - 1);
        var col1 = Math.Max(0, parameters[1] - 1);
        var row2 = Math.Max(0, parameters[2] - 1);
        var col2 = Math.Max(0, parameters[3] - 1);

        // SaveRectangle expects (x1, y1, x2, y2) where x=column, y=row
        RectangleOperations.SaveRectangle(Buffer, col1, row1, col2, row2);
    }

    /// <summary>
    /// Handles NDRREC - Restore Rectangle
    /// CSI parameters are 1-indexed, converted to 0-indexed internally
    /// </summary>
    protected virtual void HandleRestoreRectangle(ReadOnlySpan<int> parameters)
    {
        if (parameters.Length < 2) return;

        // CSI parameters are 1-indexed, convert to 0-indexed
        var row = Math.Max(0, parameters[0] - 1);
        var col = Math.Max(0, parameters[1] - 1);

        // RestoreRectangle expects (x, y) where x=column, y=row
        RectangleOperations.RestoreRectangle(Buffer, col, row);
        OnInvalidated();
    }

    /// <summary>
    /// Handles NDDWA - Define Work Area, <c>CSI l1 ; c1 ; l2 ; c2 ~</c>
    /// </summary>
    /// <remarks>
    /// <para>The corners count from 1: ND Display Terminal 1200 section 5.41 calls the work area's
    /// upper left corner "the home position with coordinates 1,1". They were read as 0-based until
    /// 8 October 2026 (BUGS.md B1). With no parameters the default is the entire screen. A second
    /// corner above or left of the first is ignored, as section 5.41 says. One to three
    /// parameters are ignored too; the manual does not say what they mean (BUGS.md B3).</para>
    /// <para>Section 5.41 also says the cursor goes to the home position, and that with Origin Mode
    /// on the work area's upper left corner becomes coordinates 1,1. Neither is done here
    /// (BUGS.md B4).</para>
    /// </remarks>
    protected virtual void HandleDefineWorkArea(ReadOnlySpan<int> parameters)
    {
        if (parameters.Length == 0)
        {
            WorkAreas.Clear();
            return;
        }

        if (parameters.Length < 4) return;

        var row1 = Math.Max(0, parameters[0] - 1);
        var col1 = Math.Max(0, parameters[1] - 1);
        var row2 = Math.Max(0, parameters[2] - 1);
        var col2 = Math.Max(0, parameters[3] - 1);

        if (row2 < row1 || col2 < col1) return;

        // DefineWorkArea expects (x1, y1, x2, y2) where x=column, y=row
        WorkAreas.DefineWorkArea(col1, row1, col2, row2);
    }

    /// <summary>
    /// Reached by CSI n followed by the less-than sign - which is NOT NDVIDEO. Counted as unrecognised.
    /// </summary>
    /// <remarks>
    /// <para><b>What the manual says, and why this does nothing (docs/BUGS.md B36)</b></para>
    /// ND-12054-1 section 2.8 and section 5.59 give NDVIDEO as CSI n DEL (hex 7F), not CSI n
    /// followed by the less-than sign (hex 3C), and it is "Alpha video on/off": 0 turns the alpha (text) picture
    /// on, 1 turns it off. It is not a switch between an alpha and a graphics MODE, which is what
    /// the old empty cases here claimed. Building it needs two things that do not exist yet: the
    /// shared parser has to take DEL as a final byte inside a TDV CSI sequence, and the renderer
    /// has to be able to hide the text plane. Until then this reports the less-than form as unknown
    /// instead of pretending to handle it.
    /// </remarks>
    /// <param name="parameters">The sequence's parameters.</param>
    protected virtual void HandleVideoToggle(ReadOnlySpan<int> parameters)
    {
        CountUnrecognisedSequence(parameters.Length == 0
            ? "CSI <"
            : "CSI " + parameters[0] + " <");
    }


    /// <summary>
    /// Handles escape sequences with intermediates (ESC # for double-width, ESC ( for character sets)
    /// </summary>
    protected override void HandleEscapeWithIntermediates(char final, ReadOnlySpan<byte> intermediates)
    {
        // ESC # (DECDHL/DECDWL/DECSWL) falls through to the base, which owns it for every
        // terminal now rather than only the TDV models.
        if (intermediates.Length == 1 && intermediates[0] == (byte)'#')
        {
            base.HandleEscapeWithIntermediates(final, intermediates);
            return;
        }

        // Handle TDV character set switching: ESC ( 0-9
        // This designates character sets to G0 (the primary character set)
        if (intermediates.Length == 1 && intermediates[0] == (byte)'(')
        {
            if (final >= '0' && final <= '9')
            {
                var setNumber = final - '0';
                var characterSetType = (TDVCharacterSets.TDVCharacterSetType)setNumber;
                SetCharacterSet(0, characterSetType); // Designate to G0

                if (ApplicationLogger.IsEnabled(LogCategory.General, LogLevel.Info))
                {
                    var logMsg = $"[TDV Emulator] Character set switched: ESC({final} -> G0={characterSetType}";
                    System.Diagnostics.Debug.WriteLine(logMsg);
                    ApplicationLogger.Log(logMsg);
                }
                return;
            }
        }

        // Handle ESC ) 0-9 for G1 character set
        if (intermediates.Length == 1 && intermediates[0] == (byte)')')
        {
            if (final >= '0' && final <= '9')
            {
                var setNumber = final - '0';
                var characterSetType = (TDVCharacterSets.TDVCharacterSetType)setNumber;
                SetCharacterSet(1, characterSetType); // Designate to G1

                if (ApplicationLogger.IsEnabled(LogCategory.General, LogLevel.Info))
                {
                    var logMsg = $"[TDV Emulator] Character set switched: ESC){final} -> G1={characterSetType}";
                    System.Diagnostics.Debug.WriteLine(logMsg);
                    ApplicationLogger.Log(logMsg);
                }
                return;
            }
        }

        base.HandleEscapeWithIntermediates(final, intermediates);
    }

    /// <summary>
    /// Formats intermediate bytes as "0xNN,0xNN" for a log line. Diagnostics only —
    /// call it INSIDE an <see cref="ApplicationLogger.IsEnabled"/> guard, never before one.
    /// Written as a plain loop because the project forbids LINQ.
    /// </summary>
    private static string FormatIntermediates(ReadOnlySpan<byte> intermediates)
    {
        if (intermediates.Length == 0)
        {
            return string.Empty;
        }

        // At most MaxIntermediates (2) entries, so a small StringBuilder is plenty.
        var sb = new StringBuilder(intermediates.Length * 5);
        for (int i = 0; i < intermediates.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }
            sb.Append("0x").Append(intermediates[i].ToString("X2"));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Handles escape sequences (2-character ESC sequences)
    /// </summary>
    protected override void HandleEscapeSequence(EscapeSequenceParser parser)
    {
        var final = (char)parser.FinalByte;
        var intermediates = parser.Intermediates;

        // GUARD BEFORE BUILDING. This runs on EVERY escape sequence, i.e. squarely in the
        // receive hot path. It used to build the message unconditionally — a ToArray(), a
        // LINQ Select with a closure, a string.Join and two interpolations per ESC, even
        // with logging switched off. ApplicationLogger's own contract requires IsEnabled
        // to be checked before the message is composed.
        if (ApplicationLogger.IsEnabled(LogCategory.General, LogLevel.Info))
        {
            var logMsg = $"[TDV Emulator] HandleEscapeSequence called: final='{final}' (0x{(int)final:X2}), intermediates=[{FormatIntermediates(intermediates)}]";
            System.Diagnostics.Debug.WriteLine(logMsg);
            ApplicationLogger.Log(logMsg);
        }

        // Handle ESC Z (Terminal Identification)
        if (intermediates.Length == 0 && final == 'Z')
        {
            var response = HandleTerminalIdentification();

            if (ApplicationLogger.IsEnabled(LogCategory.General, LogLevel.Info))
            {
                var logMsg2 = "[TDV Emulator] ESC Z (Terminal Identification) query detected";
                System.Diagnostics.Debug.WriteLine(logMsg2);
                ApplicationLogger.Log(logMsg2);

                var logMsg3 = $"[TDV Emulator] Terminal ID response: {BitConverter.ToString(Encoding.UTF8.GetBytes(response))} ({response})";
                System.Diagnostics.Debug.WriteLine(logMsg3);
                ApplicationLogger.Log(logMsg3);
            }

            if (response.Length > 0) SendResponse(response); // empty: the model sends nothing for ESC Z (the TDV 2200)
            return;
        }

        // Handle ESC Q - leave 2115 compatibility mode. Shared by every TDV model because
        // 2115 mode behaves identically on all of them; TDV2215 additionally turns on
        // extended mode, which it does in its own override before delegating here.
        if (intermediates.Length == 0 && final == 'Q')
        {
            Handle2115CompatibilityMode(false);
            return;
        }

        // Handle SS2/SS3 - these are handled by derived classes
        // Call base class for other ESC sequences (including RIS)
        base.HandleEscapeSequence(parser);
    }

    // ESC # (DECDHL/DECDWL/DECSWL) is handled by TerminalEmulatorBase.HandleLineSize now.
    // HandleDoubleWidthHeight, SetLineHeight and SetLineWidth used to live here, which meant
    // only the TDV models honoured the DEC line-size sequences even though nothing about them
    // is TDV-specific - the old implementation cited the VT220 spec in its own comment.

    /// <summary>
    /// TDV terminals use bitmap fonts - NO Unicode mapping.
    /// Character code goes directly to buffer, fontNum selects glyph set.
    /// </summary>
    protected override uint ApplyCharacterSetMapping(uint codepoint, byte characterSet)
    {
        // TDV uses bitmap fonts with fontNum-based glyph selection
        // No Unicode/ISO646 mapping - pass through unchanged
        return codepoint;
    }

    /// <summary>
    /// Handles smooth scrolling when enabled
    /// </summary>
    protected override void ScrollUp()
    {
        if (SmoothScrollMode)
        {
            // For smooth scrolling, we need to trigger a gradual animation
            // This is handled by the renderer, which will animate the scroll
            // For now, we just mark that a smooth scroll is needed
            TriggerSmoothScroll(true);
        }

        base.ScrollUp();
    }

    /// <summary>
    /// Handles smooth scrolling when enabled
    /// </summary>
    protected override void ScrollDown()
    {
        if (SmoothScrollMode)
        {
            // For smooth scrolling, we need to trigger a gradual animation
            // This is handled by the renderer, which will animate the scroll
            // For now, we just mark that a smooth scroll is needed
            TriggerSmoothScroll(false);
        }

        base.ScrollDown();
    }

    /// <summary>
    /// Triggers smooth scroll animation (to be handled by renderer)
    /// </summary>
    protected virtual void TriggerSmoothScroll(bool scrollUp)
    {
        // This would typically raise an event that the renderer listens to
        // For now, we just invalidate the display
        OnInvalidated();
    }

    /// <summary>
    /// Checks if cursor is within current work area
    /// </summary>
    protected virtual bool IsCursorInWorkArea()
    {
        var (left, top, right, bottom) = WorkAreas.GetCurrentWorkArea();
        return Cursor.Column >= left && Cursor.Column <= right &&
               Cursor.Row >= top && Cursor.Row <= bottom;
    }

    /// <summary>
    /// Handles PUSH key programming
    /// </summary>
    public virtual void ProgramPushKey(int keyNumber, string sequence)
    {
        PushKeys.ProgramKey(keyNumber, sequence);
    }

    /// <summary>
    /// Executes PUSH key sequence
    /// </summary>
    public virtual void ExecutePushKey(int keyNumber)
    {
        var sequence = PushKeys.GetKeySequence(keyNumber);
        if (!string.IsNullOrEmpty(sequence))
        {
            var data = Encoding.UTF8.GetBytes(sequence);
            ProcessData(data);
        }
    }

    /// <summary>
    /// Sets one message lamp, the way NDSLED, NDBLED and NDCLED do.
    /// </summary>
    /// <param name="lamp">
    /// The lamp: 1 EXPAND, 2 APPEND, 3 BUSY, 4 MESSAGE, or 0 for all of them.
    /// </param>
    /// <param name="state">
    /// Off, lit or blinking.
    /// </param>
    /// <remarks>
    /// The old signature took a TDVMessageLEDType of Clear, Set or Blink and a bool, which named
    /// the three OPERATIONS as if they were the lamps. ND-1200 section 5.52 has four lamps.
    /// </remarks>
    public virtual void SetMessageLamp(int lamp, TDVMessageLampState state)
    {
        switch (state)
        {
            case TDVMessageLampState.Lit:
                MessageLEDs.Light(lamp);
                break;

            case TDVMessageLampState.Blinking:
                MessageLEDs.Blink(lamp);
                break;

            default:
                MessageLEDs.ClearLamp(lamp);
                break;
        }
    }

    /// <summary>
    /// Gets current character set
    /// </summary>
    public virtual byte GetCurrentCharacterSet()
    {
        return _invokedCharacterSet;
    }

    /// <summary>
    /// Sets character set designation (G0-G3)
    /// </summary>
    public virtual void SetCharacterSet(byte setIndex, TDVCharacterSets.TDVCharacterSetType setType)
    {
        switch (setIndex)
        {
            case 0:
                _g0CharacterSet = setType;
                break;
            case 1:
                _g1CharacterSet = setType;
                break;
            case 2:
                _g2CharacterSet = setType;
                break;
            case 3:
                _g3CharacterSet = setType;
                break;
        }
    }

    /// <summary>
    /// Invokes a character set (locking shift)
    /// </summary>
    public virtual void InvokeCharacterSet(byte setIndex)
    {
        if (setIndex >= 0 && setIndex <= 3)
        {
            _invokedCharacterSet = setIndex;
        }
    }

    /// <summary>
    /// Gets the currently active character set type
    /// </summary>
    public virtual TDVCharacterSets.TDVCharacterSetType GetActiveCharacterSetType()
    {
        return _invokedCharacterSet switch
        {
            0 => _g0CharacterSet,
            1 => _g1CharacterSet,
            2 => _g2CharacterSet,
            3 => _g3CharacterSet,
            _ => TDVCharacterSets.TDVCharacterSetType.GraphicsI
        };
    }

    /// <summary>
    /// Gets the G0 character set type
    /// </summary>
    public TDVCharacterSets.TDVCharacterSetType GetG0CharacterSet() => _g0CharacterSet;

    /// <summary>
    /// Gets the G1 character set type
    /// </summary>
    public TDVCharacterSets.TDVCharacterSetType GetG1CharacterSet() => _g1CharacterSet;

    /// <summary>
    /// Gets the G2 character set type
    /// </summary>
    public TDVCharacterSets.TDVCharacterSetType GetG2CharacterSet() => _g2CharacterSet;

    /// <summary>
    /// Gets the G3 character set type
    /// </summary>
    public TDVCharacterSets.TDVCharacterSetType GetG3CharacterSet() => _g3CharacterSet;

    #region Helper Methods (Shared across TDV models)

    /// <summary>
    /// Erase current line from cursor to end
    /// </summary>
    public void EraseCurrentLine()
    {
        var currentLine = Cursor.Row;
        var currentCol = Cursor.Column;

        // Erase from cursor to end of line
        for (int col = currentCol; col < Width; col++)
        {
            var cell = Buffer.GetCell(currentLine, col);
            cell.Codepoint = ' ';
            cell.CharacterSet = 0;  // no ROM address left behind (TdvCharacterGenerator)
            cell.Attributes = CharacterAttributes.None;
            Buffer.SetCell(currentLine, col, cell);
        }
        OnInvalidated();
    }

    /// <summary>
    /// Erase entire page/screen
    /// </summary>
    public void ErasePage()
    {
        // Clear entire buffer
        Buffer.Clear();
        OnInvalidated();
    }

    /// <summary>
    /// Roll up (scroll up/page up)
    /// </summary>
    public void RollUp()
    {
        // Scroll up one line
        Buffer.ScrollUp();
        OnInvalidated();
    }

    /// <summary>
    /// Roll down (scroll down/page down)
    /// </summary>
    public void RollDown()
    {
        // Scroll down one line
        Buffer.ScrollDown(0, Height - 1);
        OnInvalidated();
    }

    /// <summary>
    /// Move cursor to start of current line
    /// </summary>
    public void CursorToStartOfLine()
    {
        Cursor.Column = 0;
    }

    /// <summary>
    /// Move cursor to home position (0,0)
    /// </summary>
    public void CursorHome()
    {
        Cursor.Row = 0;
        Cursor.Column = 0;
    }

    #endregion

    /// <summary>
    /// Routes host data through the TDV-specific input path.
    /// </summary>
    /// <param name="data">
    /// Bytes received from the host.
    /// </param>
    /// <remarks>
    /// <para>
    /// CRITICAL: without this override, <see cref="TerminalEmulatorBase.ProcessData"/> feeds the
    /// escape-sequence parser directly and the entire TDV input pipeline
    /// (TDVInputProcessor - ISO 646 variant selection, SS2/SS3 single shifts, DLE cursor
    /// addressing, 2115 control codes) is never reached on the live network path.
    /// TerminalSession calls ProcessData, not ProcessInput, so all of that TDV-specific
    /// handling was effectively dead code for real sessions.
    /// </para>
    /// <para>
    /// This surfaced as the TDV-native (SINTRAN terminal type 53) DLE cursor-addressing bug:
    /// <c>DLE row col</c> was dropped and its two coordinate bytes were painted on screen as
    /// high-bit garbage.
    /// </para>
    /// <para>
    /// ProcessInput raises Invalidated itself, so this does not need to.
    /// </para>
    /// </remarks>
    public override void ProcessData(ReadOnlySpan<byte> data)
    {
        ProcessInput(data);
    }

    /// <summary>
    /// Processes input data with TDV-specific handling
    /// Note: Derived classes should override this to use component-based input processors
    /// </summary>
    // ConsumeGraphicsByte used to be declared here. It moved up to TerminalEmulatorBase when the
    // Tektronix 4014 became a terminal in its own right: two families with graphics means the hook
    // cannot belong to one of them. A 1200 or a 2215 still inherits the "no graphics" default and
    // goes on treating every byte as text.

    /// <summary>
    /// Keeps host bytes that arrive while a light pen hit is awaited; only the TDV 2200 has one.
    /// </summary>
    /// <param name="data">
    /// The bytes not yet read.
    /// </param>
    internal virtual void HoldWhileLightPenWaits(ReadOnlySpan<byte> data)
    {
    }

    public override void ProcessInput(ReadOnlySpan<byte> data)
    {
        // This class overrides ProcessData to come straight here, so the base never gets a chance
        // to set this — a TDV line has to be told here that 0xA0+ is data, not a UTF-8 lead byte.
        ApplyTransportEncodingToParser();

        // Batched for the same reason the base class batches (see below): one read from the host carries many
        // sequences, and a TDV host repainting a form sends a LOT of them - the 2200 alone raises
        // Invalidated from ten places. Without this, each one copied the whole screen and posted
        // its own repaint. See TerminalEmulatorBase.BeginBatch.
        BeginBatch();
        try
        {
            InputProcessor.ProcessInput(data);
            OnInvalidated();
        }
        finally
        {
            EndBatch();
        }
    }

    #region Query/Response Support

    /// <summary>
    /// Handles device attributes query (Primary DA)
    /// </summary>
    protected virtual string HandleDeviceAttributesQuery()
    {
        // Return VT100 compatible response
        return "\x1b[?1;2c";
    }

    /// <summary>
    /// Handles secondary device attributes query
    /// </summary>
    protected virtual string HandleSecondaryDeviceAttributesQuery()
    {
        // A secondary DA reply is marked with '>' ('?' marks the PRIMARY reply). Every TDV class
        // overrides this with its own firmware id; this is only the default for a class that
        // does not. Fixed 8 October 2026 (BUGS.md B2): it said '?', which a host would take for
        // a primary reply.
        return "\x1b[>1;0;0c";
    }

    /// <summary>
    /// Handles cursor position report query
    /// </summary>
    protected virtual string HandleCursorPositionReport()
    {
        return $"\x1b[{Cursor.Row + 1};{Cursor.Column + 1}R";
    }

    /// <summary>
    /// Handles device status report query
    /// </summary>
    protected virtual string HandleDeviceStatusReport()
    {
        // Always return ready status
        return "\x1b[0n";
    }

    /// <summary>
    /// Handles terminal identification query
    /// </summary>
    protected virtual string HandleTerminalIdentification()
    {
        return "\x1b[?1;0c";
    }

    // HandleModeQuery and GetModeState used to sit here, answering DECRQM with a table of five
    // TDV mode numbers.
    //
    // BOTH ARE GONE, 11 September 2026, because no TDV manual has DECRQM and because every one of
    // those five numbers named a different switch in the manuals that do exist. The sequence
    // CSI ? Ps $ p appears nowhere in the TDV 2215 Functional Specifications - section 8.7's table
    // of accepted CSI sequences is complete and has no '$' intermediate at all - nor in the TDV
    // 2200/9 S delta list, nor in the ND Display Terminal 1200 specification. It reaches this
    // repository only through spec\DEC\xterm-ctlseqs.txt.
    //
    // What a TDV really answers, and what this program does NOT yet implement, is NDRQ:
    // ND-1200 section 5.48, "CSI Ps x" requesting and "CSI Ps ; n1 ; ... x" reporting, with report
    // type 2 giving all the mode switches as three bitmasks. It is on the plan.
    //
    // DECRQM still WORKS on a TDV here, because TerminalEmulatorBase answers it for every emulator
    // and nothing suppresses it. That is deliberate and it is OUR extension, not Tandberg's: the
    // numbers it answers about are DEC's own DECSET numbers and the values are DEC's DECRPM table -
    // 0 not recognised, 1 set, 2 reset. It is not a claim about what a real Tandberg would say.
    // See docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md.

    /// <summary>
    /// Whether 2115 compatible mode is active.
    /// </summary>
    /// <returns>
    /// The state kept by <see cref="CompatibilityHandler"/>.
    /// </returns>
    /// <remarks>
    /// The same move as <see cref="Handle2115CompatibilityMode"/>: three identical overrides became
    /// this one body on 4 December 2026.
    /// </remarks>
    protected virtual bool Get2115CompatibilityMode()
    {
        return CompatibilityHandler.Is2115CompatibilityMode;
    }

    // HandleWorkAreaQuery was deleted on 8 October 2026 (BUGS.md B2), like the two helpers named
    // below. Nothing called it. It answered with "CSI ? 1 ; l ; t ; r ; b $ y", a reply shape that
    // comes from the same uncited documents as DECRQM on a TDV - no TDV manual has a dollar
    // intermediate anywhere.

    // HandleLEDStatusQuery and HandleProtectedAreaQuery were deleted on 11 September 2026.
    //
    // Nothing called either of them. Both answered with a "CSI ? ... $ y" reply shape, which comes
    // from the same uncited documents that gave this program DECRQM on a TDV - no TDV manual has a
    // dollar intermediate anywhere. If a real lamp or protected-area report is ever needed, NDRQ is
    // the sequence a TDV actually has: see BuildTerminalParameterReport.

    // HandlePUSHKeyQuery was deleted on 8 October 2026 (BUGS.md B2), together with EncodeSequence,
    // which only it called. Nothing called the query, and it answered with the same
    // "CSI ? ... $ y" shape that no TDV manual has. If a PUSH-key report is ever needed, find
    // what a TDV really sends in the manuals before writing one.

    /// <summary>
    /// MC - Media Copy on a TDV, <c>CSI Ps i</c>.
    /// </summary>
    /// <remarks>
    /// TDV 2215 Functional Specifications, section 8.7 (MC) and 7.4; the same three values in
    /// ND-12054-1 (ND Display Terminal 1200) section 5.35, page 80:
    ///  - <c>0</c>, the default - hard copy, the screen to the printer (7.4.1);
    ///  - <c>4</c> - stop relay printing; "accepted for termination of a relay command only";
    ///  - <c>5</c> - start relay printing: data from the line goes to the printer, not the screen
    ///    (7.4.2).
    /// "Parameters other than 0, 5 and default will cause the command to be ignored." The manuals
    /// have no <c>CSI ? Ps i</c> forms (those are DEC's autoprint and line print), so on a TDV they
    /// are ignored. The 1200's own LOG mode, <c>CSI > 4 i</c> and <c>CSI > 5 i</c>, is in
    /// TDV1200Emulator.
    /// </remarks>
    /// <param name="privateMarker">
    /// The marker byte, or zero.
    /// </param>
    /// <param name="parameter">
    /// The MC parameter.
    /// </param>
    protected override void HandleMediaCopy(byte privateMarker, int parameter)
    {
        // Printer Mode LOG ignores every CSI i, print screen and the relay among them: TDV 2200/9 S
        // U93 3BAC and TDV 2215 358E return when 5F28 = 2. PrinterModeSwitch is 0 on the 1200.
        if (PrinterModeSwitch == 2) return;

        if (privateMarker != 0)
        {
            return;
        }

        if (parameter == 0 || parameter == 4 || parameter == 5)
        {
            base.HandleMediaCopy(0, parameter);
        }
    }

    /// <summary>
    /// Processes query sequences and sends responses
    /// </summary>
    protected override void HandleCsiSequence(EscapeSequenceParser parser)
    {
        var final = (char)parser.FinalByte;
        var parameters = parser.Parameters;
        var privateMarker = parser.PrivateMarker;

        // Handle query sequences first
        if (HandleQuerySequence(final, parameters, privateMarker, parser))
        {
            return;
        }

        // Handle ND-specific sequences
        if (HandleNDSpecificSequence(final, parameters, privateMarker))
        {
            return;
        }

        // Fall back to base class handling
        base.HandleCsiSequence(parser);
    }

    /// <summary>
    /// Handles query sequences
    /// </summary>
    protected virtual bool HandleQuerySequence(char final, ReadOnlySpan<int> parameters, byte privateMarker, EscapeSequenceParser parser)
    {
        // REMOVED VERBOSE LOGGING - only log actual query/response exchanges below

        switch (final)
        {
            case 'c': // Device Attributes
                if (privateMarker == 0)
                {
                    // Primary DA
                    var response = HandleDeviceAttributesQuery();
                    SendResponse(response);
                    return true;
                }
                else if (privateMarker == (byte)'>')
                {
                    // Secondary DA
                    var response = HandleSecondaryDeviceAttributesQuery();
                    SendResponse(response);
                    return true;
                }
                break;

            case 'n': // Device Status Report
                if (parameters.Length > 0 && parameters[0] == 6)
                {
                    // Cursor Position Report
                    var response = HandleCursorPositionReport();
                    SendResponse(response);
                    return true;
                }
                else if (parameters.Length > 0 && parameters[0] == 5)
                {
                    // Device Status Report
                    var response = HandleDeviceStatusReport();
                    SendResponse(response);
                    return true;
                }
                break;

            // DECRQM used to be claimed here, with a table of TDV mode numbers that were all wrong.
            // It is NOT claimed any more: TerminalEmulatorBase answers CSI ? Ps $ p for every
            // emulator, using DEC's own mode numbers and DEC's DECRPM values, and that is a better
            // answer than an invented one. Nothing in any TDV manual describes the sequence.
            //
            // NDRQ is what a TDV really answers, and it is claimed here.
            case 'x':
                // No private marker and no intermediate. The '$' form of 'x' is DECFRA, the VT420
                // rectangle fill, which TerminalEmulatorBase owns - hence both guards.
                if (privateMarker == 0 && parser.Intermediates.Length == 0)
                {
                    int reportType = parameters.Length > 0 ? parameters[0] : 1;
                    SendResponse(BuildTerminalParameterReport(reportType));
                    return true;
                }
                break;
        }

        // REMOVED VERBOSE LOGGING - only log when we actually find and process a query
        return false;
    }

    /// <summary>
    /// Builds the NDRQ reply for one report type.
    /// </summary>
    /// <param name="reportType">
    /// The report type the host asked for, from the first parameter of <c>CSI Ps x</c>.
    /// </param>
    /// <returns>
    /// The reply byte string, always ending in <c>x</c>.
    /// </returns>
    /// <remarks>
    /// <para><b>NDRQ - Request and Report Terminal Parameters</b></para>
    /// ND Display Terminal 1200 Functional Specifications section 5.48. The host sends
    /// <c>CSI Ps x</c> and the terminal answers <c>CSI Ps ; n1 ; ... ; nn x</c>. The default
    /// report type is 1.
    ///
    /// <para><b>This is the report a TDV actually has</b></para>
    /// Until 11 September 2026 this program answered DECRQM on a TDV instead, with five mode
    /// numbers that each named a different switch in the manuals. DECRQM appears in no TDV manual
    /// at all. NDRQ is the sequence the ND documentation describes, and this is it.
    ///
    /// <para><b>NDRQ and DEC's DECREQTPARM are the SAME sequence shape - watch for this</b></para>
    /// DEC's Request Terminal Parameters is also <c>CSI Ps x</c> with no intermediate, answering
    /// <c>CSI Ps ; ... x</c>. The two are told apart by nothing at all on the wire; only the
    /// terminal's identity decides. This program does not implement DECREQTPARM anywhere, so
    /// claiming the final byte on TDV models takes nothing away - but if DECREQTPARM is ever built
    /// for the VT emulators, the two must stay on their own sides of the family and NOT be folded
    /// into one handler. Their parameters mean completely different things.
    ///
    /// The <c>$</c> form of the same final is DECFRA, the VT420 rectangle fill, which
    /// <see cref="TerminalEmulatorBase"/> owns. That is why the caller checks for no intermediate
    /// as well as no private marker.
    ///
    /// <para><b>Report 0 means "requested report type not available", and it is used honestly</b></para>
    /// The manual defines report 0 for exactly that, so it is the right answer for a type this
    /// program cannot fill rather than a shrug.
    /// <para>
    /// Type 1, the emulator level, wants three digits in the range 050 to 100 and NOTHING held here
    /// says what our models should claim. Inventing a number would put a made-up identity on the
    /// wire, which is the fault this whole piece of work exists to undo. It answers 0 until that is
    /// decided.
    /// </para>
    /// <para>
    /// Type 3, the convenience options, reports cursor type, cursor blink, key rollover, margin
    /// bell, caps lock at power on, shift lock key action and menu language. This program models
    /// none of them as terminal state, so every bit would be a guess. It answers 0.
    /// </para>
    /// <para>
    /// Type 4, the graphic switches, the MANUAL itself leaves as "to be defined later". So 0 is not
    /// a gap here - it is the correct and complete answer.
    /// </para>
    /// </remarks>
    protected virtual string BuildTerminalParameterReport(int reportType)
    {
        switch (reportType)
        {
            case 1:
                return "\x1b[1;" + EmulatorLevel().ToString("D3") + "x";

            case 2:
                return "\x1b[2;" + IsoModeBits() + ";" + DecCompatibleModeBits() + ";"
                     + NdPrivateModeBits() + "x";

            case 5:
                return "\x1b[5;" + ErrorConditionBits() + "x";

            case 6:
                return "\x1b[6;" + AuxiliaryDeviceBits() + "x";

            default:
                // 0 is "requested report type not available" - section 5.48. Types 3 and 4 land
                // here, each for a reason given above, and so does any number that is not a report
                // type at all.
                return "\x1b[0x";
        }
    }

    /// <summary>
    /// Report 1: the emulator level, three digits in the range 050 to 100.
    /// </summary>
    /// <returns>
    /// The level this model claims.
    /// </returns>
    /// <remarks>
    /// <para><b>93 is RONNY'S CALL, 11 September 2026, and the reasoning is NOT a measurement</b></para>
    /// ND Display Terminal 1200 Functional Specifications section 5.48 says report type 1 carries
    /// "emulator type (3 digits in the range 050 - 100)" and says nothing whatever about which
    /// number belongs to which machine. Nothing else held here does either.
    ///
    /// What is known is that every D100 session in this repository tells SINTRAN
    /// <c>set-term-type,,93</c>, and 93 sits inside that range. **Whether SINTRAN's terminal-type
    /// number and the ND emulator level are the same registry is NOT established** - they may be
    /// two different numbering schemes that happen to overlap. Ronny weighed that and chose 93 over
    /// answering "not available", which is what this did until he decided.
    ///
    /// So: a considered choice, not a fact. If a real ND terminal is ever asked <c>CSI 1 x</c> and
    /// answers something else, that answer wins and this changes - it is one number in one method.
    ///
    /// <para><b>All three models claim the same level, for now</b></para>
    /// The TDV1200, TDV2215 and TDV2200 are different machines and a real one would presumably
    /// answer differently. Nothing here says how, so one number is claimed rather than three
    /// invented. Override this in a model class the moment a real figure turns up for it.
    /// </remarks>
    protected virtual int EmulatorLevel()
    {
        return 93;
    }

    /// <summary>
    /// Report 2 parameter 1: the ISO modes.
    /// </summary>
    /// <returns>
    /// The bitmask.
    /// </returns>
    /// <remarks>
    /// Bit order from ND-1200 section 5.48: 0 keyboard action, 1 insert/replace, 2 vertical
    /// editing, 3 horizontal editing, 4 send/receive, 5 line feed - new line, 6 SGR combination.
    /// Bit 7 is unused.
    ///
    /// Only the modes this program actually keeps are reported set. One it does not model reads as
    /// 0, which is what the bit means anyway - reset.
    /// </remarks>
    protected virtual int IsoModeBits()
    {
        int bits = 0;
        if (InsertMode) { bits |= 1 << 1; }             // IRM
        if (VerticalEditingPreceding) { bits |= 1 << 2; } // VEM: SET is PRECEDING
        if (NewLineMode) { bits |= 1 << 5; }            // LNM
        return bits;
    }

    /// <summary>
    /// Report 2 parameter 2: the DEC-compatible modes.
    /// </summary>
    /// <returns>
    /// The bitmask.
    /// </returns>
    /// <remarks>
    /// Bit order from section 5.48: 0 cursor key, 1 smooth scroll, 2 screen background, 3 origin,
    /// 4 autowrap, 5 and 6 auto repeat, 7 unused. These are DEC modes and this program keeps every
    /// one of them, so this parameter is complete.
    ///
    /// Bit 2 is "screen background mode", whose RESET is NEGATIVE and SET is POSITIVE in the
    /// manual table - the same switch DEC calls DECSCNM, reverse video.
    /// </remarks>
    protected virtual int DecCompatibleModeBits()
    {
        int bits = 0;
        if (ApplicationCursorKeys) { bits |= 1 << 0; }   // DECCKM
        if (SmoothScrollMode) { bits |= 1 << 1; }        // DECSCLM
        if (ReverseVideoMode) { bits |= 1 << 2; }        // DECSCNM
        if (OriginMode) { bits |= 1 << 3; }              // DECOM
        if (AutoWrapMode) { bits |= 1 << 4; }            // DECAWM
        return bits;
    }

    /// <summary>
    /// Report 2 parameter 3: the ND private modes.
    /// </summary>
    /// <returns>
    /// The bitmask.
    /// </returns>
    /// <remarks>
    /// Bit order from section 5.48: 0 beginning of line wrap, 1 roll/page, 2 key klick, 3 PUSH-key
    /// label, 4 PROGRAM-key label, 5 and 6 decimal separator, 7 numeric pad.
    ///
    /// ALL EIGHT are modelled now, which they were not until 11 September 2026 - it started as two,
    /// beginning of line wrap and the numeric pad switch, with the other six answering 0 whatever
    /// the terminal had been told. A report that always says the same thing is worse than no
    /// report, because a host cannot tell the difference between "reset" and "not implemented".
    ///
    /// Every one of the six is held as state and set by its own sequence; none of them changes
    /// what the screen or the keyboard does yet, and the remarks on each property say so.
    /// </remarks>
    protected virtual int NdPrivateModeBits()
    {
        int bits = 0;
        if (ReverseWrapMode) { bits |= 1 << 0; }          // NDBLWM
        if (PageMode) { bits |= 1 << 1; }                 // roll/page
        if (KeyClickEnabled) { bits |= 1 << 2; }          // key klick
        if (PushKeyLabelsHidden) { bits |= 1 << 3; }      // PUSH-key label
        if (ProgramKeyLabelsHidden) { bits |= 1 << 4; }   // PROGRAM-key label

        // Bits 5 and 6 are "Decimal separator mode, 1" and "Decimal separator mode, 2" - two bits
        // for a three-position switch, so the position goes in as a number: 0 PERIOD, 1 COMMA,
        // 2 SEQUENCE. Both readings of the manual's two bit names give the same answer for all
        // three positions, so there is nothing guessed here.
        bits |= ((int)DecimalSeparatorMode & 0x03) << 5;

        if (NumericPadFunctionMode) { bits |= 1 << 7; }   // numeric pad in Function mode
        return bits;
    }

    /// <summary>
    /// Report 5 parameter 1: the error conditions.
    /// </summary>
    /// <returns>
    /// The bitmask.
    /// </returns>
    /// <remarks>
    /// Bit order from section 5.48: 0 framing error, 1 parity error, 2 line buffer overflow,
    /// 6 cursor addressing error, 7 CSI parameter error. Bits 3, 4 and 5 are unused.
    ///
    /// Zero for now, and deliberately. These are conditions a terminal LATCHES and clears when it
    /// reports them, and this program keeps no such latches - the serial framing and parity errors
    /// it does see are raised as events by the connection rather than held on the emulator. Wiring
    /// them through is real work and is not done here. 0 says "nothing latched", which is honest
    /// rather than a guess.
    /// </remarks>
    protected virtual int ErrorConditionBits()
    {
        return 0;
    }

    /// <summary>
    /// Report 6 parameter 1: the auxiliary devices fitted.
    /// </summary>
    /// <returns>
    /// The bitmask.
    /// </returns>
    /// <remarks>
    /// Bit order from section 5.48: 0 magnetic card reader, 1 graphics, 2 mouse, 3 printer
    /// connected. Bits 4 to 7 are unused.
    ///
    /// Graphics is set because it is unconditionally true of every emulator here - the vector and
    /// sixel decoders are offered every byte and nothing gates them, which is the reasoning behind
    /// the standing call that a TDV2200 reports GRAPHICS and TEKTRONIX unconditionally. Mouse is
    /// set because this program does deliver mouse input. No card reader is modelled, and printer
    /// support is designed but not built, so both read 0.
    /// </remarks>
    protected virtual int AuxiliaryDeviceBits()
    {
        int bits = 0;
        bits |= 1 << 1;   // graphics
        bits |= 1 << 2;   // mouse
        return bits;
    }

    /// <summary>
    /// Sends a response back to the host
    /// </summary>
    protected virtual void SendResponse(string response)
    {
        if (string.IsNullOrEmpty(response))
        {
            return;
        }

        // Kept for observers - tests, the capability checker and the protocol tooling all watch
        // this. It is now a notification, NOT the way the reply reaches the host.
        OnResponseReady?.Invoke(response);

        // The reply goes to the host down the SAME byte channel every other emulator uses.
        //
        // It used to have a channel of its own that TerminalSession encoded as UTF-8. That was
        // wrong in two ways. Any byte above 0x7F in a reply would have been encoded as two bytes
        // on the wire - latent rather than live, since no current TDV reply contains one, but a
        // reply is a byte string and nothing was stopping it. And having two ways for a terminal
        // to answer meant two near-identical send paths in the session, and a caller watching the
        // wrong one saw silence rather than an error.
        var bytes = new byte[response.Length];
        for (int i = 0; i < response.Length; i++)
        {
            // Char-to-byte, one for one: these strings are byte strings that happen to be typed
            // as string. Masking is deliberate - a reply must never grow or shrink in transit.
            bytes[i] = (byte)(response[i] & 0xFF);
        }

        SendResponse(bytes);
    }

    /// <summary>
    /// Raised when a response has been produced. This is an OBSERVATION point - the reply is sent
    /// to the host through <see cref="TerminalEmulatorBase.DataToSend"/> like every other
    /// emulator's. Subscribing here does not put anything on the wire.
    /// </summary>
    public event Action<string>? OnResponseReady;

    #endregion

    #region Character Set Variant

    /// <summary>
    /// Gets or sets the current character set variant as an integer.
    /// Each emulator maps this to their specific enum values.
    /// Default is 0 (typically International/US ASCII).
    /// </summary>
    public virtual int CharacterSetVariant
    {
        get => (int)Iso646Handler.CurrentISO646Variant;
        set => Iso646Handler.SetVariant((TDV2200ISO646Variant)value);
    }

    /// <summary>
    /// Gets the available character set variants with descriptions.
    /// Returns an array of (Value, Description) tuples where Value is the integer
    /// that can be assigned to CharacterSetVariant.
    /// </summary>
    public virtual (int Value, string Description)[] GetAvailableCharacterSetVariants()
    {
        return new (int, string)[]
        {
            ((int)TDV2200ISO646Variant.International, "International (US ASCII)"),
            ((int)TDV2200ISO646Variant.Norwegian, "Norwegian"),
            ((int)TDV2200ISO646Variant.Swedish, "Swedish"),
            ((int)TDV2200ISO646Variant.German, "German")
        };
    }

    /// <summary>
    /// Gets the ISO 646 language code for the current character set variant.
    /// Returns null for International/US ASCII (no conversion needed).
    /// Used by keyboard input handlers to convert national characters to wire bytes.
    /// </summary>
    public virtual string? GetISO646LanguageCode()
    {
        // One variant→language answer, shared with the ROM-position mapping.
        return TDVCharacterSets.GetLanguageCodeForVariant(Iso646Handler.CurrentISO646Variant);
    }

    #endregion
}
