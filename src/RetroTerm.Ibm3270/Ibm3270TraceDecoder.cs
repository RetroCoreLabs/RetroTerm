//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Logging;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// What the 3270 trace decoder needs to know about the screen a record is for.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Read when each record is decoded, so a code page or screen size changed during the session
    /// is used from the next record on.
    /// </para>
    /// </remarks>
    public interface IIbm3270TraceScreen
    {
        /// <summary>
        /// Gets the columns of the default screen, the one Erase/Write uses.
        /// </summary>
        int DefaultColumns { get; }

        /// <summary>
        /// Gets the columns of the alternate screen, the one Erase/Write Alternate uses.
        /// </summary>
        int AlternateColumns { get; }

        /// <summary>
        /// Gets the columns of the screen as it is now, the one Write and the inbound records use.
        /// </summary>
        int CurrentColumns { get; }

        /// <summary>
        /// Gets the EBCDIC code page the text is read with.
        /// </summary>
        CodePage CodePage { get; }

        /// <summary>
        /// Gets whether the connection is in NVT mode (plain telnet, ASCII), where the stream is
        /// not 3270 at all.
        /// </summary>
        bool NvtMode { get; }

        /// <summary>
        /// Gets whether the session is in SSCP-LU mode, where the host sends plain EBCDIC text
        /// with no 3270 command.
        /// </summary>
        bool SscpLuMode { get; }
    }

    /// <summary>
    /// A screen description that does not change, for a printer and for tests.
    /// </summary>
    public sealed class FixedIbm3270TraceScreen : IIbm3270TraceScreen
    {
        /// <summary>
        /// Makes a description with the same column count for every screen.
        /// </summary>
        /// <param name="columns">
        /// Columns of the default, the alternate and the current screen.
        /// </param>
        /// <param name="codePage">
        /// The code page, or null for CP 037.
        /// </param>
        public FixedIbm3270TraceScreen(int columns, CodePage? codePage = null)
        {
            DefaultColumns = columns;
            AlternateColumns = columns;
            CurrentColumns = columns;
            CodePage = codePage ?? CodePage.Cp037;
        }

        /// <inheritdoc/>
        public int DefaultColumns { get; set; }

        /// <inheritdoc/>
        public int AlternateColumns { get; set; }

        /// <inheritdoc/>
        public int CurrentColumns { get; set; }

        /// <inheritdoc/>
        public CodePage CodePage { get; set; }

        /// <inheritdoc/>
        public bool NvtMode { get; set; }

        /// <inheritdoc/>
        public bool SscpLuMode { get; set; }
    }

    /// <summary>
    /// Decodes IBM 3270 data stream records for the Protocol Monitor: one entry per record, with
    /// every part of it as a detail line.
    /// </summary>
    /// <remarks>
    /// <para><b>The authority</b></para>
    /// GA23-0059-4 (3270 Data Stream Programmer's Reference), as extracted with page numbers in
    /// docs\spec\IBM3270\3270-DATA-STREAM.md, and the code constants in RetroIO
    /// (<see cref="Command3270"/>, <see cref="Order3270"/>, <see cref="Aid"/>,
    /// <see cref="StructuredFieldId"/>). The channel command codes are GA23-0061-2 p. 1-14, from
    /// the same document. The IND$FILE request codes are docs\spec\IBM3270\IND-FILE-TRANSFER.md
    /// section 3.2. A code none of these names is shown as hex with "not decoded", and the entry
    /// is marked not known, never given an invented name.
    /// <para><b>Records, not bytes</b></para>
    /// The TN3270 connection hands the session one whole record per block (it splits on IAC EOR),
    /// so each <see cref="Feed"/> is one record and nothing is carried from one to the next.
    /// <para><b>Hidden fields</b></para>
    /// The decoder shows what it is given. TerminalSession hands it the outbound record after
    /// IHiddenInputRedaction has replaced what was typed into a non-display field, the same copy
    /// every other log gets, so a password never reaches it.
    /// <para><b>Not 3270 at all</b></para>
    /// In NVT mode the stream is plain telnet ASCII and is handed to the ordinary ASCII scanner;
    /// in SSCP-LU mode it is EBCDIC text with no command and is shown as text.
    /// </remarks>
    public sealed class Ibm3270TraceDecoder : IProtocolTraceDecoder
    {
        private readonly TraceDirection _direction;
        private readonly Action<ProtocolTraceEntry> _emit;
        private readonly IIbm3270TraceScreen _screen;
        private WireScanner? _nvt;

        /// <summary>
        /// Makes a decoder for one direction of one 3270 session.
        /// </summary>
        /// <param name="direction">
        /// Rx for the host's outbound records, Tx for the terminal's inbound replies.
        /// </param>
        /// <param name="emit">
        /// Called with one entry per record.
        /// </param>
        /// <param name="screen">
        /// The screen the records are for.
        /// </param>
        public Ibm3270TraceDecoder(TraceDirection direction, Action<ProtocolTraceEntry> emit, IIbm3270TraceScreen screen)
        {
            _direction = direction;
            _emit = emit ?? throw new ArgumentNullException(nameof(emit));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
        }

        /// <inheritdoc/>
        public void Feed(ReadOnlySpan<byte> data)
        {
            if (data.Length == 0)
            {
                return;
            }

            if (_screen.NvtMode)
            {
                _nvt ??= new WireScanner(_direction, _emit);
                _nvt.Feed(data);
                return;
            }

            var record = new TraceRecord(_screen.CodePage);
            if (_screen.SscpLuMode)
            {
                record.Mnemonic = "SSCP-LU";
                record.Name = "SSCP-LU text";

                // From the host it is shown text; from the terminal it is what was typed.
                record.Class = _direction == TraceDirection.Rx ? TraceRecordClass.Write : TraceRecordClass.Aid;
                record.AddText(data, string.Empty);
            }
            else if (_direction == TraceDirection.Rx)
            {
                DecodeOutbound(data, record);
            }
            else
            {
                DecodeInbound(data, record);
            }

            _emit(record.ToEntry(_direction, data));
        }

        /// <inheritdoc/>
        public void Reset()
        {
            _nvt?.Reset();
        }

        /// <summary>
        /// Puts a message from the 3270 parser (RetroIO Display3270's ProtocolError: something
        /// the host sent that the 3270 model rejects or has not built) into the trace, as its own
        /// entry.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The emulator calls this while it handles a record, and the session traces each
        /// record before the emulator gets it, so the message lands right after the record it is
        /// about. It is marked not known, so the Protocol Monitor shows it as a warning.
        /// </para>
        /// </remarks>
        /// <param name="message">
        /// The parser's words, with its manual page.
        /// </param>
        public void AddParserMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            _emit(new ProtocolTraceEntry
            {
                Timestamp = DateTime.Now,
                Direction = _direction,
                Kind = TraceKind.ParserMessage,
                Mnemonic = "PARSER",
                Name = "3270 parser",
                Arguments = message,
                IsKnown = false
            });
        }

        // ---- Host to terminal --------------------------------------------------------------

        private void DecodeOutbound(ReadOnlySpan<byte> data, TraceRecord record)
        {
            byte command = data[0];
            record.Rendered = "X'" + command.ToString("X2") + "'";
            string? channel = null;
            CommandKind kind = CommandOf(command, ref channel, out string mnemonic, out string name);
            record.Mnemonic = mnemonic;
            record.Name = name;
            record.Class = ClassOf(kind);
            if (channel != null)
            {
                record.Details.Add(name + " (" + channel + ")");
            }

            switch (kind)
            {
                case CommandKind.Write:
                case CommandKind.EraseWrite:
                case CommandKind.EraseWriteAlternate:
                {
                    // EW writes on the default screen and EWA on the alternate (p. 3-5);
                    // a Write lands on whichever is shown now.
                    int columns = kind == CommandKind.EraseWrite ? _screen.DefaultColumns
                        : kind == CommandKind.EraseWriteAlternate ? _screen.AlternateColumns
                        : _screen.CurrentColumns;
                    if (data.Length < 2)
                    {
                        // A write with no WCC is a no-op (p. 3-2, 3-6).
                        record.Details.Add("no WCC: the command does nothing (GA23-0059-4 p. 3-2)");
                        record.Arguments = "no WCC";
                        return;
                    }

                    string wcc = WccWords(data[1]);
                    record.Details.Add("WCC X'" + data[1].ToString("X2") + "': " + wcc);
                    DecodeOrders(data.Slice(2), columns, record, string.Empty);
                    record.Arguments = "WCC " + wcc + "; " + record.Summary();
                    return;
                }

                case CommandKind.EraseAllUnprotected:
                    record.Details.Add("clears every unprotected field, resets their MDT, unlocks the keyboard (p. 3-7)");
                    NoteTrailing(data, 1, record);
                    return;

                case CommandKind.ReadBuffer:
                    record.Details.Add("asks for the whole buffer (p. 3-11)");
                    NoteTrailing(data, 1, record);
                    return;

                case CommandKind.ReadModified:
                    record.Details.Add("asks for the modified fields (p. 3-12)");
                    NoteTrailing(data, 1, record);
                    return;

                case CommandKind.ReadModifiedAll:
                    record.Details.Add("asks for every modified field, whatever the AID (p. 3-13)");
                    NoteTrailing(data, 1, record);
                    return;

                case CommandKind.NoOperation:
                    NoteTrailing(data, 1, record);
                    return;

                case CommandKind.WriteStructuredField:
                    DecodeStructuredFields(data.Slice(1), inbound: false, record);
                    record.Arguments = record.JoinFieldNames();
                    return;

                default:
                    record.IsKnown = false;
                    record.Details.Add("X'" + command.ToString("X2") + "' is not a 3270 command in GA23-0059-4 p. 3-2 or GA23-0061-2 p. 1-14, not decoded");
                    record.Arguments = "not decoded";
                    return;
            }
        }

        // Which monitor filter a host command falls under.
        private static TraceRecordClass ClassOf(CommandKind kind)
        {
            switch (kind)
            {
                case CommandKind.Write:
                case CommandKind.EraseWrite:
                case CommandKind.EraseWriteAlternate:
                case CommandKind.EraseAllUnprotected:
                    return TraceRecordClass.Write;
                case CommandKind.ReadBuffer:
                case CommandKind.ReadModified:
                case CommandKind.ReadModifiedAll:
                case CommandKind.NoOperation:
                    return TraceRecordClass.Read;
                case CommandKind.WriteStructuredField:
                    return TraceRecordClass.StructuredField;
            }

            return TraceRecordClass.None;
        }

        private enum CommandKind
        {
            Unknown,
            Write,
            EraseWrite,
            EraseWriteAlternate,
            ReadBuffer,
            ReadModified,
            ReadModifiedAll,
            EraseAllUnprotected,
            WriteStructuredField,
            NoOperation
        }

        // The SNA / TN3270 codes (GA23-0059-4 p. 3-2, Table 3-1; RetroIO Command3270) and the
        // channel codes of a locally attached 3274 (GA23-0061-2 p. 1-14, Figure 1-8). X'0E' is not
        // here: x3270 reads it as Read Modified All, but no manual held here says so
        // (3270-DATA-STREAM.md section 2.1, NOT VERIFIED), so it falls to "not decoded".
        private static CommandKind CommandOf(byte command, ref string? channel, out string mnemonic, out string name)
        {
            switch (command)
            {
                case Command3270.Write: mnemonic = "W"; name = "Write"; return CommandKind.Write;
                case Command3270.EraseWrite: mnemonic = "EW"; name = "Erase/Write"; return CommandKind.EraseWrite;
                case Command3270.EraseWriteAlternate: mnemonic = "EWA"; name = "Erase/Write Alternate"; return CommandKind.EraseWriteAlternate;
                case Command3270.ReadBuffer: mnemonic = "RB"; name = "Read Buffer"; return CommandKind.ReadBuffer;
                case Command3270.ReadModified: mnemonic = "RM"; name = "Read Modified"; return CommandKind.ReadModified;
                case Command3270.ReadModifiedAll: mnemonic = "RMA"; name = "Read Modified All"; return CommandKind.ReadModifiedAll;
                case Command3270.EraseAllUnprotected: mnemonic = "EAU"; name = "Erase All Unprotected"; return CommandKind.EraseAllUnprotected;
                case Command3270.WriteStructuredField: mnemonic = "WSF"; name = "Write Structured Field"; return CommandKind.WriteStructuredField;
            }

            const string Local = "channel code of a local 3274, GA23-0061-2 p. 1-14";
            channel = Local;
            switch (command)
            {
                case 0x01: mnemonic = "W"; name = "Write"; return CommandKind.Write;
                case 0x05: mnemonic = "EW"; name = "Erase/Write"; return CommandKind.EraseWrite;
                case 0x0D: mnemonic = "EWA"; name = "Erase/Write Alternate"; return CommandKind.EraseWriteAlternate;
                case 0x02: mnemonic = "RB"; name = "Read Buffer"; return CommandKind.ReadBuffer;
                case 0x06: mnemonic = "RM"; name = "Read Modified"; return CommandKind.ReadModified;
                case 0x0F: mnemonic = "EAU"; name = "Erase All Unprotected"; return CommandKind.EraseAllUnprotected;
                case 0x11: mnemonic = "WSF"; name = "Write Structured Field"; return CommandKind.WriteStructuredField;
                case 0x03: mnemonic = "NOP"; name = "No Operation"; return CommandKind.NoOperation;
            }

            channel = null;
            mnemonic = "UNKNOWN";
            name = "Unrecognised 3270 command";
            return CommandKind.Unknown;
        }

        // A read command or EAU carries nothing after it; anything that is there is shown.
        private static void NoteTrailing(ReadOnlySpan<byte> data, int from, TraceRecord record)
        {
            if (data.Length > from)
            {
                record.IsKnown = false;
                record.Details.Add((data.Length - from) + " more bytes after the command, not decoded: " + Hex(data.Slice(from)));
            }
        }

        /// <summary>
        /// Describes a Write Control Character in words (GA23-0059-4 p. 3-3, Table 3-2).
        /// </summary>
        /// <param name="wcc">
        /// The WCC byte.
        /// </param>
        /// <returns>
        /// The functions it asks for, comma separated, or "no functions".
        /// </returns>
        public static string WccWords(byte wcc)
        {
            var sb = new StringBuilder(64);
            AppendIf(sb, (wcc & Wcc.Reset) != 0, "reset");
            AppendIf(sb, (wcc & Wcc.StartPrinter) != 0, "start printer");
            AppendIf(sb, (wcc & Wcc.SoundAlarm) != 0, "sound alarm");
            AppendIf(sb, (wcc & Wcc.KeyboardRestore) != 0, "keyboard restore");
            AppendIf(sb, (wcc & Wcc.ResetMdt) != 0, "reset MDT");
            AppendIf(sb, (wcc & 0x30) != 0, "reserved bits X'" + (wcc & 0x30).ToString("X2") + "' set");
            return sb.Length == 0 ? "no functions" : sb.ToString();
        }

        // ---- Orders ------------------------------------------------------------------------

        // Walks orders and data (GA23-0059-4 chapter 4). Adds one detail line per order and per
        // run of text, each prefixed with indent.
        private static void DecodeOrders(ReadOnlySpan<byte> d, int columns, TraceRecord record, string indent)
        {
            int i = 0;
            int textStart = -1;
            while (i < d.Length)
            {
                byte b = d[i];
                if (b >= 0x40 || IsFormatControl(b))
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
                    record.AddText(d.Slice(textStart, i - textStart), indent);
                    textStart = -1;
                }

                int used = DecodeOneOrder(d.Slice(i), columns, record, indent);
                if (used <= 0)
                {
                    return;
                }

                i += used;
            }

            if (textStart >= 0)
            {
                record.AddText(d.Slice(textStart), indent);
            }
        }

        // The codes below X'40' that are data, not orders: stored in the buffer (p. 4-10).
        private static bool IsFormatControl(byte b)
        {
            return b == 0x00 || b == 0x3F || b == 0x1C || b == 0x1E || b == 0x0C || b == 0x0D || b == 0x15 || b == 0x19;
        }

        // Decodes the order at d[0]. Returns the bytes it used, or 0 when the record ends inside
        // it (p. 4-1: a control sequence cut by the end of the chain is ended there).
        private static int DecodeOneOrder(ReadOnlySpan<byte> d, int columns, TraceRecord record, string indent)
        {
            byte order = d[0];
            switch (order)
            {
                case Order3270.StartField:
                    if (d.Length < 2)
                    {
                        return CutShort("SF", record, indent);
                    }

                    record.Fields++;
                    record.Details.Add(indent + "SF X'" + d[1].ToString("X2") + "': " + FieldAttributeWords(d[1]));
                    return 2;

                case Order3270.StartFieldExtended:
                case Order3270.ModifyField:
                {
                    string mnemonic = order == Order3270.StartFieldExtended ? "SFE" : "MF";
                    if (d.Length < 2)
                    {
                        return CutShort(mnemonic, record, indent);
                    }

                    int pairs = d[1];
                    if (d.Length < 2 + (pairs * 2))
                    {
                        return CutShort(mnemonic, record, indent);
                    }

                    if (order == Order3270.StartFieldExtended)
                    {
                        record.Fields++;
                    }

                    var sb = new StringBuilder(64);
                    sb.Append(indent).Append(mnemonic).Append(' ').Append(pairs).Append(pairs == 1 ? " pair" : " pairs");
                    for (int p = 0; p < pairs; p++)
                    {
                        sb.Append(p == 0 ? ": " : "; ");
                        sb.Append(AttributePairWords(d[2 + (p * 2)], d[3 + (p * 2)], record));
                    }

                    record.Details.Add(sb.ToString());
                    return 2 + (pairs * 2);
                }

                case Order3270.SetBufferAddress:
                    if (d.Length < 3)
                    {
                        return CutShort("SBA", record, indent);
                    }

                    record.Addresses++;
                    record.Details.Add(indent + "SBA " + AddressBytes(d[1], d[2]) + ": " + AddressWords(d[1], d[2], columns, record));
                    return 3;

                case Order3270.SetAttribute:
                    if (d.Length < 3)
                    {
                        return CutShort("SA", record, indent);
                    }

                    record.Details.Add(indent + "SA " + AttributePairWords(d[1], d[2], record));
                    return 3;

                case Order3270.InsertCursor:
                    record.Details.Add(indent + "IC: the cursor goes here");
                    return 1;

                case Order3270.ProgramTab:
                    record.Details.Add(indent + "PT: to the next unprotected field");
                    return 1;

                case Order3270.RepeatToAddress:
                {
                    if (d.Length < 4)
                    {
                        return CutShort("RA", record, indent);
                    }

                    bool graphicEscape = d[3] == Order3270.GraphicEscape;
                    if (graphicEscape && d.Length < 5)
                    {
                        return CutShort("RA", record, indent);
                    }

                    byte character = graphicEscape ? d[4] : d[3];
                    record.Details.Add(indent + "RA " + AddressBytes(d[1], d[2]) + ": repeat " + CharacterWords(character, graphicEscape, record)
                        + " up to " + AddressWords(d[1], d[2], columns, record));
                    return graphicEscape ? 5 : 4;
                }

                case Order3270.EraseUnprotectedToAddress:
                    if (d.Length < 3)
                    {
                        return CutShort("EUA", record, indent);
                    }

                    record.Details.Add(indent + "EUA " + AddressBytes(d[1], d[2]) + ": erase unprotected up to " + AddressWords(d[1], d[2], columns, record));
                    return 3;

                case Order3270.GraphicEscape:
                    if (d.Length < 2)
                    {
                        return CutShort("GE", record, indent);
                    }

                    record.Chars++;
                    record.Details.Add(indent + "GE " + CharacterWords(d[1], true, record));
                    return 2;
            }

            // Order codes are X'00'-X'3F'; one that is not an order is rejected (p. 4-1).
            record.IsKnown = false;
            record.Details.Add(indent + "X'" + order.ToString("X2") + "' is not an order (GA23-0059-4 p. 4-1), not decoded");
            return 1;
        }

        private static int CutShort(string order, TraceRecord record, string indent)
        {
            record.IsKnown = false;
            record.Details.Add(indent + order + " cut short: the record ends inside it (p. 4-1)");
            return 0;
        }

        private static string AddressBytes(byte a1, byte a2) => a1.ToString("X2") + " " + a2.ToString("X2");

        /// <summary>
        /// Decodes a two-byte buffer address to its number and its row and column (GA23-0059-4
        /// p. 4-4, Appendix D).
        /// </summary>
        /// <remarks>
        /// <para>
        /// The top two bits of the first byte choose the form: B'00' 14-bit binary, B'01' and B'11'
        /// 12-bit coded, B'10' reserved. 16-bit addresses exist only in a partition made by Create
        /// Partition, which RetroIO does not build (3270-DATA-STREAM.md section 6.1), so they are
        /// never assumed here.
        /// </para>
        /// </remarks>
        /// <param name="a1">
        /// The first address byte.
        /// </param>
        /// <param name="a2">
        /// The second address byte.
        /// </param>
        /// <param name="columns">
        /// Columns of the screen the address is on.
        /// </param>
        /// <returns>
        /// The address in words, rows and columns counted from 1.
        /// </returns>
        public static string AddressWords(byte a1, byte a2, int columns)
        {
            return AddressWords(a1, a2, columns, null);
        }

        private static string AddressWords(byte a1, byte a2, int columns, TraceRecord? record)
        {
            int form = a1 >> 6;
            int address;
            if (form == 0)
            {
                address = ((a1 & 0x3F) << 8) | a2;
            }
            else if (form == 2)
            {
                if (record != null)
                {
                    record.IsKnown = false;
                }

                return "reserved address form B'10', the device rejects the stream (p. 4-4)";
            }
            else
            {
                address = ((a1 & 0x3F) << 6) | (a2 & 0x3F);
            }

            if (columns <= 0)
            {
                return "address " + address;
            }

            return "address " + address + " (row " + ((address / columns) + 1) + " col " + ((address % columns) + 1) + ")";
        }

        /// <summary>
        /// Describes a field attribute byte in words (GA23-0059-4 p. 4-13, Table 4-1).
        /// </summary>
        /// <param name="attribute">
        /// The field attribute.
        /// </param>
        /// <returns>
        /// Protection, numeric, display and MDT in words.
        /// </returns>
        public static string FieldAttributeWords(byte attribute)
        {
            bool isProtected = (attribute & FieldAttribute.Protected) != 0;
            bool numeric = (attribute & FieldAttribute.Numeric) != 0;
            var sb = new StringBuilder(64);

            // Bits 2 and 3 both on is autoskip: protected numeric, the cursor skips the field.
            sb.Append(isProtected && numeric ? "protected, autoskip" : (isProtected ? "protected" : "unprotected") + (numeric ? ", numeric" : ", alphanumeric"));
            switch (attribute & FieldAttribute.DisplayMask)
            {
                case 0x00: sb.Append(", normal"); break;
                case 0x04: sb.Append(", normal, pen-detectable"); break;
                case 0x08: sb.Append(", intensified, pen-detectable"); break;
                default: sb.Append(", non-display"); break;
            }

            sb.Append((attribute & FieldAttribute.Mdt) != 0 ? ", MDT on" : ", MDT off");
            if ((attribute & 0x02) != 0)
            {
                sb.Append(", reserved bit X'02' set");
            }

            return sb.ToString();
        }

        // One attribute type and value, in words (p. 4-16 to 4-21).
        private static string AttributePairWords(byte type, byte value, TraceRecord record)
        {
            string v = "X'" + value.ToString("X2") + "'";
            switch (type)
            {
                case 0x00:
                    return "all character attributes " + v + (value == 0 ? " (back to default)" : " (only X'00' is valid, p. 4-17)");
                case 0xC0:
                    return "field attribute " + v + " (" + FieldAttributeWords(value) + ")";
                case 0x41:
                    return "highlighting " + v + " " + Known(HighlightWords(value), record);
                case 0x42:
                    return "foreground colour " + v + " " + Known(ColourWords(value), record);
                case 0x45:
                    return "background colour " + v + " " + Known(ColourWords(value), record);
                case 0x43:
                    return "character set " + v + " " + Known(CharacterSetWords(value), record);
                case 0x46:
                    return "transparency " + v + " " + Known(TransparencyWords(value), record);
                case 0xC1:
                    return "field validation " + v + " " + Known(BitWords(value, 0x07, "trigger", "mandatory entry", "mandatory fill", null), record);
                case 0xC2:
                    return "field outlining " + v + " " + Known(BitWords(value, 0x0F, "underline", "right line", "overline", "left line"), record);
            }

            record.IsKnown = false;
            return "attribute type X'" + type.ToString("X2") + "' value " + v + ", not decoded";
        }

        // A null word means "not in the manual": the record is marked not known.
        private static string Known(string? words, TraceRecord record)
        {
            if (words == null)
            {
                record.IsKnown = false;
                return "(not decoded)";
            }

            return "(" + words + ")";
        }

        private static string? HighlightWords(byte value)
        {
            switch (value)
            {
                case 0x00: return "default";
                case 0xF0: return "normal";
                case 0xF1: return "blink";
                case 0xF2: return "reverse video";
                case 0xF4: return "underscore";

                // Listed by the Highlight query reply (p. 6-56), not by chapter 4.
                case 0xF8: return "intensify";
            }

            return null;
        }

        // GA23-0061-2 p. 2-10; GA23-0059-4 chapter 4 does not list the numbers (p. 4-18).
        private static string? ColourWords(byte value)
        {
            switch (value)
            {
                case 0x00: return "default";
                case 0xF1: return "blue";
                case 0xF2: return "red";
                case 0xF3: return "pink";
                case 0xF4: return "green";
                case 0xF5: return "turquoise";
                case 0xF6: return "yellow";
                case 0xF7: return "neutral";
            }

            return null;
        }

        private static string? CharacterSetWords(byte value)
        {
            if (value == 0x00)
            {
                return "default";
            }

            if (value >= 0x40 && value <= 0xEF)
            {
                return "loadable set";
            }

            if (value >= 0xF0 && value <= 0xF7)
            {
                return "nonloadable set";
            }

            if (value >= 0xF8 && value <= 0xFE)
            {
                return "double-byte set";
            }

            return "invalid as a value (p. 4-19)";
        }

        private static string? TransparencyWords(byte value)
        {
            switch (value)
            {
                case 0x00: return "default";
                case 0xF0: return "background transparent, OR";
                case 0xF1: return "background transparent, XOR";
                case 0xFF: return "background opaque";
            }

            return null;
        }

        // Names the bits of a bit-coded value, lowest bit first. Null when a bit outside the
        // allowed mask is set.
        private static string? BitWords(byte value, int allowed, string bit0, string bit1, string bit2, string? bit3)
        {
            if ((value & ~allowed) != 0)
            {
                return null;
            }

            if (value == 0)
            {
                return "none";
            }

            var sb = new StringBuilder(48);
            AppendIf(sb, (value & 0x01) != 0, bit0);
            AppendIf(sb, (value & 0x02) != 0, bit1);
            AppendIf(sb, (value & 0x04) != 0, bit2);
            if (bit3 != null)
            {
                AppendIf(sb, (value & 0x08) != 0, bit3);
            }

            return sb.ToString();
        }

        private static string CharacterWords(byte character, bool alternateSet, TraceRecord record)
        {
            string hex = "X'" + character.ToString("X2") + "'";
            if (character == 0x00)
            {
                return hex + " (null)";
            }

            if (alternateSet)
            {
                // GE takes X'40'-X'FE' only (p. 4-9).
                if (character < 0x40 || character == 0xFF)
                {
                    record.IsKnown = false;
                    return hex + " (not valid after GE, p. 4-9)";
                }

                return hex + " '" + Printable(CodePage.Cp310.ToUnicode(character)) + "' from the alternate set";
            }

            return hex + " '" + Printable(record.CodePage.ToUnicode(character)) + "'";
        }

        // ---- Terminal to host --------------------------------------------------------------

        private void DecodeInbound(ReadOnlySpan<byte> data, TraceRecord record)
        {
            byte aid = data[0];
            record.Rendered = "X'" + aid.ToString("X2") + "'";
            int columns = _screen.CurrentColumns;

            // Everything the terminal sends starts with an AID; with the Structured Field AID
            // what follows is structured fields, otherwise the cursor and the modified fields.
            record.Class = aid == Aid.StructuredField ? TraceRecordClass.StructuredField : TraceRecordClass.Aid;
            if (aid == Aid.StructuredField)
            {
                record.Mnemonic = "AID";
                record.Name = "Structured Field";
                DecodeStructuredFields(data.Slice(1), inbound: true, record);
                record.Arguments = record.JoinFieldNames();
                return;
            }

            // The test request read: SOH % / STX in place of the AID and cursor (p. 9-3).
            if (data.Length >= 4 && data[0] == 0x01 && data[1] == 0x6C && data[2] == 0x61 && data[3] == 0x02)
            {
                record.Mnemonic = "AID";
                record.Name = "Sys Req test request read";
                record.Details.Add("heading SOH % / STX (p. 9-3)");
                DecodeOrders(data.Slice(4), columns, record, string.Empty);
                record.Arguments = record.Summary();
                return;
            }

            string? name = AidName(aid);
            record.Mnemonic = "AID";
            record.Name = name ?? "not decoded";
            if (name == null)
            {
                record.IsKnown = false;
                record.Details.Add("AID X'" + aid.ToString("X2") + "' is not in GA23-0059-4 p. 3-9, not decoded");
            }

            if (data.Length == 1)
            {
                record.Arguments = Aid.IsShortRead(aid) ? "short read, the AID alone (p. 3-13)" : "the AID alone";
                return;
            }

            if (data.Length < 3)
            {
                record.IsKnown = false;
                record.Details.Add("the cursor address is cut short");
                record.Arguments = "cut short";
                return;
            }

            string cursor = AddressWords(data[1], data[2], columns, record);
            record.Details.Add("cursor " + AddressBytes(data[1], data[2]) + ": " + cursor);
            DecodeOrders(data.Slice(3), columns, record, string.Empty);
            record.Arguments = "cursor " + cursor + "; " + record.Summary();
        }

        /// <summary>
        /// Names an attention identifier (GA23-0059-4 p. 3-9, Table 3-4).
        /// </summary>
        /// <param name="aid">
        /// The AID byte.
        /// </param>
        /// <returns>
        /// The key or event, or null when the table does not have it.
        /// </returns>
        public static string? AidName(byte aid)
        {
            for (int pf = 1; pf <= 24; pf++)
            {
                if (Aid.Pf(pf) == aid)
                {
                    return "PF" + pf;
                }
            }

            switch (aid)
            {
                case Aid.None: return "No AID";
                case 0xE8: return "No AID (printer)";
                case Aid.StructuredField: return "Structured Field";
                case Aid.ReadPartition: return "Read Partition";
                case Aid.Trigger: return "Trigger";
                case Aid.SysReq: return "Test Req / Sys Req";
                case Aid.PA1: return "PA1";
                case Aid.PA2: return "PA2 (Cncl)";
                case Aid.PA3: return "PA3";
                case Aid.Clear: return "Clear";
                case 0x6A: return "Clear Partition";
                case Aid.Enter: return "Enter";
                case Aid.SelectorPen: return "Selector pen";
                case 0xE6: return "Magnetic reader (operator ID)";
                case 0xE7: return "Magnetic reader number";
            }

            return null;
        }

        // ---- Structured fields -------------------------------------------------------------

        private void DecodeStructuredFields(ReadOnlySpan<byte> d, bool inbound, TraceRecord record)
        {
            int at = 0;
            while (at < d.Length)
            {
                if (at + 3 > d.Length)
                {
                    record.IsKnown = false;
                    record.Details.Add((d.Length - at) + " bytes left, too few for a structured field: " + Hex(d.Slice(at)));
                    return;
                }

                int length = (d[at] << 8) | d[at + 1];

                // Length 0: this field runs to the end of the record (p. 5-2).
                if (length == 0)
                {
                    length = d.Length - at;
                }

                if (length < 3 || at + length > d.Length)
                {
                    record.IsKnown = false;
                    record.Details.Add("structured field length X'" + length.ToString("X4") + "' does not fit the record, the rest is not decoded");
                    return;
                }

                DecodeOneField(d.Slice(at, length), inbound, record);
                at += length;
            }
        }

        private void DecodeOneField(ReadOnlySpan<byte> sf, bool inbound, TraceRecord record)
        {
            byte id = sf[2];

            // IDs X'0Fnn' and X'10nn' are two bytes (p. 5-2).
            bool twoByte = (id == 0x0F || id == 0x10) && sf.Length >= 4;
            int code = twoByte ? (id << 8) | sf[3] : id;
            string idText = twoByte ? code.ToString("X4") : code.ToString("X2");
            string? name = inbound ? InboundFieldName(code) : OutboundFieldName(code);
            string head = name ?? ("ID X'" + idText + "', not decoded");
            if (name == null)
            {
                record.IsKnown = false;
            }

            record.Details.Add("SF " + head + (name != null ? " (X'" + idText + "')" : string.Empty) + ", " + sf.Length + " bytes");
            const string Sub = "    ";
            string shortName = name ?? ("X'" + idText + "'");

            if (inbound)
            {
                switch (code)
                {
                    case StructuredFieldId.QueryReply:
                    {
                        if (sf.Length < 4)
                        {
                            record.FieldNames.Add("Query Reply");
                            record.Details.Add(Sub + "no QCODE");
                            record.IsKnown = false;
                            return;
                        }

                        string? reply = QueryReplyName(sf[3]);
                        record.FieldNames.Add("Query Reply " + (reply ?? "X'" + sf[3].ToString("X2") + "'"));
                        if (reply == null)
                        {
                            record.IsKnown = false;
                            record.Details.Add(Sub + "QCODE X'" + sf[3].ToString("X2") + "' is not in GA23-0059-4 p. 6-15, not decoded");
                            return;
                        }

                        record.Details.Add(Sub + "QCODE X'" + sf[3].ToString("X2") + "' " + reply);
                        if (sf[3] == 0x80)
                        {
                            record.Details.Add(Sub + "replies supported: " + QcodeList(sf.Slice(4), record));
                        }
                        else if (sf[3] == 0x88)
                        {
                            record.Details.Add(Sub + "reply modes: " + ReplyModeList(sf.Slice(4), record));
                        }
                        else if (sf.Length > 4)
                        {
                            record.Details.Add(Sub + "parameters not decoded: " + Hex(sf.Slice(4)));
                        }

                        return;
                    }

                    case StructuredFieldId.Inbound3270DS:
                        record.FieldNames.Add(shortName);
                        if (sf.Length < 7)
                        {
                            record.IsKnown = false;
                            record.Details.Add(Sub + "too short for PID, AID and cursor");
                            return;
                        }

                        record.Details.Add(Sub + "PID " + sf[3] + ", AID " + (AidName(sf[4]) ?? "X'" + sf[4].ToString("X2") + "' not decoded")
                            + ", cursor " + AddressWords(sf[5], sf[6], _screen.CurrentColumns, record));
                        DecodeOrders(sf.Slice(7), _screen.CurrentColumns, record, Sub);
                        return;

                    case StructuredFieldId.DataTransfer:
                        record.FieldNames.Add(shortName);
                        record.Details.Add(Sub + TransferWords(sf, record));
                        return;
                }

                record.FieldNames.Add(shortName);
                if (sf.Length > 3)
                {
                    record.Details.Add(Sub + "contents not decoded");
                }

                return;
            }

            switch (code)
            {
                case StructuredFieldId.ReadPartition:
                    record.FieldNames.Add(shortName + ReadPartitionWords(sf, record, Sub));
                    return;

                case StructuredFieldId.EraseReset:
                    record.FieldNames.Add(shortName);
                    if (sf.Length >= 4)
                    {
                        record.Details.Add(Sub + ((sf[3] & 0x80) != 0 ? "to the alternate size" : "to the default size") + " (flags X'" + sf[3].ToString("X2") + "', p. 5-15)");
                    }

                    return;

                case StructuredFieldId.SetReplyMode:
                {
                    record.FieldNames.Add(shortName);
                    if (sf.Length < 5)
                    {
                        record.IsKnown = false;
                        record.Details.Add(Sub + "too short for PID and mode");
                        return;
                    }

                    string mode = sf[4] == 0x00 ? "field" : sf[4] == 0x01 ? "extended field" : sf[4] == 0x02 ? "character" : "X'" + sf[4].ToString("X2") + "' reserved";
                    var sb = new StringBuilder(64);
                    sb.Append(Sub).Append("PID ").Append(sf[3]).Append(", mode ").Append(mode);
                    if (sf.Length > 5)
                    {
                        sb.Append(", attribute types:");
                        for (int i = 5; i < sf.Length; i++)
                        {
                            sb.Append(" X'").Append(sf[i].ToString("X2")).Append('\'');
                        }
                    }

                    record.Details.Add(sb.ToString());
                    return;
                }

                case StructuredFieldId.Outbound3270DS:
                {
                    if (sf.Length < 5)
                    {
                        record.FieldNames.Add(shortName);
                        record.IsKnown = false;
                        record.Details.Add(Sub + "too short for PID and command");
                        return;
                    }

                    string? ignored = null;
                    CommandKind kind = CommandOf(sf[4], ref ignored, out string mnemonic, out string commandName);
                    record.FieldNames.Add(shortName + " " + mnemonic);
                    record.Details.Add(Sub + "PID " + sf[3] + ", " + commandName + " (X'" + sf[4].ToString("X2") + "')");

                    // Inside Outbound 3270DS, EW and EWA do not change the screen size
                    // (p. 5-40 note), so every address is on the screen as it is now.
                    if (kind == CommandKind.Write || kind == CommandKind.EraseWrite || kind == CommandKind.EraseWriteAlternate)
                    {
                        if (sf.Length < 6)
                        {
                            record.Details.Add(Sub + "no WCC");
                            return;
                        }

                        record.Details.Add(Sub + "WCC X'" + sf[5].ToString("X2") + "': " + WccWords(sf[5]));
                        DecodeOrders(sf.Slice(6), _screen.CurrentColumns, record, Sub);
                    }
                    else if (kind == CommandKind.Unknown)
                    {
                        record.IsKnown = false;
                        record.Details.Add(Sub + "partition command not decoded");
                    }

                    return;
                }

                case StructuredFieldId.LoadProgrammedSymbols:
                    record.FieldNames.Add(shortName);
                    record.Details.Add(Sub + "symbol shapes, not decoded");
                    return;

                case StructuredFieldId.DataTransfer:
                    record.FieldNames.Add(shortName);
                    record.Details.Add(Sub + TransferWords(sf, record));
                    return;
            }

            record.FieldNames.Add(shortName);
            if (name != null && sf.Length > 3)
            {
                record.Details.Add(Sub + "contents not decoded");
            }
        }

        private static string ReadPartitionWords(ReadOnlySpan<byte> sf, TraceRecord record, string sub)
        {
            if (sf.Length < 5)
            {
                record.IsKnown = false;
                record.Details.Add(sub + "too short for PID and type");
                return string.Empty;
            }

            string pid = sf[3] == 0xFF ? "PID X'FF' (query)" : "PID " + sf[3];
            switch (sf[4])
            {
                case 0x02:
                    record.Details.Add(sub + pid + ", Query: send every supported reply");
                    return " (Query)";
                case 0x03:
                {
                    if (sf.Length < 6)
                    {
                        record.Details.Add(sub + pid + ", Query List with no request type");
                        record.IsKnown = false;
                        return " (Query List)";
                    }

                    int reqtyp = sf[5] >> 6;
                    string what = reqtyp == 0 ? "QCODE list" : reqtyp == 1 ? "equivalent and list" : reqtyp == 2 ? "all" : "reserved request type";
                    record.Details.Add(sub + pid + ", Query List, " + what + (sf.Length > 6 ? ": " + QcodeList(sf.Slice(6), record) : string.Empty));
                    return " (Query List)";
                }

                case 0x6E:
                    record.Details.Add(sub + pid + ", Read Modified All");
                    return " (RMA)";
                case 0xF2:
                    record.Details.Add(sub + pid + ", Read Buffer");
                    return " (RB)";
                case 0xF6:
                    record.Details.Add(sub + pid + ", Read Modified");
                    return " (RM)";
            }

            record.IsKnown = false;
            record.Details.Add(sub + pid + ", type X'" + sf[4].ToString("X2") + "' not decoded");
            return string.Empty;
        }

        private static string QcodeList(ReadOnlySpan<byte> codes, TraceRecord record)
        {
            var sb = new StringBuilder(codes.Length * 12);
            for (int i = 0; i < codes.Length; i++)
            {
                if (i != 0)
                {
                    sb.Append(", ");
                }

                string? name = QueryReplyName(codes[i]);
                if (name == null)
                {
                    record.IsKnown = false;
                    sb.Append("X'").Append(codes[i].ToString("X2")).Append("' not decoded");
                }
                else
                {
                    sb.Append(name);
                }
            }

            return sb.ToString();
        }

        private static string ReplyModeList(ReadOnlySpan<byte> modes, TraceRecord record)
        {
            var sb = new StringBuilder(48);
            for (int i = 0; i < modes.Length; i++)
            {
                if (i != 0)
                {
                    sb.Append(", ");
                }

                switch (modes[i])
                {
                    case 0x00: sb.Append("field"); break;
                    case 0x01: sb.Append("extended field"); break;
                    case 0x02: sb.Append("character"); break;
                    default:
                        record.IsKnown = false;
                        sb.Append("X'").Append(modes[i].ToString("X2")).Append("' not decoded");
                        break;
                }
            }

            return sb.ToString();
        }

        // IND$FILE requests by bytes 2-4 (IND-FILE-TRANSFER.md section 3.2).
        private static string TransferWords(ReadOnlySpan<byte> sf, TraceRecord record)
        {
            if (sf.Length < 5)
            {
                record.IsKnown = false;
                return "too short for the request code";
            }

            int request = (sf[3] << 8) | sf[4];
            string code = "X'D0" + request.ToString("X4") + "'";
            switch (request)
            {
                case 0x0012: return "IND$FILE Open request " + code;
                case 0x0009: return "IND$FILE Open acknowledgement " + code;
                case 0x4112: return "IND$FILE Close request " + code;
                case 0x4109: return "IND$FILE Close acknowledgement " + code;
                case 0x4511: return "IND$FILE Set Cursor request (upload) " + code;
                case 0x4611: return "IND$FILE Get request (upload) " + code;
                case 0x4605: return "IND$FILE Data for Get (upload data) " + code;
                case 0x4711: return "IND$FILE Insert request (download) " + code;
                case 0x4704: return "IND$FILE Data to Insert (download data) " + code;
                case 0x4705: return "IND$FILE Insert normal reply " + code;
            }

            if (sf[4] == 0x08)
            {
                return "IND$FILE error reply to request X'" + sf[3].ToString("X2") + "' " + code;
            }

            record.IsKnown = false;
            return "request " + code + " not decoded";
        }

        // Outbound structured field IDs (GA23-0059-4 p. 5-2, from the page image).
        private static string? OutboundFieldName(int code)
        {
            switch (code)
            {
                case 0x00: return "Reset Partition";
                case 0x01: return "Read Partition";
                case 0x03: return "Erase/Reset";
                case 0x06: return "Load Programmed Symbols";
                case 0x09: return "Set Reply Mode";
                case 0x0B: return "Set Window Origin";
                case 0x0C: return "Create Partition";
                case 0x0D: return "Destroy Partition";
                case 0x0E: return "Activate Partition";
                case 0x40: return "Outbound 3270DS";
                case 0x41: return "SCS Data";
                case 0x4A: return "Select Format Group";
                case 0x4B: return "Present Absolute Format";
                case 0x4C: return "Present Relative Format";
                case 0xD0: return "Data Transfer (IND$FILE)";
                case 0x0F01: return "Set MSR Control";
                case 0x0F04: return "Select Color Table";
                case 0x0F05: return "Load Color Table";
                case 0x0F07: return "Load Line Type";
                case 0x0F0A: return "Modify Partition";
                case 0x0F71: return "Outbound Text Header";
                case 0x0F84: return "Set Printer Characteristics";
                case 0x0F85: return "Begin/End of File";
                case 0x0FC1: return "Outbound Type 1 Text";
                case 0x1030: return "Request Recovery Data";
                case 0x1032: return "Set Checkpoint Interval";
                case 0x1033: return "Restart";
            }

            return null;
        }

        // The inbound IDs RetroIO names (StructuredFieldId); the rest of chapter 6 is not held
        // in docs\spec, so other IDs are not decoded.
        private static string? InboundFieldName(int code)
        {
            switch (code)
            {
                case StructuredFieldId.Inbound3270DS: return "Inbound 3270DS";
                case StructuredFieldId.QueryReply: return "Query Reply";
                case StructuredFieldId.DataTransfer: return "Data Transfer (IND$FILE)";
            }

            return null;
        }

        /// <summary>
        /// Names a query reply by its QCODE (GA23-0059-4 p. 6-15, 6-16).
        /// </summary>
        /// <param name="qcode">
        /// The QCODE.
        /// </param>
        /// <returns>
        /// The reply's name, or null when the table does not have it.
        /// </returns>
        public static string? QueryReplyName(byte qcode)
        {
            switch (qcode)
            {
                case 0x80: return "Summary";
                case 0x81: return "Usable Area";
                case 0x83: return "Text Partitions";
                case 0x84: return "Alphanumeric Partitions";
                case 0x85: return "Character Sets";
                case 0x86: return "Color";
                case 0x87: return "Highlighting";
                case 0x88: return "Reply Modes";
                case 0x8A: return "Field Validation";
                case 0x8B: return "MSR Control";
                case 0x8C: return "Field Outlining";
                case 0x8E: return "Partition Characteristics";
                case 0x8F: return "OEM Auxiliary Devices";
                case 0x90: return "Format Presentation";
                case 0x91: return "DBCS Asia";
                case 0x92: return "Save/Restore Format";
                case 0x95: return "DDM";
                case 0x96: return "Storage Pools";
                case 0x97: return "DIA";
                case 0x98: return "Data Chaining";
                case 0x99: return "Auxiliary Devices";
                case 0x9A: return "3270IPDS";
                case 0x9C: return "Product Defined Data Stream";
                case 0x9F: return "Begin/End of File";
                case 0xA0: return "Device Characteristics";
                case 0xA1: return "RPQ Names";
                case 0xA2: return "Data Streams";
                case 0xA6: return "Implicit Partition";
                case 0xA7: return "Paper Feed Techniques";
                case 0xA8: return "Transparency";
                case 0xA9: return "Settable Printer Characteristics";
                case 0xAA: return "IOCA Auxiliary Device";
                case 0xAB: return "Cooperative Processing Requestor";
                case 0xB0: return "Segment";
                case 0xB1: return "Procedure";
                case 0xB2: return "Line Type";
                case 0xB3: return "Port";
                case 0xB4: return "Graphic Color";
                case 0xB5: return "Extended Drawing Routine";
                case 0xB6: return "Graphic Symbol Sets";
                case 0xFF: return "Null";
            }

            return null;
        }

        // ---- Helpers -----------------------------------------------------------------------

        private static void AppendIf(StringBuilder sb, bool condition, string words)
        {
            if (!condition)
            {
                return;
            }

            if (sb.Length != 0)
            {
                sb.Append(", ");
            }

            sb.Append(words);
        }

        internal static char Printable(char c) => c < ' ' || c == (char)0x7F ? '.' : c;

        // Every byte, none left out: the trace is for checking a record byte by byte (until
        // 7 December 2026 this stopped after 32 bytes).
        internal static string Hex(ReadOnlySpan<byte> bytes)
        {
            var sb = new StringBuilder((bytes.Length * 3) + 16);
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i != 0)
                {
                    sb.Append(' ');
                }

                sb.Append(bytes[i].ToString("X2"));
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// What the 3270 and SCS decoders gather about one record before it becomes an entry.
    /// </summary>
    internal sealed class TraceRecord
    {
        public TraceRecord(CodePage codePage)
        {
            CodePage = codePage;
        }

        public CodePage CodePage { get; }

        public string Mnemonic { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Arguments { get; set; } = string.Empty;

        public string Rendered { get; set; } = string.Empty;

        public bool IsKnown { get; set; } = true;

        public TraceRecordClass Class { get; set; }

        public List<string> Details { get; } = new List<string>();

        public List<string> FieldNames { get; } = new List<string>();

        public int Fields { get; set; }

        public int Addresses { get; set; }

        public int Chars { get; set; }

        /// <summary>
        /// Adds one run of EBCDIC text as a detail line, read with the session's code page. The
        /// format control codes below X'40' (p. 4-10) are shown by name. The whole run is shown,
        /// however long (until 7 December 2026 only the first 80 characters were).
        /// </summary>
        public void AddText(ReadOnlySpan<byte> text, string indent)
        {
            Chars += text.Length;
            var sb = new StringBuilder(text.Length + 32);
            sb.Append(indent).Append("text \"");
            for (int i = 0; i < text.Length; i++)
            {
                byte b = text[i];
                switch (b)
                {
                    case 0x00: sb.Append("<NUL>"); break;
                    case 0x3F: sb.Append("<SUB>"); break;
                    case 0x1C: sb.Append("<DUP>"); break;
                    case 0x1E: sb.Append("<FM>"); break;
                    case 0x0C: sb.Append("<FF>"); break;
                    case 0x0D: sb.Append("<CR>"); break;
                    case 0x15: sb.Append("<NL>"); break;
                    case 0x19: sb.Append("<EM>"); break;
                    default:
                        sb.Append(b < 0x40 ? '.' : Ibm3270TraceDecoder.Printable(CodePage.ToUnicode(b)));
                        break;
                }
            }

            sb.Append('"').Append(" (").Append(text.Length).Append(text.Length == 1 ? " char)" : " chars)");
            Details.Add(sb.ToString());
        }

        public string Summary()
        {
            var sb = new StringBuilder(48);
            if (Fields != 0)
            {
                sb.Append(Fields).Append(Fields == 1 ? " field, " : " fields, ");
            }

            if (Addresses != 0)
            {
                sb.Append(Addresses).Append(Addresses == 1 ? " address, " : " addresses, ");
            }

            sb.Append(Chars).Append(Chars == 1 ? " char" : " chars");
            return sb.ToString();
        }

        public string JoinFieldNames()
        {
            if (FieldNames.Count == 0)
            {
                return "no structured fields";
            }

            var sb = new StringBuilder(FieldNames.Count * 20);
            for (int i = 0; i < FieldNames.Count; i++)
            {
                if (i != 0)
                {
                    sb.Append(", ");
                }

                sb.Append(FieldNames[i]);
            }

            return sb.ToString();
        }

        public ProtocolTraceEntry ToEntry(TraceDirection direction, ReadOnlySpan<byte> data)
        {
            return new ProtocolTraceEntry
            {
                Timestamp = DateTime.Now,
                Direction = direction,
                Kind = TraceKind.Record,
                Bytes = data.ToArray(),
                Mnemonic = Mnemonic,
                Name = Name,
                Arguments = Arguments,
                Rendered = Rendered,
                IsKnown = IsKnown,
                Details = Details.ToArray(),
                RecordClass = Class
            };
        }
    }
}
