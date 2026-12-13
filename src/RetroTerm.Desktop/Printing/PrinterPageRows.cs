//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.Text;

using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// One line of the Traffic page (View, Printers and Jobs): one protocol trace entry of the chosen
/// printer, decoded, with its bytes in hex.
/// </summary>
public sealed class TrafficRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TrafficRow"/> class.
    /// </summary>
    /// <param name="entry">
    /// The trace entry.
    /// </param>
    public TrafficRow(ProtocolTraceEntry entry)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        Time = entry.Timestamp.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        Way = entry.Direction == TraceDirection.Rx ? "IN" : "OUT";
        Decoded = DecodedText(entry);
        Hex = entry.ToHex(64);
    }

    /// <summary>Gets the trace entry.</summary>
    public ProtocolTraceEntry Entry { get; }

    /// <summary>Gets when it came, local time with milliseconds.</summary>
    public string Time { get; }

    /// <summary>Gets IN (from the host) or OUT (to the host).</summary>
    public string Way { get; }

    /// <summary>Gets a value indicating whether it came from the host (badge class).</summary>
    public bool IsIn => Entry.Direction == TraceDirection.Rx;

    /// <summary>Gets a value indicating whether it went to the host (badge class).</summary>
    public bool IsOut => Entry.Direction != TraceDirection.Rx;

    /// <summary>Gets what the bytes mean, as the decoder says.</summary>
    public string Decoded { get; }

    /// <summary>Gets the bytes, in hex.</summary>
    public string Hex { get; }

    private static string DecodedText(ProtocolTraceEntry entry)
    {
        // The printable wire form first (quoted text, ESC[7;3H and so on), then what it is, the way
        // the Protocol Monitor lines up an entry (ProtocolTraceEntry.Format).
        var sb = new StringBuilder();
        if (entry.Rendered.Length > 0) sb.Append(entry.Rendered);
        if (entry.Mnemonic.Length > 0 && !string.Equals(entry.Mnemonic, entry.Rendered, StringComparison.Ordinal))
        {
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(entry.Mnemonic);
        }
        if (entry.Name.Length > 0)
        {
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(entry.Name);
        }

        if (entry.Arguments.Length > 0)
        {
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(entry.Arguments);
        }
        return sb.ToString();
    }
}

/// <summary>
/// One line of the Job log page: a finished job from a printer's print-jobs.log.
/// </summary>
public sealed class JobLogRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JobLogRow"/> class.
    /// </summary>
    /// <param name="line">
    /// The log line.
    /// </param>
    public JobLogRow(PrinterJobLogLine line)
    {
        if (line == null) throw new ArgumentNullException(nameof(line));
        Printer = line.Printer;
        Time = line.Job.LocalTime;
        Number = line.Job.Number;
        Pages = line.Job.Pages;
        Failed = line.Job.Failed;
        EndedBy = line.Job.EndedBy;
        Result = line.Job.Result;
    }

    /// <summary>Gets the printer's name.</summary>
    public string Printer { get; }

    /// <summary>Gets when the job ended.</summary>
    public DateTime Time { get; }

    /// <summary>Gets when the job ended, as text.</summary>
    public string TimeText => Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Gets the job's number in its printer session.</summary>
    public int Number { get; }

    /// <summary>Gets how many pages.</summary>
    public int Pages { get; }

    /// <summary>Gets a value indicating whether it could not be written.</summary>
    public bool Failed { get; }

    /// <summary>Gets a value indicating whether it was written (badge class).</summary>
    public bool IsOk => !Failed;

    /// <summary>Gets OK or FAILED.</summary>
    public string ResultWord => Failed ? "FAILED" : "OK";

    /// <summary>Gets what ended it.</summary>
    public string EndedBy { get; }

    /// <summary>Gets where it went, or why not.</summary>
    public string Result { get; }
}
