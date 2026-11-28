//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

namespace RetroTerm.Core.Fonts
{
    /// <summary>
    /// The line-25 pictures (<see cref="OiaPicture"/>) as shapes - lines, filled outlines and round
    /// dots - drawn at the real pixel size of the cell instead of scaling the 9 x 16 dot patterns.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Asked for by Ronny, 28 November 2026: the pictures were judged right, but at a big cell a
    /// scaled 9 x 16 pattern is blocky. The dot patterns in <see cref="OiaPictures"/> stay the
    /// reference. Every shape here is laid out in the same 9 x 16 dot grid (x 0 to 9 across, y 0 to
    /// 16 down, a dot's centre at column + 0.5, row + 0.5), and drawn on a 9 x 16 pixel cell the
    /// shapes light exactly the pattern's dots - a test checks that for every picture. On a bigger
    /// cell the same shapes are simply drawn bigger, with lines that get thicker with the cell.
    /// </para>
    /// <para>
    /// A pixel is lit when its centre is inside a filled shape or within half a line width of a
    /// line, and not inside an erasing shape (the 4 cut out of the ready box). There is no
    /// smoothing: every lit pixel is the full foreground, as before. A line is never thinner than
    /// one pixel and an erased line never closes up, so the pictures still read on a cell narrower
    /// than 9 pixels.
    /// </para>
    /// </remarks>
    public static class OiaVectors
    {
        private enum Kind : byte
        {
            // A run of straight lines through the points, of the given width in dots.
            Line,

            // A filled outline through the points.
            Fill,

            // A round dot at the first point, of the given radius in dots.
            Dot,
        }

        private readonly struct Shape
        {
            public Shape(Kind kind, double size, bool closed, bool erase, double[] points)
            {
                Kind = kind;
                Size = size;
                Closed = closed;
                Erase = erase;
                Points = points;
            }

            public Kind Kind { get; }

            // Line width, or dot radius, in dots.
            public double Size { get; }

            // A line run that joins its last point back to its first.
            public bool Closed { get; }

            // Clears what is under it instead of lighting it.
            public bool Erase { get; }

            // x, y pairs in dots.
            public double[] Points { get; }
        }

        private static Shape Line(params double[] xy) => new Shape(Kind.Line, 1, false, false, xy);

        private static Shape Loop(params double[] xy) => new Shape(Kind.Line, 1, true, false, xy);

        private static Shape EraseLine(params double[] xy) => new Shape(Kind.Line, 1, false, true, xy);

        private static Shape Fill(params double[] xy) => new Shape(Kind.Fill, 0, true, false, xy);

        private static Shape Rect(double x, double y, double w, double h) => Fill(x, y, x + w, y, x + w, y + h, x, y + h);

        private static Shape Dot(double x, double y) => new Shape(Kind.Dot, 0.5, false, false, new[] { x, y });

        // The outlined box of the Unowned and System Operator pictures: rows 0 and 13, columns 0 and 8.
        private static Shape OutlinedBox() => Loop(0.5, 0.5, 8.5, 0.5, 8.5, 13.5, 0.5, 13.5);

        // The bar under the A and the B: rows 11 and 12, the full width.
        private static Shape OnlineBar() => Rect(0, 11, 9, 2);

        // Each picture, read off its dot pattern in OiaPictures (which is read off GA27-2890-4
        // pp. 2-19 to 2-27 and GA23-0061-2 p. B-2).
        private static readonly Shape[] Ready4 =
        {
            // The solid box, rows 1 to 13.
            Rect(0, 1, 9, 13),

            // The 4 cut out of it: the slant, the upright and the crossbar.
            EraseLine(6.5, 3.5, 2.5, 7.5, 2.5, 8.5, 7.5, 8.5),
            EraseLine(6.5, 3.5, 6.5, 11.5),
        };

        private static readonly Shape[] OnlineA =
        {
            Line(2.5, 9.5, 2.5, 3.5, 4.5, 1.5, 6.5, 3.5, 6.5, 9.5),
            Line(2.5, 6.5, 6.5, 6.5),
            OnlineBar(),
        };

        private static readonly Shape[] OnlineB =
        {
            Line(2.5, 1.5, 2.5, 9.5),
            Line(2.5, 1.5, 5.5, 1.5, 6.5, 2.5, 6.5, 4.5, 5.5, 5.5, 2.5, 5.5),
            Line(5.5, 5.5, 6.5, 6.5, 6.5, 8.5, 5.5, 9.5, 2.5, 9.5),
            OnlineBar(),
        };

