# SINTRAN III terminal types (the VTM terminal tables)

This folder describes, in a form any program can read, the terminal tables that SINTRAN III
programs use to drive a screen: which terminal types exist, how big the screen is, the
terminal-type word SINTRAN stores, and the control strings sent to the terminal.

| File | What it is |
|---|---|
| `terminal-types.json` | Every file, every terminal type, every block, decoded. Pure 7-bit ASCII. |
| `terminal-types.schema.json` | JSON Schema (draft 2020-12) that the JSON validates against. |
| `decode_vtm.py` | Python 3 script (standard library only) that makes the JSON from the table files. |
| `README.md` | This text. |

## Where the data comes from

Four table files, kept in the **NDInsight** repository, folder `SINTRAN/XMSG`:

| File | Size | Notes |
|---|---|---|
| `DDBTABLES-C11.VTM` | 28562 bytes | byte for byte the same as D11 (same SHA-256) |
| `DDBTABLES-D11.VTM` | 28562 bytes | |
| `DDBTABLES-E11.VTM` | 30610 bytes | same layout as C/D, newer contents for types 90-113 |
| `DDBTABLES-G06.VTM` | 72186 bytes | different layout: up to five blocks per type |

On a SINTRAN machine these are `DDBTABLES-<rev>:VTM`. The SINTRAN III System Supervisor manual
(ND-30.003.7, section 6.4.1) says: *"The file DDBTABLES:VTM contains terminal dependent codes and
is used by screen-oriented applications."* The program that edits them is `VTM-COMPOUND`
(product ND 210455, "VTM terminal tables (standard)"). No manual describing the inside of the
file has been found; everything below about the layout comes from reading the bytes.

To make the JSON again:

```
python decode_vtm.py DDBTABLES-C11.VTM DDBTABLES-D11.VTM DDBTABLES-E11.VTM DDBTABLES-G06.VTM > terminal-types.json
```

The output is the same bytes every time (checked: a second run compares equal with `cmp`).
The script refuses to write anything that is not printable 7-bit ASCII.

## How SINTRAN picks a terminal type

From ND-30.003.7, section 6.4.1 (manual page 251) and the CTYTP description (manual page 261):

- Any user can set the type of their own terminal; user SYSTEM can set any terminal's type:
  `@SET-TERMINAL-TYPE <terminal number> <terminal type>`. `@GET-TERMINAL-TYPE <terminal number>`
  reads it back. Default terminal: the one you are typing on.
- Type 0 is a dummy. *"If the terminal type is set to 0, the application programs using VTM will
  prompt the user for terminal type."* That prompt is in these files: the header text
  `This terminal type is unknown / Terminal type?` and the type 999 list
  `Available terminal types are: ... What is your terminal type?`.
- SINTRAN stores the type in a word called CTYTP. Bits 0-7 are the type number, the other bits
  are attributes (table below). `@GET-TERMINAL-TYPE` prints the whole word as a signed number,
  so a set terminal shows a negative number. The manual's own example: type 91 shows as -5029.
- *"It is not necessary to set anything but the terminal type"*; the attribute bits are filled in
  by the VTM programs.

### The terminal-type word (CTYTP), bit by bit

Source: ND-30.003.7, "CTYTP - Terminal type", manual page 261. (The OCR text in NDInsight spells
the name CTYTP, CTIYP and CTTYP in different places; the index says CTTYP.)

