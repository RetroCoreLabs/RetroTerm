//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Rendering;
using FontStyle = Avalonia.Media.FontStyle;

namespace RetroTerm.Desktop.Rendering;

/// <summary>
/// Default system font renderer for VT100/VT220 and other standard terminals.
/// Uses Avalonia system fonts (TrueType/OpenType).
///
/// Each glyph's outline is built ONCE and cached. What it replaced built a <c>Typeface</c>, a
/// <c>FormattedText</c> and a fresh geometry for EVERY CELL of EVERY FRAME — text shaping and
/// outline extraction, 1,920 times a frame for an 80x24 screen, to draw the same few dozen
/// distinct characters over and over.
///
/// Not thread-safe, and does not need to be: a renderer belongs to one canvas and only ever draws
/// on the UI thread.
/// </summary>
public class SystemFontRenderer : IFontRenderer
{
    private readonly Typeface _typeface;
    private readonly double _fontSize;
    private readonly double _charWidth;
    private readonly double _charHeight;

    /// <summary>
    /// Cached glyph outlines at the CELL ORIGIN, so one geometry serves every position the
    /// character appears at. Weight and slant are part of the key because they change the shape;
    /// colour is not, because it is applied by the brush at draw time.
    ///
    /// A null value is cached too — some codepoints produce no outline at all, and rediscovering
    /// that costs a full text-shaping pass.
    /// </summary>
    private readonly Dictionary<long, Geometry?> _glyphCache = new Dictionary<long, Geometry?>();

    /// <summary>
    /// How many glyphs have been built. Read by tests to prove the cache is used.
    /// </summary>
    internal int GlyphsBuilt { get; private set; }

    /// <summary>
    /// Consolas is Windows-only. Without a fallback list Avalonia substitutes a proportional UI font on
    /// Linux and macOS, and the fixed cell grid then shows letter-spaced text ("Ter mi nal").
    /// </summary>
    public const string DefaultFontFamily =
        "Consolas, Cascadia Mono, Menlo, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, Courier New";

