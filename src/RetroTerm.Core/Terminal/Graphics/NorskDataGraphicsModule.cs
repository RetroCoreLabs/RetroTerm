//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using RetroTerm.Core.Terminal.Graphics;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// The Norsk Data graphics protocol — the first consumer of the graphics foundation.
///
/// An ND graphic terminal is a Tektronix 4014-compatible terminal with proprietary extensions. The
/// Tek half (vector drawing, point-plot mode, GIN) is shared; the ND half arrives as
/// <c>ESC " params final</c> sequences and adds rectangles, polygons, circles, arcs, font download,
/// graphic memory access and window operations.
///
/// WHAT THIS CLASS DOES AND DOES NOT DO. The spec
/// (<c>spec\Tektronix\nd-graphic-terminal-analysis.md</c>) documents THIRTY modes, recovered from a
/// Ghidra analysis of a 1986 ND test program. Some are pinned down exactly — mode 9 clears graphic
/// memory, mode 8 fills a rectangle from four coordinates. Others are named but their parameter
/// meanings are not stated: "set polygon/shape drawing mode" with an unexplained mode number is not
/// something that can be implemented without inventing the semantics.
///
/// So the ones that are unambiguous are implemented, and every other sequence is COUNTED rather
/// than guessed at. <see cref="UnhandledSequences"/> is not a placeholder — it is the instrument:
/// pointed at a real ND host it says which modes actually matter, which is a far better guide to
/// what to build next than working down the table in order.
/// </summary>
public sealed class NorskDataGraphicsModule
{
    /// <summary>
    /// The name this module's plane is registered under.
    /// </summary>
    public const string DrawingPlaneId = "nd-graphics";

    /// <summary>
    /// The name of the crosshair overlay plane.
    /// </summary>
    public const string CrosshairPlaneId = "nd-gin";

    private readonly GraphicsCompositor _compositor;
    private readonly GraphicsViewport _viewport;
    private readonly GraphicsPlane _drawing;
    private readonly GraphicsPlane _crosshair;

    private readonly Dictionary<string, int> _unhandled = new Dictionary<string, int>();

    private readonly TektronixPlotter _plotter;

    /// <summary>
    /// Where picks are reported from. Shared with the terminal's input path.
    /// </summary>
    public GinRouter Gin { get; }

    /// <summary>
    /// Colour the ND plane draws with. One phosphor: this is a 1980s graphics terminal.
    /// </summary>
    public GraphicsColor DrawColour
    {
        get => _plotter.DrawColour;
        set
        {
            _plotter.DrawColour = value;

            // One beam: dots already on screen take the new colour too.
            RepaintPicture();
        }
    }

    /// <summary>
    /// The board's own 720 x 336 dot picture. Everything the board draws goes into it, and the
    /// plane is painted from it (docs\PLAN.md T7, Ronny, 7 December 2026).
    /// </summary>
    public Td720Picture Picture { get; } = new Td720Picture();

    /// <summary>
    /// Sequences this module recognised the SHAPE of but does not act on, keyed "mode:final".
    ///
    /// Deliberately a count rather than a log line: pointed at a real host it answers "which of the
    /// thirty modes does this program actually use", and that is the honest way to choose what to
    /// implement next.
    /// </summary>
    public IReadOnlyDictionary<string, int> UnhandledSequences => _unhandled;

    /// <summary>
    /// The Tektronix side of the terminal: GS/FS/US mode switching and the coordinate stream.
    ///
    /// An ND graphic terminal is a 4014 with extensions, and this is the 4014 half. Most real
    /// drawing traffic comes through here rather than through <c>ESC "</c> - vectors are what a
    /// plotting program sends; the ND sequences are what it sends to set things up first.
    /// </summary>
    public TektronixVectorDecoder Vectors => _plotter.Vectors;

