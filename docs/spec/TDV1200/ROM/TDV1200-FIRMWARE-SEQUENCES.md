# TDV 1200 firmware - every escape sequence it handles

Read from `ROM-Files/tingo/TDV1200_U5_01.0_967200.bin` in Ghidra, program `/TDV1200-main`, starting
11 December 2026. Every dispatcher is read; a few handlers are still listed by letter only (see the end).

Labels:
- **VALIDATED** - read in the code AND it agrees with the manual (ND-12054-1, the TDV 1200 functional
  specification, RetroTerm `docs/spec/TDV1200/ND-12054-1-EN_combined.md`).
- **Read** - read in the code; the meaning is from the code itself.
- **Letter only** - the final is dispatched to a handler, but the handler is not traced yet; the meaning
  given is the usual ECMA-48 / VT220 one for that letter. Not proved.
- **GUESS** - not proved; do not build on it.

Important: this ROM is the "1200/7" NOTIS / VT 220 firmware (see `TDV1200-EMULATOR-REPORT.md`), while
ND-12054-1 describes the ND native firmware ("alpha emulator 3.03"). The two differ, and the tables below
say where.

## Summary

- **This ROM is a DEC VT220 with VT100 and VT52 modes**, not the ND native terminal of ND-12054-1. Byte 46EC
  holds the level: 0 VT52, 1 VT100, 2 VT200 with 7-bit replies, 3 VT200 with 8-bit replies (set by
  `CSI 6x " p` and `ESC SP F / G`).
