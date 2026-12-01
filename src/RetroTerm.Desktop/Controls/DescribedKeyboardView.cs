//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using RetroTerm.Core.Terminal.Input.Keyboards;

namespace RetroTerm.Desktop.Controls
{
    /// <summary>
    /// Draws any <see cref="KeyboardDescription"/> and turns clicks into key presses. One control
    /// for every terminal's keyboard (Ronny, 22 November 2026: one window, one shared model).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shift and Alt latch for the next key, as on the TDV keyboard; Lock stays on until pressed
    /// again. The latches live here, not in the terminal, because they belong to the on-screen
    /// keyboard: the physical keyboard has its own Shift.
    /// </para>
    /// <para>
    /// Key colours are the hardware's, so they are fixed and NOT themed (the same rule the
    /// RetroCore UI keeps for LEDs and printed key legends).
    /// </para>
    /// <para>
    /// The IBM keyboards have two colour styles (ThemeManager.IbmKeyboardColourStyle): the
    /// hardware's own colours, or the Colour guide, which colours each key by what it does
    /// (KeyColourGroups). Neither follows the window theme.
    /// </para>
    /// </remarks>
    public sealed class DescribedKeyboardView : Control
    {
        private KeyboardDescription? _description;
        private KeyCap? _pressed;

        /// <summary>
        /// Pixels per key unit.
        /// </summary>
        public const double UnitSize = 46;

        private const double Gap = 3;

