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
/// TDV1200 emulator with full Norsk Data compatibility
/// Implements ISO 646/2022/6429 compliant base with 2115 compatibility mode
/// Uses composition to reuse TDV2200 functionality
/// </summary>
public class TDV1200Emulator : TDVEmulatorBase
{
    /// <inheritdoc/>
    public override TdvModels Model => TdvModels.Tdv1200;

    /// <summary>
    /// The TDV 1200's mode 62 has two positions only, RESET ATTRIBUTE and SET UNDERLINE
    /// (ND-12054-1 5.64); SGR is obeyed in both (BUGS.md B50, Ronny 4 December 2026).
    /// </summary>
    public override bool GraphicRenditionHasSgrPosition => false;

    /// <summary>
    /// RI on the first line does not roll the screen down in PAGE mode.
    /// </summary>
    /// <remarks>
    /// ND-12054-1 5.62 RI, ERROR HANDLING: "If the cursor is on the first line within the cursor
    /// boundary, the action taken depends on the 'Scroll/Page Mode' switch: If scroll mode is set,
    /// the work area or screen will scroll down. If page mode is set, the sequence is ignored, and
    /// a parameter error occurs." The parameter error is not latched (none is, yet). Only the TDV
    /// 1200's manual says this; the 2215 and 2200 are left as they were.
    /// </remarks>
    protected override void HandleReverseLineFeed()
    {
        if (PageMode && Cursor.Row == ScrollTop)
        {
            Cursor.ClearPendingWrap();
            return;
        }

        base.HandleReverseLineFeed();
    }

    /// <inheritdoc/>
    public override Profiles.TerminalProfile Profile => TdvProfile;

    /// <inheritdoc/>
    public override Input.TerminalModes GetActiveModes()
    {
        var modes = base.GetActiveModes();

        // The 1200 has no extended-mode flag of its own; outside 2115 compatibility it maps as
        // the plain TDV keyboard.
        if (Is2115CompatibilityMode) modes |= Input.TerminalModes.TDV2115Mode;

        return modes;
    }

    /// <summary>
    /// The TDV1200's identity. DA reply matches HandleDeviceAttributesQuery below.
    /// </summary>
    public static readonly Profiles.TerminalProfile TdvProfile =
        Profiles.TerminalProfile.ForTdv("TDV1200", "\x1b[?1;2c");

    // Component-based handlers (reusing TDV2200 functionality)

    /// <summary>
    /// Gets whether 2115 compatibility mode is active
    /// </summary>

    public TDV1200Emulator(int width = 80, int height = 24, int maxScrollback = 1500)
        : base(width, height, maxScrollback)
    {
        // Initialize character sets in base class
        _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
        _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
        _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;
        _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.Math;

        // Initialize component handlers (reusing TDV2200 functionality)

        // NDVIDEO ends in DEL (ND-12054-1 5.59). See HandleAlphaVideo.
        Parser.DelEndsControlSequence = true;
    }

    /// <summary>
    /// Whether NDVIDEO has turned the alpha (text) video off.
    /// </summary>
    /// <remarks>
    /// ND-12054-1 5.59, NDVIDEO - Alpha Video on/off: <c>CSI n DEL</c>, default 0, "0 Turn on alpha
    /// video, 1 Turn off alpha video". The text stays in memory and comes back with NDVIDEO 0;
    /// graphics are a separate picture and are not touched (the set-up switch "Graphics video
    /// status" governs those). The manual gives no power-on or RIS state for it (5.59's "DEFAULT:
    /// n=0" is the parameter's default); it starts on here, and RIS puts it on. Nor does it say
    /// whether the text cursor goes with the alpha video; here it does (it is drawn as part of the
    /// text picture). Both are readings, not stated facts (docs/BUGS.md B36).
    /// </remarks>
    public bool AlphaVideoOff { get; private set; }

    /// <inheritdoc/>
    protected override bool TextVideoOff => AlphaVideoOff;

    /// <summary>
    /// NDVIDEO, <c>CSI n DEL</c>: 0 (or no number) turns the alpha video on, 1 turns it off.
    /// </summary>
    /// <param name="parameters">
    /// The parameters as parsed.
    /// </param>
    /// <remarks>
    /// ND-12054-1 5.59 defines only 0 and 1. Any other number, or more than one, is not acted on
    /// and is counted as an unrecognised sequence.
    /// </remarks>
    private void HandleAlphaVideo(ReadOnlySpan<int> parameters)
    {
        int n = parameters.Length == 0 ? 0 : parameters[0];
        if (parameters.Length > 1 || (n != 0 && n != 1))
        {
            CountUnrecognisedSequence("CSI " + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + " DEL (NDVIDEO)");
            return;
        }

        AlphaVideoOff = n == 1;
        OnInvalidated();
    }