- **What agrees with the manual:** cursor moves (CUU CUD CUF CUB CUP HVP), erase (ED EL ECH), insert / delete
  characters and lines, margins (r), tabs (HTS TBC), IND NEL RI, SS2 SS3 LS2 LS3, SO SI, keypad modes, line
  size (ESC # 3-6), DSR 6, save / restore cursor, RIS.
- **What the manual has and this ROM lacks:** CNL CPL CHA CHT SEE SU SD CTC CBT HPA HPR REP VPA VPR HPB VPB;
  every ND rectangle and work-area command (CSI p q s t u v x y z { pipe } ~ in the ND meaning); the message
  lamps (CSI ? n A/B/C); the ND single shifts ESC 0-9 : ;; FF as clear screen; SGR 2 (low intensity) and
  8 (invisible); the SGR combination mode.
- **Different meaning:** CSI p (soft reset / level here, insert lines in work area in the manual), CSI " q
  (character protection here), DA (VT220 identity `CSI ?62;1;2;6;7;8;9c` here, `CSI 1 c` in the manual),
  SGR 1 (bold here, ignored in the manual).
- **What this ROM adds:** VT52 mode, DECSCL / DECSTR, DEC private modes, the `<` modes, DECUDK user keys,
  DECDLD soft characters, the DCS P / F function-key strings and DCS S / B messages, DECCIR (`CSI 1 $ w`),
  the `CSI / @` cell read-back, the full VT220 DSR set, printer controller / auto print, G2 / G3 and the
  locking shifts into the right half, ESC # 8, 8-bit C1 controls.

## CSI sequences (csi_final_dispatch, e000:485C)

How it dispatches (Read): nothing is done while byte 528F is set; csi_prefix_matches_final (e000:47DA)
must accept the final first (it checks the private marker and intermediates); then finals 40h-79h jump
through the word table at e000:4E60. The first two parameters are in 5498 and 5499.

| Final | Handler | Meaning | In ND-12054-1? | Status |
|---|---|---|---|---|
| @ | 4CF8 / 4D09 | insert characters (shares code with P; P sets a flag at 4D18); refused when byte 46EC is 1 AND byte 5445 is set. Otherwise as P below with direction "insert" | ICH | VALIDATED |
| A | 48B2 | cursor up n rows (0 = 1): inside the scroll region it stops at the top margin 544C; above the region it stops at row 1 | CUU | VALIDATED |
| B | 4906 | cursor down n rows (0 = 1): new row = min(row + n, limit), the limit being the bottom margin 544D when the cursor is at or above it, else the last line 5492; column kept | CUD | VALIDATED |
| C | 4952 | cursor right n (0 = 1), held at the line end (e000:3758; the line length is halved on a double-width line); no wrap | CUF | VALIDATED |
| D | 4962 | cursor left n (0 = 1), held at column 1 (e000:3718); no wrap to the line above | CUB | VALIDATED |
| H and f | 496E | cursor position row ; column (f handled exactly like H): row 0 = 1; with origin mode (547C) the row counts from the top margin 544C and is held at the bottom margin 544D, otherwise held at the last line 5492; column 0 or missing = 1, held at the line length (e000:7556); then e000:36FC places the cursor | CUP, HVP "interpreted as CUP" | VALIDATED |
| J | 4B96 | erase in display: 0 = cursor to end (esc_j_erase_from_cursor_46ec_0 e000:3808), 1 = start to cursor (e000:388E; the line length is halved on a double-width line, f000:6716 bit 0), 2 = whole screen (388E then 3808); other values ignored. `CSI ? J` (selective erase) takes the branch at 4BFE and is refused while byte 46EC is 1 | ED | VALIDATED (0/1/2 as the manual) |
| K | 4AF0 | erase in line: 0 = cursor to end of line (line length from e000:7556), 1 = start of line to cursor, 2 = whole line, other values ignored; with prefix `?` (528D set) a separate branch at 4B4E - the selective erase; any other intermediate (528E) ignores the command | EL | VALIDATED (0/1/2 as the manual) |
| L and M | 4A62 | insert / delete n lines (one handler): ignored unless the cursor row is inside the margins 544C-544D; n (0 = 1) held to the rows from the cursor to the bottom margin; f000:6BEC moves the region one line per call, n times (direction flag 1 = delete for M, 0 = insert for L) | IL / DL | VALIDATED |
| P | 4D09 | delete characters. Shared with @: n (0 = 1) is held to the characters from the cursor to the line end (line length halved on a double-width line, f000:6716 bit 0); f000:638C then shifts the rest of the line (direction flag 1 = delete for P, 0 = insert for @) | DCH | VALIDATED |
| X | 4CB8 | erase n characters from the cursor (0 = 1), at most to the end of the line (e000:37AE), cursor not moved; refused while byte 46EC is 1 (the VT100 level, proved by DECSCL) | ECH | VALIDATED |
| c | 4E02 -> csi_c_device_attributes e000:5380 | device attributes | DA | Read (named handler) |
| g | 4A06 | tab clear: 0 or 3 only, passed to e000:1F19; ignored while byte 46F6 is set | TBC | Read (values 0/3 = this tab / all tabs is the usual meaning, inside 1F19 not traced) |
| h | 4A34 -> csi_h_l_set_reset_mode(1) | set mode | SM | Read |
| l | 4A3C -> csi_h_l_set_reset_mode(0) | reset mode | RM | Read |
| i | 4DF6 -> csi_i_media_copy e000:1E05 | media copy | MC | Read (named handler) |
| m | 4A2E -> csi_m_set_attributes e000:4F6A | select graphic rendition | SGR | Read (named handler) |
| n | 4E0E -> csi_n_device_status_report e000:545A | device status report | DSR | Read (named handler) |
| p | 4E1A -> csi_p_soft_reset_and_level e000:5592 (with both parameters) | soft reset / conformance level (VT220 style) | manual's p is NDILWA "insert lines in work area" - DIFFERENT | Read (named handler) |
| q | 4E2A, only with intermediate `"` (byte 528E = 22h) | VT220 `CSI " q` character protection: 0 or 2 = off (547B := 0), 1 = on (547B := 1, then e000:733E); others ignored | manual's q is NDDLWA - DIFFERENT | Read |
| r | 4D80 | set top and bottom margins: top 0 -> 1, must be below the line count 5492; bottom 0 or missing -> 5492; needs top + 1 <= bottom <= 5492, else ignored; stored in 544C / 544D, then the cursor goes home (to the top margin when origin mode 547C is on) | NDSTBM "set top and bottom margin" | VALIDATED |
| v | 4A40 | parameter n-1 (low 4 bits) handed to the routine whose address is in 40C2 (that pointer is set at 14 places in the code, so its target depends on the state - not traced) | manual's v is NDRREC "restore rectangle" - DIFFERENT | Read (target not traced) |
| w | 4A5C -> csi_w_handler e000:4ED8 | first parameter 0-4 picks one of four actions, all starting with f000:A206 (with 9 for 0 and 4, 10 for 1-3): 1 -> e000:3AB5(C9h) twice and byte 54B1 := 0; 2 -> enter_program_key_level e000:85E0; 3 -> enter_terminal_key_level e000:8282 (names given earlier in Ghidra from their code); 0 and 4 -> e000:3AB5(CFh), plus e000:6DC0 when byte 544A is 7; then e000:6DB5. Others ignored. Read 20 December 2026: f000:A206 loads the table at 73B4 from far list 9 (levels 0 and 4) or 10 (levels 1-3); e000:3AB5 is state5440_step, a small state machine on byte 5440 (states 0-3, stepped by the codes A0h, CFh and C9h), so levels 0 and 4 step it with CFh and level 1 steps it twice with C9h. What table 73B4 and state 5440 show on screen is not traced | manual's w is NDSSKL "set soft-key level" - the routine names for 2 and 3 (program / terminal key level) support soft-key levels | Read (not decoded) |
| E F G I N O Q R S T U V W Y Z [ \ ] ^ _ ` a b d e j k o s t u x y | 4ED4 (the common exit) | ignored by this table | the manual lists CNL, CPL, CHA, CHT, SEE, SU, SD, CTC, CBT, HPA, HPR, REP, VPA, VPR, HPB, VPB, and the ND finals s t u x y - this ROM does NOT do them through this table | Read |
| z { pipe } ~ | - (outside the 40h-79h range, so ignored) | - | the manual's rectangle commands NDSAR, NDAAR, NDRAR, NDFC, NDDWA - NOT in this ROM | Read |

### SGR, `CSI ... m` (csi_m_set_attributes e000:4F6A, Read)

Each parameter in turn changes the attribute byte 5443:

| Parameter | Change to 5443 | Meaning |
|---|---|---|
| 0 | cleared | all off |
| 1 | OR the bold bit held in 544F (the bit is not fixed - a set-up choice of how "bold" shows, GUESS) | bold |
| 4 | OR 04h | underline |
| 5 | OR 20h | blink |
| 7 | OR 40h | reverse |
| 22 | AND NOT 544F | bold off |
| 24 / 25 / 27 | AND FBh / DFh / BFh | underline / blink / reverse off |
| any other | marked not valid (local flag), handling of the rest of the list at 4F7C not traced | - |

Matches VT220 SGR exactly (0 1 4 5 7 22 24 25 27). ND-12054-1 section 5.67 differs: there 1 is IGNORED,
2 = low intensity, 8 = invisible, and a "Graphic Rendition Combination Mode" chooses replacing or adding
attributes. This ROM has no 2 and no 8, has bold for 1, and has the 2x off-codes the manual lacks - so a
host program written for the ND manual will lose its low-intensity and invisible fields on this firmware.
Status: Read, and DIFFERENT from the manual.

### SM / RM, `CSI ... h` and `CSI ... l` (csi_h_l_set_reset_mode e000:503C, Read)

Any intermediate byte (528E) makes the whole command ignored. The mode numbers each prefix accepts:

| Prefix | Numbers handled | Usual VT220 names (names only - the handlers are not yet traced one by one) |
|---|---|---|
| none | 2, 4, 12, 20, 99 | 2 keyboard lock (KAM), 4 insert (IRM), 12 local echo off (SRM), 20 new line (LNM); 99 is not a VT220 mode: it only stores set/reset in byte 547D, and nothing in the ROM reads 547D (one reference only, the store) - so mode 99 has no effect |
| `?` | 1, 2, 3, 4, 5, 6, 7, 8, 18, 19, 25, 42 | 1 cursor keys, 2 ANSI / VT52, 3 132 columns (calls switch_columns_80_132_esc e000:56CE), 4 smooth scroll, 5 reverse screen, 6 origin, 7 auto wrap, 8 auto repeat, 18 print form feed, 19 print extent, 25 cursor visible, 42 national characters |
| `<` | 0, 5, 6, 7, 8 | not VT220 - a Tandberg addition. What each stores (meanings not known yet): `<0` -> bytes 5470 and 46FD, then a set-up text item is redrawn (f000:58A6) and apply_keyboard_mode_470c e000:25DC runs - so it is a keyboard-mode set-up choice; `<5` -> 4731, then set_row_count_24_plus_4731 e000:8AAA: the screen gets 24 + 4731 lines, so `CSI < 5 h` = 25 lines, `CSI < 5 l` = 24 lines (row count 5492 and bottom margin 544D follow) - Read; `<6` -> 5465 := 1 on RESET, 0 on SET (inverted); RIS sets 5465 to 1; redraw_flag_messages_in_7024_row then calls f000:C660(0674h, 14h) when it is 1 and f000:C5C2(FFh, 1Eh) when 0 - read 20 December 2026: C660 (put_text_into_7024_at_column) writes message number 0674h from column 14h into the row buffer at 7024, and C5C2 (store_cell_in_7024) puts one cell FFh at column 1Eh there (that 7024 is the status line is still a GUESS in Ghidra; the text of message 0674h not read); `<7` -> 46EA, then call_handler_73ac_by_46ea e000:6EFA: it sends command word 8024h (set) or 7C24h (reset) to acia_command_dispatch, whose command 24h stores the high byte in 7399, so `<7` sets 7399 to 80h or 7Ch - what 7399 controls is not settled (read 20 December 2026); `<8` -> stores set/reset in byte 473F; read 20 December 2026: while 473F is set, the keyboard path at e000:70E0 sends answer string 48h = SS3 `|` (8F 7C) and the one at e000:6405 sends answer string 49h = SS3 `}` (8F 7D) before the key's own handler (call [40BE]); which keys reach those two paths is not read |

ND-12054-1 has its own mode list (ANSI-numbered, e.g. "Graphic rendition comb mode" 21); to be compared.

### Device attributes, `CSI c` / `CSI > c` (csi_c_device_attributes e000:5380, Read)

Replies are sent by e000:1F46 from a table of pointers at C3C2:5DA6 (strings in segment C3C2). Bytes read
from the ROM:

| Request | When | Reply sent (exact bytes) |
|---|---|---|
| `CSI c` or `CSI 0 c` | level byte 46EC not 1 | entry 0: 9Bh `?62;1;2;6;7;8;9c` (8-bit CSI) |
| same | 46EC = 1, byte 46ED = 0 | entry 1: `ESC [?1;2c` |
| same | 46EC = 1, 46ED = 1 | entry 2: `ESC [?1;0;c` (as stored, with the extra `;`) |
| same | 46EC = 1, 46ED = 2 | entry 3: `ESC [?6c` |
| same | 46EC = 1, 46ED = 3 | entry 0 (the VT220 answer above) |
| `CSI > c` or `CSI > 0 c` | always | entry 5: 9Bh `>1;20;0c` |
| any other parameter or prefix | - | no reply |

The strings are the DEC identities: 62 = VT220 class; ?1;2 = VT100 with advanced video; ?1;0 = VT101;
?6 = VT102; >1;20;0 = VT220, firmware 2.0. So 46ED picks which older terminal the VT100 level claims to be
(a set-up choice, GUESS). Entry 4 `ESC [?12;7;1;102c` is in the table but not used by this routine. A second
copy of the strings with `?62;1;2;3;4;6;7;8;9c` and `>2;21;0c` is at c000:9994 (used elsewhere - not traced).
ESC Z sends the same reply as `CSI c`; in VT52 mode it sends entry 0Dh = `ESC / Z` (read at c000:98C8).

### Device status reports, `CSI n` (csi_n_device_status_report e000:545A, Read)

Strings are the same pointer table (entries 6-12), bytes read from the ROM at c000:98A0 onward:

| Request | Reply |
|---|---|
| `CSI 5 n` | 9Bh `0n` (terminal OK) |
| `CSI 6 n` | 9Bh row `;` column `R`; the row counts from the top margin when origin mode (547C) is on |
| `CSI ? 15 n` | 9Bh `?13n` (no printer) when byte 470F is 0, else 9Bh `?10n` (printer ready) - so 470F = printer present (corrected 11 December 2026: an earlier line here had it backwards). The `?11n` string (printer not ready) is in the table but this routine does not send it |
| `CSI ? 25 n` | 9Bh `?21n` (user keys locked, byte 46F5 set) or 9Bh `?20n` (unlocked) - matches the DCS ... pipe lock above |
| `CSI ? 26 n` | 9Bh `?27;` then a keyboard language number (several values chosen from a set-up byte - digits 1, 2, 7, 8, 45, 71 ... seen, not decoded) and the end |
| any other | no reply |

All exactly the VT220 DSR set. ND-12054-1 section 5.22 says only parameter 6 (cursor position report) is
answered and 0-5 are ignored; this ROM also answers 5 and the four `?` forms. Same for 6, extra for the rest.

Compared with ND-12054-1 section 5.17 (DA): the manual's terminal answers `CSI n c` where n = the number of
screen pages ("always 1 in an ND installation"), i.e. `CSI 1 c`. This ROM answers with the DEC VT220 identity
`CSI ?62;1;2;6;7;8;9c` instead - DIFFERENT. A host that checks for `CSI 1 c` will not recognise it.

### Media copy, `CSI i` (csi_i_media_copy e000:1E05, Read)

Byte 46F1 is the print mode (0 off, 1 auto print, 2 printer controller). Any intermediate byte: ignored.

| Request | What the code does | VT220 name |
|---|---|---|
| `CSI i` / `CSI 0 i` | print the screen (e000:78DE, framed by e000:5A32 calls) | print screen |
| `CSI 5 i` | 46F1 := 2, bytes 5285 / 5286 cleared | printer controller on |
| `CSI ? 1 i` | print the cursor line (e000:79CD) | print cursor line |
| `CSI ? 4 i` | 46F1 := 0 | auto print off |
| `CSI ? 5 i` | 46F1 := 1 | auto print on |
| `CSI 4 i` and all other numbers | nothing here - `CSI 4 i` (controller off) must be caught by the controller-mode byte path, not traced | - |

### Soft reset and conformance level, `CSI ! p` / `CSI ... " p` (csi_p_soft_reset_and_level e000:5592, Read)

| Request | What the code does |
|---|---|
| `CSI ! p` (no parameter) | soft reset (e000:561A: origin mode 547C off, keypad 46FA and 46F9 off, top margin 1, 4731 cleared, ...) - but NOT while byte 46EC is 1 (then nothing) |
| `CSI 61 " p` | 46EC := 1, then e000:73AC and the soft reset |
| `CSI 62 " p`, `CSI 62;0 " p`, `CSI 62;2 " p` | 46EC := 3, then 73AC and the soft reset |
| `CSI 62;1 " p` | 46EC := 2, then 73AC and the soft reset |
| anything else | nothing |

This is the VT220 DECSCL command, and it settles byte 46EC (VALIDATED from this code): **0 = VT52, 1 = VT100
level, 2 = VT200 level with 7-bit replies, 3 = VT200 level with 8-bit replies** (DECSCL 62;1 means 7-bit
controls). The earlier GUESS notes about 46EC are now proved. Why the replies above always start with the
8-bit 9Bh even at level 2 was not checked - the reply sender e000:354C may turn 9Bh into ESC [ at level 2.
ND-12054-1 uses `CSI ... p` for NDILWA (insert lines in work area) - DIFFERENT.

### Prefixes (csi_prefix_matches_final e000:47DA, Read)

Byte 528D holds the prefix / intermediate collected before the final. With none, every final in the table
above is allowed. With one, only these combinations get through; every other prefixed sequence is dropped:

| Prefix + final | VT220 name (ECMA / DEC) | Status |
|---|---|---|
| `CSI ? J`, `CSI ? K` | DECSED / DECSEL selective erase | Read (prefix accepted; handler branch not traced) |
| `CSI ? i` | DEC media copy forms | Read (prefix accepted) |
| `CSI ? n` | DEC device status reports | Read (prefix accepted) |
| `CSI > c` | secondary device attributes | Read (prefix accepted) |
| `CSI ? h` / `CSI ? l`, `CSI < h` / `CSI < l` | DEC private modes; the `<` form is unusual (not VT220) | Read (prefix accepted) |
| `CSI ! p` | DECSTR soft reset | Read (prefix accepted) |
| `CSI " p` | DECSCL conformance level | Read (prefix accepted) |
| `CSI " q` | DECSCA character protection | Read (prefix accepted) |

So the manual's `CSI ? n A / B / C` (clear / set / blink message LEDs) are REJECTED by this ROM: `?` is
not accepted with A, B or C. The lamps must be driven some other way here (to be found).

### `/` and `$` intermediates (Read)

| Sequence | Handler | What it does | Status |
|---|---|---|---|
| `CSI / @` | csi_slash_final_at_or_a_state e000:470C -> c000:3A3E (mode 1, no parameters) | report one screen cell back to the host (csi_slash_report_cell_or_cursor) | Read (reply format in report_cell_csi_slash c000:3914, not yet decoded) |
| `CSI row ; col / A` | same, with both parameters | report the cell at row, col | Read (same) |
| `CSI 1 $ w` | state_csi_dollar_final e000:4788 -> send_cursor_information_report e000:5742 | VT320 cursor information report (DECCIR): replies DCS (8-bit 90h) `1 $ u`, then the row (543E) `;` the column (543F) ... | Read (rest of the reply fields not yet decoded) |
| `CSI n $ w` with n other than 1 | e000:5742 jumps to 595D, which is the routine's own return | nothing - only `CSI 1 $ w` answers | Read |
| any other `$` final | dropped | - | Read |

Control characters (below 20h) and C1 codes (80h-9Fh) inside these states are carried out as usual
(c0_control_dispatch / c1_control_dispatch), as on a VT220. None of these sequences is in ND-12054-1.

Still to read for this section: csi_prefix_matches_final (which finals take `?`, `!`, `"`, `$` and space
prefixes - the manual's `CSI ? n A/B/C` LED commands and `CSI n SP @/A` scroll left/right go through it),
csi_slash_* (`CSI ... /` reports), state_csi_dollar_final, and each "Letter only" handler.

## ESC sequences (esc_final_dispatch, e000:0984)

How it dispatches (Read): controls below 20h and C1 80h-9Fh are carried out as usual; then a compiled
switch on the byte after ESC (compare tree from 09CF, plus a small table at e000:0C30 for 20h-2Bh). Any
byte not listed goes to e000:0C78, which sets the next state to e000:0CF4 (not traced yet; probably the
"skip this sequence" state - GUESS).

| ESC + | Code at | Usual meaning (VT220) | In ND-12054-1? | Status |
|---|---|---|---|---|
| SP | 0C16 (only when byte 46EC is 2 or more) -> state_esc_space e000:13A0 | `ESC SP F` -> 46EC := 2 (7-bit replies), `ESC SP G` -> 46EC := 3 (8-bit replies); other bytes 30h and up: nothing | not listed (VT220 S7C1T / S8C1T) | Read |
| # | 0B24 -> state_esc_hash e000:1242 | then: `ESC # 8` = screen alignment (e000:134E, cursor home); `ESC # 3` / `4` / `5` / `6` = line size (double height top / bottom, single width, double width; f000:7294 sets the row's size); a byte below 30h stays in the sequence (state 0CF4); controls are carried out as usual | ESC # 3/4/5/6 (NDDHLT/NDDHLB/NDSWL/NDDWL); # 8 not listed | VALIDATED (3-6 dispatch; the row-size code inside f000:7294 not traced) |
| ( and ) | 0B2E (G0 pointer 3FFC, G1 pointer 3FFE; G2 = 4000, G3 = 4002) | designate G0 / G1 | yes | Read (dispatch) |
| * and + | 0B50 (table 4000 ...) | designate G2 / G3 | not listed (manual uses ESC 1-;) | Read (dispatch) |
| 7 / 8 | 0AB6 / 0ABC | save / restore cursor (e000:0D38 / 0D98; what they store not traced) | NDSC / NDRC | Read (dispatch) |
| = / > | 0AE4 / 0AEE | keypad application / numeric: byte 46FA := 1 / 0, then e000:6FE6 with 0 / 1 | NDEAKM / NDXAKM | VALIDATED |
| D | 0A0A | index: at the bottom margin 544D the region 544C-544D scrolls up one line (f000:6BEC) - but only when byte 46F3 is set; otherwise the cursor stays. Elsewhere one row down, held at the last line 5492 | IND | VALIDATED (46F3 meaning not traced - a set-up "scroll" option, GUESS) |
| E | 09FC | next line: column 1 (e000:36FC) then exactly as D | NEL | VALIDATED |
| H | 0A4C | tab set at the cursor (e000:1EA6); ignored while byte 46F6 is set (also blocks CSI g) | HTS | VALIDATED |
| M | 0A5C | reverse index: at the top margin 544C the region scrolls down one line (only when 46F3 is set); elsewhere one row up, held at row 1 | RI | VALIDATED |
| N / O | 0A84 / 0A90 | single shift 2 / 3: points 3FFA at the G2 (4000) or G3 (4002) set entry, then e000:733E | SS2 / SS3 | VALIDATED |
| P | 0A98 | device control string: next state state_dcs_final e000:3D60 | DCS | VALIDATED |
| Z | 0AC2 | identify: answers exactly like `CSI c` (csi_c_device_attributes with 0, prefixes cleared); when 46EC is 0 it calls e000:1F46 with 0Dh instead | not listed | Read |
| [ / backslash | 0AA2 / 0AAC | CSI (next state state_csi_start e000:45D2) / string terminator (back to the normal state e000:02B4) | CSI / ST | VALIDATED |
| c | 0AFC | reset to initial state: f000:8513(0), then reset_terminal_state_esc_c e000:2646 (if it returns 0, e000:7374 as well), then e000:75C2; byte 545B is 0 during the reset | RIS | VALIDATED (dispatch; what the reset clears not traced) |
| n / o | 0B9C / 0BDC | locking shift 2 / 3: the left half in use (pointer 4004) := G2 (4000) / G3 (4002), then e000:11B4; only while byte 46EC is 2 or 3 | LS2 / LS3 | VALIDATED |
| pipe / } / ~ | 0BFC / 0BC2 / 0B82 | locking shift into the right half (pointer 4006): G3 / G2 / G1; only while byte 46EC is 2 or 3 | not listed (VT220 LS3R / LS2R / LS1R) | Read |
| 0 1-6 9 : ; | not in the switch -> 0C78 | - | manual's NDSS1-9 single shifts | Read: NOT single shifts in this ROM |

The manual's ESC 1-9 / : / ; single shifts to the ND character sets are not dispatched here - this ROM
reaches its extra sets through the VT220 G0-G3 designations instead.

### Character set designation, `ESC ( x`, `ESC ) x`, `ESC * x`, `ESC + x` (Read)

The designator (G0 3FFC, G1 3FFE, G2 4000, G3 4002) is noted in 4008; then the final byte x is read by
e000:1092 when 46EC is below 2 (VT52 / VT100 level), or by e000:0EF0 at the VT200 levels (not read yet).
At the VT100 level, `ESC *` and `ESC +` are ignored (the state goes to 0CF4).

Final bytes at the VT100 level (table e000:1144, index x - 30h), giving an internal set number:

| x | Set number | DEC name of that designator |
|---|---|---|
| 0 | 0Ah | DEC special graphics (line drawing) |
| A | 14h | United Kingdom |
| B | 00h, or 14h + byte 46F8 when byte 46F7 is 2 or more | ASCII (or the chosen national set) |
| 4 | 00h | Dutch -> treated as ASCII |
| 5, C | 17h | Finnish |
| 6, E | 18h | Norwegian / Danish |
| 7, H | 19h | Swedish |
| = | 1Ch | Swiss |
| K | 15h | German |
| Q, R | 16h | French Canadian / French (one set) |
| Y | 1Ah | Italian |
| Z | 1Bh | Spanish |
| anything else | 64h | not a known set (what 64h does is not traced) |

At the VT200 levels (e000:0EF0, table e000:1016) the same letters give the same set numbers, with these
changes: `<` = 01h (DEC supplemental), `B` = 00h plain ASCII, the backquote also = 18h (Norwegian / Danish),
and `A` (United Kingdom, 14h) has extra conditions on bytes 46FC and 46E9 (not traced). Bytes below 30h are
compared one by one with the stored name of the loaded soft character set (pointer 3FCE, name at 531E from
`DCS ... {`), so `ESC ( name` selects the soft set; any other final goes to e000:1000 (not traced).

Intermediate bytes 20h-2Fh keep the sequence going (state 0CF4). Compared with ND-12054-1: the manual lists ESC ( and ESC ) only by name, with no final bytes, and says the
G0 set is chosen by the nationality in the set-up DISPLAY MENU and that "ND software uses only the G0 set".
Its extra sets (Graphics I/Greek = set 0, Graphics II = set 6, and others in appendix A) are reached by the
single shifts ESC 0-9 / : / ;, which this ROM does not have. So: this ROM agrees on ESC ( and ESC ), adds
ESC * and ESC + and the DEC final bytes, and lacks the ND single shifts.

## Control characters (c0_control_dispatch, e000:04A8, Read)

Word table at e000:058C, index = code - 05h, codes 05h-1Bh. Every other code below 20h does nothing here.

| Code | Code at | Usual meaning | In ND-12054-1? | Status |
|---|---|---|---|---|
| 05 ENQ | 04CA -> e000:33AA; nothing in VT52 mode (46EC = 0) | answerback | not listed | Read |
| 07 BEL | 04DA -> e000:6E2F | bell | yes | Read (dispatch) |
| 08 BS | 04E0: one column left, never below column 1 (e000:36FC), then e000:2296 | backspace | yes | VALIDATED |
| 09 HT | 0500 -> e000:1EB5 | tab | yes | Read (dispatch) |
| 0A LF, 0B VT, 0C FF | 0506 -> e000:0634 with the code (one handler) | line feed; VT and FF act as line feed | manual: VT = line feed, FF = CLEAR SCREEN | Read: FF goes to the line-feed routine, not clear screen (inside 0634 not traced) |
| 0D CR | 0514: column 1 on the same row (e000:36FC) | carriage return | yes | VALIDATED |
| 0E SO / 0F SI | 0518 / 0536: the left half in use (4004) := G1 (3FFE) / G0 (3FFC), then e000:11B4; nothing in VT52 mode | shift out / in | yes | VALIDATED |
| 18 CAN | 054C: back to the normal state (02B4), cancelling a sequence; nothing in VT52 mode | cancel | not listed | Read |
| 1A SUB | 055C: back to the normal state and shows character 1Ah (e000:238E) as a mark; nothing in VT52 mode | substitute | not listed | Read |
| 1B ESC | 0574: next state = state_esc_when_46ec_is_0 (VT52 ESC table) when 46EC is 0, else esc_final_dispatch | escape | yes | VALIDATED - this proves 46EC = 0 selects the VT52 command set |
| 00, 01-04, 06, 10-17, 19, 1C-1F | - (nothing) | - | manual lists NUL, DC1, DC3 - XON/XOFF are taken by the line code before this, GUESS | Read |

## 8-bit C1 controls (c1_control_dispatch, e000:05BC, Read)

Word table at e000:05FC, index = code - 82h, codes 82h-9Ch.

| Code | What the code does | Status |
|---|---|---|
| 84 IND, 85 NEL, 88 HTS, 8D RI, 8E SS2, 8F SS3, 90 DCS, 9B CSI, 9C ST | turned into ESC + (code - 40h) and handed to esc_final_dispatch (flag 5475 set), so each acts exactly like its 7-bit ESC form above | Read |
| 82 | moves the cursor one place right, held at the line end (calls e000:3758, the same routine CSI C uses), then e000:7566 | Read; ECMA-48 calls 82h BPH, which has no cursor move - an odd use, not in the manual |
| 80, 81, 83, 86, 87, 89-8C, 91-9A, 9D-9F | nothing | Read |

The manual lists the 8-bit forms only for HTS (with ESC H); this ROM accepts the nine above.

## DCS strings (state_dcs_final e000:3D60, Read)

The first byte after DCS (ESC P or 90h) chooses the string, after a check in e000:3CBA (not traced):

| DCS + | Next state | What the code shows | Status |
|---|---|---|---|
| `P` | state_dcs_p_f_body e000:1501, flag 52A2 := 1 | PF-key string (key number, hex data, label text - the state_dcs_pf_* routines) | Read (dispatch); P and F differ only in flag 52A2, meaning of the flag not traced |
| `F` | same, flag 52A2 := 0 | as above | Read (dispatch) |
| `S` | state_dcs_s_b_body e000:19A3, 3FF4 := 0000h | message string; a 16-byte buffer at 54B6 is filled with spaces first; shown on ST (dcs_sb_after_esc_show_message_on_st) | Read (dispatch) |
| `B` | same, 3FF4 := 2000h | as S, with a different value in 3FF4 (an attribute or position - not traced) | Read (dispatch) |
| anything else | parameters cleared (5498-549E), then state_dcs_numeric_params_and_soft_char_load e000:3E6C | VT220-style `DCS params ...`: soft character load `{` (state_dcs_brace_*, sixel data) and user keys `pipe` (state_dcs_bar_*) | Read (dispatch); the finals inside are next |

ND-12054-1 describes its own DCS strings (DCS1-4 device commands, page 101); compare once the bodies are read.

### Soft character load, `DCS ... {` (in state_dcs_numeric_params_and_soft_char_load e000:3E6C, Read)

Accepted only while byte 46EC is 2 or 3 (otherwise the whole string is skipped through e000:44C6), and only
with these parameters (first parameter = 5498, then 5499, 549A, ...); anything out of range skips the string
(e000:4068):

| Parameter | Allowed | VT220 DECDLD name |
|---|---|---|
| 1st | 0 or 1 | font number |
| 2nd | 1 to 94 | first character to load (stored + 20h, so 21h-7Eh) |
| 3rd | 0 or 1 (0 also erases all soft characters first; the 0/2 test after it is dead for 2) | erase control |
| 4th | 0, 2, 3 or 4 (1 refused) | character cell width |
| 5th | 0 to 2 | 80 / 132 column font |
| 6th | 0 to 2 | text or full cell |

Byte 5331 records whether the combination is the "small cell" form (both 5th and 6th below 2). Then the
character set name and the sixel data follow (state_dcs_brace_set_name e000:42FA, state_dcs_brace_sixel_data).
This is the VT220 DECDLD command; ND-12054-1 does not have it.

### User-defined keys, `DCS Pc ; Pl |` (same routine, e000:3FEC, Read)

Accepted only while byte 46EC is 2 or 3 and the keys are not locked (byte 46F5 = 0); first parameter 0 or 1,
second 0 or 1, otherwise the string is skipped (e000:44C6).
- first parameter 0: all keys are cleared first (two 15-word tables at 3FD2 and 400A zeroed, free pointer
  3FF0 reset to 5334); 1: keys not named keep their strings;
- second parameter 0: the keys are LOCKED afterwards (46F5 := 1, so later `DCS ... |` strings are refused);
  1: they stay unlocked;
- then key number / hex string pairs follow (state_dcs_bar_key_number e000:406C).

That is exactly the VT220 DECUDK command (clear / lock parameters and 15 keys, F6-F20). Not in ND-12054-1.
Any final other than `{` and `pipe` skips the string.

## VT52 mode ESC sequences (state_esc_when_46ec_is_0, e000:06F2, Read)

When byte 46EC is 0 the byte after ESC goes here instead of esc_final_dispatch: word table e000:089E,
index = byte - 3Ch. This is the VT220's VT52 mode (46EC = 0 selects this table - proved by the ESC handler in the control-character table; 1 = VT100, 2 and 3 = VT200 levels - proved by
DECSCL, see the soft reset section).

| ESC + | Code at | VT52 meaning | Status |
|---|---|---|---|
| < | 084E | leave VT52 mode: 46EC := 1 (VT100 level), then e000:2E42(0) | VALIDATED |
| = / > | 0836 / 0840 | keypad application / numeric (46FA := 1 / 0, as in ANSI mode) | VALIDATED |
| A / B / C / D | 072A / 0758 / 0768 / 0778 | cursor up (not above row 1), down (not below the last line 5492), right (not past the line end), left (not before column 1); margins are not used | VALIDATED |
| F / G | 0786 / 0798 | graphics on / off: the left half in use (4004) := G1 / G0 | VALIDATED (VT52) |
| H | 07A6 | cursor home (row 1, column 1) | VALIDATED |
| I | 07B6 | reverse line feed: one row up; at row 1 the whole screen scrolls down (f000:6BEC) only when byte 46F3 is set | VALIDATED |
| J / K | 07E6 / 07EC | erase to end of screen (e000:3808) / to end of line (e000:37AE) | VALIDATED |
| Y row col | 0806 -> state_esc_y_row_then_column e000:08EA | direct cursor address (row and column + 20h) | Read (dispatch) |
| Z | 0814 | identify: reply entry 0Dh = `ESC / Z` (the VT52 answer); at other levels this same code sends the CSI c reply | VALIDATED |
| V / W / ] / ^ / _ | 0892 / 0872 / 088C / 0862 / 086A | V print the cursor line (e000:79CD); W printer controller on (46F1 := 2, state state_esc_w_pass_bytes_to_port_until_esc_x, so ESC X ends it) - only when byte 470F is non-zero, i.e. a printer is present (agrees with the DSR reply); ] print screen (e000:78DE); ^ auto print on (46F1 := 1); _ auto print off (46F1 := 0) | Read |
| anything else | 08E6 | ignored | Read |

ESC Y is therefore only a VT52-mode command in this ROM; in normal mode ESC Y is not dispatched.

### Function-key strings, `DCS P` / `DCS F` (state_dcs_p_f_body e000:1501 and following, Read)

Format read from the states: `DCS P|F d d hexdata / labeltext ST`
- two decimal digits = key number (e000:1501 takes the tens, 1545 the units); 1 to 16 accepted; 00 is
  accepted only with `F` (flag 52A2 = 0) - for `P` a 00 skips the string; any other number or a non-digit
  skips the string (state 195B, skip to ST);
- then hex digit pairs = the key's text, stored from 52B8 (state_dcs_pf_key_data_hex / _low);
- a `/` switches to the label text, stored from 52A8 (state_dcs_pf_label_text) - the words shown for the key;
- ST stores the key (dcs_pf_after_esc_store_key_on_st).

What key 00 with `F` means is not traced. Not the VT220 DECUDK form (that is `DCS ... pipe` above); this is
a Tandberg / ND addition. ND-12054-1 does not list it in its sequence tables (its own DCS strings are DCS1-4).

## Still to read

- the DCS bodies (PF keys, messages, soft characters, user keys) and the check at e000:3CBA;
- each "Letter only" handler above.
