//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators;

/// <summary>
/// An emulator with hardware that runs on a clock of its own, independent of the host's data.
/// </summary>
/// <remarks>
/// The session that owns the emulator calls <see cref="OnPeriodicTick"/> on its session thread
/// every <see cref="TickIntervalMilliseconds"/>, and publishes a new frame when the call says the
/// screen changed. First user: the TDV 2200's TD720 graphics board, whose blinking text mark and
/// cross-hair count NMI ticks (BUGS.md B65).
/// </remarks>
public interface IPeriodicTickSource
{
    /// <summary>
    /// Gets the time between two ticks, in milliseconds.
    /// </summary>
    int TickIntervalMilliseconds { get; }

    /// <summary>
    /// Runs one tick. Called on the session thread only.
    /// </summary>
    /// <returns>
    /// True when the tick changed what is on the screen, so a new frame must be published.
    /// </returns>
    bool OnPeriodicTick();
}
