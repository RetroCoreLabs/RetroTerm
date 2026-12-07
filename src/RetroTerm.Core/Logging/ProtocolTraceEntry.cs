//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;

namespace RetroTerm.Core.Logging;

/// <summary>
/// Direction of a traced item relative to the terminal.
/// </summary>
public enum TraceDirection
{
    /// <summary>
    /// Host to terminal (received).
    /// </summary>
    Rx = 0,

    /// <summary>
    /// Terminal to host (sent).
    /// </summary>
    Tx = 1
}

/// <summary>
/// What kind of item a trace entry represents.
/// </summary>
public enum TraceKind
{
    /// <summary>
    /// A whole network read or write, before decoding. Shown in the raw pane.
    /// </summary>
    RawBlock = 0,

    /// <summary>
    /// A run of printable characters.
    /// </summary>
    Text = 1,

    /// <summary>
    /// A single C0/C1 control character.
    /// </summary>
    Control = 2,

    /// <summary>
    /// An ESC or CSI escape sequence.
    /// </summary>
    Sequence = 3,

    /// <summary>
    /// An OSC or DCS string.
    /// </summary>
    StringCommand = 4,

    /// <summary>
    /// A telnet protocol command (IAC ...).
    /// </summary>
    Telnet = 5,

    /// <summary>
    /// A session marker such as connect/disconnect.
    /// </summary>
    Marker = 6,

    /// <summary>
    /// One whole record of a record-based data stream (an IBM 3270 or SCS record), with its
    /// parts listed in <see cref="ProtocolTraceEntry.Details"/>.
    /// </summary>
    Record = 7,

    /// <summary>
    /// A message from the emulator's own data stream parser about the record just before it
    /// (for a 3270: something the host sent that the 3270 model rejects or has not built). Always
    /// marked not known, so it stands out as a warning.
    /// </summary>
    ParserMessage = 8
}

/// <summary>
/// What a <see cref="TraceKind.Record"/> entry is, so the Protocol Monitor can offer a filter per
/// kind of record (writes, reads, structured fields, keyboard replies, printer data).
/// </summary>
public enum TraceRecordClass
{
    /// <summary>
    /// Not a record, or a record the decoder could not place.
    /// </summary>
    None = 0,

    /// <summary>
    /// A host write: Write, Erase/Write, Erase/Write Alternate or Erase All Unprotected, or text
    /// sent in SSCP-LU mode.
    /// </summary>
    Write = 1,

    /// <summary>
    /// A host read command: Read Buffer, Read Modified, Read Modified All, or No Operation.
    /// </summary>
    Read = 2,

    /// <summary>
    /// Structured fields, either way: Write Structured Field from the host, or an inbound record
    /// with the Structured Field AID (query replies, IND$FILE transfer data).
    /// </summary>
    StructuredField = 3,

    /// <summary>
    /// What the terminal sends when a key is pressed: the AID, the cursor address and the
    /// modified fields.
    /// </summary>
    Aid = 4,

    /// <summary>
    /// An SCS (printer) data record.
    /// </summary>
    Scs = 5
}

/// <summary>
/// One decoded item in the protocol trace: either a raw network block, or a single
/// sequence / control / text run extracted from the wire.
/// </summary>
public sealed class ProtocolTraceEntry
{
    /// <summary>
    /// Unique, strictly increasing id assigned when the entry enters the trace.
    /// NEVER reused and NEVER reset — not even by Clear — so an MCP client can poll
    /// incrementally with "give me entries with Id >= N" across the whole app run.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Wall-clock time the item was traced.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Whether the item was received or sent.
    /// </summary>
    public TraceDirection Direction { get; set; }

    /// <summary>
    /// What kind of item this is.
    /// </summary>
    public TraceKind Kind { get; set; }

    /// <summary>
    /// The exact bytes of this item as they appeared on the wire.
    /// </summary>
    public byte[] Bytes { get; set; } = Array.Empty<byte>();

    /// <summary>
    /// Short mnemonic, e.g. "CUP". Empty for raw blocks and text runs.
    /// </summary>
    public string Mnemonic { get; set; } = string.Empty;

    /// <summary>
    /// Full name, e.g. "Cursor Position".
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Decoded arguments, e.g. "row=7 col=3".
    /// </summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>
    /// Printable wire form, e.g. <c>ESC[7;3H</c>, or a quoted run for text.
    /// </summary>
    public string Rendered { get; set; } = string.Empty;

    /// <summary>
    /// False when the decoder did not recognise the sequence.
    /// </summary>
    public bool IsKnown { get; set; } = true;

