# SNA character string (SCS) — the printer control codes

What a host may send to a 3287 printer on an LU type 1 session (TN3270E SCS-DATA, RFC 2355
s.10.1), written up 30 November 2026.

## Sources

- **SNA-LU** = IBM GC20-1868-2, *Systems Network Architecture: Sessions Between Logical Units*,
  third edition, April 1981, Part 2 Chapter 1, "SNA Character String (SCS) Controls", printed
  pages 129-156. From bitsavers (`pdf/ibm/sna/GC20-1868-2_SNA_Sessions_Between_Logical_Units_Apr81.pdf`,
  14 MB). **Not kept in this repository**; download it again to check a quote. The printed page
  number is the PDF page number minus 10 (printed p. 129 is PDF page 139). The PDF is a scan with
  an OCR text layer; the tables below were checked against the page pictures, not the OCR text,
  because the OCR garbles the code columns (for example it reads RFF as `7"`).
- **3274** = GA23-0061-2, *3274 Control Unit Description and Programmer's Guide*, pp. 2-25 to
  2-30: the SCS codes the 3287 on a 3274 accepts. That is what RetroTerm was built from before
  this file existed.

SNA-LU is the general list of every SCS control. It does not say which of them a given printer
supports: "This chapter defines the SCS controls that may be used to build these data streams,
but no sets of controls are identified" (p. 129). Which ones a 3287 takes is still 3274 p. 2-25.

## The general rules (SNA-LU pp. 129-131, 152-155)

- "SCS control codes are in the range X'00' through X'3F' plus X'FF'. Graphic codes are in the
  range X'40' through X'FE'." (p. 129). Note X'FF': SNA-LU counts it as a control code, but
  names no control for it.
- "An SCS control and parameter sequence may span RUs; an SCS control code and parameter
  sequence may not span RU chains." (p. 129). (An RU is one SNA message; a chain is the group of
  RUs that make one job or one write.)
- The page is a grid with line 1, column 1 at the top left. MPP is the line length, MPL the page
  length; LM/RM and TM/BM are the margins (p. 131, Figure 1-1). Every graphic character moves
  the column on by one (p. 152).
- **Automatic new line** (p. 151): when a graphic character arrives after the MPP has been
  passed, the device goes to a new line first. "The automatic new line function cannot be
  executed until receipt of the first graphic character, including a nonprinting space
  character, after the MPP has been exceeded." This settles the question the code comment in
  `Printer3287.ProcessScs` raises (3274 p. 2-26 only said it for HT).
- **Bottom margin** (p. 151): passing BM skips to TM of the next page; the code that caused it
  decides the column (NL: left margin; LF: column unchanged).
- **Errors** (p. 153): an "invalid control code" is a code "that has not implemented the received
  code"; an "invalid parameter" is a bad function or value, or a move past the next line when no
  page size is set ("a device is considered to have a presentation surface size of one line").
  But: "For sessions where it is important to display as much of the data as possible, even if an
  occasional error occurs, or for spooled, offline, printing jobs where an error response would be
  meaningless, a default action may be substituted for an invalid control code or an invalid
  parameter." **No sense code is named** for either error in this chapter.
- **Unsupported graphics** (pp. 153-154): lower case folds to upper case on a device without it;
  any other graphic the device cannot print becomes the SGEA substitute, or a hyphen without one.
  "No error codes are sent if an unsupported graphic is received."
- **Three ways to treat a control** (p. 154): carry it out; recognise it and take the default in
  Figure 1-3; or not support it and send a negative response. Multi-byte controls and controls
  with parameters (except SSR) default to no-op, and "Implementations that choose to take these
  defaults must decode and ignore the entire sequence" (p. 155).

## Every SCS control (SNA-LU p. 130 list, p. 155 Figure 1-3 defaults)

"Default" is what Figure 1-3 says a device that recognises the code but cannot do it may do
instead. "RT" says what RetroTerm's 3287 (`src\RetroTerm.Ibm3270\Printer3287.cs`, `ProcessScs`,
read 30 November 2026) does with it today: **done**, or **refused** (the record stops there with an
error, Command Reject), or **default taken** (the printer recognises the code and does what the Default column says instead).

