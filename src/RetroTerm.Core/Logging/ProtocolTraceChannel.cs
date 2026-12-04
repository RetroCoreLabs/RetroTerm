//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading;

namespace RetroTerm.Core.Logging;

/// <summary>
/// The protocol trace feed of ONE session: its own decoders for each direction, and its name on
/// every entry it makes.
/// </summary>
/// <remarks>
/// <para><b>Why each session has its own</b></para>
/// Until 29 November 2026 <see cref="ProtocolTracer"/> had one RX and one TX scanner for the
/// whole application. Two tabs traced at once shared the half-finished sequence state, so a
/// sequence split across two reads in one tab could be joined to bytes from the other, and
/// every entry looked the same whichever tab it came from. A 3270 tab was decoded as if it were
/// a TDV terminal.
/// <para><b>The decoder is the emulator's choice</b></para>
/// The decoders come from the session's emulator (<see cref="IProtocolTraceDecoderSource"/>).
/// When the session changes its emulator, the next block is decoded by decoders made by the new
/// one, and the old state is dropped.
/// <para><b>Clear</b></para>
/// <see cref="ProtocolTracer.Clear"/> resets every channel's decoders: each channel compares the
/// tracer's clear count with the one it last saw, so the tracer needs no list of channels.
/// </remarks>
public sealed class ProtocolTraceChannel
{
    private static long _lastSessionId;

    private readonly Func<string> _sourceName;
    private readonly Func<IProtocolTraceDecoderSource?> _decoderSource;
    private readonly object _lock = new object();

    private IProtocolTraceDecoderSource? _decodersFrom;
    private long _clearCount = -1;
    private IProtocolTraceDecoder? _rx;
    private IProtocolTraceDecoder? _tx;
    private IProtocolTraceDecoder? _scsRx;

    /// <summary>
    /// Makes the channel of one session.
    /// </summary>
    /// <param name="sourceName">
    /// Reads the session's name (its tab title) when an entry is made, so a renamed tab shows
    /// its new name from then on.
    /// </param>
    /// <param name="decoderSource">
    /// Reads what makes the decoders (the session's current emulator). Null from it means the
    /// plain ASCII and ECMA-48 decoder with no terminal-specific meanings.
    /// </param>
    public ProtocolTraceChannel(Func<string> sourceName, Func<IProtocolTraceDecoderSource?> decoderSource)
    {
        _sourceName = sourceName ?? throw new ArgumentNullException(nameof(sourceName));
        _decoderSource = decoderSource ?? throw new ArgumentNullException(nameof(decoderSource));
        SessionId = Interlocked.Increment(ref _lastSessionId);
    }

    /// <summary>
    /// The number put on every entry of this channel. Unique for the whole application run.
    /// </summary>
    public long SessionId { get; }

    /// <summary>
    /// Traces a block received from the host, after telnet de-escaping.
    /// </summary>
    /// <param name="data">
    /// The received bytes.
    /// </param>
    public void TraceIncoming(ReadOnlySpan<byte> data) => Trace(TraceDirection.Rx, TraceStreamKind.Terminal, data);

    /// <summary>
    /// Traces one TN3270E SCS-DATA record received from the host, without its TN3270E header.
    /// </summary>
    /// <param name="record">
    /// The SCS bytes.
    /// </param>
    public void TraceIncomingScs(ReadOnlySpan<byte> record) => Trace(TraceDirection.Rx, TraceStreamKind.ScsPrint, record);

    /// <summary>
    /// Traces a block about to be sent to the host, before telnet IAC escaping.
    /// </summary>
    /// <param name="data">
    /// The bytes being sent.
    /// </param>
    public void TraceOutgoing(ReadOnlySpan<byte> data) => Trace(TraceDirection.Tx, TraceStreamKind.Terminal, data);

    /// <summary>
    /// Traces a telnet NOP the connection's keepalive sent (IAC NOP, RFC 854). It goes out under
    /// the session, through the connection's own write path, so it is recorded here as one telnet
    /// entry rather than fed to the terminal decoder, which would read FF F1 as two characters.
    /// </summary>
    /// <param name="bytes">
    /// The bytes sent.
    /// </param>
    public void TraceKeepaliveNop(byte[] bytes)
    {
        if (!ProtocolTracer.Enabled)
        {
            return;
        }

        Stamp(new ProtocolTraceEntry
        {
            Timestamp = DateTime.Now,
            Direction = TraceDirection.Tx,
            Kind = TraceKind.Telnet,
            Bytes = bytes,
            Mnemonic = "IAC NOP",
            Name = "Telnet NOP - keepalive",
            Rendered = "IAC NOP",
            IsKnown = true
        });
    }

    private void Trace(TraceDirection direction, TraceStreamKind stream, ReadOnlySpan<byte> data)
    {
        if (!ProtocolTracer.Enabled || data.Length == 0)
        {
            return;
        }

        string source = _sourceName() ?? string.Empty;

        if (ProtocolTracer.CaptureRawBlocks)
        {
            ProtocolTracer.AppendRawBlock(direction, data, source, SessionId);
        }

        // One decoder is fed at a time: the RX and TX feeds come from different threads (the
        // pump, and a caller sending input), and a decoder's state is not safe to share.
        lock (_lock)
        {
            IProtocolTraceDecoder decoder = DecoderFor(direction, stream);
            decoder.Feed(data);
        }
    }

    private IProtocolTraceDecoder DecoderFor(TraceDirection direction, TraceStreamKind stream)
    {
        IProtocolTraceDecoderSource? from = _decoderSource();
        long clears = ProtocolTracer.ClearCount;
        if (!ReferenceEquals(from, _decodersFrom) || clears != _clearCount)
        {
            // A new emulator, or the trace was cleared: nothing half decoded carries over.
            _decodersFrom = from;
            _clearCount = clears;
            _rx = null;
            _tx = null;
            _scsRx = null;
        }

        if (direction == TraceDirection.Tx)
        {
            return _tx ??= Make(from, direction, stream);
        }

        if (stream == TraceStreamKind.ScsPrint)
        {
            return _scsRx ??= Make(from, direction, stream);
        }

        return _rx ??= Make(from, direction, stream);
    }

    private IProtocolTraceDecoder Make(IProtocolTraceDecoderSource? from, TraceDirection direction, TraceStreamKind stream)
    {
        Action<ProtocolTraceEntry> emit = Stamp;
        return from != null
            ? from.CreateTraceDecoder(direction, stream, emit)
            : new WireScanner(direction, emit);
    }

    // Every entry a decoder makes gets this session's name and number on the way in.
    private void Stamp(ProtocolTraceEntry entry)
    {
        entry.Source = _sourceName() ?? string.Empty;
        entry.SessionId = SessionId;
        ProtocolTracer.Append(entry);
    }
}