        private static readonly Shape[] Unowned =
        {
            OutlinedBox(),
            Line(2.5, 3.5, 3.5, 2.5, 5.5, 2.5, 6.5, 3.5, 6.5, 4.5, 4.5, 6.5, 4.5, 7.5),
            Dot(4.5, 9.5),
        };

        private static readonly Shape[] SystemOperator =
        {
            OutlinedBox(),
            Loop(3.5, 2.5, 5.5, 2.5, 5.5, 4.5, 3.5, 4.5),     // the square head
            Line(4.5, 4.5, 4.5, 9.5),                         // neck and body
            Line(0.5, 6.5, 8.5, 6.5),                         // the arm bar across the box
            Line(1.5, 12.5, 4.5, 9.5, 7.5, 12.5),             // the legs
        };

        // The bold X: two bands two dots wide with flat ends, rows 2 to 11.
        private static readonly Shape[] DoNotEnter =
        {
            Rect(0, 2, 2, 2),
            Fill(0.5, 4, 2.5, 4, 8.5, 10, 6.5, 10),
            Rect(7, 10, 2, 2),
            Rect(7, 2, 2, 2),
            Fill(8.5, 4, 6.5, 4, 0.5, 10, 2.5, 10),
            Rect(0, 10, 2, 2),
        };

        // The clock: a ring of round dots across two cells, and the two hands.
        private static readonly Shape[] ClockLeft =
        {
            Dot(6.5, 2.5), Dot(8.5, 2.5), Dot(3.5, 3.5), Dot(1.5, 4.5), Dot(0.5, 6.5),
            Dot(0.5, 8.5), Dot(1.5, 10.5), Dot(3.5, 11.5), Dot(6.5, 12.5), Dot(8.5, 12.5),
            Line(8.5, 5.5, 8.5, 8.5),                         // the hand pointing up
        };

        private static readonly Shape[] ClockRight =
        {
            Dot(0.5, 2.5), Dot(2.5, 2.5), Dot(5.5, 3.5), Dot(7.5, 4.5), Dot(8.5, 6.5),
            Dot(8.5, 8.5), Dot(7.5, 10.5), Dot(5.5, 11.5), Dot(0.5, 12.5), Dot(2.5, 12.5),
            Line(0.5, 8.5, 3.5, 8.5),                         // the hand pointing right
        };

        private static readonly Shape[] ArrowLeft =
        {
            Line(0.5, 7.5, 8.5, 7.5),
            Fill(-0.3, 7.5, 3, 4.8, 3, 10.2),
        };

        private static readonly Shape[] ArrowRight =
        {
            Line(0.5, 7.5, 8.5, 7.5),
            Fill(9.3, 7.5, 6, 4.8, 6, 10.2),
        };

        private static readonly Shape[] Operator =
        {
            Loop(3.5, 1.5, 5.5, 1.5, 5.5, 3.5, 3.5, 3.5),     // the square head
            Line(4.5, 3.5, 4.5, 8.5),                         // neck and body
            Line(0.5, 5.5, 8.5, 5.5),                         // the arms
            Line(0.5, 12.5, 4.5, 8.5, 8.5, 12.5),             // the legs
        };

        // The "more than" sign: two bands two dots wide meeting at the right.
        private static readonly Shape[] MoreThan =
        {
            Fill(-1, 3, 1, 3, 9, 7, 7, 7),
            Fill(5, 7, 7, 7, 1, 10, -1, 10),
        };

        // The bold caret: two bands and a point.
        private static readonly Shape[] Insert =
        {
            Fill(3.5, 4, 5.5, 4, 1.5, 8, -0.5, 8),
            Fill(5.5, 4, 3.5, 4, 7.5, 8, 9.5, 8),
            Fill(4.5, 2.6, 5.4, 4, 3.6, 4),
        };

        private static Shape[]? ShapesOf(OiaPicture picture)
        {
            switch (picture)
            {
                case OiaPicture.Ready4: return Ready4;
                case OiaPicture.OnlineA: return OnlineA;
                case OiaPicture.OnlineB: return OnlineB;
                case OiaPicture.Unowned: return Unowned;
                case OiaPicture.SystemOperator: return SystemOperator;
                case OiaPicture.DoNotEnter: return DoNotEnter;
                case OiaPicture.ClockLeft: return ClockLeft;
                case OiaPicture.ClockRight: return ClockRight;
                case OiaPicture.ArrowLeft: return ArrowLeft;
                case OiaPicture.ArrowRight: return ArrowRight;
                case OiaPicture.Operator: return Operator;
                case OiaPicture.MoreThan: return MoreThan;
                case OiaPicture.Insert: return Insert;
                default: return null;
            }
        }