| Code | Abbr | Name | Parameters | What it does on paper (page) | Default | RT |
|---|---|---|---|---|---|---|
| 00 | NUL | Null | - | Time or media fill; "treated as a no-op" (135) | No-op | default taken (30 Nov 2026) |
| 04 81..89, 04 7A..7C | VCS | Vertical Channel Select | channel byte: 81-89 = channels 1-9, 7A/7B/7C = 10/11/12 | Moves down to the line set for that channel in SVF; past its last line, to that line on the next page; a channel with no line set acts as LF (149-150) | Line feed | done, as LF for any second byte (3274 p. 2-29: "The 3287 always executes LF") |
| 04 50 | SSR | Secure String ID Reader | - | Starts an operator ID read from a magnetic stripe, ended by IRS; the data is not printed (138) | No default | refused (no default) |
| 04 C1 | SLP | Select Left Platen | - | Following data goes to the left platen; the default platen (138) | Left platen | no-op: the default, one platen (30 Nov 2026) |
| 04 C2 | SRP | Select Right Platen | - | Following data goes to the right platen (139) | Left platen | no-op: the default, one platen (30 Nov 2026) |
| 04 60..63 | SME | Select Magnetic Encoder | 60/61 numeric non-secure/secure, 62/63 alphanumeric non-secure/secure | Data up to IRS is written to a magnetic stripe (139) | No-op | default taken (30 Nov 2026) |
| 05 | HT | Horizontal Tab | - | To the next tab stop set by SHF; none to the right: a space (134) | Space | done |
| 06 | RNL | Required New Line | - | Left margin of the next line even in adjust-text mode; may be treated as NL (138) | New line | default taken (30 Nov 2026) |
| 08 xx | GE | Graphic Escape | one graphic byte | The next byte is taken from the graphic escape code page (133-134) | No default | done (code page 310) |
| 09 | SPS | Superscript | - | Part-line move up; latches until SBS (147) | No-op | default taken (30 Nov 2026) |
| 0A | RPT | Repeat | - | Print-buffer control: print the buffered string again (137) | Bell | refused |
| 0B | VT | Vertical Tab | - | Down to the next vertical tab stop from SVF; none: LF (150) | Line feed | done |
| 0C | FF | Form Feed | - | To TM and LM of the next page; no MPL set: next line (133) | New line | done |
| 0D | CR | Carriage Return | - | To the left margin, same line (132) | New line | done |
| 0E | SO | Shift Out | - | Following bytes from the Shift Out code page (146) | (not in Fig. 1-3) | refused |
| 0F | SI | Shift In | - | Following bytes from the Shift In code page (146) | (not in Fig. 1-3) | refused |
| 11 / 12 / 13 / 3C | DC1-DC4 | Device Control 1-4 | - | Device-specific (133) | No-op | default taken (30 Nov 2026) |
| 14 | ENP | Enable Presentation | - | Show keyed data again after INP (133) | No default | done (no-op, 3274 p. 2-25) |
| 15 | NL | New Line | - | Left margin of the next line; "functionally equivalent to CR followed by LF" (135) | No default | done |
| 16 | BS | Backspace | - | One column left; at column 1 a no-op; left margin ignored (132) | No-op | done |
| 17 cc vv | POC | Program Operator Communication | function: C0 no-op, C1 indicator on, C2 indicator off, C3 indicators by mask, C4 all off; value byte always present (C1/C2: number 1-255; C3: 8-bit mask) | Indicator lights and function keys; meaning set by the end user (137) | No-op | default taken (30 Nov 2026), all three bytes decoded |
| 1A | UBS | Unit Backspace | - | Small backspace for proportional spacing; may be ignored (149) | No-op | default taken (30 Nov 2026) |
| 1B / 3B | CU1 / CU3 | Customer Use 1 / 3 | - | Like POC, no parameter (132) | No-op | default taken (30 Nov 2026) |
| 1C / 1D / 1F | IFS / IGS / IUS | Interchange File / Group / Unit Separator | - | Logical separators (135) | New line / New line / Space | default taken (30 Nov 2026) |
| 1E | IRS | Interchange Record Separator | - | Separator; also ends SSR, SOF and a card (135) | New line | done, as NL (3274 p. 2-26) |
| 23 | WUS | Word Underscore | - | Underlines the word before it (150) | No-op | default taken (30 Nov 2026) |
| 24 | INP | Inhibit Presentation | - | Do not show keyed data (135) | No default | done (no-op, 3274 p. 2-25) |
| 25 | LF | Line Feed | - | Down one line, same column (135) | New line | done |
| 28 tt vv | SA | Set Attribute | type: 41 highlighting, 42 colour, 43 character set, 00 reset all; value: 00 default, others from the Query Reply (Highlight / Color); colour F7 = multicolour (triple-plane symbol set); character set FF reserved | Sets the attribute for the graphics that follow, until the next SA of that type (139-140) | (not in Fig. 1-3) | done (read, nothing printed differently) |
| 2A | SW | Switch | - | Switch between two print buffers (147) | Bell | refused |
| 2B C1 n ... | SHF | Set Horizontal Format | count, MPP, LM, RM, tab stops | See below (142-143) | No-op | done |
| 2B C2 n ... | SVF | Set Vertical Format | count, MPL, TM, BM, tab stops | See below (144-146) | No-op | done |
| 2B C3 | SOF | Start of Format | - | Header data, ended by RNL or IRS (146) | (not in Fig. 1-3) | refused |
| 2B C6 n pp | SLD | Set Line Density | count 1 or 2, points (1/72 inch per line) | See below (143) | No-op | done |
| 2B C8 03 gg aa | SGEA | Set Graphic Error Action | substitute graphic, action 01 print it and go on / 03 negative response | What to do with an unprintable graphic (141) | No-op | default taken (30 Nov 2026), decoded by its count |
| 2B D1 n C4..C7 ... | SCI | Set Chain Image | count, segment C6 first / C4 middle / C5 last / C7 only, image | Loads a chain printer's character image (141) | No-op | default taken (30 Nov 2026), decoded by its count |
| 2B D1 n C0..C3 ... | STT | Set Translation Table | count, segment C2 first / C0 middle / C1 last / C3 only, 2 reserved bytes, 2-byte start (default FFFF), table | Loads a chain printer's translation table (144) | No-op | default taken (30 Nov 2026), decoded by its count |
| 2B D2 n 29 cd cd | SPD | Set Print Density | count, X'29', 2-byte characters per inch 1-255 | Characters per inch; count 2, or count 4 with 0000: device default (144) | (not in Fig. 1-3) | refused |
| 2F | BEL | Bell (Stop) | - | Like POC with no parameter: "BEL may perform a stop function. This requires the device to stop processing the data stream until the operator action associated with BEL is performed." (132) | No-op | default taken (30 Nov 2026) |
| 33 | IR | Index Return | - | Left margin of the next line, ends indent tab mode (134) | Required new line | default taken (30 Nov 2026) |
| 34 ff vv | PP | Presentation Position | function, value (1 byte) | See below (136) | No-op | default taken (30 Nov 2026), all three bytes decoded |
| 35 n ... | TRN | Transparent | count (not counting itself), then n bytes | Bytes passed without scanning for controls; the position then moves n columns (149) | No-op | done |
| 36 | EBS | Expanded Backspace | - | Large fixed backspace; on fixed-pitch devices may be BS (133) | Backspace | default taken (30 Nov 2026) |
| 38 | SBS | Subscript | - | Part-line move down; latches until SPS (147) | No-op | default taken (30 Nov 2026) |
| 39 | IT | Indent Tab | - | Automatic tabs after each NL; no-op without adjust-text (134) | Tab | default taken (30 Nov 2026) |
| 3A | RFF | Required Form Feed | - | Form feed that adjust-text cannot remove; may be treated as FF (137) | Form feed | default taken (30 Nov 2026) |
| 3F | SUB | Substitute | - | Stands for a character found to be in error (147) | Space | default taken (30 Nov 2026) |