    /// <summary>
    /// The name of the session (the tab title) the item came from, or empty when it was traced
    /// without a session.
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>
    /// A number that tells sessions apart even when two tabs have the same title. 0 when the
    /// item was traced without a session.
    /// </summary>
    public long SessionId { get; set; }

    /// <summary>
    /// The parts of a <see cref="TraceKind.Record"/> entry, one line each, in the order they are
    /// in the record: the command or AID, every order, every text run, every structured field.
    /// A line that starts with spaces belongs to the line above it. Empty for every other kind.
    /// </summary>
    public string[] Details { get; set; } = Array.Empty<string>();

    /// <summary>
    /// What kind of record a <see cref="TraceKind.Record"/> entry is. <see cref="TraceRecordClass.None"/>
    /// for every other kind.
    /// </summary>
    public TraceRecordClass RecordClass { get; set; }

    /// <summary>
    /// Arrow marker used in the log line.
    /// </summary>
    public string DirectionTag => Direction == TraceDirection.Rx ? "RX" : "TX";

    /// <summary>
    /// The bytes rendered as space separated uppercase hex, truncated for long runs.
    /// </summary>
    /// <param name="maxBytes">
    /// Maximum bytes to render before truncating.
    /// </param>
    /// <returns>
    /// The hex string.
    /// </returns>
    public string ToHex(int maxBytes = 24)
    {
        if (Bytes.Length == 0)
            return string.Empty;

        var sb = new StringBuilder(maxBytes * 3 + 16);
        LogEntry.AppendHex(sb, Bytes, 0, Bytes.Length, maxBytes);
        return sb.ToString();
    }

    /// <summary>
    /// The whole of <see cref="Bytes"/> as hex dump lines, nothing left out, so a record can be
    /// checked byte by byte: each line starts with the offset of its first byte (4 hex digits)
    /// and holds up to <paramref name="bytesPerLine"/> bytes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Used for records (3270, SCS) by the Protocol Monitor, its saved trace and the MCP
    /// trace read. <see cref="ToHex"/> stays short, because it is the one column of the summary
    /// line.
    /// </para>
    /// </remarks>
    /// <param name="bytesPerLine">
    /// Bytes on one line; 32 when not given. Values below 1 are taken as 1.
    /// </param>
    /// <returns>
    /// The lines, such as <c>0000  F5 C3 11 40 40</c>. Empty when there are no bytes.
    /// </returns>
    public string[] HexDumpLines(int bytesPerLine = 32)
    {
        if (Bytes.Length == 0)
            return Array.Empty<string>();

        if (bytesPerLine < 1)
            bytesPerLine = 1;

        int lineCount = (Bytes.Length + bytesPerLine - 1) / bytesPerLine;
        var lines = new string[lineCount];
        var sb = new StringBuilder(8 + bytesPerLine * 3);
        for (int line = 0; line < lineCount; line++)
        {
            int start = line * bytesPerLine;
            int end = start + bytesPerLine < Bytes.Length ? start + bytesPerLine : Bytes.Length;
            sb.Clear();

            // The offset is in hex like the bytes, so "0020" is byte 32 of the record.
            sb.Append(start.ToString("X4"));
            sb.Append(' ');
            for (int i = start; i < end; i++)
            {
                sb.Append(' ').Append(Bytes[i].ToString("X2"));
            }

            lines[line] = sb.ToString();
        }

        return lines;
    }

    /// <summary>
    /// Renders the entry as one aligned protocol-monitor line.
    /// </summary>
    /// <param name="includeHex">
    /// When true, includes the raw hex column.
    /// </param>
    /// <returns>
    /// The formatted line.
    /// </returns>
    public string Format(bool includeHex)
    {
        var sb = new StringBuilder(160);

        sb.Append(Timestamp.ToString("HH:mm:ss.fff"));
        sb.Append("  ");
        sb.Append(DirectionTag);
        sb.Append("  ");

        // Which tab it came from, so two sessions traced at once can be told apart.
        if (Source.Length != 0)
        {
            sb.Append('[').Append(Source).Append("]  ");
        }

        if (includeHex)
        {
            var hex = ToHex();
            sb.Append(hex.Length >= 30 ? hex : hex.PadRight(30));
            sb.Append("  ");
        }

        sb.Append(Rendered.Length >= 18 ? Rendered : Rendered.PadRight(18));
        sb.Append("  ");
        sb.Append(Mnemonic.Length >= 10 ? Mnemonic : Mnemonic.PadRight(10));

        sb.Append(Name);
        if (Arguments.Length != 0)
        {
            if (Name.Length != 0)
                sb.Append(" - ");
            sb.Append(Arguments);
        }

        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string ToString() => Format(includeHex: true);
}
