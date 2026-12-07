//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Input;

/// <summary>
/// Offers one TDV key to the TDV 2200 graphics board, which takes every key while its cross-hair
/// is up. A key surface calls it before sending anything; it is
/// <see cref="Session.TerminalSession.TryGiveKeyToGraphicsBoard"/> of the surface's session.
/// </summary>
/// <param name="gridPosition">
/// The TDV key's grid position.
/// </param>
/// <param name="shift">
/// True when Shift is held.
/// </param>
/// <param name="ctrl">
/// True when Ctrl is held.
/// </param>
/// <returns>
/// True when the board took the key, so nothing must go to the host.
/// </returns>
public delegate bool GraphicsBoardKeyTaker(string gridPosition, bool shift, bool ctrl);