Graphic codes with a control meaning (pp. 150-151). They are printed as graphics today, which is
what the defaults say for a fixed-pitch printer:

| Code | Abbr | Name | What it does | Default |
|---|---|---|---|---|
| 41 | RSP | Required Space | A space that adjust-text does not treat as a word gap | Space |
| CA | SHY | Syllable Hyphen | "a graphic that prints as a normal hyphen (X'60')"; may be dropped in adjust-text mode | Hyphen |
| E1 | ESP | Expanded Space | Large fixed space for proportional spacing; "Nonproportional-space devices may recognize this control as a normal space" | Space |

RetroTerm prints SHY as the code page's X'60' hyphen (30 November 2026). ESP X'E1' prints as a space,
the default Figure 1-3 gives it (30 November 2026). X'41' still goes through the code page.

## The parameter controls in detail

**SHF, Set Horizontal Format** `2B C1 CNT MPP LM RM T1 .. Tn` (pp. 142-143). CNT counts the bytes
to the end including itself. Receiving SHF first sets every horizontal value to its default; CNT 1
alone means all defaults. "A zero value for any other SHF parameter is a no-op and results in the
function retaining its default value." Defaults: MPP = the device line length, LM = 1 (LM is also
the first tab stop), RM = MPP. Tabs need not be in order; valid tabs are LM to RM. "To avoid
unpredictable results, an SHF must be followed by an FF, RFF, NL, or RNL control."

