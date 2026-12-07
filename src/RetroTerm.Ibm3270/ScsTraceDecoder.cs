//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Logging;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// Decodes TN3270E SCS-DATA records (SNA character string, for a 3287 printer) for the
    /// Protocol Monitor: one entry per record, every control and text run as a detail line.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The codes are RetroIO's <see cref="ScsControl"/>, which is GA23-0061-2 p. 2-25 to 2-29,
    /// the only SCS list held under docs\spec. A code below X'40' that is not in it has no source
    /// here, so it is shown as hex with "not decoded" and the entry is marked not known.
    /// </para>
    /// </remarks>
    public sealed class ScsTraceDecoder : IProtocolTraceDecoder
    {
        private readonly TraceDirection _direction;
        private readonly Action<ProtocolTraceEntry> _emit;
        private readonly Func<CodePage> _codePage;

        /// <summary>
        /// Makes a decoder for one direction of one printer session.
        /// </summary>
        /// <param name="direction">
        /// Which way the bytes travel (SCS data comes from the host).
        /// </param>
        /// <param name="emit">
        /// Called with one entry per record.
        /// </param>
        /// <param name="codePage">
        /// Reads the code page the text is in.
        /// </param>
        public ScsTraceDecoder(TraceDirection direction, Action<ProtocolTraceEntry> emit, Func<CodePage> codePage)
        {
            _direction = direction;
            _emit = emit ?? throw new ArgumentNullException(nameof(emit));
            _codePage = codePage ?? throw new ArgumentNullException(nameof(codePage));
        }

        /// <inheritdoc/>
        public void Feed(ReadOnlySpan<byte> data)
        {
            if (data.Length == 0)
            {
                return;
            }

            var record = new TraceRecord(_codePage())
            {
                Mnemonic = "SCS",
                Name = "SCS print data",
                Rendered = "SCS",

                // Its own filter in the Protocol Monitor (SCS print).
                Class = TraceRecordClass.Scs
            };

            int controls = 0;
            int i = 0;
            int textStart = -1;
            while (i < data.Length)
            {
                byte b = data[i];
                if (b >= 0x40)
                {
                    if (textStart < 0)
                    {
                        textStart = i;
                    }

                    i++;
                    continue;
                }

                if (textStart >= 0)
                {
                    record.AddText(data.Slice(textStart, i - textStart), string.Empty);
                    textStart = -1;
                }

                controls++;
                int used = DecodeControl(data.Slice(i), record);
                if (used <= 0)
                {
                    break;
                }

                i += used;
            }

            if (textStart >= 0)
            {
                record.AddText(data.Slice(textStart), string.Empty);
            }

            record.Arguments = controls + (controls == 1 ? " control, " : " controls, ") + record.Chars + " chars";
            _emit(record.ToEntry(_direction, data));
        }

        /// <inheritdoc/>
        public void Reset()
        {
        }

        // Returns the bytes the control used, or 0 when the rest of the record cannot be read.
        private static int DecodeControl(ReadOnlySpan<byte> d, TraceRecord record)
        {
            byte code = d[0];
            switch (code)
            {
                case ScsControl.HorizontalTab: return One(record, "HT Horizontal Tab");
                case ScsControl.VerticalTab: return One(record, "VT Vertical Tab");
                case ScsControl.FormFeed: return One(record, "FF Forms Feed");
                case ScsControl.CarriageReturn: return One(record, "CR Carriage Return");
                case ScsControl.EnablePresentation: return One(record, "ENP Enable Presentation");
                case ScsControl.NewLine: return One(record, "NL New Line");
                case ScsControl.BackSpace: return One(record, "BS Back Space");
                case ScsControl.InterchangeRecordSeparator: return One(record, "IRS Interchange-Record Separator");
                case ScsControl.InhibitPresentation: return One(record, "INP Inhibit Presentation");
                case ScsControl.LineFeed: return One(record, "LF Line Feed");
                case ScsControl.Bell: return One(record, "BEL Bell Function");

                case ScsControl.GraphicEscape:
                    if (d.Length < 2)
                    {
                        return CutShort(record, "GE");
                    }

                    record.Chars++;
                    record.Details.Add("GE Graphic Escape X'" + d[1].ToString("X2") + "' '" + Ibm3270TraceDecoder.Printable(CodePage.Cp310.ToUnicode(d[1])) + "'");
                    return 2;

                case ScsControl.VerticalChannelSelect:
                    if (d.Length < 2)
                    {
                        return CutShort(record, "VCS");
                    }

                    record.Details.Add("VCS Vertical Channel Select, channel X'" + d[1].ToString("X2") + "'");
                    return 2;

                case ScsControl.SetAttribute:
                    if (d.Length < 3)
                    {
                        return CutShort(record, "SA");
                    }

                    record.Details.Add("SA Set Attribute, type X'" + d[1].ToString("X2") + "' value X'" + d[2].ToString("X2") + "'");
                    return 3;

                case ScsControl.Transparent:
                {
                    if (d.Length < 2 || d.Length < 2 + d[1])
                    {
                        return CutShort(record, "TRN");
                    }

                    record.Details.Add("TRN Transparent, " + d[1] + " bytes not scanned for controls: " + Ibm3270TraceDecoder.Hex(d.Slice(2, d[1])));
                    return 2 + d[1];
                }

                case ScsControl.FormatPrefix:
                {
                    if (d.Length < 3)
                    {
                        return CutShort(record, "X'2B'");
                    }

                    string? name = d[1] == ScsControl.SetHorizontalFormat ? "SHF Set Horizontal Format"
                        : d[1] == ScsControl.SetVerticalFormat ? "SVF Set Vertical Format"
                        : d[1] == ScsControl.SetLineDensity ? "SLD Set Line Density"
                        : null;
                    if (name == null)
                    {
                        // Not in the list, so its length is unknown and nothing after it can
                        // be read safely.
                        record.IsKnown = false;
                        record.Details.Add("X'2B" + d[1].ToString("X2") + "' is not in GA23-0061-2 p. 2-25, not decoded; the rest of the record is not decoded: "
                            + Ibm3270TraceDecoder.Hex(d));
                        return 0;
                    }

                    // The count byte includes itself (RetroIO ScsControl remarks).
                    int count = d[2];
                    if (count < 1 || d.Length < 2 + count)
                    {
                        return CutShort(record, name);
                    }

                    record.Details.Add(name + (count > 1 ? ", parameters " + Ibm3270TraceDecoder.Hex(d.Slice(3, count - 1)) : ", no parameters"));
                    return 2 + count;
                }
            }

            record.IsKnown = false;
            record.Details.Add("X'" + code.ToString("X2") + "' is not in the SCS code list (GA23-0061-2 p. 2-25), not decoded");
            return 1;
        }

        private static int One(TraceRecord record, string words)
        {
            record.Details.Add(words);
            return 1;
        }

        private static int CutShort(TraceRecord record, string control)
        {
            record.IsKnown = false;
            record.Details.Add(control + " cut short: the record ends inside it");
            return 0;
        }
    }
}
