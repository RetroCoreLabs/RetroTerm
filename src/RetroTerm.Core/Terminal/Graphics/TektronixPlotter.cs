//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// Turns a Tektronix coordinate stream into ink on a plane.
/// </summary>
/// <remarks>
/// <para><b>Why this is its own class</b></para>
/// The decoder says where the beam went; something has to decide what that means on a surface -
/// a move or a line, a single lit dot in point-plot mode, and the Y flip between the terminal's
/// own space and the pixels. That decision used to live inside the Norsk Data module, which was
/// fine while an ND graphic terminal was the only thing here that could draw.
///
/// A Tektronix 4014 is now a terminal in its own right, and it plots exactly the same way - it is
/// the machine the ND terminal was copying. Leaving the painting inside the ND module would have
/// meant a second copy of the same arithmetic, and the two would drift the first time either was
/// touched.
///
/// So: this owns the decoder and the plane, the ND module composes it and adds the ND-only
/// sequences on top, and the 4014 emulator uses it bare.
/// </remarks>
public sealed class TektronixPlotter
{
    private readonly GraphicsPlane _plane;
    private readonly GraphicsViewport _viewport;

    private int _lastSurfaceX;
    private int _lastSurfaceY;
    private bool _anyVectorDrawn;

    /// <summary>
    /// Raised the first time a real coordinate is drawn. Raised once, not once per point.
    /// </summary>
    public event Action? FirstVectorDrawn;

    /// <summary>
    /// The Tektronix coordinate stream: GS/FS/RS/US and the bytes between them.
    /// </summary>
    public TektronixVectorDecoder Vectors { get; }

    /// <summary>
    /// Colour the beam draws in. One phosphor: these are single-colour machines.
    /// </summary>
    public GraphicsColor DrawColour { get; set; } = new GraphicsColor(0, 255, 136);

    /// <summary>
    /// True while the TD720 board's writing mode is erase (ESC / 1 d): vectors and points clear
    /// the dots they cover instead of setting them.
    /// </summary>
    public bool Erasing { get; set; }

    /// <summary>
    /// The colour vectors are written with: <see cref="DrawColour"/>, or transparent while
    /// <see cref="Erasing"/>.
    /// </summary>
    private GraphicsColor Ink => Erasing ? GraphicsColor.Transparent : DrawColour;