    /// <summary>
    /// Builds the module's drawing and crosshair planes on the given compositor.
    /// </summary>
    /// <param name="compositor">
    /// Where this module's planes live.
    /// </param>
    /// <param name="viewport">
    /// The transform between the terminal's own space and surface pixels.
    /// </param>
    public NorskDataGraphicsModule(GraphicsCompositor compositor, GraphicsViewport viewport)
    {
        _compositor = compositor ?? throw new ArgumentNullException(nameof(compositor));
        _viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));

        _drawing = compositor.FindPlane(DrawingPlaneId) ?? compositor.AddPlane(DrawingPlaneId);
        _crosshair = compositor.FindPlane(CrosshairPlaneId) ?? compositor.AddPlane(CrosshairPlaneId);

        // The graphics plane is ALWAYS shown, as on the TDV 2200's TD720 board, whose picture is on
        // screen all the time: its ROM has no command that hides it (read in Ghidra, program
        // TDV2200-graphics; Ronny, 5 December 2026: ESC "17h only answers). An empty plane is
        // transparent, so text shows through until something is drawn. Until 5 December 2026 the
        // plane started hidden and ESC "17h / 17l showed and hid it, read from
        // spec\Tektronix\nd-graphic-terminal-analysis.md; on the board 17h is the identify request
        // and any l sets the report end bytes (BUGS.md B59).
        _drawing.IsVisible = true;
        _crosshair.IsVisible = false;

        Gin = new GinRouter(_viewport) { ReportAsNorskData = true };

        // The painting itself is shared with the plain Tektronix 4014 - an ND graphic terminal is a
        // 4014 with extensions, and the vector half is the part it did not change.
        _plotter = new TektronixPlotter(_drawing, _viewport);
        _plotter.FirstVectorDrawn += () => FirstVectorDrawn?.Invoke();

        // Lines are dashed the TD720 board's way: its five ROM patterns, the three a host defines
        // with ESC / a, b and c, and its own per-dot walk (Td720LinePatterns, read in its ROM).
        _plotter.BoardPatterns = BoardPatterns;
        _plotter.BoardPicture = Picture;
        _plotter.Vectors.PointReady += OnPointForText;

        Picture.DotChanged += PaintDot;
        Picture.Cleared += _drawing.Clear;
    }

    /// <summary>
    /// The board's line patterns: which one is selected, and the three a host has defined.
    /// </summary>
    public Td720LinePatterns BoardPatterns { get; } = new Td720LinePatterns();

    /// <summary>
    /// Whether the graphics plane is being shown. Always true: the TD720 board has no hide command.
    /// </summary>
    public bool GraphicsDisplayed => _drawing.IsVisible;

    /// <summary>
    /// Whether the crosshair is up. Mode 6 raises it.
    /// </summary>
    public bool CrosshairVisible => _crosshair.IsVisible;

    /// <summary>
    /// Feeds one byte to the Tektronix side. Returns true when it was part of a drawing.
    /// </summary>
    /// <returns>
    /// False when the byte is ordinary text and the terminal should print it.
    /// </returns>
    /// <param name="b">
    /// The byte arriving from the host.
    /// </param>
    public bool ConsumeVectorByte(byte b)
    {
        // US hands the text to the board, from its start-up wait (00C2) or from any drawing mode
        // (024A -> 0273 -> 00FA, the alpha loop). It stays there until CAN (0260).
        if (b == 0x1F)
        {
            BoardTakesText = true;

            // 00FA stores 2 in F048 on the way into the text loop.
            _markTicks = TicksToFirstFlip;
        }

        return _plotter.ConsumeVectorByte(b);
    }

    /// <summary>
    /// Whether incoming bytes are currently being drawn rather than printed.
    /// </summary>
    public bool InGraphicsMode => _plotter.InGraphicsMode;

    /// <summary>
    /// True after ESC "5;1h: coordinates are the TD720 board's dots, not Tektronix units.
    /// </summary>
    public bool CoordinatesAreDots => _plotter.CoordinatesAreDots;

    /// <summary>
    /// The line type vectors are drawn with.
    /// </summary>
    /// <remarks>
    /// Set from the Tektronix line type escapes, which the ND analysis lists as standard 4014
    /// behaviour this terminal keeps. It lives on the plotter, which is what actually walks the
    /// line - this is only the way in for the emulator that owns the module.
    /// </remarks>
    public LinePattern Pattern
    {
        get => _plotter.Pattern;
        set => _plotter.Pattern = value;
    }

    /// <summary>
    /// Handles one <c>ESC "</c> sequence.
    /// </summary>
    /// <param name="parameters">
    /// The numeric parameters, in order.
    /// </param>
    /// <param name="final">
    /// The final byte: 'h' set, 'l' reset, 'd' query, and the rest.
    /// </param>
    public void HandleSequence(ReadOnlySpan<int> parameters, char final)
    {
        int mode = parameters.Length > 0 ? parameters[0] : 0;

        switch (final)
        {
            case 'h':
                HandleSet(mode, parameters);
                return;

            case 'l':
                HandleReset(mode);
                return;

            case 'q':
                // ESC " p q: board 0394 stores p in F0A9 through 1BC6, only when it is 0 or 1 (read
                // in Ghidra 10 December 2026; the dispatch at 0379 sends 71h there). 1 selects the
                // light pen for ESC SUB (02E4), 0 the keyboard cross-hair. BUGS.md B69.
                if (mode == 0 || mode == 1) LightPenSelected = mode == 1;
                return;

            case 'n':
            // ESC " p1 ; p2 ; p3 ; p4 n: board 03F8 stores p1 in F0AB and p2 in F0AC, each only
            // when it is 0 or 1 (read 8 December 2026). They choose the hard copy's layout
            // (turned) and stretch (Td720HardCopy). p3 goes to F0AD and p4 to F0AE, which
            // nothing here reads; with p4 of 4 or more 041B jumps back to 040C and the board
            // loops for ever (BUGS.md B66).
            // A missing number is 0 (04FF clears all ten first), and 0 is stored like 1.
            {
                int layout = parameters.Length > 0 ? parameters[0] : 0;
                int stretch = parameters.Length > 1 ? parameters[1] : 0;
                if (layout == 0 || layout == 1) HardCopyTurned = layout == 1;
                if (stretch == 0 || stretch == 1) HardCopyStretched = stretch == 1;
            }

            return;

            case 'r':
                // ESC " p r: board 039F stores p in F0A6 through 1BC6 when it is 0 or 1 (inline
                // 00 01 A6 F0); anything else leaves it. A missing p is 0, the parser 04FF clears
                // all ten numbers first. F0A6 is read at 022D only: BS erases the cell it steps
                // back onto (see EraseOnBackspace).
                if (mode == 0 || mode == 1) EraseOnBackspace = mode == 1;
                return;

            default:
                // 'd' query, 'a' address, 'C' cursor, '.' font parameters. Every one of
                // these needs a reply or a state model the spec does not pin down; counted, not
                // guessed.
                Count(mode, final);
                return;
        }
    }

    /// <summary>
    /// Puts the cross-hair up and arms GIN, so the next pick is reported to the host.
    /// </summary>
    /// <remarks>
    /// On the board the cross-hair is started by ESC SUB (02C5 -> 02E4, through 1BF7 for the keys
    /// or 1EB1 for a second device as F0A9 says). That is not built yet; this is what it will
    /// call.
    /// </remarks>
    public void ShowCrosshair()
    {
        _crosshair.IsVisible = true;
        Gin.Arm();
    }

    /// <summary>
    /// Takes the cross-hair down and disarms GIN, so a cancelled pick does not report later.
    /// </summary>
    public void HideCrosshair()
    {
        _crosshair.IsVisible = false;
        Gin.Disarm();
    }

    /// <summary>
    /// Moves the crosshair and redraws it, without reporting.
    /// </summary>
    /// <param name="surfaceX">
    /// Pointer position in surface pixels.
    /// </param>
    /// <param name="surfaceY">
    /// Pointer position in surface pixels.
    /// </param>
    public void MoveCrosshair(int surfaceX, int surfaceY)
    {
        Gin.MoveCrosshair(surfaceX, surfaceY);

        // The crosshair is redrawn on its OWN plane, so erasing it cannot touch the drawing under
        // it. That separation is the whole reason the plane model exists.
        _crosshair.Clear();
        if (!_crosshair.IsVisible) return;

        _crosshair.Surface.DrawLine(0, surfaceY, _crosshair.Width - 1, surfaceY, DrawColour);
        _crosshair.Surface.DrawLine(surfaceX, 0, surfaceX, _crosshair.Height - 1, DrawColour);
    }

    /// <summary>
    /// Raised the first time a real coordinate is drawn, so the terminal can take on a
    /// Tektronix-shaped screen. Raised once, not once per point.
    /// </summary>
    public event Action? FirstVectorDrawn;

    /// <summary>
    /// Returns the module to its start-of-session state: no drawing, both planes hidden, the
    /// vector decoder back in alpha mode, and <see cref="FirstVectorDrawn"/> armed again.
    /// </summary>
    /// <remarks>
    /// The re-arming is the part that is easy to miss. Without it a session that plotted once and
    /// was then reset would never grow its screen for the SECOND plot, because the one-shot flag
    /// stayed set - which is exactly what
    /// <c>TektronixGeometryTests.APlotAfterAResetGrowsTheScreenAgain</c> caught.
    /// </remarks>
    public void Reset()
    {
        Picture.Clear();
        _crosshair.Clear();
        // Cleared but still shown: the board's picture is always on screen (see the constructor).
        _drawing.IsVisible = true;
        _crosshair.IsVisible = false;

        _plotter.Reset();
        Gin.Disarm();

        // As after the board's start-up: waiting for US (00C2), the point at 0,0 dots, margin 0.
        BoardTakesText = false;
        _textX = 0;
        _textY = 0;
        _textMargin = 0;

        // Size 1 across and up, as board RAM F099/F09A read after its start-up, and writing mode
        // draw (F04C 0).
        TextWidthMultiplier = 1;
        TextHeightMultiplier = 1;
        SetWriteMode(0);

        // Proportional spacing and slant off, as board RAM F09D and F09E read after its start-up.
        Proportional = false;
        Slanted = false;
        Font = 0;

        // The blinking graphics-text cursor is on after the board's start-up (F062 = 1); the mark
        // is not in the picture (F063 = 0, cleared with the rest of RAM at 0E98).
        TextCursorEnabled = true;
        TextMarkShown = false;
        _markTicks = 0;

        // The cross-hair as after start-up: at 360,168 (0080-0088), blinking and growing steps on
        // (F05C and F05E = 1 at 0099/009C), not drawing (F060 = 0, RAM cleared at 0E98).
        BoardCrosshairActive = false;
        _crossX = CrosshairStartX;
        _crossY = CrosshairStartY;
        _crossShown = false;
        _crossTicks = 0;
        _crossLastKey = 0;
        _crossStepX = 0;
        _crossStepY = 0;
        _crossPreviousHostByte = 0;
        CrosshairBlinks = true;
        CrosshairStepGrows = true;
        CrosshairDraws = false;
        _downloaded.Clear();
        _cellAdvance = Td720TextFont.Advance;
        _cellLine = Td720TextFont.LineHeight;
        _definitionStep = 0;
        EraseOnBackspace = false;
        SkipTextAfterReply = false;
        AwaitingProportionalAdvance = false;
    }

    /// <summary>
    /// True from a US until a CAN: the board draws text into its picture and the text screen gets
    /// none of it.
    /// </summary>
    /// <remarks>
    /// Read in the board's ROM: at start-up it waits for US (00C2-00C8); in its alpha loop
    /// (00FA-0146) every byte from 20h to 7Eh is drawn with its font (0F7E), and CAN goes back to
    /// the wait (0257-0262, 027D). Measured on RetroCore's emulated TDV 2200 with both real
    /// firmwares (6 December 2026): after GS, US, "ABC", CAN the board's picture memory held ABC
    /// and the text screen was empty; "HELLO" with no US before it went to the text screen only.
    /// </remarks>
    public bool BoardTakesText { get; private set; }

    /// <summary>
    /// The board's character size multipliers across and up (F099, F09A). Both 1 after its
    /// start-up (read from board RAM by the RetroCore session); ESC 0 to ESC 3 set both to 1 to 4
    /// (<see cref="TrySelectCharacterSize"/>).
    /// </summary>
    public int TextWidthMultiplier { get; private set; } = 1;

    /// <inheritdoc cref="TextWidthMultiplier"/>
    public int TextHeightMultiplier { get; private set; } = 1;

    /// <summary>
    /// Takes ESC 0 to ESC 3, the board's character size, when the final byte is one of them.
    /// </summary>
    /// <param name="final">
    /// The byte after ESC.
    /// </param>
    /// <returns>
    /// True when the final was 0 to 3 and the size was set.
    /// </returns>
    /// <remarks>
    /// Read in the board's ROM: its escape handler (0284) sends finals 30h-33h to 02F3, which
    /// subtracts 2Fh and stores the result in both F099 and F09A, so ESC 0 gives size 1 and ESC 3
    /// size 4. The size multiplies the character's dots (1000-102F: width = columns times F099,
    /// height = rows times F09A, the drop times F09A), the advance (0669, 112F-1145: F2E1 times
    /// F099) and the line (0674: F2E3 times F09A). Measured on RetroCore's emulated TDV 2200 with
    /// both real firmwares, 6 December 2026: after ESC 1 every font dot is 2 x 2 and B starts 18
    /// dots after A; ESC 2 gives 3 x 3 and 27; ESC 3 gives 4 x 4 and 36; the bottom row stays on
    /// the point's row.
    /// </remarks>
    public bool TrySelectCharacterSize(char final)
    {
        if (final < '0' || final > '3') return false;

        TextWidthMultiplier = final - 0x2F;
        TextHeightMultiplier = final - 0x2F;
        return true;
    }

    /// <summary>
    /// Where the next character goes, in board dots: x from the left (0-719), y up from the bottom
    /// (0-335), as the board's F014 and F016.
    /// </summary>
    public (int X, int Y) TextPosition => (_textX, _textY);

    /// <summary>
    /// The board's left margin for text, in dots (F07A): 0, or 360 after the text wrapped below
    /// the bottom (0717). ESC ENQ reports it in its status byte (07CD).
    /// </summary>
    public int TextMargin => _textMargin;

    /// <summary>
    /// Handles one byte while <see cref="BoardTakesText"/> is set and the board is not drawing.
    /// </summary>
    /// <param name="b">
    /// The byte from the host.
    /// </param>
    /// <returns>
    /// True when the board took the byte; false for BEL and ESC, which the terminal still handles.
    /// </returns>
    /// <remarks>
    /// The board's own handling, read in its ROM: 20h-7Eh are drawn (0F7E); CR goes to the margin
    /// (0662); LF (0647), VT (0656), BS (062C) and HT (063B) move by a line or an advance; CAN gives
    /// the text back (027D); BEL goes on to the terminal (0EF9); ESC starts a sequence (0284);
    /// every other byte is ignored. Whether the main board also acts on the escape sequences while
    /// the board has the text is not known, so those keep going through the terminal as before.
    /// </remarks>
    public bool ConsumeBoardText(byte b)
    {
        switch (b)
        {
            case 0x18: BoardTakesText = false; return true;
            case 0x0D: _textX = _textMargin; return true;
            // Each control runs only the check its routine jumps to: LF 06EC (inside LineFeed),
            // VT 06DD, BS 06CA, HT 06B1. Only a character runs all four (06A2).
            case 0x0A: LineFeed(); return true;
            case 0x0B: _textY += LineStep; FitTop(); return true;
            case 0x08:
                _textX -= AdvanceStep;
                FitLeft();
                if (EraseOnBackspace) EraseBackspacedCell();
                return true;
            case 0x09: _textX += AdvanceStep; FitRight(); return true;
            case 0x07:
            case 0x1B:
                return false;
        }

        if (Td720TextFont.Has(b))
        {
            // A downloaded font's undefined character: 10F3 returns before drawing and before the
            // advance at 1108 (16DB finds no first block, 10FD), so nothing moves.
            if (Font >= 7 && !_downloaded.IsDefined(Font - 7, b - 0x20)) return true;

            DrawBoardCharacter(b);
            if (Proportional)
            {
                // The advance comes in the host's next byte; see TakeProportionalAdvance.
                AwaitingProportionalAdvance = true;
                return true;
            }

            _textX += AdvanceStep;
            FitTextPosition();
        }

        return true;
    }

    /// <summary>
    /// The board's font (F0A3): 0 to 4 from the ROM, 7 to 9 defined by the host; set by
    /// ESC " 1 ; p h, 0 at start-up.
    /// </summary>
    public int Font { get; private set; }

    /// <summary>
    /// True while the board is reading a character definition (ESC ', 158A), which takes every
    /// byte up to its closing full stop.
    /// </summary>
    public bool DefiningCharacter => _definitionStep != 0;

    /// <summary>
    /// The host's character sets, fonts 7 to 9.
    /// </summary>
    public Td720DownloadedFonts DownloadedFonts => _downloaded;

    /// <summary>
    /// Starts reading a character definition: the board has just read ESC '.
    /// </summary>
    public void BeginCharacterDefinition() => _definitionStep = 1;

    /// <summary>
    /// Takes one byte of a character definition.
    /// </summary>
    /// <param name="b">
    /// The byte from the host.
    /// </param>
    /// <remarks>
    /// Read in the board's ROM (158A-16B1), byte by byte:
    ///  - The code, through 0D08: below 20h ends the definition there (1594). Otherwise the set is
    ///    the one for F0A3 (1301: fonts 7 to 9, any other font gives font 7's), the character is
    ///    the code AND 7Fh minus 20h, and its old dots are freed (13D8).
    ///  - Three header bytes, columns, rows and drop, each AND 3Fh; the drop's bit 5 makes it
    ///    negative (15F5, OR C0h).
    ///  - Dot bytes, six bits each from bit 5 down (163C, then a shift left), packed seven into
    ///    the first stored byte and eight into the rest (14A7 stores each). A full stop stores the
    ///    byte being filled, even with no bits in it, and ends the definition (1652).
    ///  - If the store has no block for a byte, every byte up to the full stop is dropped (168F).
    /// Every read after the code goes through 1775, which skips any byte that is not 3Fh to 7Fh
    /// and not the full stop; a full stop read as a header byte is stored as 2Eh.
    /// Not modelled: a code of 80h to 9Fh gives an index past the 96 headers, and the board then
    /// writes outside its table; RetroTerm counts it as unhandled and reads the rest of the
    /// definition without storing it.
    /// </remarks>
    public void TakeDefinitionByte(byte b)
    {
        if (_definitionStep == 1)
        {
            if (b < 0x20)
            {
                _definitionStep = 0;
                return;
            }

            _definitionSet = Font >= 7 && Font <= 9 ? Font - 7 : 0;
            _definitionIndex = (b & 0x7F) - 0x20;
            if (_definitionIndex < 0)
            {
                Count(0x27, 'c');
                _definitionStep = 9;
                return;
            }

            _definitionStep = 2;
            return;
        }

        bool dot = b == 0x2E;
        if (!dot && (b < 0x3F || b > 0x7F)) return;
        int value = b & 0x3F;

        switch (_definitionStep)
        {
            case 2:
                _definitionColumns = value;
                _definitionStep = 3;
                return;

            case 3:
                _definitionRows = value;
                _definitionStep = 4;
                return;

            case 4:
                int drop = (value & 0x20) != 0 ? value - 0x40 : value;
                _downloaded.Begin(_definitionSet, _definitionIndex, _definitionColumns, _definitionRows, drop);
                _definitionByte = 0;
                _definitionMask = 0x40;
                _definitionBitsLeft = 7;
                _definitionStep = 5;
                return;

            case 5:
                if (dot)
                {
                    _downloaded.Append(_definitionSet, _definitionIndex, (byte)_definitionByte);
                    _definitionStep = 0;
                    return;
                }

                for (int bit = 0x20; bit != 0; bit >>= 1)
                {
                    if ((value & bit) != 0) _definitionByte |= _definitionMask;
                    _definitionMask >>= 1;
                    if (--_definitionBitsLeft != 0) continue;

                    if (!_downloaded.Append(_definitionSet, _definitionIndex, (byte)_definitionByte))
                    {
                        _definitionStep = 9;
                        return;
                    }

                    _definitionByte = 0;
                    _definitionMask = 0x80;
                    _definitionBitsLeft = 8;
                }

                return;

            default:
                // 9: dropping everything up to the full stop.
                if (dot) _definitionStep = 0;
                return;
        }
    }

    /// <summary>
    /// True after ESC " 1 r: BS on the board's text also erases the underline and grave accent in
    /// the cell it steps back onto (F0A6).
    /// </summary>
    public bool EraseOnBackspace { get; private set; }

    /// <summary>
    /// The hard copy's layout, F0AB: false upright, true turned a quarter round.
    /// </summary>
    public bool HardCopyTurned { get; private set; }

    /// <summary>
    /// The hard copy's stretch, F0AC.
    /// </summary>
    public bool HardCopyStretched { get; private set; }

    /// <summary>
    /// Raised with the bytes the board sends for the printer when it makes a hard copy.
    /// </summary>
    public event HardCopyMade? HardCopyReady;

    /// <summary>
    /// Makes the board's hard copy of the dot rows from <paramref name="topRow"/> down to
    /// <paramref name="bottomRow"/> (2749) and raises <see cref="HardCopyReady"/> with the bytes.
    /// </summary>
    /// <param name="topRow">
    /// The top dot row.
    /// </param>
    /// <param name="bottomRow">
    /// The bottom dot row.
    /// </param>
    public void MakeHardCopy(int topRow, int bottomRow)
    {
        var bytes = new List<byte>(32 * 1024);
        if (Td720HardCopy.Write(Picture, topRow, bottomRow, HardCopyTurned, HardCopyStretched, bytes))
        {
            HardCopyReady?.Invoke(bytes);
        }
    }

    /// <summary>
    /// True after the board has sent a reply, until a control byte or a byte of 7Fh or higher
    /// arrives; printable bytes are dropped meanwhile.
    /// </summary>
    /// <remarks>
    /// Read in the board's ROM: every routine that sends a reply to the host (04F3 identify, 07BA
    /// ESC ENQ, the cross-hair reports 1C1C and 1EF9, the pixel read 2117) calls 080B, which sets
    /// F059 to 1. While it is set the board's text loop drops bytes 20h-7Eh without drawing or
    /// moving (0140-0144) and clears it on a byte below 20h or of 7Fh and up (014B-014D). Its
    /// byte reader 0D08, which the graphics loop and the escape, parameter and definition readers
    /// use, skips every byte of 20h and up and XON and XOFF without clearing it (0D17-0D22), and
    /// clears it on any other control byte (0D24-0D25). 1DA3 clears it too. Why the board does this is not
    /// written anywhere; GUESS, not checked: so that the host's echo of the reply is not drawn.
    /// </remarks>
    public bool SkipTextAfterReply { get; private set; }

    /// <summary>
    /// Marks that a reply has just been sent for the board; see <see cref="SkipTextAfterReply"/>.
    /// </summary>
    public void ReplySent() => SkipTextAfterReply = true;

    /// <summary>
    /// Clears <see cref="SkipTextAfterReply"/>, for a control byte or a byte of 7Fh or higher.
    /// </summary>
    public void EndSkipTextAfterReply() => SkipTextAfterReply = false;

    /// <summary>
    /// True while the board draws its text slanted (F09E), set by <c>ESC " 11 ; 1 h</c>.
    /// </summary>
    /// <remarks>
    /// Read in the board's ROM: F09E is not a rotation. It sends every character down the general
    /// drawing path (1088), where each picture row of the character starts one dot further right
    /// than the row below it (1233-1246), the bottom row moved by the character's drop (1057).
    /// </remarks>
    public bool Slanted { get; private set; }

    /// <summary>
    /// True while the board's blinking graphics-text cursor (F062) is switched on, by <c>ESC " 10 ; 1 h</c>.
    /// </summary>
    /// <remarks>
    /// Read in the board's ROM: table 0430 entry 10 goes to 04B1, which stores the parameter in F062
    /// through 1BC6 only when it is 0 or 1. The idle loop (0109) calls 09B0 every 20 ticks to blink
    /// the mark while F062 is set, and 09A5 removes it when a byte arrives. The mark is drawn into
    /// <see cref="Picture"/> by <see cref="BoardTick"/> and taken away by
    /// <see cref="BoardByteArrived"/>.
    /// </remarks>
    public bool TextCursorEnabled { get; private set; } = true;

    /// <summary>
    /// Whether the blinking graphics-text mark is in the picture now (board RAM F063).
    /// </summary>
    public bool TextMarkShown { get; private set; }

    /// <summary>
    /// The board's tick count F048, which its NMI handler (0D3E) counts down to 0 and no further.
    /// </summary>
    private int _markTicks;

    /// <summary>
    /// Ticks from a byte (or from entering the text loop) to the mark's first flip: 0103 and 00FA
    /// store 2 in F048.
    /// </summary>
    private const int TicksToFirstFlip = 2;

    /// <summary>
    /// Ticks between flips: 0120 stores 14h in F048 after each one.
    /// </summary>
    private const int TicksBetweenFlips = 20;

    /// <summary>
    /// Dots in the mark: 09C5 LD B,09, one dot to the right each time.
    /// </summary>
    private const int MarkDots = 9;

    /// <summary>
    /// One tick of the board's NMI.
    /// </summary>
    /// <remarks>
    /// Read in board ROM 067141, 7 December 2026. The NMI handler 0D3E counts F048 down and stops
    /// at 0. The text loop (0109-0126) waits for a byte; while it waits, with F062 set and F048 at
    /// 0, it flips the mark (09B0) and stores 20 in F048. The loop runs only while the board has the
    /// text and is not drawing, so the mark blinks only then.
    ///
    /// NOT KNOWN: how often the NMI comes. The board has no clock of its own for it (RetroCore's
    /// Td720GraphicsBoard takes it from outside, and RetroCore's TDV2200Machine marks the frame
    /// tick it uses as an assumption). So nothing in the app calls this yet and the mark does not
    /// blink on screen (BUGS.md B65); the tests drive it directly.
    /// </remarks>
    public void BoardTick()
    {
        if (_markTicks > 0) _markTicks--;
        if (_crossTicks > 0) _crossTicks--;

        // The cross-hair loop (1C33-1C4E): when F04A has reached 0 it flips the cross-hair if F05C
        // is set (1E6B) and stores 20 in F04A again either way.
        if (BoardCrosshairActive)
        {
            if (_crossTicks == 0)
            {
                if (CrosshairBlinks) FlipCrosshair();
                _crossTicks = TicksBetweenFlips;
            }

            return;
        }

        if (!InBoardTextLoop || !TextCursorEnabled || _markTicks != 0) return;

        FlipTextMark();
        _markTicks = TicksBetweenFlips;
    }

    /// <summary>
    /// Takes the mark away when a byte reaches the board's text loop, as 0128 does (09A5), and
    /// starts the count to the next flip again (0103).
    /// </summary>
    /// <remarks>
    /// Call it with the board's state from before the byte is handled. Bytes that the board reads
    /// elsewhere (while drawing, inside a character definition, as a proportional advance or after
    /// an ESC) do not pass 0128.
    /// </remarks>
    /// <param name="readElsewhere">
    /// True when the terminal already knows the byte is read by another board routine (the byte
    /// after an ESC the board holds).
    /// </param>
    public void BoardByteArrived(bool readElsewhere)
    {
        if (readElsewhere || !InBoardTextLoop || DefiningCharacter || AwaitingProportionalAdvance) return;

        if (TextMarkShown) FlipTextMark();
        _markTicks = TicksToFirstFlip;
    }

    /// <summary>
    /// True while the board sits in its text loop (00FA): it has the text and is not drawing.
    /// </summary>
    private bool InBoardTextLoop => BoardTakesText && !InGraphicsMode && !BoardCrosshairActive;

    /// <summary>
    /// 09BA: inverts nine dots rightwards from the text point (09D1 takes F014/F016), through the
    /// XOR writer 0ACB whatever the writing mode is.
    /// </summary>
    private void FlipTextMark()
    {
        for (int i = 0; i < MarkDots; i++)
        {
            Picture.InvertDot(_textX + i, _textY);
        }

        TextMarkShown = !TextMarkShown;
    }

    /// <summary>
    /// True while the board's proportional spacing (F09D) is on, set by <c>ESC " 2 ; 1 h</c>.
    /// </summary>
    public bool Proportional { get; private set; }

    /// <summary>
    /// True after a character was drawn with <see cref="Proportional"/> on, until the host's next
    /// byte has given its advance.
    /// </summary>
    public bool AwaitingProportionalAdvance { get; private set; }

    /// <summary>
    /// Takes the byte that gives the advance of the character just drawn in proportional spacing.
    /// </summary>
    /// <param name="b">
    /// The byte from the host, whatever it is.
    /// </param>
    /// <remarks>
    /// Read in the board's ROM: after every character it draws (both drawing paths reach 1108)
    /// the board reads F09D; when it is set it waits for the next byte from the host (0D08),
    /// keeps its low six bits (AND 3Fh), multiplies them by the width F099 (23D9), adds that to
    /// the point F014 and checks the edges (06A2). When F09D is 0 the advance is F2E1 times
    /// F099 instead (112F). The byte is used up whatever it is, control bytes and ESC included.
    /// Not modelled: 0D08 also skips bytes while its flow-control flag F059 is set; what sets
    /// F059 has not been read.
    /// </remarks>
    public void TakeProportionalAdvance(byte b)
    {
        AwaitingProportionalAdvance = false;
        _textX += (b & 0x3F) * TextWidthMultiplier;
        FitTextPosition();
    }

    private int AdvanceStep => _cellAdvance * TextWidthMultiplier;

    private int LineStep => _cellLine * TextHeightMultiplier;

    // F2E1 and F2E3, the character cell the advance and the line feed use. Every character drawn
    // sets them: a ROM font's from its descriptor (0FAF, 0FBD: 9 and 10), a downloaded one's from
    // its header, columns plus 2 and rows plus 2 (16F4-170C). So a line feed after a downloaded
    // character moves by that character's height.
    private int _cellAdvance = Td720TextFont.Advance;
    private int _cellLine = Td720TextFont.LineHeight;

    private readonly Td720DownloadedFonts _downloaded = new();

    // ESC ' (158A), the character definition, read one byte at a time; see TakeDefinitionByte.
    private int _definitionStep;
    private int _definitionSet;
    private int _definitionIndex;
    private int _definitionColumns;
    private int _definitionRows;
    private int _definitionByte;
    private int _definitionMask;
    private int _definitionBitsLeft;

    // The board's limits: x 0-719 (2CFh, and 2D0h in the right-edge test), top line 326 (146h),
    // the second margin 360 (168h).
    private const int BoardRightEdge = 0x2D0;
    private const int BoardTopLine = 0x146;
    private const int BoardSecondMargin = 0x168;

    /// <summary>
    /// The board's 06A2: left edge (06CA), right edge (06B1), top (06DD) and bottom (06EC), in
    /// that order.
    /// </summary>
    private void FitTextPosition()
    {
        FitLeft();
        FitRight();
        FitTop();

        // 06EC, the bottom check, is inside LineFeed, the only way below the bottom.
    }

    // 06CA: past the left edge, to the last place a character fits on the right.
    private void FitLeft()
    {
        if (_textX < 0) _textX = (BoardRightEdge - 1) - AdvanceStep;
    }

    // 06B1: no room for another character on the right, CR then LF.
    private void FitRight()
    {
        if (BoardRightEdge - AdvanceStep - _textX < 0)
        {
            _textX = _textMargin;
            LineFeed();
        }
    }

    // 06DD: never above the top line.
    private void FitTop()
    {
        if (_textY > BoardTopLine) _textY = BoardTopLine;
    }

    /// <summary>
    /// The board's 0647 and 06EC: a line down; below the bottom, back to the top line with the
    /// margin swapped between 0 and 360, the column kept relative to the margin (0717).
    /// </summary>
    private void LineFeed()
    {
        _textY -= LineStep;
        if (_textY >= 0) return;

        _textY = BoardTopLine;
        int fromMargin = _textX - _textMargin;
        if (fromMargin < 0) fromMargin = 0;
        _textMargin = _textMargin == 0 ? BoardSecondMargin : 0;
        _textX = fromMargin + _textMargin;
    }

    /// <summary>
    /// Draws one character at the text position, set dots only, as the board's 125D does.
    /// </summary>
    private void DrawBoardCharacter(int code)
    {
        bool downloaded = Font >= 7;
        int set = Font - 7;
        int index = code - 0x20;
        int columns = Td720TextFont.Columns;
        int rows = Td720TextFont.Rows;
        int fontDrop;
        if (downloaded)
        {
            // 16B4: the header gives the size and the drop, which 1000 then uses as it is
            // (F0A2 = header byte 2; no flag bit is tested for a downloaded character).
            columns = _downloaded.Columns(set, index);
            rows = _downloaded.Rows(set, index);
            fontDrop = _downloaded.Drop(set, index);
            _cellAdvance = columns + 2;
            _cellLine = rows + 2;
            _downloaded.LoadForDrawing(set, index);
        }
        else
        {
            // 0F8B: the descriptor's drop applies only to a character flagged in its first byte.
            fontDrop = Td720TextFont.DrawsLower(Font, code) ? Td720TextFont.Drop : 0;
            _cellAdvance = Td720TextFont.Advance;
            _cellLine = Td720TextFont.LineHeight;
        }

        // 1036-104E: the bottom row goes the drop times the height multiplier lower.
        int drop = fontDrop * TextHeightMultiplier;
        int bottom = _textY + drop;

        // SLANT (F09E, ESC " 11 ; 1 h). The bottom picture row starts at the point plus the same
        // drop (1057-1076: F014 + F0A2 times F09A), and every picture row after it starts one dot
        // further right (1233-1246), so the rows on the base line start at the point itself.
        int slantStart = Slanted ? drop : 0;

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                bool lit = downloaded
                    ? _downloaded.IsLit(columns, column, row)
                    : Td720TextFont.IsLit(Font, code, column, row);
                if (!lit) continue;

                // Each font dot is a block of F099 across by F09A up (measured on the firmware).
                for (int dy = 0; dy < TextHeightMultiplier; dy++)
                {
                    for (int dx = 0; dx < TextWidthMultiplier; dx++)
                    {
                        int pictureRow = (row * TextHeightMultiplier) + dy;
                        int slant = Slanted ? slantStart + pictureRow : 0;
                        FillBoardDot(_textX + slant + (column * TextWidthMultiplier) + dx, bottom + pictureRow);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Writes one board dot into the picture through the current writing mode.
    /// </summary>
    private void FillBoardDot(int dotX, int dotY) => Picture.WriteDot(dotX, dotY);

    /// <summary>
    /// Paints the part of the 1024 x 780 plane that one board dot covers, on or off.
    /// </summary>
    /// <remarks>
    /// A dot's edges are taken to Tektronix units by the board's own scaling (x times 1023/719, y
    /// times 779/335, rounded) and then to the surface, so a dot is about 1.4 pixels wide and 2.3
    /// high, and neighbouring dots meet without gaps or overlaps. An off dot is painted
    /// transparent, so the text underneath shows through as it does where nothing was drawn.
    /// </remarks>
    private void PaintDot(int dotX, int dotY, bool lit)
    {
        // Across, the dot covers Tektronix x from its own edge up to (not including) the next
        // dot's. Up, the same, but the surface counts downward: the dot's lower edge is a row it
        // covers and the next dot's edge is the row above it. Until 7 December 2026 the lower row
        // was left out, so dot row 0 never reached the bottom pixel row 779.
        _viewport.ToSurface(ToTekX(dotX), ToTekY(dotY + 1), out int left, out int aboveTop);
        _viewport.ToSurface(ToTekX(dotX + 1), ToTekY(dotY), out int right, out int bottom);

        int top = aboveTop + 1;
        int width = right - left;
        int height = bottom - top + 1;
        if (width < 1) width = 1;
        if (height < 1) height = 1;
        _drawing.Surface.FillRectangle(left, top, width, height, lit ? DrawColour : GraphicsColor.Transparent);
    }

    /// <summary>
    /// Paints the whole plane again from the picture, after the colour has changed.
    /// </summary>
    private void RepaintPicture()
    {
        if (Picture == null) return;
        _drawing.Clear();
        for (int y = 0; y < Td720Picture.Height; y++)
        {
            for (int x = 0; x < Td720Picture.Width; x++)
            {
                if (Picture.IsLit(x, y)) PaintDot(x, y, true);
            }
        }
    }

    private static int ToTekX(int dot) => ((dot * 1023) + (719 / 2)) / 719;

    private static int ToTekY(int dot) => ((dot * 779) + (335 / 2)) / 335;

    /// <summary>
    /// Every vector point is also the board's text position (F014/F016), and puts the margin
    /// back to 0 (05AF).
    /// </summary>
    private void OnPointForText(int x, int y)
    {
        if (!_plotter.CoordinatesAreDots)
        {
            x = ((x * 719) + (1023 / 2)) / 1023;
            y = ((y * 335) + (779 / 2)) / 779;
        }

        _textX = x;
        _textY = y;
        _textMargin = 0;
    }

    private int _textX;
    private int _textY;
    private int _textMargin;

    private void HandleSet(int mode, ReadOnlySpan<int> parameters)
    {
        switch (mode)
        {
            case 6:
                // ESC " 6 h clears the current font's downloaded characters. Read in the board's
                // ROM: table 0430 entry 6 goes to 12F2, which selects the RAM bank for F0A3
                // (1301), rebuilds its free list (1329) and empties its 96 headers (1389). The
                // only other caller of 1329 is the start-up loop 12C8, which does all three sets.
                // Until 7 December 2026 RetroTerm took 6 as "show the cross-hair and arm GIN",
                // from an ND document; Ronny decided to follow the ROM. The board's cross-hair is
                // started by ESC SUB (02C5 -> 02E4), not built yet (BUGS.md B59).
                _downloaded.ClearSet(Font >= 7 && Font <= 9 ? Font - 7 : 0);
                return;

            case 8:
                // Rectangle fill: ESC "8;x1;y1;x2;y2h.
                //
                // Read in the board's ROM (6 December 2026): table 0430 entry 8 goes to 0455, which
                // calls 18EF and then 191F. 18EF scales x1 and x2 with 0B4A and y1 and y2 with 0B80,
                // the same Tektronix-units-to-dots scaling vectors get, unless F09F (ESC "5;1h) says
                // the coordinates are dots already. So they are the terminal's own logical space,
                // as read here. 191F fills the rows through the current dot writer (F0B1), which
                // follows the writing mode, so ESC /1d makes it erase - as Picture.WriteDot does here. Both
                // corners are filled, as the board's (see FillRectangle).
                if (parameters.Length >= 5)
                {
                    FillRectangle(parameters[1], parameters[2], parameters[3], parameters[4]);
                }
                return;

            case 14:
                // ESC " 14 ; y1 ; y2 h: table 0430 entry 14 is 2749, the hard copy of dot rows y1
                // down to y2, each clamped to 0-335 (18C2). A missing number is 0 (04FF).
                MakeHardCopy(parameters.Length > 1 ? parameters[1] : 0, parameters.Length > 2 ? parameters[2] : 0);
                return;

            case 9:
                // Clear graphic memory. Erases the drawing, leaving the text underneath.
                Picture.Clear();
                return;

            case 10:
                // ESC " 10 ; p h switches the board's blinking graphics-text cursor (F062), read in
                // the ROM: 04B1 stores p through 1BC6 only when it is 0 or 1. Until 7 December 2026
                // RetroTerm took it as "show or hide the cross-hair", from an ND document; Ronny
                // decided to follow the ROM (BUGS.md B62).
                if (parameters.Length >= 2 && (parameters[1] == 0 || parameters[1] == 1))
                {
                    TextCursorEnabled = parameters[1] == 1;
                }

                return;

            // ESC " 24, 27 and 30 h: the board's dispatcher (0421) returns for any number of 19 or
            // more, so the board does nothing with them. Until 7 December 2026 RetroTerm drew a
            // circle for 24, from an ND document; Ronny decided to follow the ROM (BUGS.md B62).
            // They fall to the default and are counted, so a host that sends them still shows up
            // in the unhandled-sequences report.
            case 1:
            // ESC " 1 ; p h, the font. Board 046B stores p in F0A3 through 1BC6 when it is 0
            // to 4 (inline 00 04 A3 F0), and again when it is 7 to 9 (07 09 A3 F0); anything
            // else leaves it. Fonts 0 to 4 are the ROM's (Td720TextFont); 7 to 9 are the
            // characters the host defines with ESC ' (Td720DownloadedFonts), drawn by 10F3.
            {
                int font = parameters.Length > 1 ? parameters[1] : 0;
                if ((font >= 0 && font < Td720TextFont.RomFonts) || (font >= 7 && font <= 9)) Font = font;
            }

            return;

            case 12:
            case 15:
            case 16:
                // ESC " 12, 15 and 16 ; p h: the cross-hair's switches F05C (blink, 04C7), F05E
                // (growing steps, 04DD) and F060 (draw while moving, 04E8), each stored by 1BC6
                // only when p is 0 or 1 (read in the board's ROM, 7 December 2026).
                if (parameters.Length > 1 && (parameters[1] == 0 || parameters[1] == 1))
                {
                    bool on = parameters[1] == 1;
                    if (mode == 12) CrosshairBlinks = on;
                    else if (mode == 15) CrosshairStepGrows = on;
                    else CrosshairDraws = on;
                }

                return;

            case 2:
                // ESC "2;p h: the board's proportional spacing F09D (table 0430 entry 2, routine
                // 0483), stored by 1BC6 only when p is 0 or 1.
                if (parameters.Length > 1 && (parameters[1] == 0 || parameters[1] == 1))
                {
                    Proportional = parameters[1] == 1;
                }

                return;

            case 11:
                // ESC "11;p h: the board's slant F09E (table 0430 entry 11, routine 04BC), stored by
                // 1BC6 only when p is 0 or 1.
                if (parameters.Length > 1 && (parameters[1] == 0 || parameters[1] == 1))
                {
                    Slanted = parameters[1] == 1;
                }

                return;

            case 3:
                // ESC "3;w;h h: the board's character width F099 and height F09A (table 0430
                // entry 3, routine 048E). Each is stored by 1BC6 only when it is 1 to 10, so a value
                // out of range, or one not sent, leaves that one as it was.
                if (parameters.Length > 1 && parameters[1] >= 1 && parameters[1] <= 10)
                {
                    TextWidthMultiplier = parameters[1];
                }

                if (parameters.Length > 2 && parameters[2] >= 1 && parameters[2] <= 10)
                {
                    TextHeightMultiplier = parameters[2];
                }

                return;

            case 17:
                // The identify request. TDV2200Emulator answers it; on the board it changes
                // nothing on screen (ROM 04F3).
                return;

            case 5:
                // ESC "5;n h: the board's do-not-scale flag F09F (table 0430 entry 5, stored by
                // 1BC6 only when n is 0 or 1). With it set, coordinates are the board's own dots,
                // 0-719 across and 0-335 up, instead of Tektronix units. NOTIS-BG sends 5;1 before
                // a chart and 5;0 after it (ndinsight's test, 5 December 2026).
                if (parameters.Length > 1 && (parameters[1] == 0 || parameters[1] == 1))
                {
                    _plotter.CoordinatesAreDots = parameters[1] == 1;
                }

                return;

            default:
                Count(mode, 'h');
                return;
        }
    }

    private void HandleReset(int mode)
    {
        switch (mode)
        {
            case 6:
            case 17:
                // On the board every ESC " ... l sets the report end bytes (ROM 03EB), which
                // TDV2200Emulator does. Nothing to do here.
                return;

            default:
                Count(mode, 'l');
                return;
        }
    }

    /// <summary>
    /// Fills a rectangle given in the terminal's logical space.
    ///
    /// The corners are ordered here rather than trusted: a host may name either diagonal, and the
    /// surface draws nothing at all for a negative width.
    /// </summary>
    private void FillRectangle(int x1, int y1, int x2, int y2)
    {
        // With scaling off the corners are board dots already (ROM: ESC "8 h scales p2-p5 with
        // 0B4A and 0B80 unless F09F).
        if (!_plotter.CoordinatesAreDots)
        {
            x1 = TektronixPlotter.ToBoardDotX(x1);
            x2 = TektronixPlotter.ToBoardDotX(x2);
            y1 = TektronixPlotter.ToBoardDotY(y1);
            y2 = TektronixPlotter.ToBoardDotY(y2);
        }

        int left = x1 < x2 ? x1 : x2;
        int right = x1 < x2 ? x2 : x1;
        int low = y1 < y2 ? y1 : y2;
        int high = y1 < y2 ? y2 : y1;

        // Inclusive of both corners, as the board does: 17A9 sets the width count F303 to
        // |x2 - x1| + 1 (1804-1807), the height count F305 to |y2 - y1| + 1 (183C-183F), and the fill 191F writes exactly that many dots a row, so the
        // rectangle from (0,0) to (0,0) is one dot, not none (read in the board's ROM, 7 December 2026).
        // Each dot goes through the dot writer, so the fill draws, erases or inverts.
        for (int y = low; y <= high; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Picture.WriteDot(x, y);
            }
        }
    }

    /// <summary>
    /// Handles an <c>ESC /</c> sequence, the TD720 board's second command group.
    /// </summary>
    /// <remarks>
    /// Board ROM <c>02FC</c>: a, b and c build user line patterns, d sets the writing mode (0 set,
    /// 1 erase, 2 invert), f puts the cross-hair at the current point. The patterns are kept in
    /// <see cref="BoardPatterns"/>; d sets the writing mode of <see cref="Picture"/>. f is not done by
    /// RetroTerm yet, so it is counted in <see cref="UnhandledSequences"/> under a "/" key rather
    /// than swallowed, and nothing reaches the screen as text (BUGS.md B59).
    /// </remarks>
    /// <param name="parameters">
    /// The numbers, as parsed.
    /// </param>
    /// <param name="final">
    /// The final letter.
    /// </param>
    public void HandleSlashSequence(ReadOnlySpan<int> parameters, char final)
    {
        if (BoardPatterns.TryDefine(final, parameters)) return;

        int first = parameters.Length > 0 ? parameters[0] : 0;

        // ESC / f (0344): the cross-hair's position F035/F037 becomes the board's point F014/F016.
        // Nothing is drawn; ESC SUB shows it there.
        if (final == 'f')
        {
            _crossX = _textX;
            _crossY = _textY;
            return;
        }

        // ESC / n d, the writing mode (02FC -> 0351 -> 07E9): n of 3 or more is ignored (07E9
        // CP 3, RET NC); otherwise F04C = n and the dot writers come from the tables at 0ABA and
        // 08DD. Measured on RetroCore's emulated TDV 2200 with both real firmwares, 6 December
        // 2026: /0d draws, /1d erases (a line drawn again is gone), /2d inverts. Every dot goes
        // through Picture, which keeps the board's 720 x 336 dots, so invert toggles each one
        // (docs\PLAN.md T7, 7 December 2026).
        if (final == 'd')
        {
            if (first >= 0 && first <= 2) SetWriteMode(first);
            return;
        }

        string key = "/" + first.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + final;
        _unhandled.TryGetValue(key, out int seen);
        _unhandled[key] = seen + 1;
    }

    /// <summary>
    /// The TD720 board's ESC FF: erases the picture and returns to alpha mode.
    /// </summary>
    /// <remarks>
    /// Board ROM 02DB: 07A6 erases all four memory banks through 0A5E, then 0273 enters alpha mode
    /// as US does. The text screen is a separate board and is not touched.
    /// </remarks>
    public void ErasePicture()
    {
        Picture.Clear();

        // The rest of 07A6: 07E8 sets the writing mode back to draw, F07A (the text margin) to
        // 0, and A = 30h through 02F3 sets the character size back to 1. 061F is not read yet.
        SetWriteMode(0);
        _textMargin = 0;
        TextWidthMultiplier = 1;
        TextHeightMultiplier = 1;

        _plotter.Vectors.Consume(0x1F);
    }

    /// <summary>
    /// True after ESC / 1 d: lines, text and fills clear the dots they cover instead of setting
    /// them (board F04C = 1).
    /// </summary>
    public bool Erasing { get; private set; }


    /// <summary>
    /// The board's destructive backspace (0683): erases the underline and the grave accent from the
    /// cell BS has just stepped back onto.
    /// </summary>
    /// <remarks>
    /// Read in the board's ROM: 0683 keeps the writing mode F04C, sets mode 1 (erase) through
    /// 07E9, draws 5Fh through 0F7E (drawing moves the point on), steps back through 062C, draws
    /// 60h the same way and steps back again, then puts the writing mode back. So only the dots of
    /// the underline and of the grave accent are cleared, not the whole cell. Why those two is not
    /// written anywhere. Not modelled: with proportional spacing on, each of the two draws would
    /// wait for an advance byte from the host as any character does (1108); RetroTerm steps by the
    /// fixed advance there.
    /// </remarks>
    private void EraseBackspacedCell()
    {
        int wasMode = Picture.WritingMode;
        SetWriteMode(1);

        DrawBoardCharacter(0x5F);
        _textX += AdvanceStep;
        FitTextPosition();
        _textX -= AdvanceStep;
        FitLeft();

        DrawBoardCharacter(0x60);
        _textX += AdvanceStep;
        FitTextPosition();
        _textX -= AdvanceStep;
        FitLeft();

        SetWriteMode(wasMode);
    }

    // ─────────────────────────────────────────────────────────────
    // The board's keyboard cross-hair (ESC SUB, ROM 1BF7-1EB0)
    // ─────────────────────────────────────────────────────────────

    private const int CrosshairStartX = 0x168;   // 0080: 360
    private const int CrosshairStartY = 0xA8;    // 0085: 168
    private const int CrosshairHalfWidth = 12;   // 1E76: x - 12 to x + 12
    private const int CrosshairHalfHeight = 9;   // 1E9E: y - 9 to y + 9
    private const int MaxCrosshairStep = 20;     // 1CBD: the step stops at 14h
    private const int StepGrowTicks = 5;         // 1C2E: F05F = 5 when F05E is set, else 0

    private int _crossX = CrosshairStartX;       // F035
    private int _crossY = CrosshairStartY;       // F037
    private bool _crossShown;                    // F322
    private int _crossTicks;                     // F04A
    private int _crossLastKey;                   // F320
    private int _crossStepX;                     // F31C
    private int _crossStepY;                     // F31E
    private int _crossPreviousHostByte;          // F321
    private int _crossSavedMode;                 // F061
    private int _crossSavedTextX;                // pushed F014 (1BFC)
    private int _crossSavedTextY;                // pushed F016 (1C00)

    /// <summary>
    /// True while the board's keyboard cross-hair is up (F072 = 4): the keyboard is the board's
    /// and every host byte goes to <see cref="TakeCrosshairHostByte"/>.
    /// </summary>
    public bool BoardCrosshairActive { get; private set; }

    /// <summary>
    /// The cross-hair's position in board dots (F035/F037), x from the left and y from the bottom.
    /// </summary>
    public (int X, int Y) CrosshairPosition => (_crossX, _crossY);

    /// <summary>
    /// Whether the cross-hair is in the picture now (F322).
    /// </summary>
    public bool CrosshairShown => _crossShown;

    /// <summary>
    /// ESC " 12 h, F05C: the cross-hair blinks every 20 ticks. On after start-up.
    /// </summary>
    public bool CrosshairBlinks { get; private set; } = true;

    /// <summary>
    /// ESC " 15 h, F05E: a key pressed again within 5 ticks moves the cross-hair 2 dots further
    /// than the time before, up to 20. On after start-up.
    /// </summary>
    public bool CrosshairStepGrows { get; private set; } = true;

    /// <summary>
    /// ESC " 16 h, F060: moving the cross-hair draws a line from where it was to where it goes,
    /// in the writing mode that was in force before ESC SUB. Off after start-up.
    /// </summary>
    public bool CrosshairDraws { get; private set; }

    /// <summary>
    /// What the cross-hair did with a byte, so the terminal knows what to send to the host.
    /// </summary>
    public enum CrosshairOutcome
    {
        /// <summary>
        /// Still up; nothing to send.
        /// </summary>
        Continues,

        /// <summary>
        /// Ended; send the key, then the position and the end bytes (a key below 7Fh, 1C88).
        /// </summary>
        EndedWithKey,

        /// <summary>
        /// Ended; send the position and the end bytes (host ESC ENQ, 1D13).
        /// </summary>
        EndedWithPosition,

        /// <summary>
        /// Ended; send only the end bytes (host ESC FF, 1D02: 0764, then the picture is erased).
        /// </summary>
        EndedWithEndBytes,

        /// <summary>
        /// Ended; send nothing (host CR, 1CE1).
        /// </summary>
        EndedQuietly,
    }

    /// <summary>
    /// Gets a value indicating whether ESC SUB starts the light pen rather than the keyboard
    /// cross-hair (F0A9, set by ESC " 1 q).
    /// </summary>
    public bool LightPenSelected { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the board waits for a light pen hit (1EB1).
    /// </summary>
    /// <remarks>
    /// While it waits the board draws no cross-hair, sends no 81h (so the keys still go to the host)
    /// and reads no host bytes: its loop 1F1C only watches the pen. Only a hit ends it. In RetroTerm
    /// a mouse click on the picture is the hit (Ronny, 5 December 2026).
    /// </remarks>
    public bool LightPenWaiting { get; private set; }

    /// <summary>
    /// ESC SUB with the light pen selected: 1EB1. The pen is taken as fitted (0D99, IN 20h bit 4
    /// low), because the mouse is the pen; the text point F014/F016 is pushed (1EBE-1EC5).
    /// </summary>
    public void StartLightPen()
    {
        LightPenWaiting = true;
        _crossSavedTextX = _textX;
        _crossSavedTextY = _textY;
    }

    /// <summary>
    /// After a pen hit has been reported (1EF6-1F19): F059 set by 080B so the following printable
    /// bytes are skipped, the text point back (1C70) and alpha mode (0280 with 00FA).
    /// </summary>
    /// <remarks>
    /// Not modelled: with ESC " 16 ; 1 h (F060) the board draws a line through 0811 after the
    /// report; where that line starts is not read (BUGS.md B69).
    /// </remarks>
    public void EndLightPen()
    {
        LightPenWaiting = false;
        SkipTextAfterReply = true;
        _textX = _crossSavedTextX;
        _textY = _crossSavedTextY;
        _plotter.Vectors.Consume(0x1F);
        BoardTakesText = true;
        _markTicks = TicksToFirstFlip;
    }

    /// <summary>
    /// The board dot under a point of the graphics surface: the reverse of PaintDot, so a click on a
    /// drawn dot gives that dot.
    /// </summary>
    /// <param name="surfaceX">
    /// Column on the surface.
    /// </param>
    /// <param name="surfaceY">
    /// Row on the surface.
    /// </param>
    /// <returns>
    /// The dot, 0-719 across and 0-335 up.
    /// </returns>
    public (int X, int Y) SurfaceToDot(int surfaceX, int surfaceY)
    {
        _viewport.ToLogical(surfaceX, surfaceY, out int tekX, out int tekY);
        return (DotCovering(tekX, Td720Picture.Width, isX: true), DotCovering(tekY, Td720Picture.Height, isX: false));
    }

    // The dot d with ToTek(d) <= tek < ToTek(d + 1).
    private static int DotCovering(int tek, int dots, bool isX)
    {
        int d = isX ? tek * 719 / 1023 : tek * 335 / 779;
        if (d > dots - 1) d = dots - 1;
        while (d > 0 && (isX ? ToTekX(d) : ToTekY(d)) > tek) d--;
        while (d < dots - 1 && (isX ? ToTekX(d + 1) : ToTekY(d + 1)) <= tek) d++;
        return d;
    }

    /// <summary>
    /// ESC SUB with the keyboard selected (F0A9 = 0): puts up the cross-hair, as 1BF7 does.
    /// </summary>
    /// <remarks>
    /// Read in board ROM 067141, 7 December 2026: F072 = 4; the point F014/F016 is pushed; the
    /// writing mode is kept in F061 and set to 2 (invert, 07E9); F321 and the steps' high bytes
    /// are cleared; 0D34 sends 81h, which makes the main board hand every key to the board
    /// (main board U32 973F points its keyboard hook 5804 at 9794, which sends 81h and the key's
    /// own code); 080B sets F059, so after the cross-hair the text loop skips printable bytes up
    /// to the next control byte; 1E55 draws the cross-hair; F04A = 20.
    /// </remarks>
    public void StartBoardCrosshair()
    {
        BoardCrosshairActive = true;
        _crossSavedTextX = _textX;
        _crossSavedTextY = _textY;
        _crossSavedMode = Picture.WritingMode;
        SetWriteMode(2);
        _crossPreviousHostByte = 0;
        SkipTextAfterReply = true;
        ShowCrosshairInPicture();
        _crossTicks = TicksBetweenFlips;
    }

    /// <summary>
    /// One key from the TDV keyboard while the cross-hair is up: the key's own keyboard code, as
    /// the main board passes it on (1C7E).
    /// </summary>
    /// <remarks>
    /// The arrow keys send B1h (up), B2h (down), B3h (right) and B4h (left) whatever the modifiers
    /// (keys.json C48, A48, B49, B47) and move the cross-hair (1DAB). Any other code below 7Fh is
    /// the pick: the board sends it to the host, takes the cross-hair away, reports the position
    /// and ends. Any other code of 7Fh and up only takes the cross-hair away (1C95 then 1DAB returns
    /// without drawing it again), and it comes back with the next move or blink.
    /// </remarks>
    /// <param name="code">
    /// The key's keyboard code.
    /// </param>
    /// <returns>
    /// What to send to the host.
    /// </returns>
    public CrosshairOutcome TakeCrosshairKey(byte code)
    {
        if (!BoardCrosshairActive) return CrosshairOutcome.Continues;

        bool arrow = code >= 0xB1 && code <= 0xB4;
        if (!arrow && code < 0x7F)
        {
            HideCrosshairInPicture();
            EndBoardCrosshair();
            return CrosshairOutcome.EndedWithKey;
        }

        HideCrosshairInPicture();

        // 1C9A-1CB0: the same key again while F048 has not run out keeps the steps; any other key,
        // or the same one later, starts them at 1.
        if (code != _crossLastKey || _markTicks == 0)
        {
            _crossStepX = 1;
            _crossStepY = 1;
            _crossLastKey = code;
        }

        if (arrow) MoveCrosshair(code);

        // 1CB5-1CDA: both steps grow by 2 up to 20, and F048 = F05F.
        _crossStepX = _crossStepX + 2 > MaxCrosshairStep ? MaxCrosshairStep : _crossStepX + 2;
        _crossStepY = _crossStepY + 2 > MaxCrosshairStep ? MaxCrosshairStep : _crossStepY + 2;
        _markTicks = CrosshairStepGrows ? StepGrowTicks : 0;
        return CrosshairOutcome.Continues;
    }

    /// <summary>
    /// One byte from the host while the cross-hair is up (1CE1).
    /// </summary>
    /// <remarks>
    /// CR ends it quietly. ESC FF sends the end bytes, erases the picture (0A5E) and ends it. ESC
    /// ENQ reports the position and ends it. Every other byte is only remembered (F321), so it
    /// can be the ESC of the next pair. In every case the board's point and writing mode go back to
    /// what they were before ESC SUB (1C67-1C75), whatever 0662 or 1D19 set on the way.
    /// </remarks>
    /// <param name="b">
    /// The byte from the host.
    /// </param>
    /// <returns>
    /// What to send to the host.
    /// </returns>
    public CrosshairOutcome TakeCrosshairHostByte(byte b)
    {
        if (!BoardCrosshairActive) return CrosshairOutcome.Continues;

        if (b == 0x0D)
        {
            HideCrosshairInPicture();
            EndBoardCrosshair();
            return CrosshairOutcome.EndedQuietly;
        }

        if (_crossPreviousHostByte == 0x1B)
        {
            if (b == 0x0C)
            {
                HideCrosshairInPicture();
                Picture.Clear();
                EndBoardCrosshair();
                return CrosshairOutcome.EndedWithEndBytes;
            }

            if (b == 0x05)
            {
                HideCrosshairInPicture();
                EndBoardCrosshair();
                return CrosshairOutcome.EndedWithPosition;
            }
        }

        _crossPreviousHostByte = b;
        return CrosshairOutcome.Continues;
    }

    /// <summary>
    /// 1DAB: one arrow key's move, clamped to the picture (0-719 across at 1E17, 0-335 up at 1DEC),
    /// and the line drawn on the way when ESC " 16 ; 1 h is in force.
    /// </summary>
    private void MoveCrosshair(byte code)
    {
        int fromX = _crossX;
        int fromY = _crossY;

        switch (code)
        {
            case 0xB1:
                _crossY = _crossY + _crossStepY > Td720Picture.Height - 1 ? Td720Picture.Height - 1 : _crossY + _crossStepY;
                break;
            case 0xB2:
                _crossY = _crossY - _crossStepY < 0 ? 0 : _crossY - _crossStepY;
                break;
            case 0xB3:
                _crossX = _crossX + _crossStepX > Td720Picture.Width - 1 ? Td720Picture.Width - 1 : _crossX + _crossStepX;
                break;
            default:
                _crossX = _crossX - _crossStepX < 0 ? 0 : _crossX - _crossStepX;
                break;
        }

        // 1DAB-1DBE and 1E23-1E40: with F060 set the line runs from the old position to the new one
        // in the writing mode kept in F061, and the mode goes back to invert for the cross-hair.
        if (CrosshairDraws)
        {
            Picture.SetWritingMode(_crossSavedMode);
            _plotter.DrawBoardLine(fromX, fromY, _crossX, _crossY);
            Picture.SetWritingMode(2);
        }

        ShowCrosshairInPicture();
    }

    /// <summary>
    /// 1C67-1C7B: the writing mode back from F061, the keyboard back to the main board (0D39 sends
    /// 80h), the point back, and on into the text loop (0280 with 00FA).
    /// </summary>
    private void EndBoardCrosshair()
    {
        BoardCrosshairActive = false;
        SetWriteMode(_crossSavedMode);
        _textX = _crossSavedTextX;
        _textY = _crossSavedTextY;

        // 00FA: alpha mode, the board has the text, F048 = 2.
        _plotter.Vectors.Consume(0x1F);
        BoardTakesText = true;
        _markTicks = TicksToFirstFlip;
    }

    // 1E55: draws it when it is not shown. 1E60: takes it away when it is. 1E6B: flips it.
    private void ShowCrosshairInPicture()
    {
        if (!_crossShown) FlipCrosshair();
    }

    private void HideCrosshairInPicture()
    {
        if (_crossShown) FlipCrosshair();
    }

    /// <summary>
    /// 1E73: the two bars through the fill 191F in the writing mode in force, which is invert while
    /// the cross-hair is up: x - 12 to x + 12 on the cross-hair's row, then y - 9 to y + 9 in its
    /// column. The middle dot is inverted by both bars, so it is the one dot of the cross that is
    /// not changed.
    /// </summary>
    private void FlipCrosshair()
    {
        FillDots(_crossX - CrosshairHalfWidth, _crossY, _crossX + CrosshairHalfWidth, _crossY);
        FillDots(_crossX, _crossY - CrosshairHalfHeight, _crossX, _crossY + CrosshairHalfHeight);
        _crossShown = !_crossShown;
    }

    private void FillDots(int left, int low, int right, int high)
    {
        for (int y = low; y <= high; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Picture.WriteDot(x, y);
            }
        }
    }

    private void SetWriteMode(int mode)
    {
        Picture.SetWritingMode(mode);
        Erasing = mode == 1;
    }

    private void Count(int mode, char final)
    {
        string key = mode.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + final;
        _unhandled.TryGetValue(key, out int seen);
        _unhandled[key] = seen + 1;
    }
}
