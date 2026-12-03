#!/usr/bin/env python3
"""Decode SINTRAN III VTM terminal-table files (DDBTABLES-<rev>:VTM) into JSON.

Usage:
    python decode_vtm.py DDBTABLES-C11.VTM DDBTABLES-D11.VTM DDBTABLES-E11.VTM DDBTABLES-G06.VTM > terminal-types.json

The four source files live in the NDInsight repository, folder SINTRAN/XMSG.
Only the Python standard library is used. The output is deterministic: the same input
files always give the same bytes out, so the JSON in this folder can be regenerated and
compared.

Every decoded field carries a "proof" level:
    bytes    - read straight from the file and checked against the file itself
               (for example a length that matches the directory, a count that matches)
    manual   - the meaning comes from a Norsk Data manual; "citation" names the place
    inferred - the meaning is a reasoned reading of the bytes; "reason" says why
    unknown  - the value is shown raw; nobody has found what it means

See README.md in this folder for the format and for what each field is.
"""

import hashlib
import json
import os
import re
import struct
import sys

MANUAL_CTYTP = ("ND-30.003.7 EN SINTRAN III System Supervisor, section 6.4.4 'CTYTP - Terminal type', "
                "manual page 261 (page 279 of the OCR text in the NDInsight repository, "
                "Operations/SINTRAN/ND-30.003.007 EN SINTRAN III System Supervisor.md)")
MANUAL_TABLE18 = ("ND-30.003.7 EN SINTRAN III System Supervisor, section 6.4.1, Table 18 "
                  "'Standard ND terminal types' (page 270 of the OCR text)")

# Names for the C0 control characters, used in the readable form of strings.
C0 = ["NUL", "SOH", "STX", "ETX", "EOT", "ENQ", "ACK", "BEL", "BS", "HT", "LF", "VT", "FF", "CR",
      "SO", "SI", "DLE", "DC1", "DC2", "DC3", "DC4", "NAK", "SYN", "ETB", "CAN", "EM", "SUB", "ESC",
      "FS", "GS", "RS", "US"]


def field(value, proof, note=None):
    """One decoded value with its proof level. note is the citation (manual) or reason."""
    d = {"value": value, "proof": proof}
    if note is not None:
        d["citation" if proof == "manual" else "reason"] = note
    return d


def readable(bs):
    """Readable form of bytes, pure printable ASCII.

    Printable ASCII 0x20-0x7E is written as itself. C0 control bytes and DEL are written as
    their name in angle brackets (<ESC>, <SYN>, <BS>, <DEL>). 0x9B, the 8-bit CSI, is <CSI>.
    Any other byte is <xHH> with HH in upper-case hex. A real '<' in the data is written <x3C>
    so that the notation cannot be misread.
    """
    out = []
    for c in bs:
        if c == 0x3C:
            out.append("<x3C>")
        elif 0x20 <= c <= 0x7E:
            out.append(chr(c))
        elif c < 0x20:
            out.append("<%s>" % C0[c])
        elif c == 0x7F:
            out.append("<DEL>")
        elif c == 0x9B:
            out.append("<CSI>")
        else:
            out.append("<x%02X>" % c)
    return "".join(out)


def hexs(bs):
    """Byte data as one upper-case hex string, two digits per byte, no spaces."""
    return bs.hex().upper()


def words_hex(bs):
    return " ".join(bs[i:i + 2].hex().upper() for i in range(0, len(bs) - 1, 2))