    /// <summary>
    /// Gets the maximum scrollback lines for TDV1200 (1500 lines)
    /// </summary>
    public override int MaxScrollback => 1500;

    public override void ResetToInitialState()
    {
        base.ResetToInitialState();

        // NDVIDEO: alpha video on after a reset. Not stated by ND-12054-1 (BUGS.md B36).
        AlphaVideoOff = false;

        // Reset component handlers (may be null during base constructor call)
        CompatibilityHandler?.Reset();
        CharacterSetManager?.Reset();
        Iso646Handler?.Reset();
        InputProcessor?.Reset();
    }

    /// <summary>
    /// MC 0: the screen to the printer, or only the work area when the Origin Mode switch is set.
    /// </summary>
    /// <remarks>
    /// ND-12054-1 5.35 (page 80): "The contents of the screen are transferred to the printer. If the
    /// 'Origin Mode' switch is set, only the work area is printed." The work area is the rectangle
    /// NDWA gives by its upper left (l1, c1) and lower right (l2, c2) corners, both inside it (5.41);
    /// with none defined it is the whole screen. Origin mode is private mode 6 (5.64).
    /// </remarks>
    protected override void PrintScreen()
    {
        if (!OriginMode)
        {
            base.PrintScreen();
            return;
        }

        var (left, top, right, bottom) = WorkAreas.GetCurrentWorkArea();
        PrintRows(top, bottom, left, right);
        if (PrintFormFeedMode) PrintSink?.FormFeed();
    }

    /// <summary>
    /// MC - Media Copy on the ND Display Terminal 1200: the TDV values (0, 4, 5), and the 1200's
    /// own LOG print mode.
    /// </summary>
    /// <remarks>
    /// ND-12054-1 section 5.35, page 81, "ND private parameters with intermediate character '>'":
    /// <c>CSI > 4 i</c> "Turn LOG print-mode off", <c>CSI > 5 i</c> "Turn LOG print-mode on". LOG
    /// mode is the print keys' LOG ON (ND-12045 "Print keys": "When you start writing on a new
    /// line on the screen, the previous line is sent to the printer"), which is what autoprint
    /// does, so it is autoprint here.
    /// </remarks>
    /// <param name="privateMarker">
    /// The marker byte, or zero.
    /// </param>
    /// <param name="parameter">
    /// The MC parameter.
    /// </param>
    protected override void HandleMediaCopy(byte privateMarker, int parameter)
    {
        if (privateMarker == (byte)'>')
        {
            if (parameter == 4) SetAutoPrintMode(false);
            else if (parameter == 5) SetAutoPrintMode(true);
            return;
        }

        base.HandleMediaCopy(privateMarker, parameter);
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

        // 2115 mode enable/disable (?40 and ?66) is handled once in TDVEmulatorBase, so
        // TDV1200 behaves exactly like TDV2215/TDV2200. It used to be duplicated here and
        // also routed CSI A/B/C/D/H/J/K through a stub that claimed to handle them and did
        // nothing, which silently swallowed all cursor movement and erase in 2115 mode.
        // 2115 mode does not change those sequences on any TDV model.

        // NDVIDEO, CSI n DEL (ND-12054-1 5.59). Only without a marker or an intermediate byte.
        if (parser.FinalByte == 0x7F)
        {
            if (parser.Intermediates.Length == 0 && privateMarker == 0)
            {
                HandleAlphaVideo(parameters);
            }
            else
            {
                CountUnrecognisedSequence("CSI with a marker or intermediate and DEL");
            }

            return;
        }

        // NDSSKL and SEE carry no intermediate byte; with one they are some other sequence, and
        // go on to the base class as before.
        if (parser.Intermediates.Length == 0 && HandleSoftKeyLevelOrEditingExtent(final, parameters, privateMarker))
        {
            return;
        }

        // The rectangle and work-area finals, shared with the other models (TDVEmulatorBase).
        // The 1200 decodes only the five every model decodes: ExtraRectangleFinals stays None.
        if (HandleRectangleSequence(final, parameters))
        {
            return;
        }

        // Fall back to base TDV handling
        base.HandleCsiSequence(parser);
    }

    /// <summary>
    /// The soft-key level NDSSKL last set. Not drawn yet: nothing on screen shows the soft-key
    /// labels by level (docs\BUGS.md B51).
    /// </summary>
    public Tdv1200SoftKeyLevel SoftKeyLevel { get; private set; } = Tdv1200SoftKeyLevel.Push;

