//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using Avalonia;

namespace RetroTerm.Desktop.Helpers;

/// <summary>
/// Where the virtual keyboard's own window goes when it is snapped under the main window (Ronny,
/// 3 December 2026): its top edge on the main window's bottom edge, centred under it, kept on
/// the screen. All in screen pixels.
/// </summary>
/// <remarks>
/// <para>
/// The keyboard keeps its own width and is centred, rather than stretched to the main window's
/// width: it is a drawing of a real keyboard, and a wider or narrower one would be drawn out of
/// shape. Nothing here changes the main window's or the keyboard's size.
/// </para>
/// <para>
/// When the spot under the main window runs past the bottom of the screen's working area (the
/// screen without the taskbar), the keyboard goes up until its bottom edge is on the working
/// area's bottom edge, over the lower part of the main window, rather than off the screen. The
/// same on the left and right edges.
/// </para>
/// </remarks>
public static class KeyboardSnap
{
    /// <summary>
    /// How near (in screen pixels) the keyboard's top edge must be dropped to the snapped spot,
    /// up, down, left or right, to snap again after it was dragged away.
    /// </summary>
    public const int SnapDistance = 24;

    /// <summary>
    /// How near (in screen pixels, up or down) the keyboard's top edge must be dropped to the
    /// snapped height, anywhere along the main window's bottom edge, to hook on again (Ronny,
    /// 4 December 2026: hitting the exact spot within 24 pixels was too hard).
    /// </summary>
    public const int EdgeDistance = 60;

    /// <summary>
    /// Whether a keyboard window dropped here hooks back on: its top edge within
    /// <see cref="EdgeDistance"/> of the snapped height, and some of it under the main window.
    /// </summary>
    /// <param name="dropped">
    /// The keyboard window's outer edges where it was dropped, in screen pixels.
    /// </param>
    /// <param name="snapped">
    /// Where it would be when snapped (<see cref="Place"/>).
    /// </param>
    /// <param name="main">
    /// The main window's outer edges, in screen pixels.
    /// </param>
    /// <returns>
    /// True when it should hook on; it is then put in the snapped spot, centred.
    /// </returns>
    public static bool IsNearEdge(PixelRect dropped, PixelPoint snapped, PixelRect main)
    {
        bool overlaps = dropped.X < main.Right && dropped.Right > main.X;
        return overlaps && Math.Abs(dropped.Y - snapped.Y) <= EdgeDistance;
    }

    /// <summary>
    /// The keyboard window's top-left corner when snapped.
    /// </summary>
    /// <param name="main">
    /// The main window's outer edges, in screen pixels.
    /// </param>
    /// <param name="keyboard">
    /// The keyboard window's outer size, in screen pixels.
    /// </param>
    /// <param name="workingArea">
    /// The working area of the screen the main window is on, or null when it is not known; then
    /// nothing is kept inside.
    /// </param>
    /// <returns>
    /// The top-left corner.
    /// </returns>
    public static PixelPoint Place(PixelRect main, PixelSize keyboard, PixelRect? workingArea)
    {
        int x = main.X + ((main.Width - keyboard.Width) / 2);
        int y = main.Y + main.Height;
        if (workingArea is PixelRect area)
        {
            if (y + keyboard.Height > area.Bottom) y = area.Bottom - keyboard.Height;
            if (x + keyboard.Width > area.Right) x = area.Right - keyboard.Width;
            if (x < area.X) x = area.X;
            if (y < area.Y) y = area.Y;
        }

        return new PixelPoint(x, y);
    }

    /// <summary>
    /// Whether a keyboard dropped at a spot is near enough to the snapped spot to snap there.
    /// </summary>
    /// <param name="dropped">
    /// Where the keyboard's top-left corner is now.
    /// </param>
    /// <param name="snapped">
    /// Where it would be when snapped (<see cref="Place"/>).
    /// </param>
    /// <returns>
    /// True when both distances are at most <see cref="SnapDistance"/>.
    /// </returns>
    public static bool IsNear(PixelPoint dropped, PixelPoint snapped)
    {
        return Math.Abs(dropped.X - snapped.X) <= SnapDistance && Math.Abs(dropped.Y - snapped.Y) <= SnapDistance;
    }
}