    public SystemFontRenderer(string fontFamily = DefaultFontFamily, double fontSize = 14)
        : this(fontFamily, fontSize, ibm3191: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemFontRenderer"/> class, optionally
    /// drawing with the IBM 3191's own character set.
    /// </summary>
    /// <param name="fontFamily">
    /// The system font, for every character the 3191 character set does not have.
    /// </param>
    /// <param name="fontSize">
    /// Its size.
    /// </param>
    /// <param name="ibm3191">
    /// True on a 3270 tab: the cell is the 3191's 9 x 16 dots, every character the ROM has is
    /// drawn from its dots (RetroTerm.Core.Fonts.Ibm3191Glyphs), and so are the line-25 pictures.
    /// The system font is scaled to the 16-dot height for the characters the ROM lacks.
    /// </param>
    public SystemFontRenderer(string fontFamily, double fontSize, bool ibm3191)
        : this(fontFamily, fontSize, ibm3191, ibmLine25Dots: ibm3191)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemFontRenderer"/> class, choosing the
    /// IBM 3191 character set and IBM's line-25 dots separately.
    /// </summary>
    /// <param name="fontFamily">
    /// The system font, for every character the 3191 character set does not have.
    /// </param>
    /// <param name="fontSize">
    /// Its size.
    /// </param>
    /// <param name="ibm3191">
    /// True for the "IBM 3191" font: the 3191's 9 x 16 cell and its ROM dots for every character
    /// it has.
    /// </param>
    /// <param name="ibmLine25Dots">
    /// True on any 3270 tab: the line-25 pictures are IBM's own dots from the 3191 ROM, scaled to
    /// the cell, in either font (Ronny, 29 November 2026: line 25 keeps IBM's symbols in the
    /// TrueType font too). False draws them from RetroTerm's own shapes (OiaVectors).
    /// </param>
    public SystemFontRenderer(string fontFamily, double fontSize, bool ibm3191, bool ibmLine25Dots)
    {
        _typeface = new Typeface(fontFamily, FontStyle.Normal, FontWeight.Normal);
        _ibm3191 = ibm3191;
        _ibmLine25Dots = ibmLine25Dots;
        if (ibm3191)
        {
            // The fallback font is sized so its line is the 16 rows of the ROM's cell.
            var probe = new FormattedText(
                "M",
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                _typeface,
                fontSize,
                Brushes.White);
            if (probe.Height > 0)
            {
                fontSize = fontSize * RetroTerm.Core.Fonts.Ibm3191Glyphs.CellHeight / probe.Height;
            }
        }

        _fontSize = fontSize;

        // Calculate character metrics
        var testText = new FormattedText(
            "M",
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            _typeface,
            _fontSize,
            Brushes.White);

        _charWidth = testText.Width;
        _charHeight = testText.Height;

        // Where this font's capital letters sit in the cell: the top of an H and its foot (the
        // baseline). RetroTerm's own APL drawings are scaled to these, so they are the size of the
        // letters beside them (RetroTerm.Core.Fonts.AplGlyphs).
        var capital = new FormattedText(
            "H",
            System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            _typeface,
            _fontSize,
            Brushes.White);
        Geometry? outline = capital.BuildGeometry(new Point(0, 0));
        if (outline != null && outline.Bounds.Height > 0)
        {
            _capitalTop = outline.Bounds.Top;
            _baseline = outline.Bounds.Bottom;
        }
        else
        {
            // No outline to measure (a font that gives none): the usual proportions of a
            // monospaced font, stated as such rather than measured.
            _capitalTop = _charHeight * 0.25;
            _baseline = _charHeight * 0.78;
        }

        if (ibm3191)
        {
            // The cell is the ROM's: 9 dots by 16 rows. A system-font character is centred in it.
            _fallbackOffsetX = (RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth - _charWidth) / 2;
            _charWidth = RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth;
            _charHeight = RetroTerm.Core.Fonts.Ibm3191Glyphs.CellHeight;

            // RetroTerm's own APL drawings are scaled to the capital letters beside them, so
            // here to the ROM's H: its first lit row and the row under its last.
            if (RetroTerm.Core.Fonts.Ibm3191Glyphs.TryGet('H', out RetroTerm.Core.Fonts.Ibm3191Glyph? h) && h != null)
            {
                int first = -1;
                int last = -1;
                for (int row = 0; row < h.Rows.Length; row++)
                {
                    if (h.Rows[row].IndexOf('#') >= 0)
                    {
                        if (first < 0)
                        {
                            first = row;
                        }

                        last = row;
                    }
                }

                _capitalTop = first;
                _baseline = last + 1;
            }
        }
    }

    /// <summary>
    /// True on a 3270 tab: the IBM 3191 character set draws what it has.
    /// </summary>
    private readonly bool _ibm3191;

    /// <summary>
    /// True on a 3270 tab in either font: line 25's pictures are the 3191 ROM's dots.
    /// </summary>
    private readonly bool _ibmLine25Dots;

    /// <summary>
    /// Gets whether this renderer draws with the IBM 3191 character set (the "IBM 3191" font).
    /// </summary>
    internal bool DrawsIbm3191 => _ibm3191;

    /// <summary>
    /// Gets the typeface this renderer draws with; Tektronix text is drawn in it, scaled.
    /// </summary>
    internal Typeface Typeface => _typeface;

    /// <summary>
    /// Gets or sets the scale the screen is drawn at (TerminalRenderer.Render's fit-to-window
    /// scale), so the underline can be snapped to whole device pixels. 1 until the renderer sets it.
    /// </summary>
    internal double DeviceScale { get; set; } = 1.0;

    /// <summary>
    /// Gets whether line 25's pictures are drawn from the IBM 3191 ROM's dots.
    /// </summary>
    internal bool DrawsIbmLine25Dots => _ibmLine25Dots;

    /// <summary>
    /// How far a system-font character is moved right to sit in the middle of a 3191 cell; 0
    /// otherwise.
    /// </summary>
    private readonly double _fallbackOffsetX;

    /// <summary>
    /// The top of a capital letter, from the cell top, in pixels.
    /// </summary>
    private double _capitalTop;

    /// <summary>
    /// The baseline, from the cell top, in pixels.
    /// </summary>
    private double _baseline;

    /// <summary>
    /// The finished outlines of RetroTerm's own APL drawings, at the cell origin.
    /// </summary>
    private readonly Dictionary<char, Geometry> _aplCache = new Dictionary<char, Geometry>();

    /// <summary>
    /// The character shapes a host downloaded, when this terminal has any.
    /// </summary>
    /// <remarks>
    /// A reference to the emulator's own store rather than a copy, so a set downloaded mid-session
    /// is drawn without anything having to notice and re-hand it over.
    /// </remarks>
    public RetroTerm.Core.Fonts.SoftFont? SoftFont { get; set; }

    /// <summary>
    /// Cached shapes for downloaded characters, built the same way the ROM fonts are.
    /// </summary>
    private readonly Dictionary<int, Geometry?> _softGlyphCache = new Dictionary<int, Geometry?>();

    /// <summary>
    /// How many downloaded characters the host has redefined, so the cache can be dropped when the
    /// set changes rather than drawing a stale shape.
    /// </summary>
    private int _softFontGeneration = -1;

    public double GetCharWidth() => _charWidth;
    public double GetCharHeight() => _charHeight;

    public void DrawCharacter(object context, TerminalCell cell, double x, double y, object foreground)
    {
        var drawingContext = (DrawingContext)context;
        var brush = (IBrush)foreground;

        // Determine font weight and style based on attributes
        bool bold = cell.Attributes.HasAttribute(CharacterAttributes.Bold);
        bool italic = cell.Attributes.HasAttribute(CharacterAttributes.Italic);

        // A cell from the downloaded set is drawn from the shape the HOST sent, not from the system
        // font. That is the whole point of DECDLD: the host is showing a character this machine has
        // no glyph for.
        //
        // A 3270 edge-bar cell (code page 310 X'81' and X'82') has no font glyph at all: its shape
        // is lines on the cell edges, which no character in any font draws, so it is drawn here.
        Geometry? geometry;

        // Only a character from the system font is moved to the middle of a 3191 cell; RetroTerm's
        // own drawings (APL, soft font) are laid out for the cell already.
        bool fromSystemFont = false;

        // Where a DUP or Field Mark character goes inside its cell when it was moved under its
        // bar; null when it is drawn where the font puts it.
        Matrix? overscoredPlacement = null;
        if (TdvRomFont != null
            && RetroTerm.Core.Terminal.Emulators.TDV.TdvCharacterGenerator.HasRomCode(cell)
            && (RetroTerm.Core.Terminal.Emulators.TDV.TdvCharacterGenerator.IsWithoutUnicode(cell.Codepoint)
                || !AnyFontHas(cell.Codepoint)))
        {
            // A TDV ROM picture that no Unicode character draws (a bar, a dot grid), or whose
            // character no installed font has (the 2215's block mosaics, U+1FB00 up, are in few
            // fonts; a missing glyph drew an empty box): the terminal's own ROM dots, scaled to the cell, the way line 25 of a
            // 3270 is drawn from IBM's dots. The system font has nothing to offer for these, and
            // a nearby character would show a shape the terminal does not.
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawTdvRomGlyph(drawingContext, TdvRomFont, cell, x, y, brush);
            }
        }
        else if (cell.CharacterSet == RetroTerm.Core.Fonts.DotSymbolStore.CharacterSet)
        {
            // A 3270 programmed symbol: dots the host loaded, each with its own colour.
            geometry = null;
            DrawDotSymbol(drawingContext, cell.Codepoint, x, y, brush);
        }
        else if (cell.CharacterSet == EdgeBarCharacterSet)
        {
            geometry = null;
            DrawEdgeBars(drawingContext, cell.Codepoint, x, y, brush);
        }
        else if (cell.CharacterSet == SystemOperatorSymbolCharacterSet)
        {
            // The 3270 System Operator symbol on line 25: no font has it either. Drawn with edge
            // smoothing off: the cell can sit on a fractional device pixel (the screen's own
            // transform), and smoothed edges there came out grey instead of the white Ronny
            // asked for (28 November 2026, measured in the rendered line 25).
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawOiaPicture(drawingContext, RetroTerm.Core.Fonts.OiaPicture.SystemOperator, x, y, brush);
            }
        }
        else if (RetroTerm.Core.Fonts.OiaPictures.FromCharacterSet(cell.CharacterSet) != RetroTerm.Core.Fonts.OiaPicture.None)
        {
            // The other IBM pictures of line 25 (the boxed 4, the X, the clock, ...): the same
            // dot drawing as the System Operator symbol. A covered cell draws nothing; its letter
            // is only there for a read of the screen.
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawOiaPicture(drawingContext, RetroTerm.Core.Fonts.OiaPictures.FromCharacterSet(cell.CharacterSet), x, y, brush);
            }
        }
        else if (cell.CharacterSet == AplGlyphCharacterSet && _ibm3191
            && RetroTerm.Core.Fonts.IbmAplGlyphs.TryGet((char)cell.Codepoint, out RetroTerm.Core.Fonts.IbmAplGlyph? ibmApl)
            && ibmApl != null)
        {
            // A 3270 tab: IBM's own APL dots from the 3274 firmware (29 November 2026,
            // docs\spec\IBM3270\FIRMWARE-FONTS.md), for every character IBM's font has.
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawDotRows(drawingContext, ibmApl.Rows, x, y, brush);
            }
        }
        else if (cell.CharacterSet == OverscoreCharacterSet && _ibm3191
            && RetroTerm.Core.Fonts.Ibm3191Glyphs.ByCode(cell.Codepoint == '*' ? (byte)0x9F : (byte)0x9E) is RetroTerm.Core.Fonts.Ibm3191Glyph overscored)
        {
            // DUP or Field Mark on a 3270 tab drawn with the IBM 3191 dots: the ROM has both
            // pictures, X'9F' DUP and X'9E' Field Mark, a heavy bar over an asterisk and a
            // semicolon (docs\spec\IBM3270\ROM-3191.md). Same drawing as every other ROM glyph.
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawRomGlyph(drawingContext, overscored, x, y, brush);
            }
        }
        else if (cell.CharacterSet == OverscoreCharacterSet)
        {
            // DUP or Field Mark in the system font: the font's own * or ;, and a bar above it
            // (GA27-2837-9 fig. 10-1 note 2). The bar spans the glyph's ink from left to right and
            // sits one line width above its top, as on the manual's page image; it never goes
            // above the cell.
            geometry = GetGlyph(cell.Codepoint, bold, italic);
            fromSystemFont = true;
            if (geometry != null)
            {
                Rect ink = geometry.Bounds;
                double thickness = Math.Max(1, Math.Round(_charHeight / 16));

                // The bar needs a line width of dark above it inside the cell, the bar, and a
                // line width of dark under it: the character's ink must start 3 line widths down.
                // A system font's asterisk sits high (Consolas: its top ink row is row 2 of a
                // 14-pixel cell), which put the DUP bar on the cell's top pixel row, touching the
                // row above (Ronny, 30 November 2026). GA27-2837-9 fig. 10-1 draws the DUP
                // asterisk smaller than a plain one and lower, under the bar. So a character
                // that starts too high is drawn at OverscoredGlyphScale of its size, centred
                // where it was across, with its top at that 3-line-width mark. The semicolon of
                // Field Mark starts low enough in the fonts measured and is left as it is.
                double needed = 3 * thickness;
                if (ink.Top < needed)
                {
                    double centreX = (ink.Left + ink.Right) / 2;
                    overscoredPlacement = Matrix.CreateTranslation(-centreX, -ink.Top)
                        * Matrix.CreateScale(OverscoredGlyphScale, OverscoredGlyphScale)
                        * Matrix.CreateTranslation(centreX, needed);
                    double half = (ink.Right - ink.Left) * OverscoredGlyphScale / 2;
                    ink = new Rect(centreX - half, needed, 2 * half, ink.Height * OverscoredGlyphScale);
                }

                double top = Math.Max(0, Math.Floor(ink.Top - 2 * thickness));
                drawingContext.FillRectangle(brush, new Rect(x + _fallbackOffsetX + Math.Floor(ink.Left), y + top,
                    Math.Ceiling(ink.Right) - Math.Floor(ink.Left), thickness));
            }
        }
        else if (cell.CharacterSet == AplGlyphCharacterSet)
        {
            // One of the 50 code page 310 characters the font lacks: RetroTerm's own drawing.
            geometry = GetAplGlyph((char)cell.Codepoint);
        }
        else if (_ibm3191 && cell.CharacterSet == 0 && cell.Codepoint > 0 && cell.Codepoint <= 0xFFFF
            && RetroTerm.Core.Fonts.Ibm3191Glyphs.TryGet((char)cell.Codepoint, out RetroTerm.Core.Fonts.Ibm3191Glyph? romGlyph)
            && romGlyph != null)
        {
            // A 3270 tab: the character from the IBM 3191's own dots (Ronny, 29 November 2026),
            // whole dots with smoothing off, so every lit dot is the full foreground.
            geometry = null;
            using (drawingContext.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
            {
                DrawRomGlyph(drawingContext, romGlyph, x, y, brush);
            }
        }
        else
        {
            geometry = cell.CharacterSet == SoftFontCharacterSet
                ? GetSoftGlyph(cell.Codepoint)
                : GetGlyph(cell.Codepoint, bold, italic);
            fromSystemFont = cell.CharacterSet != SoftFontCharacterSet;
        }

        if (geometry != null)
        {
            // The outline is built at the origin, so the cell's position is a translation. This is
            // also what lets the double-size line transform in TerminalRenderer compose with it.
            // On a 3270 tab a system-font character is centred in the wider 3191 cell.
            using (drawingContext.PushTransform(Matrix.CreateTranslation(fromSystemFont ? x + _fallbackOffsetX : x, y)))
            {
                // DrawGeometry with an explicit brush, so the colour is applied rather than
                // inherited from the FormattedText the outline came out of. A DUP asterisk that
                // was moved under its bar is drawn smaller and lower inside the cell (above).
                if (overscoredPlacement is Matrix placement)
                {
                    using (drawingContext.PushTransform(placement))
                    {
                        drawingContext.DrawGeometry(brush, null, geometry);
                    }
                }
                else
                {
                    drawingContext.DrawGeometry(brush, null, geometry);
                }
            }
        }

        // Underline and strikethrough are cell ATTRIBUTES, not part of the character's shape, so
        // they stay outside the cache — folding them in would multiply every glyph by four.
        if (cell.Attributes.HasAttribute(CharacterAttributes.Underline))
        {
            // On the IBM 3191 dot font the bar is one dot row, filled like the dots themselves. A
            // one-unit pen line at y + height - 2 is CENTRED on that whole coordinate, so it
            // straddled two dot rows and came out as two rows of 40 per cent green - a smeared
            // bar under crisp letters (measured 30 November 2026, Ibm3270UnderscoreRenderTests).
            if (DrawsIbm3191)
            {
                drawingContext.FillRectangle(brush, new Rect(x, y + _charHeight - 2, _charWidth, 1));
            }
            else
            {
                // The system font: the same fault. A cell's top is often a fraction of a pixel
                // (the row times a fractional cell height), so the pen line landed between two
                // pixel rows and came out as two dim rows - measured 30 November 2026 as two rows
                // of (25,102,25) for the 3279's green (50,205,50) in Ibm3270UnderscoreRenderTests.
                // One whole DEVICE pixel row. The screen is drawn under the fit-to-window scale
                // (TerminalRenderer.Render), so a row rounded before that scale still lands a
                // fraction off a device pixel, more so further down the screen. Measured
                // 30 November 2026: rounding without the scale left (46,191,46) over (1,8,1) on
                // row 4, and cell edges at fractional x left seams down to (34,140,34) where two
                // cells' soft edges met. Snapped with the scale, as PaintRowBackgrounds snaps the
                // cell backgrounds, every pixel of the bar is the full colour.
                double s = DeviceScale;
                double underlineY = Math.Round((y + _charHeight - 2) * s) / s;
                double left = Math.Round(x * s) / s;
                double right = Math.Round((x + _charWidth) * s) / s;
                drawingContext.FillRectangle(brush, new Rect(left, underlineY, right - left, 1 / s));
            }
        }

        if (cell.Attributes.HasAttribute(CharacterAttributes.Strikethrough))
        {
            var pen = new Pen(brush, 1);
            var strikeY = y + _charHeight / 2;
            drawingContext.DrawLine(pen, new Point(x, strikeY), new Point(x + _charWidth, strikeY));
        }
    }

    /// <summary>
    /// The 3270 programmed symbols the host loaded, when this terminal has any.
    /// </summary>
    /// <remarks>
    /// The emulator's own store, handed over once like <see cref="SoftFont"/>: the store swaps
    /// each set in whole after a Load PS, so the renderer never needs telling.
    /// </remarks>
    public RetroTerm.Core.Fonts.DotSymbolStore? DotSymbols { get; set; }

    /// <summary>
    /// The TDV character-generator ROM of this tab's terminal, when it is a TDV 2200 or 2215.
    /// </summary>
    /// <remarks>
    /// Used only for ROM pictures that have no Unicode character
    /// (RetroTerm.Core.Terminal.Emulators.TDV.TdvCharacterGenerator): those are drawn from the ROM
    /// dots. Everything else in a TDV tab is drawn from the system font by its Unicode character.
    /// </remarks>
    public RetroTerm.Core.Fonts.FontBase? TdvRomFont { get; set; }

    /// <summary>
    /// Whether the terminal font, or any installed font the system would fall back to, has a
    /// glyph for a character. Asked once per character and remembered.
    /// </summary>
    private readonly Dictionary<uint, bool> _fontHas = new Dictionary<uint, bool>();

    /// <summary>
    /// True when some font can draw the character, so a TDV ROM cell can use the font.
    /// </summary>
    /// <param name="codepoint">
    /// The character.
    /// </param>
    /// <returns>
    /// False when no installed font has it.
    /// </returns>
    private bool AnyFontHas(uint codepoint)
    {
        if (_fontHas.TryGetValue(codepoint, out bool known))
        {
            return known;
        }

        bool has = _typeface.GlyphTypeface.CharacterToGlyphMap.ContainsGlyph((int)codepoint)
            || FontManager.Current.TryMatchCharacter((int)codepoint, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal,
                _typeface.FontFamily.Name, System.Globalization.CultureInfo.CurrentCulture, out _);
        _fontHas[codepoint] = has;
        return has;
    }

    /// <summary>
    /// Draws a TDV ROM glyph scaled to the cell, one rectangle per run of lit dots in a row.
    /// </summary>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="font">
    /// The terminal's ROM.
    /// </param>
    /// <param name="cell">
    /// The cell; its font number and ROM code address the glyph.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground.
    /// </param>
    private void DrawTdvRomGlyph(DrawingContext drawingContext, RetroTerm.Core.Fonts.FontBase font, TerminalCell cell, double x, double y, IBrush brush)
    {
        ushort[]? rows = font.GetFontBits(RetroTerm.Core.Terminal.Emulators.TDV.TdvCharacterGenerator.RomCode(cell), cell.FontNumber);
        if (rows == null)
        {
            return;
        }

        int width = font.Width;
        int height = font.HeightToUse > 0 ? font.HeightToUse : font.Height;
        double dotWidth = _charWidth / width;
        double dotHeight = _charHeight / height;
        for (int row = 0; row < height && row < rows.Length; row++)
        {
            int bits = rows[row];
            int column = 0;
            while (column < width)
            {
                // Most significant bit first, as BitmapFontRenderer reads the same ROM.
                if ((bits & (1 << (width - 1 - column))) == 0)
                {
                    column++;
                    continue;
                }

                int start = column;
                while (column < width && (bits & (1 << (width - 1 - column))) != 0)
                {
                    column++;
                }

                FillDots(drawingContext, brush, x, y, dotWidth, dotHeight, start, column, row);
            }
        }
    }

    /// <summary>
    /// The store generation <see cref="_planeBrushes"/> were built from: the plane colours can
    /// change with it.
    /// </summary>
    private int _dotGeneration = -1;

    /// <summary>
    /// One brush per plane mask, rebuilt with the cache.
    /// </summary>
    private readonly IBrush?[] _planeBrushes = new IBrush?[8];

    /// <summary>
    /// Draws a 3270 programmed symbol from the dots the host loaded (Load PS, GA23-0059-4
    /// p. 5-18 to 5-33).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The slot is scaled to the cell, the way <see cref="BuildSoftGlyph"/> scales a DECDLD
    /// character: RetroIO's slot is SDW x SDH (9 x 16 by default), the cell is whatever this font
    /// draws, and a symbol should be the size of the text around it.
    /// </para>
    /// <para>
    /// Colour (p. 5-24): "when shown the planes are ORed per dot", so a dot of a triple-plane set
    /// shows the 3270 colour X'F0' + mask - mask 1 blue (X'F1'), 2 red, 3 pink, 4 green, 5
    /// turquoise, 6 yellow, 7 white - in the emulator's colours for those values. A single-plane
    /// set is on or off and drawn in the cell's colour. One shape per colour, so a symbol in three
    /// colours is three fills.
    /// </para>
    /// </remarks>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="codepoint">
    /// The cell's codepoint, from DotSymbolStore.CodepointFor.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell, in pixels.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell, in pixels.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground, for a single-plane set.
    /// </param>
    private void DrawDotSymbol(DrawingContext drawingContext, uint codepoint, double x, double y, IBrush brush)
    {
        var store = DotSymbols;
        if (store == null || !RetroTerm.Core.Fonts.DotSymbolStore.TrySplit(codepoint, out int setNumber, out byte code))
        {
            return;
        }

        var set = store.Get(setNumber);
        if (set == null)
        {
            return;
        }

        int generation = store.Generation;
        if (generation != _dotGeneration)
        {
            for (int i = 0; i < _planeBrushes.Length; i++)
            {
                _planeBrushes[i] = null;
            }

            _dotGeneration = generation;
        }

        // Each run of dots of one colour is filled as a rectangle whose edges are snapped to
        // whole pixels in SCREEN coordinates, as DrawEdgeBars does. The cell is a fractional
        // number of pixels wide (Consolas), and unsnapped edges left a dim seam between two
        // symbols side by side (seen in images\rendered\ibm3270-programmed-symbol.png, 28
        // November 2026), where a 3270 shows one solid shape. So no cached geometry here: a shape
        // built at the origin and moved to a fractional x cannot be snapped.
        // A single-plane set: every lit dot counts as one colour, the cell's.
        int firstMask = set.TriplePlane ? 1 : 0;
        int lastMask = set.TriplePlane ? 7 : 0;
        double dotWidth = _charWidth / set.Width;
        double dotHeight = _charHeight / set.Height;
        for (int mask = firstMask; mask <= lastMask; mask++)
        {
            IBrush fill = brush;
            if (set.TriplePlane)
            {
                fill = _planeBrushes[mask] ??= PlaneBrush(store.PlaneColour(mask));
            }

            for (int row = 0; row < set.Height; row++)
            {
                double top = Math.Round(y + (row * dotHeight));
                double bottom = Math.Round(y + ((row + 1) * dotHeight));
                int column = 0;
                while (column < set.Width)
                {
                    if (!DotMatches(set.GetDot(code, column, row), mask))
                    {
                        column++;
                        continue;
                    }

                    int runStart = column;
                    while (column < set.Width && DotMatches(set.GetDot(code, column, row), mask))
                    {
                        column++;
                    }

                    double left = Math.Round(x + (runStart * dotWidth));
                    double right = Math.Round(x + (column * dotWidth));
                    if (right > left && bottom > top)
                    {
                        drawingContext.FillRectangle(fill, new Rect(left, top, right - left, bottom - top));
                    }
                }
            }
        }
    }

    // A brush for one 3270 colour as the emulator gave it.
    private static IBrush PlaneBrush(RetroTerm.Core.Terminal.Buffer.TerminalColor colour)
    {
        (byte r, byte g, byte b) = colour.ToRgb();
        return new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
    }

    // Mask 0 means "any lit dot" (a single-plane set); else the dot's mask must be exactly it.
    private static bool DotMatches(byte dot, int mask) => mask == 0 ? dot != 0 : dot == mask;

    /// <summary>
    /// The character-set number that marks a cell as coming from the downloaded set.
    /// </summary>
    private const byte SoftFontCharacterSet =
        RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SoftFontCharacterSet;

    /// <summary>
    /// The character-set number that marks a cell as drawn with lines on its edges.
    /// </summary>
    private const byte EdgeBarCharacterSet =
        RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.EdgeBarCharacterSet;

    /// <summary>
    /// The character-set number that marks a cell as the 3270 System Operator symbol.
    /// </summary>
    private const byte SystemOperatorSymbolCharacterSet =
        RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SystemOperatorSymbolCharacterSet;

    /// <summary>
    /// The character-set number that marks a cell as one of RetroTerm's own APL drawings.
    /// </summary>
    private const byte AplGlyphCharacterSet =
        RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.AplGlyphCharacterSet;

    /// <summary>
    /// A character drawn with a bar above it, the 3270's DUP and Field Mark pictures.
    /// </summary>
    private const byte OverscoreCharacterSet =
        RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.OverscoreCharacterSet;

    /// <summary>
    /// The size a DUP or Field Mark character is drawn at, against the plain character, when it
    /// sits too high in the cell for the bar to fit above it. GA27-2837-9 fig. 10-1 shows the
    /// DUP asterisk smaller than a plain one but gives no measure; three quarters is our choice,
    /// judged by eye on the rendered picture (30 November 2026).
    /// </summary>
    private const double OverscoredGlyphScale = 0.75;

    /// <summary>
    /// The line width of RetroTerm's own APL drawings: about the stem of the screen font's
    /// letters, so a drawn character has the same weight as a font one beside it.
    /// </summary>
    // In the 3191 cell one dot, the width of every stroke in the ROM's own letters.
    internal double AplLineWidth => _ibm3191 ? 1.0 : Math.Max(1.0, _charWidth * 0.15);

    /// <summary>
    /// Builds (once) the outline of one of RetroTerm's own APL drawings, scaled to this font.
    /// </summary>
    /// <remarks>
    /// Letter units map to pixels this way: x 0 to 1 is the cell width less 12% each side; y 0 is
    /// the top of a capital H, y 1 the baseline. The strokes are widened into filled outlines, so
    /// the drawing goes through the same DrawGeometry call as every font glyph.
    /// </remarks>
    /// <param name="c">
    /// The character.
    /// </param>
    /// <returns>
    /// The outline at the cell origin, or null when the character is not one of the 50.
    /// </returns>
    internal Geometry? GetAplGlyph(char c)
    {
        if (_aplCache.TryGetValue(c, out Geometry? cached))
        {
            return cached;
        }

        ReadOnlySpan<RetroTerm.Core.Fonts.AplStroke> strokes = RetroTerm.Core.Fonts.AplGlyphs.StrokesOf(c);
        if (strokes.Length == 0)
        {
            return null;
        }

        double left = _charWidth * 0.12;
        double width = _charWidth * 0.76;

        // In the 3191's 9 x 16 cell the ROM's letters use displayed columns 1 to 7 and leave 0 and
        // 8 dark; an APL drawing beside them takes the same columns, its strokes centred from 1.5
        // to 7.5, so its ink stays inside the cell as the letters' does.
        if (_ibm3191)
        {
            left = 1.5;
            width = 6;
        }
        double top = _capitalTop;
        double height = _baseline - _capitalTop;
        double line = AplLineWidth;
        var roundPen = new Pen(Brushes.White, line, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        var flatPen = new Pen(Brushes.White, line, lineCap: PenLineCap.Flat);
        var group = new GeometryGroup { FillRule = FillRule.NonZero };

        for (int i = 0; i < strokes.Length; i++)
        {
            RetroTerm.Core.Fonts.AplStroke s = strokes[i];
            Geometry? shape = null;
            IPen pen = roundPen;
            switch (s.Kind)
            {
                case RetroTerm.Core.Fonts.AplStrokeKind.Line:
                    shape = new LineGeometry(
                        new Point(left + (s.X1 * width), top + (s.Y1 * height)),
                        new Point(left + (s.X2 * width), top + (s.Y2 * height)));
                    break;
                case RetroTerm.Core.Fonts.AplStrokeKind.Box:
                    shape = new RectangleGeometry(new Rect(left + (s.X1 * width), top + (s.Y1 * height), s.X2 * width, s.Y2 * height));
                    break;
                case RetroTerm.Core.Fonts.AplStrokeKind.Ellipse:
                    shape = new EllipseGeometry(new Rect(
                        left + ((s.X1 - s.X2) * width), top + ((s.Y1 - s.Y2) * height), 2 * s.X2 * width, 2 * s.Y2 * height));
                    break;
                case RetroTerm.Core.Fonts.AplStrokeKind.Arc:
                    shape = ArcGeometry(left + (s.X1 * width), top + (s.Y1 * height), s.X2 * width, s.Y2 * height, s.Start, s.End);
                    break;
                case RetroTerm.Core.Fonts.AplStrokeKind.Dot:
                    // A filled dot, already a solid shape: added as it is, not widened.
                    double r = line * 0.9;
                    group.Children.Add(new EllipseGeometry(new Rect(left + (s.X1 * width) - r, top + (s.Y1 * height) - r, 2 * r, 2 * r)));
                    continue;
                case RetroTerm.Core.Fonts.AplStrokeKind.CellEdgeLine:
                    // On the cell edge itself, inset by half the line so the whole line is inside
                    // the cell, as DrawEdgeBars keeps the double bars inside it.
                    double half = line / 2;
                    shape = new LineGeometry(
                        new Point(Math.Clamp(s.X1 * _charWidth, half, _charWidth - half), s.Y1 * _charHeight),
                        new Point(Math.Clamp(s.X2 * _charWidth, half, _charWidth - half), s.Y2 * _charHeight));
                    pen = flatPen;
                    break;
            }

            if (shape != null)
            {
                Geometry? widened = shape.GetWidenedGeometry(pen);
                if (widened != null)
                {
                    group.Children.Add(widened);
                }
            }
        }

        _aplCache[c] = group;
        return group;
    }

    // Part of an ellipse as a path of short lines, from `start` to `end` degrees (0 right, 90
    // bottom, y down). Short lines rather than an ArcSegment so the direction and the end points
    // are exactly what the table says, whatever the sweep.
    private static Geometry ArcGeometry(double cx, double cy, double rx, double ry, double start, double end)
    {
        var path = new StreamGeometry();
        using (StreamGeometryContext context = path.Open())
        {
            const int Steps = 24;
            for (int i = 0; i <= Steps; i++)
            {
                double angle = (start + ((end - start) * i / Steps)) * Math.PI / 180.0;
                var point = new Point(cx + (rx * Math.Cos(angle)), cy + (ry * Math.Sin(angle)));
                if (i == 0)
                {
                    context.BeginFigure(point, false);
                }
                else
                {
                    context.LineTo(point);
                }
            }

            context.EndFigure(false);
        }

        return path;
    }

    /// <summary>
    /// Draws one of the IBM pictures of line 25 (<see cref="RetroTerm.Core.Fonts.OiaPictures"/>):
    /// its shapes (<see cref="RetroTerm.Core.Fonts.OiaVectors"/>) drawn at the cell's pixel size.
    /// On a 9 x 16 cell that is exactly the 9 x 16 dot pattern; the paragraphs below are the
    /// history of how the dots were scaled before.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The System Operator symbol was drawn here until 28 November 2026 from rectangles sized as
    /// fractions of the cell (a tenth of the height, a seventh of the width). Ronny asked for IBM's
    /// outline drawing with more dots, on the full 9 x 16 cell, so every picture is now a dot
    /// pattern, and the System Operator symbol is the pattern he gave.
    /// </para>
    /// <para>
    /// Which pixels a dot lights is <see cref="RetroTerm.Core.Fonts.OiaPictures.PixelsOfDot"/>:
    /// the pixels whose centres fall inside the dot or, when the cell is narrower than 9 pixels
    /// (Consolas at the usual size is about 7) and no pixel centre does, the one pixel under the
    /// dot's own centre. A first version lit every pixel a dot touched at all, and at 7 pixels
    /// wide that closed the gaps: the hole of the boxed 4 and the System Operator's hollow head
    /// filled in (seen in ibm3270-line25-wait.png, 28 November 2026). Every part is a filled rectangle on whole pixels with smoothing off, so
    /// every lit pixel is the full foreground white (the grey edges of the first drawing, seen in
    /// ibm3270-line25-system-operator.png, cannot come back).
    /// </para>
    /// </remarks>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="picture">
    /// Which picture.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell, in pixels.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell, in pixels.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground.
    /// </param>
    private void DrawOiaPicture(DrawingContext drawingContext, RetroTerm.Core.Fonts.OiaPicture picture, double x, double y, IBrush brush)
    {
        // On a 3270 tab the picture is the IBM 3191's own glyph for it (29 November 2026,
        // Ibm3191Glyphs.PictureCode), so line 25 is IBM's dots, aligned the way the ROM aligns them.
        // In the TrueType font too (_ibmLine25Dots): the 9 x 16 dots are scaled to the cell.
        if (_ibmLine25Dots)
        {
            int code = RetroTerm.Core.Fonts.Ibm3191Glyphs.PictureCode(picture);
            RetroTerm.Core.Fonts.Ibm3191Glyph? glyph = code >= 0 ? RetroTerm.Core.Fonts.Ibm3191Glyphs.ByCode((byte)code) : null;
            if (glyph != null)
            {
                DrawRomGlyph(drawingContext, glyph, x, y, brush);
            }

            return;
        }

        double left = Math.Round(x);
        double top = Math.Round(y);
        int width = (int)(Math.Round(x + _charWidth) - left);
        int height = (int)(Math.Round(y + _charHeight) - top);

        // Since 28 November 2026 the picture is drawn from its shapes at the cell's real pixel size
        // (RetroTerm.Core.Fonts.OiaVectors), not by scaling the 9 x 16 dots, so it is sharp at any
        // zoom. Each run of lit pixels in a row is one rectangle on whole pixels.
        bool[] lit = RetroTerm.Core.Fonts.OiaVectors.Pixels(picture, width, height);
        if (lit.Length == 0)
        {
            return;
        }

        for (int row = 0; row < height; row++)
        {
            int column = 0;
            while (column < width)
            {
                if (!lit[(row * width) + column])
                {
                    column++;
                    continue;
                }

                int start = column;
                while (column < width && lit[(row * width) + column])
                {
                    column++;
                }

                drawingContext.FillRectangle(brush, new Rect(left + start, top + row, column - start, 1));
            }
        }
    }
    /// <summary>
    /// Draws one IBM 3191 glyph: its 9 x 16 displayed dots, one dot per cell unit, each run of lit
    /// dots in a row one rectangle. The 9th column follows the glyph's own rule
    /// (<see cref="RetroTerm.Core.Fonts.Ibm3191Glyph.IsLit"/>).
    /// </summary>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="glyph">
    /// The glyph.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground.
    /// </param>
    private void DrawRomGlyph(DrawingContext drawingContext, RetroTerm.Core.Fonts.Ibm3191Glyph glyph, double x, double y, IBrush brush)
    {
        double dotWidth = _charWidth / RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth;
        double dotHeight = _charHeight / RetroTerm.Core.Fonts.Ibm3191Glyphs.CellHeight;
        for (int row = 0; row < RetroTerm.Core.Fonts.Ibm3191Glyphs.CellHeight; row++)
        {
            int column = 0;
            while (column < RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth)
            {
                if (!glyph.IsLit(row, column))
                {
                    column++;
                    continue;
                }

                int start = column;
                while (column < RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth && glyph.IsLit(row, column))
                {
                    column++;
                }

                FillDots(drawingContext, brush, x, y, dotWidth, dotHeight, start, column, row);
            }
        }
    }

    /// <summary>
    /// Fills a run of lit dots (columns start up to but not including end, in one row) on whole
    /// pixels.
    /// </summary>
    /// <remarks>
    /// In the TrueType font the cell is narrower than the ROM's 9 dots, so a dot is a fraction of
    /// a pixel wide (about 1.2 at the usual size). A rectangle with fractional edges, drawn with
    /// smoothing off, lights only the pixels whose centres it covers, so some one-dot strokes lit
    /// no pixel at all: the boxed 4 lost its upright and the A its sides (font-compare
    /// line-25 crops, 29 November 2026). Each dot edge is rounded to a whole pixel instead, and a
    /// dot is never narrower or shorter than one pixel, so every stroke of the glyph stays.
    /// </remarks>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="brush">
    /// The foreground.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell.
    /// </param>
    /// <param name="dotWidth">
    /// One dot's width in the cell.
    /// </param>
    /// <param name="dotHeight">
    /// One dot's height in the cell.
    /// </param>
    /// <param name="start">
    /// First lit column.
    /// </param>
    /// <param name="end">
    /// The column after the last lit one.
    /// </param>
    /// <param name="row">
    /// The row.
    /// </param>
    private static void FillDots(DrawingContext drawingContext, IBrush brush, double x, double y, double dotWidth, double dotHeight, int start, int end, int row)
    {
        double left = Math.Round(x + (start * dotWidth));
        double right = Math.Max(left + 1, Math.Round(x + (end * dotWidth)));
        double top = Math.Round(y + (row * dotHeight));
        double bottom = Math.Max(top + 1, Math.Round(y + ((row + 1) * dotHeight)));
        drawingContext.FillRectangle(brush, new Rect(left, top, right - left, bottom - top));
    }

    /// <summary>
    /// Draws 16 rows of 9 dots ('#' lit) in the 3191 cell, one dot per cell unit, each run of
    /// lit dots in a row one rectangle.
    /// </summary>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="rows">
    /// The rows.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground.
    /// </param>
    private void DrawDotRows(DrawingContext drawingContext, string[] rows, double x, double y, IBrush brush)
    {
        double dotWidth = _charWidth / RetroTerm.Core.Fonts.Ibm3191Glyphs.CellWidth;
        double dotHeight = _charHeight / RetroTerm.Core.Fonts.Ibm3191Glyphs.CellHeight;
        for (int row = 0; row < rows.Length; row++)
        {
            string r = rows[row];
            int column = 0;
            while (column < r.Length)
            {
                if (r[column] != '#')
                {
                    column++;
                    continue;
                }

                int start = column;
                while (column < r.Length && r[column] == '#')
                {
                    column++;
                }

                FillDots(drawingContext, brush, x, y, dotWidth, dotHeight, start, column, row);
            }
        }
    }

    /// <summary>
    /// Draws the lines of an edge-bar cell: U+2551 a line down the left and the right edge,
    /// U+2550 a line along the top and the bottom edge.
    /// </summary>
    /// <remarks>
    /// The shapes of the 3270's code page 310 X'81' and X'82' as GA27-2837-9 fig. 10-41
    /// (p. 10-42) draws them. Each line is one pixel, the width of the underline, and lies inside
    /// the cell, so two cells side by side make a two-pixel bar where they meet, as on the
    /// terminal, where the cell edges of neighbouring characters touch. Any other codepoint draws
    /// nothing, so a wrong marker shows as a blank rather than as a guessed shape.
    /// </remarks>
    /// <param name="drawingContext">
    /// Where to draw.
    /// </param>
    /// <param name="codepoint">
    /// U+2551 or U+2550.
    /// </param>
    /// <param name="x">
    /// Left edge of the cell, in pixels.
    /// </param>
    /// <param name="y">
    /// Top edge of the cell, in pixels.
    /// </param>
    /// <param name="brush">
    /// The cell's foreground.
    /// </param>
    private void DrawEdgeBars(DrawingContext drawingContext, uint codepoint, double x, double y, IBrush brush)
    {
        // Snapped to whole pixels: the cell is a fractional number of pixels wide (Consolas), and
        // a line on a fractional position is smeared over two dim pixel columns (seen in the
        // rendered PNG, 24 November 2026).
        double left = Math.Round(x);
        double right = Math.Round(x + _charWidth);
        double top = Math.Round(y);
        double bottom = Math.Round(y + _charHeight);
        if (codepoint == 0x2551)
        {
            drawingContext.FillRectangle(brush, new Rect(left, top, 1, bottom - top));
            drawingContext.FillRectangle(brush, new Rect(right - 1, top, 1, bottom - top));
        }
        else if (codepoint == 0x2550)
        {
            drawingContext.FillRectangle(brush, new Rect(left, top, right - left, 1));
            drawingContext.FillRectangle(brush, new Rect(left, bottom - 1, right - left, 1));
        }
    }

    /// <summary>
    /// The shape for a downloaded character, built from the bits the host sent.
    /// </summary>
    /// <remarks>
    /// <para><b>Where the character sits in the set</b></para>
    /// A downloaded set covers the printable range, so the first shape the host sent is the
    /// character at 0x20. ASSUMPTION, flagged: DECDLD can describe a 94-character set starting at
    /// 0x21 instead, and its size parameter says which. That parameter is read and not acted on,
    /// so a 94-character set drawn here would be one place out. No host has been available to check
    /// which form is actually sent.
    ///
    /// <para><b>Built the same way the ROM fonts are</b></para>
    /// Consecutive lit pixels in a row become ONE rectangle rather than one each, and the finished
    /// shape is cached - the same two tricks that took the bitmap renderer off a quarter of a
    /// million draw calls per frame.
    /// </remarks>
    /// <param name="codepoint">
    /// The character in the cell.
    /// </param>
    /// <returns>
    /// The shape at the cell origin, or null when the host has not defined that character.
    /// </returns>
    private Geometry? GetSoftGlyph(uint codepoint)
    {
        var font = SoftFont;
        if (font == null) return null;

        // The host redefining the set invalidates every shape built from the old one.
        if (_softFontGeneration != font.Count)
        {
            _softGlyphCache.Clear();
            _softFontGeneration = font.Count;
        }

        int index = (int)codepoint - 0x20;
        if (index < 0) return null;

        if (_softGlyphCache.TryGetValue(index, out var cached)) return cached;

        Geometry? geometry = null;
        if (font.TryGetGlyph(index, out var rows) && font.MatrixWidth > 0 && font.MatrixHeight > 0)
        {
            geometry = BuildSoftGlyph(rows, font.MatrixWidth, font.MatrixHeight);
            GlyphsBuilt++;
        }

        _softGlyphCache[index] = geometry;
        return geometry;
    }

    /// <summary>
    /// Turns a downloaded character's bit rows into a shape that fills the cell.
    /// </summary>
    /// <param name="rows">
    /// One value per pixel row, bit 15 leftmost.
    /// </param>
    /// <param name="matrixWidth">
    /// Width of the host's matrix in pixels.
    /// </param>
    /// <param name="matrixHeight">
    /// Height of the host's matrix in pixels.
    /// </param>
    /// <returns>
    /// The shape, or null when nothing is lit.
    /// </returns>
    private Geometry? BuildSoftGlyph(ushort[] rows, int matrixWidth, int matrixHeight)
    {
        // The host's matrix is scaled to whatever cell this font actually draws in, so a
        // downloaded character is the same size as the text around it rather than the size the
        // host's hardware happened to use.
        double pixelWidth = _charWidth / matrixWidth;
        double pixelHeight = _charHeight / matrixHeight;

        var group = new GeometryGroup();

        for (int row = 0; row < matrixHeight && row < rows.Length; row++)
        {
            ushort bits = rows[row];
            if (bits == 0) continue;

            int column = 0;
            while (column < matrixWidth)
            {
                if ((bits & (0x8000 >> column)) == 0)
                {
                    column++;
                    continue;
                }

                // One rectangle per RUN of lit pixels, not one per pixel.
                int runStart = column;
                while (column < matrixWidth && (bits & (0x8000 >> column)) != 0) column++;

                group.Children.Add(new RectangleGeometry(new Rect(
                    runStart * pixelWidth,
                    row * pixelHeight,
                    (column - runStart) * pixelWidth,
                    pixelHeight)));
            }
        }

        return group.Children.Count > 0 ? group : null;
    }

    /// <summary>
    /// The cached outline for a character, building it on first use.
    /// </summary>
    /// <returns>
    /// The glyph's geometry at the origin, or null when the font produces no outline.
    /// </returns>
    private Geometry? GetGlyph(uint codepoint, bool bold, bool italic)
    {
        long key = codepoint | (bold ? 1L << 32 : 0L) | (italic ? 1L << 33 : 0L);

        if (_glyphCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var built = BuildGlyph(codepoint, bold, italic);
        _glyphCache[key] = built;
        GlyphsBuilt++;
        return built;
    }

    /// <summary>
    /// Shapes one character and extracts its outline at the cell origin.
    /// </summary>
    private Geometry? BuildGlyph(uint codepoint, bool bold, bool italic)
    {
        var text = char.ConvertFromUtf32((int)codepoint);

        var weight = bold ? FontWeight.Bold : FontWeight.Normal;
        var style = italic ? FontStyle.Italic : FontStyle.Normal;
        var typeface = new Typeface(_typeface.FontFamily, style, weight);

        var formattedText = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            _fontSize,
            Brushes.White);

        // Built at (0,0): the draw translates it into place, which is exactly what passing the
        // cell's position here used to do.
        return formattedText.BuildGeometry(new Point(0, 0));
    }
}