    /// <summary>
    /// True when NDSSKL chose a level with its labels suppressed (parameters 4, 5 and 6).
    /// </summary>
    public bool SoftKeyLabelsSuppressed { get; private set; }

    /// <summary>
    /// The editing extent SEE last set: how much of the screen ICH and DCH shift.
    /// </summary>
    /// <remarks>
    /// Starts at <see cref="Tdv1200EditingExtent.Line"/>, which is what ICH and DCH did on this
    /// model before SEE was decoded. ND-12054-1 gives SEE a parameter DEFAULT of 0 (page) but
    /// does not say which extent the terminal has at power on (docs\BUGS.md B51).
    /// </remarks>
    public Tdv1200EditingExtent EditingExtent { get; private set; } = Tdv1200EditingExtent.Line;

    /// <summary>
    /// NDSSKL, CSI s w, and SEE, CSI s Q and CSI &gt; s Q.
    /// </summary>
    /// <param name="final">
    /// The final byte.
    /// </param>
    /// <param name="parameters">
    /// The parameters.
    /// </param>
    /// <param name="privateMarker">
    /// The private marker byte, or zero.
    /// </param>
    /// <returns>
    /// True when the sequence was one of the two, acted on or counted as a parameter error.
    /// </returns>
    /// <remarks>
    /// Parameter errors are counted, not latched; no error condition is latched anywhere yet
    /// (docs\BUGS.md B46).
    /// </remarks>
    private bool HandleSoftKeyLevelOrEditingExtent(char final, ReadOnlySpan<int> parameters, byte privateMarker)
    {
        // Missing and 0 both mean the default: ECMA-48 5.4.2, and the parser leaves an empty
        // parameter list for "CSI w".
        int value = parameters.Length > 0 ? parameters[0] : 0;

        if (final == 'w' && privateMarker == 0)
        {
            // ND-12054-1 5.55: DEFAULT 1. 1 PUSH, 2 PROGRAM, 3 TERMINAL; 4, 5 and 6 the same
            // three levels with their labels suppressed.
            int level = value == 0 ? 1 : value;
            if (level < 1 || level > 6)
            {
                CountUnrecognisedSequence("NDSSKL " + value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return true;
            }

            SoftKeyLevel = (Tdv1200SoftKeyLevel)(level > 3 ? level - 3 : level);
            SoftKeyLabelsSuppressed = level > 3;
            return true;
        }

        if (final == 'Q' && privateMarker == 0)
        {
            // ND-12054-1 5.65: DEFAULT 0. 0 the entire page, 1 the active line.
            Tdv1200EditingExtent? extent = value switch
            {
                0 => Tdv1200EditingExtent.Page,
                1 => Tdv1200EditingExtent.Line,
                _ => null,
            };
            return SetEditingExtent(extent, "SEE ", value);
        }

        if (final == 'Q' && privateMarker == (byte)'>')
        {
            // ND-12054-1 5.65, "ND private sequence with intermediate character '>'": DEFAULT 0,
            // and 0 is the only parameter - the part of the active line inside the work area.
            return SetEditingExtent(value == 0 ? Tdv1200EditingExtent.WorkAreaLine : null, "SEE > ", value);
        }

        return false;
    }

    /// <summary>
    /// Sets the editing extent, or counts a meaningless parameter and leaves it alone.
    /// </summary>
    /// <param name="extent">
    /// The new extent, or null when the parameter is meaningless.
    /// </param>
    /// <param name="shape">
    /// The start of the unhandled-sequence name.
    /// </param>
    /// <param name="value">
    /// The parameter.
    /// </param>
    /// <returns>
    /// Always true: the sequence was SEE.
    /// </returns>
    private bool SetEditingExtent(Tdv1200EditingExtent? extent, string shape, int value)
    {
        if (extent is { } chosen)
        {
            EditingExtent = chosen;
        }
        else
        {
            // 5.65: "Meaningless parameters are ignored, and an error condition occurs."
            CountUnrecognisedSequence(shape + value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return true;
    }

    /// <summary>
    /// ICH on the 1200: the shifted part is the one SEE chose.
    /// </summary>
    /// <param name="row">
    /// The cursor row.
    /// </param>
    /// <param name="col">
    /// The cursor column.
    /// </param>
    /// <param name="count">
    /// How many blanks to insert.
    /// </param>
    /// <remarks>
    /// ND-12054-1 5.30: "The extent of the shifted part depends on the setting of the 'Origin
    /// Mode' switch and the extent established by Select Editing Extent (SEE)." The Origin Mode
    /// part and the Horizontal Editing Mode switch (PRECEDING) are not done (docs\BUGS.md B51);
    /// shifting is FOLLOWING, away from the cursor towards the end.
    /// </remarks>
    protected override void ShiftCharactersRight(int row, int col, int count)
    {
        switch (EditingExtent)
        {
            case Tdv1200EditingExtent.Page:
                ShiftPage(row, col, count);
                return;

            case Tdv1200EditingExtent.WorkAreaLine:
                ShiftWorkAreaLine(row, col, count);
                return;

            default:
                base.ShiftCharactersRight(row, col, count);
                return;
        }
    }

    /// <summary>
    /// DCH on the 1200: the shifted part is the one SEE chose. See <see cref="ShiftCharactersRight"/>.
    /// </summary>
    /// <param name="row">
    /// The cursor row.
    /// </param>
    /// <param name="col">
    /// The cursor column.
    /// </param>
    /// <param name="count">
    /// How many characters to delete.
    /// </param>
    protected override void DeleteCharacters(int row, int col, int count)
    {
        switch (EditingExtent)
        {
            case Tdv1200EditingExtent.Page:
                ShiftPage(row, col, -count);
                return;

            case Tdv1200EditingExtent.WorkAreaLine:
                ShiftWorkAreaLine(row, col, -count);
                return;

            default:
                base.DeleteCharacters(row, col, count);
                return;
        }
    }

    /// <summary>
    /// Shifts every cell from the cursor to the end of the screen, read as one run that continues
    /// from the end of each line to the start of the next.
    /// </summary>
    /// <param name="row">
    /// The cursor row.
    /// </param>
    /// <param name="col">
    /// The cursor column.
    /// </param>
    /// <param name="by">
    /// Positive to insert that many blanks at the cursor, negative to delete that many cells.
    /// </param>
    /// <remarks>
    /// The cells are moved in place, one at a time, in the direction that never reads a cell
    /// already written - no copy of the screen is made.
    /// </remarks>
    private void ShiftPage(int row, int col, int by)
    {
        int width = Width;
        int start = (row * width) + col;
        int end = Width * Height; // one past the last cell
        ShiftRun(start, end, by, width);
    }

    /// <summary>
    /// Shifts the part of the cursor's line inside the work area. Nothing moves when the cursor
    /// is outside the work area (ND-12054-1 5.65, '&gt;' 0).
    /// </summary>
    /// <param name="row">
    /// The cursor row.
    /// </param>
    /// <param name="col">
    /// The cursor column.
    /// </param>
    /// <param name="by">
    /// Positive to insert, negative to delete.
    /// </param>
    private void ShiftWorkAreaLine(int row, int col, int by)
    {
        if (!WorkAreas.IsInWorkArea(row, col))
        {
            return;
        }

        var (_, _, right, _) = WorkAreas.GetCurrentWorkArea();
        int width = Width;
        // TDVWorkAreas treats its boundary columns as outside the work area (IsInWorkArea), so the
        // run ends before the right boundary column, the same rule the cursor test above used.
        ShiftRun((row * width) + col, (row * width) + right, by, width);
    }

    /// <summary>
    /// Moves the cells of the run [start, end) by <paramref name="by"/> places and blanks the
    /// cells that open up. Positions are row * width + column.
    /// </summary>
    /// <param name="start">
    /// The first cell of the run.
    /// </param>
    /// <param name="end">
    /// One past the last cell of the run.
    /// </param>
    /// <param name="by">
    /// Positive moves towards the end (insert), negative towards the start (delete).
    /// </param>
    /// <param name="width">
    /// The screen width.
    /// </param>
    private void ShiftRun(int start, int end, int by, int width)
    {
        if (by == 0 || start >= end)
        {
            return;
        }

        int length = end - start;
        int distance = Math.Min(Math.Abs(by), length);

        for (int r = start / width; r <= (end - 1) / width; r++)
        {
            DropRegisColours(r);
        }

        if (by > 0)
        {
            // Back to front, so a cell is read before anything is written over it.
            for (int to = end - 1; to >= start + distance; to--)
            {
                int from = to - distance;
                Buffer[to / width, to % width] = Buffer[from / width, from % width];
            }

            for (int p = start; p < start + distance; p++)
            {
                Buffer[p / width, p % width].Clear();
            }
        }
        else
        {
            for (int to = start; to < end - distance; to++)
            {
                int from = to + distance;
                Buffer[to / width, to % width] = Buffer[from / width, from % width];
            }

            for (int p = end - distance; p < end; p++)
            {
                Buffer[p / width, p % width].Clear();
            }
        }
    }

    // Note: HandleExecute and HandleEscapeSequence are NOT overridden here. 2115 mode C0
    // control codes go through TDV2115CompatibilityHandler via TDVInputProcessor (the same
    // path TDV2215/TDV2200 use), and ESC Q leaves 2115 mode in TDVEmulatorBase. The old
    // overrides consulted a stub that swallowed BEL/BS/HT/LF/CR and ESC D/E/M.

    // ESC # 3/4/5/6 (DECDHL/DECSWL/DECDWL) is TerminalEmulatorBase.HandleLineSize now.
    // This model carried its own override plus four one-line private helpers that did
    // exactly what the shared implementation does; TDV2200 carried a third copy. All that
    // distinguished them was TDV2200 clearing DoubleWidth twice on ESC # 5.

    // CSI n followed by the less-than sign (the old "NDVIDEO" here) is answered once, in
    // TDVEmulatorBase.HandleVideoToggle, for every TDV model. See docs/BUGS.md B36.

    /// <summary>
    /// Gets the terminal type identifier
    /// </summary>
    public override string GetTerminalType()
    {
        return Is2115CompatibilityMode ? "TDV2115" : "TDV1200";
    }

    /// <summary>
    /// Gets the terminal capabilities
    /// </summary>
    public override string GetTerminalCapabilities()
    {
        var capabilities = new StringBuilder();
        capabilities.Append("TDV1200");

        if (Is2115CompatibilityMode)
        {
            capabilities.Append("+2115");
        }

        capabilities.Append("+NDGRAPHICS");
        capabilities.Append("+NDWORKAREA");
        capabilities.Append("+NDPROTECTED");
        capabilities.Append("+NDLEDS");
        capabilities.Append("+NDPUSHKEYS");

        return capabilities.ToString();
    }

    // Maximum scrollback: TDV1200 takes it from the constructor parameter, so there is no
    // member here to document - this used to be an XML comment on nothing at all.
    // TDV1200 uses the constructor parameter for MaxScrollback

    #region TDV1200-Specific Query Responses

    /// <summary>
    /// Handles device attributes query for TDV1200
    /// </summary>
    protected override string HandleDeviceAttributesQuery()
    {
        if (Is2115CompatibilityMode)
        {
            return "\x1b[?1;0c"; // TDV2115 compatible response
        }
        return "\x1b[?1;2c"; // TDV1200 response
    }

    /// <summary>
    /// Handles secondary device attributes query for TDV1200
    /// Format: ESC [ > Ps ; Pv ; Pc c where Ps is firmware ID (120 for TDV1200)
    /// </summary>
    protected override string HandleSecondaryDeviceAttributesQuery()
    {
        if (Is2115CompatibilityMode)
        {
            return "\x1b[>115;0;0c"; // TDV2115 firmware ID
        }
        return "\x1b[>120;0;0c"; // TDV1200 firmware ID
    }

    /// <summary>
    /// Handles terminal identification query for TDV1200
    /// </summary>
    protected override string HandleTerminalIdentification()
    {
        if (Is2115CompatibilityMode)
        {
            return "\x1b[?1;0c"; // TDV2115 identification
        }
        return "\x1b[?1;1c"; // TDV1200 identification
    }

    #endregion

    #region Character Set Variant (ISO 646)

    #endregion
}

/// <summary>
/// The three soft-key levels of the ND Display Terminal 1200 (ND-12054-1 section 5.55).
/// </summary>
public enum Tdv1200SoftKeyLevel
{
    /// <summary>
    /// PUSH-key level, NDSSKL 1 (4 with labels suppressed).
    /// </summary>
    Push = 1,

    /// <summary>
    /// PROGRAM-key level, NDSSKL 2 (5 with labels suppressed).
    /// </summary>
    Program = 2,

    /// <summary>
    /// TERMINAL-key level, NDSSKL 3 (6 with labels suppressed).
    /// </summary>
    Terminal = 3,
}

/// <summary>
/// What ICH and DCH shift on the ND Display Terminal 1200 (ND-12054-1 section 5.65, SEE).
/// </summary>
public enum Tdv1200EditingExtent
{
    /// <summary>
    /// SEE 0: the entire page.
    /// </summary>
    Page,

    /// <summary>
    /// SEE 1: the active line.
    /// </summary>
    Line,

    /// <summary>
    /// SEE &gt; 0: the part of the active line inside the work area.
    /// </summary>
    WorkAreaLine,
}