        // Pictures already worked out, by picture and cell size: the renderer asks for the same
        // few sizes on every frame.
        private static readonly Dictionary<(OiaPicture, int, int), bool[]> Cache = new Dictionary<(OiaPicture, int, int), bool[]>();
        private static readonly object CacheLock = new object();

        /// <summary>
        /// The pixels a picture lights in a cell of the given size, row by row.
        /// </summary>
        /// <param name="picture">
        /// The picture.
        /// </param>
        /// <param name="width">
        /// The cell's width in pixels.
        /// </param>
        /// <param name="height">
        /// The cell's height in pixels.
        /// </param>
        /// <returns>
        /// <paramref name="width"/> times <paramref name="height"/> flags, index y * width + x,
        /// true for a lit pixel; empty for a picture with no shapes or an empty cell. The array is
        /// shared: do not change it.
        /// </returns>
        public static bool[] Pixels(OiaPicture picture, int width, int height)
        {
            Shape[]? shapes = ShapesOf(picture);
            if (shapes == null || width <= 0 || height <= 0)
            {
                return Array.Empty<bool>();
            }

            lock (CacheLock)
            {
                if (Cache.TryGetValue((picture, width, height), out bool[]? known))
                {
                    return known;
                }
            }

            bool[] lit = Draw(shapes, width, height);
            lock (CacheLock)
            {
                Cache[(picture, width, height)] = lit;
            }

            return lit;
        }

        private static bool[] Draw(Shape[] shapes, int width, int height)
        {
            var lit = new bool[width * height];
            double sx = width / (double)OiaPictures.Width;     // pixels per dot across
            double sy = height / (double)OiaPictures.Height;   // pixels per dot down
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    // The pixel's centre, in pixels and in dots.
                    double cx = px + 0.5;
                    double cy = py + 0.5;
                    double dx = cx / sx;
                    double dy = cy / sy;
                    bool on = false;
                    for (int s = 0; s < shapes.Length; s++)
                    {
                        Shape shape = shapes[s];
                        bool inside = shape.Kind switch
                        {
                            Kind.Fill => InsideOutline(shape.Points, dx, dy),
                            Kind.Dot => NearDot(shape, cx, cy, sx, sy),
                            _ => NearLine(shape, cx, cy, sx, sy),
                        };
                        if (inside)
                        {
                            on = !shape.Erase;
                        }
                    }

                    lit[(py * width) + px] = on;
                }
            }

            return lit;
        }

        // Even-odd test of a point against a closed outline, all in dots.
        private static bool InsideOutline(double[] xy, double x, double y)
        {
            bool inside = false;
            int n = xy.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = xy[2 * i];
                double yi = xy[(2 * i) + 1];
                double xj = xy[2 * j];
                double yj = xy[(2 * j) + 1];
                if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi) / (yj - yi)) + xi)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        // Half a line's width in pixels: its width in dots at the cell's smaller scale, and never
        // less than half a pixel, so a line is at least one pixel thick in any cell. The tiny
        // margin makes a pixel centre exactly half a pixel away count as on the line.
        private static double HalfWidth(double dots, double sx, double sy)
        {
            return Math.Max(0.5, dots * 0.5 * Math.Min(sx, sy)) + 1e-9;
        }

        // A round dot, measured in pixels.
        private static bool NearDot(Shape shape, double cx, double cy, double sx, double sy)
        {
            double r = HalfWidth(shape.Size * 2, sx, sy);
            double ddx = cx - (shape.Points[0] * sx);
            double ddy = cy - (shape.Points[1] * sy);
            return (ddx * ddx) + (ddy * ddy) <= r * r;
        }

        // Whether a pixel centre is within half a line width of any segment of the run, in pixels.
        private static bool NearLine(Shape shape, double cx, double cy, double sx, double sy)
        {
            double half = HalfWidth(shape.Size, sx, sy);
            double[] xy = shape.Points;
            int n = xy.Length / 2;
            int segments = shape.Closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % n;
                if (SegmentDistanceSquared(cx, cy, xy[2 * i] * sx, xy[(2 * i) + 1] * sy, xy[2 * j] * sx, xy[(2 * j) + 1] * sy) <= half * half)
                {
                    return true;
                }
            }

            return false;
        }

        private static double SegmentDistanceSquared(double px, double py, double ax, double ay, double bx, double by)
        {
            double vx = bx - ax;
            double vy = by - ay;
            double length = (vx * vx) + (vy * vy);
            double t = length == 0 ? 0 : (((px - ax) * vx) + ((py - ay) * vy)) / length;
            t = Math.Max(0, Math.Min(1, t));
            double qx = ax + (t * vx) - px;
            double qy = ay + (t * vy) - py;
            return (qx * qx) + (qy * qy);
        }
    }
}
