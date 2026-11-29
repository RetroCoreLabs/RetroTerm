//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal;

/// <summary>
/// Defines the visual style of the cursor
/// </summary>
public enum CursorStyle : byte
{
    /// <summary>
    /// Block cursor (default)
    /// </summary>
    Block,

    /// <summary>
    /// Underline cursor
    /// </summary>
    Underline,

    /// <summary>
    /// Vertical bar/beam cursor
    /// </summary>
    Bar,

    /// <summary>
    /// Blinking block cursor
    /// </summary>
    BlinkingBlock,

    /// <summary>
    /// Blinking underline cursor
    /// </summary>
    BlinkingUnderline,

    /// <summary>
    /// Blinking vertical bar cursor
    /// </summary>
    BlinkingBar,

    /// <summary>
    /// The character under the cursor drawn in reverse: the cell filled with the character's
    /// colour and the character drawn in the background colour. The IBM 3278 alternate cursor,
    /// "a reverse image of the character that is located in the same character position as the
    /// cursor" (GA27-2890-4 p. 2-15). Unlike <see cref="Block"/>, the character stays readable.
    /// </summary>
    ReverseImage,

    /// <summary>
    /// The reverse-image cursor, blinking (the 3278 CURSR BLINK key, GA27-2890-4 p. 3-36).
    /// </summary>
    BlinkingReverseImage
}