def type_word(w, dir_type):
    """Decode the stored terminal-type word (block word 14) by the CTYTP bit table."""
    bits = {}
    flags = [
        (10, "esc_on_input", "Set if terminal can send (ASCII) ESC sequences on input."),
        (11, "cursor_positioning", "Set if terminal has cursor positioning."),
        (12, "form_feed_clears_screen", "Set if (ASCII) Form Feed gives new page or clears screen."),
        (13, "backspace_works", "Set if (ASCII) Back Space is handled correctly."),
        (14, "screen_terminal", "Set if the terminal is a VDU (screen not hardcopy)."),
        (15, "official_nd_type", "Set if bits 0-7 contains an official ND terminal type."),
    ]
    model = w & 0xFF
    bits["model_bits_0_7"] = {"value": model, "proof": "manual", "citation": MANUAL_CTYTP,
                              "meaning": "terminal type number",
                              "matches_directory_type": model == dir_type}
    bits["bits_8_9"] = {"value": (w >> 8) & 3, "proof": "manual", "citation": MANUAL_CTYTP,
                        "meaning": "drawn as 0 0 in the manual's bit table"}
    for b, name, text in flags:
        bits[name] = {"bit": b, "value": bool((w >> b) & 1), "proof": "manual",
                      "citation": MANUAL_CTYTP, "meaning": text}
    signed = w - 0x10000 if w & 0x8000 else w
    return {
        "hex": "%04X" % w, "octal": "%06o" % w, "unsigned": w, "signed": signed,
        "proof": "inferred",
        "reason": ("Taken to be the CTYTP word that SINTRAN stores for the terminal: bits 0-7 equal "
                   "the directory type number in every block of all four files, and bits 8-9 are 0 "
                   "in every block, as the manual's bit table draws them. That the program copies "
                   "this word into CTYTP is not proved from the bytes. The signed value is what "
                   "@GET-TERMINAL-TYPE would print (manual 6.4.1: 'regarded as a signed integer')."),
        "bits": bits,
    }