| Bit | Name in manual | Meaning (manual's words) |
|---|---|---|
| 0-7 | term. type | the terminal type number |
| 8-9 | (drawn as 0 0) | |
| 10 | ESC | Set if terminal can send (ASCII) ESC sequences on input. |
| 11 | CPOS | Set if terminal has cursor positioning. |
| 12 | FF | Set if (ASCII) Form Feed gives new page or clears screen. |
| 13 | BS | Set if (ASCII) Back Space is handled correctly. |
| 14 | VDU | Set if the terminal is a VDU (screen not hardcopy). |
| 15 | ND | Set if bits 0-7 contains an official ND terminal type. |

Each block in the tables holds such a word (block word 14). In every block of all four files its
bits 0-7 equal the type number of the directory entry and bits 8-9 are 0. That it is the word
copied into CTYTP is a reading, not proved.

## Proof levels

Every decoded value in the JSON says how sure it is:

| Level | Means |
|---|---|
| `bytes` | Read from the file and checked against the file itself (a count that matches, a length that lands exactly). |
| `manual` | The meaning comes from a Norsk Data manual. `citation` says where. |
| `inferred` | A reasoned reading of the bytes. `reason` says why. Could be wrong. |
| `unknown` | Shown raw. Nobody has found what it means. |

## How bytes are written in the JSON

The JSON is pure printable 7-bit ASCII. No raw bytes, no control characters, no `\u00XX`.

- **Byte data** (`hex`, `raw_hex`, `directory_entry_hex`, ...): upper-case hex, two digits per
  byte, no spaces, in file order. `1B5B37386C` is the five bytes ESC [ 7 8 l.
- **Word lists** (`words_hex`, `f_record_6_words`, word items): 16-bit words, four upper-case hex
  digits each, separated by one space: `8000 8001 029F`.
- **Readable form** (`readable`, `prompt_text`, `closing_prompt`):
  - printable ASCII 0x20-0x7E is itself, except `<` which is written `<x3C>`;
  - 0x00-0x1F are their names in angle brackets: `<NUL> <SOH> <STX> <ETX> <EOT> <ENQ> <ACK>
    <BEL> <BS> <HT> <LF> <VT> <FF> <CR> <SO> <SI> <DLE> <DC1> <DC2> <DC3> <DC4> <NAK> <SYN>
    <ETB> <CAN> <EM> <SUB> <ESC> <FS> <GS> <RS> <US>`; 0x7F is `<DEL>`;
  - 0x9B (the one-byte 8-bit CSI) is `<CSI>`; the two-byte 7-bit form stays `<ESC>[`;
  - any other byte is `<xHH>`.

  So `<ESC>[78l` is ESC [ 7 8 l, and `<CSI>78l` is 9B 7 8 l. A `\` in the data appears in the JSON
  file as `\\`, which is just JSON's way of writing one backslash.

## The file format

All numbers are big-endian. Offsets and lengths in the directory count **16-bit words from the
start of the file** (byte offset = word offset x 2).

### File header (proof: bytes)

| Layout | Bytes | Contents |
|---|---|---|
| C/D/E | 0-7 | zero (meaning unknown) |
| C/D/E | 8-11 | 32-bit entry count, 19 |
| C/D/E | 12-75 (0x0C-0x4B) | prompt text: 16 spaces, `<CR><LF>This terminal type is unknown<CR><LF>Terminal type? ` |
| G | 0-3 | 32-bit value 1 (meaning unknown; C/D/E have 0 here) |
| G | 4-7 | 32-bit entry count, 19 |
| G | 8-0x77 | the same prompt text without the spaces, then zeros |

### Directory (proof: bytes)

- C/D/E: at byte 0x4C, 19 entries of 16 bytes: `type, offset, length, 0`, each 32-bit.
- G: at byte 0x78, 19 entries of 64 bytes: `type`, then five groups of `offset, length, 0`
  (unused groups are zero), then one zero word pair.

Checked: the first block starts exactly where the directory ends, every block ends where the
next starts, and the last (type 999) ends exactly at the end of the file.

All four files hold the same 18 terminal types plus the 999 name list:
2, 3, 6, 53, 80, 83, 90, 93, 100, 103, 106, 110, 113, 121, 131, 132, 134, 135.

### Type 999: the name list (proof: bytes)

Plain text, shown when the type is 0 or unknown. The JSON lists each `N: name` pair:

| Type | Name in the file |
|---|---|
| 2 | Teletype ASR 33 |
| 3 | Tandberg TDV 2115 |
| 6 | DEC VT100 (80 columns) |
| 53 | Tandberg TDV 2200/9 ND-NOTIS |
| 80 | Tandberg TDV 2200/9 ND-NET |
| 83 | Tandberg TDV 2200/9 V2 ND-NOTIS |
| 90 | Tandberg TDV 2200/9S ND-NET |
| 93 | Tandberg TDV 2200/9S ND-NOTIS |
| 100 | Tandberg TDV 2200/9S 25 ND-NET |
| 103 | Tandberg TDV 2200/9S 25 ND-NOTIS |
| 106 | Nokia ND-Display Terminal 301 |
| 110 | Tandberg TDV 1200/1 ND-NET |
| 113 | Tandberg TDV 1200/1 ND-NOTIS |
| 121 | Wordplex 80/90 |
| 131 | DEC VT220 (Multinational mode) |
| 132 | DEC VT220 (National mode) |
| 134 | DEC VT100 (132 columns) |
| 135 | ANSI Standard Terminal |

### A terminal-type block

Word numbers below count from the block start.

| Words | JSON field | Proof | What it is |
|---|---|---|---|
| 0-5 | `header.subtable_pointers` | inferred | Six offsets, in words, counted from **block word 6**. 0 = no table. Reason: in all 48 blocks, pointer 0 + 6 and pointer 3 + 6 land on a word `8000`, and pointer 5 is always pointer 4 + 19. |
| 6 high byte | `header.lines` | inferred | Screen lines. 25 for every TDV 2200/1200 type, 24 for VT100/VT220/ANSI, 27 for the Nokia 301, 1 for the Teletype. |
| 6 low byte | `header.columns` | inferred | Screen columns. 132 only for type 134 "VT100 (132 columns)", 80 for the screens, 72 for the Teletype. |
| 7, 9-13, 15-18, 20 | `header.other_header_words` | unknown | Raw. 7, 10-13, 15-17 and 20 are the same in every block (0000, 617D, 00FF, 001F, 617D, 0000, 0000, 0F00, 0000). 9 is 0000 or 001F. 18 varies. |
| 8 | `header.word_8` | unknown | 007F almost everywhere; 00FF in the G06 blocks 2 and 3 of types 100 and 103, which also have bit 10 of the type word clear. Looks like a 7-bit / 8-bit mask; not proved. |
| 14 | `header.type_word` | bits: manual; role: inferred | The terminal-type word, given as hex, octal, unsigned, signed, and each bit decoded with the manual's text. |
| 19 | `header.word_19_block_length` or `header.word_19` | bytes / unknown | In G06 (except the six types copied unchanged: 2, 3, 6, 132, 134, 135) it equals the block length. Elsewhere 0. |
| 21 up to the first table | `pre_table_area` | unknown | Raw words. |
| pointer 0, 1, 2, 3 (+6) | `subtables` A, B, C, D | boundaries inferred, contents unknown | Each table runs to the start of the next one. A starts with 8000; in most blocks A is 32 words of the form `80nn` (one per control character 00-1F). D also starts with 8000 and is the largest (about 230-420 words). |
| pointer 4 (+6) | `subtables` E | inferred, contents unknown | A 13-word record. |
| pointer 4 + 6 + 13 | `tail.f_record_6_words` | unknown | A 6-word record ending right where pointer 5 points. |
| pointer 5 (+6) | `tail.f_entries` | inferred | A list of entries; the first byte has bit 7 set and its low 6 bits are the entry length in bytes (bit 6 is a flag). The bytes are ESC sequences with 00 between the characters, for example `ESC 00 [ 01 @ D`. It may be the codes the terminal's keys send; not proved. The list ends at the first byte below 80 hex. |
| after that, to the block end | `tail.items` | inferred | A run of items: a byte below 80 hex is a **string length**, followed by that many bytes, padded to a whole word; a byte of 80 hex or more starts a **one-word item** (runs of these are listed together as one `words` item). This walk ends exactly on the last byte of all 48 blocks. Which VTM function each item belongs to is not known. |

Each block also carries `raw_hex`, the whole block as hex, so nothing is lost.

### The six-byte record, and the start and end text

Most blocks contain a 6-byte string `D9 01 00 6E 01 01` or `DA 01 00 6E 01 01` (type 135:
`58 01 00 6E 01 01`; type 3: `DA 04 01 00 01 01`, which does not match). Its meaning is unknown.
The JSON gives, under `tail.strings_around_record`, the non-empty string just before it and the
first three non-empty strings after it. This is position only; it does not say which string is
the start text (sent when a program takes the screen) and which is the end text (sent when it
gives it back). What the bytes show:

- **TDV 2200 types (53-103):** the string before the record resets modes (ends in `l`), the string
  after it sets them (`<ESC>Q ... <ESC>[62;62h ...`). Read as: before = end text, after = start
  text. Inferred, not proved.
- **VT100 and VT220 (6, 131, 132, 134):** the record is followed by a 3-byte string
  (`<SO><DLE><x80>` or `<xFE><DLE><x80>`), then a reset-looking string (`<ESC>><ESC>[q`), then
  the set-up string (type 6: `<ESC><x3C><ESC>[?3l<ESC>=<ESC>(B<ESC>)0`). So here the end/start pair comes
  after the record.
- **TDV 1200 and Nokia 301 (106, 110, 113):** a record exists early in the list, but the strings
  that look like end/start text are much later (items 26 and 27 for type 110 in C11).
- **Types 2, 3, 121:** no matching record, or nothing after it.

## The TDV terminals: what is the same, what differs

Tandberg made the TDV terminals; ND sold them with ND keyboards. The type names combine three
things:

1. **The model:** TDV 2115 (type 3, older), TDV 2200/9, TDV 2200/9 V2, TDV 2200/9S,
   TDV 2200/9S 25, and TDV 1200/1.
2. **The keyboard / software family:** **ND-NET** or **ND-NOTIS**. The manual's footnote to
   Table 18 says *"ND-NET = ND Nortext Editing Terminal (used by ND COMTEC)"*. What exactly
   ND-NOTIS means is not stated in the manuals searched; NOTIS is ND's office software family
   (NOTIS-WP etc.), so the name points there.
3. The type numbers follow a pattern: NET is a number ending in 0 (80, 90, 100, 110), and the
   matching NOTIS type is 3 higher (83 is the exception: it is the V2 model, and plain 9 NOTIS
   is 53).

### What is the same for all of them (types 53-113)

- 25 lines, 80 columns.
- Type-word bits: official ND type, screen terminal, backspace works, cursor positioning, sends
  ESC sequences on input - all set. Form feed clears screen - **not** set. (Hex `EC` + type.)
- Sub-table A is identical in all of them.
- All have the six-byte record `DA 01 00 6E 01 01`.

### What differs, family by family (C/D/E files)

- **TDV 2200/9 (53 NOTIS, 80 NET):** the simplest. End text `<ESC>[66;62;80l<SYN>`, start text
  `<ESC>Q<ESC>[30;7;80l<ESC>[62;62h<SYN>` (same in both). Type 80 has one extra string,
  `<DLE><x80><x80>`, after the start text. Sub-tables B, C, D, F differ (sizes 120/118, 64/88,
  265/317 words). Blocks: 744 words (53), 835 words (80).
- **TDV 2200/9 V2 (83, NOTIS only):** like 53, but both texts also send four
  `<ESC>PL10<ESC>\` ... `<ESC>PL40<ESC>\` sequences (the meaning of `ESC P L..` on a TDV is not
  known here), and there is no `<SYN>` at the end.
- **TDV 2200/9S (90 NET, 93 NOTIS):** start text as 83; end text
  `<ESC>[1;2;3;4R<ESC>[66;62;80l`. In C11 all seven strings of 90 and 93 are identical; the two
  differ only in the tables (B, C, D, E, F and the word items). The blocks are 946 and 820 words.
- **TDV 2200/9S 25 (100 NET, 103 NOTIS):** like 9S. In C11, type 100's start text adds
  `<ESC>[><BS>h` (the `<BS>` byte inside a parameter is what the file says; meaning unknown);
  type 103's start text ends with `<ESC>[78l`. In C11, 93 and 103 have the same D table and
  differ in B, C and a few word items.
- **TDV 1200/1 (110 NET, 113 NOTIS):** a different terminal and a different set of strings
  (25 strings against 7). End text `<ESC>><ESC>[0m<ESC>[66l` (113:
  `<ESC>[1w<ESC>><ESC>[0m<ESC>[66l`); start text
  `<ESC>Q<ESC>[66h<ESC>[2w<ESC>[>8;9l<ESC>[0m<ESC>><ESC>[1Q` (113 has `<ESC>>` and `<ESC>[0m`
  the other way round). Sub-tables A, C and F are the same for 110 and 113; B, D, E differ.
- **TDV 2115 (3):** older, much smaller block (318 words), no six-byte record, no ESC-on-input
  bit (type word `E803`). Its strings are `<SO>`-letter-`<SI>` pairs.

### What G06 adds

G06 holds several blocks for some types: 90, 93, 110, 113 have two; 100 and 103 have four. The
second (and fourth) block is about 1.7 times bigger. Blocks 2 and 3 of types 100 and 103 use
the one-byte `<CSI>` (9B) instead of `<ESC>[` in their texts, have word 8 = 00FF, and have
bit 10 (ESC on input) **clear**: their type word is `E864` / `E867`. So they are likely the 8-bit
versions; which block a program picks, and what the "big" blocks add, is not known. The floppy
of product ND 210455 carries per-type files with suffixes like -7S, -7B, -8S, -8B (see the
NDInsight entry for that product), which fits "7/8-bit, small/big", but this is not proved.

### Side by side (from C11; E11 differs in block size and some strings, see the JSON)

| Type | Model | Family | Lines x cols | Type word (hex / signed) | Block words (C11 / E11 / G06 blocks) | End text (string before record) | Start text (string after record) |
|---|---|---|---|---|---|---|---|
| 3 | TDV 2115 | - | 25 x 80 | E803 / -6141 | 318 / 318 / 1 | (no record) | (no record) |
| 53 | TDV 2200/9 | NOTIS | 25 x 80 | EC35 / -5067 | 744 / 744 / 1 | `<ESC>[66;62;80l<SYN>` | `<ESC>Q<ESC>[30;7;80l<ESC>[62;62h<SYN>` |
| 80 | TDV 2200/9 | NET | 25 x 80 | EC50 / -5040 | 835 / 835 / 1 | `<ESC>[66;62;80l<SYN>` | same as 53, plus `<DLE><x80><x80>` |
| 83 | TDV 2200/9 V2 | NOTIS | 25 x 80 | EC53 / -5037 | 733 / 733 / 1 | `<ESC>PL10<ESC>\`..`<ESC>PL40<ESC>\<ESC>[66;62;80l` | `<ESC>Q<ESC>[30;7;80l<ESC>[62;62h<ESC>PL10<ESC>\`..`PL40<ESC>\` |
| 90 | TDV 2200/9S | NET | 25 x 80 | EC5A / -5030 | 946 / 1100 / 2 | `<ESC>[1;2;3;4R<ESC>[66;62;80l` | as 83 |
| 93 | TDV 2200/9S | NOTIS | 25 x 80 | EC5D / -5027 | 820 / 1044 / 2 | as 90 | as 83 |
| 100 | TDV 2200/9S 25 | NET | 25 x 80 | EC64 / -5020 | 948 / 1023 / 4 | as 90 | as 83 with `<ESC>[><BS>h` (C11 only) |
| 103 | TDV 2200/9S 25 | NOTIS | 25 x 80 | EC67 / -5017 | 868 / 1049 / 4 | as 90 | as 83 plus `<ESC>[78l` |
| 110 | TDV 1200/1 | NET | 25 x 80 | EC6E / -5010 | 880 / 1083 / 2 | `<ESC>><ESC>[0m<ESC>[66l` | `<ESC>Q<ESC>[66h<ESC>[2w<ESC>[>8;9l<ESC>[0m<ESC>><ESC>[1Q` |
| 113 | TDV 1200/1 | NOTIS | 25 x 80 | EC71 / -5007 | 918 / 1097 / 2 | `<ESC>[1w<ESC>><ESC>[0m<ESC>[66l` | `<ESC>Q<ESC>[66h<ESC>[2w<ESC>[>8;9l<ESC>><ESC>[0m<ESC>[1Q` |

For 110 and 113 the "end" and "start" columns are the two strings at items 26-28, not the
strings next to the record (see above). "End" and "start" are readings of the bytes, not facts.

## Open questions

1. What sub-tables A-E, the pre-table area, the 13-word and 6-word records and the word items
   mean. Best next source: the `VTM-COMPOUND` program, or the VTM library code that reads these
   tables, or a ND 210455 product description sheet.
2. Which string is which VTM function. Only the start/end pair has been read, and that only by
   its look.
3. The six-byte record `D9/DA 01 00 6E 01 01`: what it is.
4. Header words 7-13 and 15-18, and the C/D/E file header bytes 0-7 / G header value 1.
5. What the 2nd-4th G06 blocks of a type are for, and how a program chooses one.
6. What the TDV private sequences mean (`<ESC>[62;62h`, `<ESC>[66;62;80l`, `<ESC>PL10<ESC>\`,
   `<ESC>[1;2;3;4R`). That needs the Tandberg TDV 2200 / 1200 manuals.
7. What "ND-NOTIS" names exactly, beyond the NOTIS office software.
8. Why C11 and D11 are byte-identical files with different names.

## How this was checked

- The JSON validates against the schema (Python `jsonschema` 4.26, Draft 2020-12); a deliberately
  broken copy fails.
- The script was run twice; the outputs are byte-identical.
- Every byte of `terminal-types.json` is checked to be printable 7-bit ASCII (or LF), with no
  escaped control bytes.
- Types 93, 103 and 110 were decoded a second time by a separate, hand-written walk of the raw
  bytes in all four files (directory, offsets, lengths, lines, columns, type word and each bit,
  record position, string after the record, raw block bytes): 250 comparisons, 0 differences.
