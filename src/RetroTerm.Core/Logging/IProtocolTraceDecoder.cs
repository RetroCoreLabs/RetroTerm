//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Logging;

/// <summary>
/// Turns the bytes of one direction of one session into protocol trace entries.
/// </summary>
/// <remarks>
/// <para>
/// One decoder belongs to one direction of one session and keeps its own state, so a sequence
/// split across two network reads in one tab is never joined to bytes from another tab.
/// </para>
/// </remarks>
public interface IProtocolTraceDecoder
{
    /// <summary>
    /// Decodes one block of bytes, as the session received or sent it.
    /// </summary>
    /// <param name="data">
    /// The bytes. For a record-based stream (IBM 3270, SCS) this is one whole record.
    /// </param>
    void Feed(ReadOnlySpan<byte> data);

    /// <summary>
    /// Forgets anything half decoded.
    /// </summary>
    void Reset();
}

/// <summary>
/// Which of a session's streams a decoder is for.
/// </summary>
public enum TraceStreamKind
{
    /// <summary>
    /// The terminal's own data stream: what the emulator is fed and what it sends.
    /// </summary>
    Terminal = 0,

    /// <summary>
    /// A TN3270E SCS-DATA record for a printer (SNA character string).
    /// </summary>
    ScsPrint = 1
}

/// <summary>
/// Hands back the decoder that understands a terminal's data stream. Every emulator implements
/// it (through TerminalEmulatorBase), so the emulator is the one place that decides what the
/// bytes on its wire mean.
/// </summary>
public interface IProtocolTraceDecoderSource
{
    /// <summary>
    /// Makes a new decoder for one direction of one stream.
    /// </summary>
    /// <param name="direction">
    /// Which way the bytes travel.
    /// </param>
    /// <param name="stream">
    /// Which stream of the session the bytes belong to.
    /// </param>
    /// <param name="emit">
    /// Called with every entry the decoder makes.
    /// </param>
    /// <returns>
    /// The decoder. A new one each call; it is not shared.
    /// </returns>
    IProtocolTraceDecoder CreateTraceDecoder(TraceDirection direction, TraceStreamKind stream, Action<ProtocolTraceEntry> emit);
}