**SVF, Set Vertical Format** `2B C2 CNT MPL TM BM T1 .. Tn` (pp. 144-146). Same count and zero
rules. MPL 1-255; default "the device-fixed line capacity", else the locally set value, else
"is one for devices with neither fixed-line capacity nor locally-setable values" (checked on the
page picture; the OCR reads `£ng`). TM default 1, BM default MPL.
Tabs 1 to 11 also set channels 2 to 12 for VCS; channel 1 is TM. Vertical tabs must be in
increasing order "if predictable results are to be achieved". SVF takes effect at once; the device
assumes the form is at TM.

**SLD, Set Line Density** `2B C6 CNT PNTS` (p. 143). Points of 1/72 inch: 12 = 6 lines per inch,
9 = 8. SLD first resets to the default. Accepted without error and keeping the default: CNT 02
with PNTS 00, or CNT 01. Any other count, and any points value the device does not implement,
"must be rejected with an error response indicating an invalid parameter". Should be followed by
FF or RFF.

**SPD, Set Print Density** `2B D2 CNT 29 CD` (p. 144). CD is two bytes, characters per inch 1-255;
256-65535 reserved. CNT 02, or CNT 04 with CD 0000: device default.

**PP, Presentation Position** `34 FUNCTION VALUE` (p. 136). VALUE is one binary byte. "A zero value
is a no-op. An error is indicated if any parameter is not valid." An absolute move to a line above
the current one on a printer means that line on the next page. Function codes ("not shown in the
following table are reserved"):

| Function | Absolute horizontal | Absolute vertical | Relative horizontal | Relative vertical |
|---|---|---|---|---|
| Move, no erase | C0 | C4 | C8 | 4C |
| Erase to new position, then back to old | C1 | C5 | C9 | 4D |
| Erase to and move to new position | C2 | C6 | 4A | 4E |

"Erase functions are intended for display devices." "An absolute move with erase does not erase
the new PP." For relative moves the erase is "through" the new position, for absolute "to" it.

**TRN, Transparent** `35 CNT data` (p. 149): CNT is the number of data bytes, "not including the
count byte". 3274 p. 2-29 says the same.

## How this compares with 3274 GA23-0061-2 p. 2-25

- Everything 3274 p. 2-25 lists is in SNA-LU with the same code. SNA-LU adds the meaning of BEL,
  which 3274 names but does not define, and lists 30-odd controls 3274 does not mention.
- 3274 is the 3287's own list; SNA-LU is the general one. A 3287 on a 3274 refusing a code that is
  in SNA-LU is still allowed: SNA-LU's third way of treating a control is "The code is not
  supported and a negative response is returned" (p. 154).
- The X'04' prefix carries VCS, SSR, SLP, SRP and SME. 3274 says the 3287 always does LF for VCS;
  SNA-LU shows that X'04 50', X'04 C1', X'04 C2' and X'04 60'-'63' are not VCS at all, and since
  30 November 2026 RetroTerm treats them as the table above says.
- Neither source names the sense code a 3287 sends for a control it does not support. RetroTerm's
  Command Reject (X'1003') remains its own choice.

## Open

- Which sense code a 3287 returns for an unsupported SCS control: not in SNA-LU chapter 1 nor in
  3274 p. 2-25. Needs the 3287 description, or a trace from a real host.
- The X'FF' control code (SNA-LU p. 129 range) has no named control in either source.