    /// <summary>
    /// Builds a plotter that draws on the given plane.
    /// </summary>
    /// <param name="plane">
    /// Where the ink goes.
    /// </param>
    /// <param name="viewport">
    /// The transform between the terminal's own space and surface pixels.
    /// </param>
    public TektronixPlotter(GraphicsPlane plane, GraphicsViewport viewport)
    {
        _plane = plane ?? throw new ArgumentNullException(nameof(plane));
        _viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));

        Vectors = new TektronixVectorDecoder();
        Vectors.PointReady += OnVectorPoint;
    }

    /// <summary>
    /// Whether incoming bytes are currently being drawn rather than printed.
    /// </summary>
    public bool InGraphicsMode => Vectors.Mode != TektronixMode.Alpha;

    /// <summary>
    /// The dash pattern vectors are drawn in, selected by <c>ESC `</c> through <c>ESC g</c>.
    /// </summary>
    public LinePattern Pattern { get; set; } = LinePattern.Solid;

    /// <summary>
    /// How far through <see cref="Pattern"/> the next segment starts.
    /// </summary>
    /// <remarks>
    /// Carried across segments so a polyline is ONE dashed line rather than a run of separately
    /// dashed pieces - a curve drawn as many short vectors would otherwise come out solid, every
    /// segment being shorter than the first dash.
    /// </remarks>
    private int _patternPhase;

    /// <summary>
    /// Feeds one byte to the coordinate stream.
    /// </summary>
    /// <param name="b">
    /// The byte arriving from the host.
    /// </param>
    /// <returns>
    /// False when the byte is ordinary text and the terminal should print it.
    /// </returns>
    public bool ConsumeVectorByte(byte b) => Vectors.Consume(b);

    /// <summary>
    /// Returns the plotter to its start-of-session state: nothing drawn, the decoder back in alpha
    /// mode, and <see cref="FirstVectorDrawn"/> armed again.
    /// </summary>
    /// <remarks>
    /// The re-arming is the part that is easy to miss. Without it a session that plotted once and
    /// was then reset would never raise the event for the SECOND plot, because the one-shot flag
    /// stayed set.
    /// </remarks>
    public void Reset()
    {
        Vectors.Reset();
        _anyVectorDrawn = false;

        // Back to Tektronix units. The board's own reset value for F09F has not been read in its
        // ROM; scaling on is what NOTIS-BG puts back after every chart (ESC "5;0h).
        CoordinatesAreDots = false;
        _lastSurfaceX = 0;
        _lastSurfaceY = 0;
        _lastLogicalX = 0;
        _lastLogicalY = 0;
        BoardPatterns?.Reset();

        // Selecting alpha mode "resets the pattern register and intensity", so an erase puts the
        // pattern back to solid along with everything else.
        Pattern = LinePattern.Solid;
        _patternPhase = 0;
    }

    /// <summary>
    /// True when incoming coordinates are the TD720 board's own dots (0-719 across, 0-335 up)
    /// rather than Tektronix units, as after <c>ESC "5;1h</c>.
    /// </summary>
    public bool CoordinatesAreDots { get; set; }

    /// <summary>
    /// Turns a coordinate into Tektronix units when it arrived as board dots.
    /// </summary>
    /// <remarks>
    /// RetroTerm draws on a 1024 x 780 plane (Ronny, 5 December 2026), so a dot is taken back to
    /// the Tektronix unit the board would have scaled to it: the inverse of the board's
    /// 0BB6 scaling, x times 1023/719 and y times 779/335, rounded the same way.
    /// </remarks>
    /// <param name="x">
    /// The x coordinate, changed in place.
    /// </param>
    /// <param name="y">
    /// The y coordinate, changed in place.
    /// </param>
    public void ToTektronixUnits(ref int x, ref int y)
    {
        if (!CoordinatesAreDots) return;
        x = ((x * 1023) + (719 / 2)) / 719;
        y = ((y * 779) + (335 / 2)) / 335;
    }

    private void OnVectorPoint(int logicalX, int logicalY)
    {
        if (!_anyVectorDrawn)
        {
            _anyVectorDrawn = true;
            FirstVectorDrawn?.Invoke();
        }

        ToTektronixUnits(ref logicalX, ref logicalY);
        _viewport.ToSurface(logicalX, logicalY, out int surfaceX, out int surfaceY);

        if (Vectors.NextPointStartsAFigure || Vectors.Mode == TektronixMode.PointPlot)
        {
            // A move, or a plotted point. Point plot lights single dots and never joins them,
            // which is the whole difference between FS and GS.
            if (Vectors.Mode == TektronixMode.PointPlot)
            {
                _plane.Surface.SetPixel(surfaceX, surfaceY, Ink);
            }

            // A MOVE RESTARTS THE PATTERN. Lifting the beam ends the figure, so the next line
            // begins with a dash rather than wherever the last one happened to stop.
            _patternPhase = 0;
        }
        else if (BoardPatterns != null)
        {
            DrawBoardPatternLine(logicalX, logicalY, surfaceX, surfaceY);
        }
        else
        {
            _plane.Surface.DrawLine(_lastSurfaceX, _lastSurfaceY, surfaceX, surfaceY, Ink,
                Pattern, ref _patternPhase);
        }

        _lastSurfaceX = surfaceX;
        _lastSurfaceY = surfaceY;
        _lastLogicalX = logicalX;
        _lastLogicalY = logicalY;
    }

    /// <summary>
    /// The TD720 board's line patterns. When set, lines are dashed the board's way (see
    /// <see cref="Td720LinePatterns"/>) instead of by <see cref="Pattern"/>.
    /// </summary>
    public Td720LinePatterns? BoardPatterns { get; set; }

    /// <summary>
    /// Draws one vector dashed as the TD720 board dashes it.
    /// </summary>
    /// <remarks>
    /// The on and off dots are worked out in the board's own 720 x 336 dots, from the board's
    /// start end, and then spread over the 1024 x 780 plane RetroTerm draws on. The board's
    /// steps (ROM 0811-0964): it scales both ends to dots (0BB6), swaps them when the new point's
    /// x is smaller so the walk starts at the left end, and walks longer side plus one dots,
    /// starting the pattern again for every vector.
    /// </remarks>
    private void DrawBoardPatternLine(int logicalX, int logicalY, int surfaceX, int surfaceY)
    {
        int fromDotX = ScaleRounded(_lastLogicalX, BoardMaxDotX, TekMaxX);
        int fromDotY = ScaleRounded(_lastLogicalY, BoardMaxDotY, TekMaxY);
        int toDotX = ScaleRounded(logicalX, BoardMaxDotX, TekMaxX);
        int toDotY = ScaleRounded(logicalY, BoardMaxDotY, TekMaxY);

        int dotsX = Math.Abs(toDotX - fromDotX);
        int dotsY = Math.Abs(toDotY - fromDotY);
        int dots = (dotsX > dotsY ? dotsX : dotsY) + 1;

        // A coordinate past 1023 or 779 (a 12-bit address) would give more dots than the board
        // has; the board stops drawing at x 719, so the walk is never longer than that.
        Span<byte> ink = stackalloc byte[BoardMaxDotX + 1];
        if (dots > ink.Length) dots = ink.Length;
        ink = ink.Slice(0, dots);
        BoardPatterns!.Walk(ink);

        if (toDotX < fromDotX)
        {
            _plane.Surface.DrawLine(surfaceX, surfaceY, _lastSurfaceX, _lastSurfaceY, Ink, ink);
        }
        else
        {
            _plane.Surface.DrawLine(_lastSurfaceX, _lastSurfaceY, surfaceX, surfaceY, Ink, ink);
        }
    }

    // The board's rounded scaling, routine 0BB6, and its limits (0B4A/0B65 and 0B80/0B9B).
    private static int ScaleRounded(int value, int numerator, int denominator)
        => (value * numerator + denominator / 2) / denominator;

    private const int BoardMaxDotX = 719;
    private const int BoardMaxDotY = 335;
    private const int TekMaxX = 1023;
    private const int TekMaxY = 779;

    private int _lastLogicalX;
    private int _lastLogicalY;
}