def parse_tail(blk, start_byte):
    """Parse the area from sub-table F to the block end.

    F entries: first byte has bit 7 set, its low 6 bits are the entry length in bytes
    (including that byte). The list ends at the first byte below 0x80.
    After that: items. A byte >= 0x80 starts a one-word item; a byte below 0x80 is the
    length of a string that follows, padded to a whole word.
    """
    pos = start_byte
    fents = []
    while pos < len(blk) and blk[pos] >= 0x80:
        ln = blk[pos] & 0x3F
        if ln < 2:
            break
        fents.append({"offset_byte_in_block": pos, "hex": blk[pos:pos + ln].hex().upper(),
                      "first_byte_flags_hex": "%02X" % (blk[pos] & 0xC0), "length_bytes": ln})
        pos += ln
    items = []
    while pos < len(blk):
        c = blk[pos]
        if c >= 0x80:
            # consecutive one-word items are kept together as one "words" run
            st = pos
            while pos < len(blk) and blk[pos] >= 0x80:
                pos += 2
            items.append({"index": len(items), "kind": "words", "offset_byte_in_block": st,
                          "count": (pos - st) // 2, "hex": words_hex(blk[st:pos])})
        else:
            s = blk[pos + 1:pos + 1 + c]
            items.append({"index": len(items), "kind": "string", "offset_byte_in_block": pos,
                          "length": c, "hex": s.hex().upper(), "readable": readable(s)})
            pos += 1 + c
            pos += pos & 1
    return fents, items, pos


def is_record_6(it):
    """The 6-byte string x? 01 00 6E 01 01 that the sintranx decoding called a marker."""
    return it["kind"] == "string" and it["length"] == 6 and it["hex"][2:] == "01006E0101"


def decode_block(blk, dir_type, file_kind, index, offset_words):
    nwords = len(blk) // 2
    W = list(struct.unpack(">%dH" % nwords, blk[:nwords * 2]))
    ptr = W[0:6]
    hdr = {}
    hdr["subtable_pointers"] = field(
        ptr, "inferred",
        "Words 0-5. Read as offsets in words counted from block word 6: in all 48 blocks of the four "
        "files, word 0 + 6 and word 3 + 6 land on a word 8000 (hex), and words 4 and 5 always "
        "differ by 19, the size of the two records found there. 0 means 'no such table'.")
    hdr["lines"] = field(W[6] >> 8, "inferred",
                         "High byte of word 6. 25 for the TDV 2200 and 1200 types, 24 for the VT100/VT220/ANSI "
                         "types, 27 for the Nokia 301, 1 for the Teletype (a printer).")
    hdr["columns"] = field(W[6] & 0xFF, "inferred",
                           "Low byte of word 6. 132 only for type 134 'DEC VT100 (132 columns)', 80 for "
                           "type 6 'DEC VT100 (80 columns)', 72 for the Teletype ASR 33.")
    hdr["type_word"] = type_word(W[14], dir_type)
    if file_kind == "G" and W[19] != 0:
        hdr["word_19_block_length"] = field(W[19], "bytes",
                                            "Equals the block length in words from the directory, in every "
                                            "G06 block." if W[19] == nwords else "DOES NOT equal the block length")
    else:
        hdr["word_19"] = field(W[19], "unknown",
                               "0 in every block of the C/D/E files, and in the G06 blocks of types 2, 3, 6, "
                               "132, 134 and 135; every other G06 block holds its own length here.")
    hdr["word_8"] = field(W[8], "unknown",
                          "007F in every block except two G06 type 100 and two G06 type 103 blocks, which "
                          "have 00FF and also lack type-word bit 10. Looks like a 7-bit / 8-bit character "
                          "mask, but that is not proved.")
    raw = {}
    for i in (7, 9, 10, 11, 12, 13, 15, 16, 17, 18, 20):
        raw["word_%d" % i] = "%04X" % W[i]
    hdr["other_header_words"] = field(raw, "unknown",
                                      "Words 7, 9-13, 15-18 and 20, raw. Words 7, 10-13, 15-17 and 20 hold the "
                                      "same value in every block (0000, 617D, 00FF, 001F, 617D, 0000, 0000, "
                                      "0F00, 0000); word 9 is 0000 or 001F; word 18 varies.")

    starts = []
    for i, p in enumerate(ptr):
        if p:
            starts.append((p + 6, i))
    names = "ABCDEF"
    starts_sorted = sorted(starts)
    first_table = starts_sorted[0][0] if starts_sorted else nwords
    pre = blk[2 * 21:2 * first_table] if first_table > 21 else b""
    subtables = []
    for k, (s, i) in enumerate(starts_sorted):
        if i == 5:
            continue
        end = starts_sorted[k + 1][0] if k + 1 < len(starts_sorted) else nwords
        if i == 4:
            end = min(end, s + 13)
        subtables.append({
            "name": names[i], "pointer_word": i, "pointer_value": ptr[i],
            "start_word_in_block": s, "length_words": end - s,
            "proof": "inferred",
            "reason": ("Boundaries from the pointer words (start = pointer + 6, end = next table's "
                       "start). Meaning of the contents not known." if i != 4 else
                       "Record of 13 words at pointer 4 + 6 (pointer 5 is always pointer 4 + 19 and "
                       "the 6-word record at pointer 5 follows it). Meaning not known."),
            "words_hex": words_hex(blk[2 * s:2 * end]),
        })
    tail = None
    if ptr[5]:
        f_hdr_start = ptr[4] + 6 + 13
        f_start = ptr[5] + 6
        rec6 = blk[2 * f_hdr_start:2 * f_start]
        fents, items, endpos = parse_tail(blk, 2 * f_start)
        strings = [it for it in items if it["kind"] == "string"]
        tail = {
            "f_record_6_words": field(words_hex(rec6), "unknown",
                                      "The 6 words between the 13-word record and pointer 5 + 6."),
            "f_entries": {"proof": "inferred",
                          "reason": ("Entries whose first byte has bit 7 set; its low 6 bits give the entry "
                                     "length in bytes, which walks the list exactly. Contents are ESC "
                                     "sequences with 00 bytes between their characters; probably a "
                                     "table of key codes the terminal SENDS, not proved."),
                          "entries": fents},
            "items": {"proof": "inferred",
                      "reason": ("After the F entries: a byte below 80 hex is the length of a string, "
                                 "padded to a whole word; a byte of 80 hex or more starts a one-word item (runs of them are listed together as one 'words' entry). "
                                 "This walk ends exactly on the last byte of every one of the 48 blocks. "
                                 "Which VTM function each item belongs to is not known."),
                      "parse_ends_exactly_at_block_end": endpos == len(blk),
                      "string_count": len(strings),
                      "word_item_count": sum(it["count"] for it in items if it["kind"] == "words"),
                      "list": items},
        }
        # The strings next to the six-byte record (see README, "Start and end text").
        idx6 = [it["index"] for it in items if is_record_6(it)]
        around = {"six_byte_record_item_indexes": idx6}
        if idx6:
            r = idx6[0]
            before = None
            for it in reversed(items[:r]):
                if it["kind"] == "string" and it["length"] > 0:
                    before = it
                    break
            after = []
            for it in items[r + 1:]:
                if it["kind"] == "string" and it["length"] > 0:
                    after.append(it)
                    if len(after) == 3:
                        break
            around["proof"] = "inferred"
            around["reason"] = ("Pure position: the nearest non-empty string before the six-byte record, and "
                                "the first three non-empty strings after it. Which of them is the start text "
                                "and which the end text is NOT decided here; the README says, family by "
                                "family, what the bytes look like. No manual describing these positions has "
                                "been found.")
            around["record"] = {"item_index": r, "hex": items[r]["hex"]}
            around["string_before_record"] = None if before is None else {
                "item_index": before["index"], "hex": before["hex"], "readable": before["readable"]}
            around["strings_after_record"] = [{"item_index": it["index"], "hex": it["hex"],
                                               "readable": it["readable"]} for it in after]
        else:
            around["proof"] = "unknown"
            around["reason"] = "This block has no six-byte record, so there is no anchor to look around."
        tail["strings_around_record"] = around
    return {
        "index": index,
        "offset_words": offset_words,
        "offset_bytes": offset_words * 2,
        "length_words": nwords,
        "header": hdr,
        "pre_table_area": field(words_hex(pre), "unknown",
                                "Words 21 up to the first sub-table. Not decoded."),
        "subtables": subtables,
        "tail": tail,
        "raw_hex": blk.hex().upper(),
    }


def parse_name_list(bs):
    text = bs.decode("latin-1")
    head, _, rest = text.partition("Available terminal types are:")
    body, sep, close = rest.partition("What is your")
    entries = []
    for m in re.finditer(r"(\d+): (.*?)(?=\s+\d+: |\s*\r\n|\s*$)", body):
        entries.append({"type": int(m.group(1)), "name": m.group(2).strip()})
    return {
        "heading": field("Available terminal types are:", "bytes"),
        "entries": field(entries, "bytes", "Each 'N: name' pair as typed in the list text."),
        "closing_prompt": field(readable((sep + close).rstrip().encode("latin-1")), "bytes"),
        "raw_hex": bs.hex().upper(),
    }


def decode_file(path):
    b = open(path, "rb").read()
    name = os.path.basename(path)
    out = {"file_name": name, "size_bytes": len(b), "size_words": len(b) // 2,
           "sha256": hashlib.sha256(b).hexdigest()}
    if b[0:4] == b"\0\0\0\1":
        kind = "G"
        count = struct.unpack(">I", b[4:8])[0]
        prompt = b[8:0x78].rstrip(b"\0")
        diro, esz = 0x78, 64
        out["header"] = {
            "word_0_1": field(struct.unpack(">I", b[0:4])[0], "unknown",
                              "32-bit value 1 at byte 0; the C/D/E files have 0 here. Maybe a format "
                              "number; not proved."),
            "entry_count": field(count, "bytes", "32-bit at byte 4; equals the number of directory entries "
                                                 "that hold data and the 999 entry ends at the file end."),
            "prompt_text": field(readable(prompt), "bytes",
                                 "Text from byte 8; zero filled to byte 0x78."),
        }
    else:
        kind = "CDE"
        count = struct.unpack(">I", b[8:12])[0]
        prompt = b[12:0x4C]
        diro, esz = 0x4C, 16
        out["header"] = {
            "bytes_0_7": field(b[0:8].hex().upper(), "unknown", "Zero in C11, D11 and E11."),
            "entry_count": field(count, "bytes", "32-bit at byte 8; equals the number of directory entries."),
            "prompt_text": field(readable(prompt), "bytes",
                                 "Bytes 12 to 0x4B: 16 spaces, then the text."),
        }
    out["layout"] = kind
    out["directory"] = {"offset_bytes": diro, "entry_size_bytes": esz,
                        "proof": "bytes",
                        "reason": ("Entries are big-endian 32-bit values. The first block starts in words "
                                   "exactly where the directory ends; every block runs to the next, and the "
                                   "last (999) ends at the file end.")}
    types = []
    names = {}
    for i in range(count):
        e = b[diro + esz * i: diro + esz * (i + 1)]
        vals = struct.unpack(">%dI" % (esz // 4), e)
        t = vals[0]
        blocks_dir = []
        for k in range(5 if kind == "G" else 1):
            o, ln, z = vals[1 + 3 * k], vals[2 + 3 * k], vals[3 + 3 * k]
            if ln:
                blocks_dir.append((o, ln, z))
        ent = {"type": t, "directory_entry_hex": e.hex().upper()}
        if t == 999:
            o, ln, _ = blocks_dir[0]
            out["name_list"] = dict({"offset_words": o, "length_words": ln}, **parse_name_list(b[2 * o:2 * (o + ln)]))
            for x in out["name_list"]["entries"]["value"]:
                names[x["type"]] = x["name"]
            continue
        ent["blocks"] = []
        for k, (o, ln, z) in enumerate(blocks_dir):
            ent["blocks"].append(decode_block(b[2 * o:2 * (o + ln)], t, "G" if kind == "G" else "C", k, o))
        types.append(ent)
    for ent in types:
        ent["name"] = field(names.get(ent["type"]), "bytes", "From the type 999 name list of this file.")
        ent["block_count"] = len(ent["blocks"])
        # put name and count first for readability
    out["types"] = [dict([("type", e["type"]), ("name", e["name"]), ("block_count", e["block_count"]),
                          ("directory_entry_hex", e["directory_entry_hex"]), ("blocks", e["blocks"])])
                    for e in types]
    return out


def main(argv):
    if len(argv) < 2:
        sys.stderr.write(__doc__)
        return 2
    files = [decode_file(p) for p in argv[1:]]
    # identical files
    for f in files:
        f["identical_to"] = [g["file_name"] for g in files if g is not f and g["sha256"] == f["sha256"]]
    doc = {
        "title": "SINTRAN III VTM terminal tables (DDBTABLES-<rev>:VTM), decoded",
        "generated_by": "decode_vtm.py in this folder",
        "source_location": "NDInsight repository, folder SINTRAN/XMSG",
        "byte_order": "big-endian; offsets and lengths in the directory count 16-bit words from the file start",
        "proof_levels": {
            "bytes": "read from the file and checked against the file itself",
            "manual": "meaning taken from a Norsk Data manual; see citation",
            "inferred": "a reasoned reading of the bytes; see reason",
            "unknown": "raw value only; meaning not found",
        },
        "manual_type_list": MANUAL_TABLE18,
        "files": files,
    }
    text = json.dumps(doc, indent=1, ensure_ascii=True) + "\n"
    # The file must be pure 7-bit printable ASCII: no control characters, and no escaped
    # control bytes inside strings (all byte data is hex, all readable text uses <NAME>).
    for ch in text:
        if not (ch == "\n" or 0x20 <= ord(ch) <= 0x7E):
            raise SystemExit("non-ASCII or control character in output: %r" % ch)
    for bad in ("\\u00", "\\r", "\\t", "\\b", "\\f"):
        if bad in text:
            raise SystemExit("escaped control byte in output: %s" % bad)
    # Write bytes so Windows does not turn LF into CR LF; the output is the same everywhere.
    sys.stdout.buffer.write(text.encode("ascii"))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