        private static readonly IBrush CharacterBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0xD4, 0xC7));
        private static readonly IBrush AttentionBrush = new SolidColorBrush(Color.FromRgb(0x7E, 0x9C, 0xC0));
        private static readonly IBrush EditBrush = new SolidColorBrush(Color.FromRgb(0xA9, 0xA6, 0x9E));
        private static readonly IBrush ModifierBrush = new SolidColorBrush(Color.FromRgb(0x84, 0x81, 0x7A));
        private static readonly IBrush BlankBrush = new SolidColorBrush(Color.FromRgb(0x5E, 0x5C, 0x58));
        private static readonly IBrush LatchedBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x4A));
        private static readonly IBrush PressedBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        private static readonly IBrush LegendBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
        private static readonly IBrush BlankLegendBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xDD, 0xDD));
        private static readonly IBrush FrontLegendBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x3F, 0x8F));
        private static readonly IPen EdgePen = new Pen(new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30)), 1);

        // The KB 3270 Plus colours, picked off Ronny's photo (kb3270plus-native-photo-1.png): the
        // off-white typing keys and the light grey function keys.
        private static readonly IBrush WhiteFaceBrush = new SolidColorBrush(Color.FromRgb(0xEC, 0xEA, 0xE3));
        private static readonly IBrush GreyFaceBrush = new SolidColorBrush(Color.FromRgb(0xC4, 0xC1, 0xB6));

        // The 3278 charcoal (GA27-2890-4: every key that is not a character key), and the blue of
        // the lettering printed on a charcoal key (the double-speed arrows). The manual is a black
        // and white scan, so both shades are chosen to read well, not measured.
        private static readonly IBrush CharcoalFaceBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3C));
        private static readonly IBrush BlueOnCharcoalBrush = new SolidColorBrush(Color.FromRgb(0x6F, 0xA8, 0xFF));

        // The Colour guide style (Ronny, 1 December 2026): keys coloured by what they do. PF keys
        // take the light blue of the KB 3270 Plus blue-PF choice (AttentionBrush); typing keys the
        // KB 3270 Plus off-white; cursor keys its grey. Every face is light enough for the dark
        // legend ink, except unused keys, which stay dark with light legends so they read as
        // "nothing here". The amber is redder than LatchedBrush so a latched Shift is not mistaken
        // for a host key.
        private static readonly IBrush GuideHostBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0x9A, 0x4A));
        private static readonly IBrush GuideEnterBrush = new SolidColorBrush(Color.FromRgb(0x84, 0xC4, 0x7C));
        private static readonly IBrush GuideEditingBrush = new SolidColorBrush(Color.FromRgb(0x6C, 0xC0, 0xB4));
        private static readonly IBrush GuideModifierBrush = new SolidColorBrush(Color.FromRgb(0x9C, 0x99, 0x91));

        /// <summary>
        /// The face colour of each Colour guide group, for the legend strip on the keyboard window.
        /// </summary>
        /// <param name="group">
        /// The group.
        /// </param>
        /// <returns>
        /// The brush the keys of that group are drawn with.
        /// </returns>
        public static IBrush GuideBrush(KeyColourGroup group)
        {
            switch (group)
            {
                case KeyColourGroup.ProgramFunction: return AttentionBrush;
                case KeyColourGroup.Host: return GuideHostBrush;
                case KeyColourGroup.Enter: return GuideEnterBrush;
                case KeyColourGroup.Editing: return GuideEditingBrush;
                case KeyColourGroup.Cursor: return GreyFaceBrush;
                case KeyColourGroup.Modifier: return GuideModifierBrush;
                case KeyColourGroup.Unused: return BlankBrush;
                default: return WhiteFaceBrush;
            }
        }

        // Lamps. Unlit: the dull brown the photo shows. Lit: the orange the seasip drawing
        // (kb3270_keytops.png) marks the Num Lock, ScrLk and Caps Lock lamps with. The photo only
        // shows them unlit, so the lit colour is the drawing's, not a measurement of a real lamp.
        private static readonly IBrush LampOffBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0x55, 0x3A));
        private static readonly IBrush LampOnBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x1A));
        private static readonly IPen LampEdgePen = new Pen(new SolidColorBrush(Color.FromRgb(0x30, 0x28, 0x20)), 1);

        /// <summary>
        /// The lamp radius in pixels.
        /// </summary>
        internal const double LampRadius = 4;
        // The platform's default font. A named list ("Segoe UI, Arial") was not resolved in the
        // rendered test and a colour fallback font drew I, P and the arrows in blue and purple.
        private static readonly Typeface Face = new Typeface(FontFamily.Default);

        /// <summary>
        /// Raised for each key press that does something.
        /// </summary>
        public event OnScreenKeyPressed? KeyPressed;

        /// <summary>
        /// Creates the control.
        /// </summary>
        public DescribedKeyboardView()
        {
            // Grey-scale text smoothing: subpixel smoothing put blue and purple fringes on thin
            // legends (I, L, the arrows) in the rendered image.
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);
        }

        /// <inheritdoc/>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);

            // A keyboard colour chosen in Preferences shows at once on an open keyboard.
            RetroTerm.Desktop.Themes.ThemeManager.Instance.KeyboardColoursChanged += OnKeyboardColoursChanged;
        }

        /// <inheritdoc/>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            RetroTerm.Desktop.Themes.ThemeManager.Instance.KeyboardColoursChanged -= OnKeyboardColoursChanged;
            base.OnDetachedFromVisualTree(e);
        }

        private void OnKeyboardColoursChanged() => InvalidateVisual();

        /// <summary>
        /// The keyboard drawn, or null for none.
        /// </summary>
        public KeyboardDescription? Description
        {
            get => _description;
            set
            {
                _description = value;
                ShiftLatched = false;
                AltLatched = false;
                LockOn = false;
                ScrollLockOn = false;

                // Num Lock starts ON so the number pad types its digits, as it did before Num Lock
                // was a key here. What a real KB 3270 Plus starts with is not in any source held.
                NumLockOn = true;
                _pressed = null;
                InvalidateMeasure();
                InvalidateVisual();
            }
        }

        /// <summary>
        /// Shift is latched for the next key.
        /// </summary>
        public bool ShiftLatched { get; private set; }

        /// <summary>
        /// Alt is latched for the next key.
        /// </summary>
        public bool AltLatched { get; private set; }

        /// <summary>
        /// Lock (shift until pressed again) is on.
        /// </summary>
        public bool LockOn { get; private set; }

        /// <summary>
        /// Num Lock is on: the number pad types digits.
        /// </summary>
        public bool NumLockOn { get; private set; } = true;

        /// <summary>
        /// Scroll Lock is on.
        /// </summary>
        public bool ScrollLockOn { get; private set; }

        /// <summary>
        /// Whether a lamp is lit now: each lamp follows the lock state of this keyboard.
        /// </summary>
        /// <param name="indicator">
        /// The lamp.
        /// </param>
        /// <returns>
        /// True when lit.
        /// </returns>
        public bool IsLit(KeyIndicator indicator)
        {
            switch (indicator)
            {
                case KeyIndicator.CapsLock: return LockOn;
                case KeyIndicator.NumLock: return NumLockOn;
                case KeyIndicator.ScrollLock: return ScrollLockOn;
                default: return false;
            }
        }

        /// <summary>
        /// The centre of a cap's lamp, in this control's coordinates.
        /// </summary>
        /// <param name="cap">
        /// A cap with a lamp.
        /// </param>
        /// <returns>
        /// The centre.
        /// </returns>
        internal static Point LampCentre(KeyCap cap)
        {
            Rect rect = CapRect(cap);
            return new Point(rect.X + (rect.Width * cap.IndicatorX), rect.Y + (rect.Height * cap.IndicatorY));
        }

        /// <summary>
        /// Presses a cap as a click would. For tests and for the pointer handler.
        /// </summary>
        /// <param name="cap">
        /// The cap.
        /// </param>
        public void Press(KeyCap cap)
        {
            switch (cap.Latch)
            {
                case KeyLatch.Shift:
                    ShiftLatched = !ShiftLatched;
                    InvalidateVisual();
                    return;
                case KeyLatch.Alt:
                    AltLatched = !AltLatched;
                    InvalidateVisual();
                    return;
                case KeyLatch.Lock:
                    LockOn = !LockOn;
                    InvalidateVisual();
                    return;
                case KeyLatch.NumLock:
                    NumLockOn = !NumLockOn;
                    InvalidateVisual();
                    return;
                case KeyLatch.ScrollLock:
                    ScrollLockOn = !ScrollLockOn;
                    InvalidateVisual();
                    return;
            }

            bool did = cap.ResolvePress(ShiftLatched || LockOn, AltLatched, !NumLockOn, out string? keyName, out string? text);

            // The latches are for ONE key, whether or not that key did anything.
            ShiftLatched = false;
            AltLatched = false;
            InvalidateVisual();

            if (did)
            {
                KeyPressed?.Invoke(cap, keyName, text);
            }
        }

        /// <summary>
        /// The cap under a point in this control's coordinates, or null.
        /// </summary>
        /// <param name="point">
        /// The point.
        /// </param>
        /// <returns>
        /// The cap, or null.
        /// </returns>
        public KeyCap? HitTest(Point point)
        {
            if (_description == null)
            {
                return null;
            }

            IReadOnlyList<KeyCap> keys = _description.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (CapRect(keys[i]).Contains(point) || (keys[i].TopRowExtendsLeft > 0 && ExtensionRect(keys[i]).Contains(point)))
                {
                    return keys[i];
                }
            }

            return null;
        }

        /// <inheritdoc/>
        protected override Size MeasureOverride(Size availableSize)
        {
            if (_description == null)
            {
                return default;
            }

            return new Size(_description.Width * UnitSize + Gap, _description.Height * UnitSize + Gap);
        }

        /// <inheritdoc/>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            KeyCap? cap = HitTest(e.GetPosition(this));
            if (cap != null)
            {
                _pressed = cap;
                Press(cap);
                e.Handled = true;
            }
        }

        /// <inheritdoc/>
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (_pressed != null)
            {
                _pressed = null;
                InvalidateVisual();
            }
        }

        /// <inheritdoc/>
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (_description == null)
            {
                return;
            }

            IReadOnlyList<KeyCap> keys = _description.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                DrawCap(context, keys[i]);
            }
        }

        private static Rect CapRect(KeyCap cap)
        {
            return new Rect(
                cap.X * UnitSize + Gap,
                cap.Y * UnitSize + Gap,
                cap.Width * UnitSize - Gap,
                cap.Height * UnitSize - Gap);
        }

        // The part of an L-shaped key's first row that reaches left of its body.
        private static Rect ExtensionRect(KeyCap cap)
        {
            return new Rect(
                (cap.X - cap.TopRowExtendsLeft) * UnitSize + Gap,
                cap.Y * UnitSize + Gap,
                (cap.TopRowExtendsLeft + cap.Width) * UnitSize - Gap,
                UnitSize - Gap);
        }

        private void DrawCap(DrawingContext context, KeyCap cap)
        {
            Rect rect = CapRect(cap);
            IBrush fill = FillFor(cap);
            if (cap.TopRowExtendsLeft > 0)
            {
                // An upside-down L (the KB 3270 Plus Return key): one outline round both parts.
                Rect top = ExtensionRect(cap);
                var outline = new StreamGeometry();
                using (StreamGeometryContext g = outline.Open())
                {
                    g.BeginFigure(top.TopLeft, true);
                    g.LineTo(top.TopRight);
                    g.LineTo(rect.BottomRight);
                    g.LineTo(rect.BottomLeft);
                    g.LineTo(new Point(rect.X, top.Bottom));
                    g.LineTo(top.BottomLeft);
                    g.EndFigure(true);
                }

                context.DrawGeometry(fill, EdgePen, outline);
            }
            else
            {
                context.DrawRectangle(fill, EdgePen, rect, 4, 4);
            }

            List<KeyLabel> labels = LayoutLabels(cap, fill);
            for (int i = 0; i < labels.Count; i++)
            {
                labels[i].Draw(context, default);
            }

            if (cap.Indicator != KeyIndicator.None)
            {
                context.DrawEllipse(IsLit(cap.Indicator) ? LampOnBrush : LampOffBrush, LampEdgePen, LampCentre(cap), LampRadius, LampRadius);
            }
        }

        /// <summary>
        /// One legend of a cap, laid out and placed: the text and where its top left goes, in this
        /// control's coordinates. Drawing and the label-fit test both use this, so the test
        /// measures what is drawn.
        /// </summary>
        internal readonly struct KeyLabel
        {
            public KeyLabel(string which, FormattedText text, Point origin)
            {
                Which = which;
                Text = text;
                Origin = origin;
                Stroke = null;
                Fill = null;
                Ink = null;
            }

            public KeyLabel(string which, Geometry? stroke, Geometry? fill, IBrush ink)
            {
                Which = which;
                Text = null;
                Origin = default;
                Stroke = stroke;
                Fill = fill;
                Ink = ink;
            }

            /// <summary>
            /// "main", "top", "front", "topright" or "right".
            /// </summary>
            public string Which { get; }

            /// <summary>
            /// The text, or null for a symbol.
            /// </summary>
            public FormattedText? Text { get; }

            public Point Origin { get; }

            /// <summary>
            /// A symbol's lines (drawn with a pen), already in place.
            /// </summary>
            public Geometry? Stroke { get; }

            /// <summary>
            /// A symbol's solid parts, already in place.
            /// </summary>
            public Geometry? Fill { get; }

            /// <summary>
            /// The symbol's colour.
            /// </summary>
            public IBrush? Ink { get; }

            /// <summary>
            /// Draws the legend, moved by <paramref name="offset"/>. The control and the legend
            /// test both draw through this, so the test measures what is drawn.
            /// </summary>
            public void Draw(DrawingContext context, Vector offset)
            {
                if (Text != null)
                {
                    context.DrawText(Text, Origin + offset);
                    return;
                }

                using (context.PushTransform(Matrix.CreateTranslation(offset.X, offset.Y)))
                {
                    if (Fill != null)
                    {
                        context.DrawGeometry(Ink, null, Fill);
                    }

                    if (Stroke != null)
                    {
                        context.DrawGeometry(null, new Pen(Ink, SymbolLine, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Stroke);
                    }
                }
            }
        }

        // The line width of key symbols, about the stem of the legend letters.
        private const double SymbolLine = 1.6;

        /// <summary>
        /// The key's drawn rectangle in this control's coordinates.
        /// </summary>
        internal static Rect KeyRect(KeyCap cap) => CapRect(cap);

        /// <summary>
        /// Lays out every legend of a cap.
        /// </summary>
        internal static List<KeyLabel> LayoutLabels(KeyCap cap) => LayoutLabels(cap, OriginalFace(cap));

        /// <summary>
        /// Lays out every legend of a cap drawn in <paramref name="face"/>.
        /// </summary>
        internal static List<KeyLabel> LayoutLabels(KeyCap cap, IBrush face)
        {
            Rect rect = CapRect(cap);
            var labels = new List<KeyLabel>(4);

            // White legends on a dark cap: the dark blank keys, and every 3278 charcoal key in the
            // IBM original style. Decided by how light the face is, so a key the Colour guide
            // draws light gets the dark ink whatever its IBM colour (until 1 December 2026 this
            // looked at the role and face only, which knew nothing of colour styles).
            bool darkCap = IsDark(face);
            IBrush ink = darkCap ? BlankLegendBrush : LegendBrush;

            // Blue lettering (GA27-2890-4: the keypunch numbers and the double-speed arrows): the
            // lighter blue on a charcoal cap, the darker on a white one.
            IBrush blue = darkCap ? BlueOnCharcoalBrush : FrontLegendBrush;
            IBrush topInk = cap.BlueTopLegend ? blue : ink;

            // The legends are placed from the outside in, each by its MEASURED size, so none of
            // them can run into another or off the key. Two faults this replaced (found by eye on
            // the 3278, then pinned by EveryLegendsInkFitsItsKeyAndTouchesNoOtherLegend): the front
            // legend got a fixed 14 px strip at 9 pt, so ERASE INPUT and ALT CURSR wrapped to two
            // lines and ran off the bottom of the key; and the main legend was sized by counting
            // characters and moved up a fixed 6 px whatever the front legend took, so CURSR BLINK
            // ran into ALT CURSR.
            double top = rect.Y + 2;
            double bottom = rect.Bottom - 2;
            double inner = rect.Width - 8;

            // Front legend first: ONE line, at the largest size up to 9 pt whose width fits the
            // key, sat on the key's bottom edge. Everything above it is what the others may use.
            // A front SYMBOL (the 3278 Home square) takes the same strip.
            if (cap.FrontSymbol != KeySymbol.None)
            {
                IBrush front = cap.BlueFront ? blue : darkCap ? BlankLegendBrush : LegendBrush;

                // The double-speed arrows are a long line with two heads (p. 2-4, Figure 3-2), so
                // they get a wide, low box; the Home square keeps its square one.
                bool arrow = cap.FrontSymbol == KeySymbol.DoubleSpeedLeft || cap.FrontSymbol == KeySymbol.DoubleSpeedRight;
                double size = 12;
                double wide = arrow ? Math.Min(inner, 28) : size;
                var box = new Rect(rect.X + ((rect.Width - wide) / 2), bottom - size - 2, wide, size);
                labels.Add(Symbol("front", cap.FrontSymbol, box, front));
                bottom = box.Y - 1;
            }
            else if (cap.FrontLegend != null)
            {
                IBrush front = cap.BlueFront ? blue : darkCap ? BlankLegendBrush : LegendBrush;
                FormattedText formatted = OneLine(cap.FrontLegend, 9, front, inner);
                double y = bottom - formatted.Height;
                labels.Add(new KeyLabel("front", formatted, new Point(rect.X + (rect.Width - formatted.Width) / 2, y)));
                bottom = y;
            }

            // Four characters on one cap (the KB 3270 Plus bracket keys): two columns, each with
            // its shifted character over its plain one.
            if (cap.TopRightLegend != null || cap.RightLegend != null)
            {
                double half = (rect.Width - 10) / 2;
                double rightX = rect.X + 5 + half;
                if (cap.TopLegend != null)
                {
                    labels.Add(new KeyLabel("top", OneLine(cap.TopLegend, 11, ink, half), new Point(rect.X + 5, top)));
                }

                if (cap.TopRightLegend != null)
                {
                    labels.Add(new KeyLabel("topright", OneLine(cap.TopRightLegend, 11, ink, half), new Point(rightX, top)));
                }

                FormattedText main = OneLine(cap.Legend, 11, ink, half);
                double lowerY = bottom - main.Height;
                labels.Add(new KeyLabel("main", main, new Point(rect.X + 5, lowerY)));
                if (cap.RightLegend != null)
                {
                    labels.Add(new KeyLabel("right", OneLine(cap.RightLegend, 11, ink, half), new Point(rightX, lowerY)));
                }

                return labels;
            }

            if (cap.TopSymbol != KeySymbol.None)
            {
                // A picture over the words (the KB 3270 Plus Caps Lock: a padlock over "Caps Lock").
                double size = Math.Min(14, (bottom - top) / 2);
                labels.Add(Symbol("top", cap.TopSymbol, new Rect(rect.X + 5, top + 1, size, size), ink));
                top += size + 2;
                if (cap.Legend.Length > 0)
                {
                    FormattedText main = OneLine(cap.Legend, 10, ink, inner - (cap.Indicator != KeyIndicator.None ? 2 * LampRadius + 4 : 0));
                    labels.Add(new KeyLabel("main", main, new Point(rect.X + 5, top + (bottom - top - main.Height) / 2)));
                }
            }
            else if (cap.Symbol != KeySymbol.None)
            {
                // A picture in place of the main legend, centred in the space left; at most 20 px
                // so a wide key does not get a huge picture. A tall key (New Line) keeps it square.
                double size = Math.Min(20, Math.Min(inner, bottom - top - 6));
                var box = new Rect(rect.X + ((rect.Width - size) / 2), top + ((bottom - top - size) / 2), size, size);
                labels.Add(Symbol("main", cap.Symbol, box, ink));
            }
            else if (cap.TopLegend != null)
            {
                FormattedText formatted = OneLine(cap.TopLegend, 11, topInk, inner);
                labels.Add(new KeyLabel("top", formatted, new Point(rect.X + 5, top)));
                top += formatted.Height;
                if (cap.Legend.Length > 0)
                {
                    // Left aligned under the top legend, like the shifted pair on a real cap.
                    FormattedText main = Fitted(cap.Legend, cap.FrontLegend != null ? 11 : 13, ink, inner, bottom - top, TextAlignment.Left);
                    labels.Add(new KeyLabel("main", main, new Point(rect.X + 5, top + (bottom - top - main.Height) / 2)));
                }
            }
            else if (cap.Legend.Length > 0)
            {
                // Centred in the space left between the key's top and the front legend. It may wrap
                // (CURSR BLINK takes two lines) but must fit that space, so the size comes down
                // until the measured block does. A lamp in the top right corner takes its strip.
                double reserve = cap.Indicator != KeyIndicator.None ? 2 * LampRadius + 2 : 0;
                FormattedText main = Fitted(cap.Legend, LegendSize(cap.Legend), ink, inner, bottom - top - reserve, TextAlignment.Center);
                labels.Add(new KeyLabel("main", main, new Point(rect.X + 4, top + reserve + (bottom - top - reserve - main.Height) / 2)));
            }

            return labels;
        }

        // A key symbol drawn into `box` (its lines are kept a half line inside it).
        private static KeyLabel Symbol(string which, KeySymbol symbol, Rect box, IBrush ink)
        {
            var stroke = new StreamGeometry();
            var fill = new StreamGeometry();
            using (StreamGeometryContext s = stroke.Open())
            {
                using (StreamGeometryContext f = fill.Open())
                {
                    double pad = SymbolLine / 2;
                    var inside = box.Deflate(pad);
                    BuildSymbol(symbol, new SymbolPen(s, f, inside));
                }
            }

            return new KeyLabel(which, stroke, fill, ink);
        }

        // Draws symbols in a unit box (0 to 1 both ways, y down) mapped onto a pixel rectangle.
        private readonly struct SymbolPen
        {
            private readonly StreamGeometryContext _stroke;
            private readonly StreamGeometryContext _fill;
            private readonly Rect _box;

            public SymbolPen(StreamGeometryContext stroke, StreamGeometryContext fill, Rect box)
            {
                _stroke = stroke;
                _fill = fill;
                _box = box;
            }

            private Point P(double x, double y) => new Point(_box.X + (x * _box.Width), _box.Y + (y * _box.Height));

            // An open or closed run of lines through the given points (x, y pairs).
            public void Lines(bool closed, params double[] xy)
            {
                _stroke.BeginFigure(P(xy[0], xy[1]), false);
                for (int i = 2; i < xy.Length; i += 2)
                {
                    _stroke.LineTo(P(xy[i], xy[i + 1]));
                }

                _stroke.EndFigure(closed);
            }

            public void Box(double x, double y, double w, double h)
            {
                Lines(true, x, y, x + w, y, x + w, y + h, x, y + h);
            }

            // A filled shape through the points.
            public void Solid(params double[] xy)
            {
                _fill.BeginFigure(P(xy[0], xy[1]), true);
                for (int i = 2; i < xy.Length; i += 2)
                {
                    _fill.LineTo(P(xy[i], xy[i + 1]));
                }

                _fill.EndFigure(true);
            }

            // Part of an ellipse, from `from` to `to` degrees (0 right, 90 bottom), as lines.
            public void Arc(double cx, double cy, double rx, double ry, double from, double to, bool filled = false)
            {
                const int Steps = 20;
                StreamGeometryContext g = filled ? _fill : _stroke;
                for (int i = 0; i <= Steps; i++)
                {
                    double a = (from + ((to - from) * i / Steps)) * Math.PI / 180.0;
                    Point p = P(cx + (rx * Math.Cos(a)), cy + (ry * Math.Sin(a)));
                    if (i == 0)
                    {
                        g.BeginFigure(p, filled);
                    }
                    else
                    {
                        g.LineTo(p);
                    }
                }

                g.EndFigure(filled);
            }
        }

        // Every key symbol, read off GA27-2890-4 Figure 3-2 (at 600 dpi) and Ronny's KB 3270 Plus
        // photo. The figure gives no measures, so the proportions are by eye.
        private static void BuildSymbol(KeySymbol symbol, SymbolPen p)
        {
            switch (symbol)
            {
                case KeySymbol.Print:
                    // Two small boxes joined by a short line (p. 3-37: "Print (two boxes) key").
                    p.Box(0, 0.32, 0.36, 0.36);
                    p.Box(0.64, 0.32, 0.36, 0.36);
                    p.Lines(false, 0.36, 0.5, 0.64, 0.5);
                    break;
                case KeySymbol.Click:
                    // A box with a triangle in it pointing left (p. 3-39).
                    p.Box(0, 0.2, 1, 0.6);
                    p.Lines(true, 0.25, 0.5, 0.62, 0.32, 0.62, 0.68);
                    break;
                case KeySymbol.Padlock:
                    // The shackle, the body, and a keyhole.
                    p.Arc(0.5, 0.45, 0.27, 0.35, 180, 360);
                    p.Lines(false, 0.23, 0.45, 0.23, 0.5);
                    p.Lines(false, 0.77, 0.45, 0.77, 0.5);
                    p.Box(0.1, 0.5, 0.8, 0.5);
                    p.Arc(0.5, 0.7, 0.08, 0.08, 0, 360, filled: true);
                    break;
                case KeySymbol.Shift:
                    p.Lines(true, 0.5, 0.05, 0.95, 0.5, 0.7, 0.5, 0.7, 0.95, 0.3, 0.95, 0.3, 0.5, 0.05, 0.5);
                    break;
                case KeySymbol.NumericShift:
                    p.Lines(true, 0.5, 0.95, 0.95, 0.5, 0.7, 0.5, 0.7, 0.05, 0.3, 0.05, 0.3, 0.5, 0.05, 0.5);
                    break;
                case KeySymbol.Tab:
                    p.Lines(false, 0, 0.5, 0.88, 0.5);
                    p.Solid(0.88, 0.5, 0.6, 0.33, 0.6, 0.67);
                    p.Lines(false, 1, 0.25, 1, 0.75);
                    break;
                case KeySymbol.BackTab:
                    p.Lines(false, 1, 0.5, 0.12, 0.5);
                    p.Solid(0.12, 0.5, 0.4, 0.33, 0.4, 0.67);
                    p.Lines(false, 0, 0.25, 0, 0.75);
                    break;
                case KeySymbol.NewLine:
                    // Down, then left to an arrow head (Figure 3-2).
                    p.Lines(false, 0.9, 0.05, 0.9, 0.75, 0.15, 0.75);
                    p.Solid(0.05, 0.75, 0.32, 0.6, 0.32, 0.9);
                    break;
                case KeySymbol.Home:
                    // A small rounded square with a short mark from its top left corner inward
                    // (Figure 3-2, the front of the Back Tab key; p. 3-30).
                    p.Lines(true, 0.2, 0.05, 0.8, 0.05, 0.95, 0.2, 0.95, 0.8, 0.8, 0.95, 0.2, 0.95, 0.05, 0.8, 0.05, 0.2);
                    p.Lines(false, 0.22, 0.22, 0.45, 0.45);
                    break;
                case KeySymbol.Insert:
                    // A caret over a solid dot (Figure 3-2).
                    p.Lines(false, 0.12, 0.6, 0.5, 0.15, 0.88, 0.6);
                    p.Arc(0.5, 0.68, 0.16, 0.16, 0, 360, filled: true);
                    break;
                case KeySymbol.Delete:
                    // A solid dot struck through with a slash (Figure 3-2).
                    p.Arc(0.45, 0.58, 0.2, 0.2, 0, 360, filled: true);
                    p.Lines(false, 0.8, 0.05, 0.2, 0.95);
                    break;
                case KeySymbol.InsertA:
                    // A caret like a roof over a small a (the photo).
                    p.Lines(false, 0.02, 0.92, 0.5, 0.05, 0.98, 0.92);
                    p.Arc(0.47, 0.68, 0.15, 0.15, 0, 360);
                    p.Lines(false, 0.62, 0.5, 0.62, 0.84);
                    break;
                case KeySymbol.DoubleSpeedLeft:
                    // One line with two solid arrow heads one behind the other at its left end
                    // (GA27-2890-4 p. 2-4 "Double-speed move cursor left", Figure 3-2 key front).
                    p.Lines(false, 0.3, 0.5, 1, 0.5);
                    p.Solid(0, 0.5, 0.25, 0.15, 0.25, 0.85);
                    p.Solid(0.25, 0.5, 0.5, 0.15, 0.5, 0.85);
                    break;
                case KeySymbol.DoubleSpeedRight:
                    // The same, pointing right (p. 2-5).
                    p.Lines(false, 0, 0.5, 0.7, 0.5);
                    p.Solid(1, 0.5, 0.75, 0.15, 0.75, 0.85);
                    p.Solid(0.75, 0.5, 0.5, 0.15, 0.5, 0.85);
                    break;
                case KeySymbol.DeleteA:
                    // A small a struck through (the photo).
                    p.Arc(0.45, 0.62, 0.17, 0.17, 0, 360);
                    p.Lines(false, 0.62, 0.42, 0.62, 0.8);
                    p.Lines(false, 0.85, 0.12, 0.15, 0.95);
                    break;
            }
        }

        // The smallest size a legend is ever drawn at; below this it is not readable anyway.
        private const double MinimumLegendSize = 6;

        // A layout width no legend reaches, so the text is measured on one line at its natural
        // width. Never pass 0 for "no limit": a MaxTextWidth of 0 laid out nothing at all, every
        // top and front legend vanished (seen in the rendered PNG on 24 November 2026).
        private const double UnwrappedWidth = 10000;

        // One line, no wrapping: the largest size up to `size` whose measured width fits.
        private static FormattedText OneLine(string text, double size, IBrush brush, double maxWidth)
        {
            FormattedText formatted = Format(text, size, brush, UnwrappedWidth, TextAlignment.Left);
            while (formatted.Width > maxWidth && size > MinimumLegendSize)
            {
                size -= 0.5;
                formatted = Format(text, size, brush, UnwrappedWidth, TextAlignment.Left);
            }

            return formatted;
        }

        // Wrapped to `maxWidth`: the largest size up to `size` whose measured block fits both the
        // width (a single word wider than the box overflows it, so width is checked too) and the
        // height it is given.
        private static FormattedText Fitted(string text, double size, IBrush brush, double maxWidth, double maxHeight, TextAlignment alignment)
        {
            FormattedText formatted = Format(text, size, brush, maxWidth, alignment);
            while ((formatted.Height > maxHeight || formatted.Width > maxWidth) && size > MinimumLegendSize)
            {
                size -= 0.5;
                formatted = Format(text, size, brush, maxWidth, alignment);
            }

            return formatted;
        }

        private IBrush FillFor(KeyCap cap)
        {
            if (ReferenceEquals(cap, _pressed))
            {
                return PressedBrush;
            }

            if ((cap.Latch == KeyLatch.Shift && ShiftLatched)
                || (cap.Latch == KeyLatch.Alt && AltLatched)
                || (cap.Latch == KeyLatch.Lock && LockOn))
            {
                return LatchedBrush;
            }

            return RestingFace(cap, _description);
        }

        // A face darker than this gets light legends. The measure is the luma of the stored colour
        // values (Rec. 709 weights, no gamma step), 0 black to 1 white. The IBM original faces
        // fall on the same sides as the role rule they replaced: charcoal 0x3A (0.22) and blank
        // 0x5E (0.36) below it, the 0x84 modifier grey (0.51) and everything lighter above it.
        private const double DarkFaceLuminance = 0.4;

        private static bool IsDark(IBrush face)
        {
            if (face is ISolidColorBrush solid)
            {
                Color c = solid.Color;
                double luminance = ((0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B)) / 255.0;
                return luminance < DarkFaceLuminance;
            }

            return false;
        }

        // The face of a key that is not pressed or latched, in the colour style chosen. The style
        // applies to the IBM keyboards (family "IBM"); any other described keyboard keeps its own.
        private static IBrush RestingFace(KeyCap cap, KeyboardDescription? description)
        {
            if (description != null && description.Family == "IBM"
                && RetroTerm.Desktop.Themes.ThemeManager.Instance.IbmKeyboardColourStyle == IbmKeyboardColourStyle.ColourGuide)
            {
                return GuideBrush(KeyColourGroups.Of(cap));
            }

            return OriginalFace(cap);
        }

        // The face in the IBM original style: the keyboard's own colours.
        private static IBrush OriginalFace(KeyCap cap)
        {
            switch (cap.Face)
            {
                case KeyFace.White: return WhiteFaceBrush;
                case KeyFace.Grey: return GreyFaceBrush;
                case KeyFace.Kb3270PlusPf:
                    return RetroTerm.Desktop.Themes.ThemeManager.Instance.Kb3270PlusPfKeysBlue ? AttentionBrush : GreyFaceBrush;
                case KeyFace.Blue: return AttentionBrush;
                case KeyFace.Charcoal: return CharcoalFaceBrush;
            }

            switch (cap.Role)
            {
                case KeyRole.Attention: return AttentionBrush;
                case KeyRole.Edit: return EditBrush;
                case KeyRole.Modifier: return ModifierBrush;
                case KeyRole.Blank: return BlankBrush;
                default: return CharacterBrush;
            }
        }

        // Long legends (FIELD MARK, CURSR SEL) get a smaller size so they fit one key.
        private static double LegendSize(string legend)
        {
            return legend.Length <= 2 ? 15 : legend.Length <= 5 ? 11 : legend.Length <= 9 ? 9 : 8;
        }

        private static FormattedText Format(string text, double size, IBrush brush, double maxWidth, TextAlignment alignment)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush)
            {
                MaxTextWidth = Math.Max(1, maxWidth),
                TextAlignment = alignment,
            };
        }
    }
}
