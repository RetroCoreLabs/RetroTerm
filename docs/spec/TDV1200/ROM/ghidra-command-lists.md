# Host command lists read from the firmware (Ghidra)

Answers to `ghidra-prompt.md`. Every row below was read from the code in the Ghidra project
(program `/TDV1200-main`, ROMs U5 967200 and U15). Function names are the Ghidra names.
Anything not proven from the code is written **GUESS, NOT VALIDATED**.

Status: TDV 1200 (C1) in progress. TDV 2200/9 S (C2) not started. TDV 2215 (C3) written
20 December 2026 (program `/TDV2215-main`).

## TDV 1200

### How a received byte is handled

A word in RAM (40BC) holds the routine for the next received byte. Ordinary text is
`state_ground` (E000:02B4). ESC goes to `esc_final_dispatch` (E000:0984). 8-bit controls
84 85 88 8D 8E 8F 90 9B 9C act as ESC followed by the code minus 40h (so 9B is CSI).

### Operating level (RAM 46EC)

Set by `CSI 61 " p` (46EC = 1), `CSI 62 " p`, `CSI 62;0 " p`, `CSI 62;2 " p` (46EC = 3),
`CSI 62;1 " p` (46EC = 2). 0 is the value when no level was chosen.
By DEC's meaning of these sequences: 1 = VT100 level, 2 = level 2 with 7-bit answers,
3 = level 2 with 8-bit answers. The 7-bit/8-bit part is validated by `send_byte_to_host`
(8-bit only at level 3, and only with mode ?42 off).

### Control characters (c0_control_dispatch, E000:04A8)

| Code | Action read from the code |
|---|---|
| 05 ENQ | answer (start_reading_entry_46e6); ignored at level 0 |
| 07 BEL | bell |
| 08 BS | column - 1, stops at 1 |
| 09 HT | horizontal_tab |
| 0A 0B 0C | LF, VT, FF: one routine (line_feed_vt_ff) |
| 0D CR | column 1 |
| 0E SO, 0F SI | switch character set; SO ignored at level 0 |
| 18 CAN, 1A SUB | cancel the sequence |
| 1B ESC | start a sequence |

All other codes below 20h are ignored. Controls act also in the middle of a sequence.

### 8-bit controls (c1_control_dispatch, E000:05BC)

82h moves the cursor one column right (Tandberg's own; DEC leaves 82h unused).
84 85 88 8D 8E 8F 90 9B 9C act as ESC D E H M N O P [ \. All others are ignored.

### ESC sequences (esc_final_dispatch)

| Sequence | Action |
|---|---|
| ESC 7 / ESC 8 | save / restore cursor |
| ESC = / ESC > | keypad modes |
| ESC D | down one row, scrolls at the bottom margin |
| ESC E | as ESC D, then column 1 |
| ESC H | set tab stop at the cursor column |
| ESC M | up one row, scrolls at the top margin |
| ESC N / ESC O | single shift |
| ESC P | device string (see below) |
| ESC [ | CSI |
| ESC \ | string terminator |
| ESC Z | identify: answer string 13 at level 0, otherwise as CSI c |
| ESC c | full reset |
| ESC n, ESC o, ESC \|, ESC }, ESC ~ | locking shifts (n and \| only at level 2 or 3) |
| ESC # 3 / 4 | double-height line, top / bottom; line cut to half length |
| ESC # 5 | normal line |
| ESC # 6 | double-width line; line cut to half length |
| ESC # 8 | screen fill, cursor home |
| ESC ( F, ESC ) F | choose set G0 / G1 (table below) |
| ESC * F, ESC + F | choose set G2 / G3; level 2 and above only, swallowed below |
| ESC space F / ESC space G | level 2 and 3 only: F sets level 2 (7-bit answers), G sets level 3 (8-bit answers); below level 2 the byte after ESC space is swallowed |

### Character sets (state_designate_charset_level1 / level2)

| Final | Set (DEC name for the final) |
|---|---|
| 0 | line drawing |
| A | British; at level 2+ only with mode ?42 on, otherwise another set (DEC: Latin-1, **GUESS**) |
| B | ASCII; below level 2 a set-up value can replace it |
| C, 5 | Finnish |
| E, 6, ` (level 2+) | Norwegian/Danish |
| H, 7 | Swedish |
| K | German |
| Q, R | French |
| Y | Italian |
| Z | Spanish |
| = | Swiss |
| 4 | ASCII (DEC uses 4 for Dutch) |
| < (level 2+) | DEC supplemental (routine not read) |

The country names are DEC's names for the finals; they have not been checked against the
TDV 1200 character ROM.

### CSI sequences (csi_final_dispatch, E000:485C)

Up to 16 parameters. Prefix (? > < ! ") in RAM 528D, intermediate in 528E.
`csi_prefix_matches_final` rejects a prefix the final does not take.

| Final | Action |
|---|---|
| @ / P | insert / delete characters |
| A B C D | cursor up / down / right / left; up and down stop at the scroll margins |
| H, f | cursor position; origin mode honoured |
| J | erase in display (0, 1, 2); ?J also handled |
| K | erase in line; ?K also handled |
| L / M | insert / delete lines |
| X | erase characters |
| c | identify (answers below) |
| g | clear tab stops, parameters 0 and 3 only |
| h / l | set / reset mode (list below) |
| i | `CSI 0 i` print screen; `CSI 5 i` printer pass-through on (byte 46F1 := 2, a separate receive routine then takes every byte, so `CSI 4 i` is caught there); `CSI ?1 i` print cursor row; `CSI ?4 i` / `CSI ?5 i` set 46F1 to 0 / 1 (DEC: auto print off / on) |
| m | attributes (list below) |
| n | status report (answers below) |
| p | `! p` soft reset; `" p` level (above) |
| q | only with `"`: byte 547B := 1 for parameter 1, else 0 |
| r | scroll margins |
| v | Tandberg: runs local function (parameter - 1) AND 0Fh of the handler in word 40C2 (one of 7A36, 86D1, 87AD, 92FC, 9392 by state). In handler 7A36 function 0 toggles to 9392 and function 1 prints the screen. **GUESS, NOT VALIDATED**: lets the host press a local function key |
| w | Tandberg: parameters 0-4 switch a screen element on or off (**GUESS**: the function-key label line) |

No other final is acted on. In particular none of s t u z { \| } ~, which ND-12054-1 uses
for its rectangle commands (sections 5.36-5.70): those are absent from this firmware.

### Modes for CSI h / CSI l

| Prefix | Numbers |
|---|---|
| none | 2, 4, 12, 20, 99 |
| ? | 1, 2, 3, 4, 5, 6, 7, 8, 18, 19, 25, 42 |
| < | 0, 5, 6, 7, 8 |

?6 is origin mode (validated: same byte as CSI H uses). The other numbers match DEC modes
(2 keyboard lock, 4 insert, 12 local echo, 20 new line, ?1 cursor keys, ?3 132 columns,
?5 reverse screen, ?7 auto wrap, ?8 auto repeat, ?18 print form feed, ?19 print extent,
?25 cursor visible, ?42 national sets); that they behave as DEC defines is
**GUESS, NOT VALIDATED**. 99 and the < modes are Tandberg's own.

### Attributes for CSI m (byte 5443)

0 clears all; 1 sets a bit chosen at set-up (held in 544F); 4 sets 04h; 5 sets 20h;
7 sets 40h; 22, 24, 25, 27 clear them again. No other number is acted on (no colours).
Bit meanings by the standard numbers: 1 bold, 4 underline, 5 blink, 7 reverse
(**GUESS, NOT VALIDATED** that the screen shows them so).

### Answers sent to the host (send_answer_string_by_number, strings at C985E)

9B is the 8-bit CSI. Bytes copied from the ROM.

| Query | Answer |
|---|---|
| CSI c, ESC Z at level 1+ | level 1: sub-mode 46ED 0/1/2/3 gives `ESC [?1;2c` / `ESC [?1;0;c` / `ESC [?6c` / `9B ?62;1;2;6;7;8;9c`; other levels `9B ?62;1;2;6;7;8;9c` |
| CSI > c | `9B >1;20;0c` |
| CSI 5 n | `9B 0n` |
| CSI 6 n | `9B` row `;` column `R` |
| CSI ?15 n | `9B ?13n` or `9B ?10n` (byte 470F) |
| CSI ?25 n | `9B ?20n` or `9B ?21n` (byte 46F5) |
| CSI ?26 n | `9B ?27;` then a digit from a setting, rest not read |
| CSI 1 $ w | DCS `1 $ u` row `;` column `;` ... G-set digits `; @ ; BB<<` ST (DEC cursor information report) |
| ESC Z at level 0 | string 13: `ESC / Z` (pointer 5CA8h at C99E0, string at C98C8) |

The strings are stored with 9B, but `send_byte_to_host` (E000:354C) sends every byte
80h-9Fh as ESC plus (byte - 40h), so 9B goes out as `ESC [`, except at level 3 with mode
?42 off, where it goes out as the single byte 9B.
String 4, `ESC [?12;7;1;102c`, has no caller found yet.

### Device strings (ESC P ... ESC \)

`state_dcs_final` reads the parameters, then the final byte:
P and F take digits only and build one number (byte 52A7; P sets flag 52A2); S and B take
up to 16 characters of text into the buffer at 54B6 (S and B store it in two places).
Other finals go to E000:3E6C. None are DEC's (p, \|, {). What each loads is not read yet.

Read 10 December 2026 (parser state routines, comments in Ghidra): the P/F device string is a
soft-key definition. state_dcs_pf_key_number (E000:1545) adds each digit to 52A7; a key number
1-16 (or 0 when 52A2 is clear) moves on to state_dcs_pf_key_data_hex (E000:1599) and
state_dcs_pf_key_data_hex_low (E000:15F0): the key's text as pairs of hex digits. A slash (2Fh)
ends the key's text and moves to state_dcs_pf_label_text (E000:165A) and
state_dcs_pf_label_text_more (E000:1698): the key's label, again as hex digit pairs, at most 16
characters (count 52A6), stored through the pointer 3FCC. A character that is not a hex digit
moves to E000:195B (not read). state_dcs_bar_key_hex_second_digit (E000:4248) reads the second hex
digit of a key code in another DCS form (not followed further).

### Settings that change what is sent or accepted (read 10 December 2026)

Each read in the routine named; what the byte is called in the set-up menu is NOT VALIDATED.
- 46EC operating level: see "Operating level" above.
- 4719 (send_raw_byte_to_host, E000:3596): when not 1, bytes 80h-9Fh are sent to the host as
  ESC + (byte - 40h) (7-bit controls); when 1 they go out as one byte and bytes above 9Fh are dropped.
- 5445 (same routine): when 0, keyboard bytes go straight into the terminal's own parser instead
  of to the line (GUESS: local mode).
- 4714 (same routine): when set, sent bytes are also shown on the screen (GUESS: local echo).
- 470E (same routine): when set, nothing is queued for the line.
- 46F1 (line_feed_vt_ff, E000:0634): when 1, line feed, vertical tab and form feed take their own
  paths; line feed then prints the finished line (print_row) - GUESS: auto print.
- 46EF (same routine): when set, a line feed also sets 543F (GUESS: new line, CR with LF).
- 46F2 (print_screen, E000:78DE): when 0, print screen prints only the scroll region.

### Set-up menu items: text, byte, values, effect (read 20 December 2026)

**How an item is tied to its byte (read in the code).** A menu page is a record at RAM 46DC
built by E000:8A40: current values 46E6, saved copy 1B7B, item count, item list at RAM 4028.
The page builders (E000:8AEA, cases 0-7 by the table at E000:8F99, and E000:8FB0 for the
communication pages) store item numbers into 4028 one by one. menu_draw_page_from_record
(F000:A9AE) passes each item number to locate_block_by_number (F000:5BEA), which reads far
table 54CE entry 5 (RAM 54E2). U15 fills that entry at E000:0000 from the list C3C2:347E: entry 5
= C3C2:62F2, whose group 0 is C3C2:6156 (linear C9D76). There each item has 4 bytes: a text
pointer (C3C2:offset), the number of choices, and the setting index n; the byte is 46E6 + n. At
the text pointer: the item's text number, then one text number per choice. The value stored is
the choice's place in that list counted from 0 (the page shows choice [46E6 + n] at column 50,
F000:AAB0). Texts below are message numbers looked up in U15's English table (byte 7263 = 1,
see "Menu Language"). The item table and texts were read from the U15 dump with a short script
that follows those steps; the first entry (5C 5E 11 00) matches Ghidra's hexdump at C9D76.

"Effect" lists only what was read; "start" is the value written by set_setup_to_start_values
(E000:304B) when the saved copy has no 98h marker. A "case" is apply_setup_byte_n (E000:5CB8).

**Pages** (title message, items in order, from the page builders):
- CONVENIENCE MENU (1144, E000:8B1D): Menu Language, Cursor Type, Cursor Blink, Cursor Update,
  Key Click, Margin Bell, Warning Bell, Sound Level, Auto Repeat, Repeat Delay, Scroll Type,
  Video Timeout, Soft Key Nationality, Caps/Shift-Lock (only when 544A = 6), Default Soft Key
  Level, Status Line.
- DISPLAY MENU (1142, E000:8C56): Columns, Auto Wrap, VT100, National Character Set (only when
  4735 = 0), Representation of Bold, 25 Lines Display.
- GENERAL MENU (1658, E000:8D18): Mode, ID VT100, User Defined Keys, User Features, Character
  Set Mode, Nat. Char. Set = Keyb. Nat., 8 Bit Character Set, Keypad, Cursor Keys, New Line.
- PRINTER MENU (1024, E000:8E05): Print Mode, Print Region, Print Terminator, Printed Data Type.
- KEYBOARD MENU (1141, E000:8E5C): CAPS On at Power Up, Keyboard Nationality, Enable Break,
  Answerback, Compose Sequence, <X]-Key, Control 2 Key, Prefix on Control/Alt Key.
- SYSTEM MENU (1149, E000:8FE8): Baud Rate Table, Communication Channel, Printer Channel, OnLine
  Key, DMA Receiver, Transparent Mode. The DMA Receiver line is one of four items chosen by 471A /
  4727 (E000:9028): items that show "ILLEGAL VALUE" for a channel whose Echo byte is 1.
- COMM. A and COMM. B pages (E000:90B4, E000:91DF): the channel 0 and channel 1 lines below. The
  speed lines come in two item versions; E000:90CC picks the 75-19200 list when 470D = 1.

Items with a table entry but put on no page by these builders: 4707 (item 1Ah, no text),
4712 (item 25h), 4736-473C (printer type, print direction, print density, sixel, mouse), and
Mode item 55h (with a fifth choice "4010/14") and ID VT100 item 56h ("DVT240").

| Byte | Menu text | Values (stored = place) | Start | Effect read in the code |
|---|---|---|---|---|
| 46E6 | Answer-back | 0 None, 1-16 P1-P16 | 0 | E000:33AA: non-zero calls F000:A1A4(value - 1). What F000:A1A4 sends: NOT KNOWN |
| 46E7 | Auto Wrap | 0 Off, 1 On | 1 | E000:23CB: 0 jumps past the wrap code to E000:2471 (rest not read) |
| 46E8 | Enable Break | 0 No, 1 Yes | 1 | E000:3322: when 1, F000:9012(channel 470E, 1), wait F000:54CA(time), F000:9012(channel, 0); 0 does nothing. E000:335B gates a second break routine the same way |
| 46E9 | Columns | 0 = 80, 1 = 132 | 0 | get_84h_or_50h_by_flag_46e9; when changed on the page, E000:8CD5 calls F000:8513, E000:39CE, E000:56CE and E000:75C2 (not read) |
| 46EA | Control 2 Key | 0 Control, 1 Function | 0 | case 4: call_handler_73ac_by_46ea (ACIA command; which byte: NOT KNOWN) |
| 46EB | Margin Bell | 0 Off, 1 On | 0 | E000:5B9C: on (and 5472 set) compares column 543F with a position minus 8 (rest not read) |
| 46EC | Mode | 0 VT52, 1 VT100, 2 VT200 7 bits, 3 VT200 8 bits (4 "4010/14" only in item 55h) | 2 | the operating level (above); so level 0 is VT52 mode. case 6: set_40be_by_46ec, set_character_set_words_by_46ec(0) |
| 46ED | ID VT100 | 0 DVT100, 1 DVT101, 2 DVT102, 3 DVT220 | 3 | the CSI c answer at level 1 (Answers table above) |
| 46EE | Keyboard Nationality | 0 International, 1 German, 2 French, 3 Danish, 4 Norwegian, 5 Swedish, 6 Swiss (German), 7 Swiss (French) | 4 | case 8: load_table_73b4(46EE, 1) and the keyboard tables; when 4735 set, set_46f8_from_46ee |
| 46EF | New Line | 0 CR, 1 CRLF | 0 | line_feed_vt_ff: 1 also sets 543F (column 1) on LF |
| 46F0 | Print Terminator | 0 None, 1 FF | 1 | E000:79AC (print routine): when 1 calls E000:0110(0Ch); that this sends the FF: not read |
| 46F1 | Print Mode | 0 Normal, 1 Auto, 2 Controller | 0 | case 0Bh: 2 sets the receive routine 40BC to 1D85h (level 0) or 1C90h; below 2 puts 02B4h back. 1: line feed prints the line |
| 46F2 | Print Region | 0 Scroll Region, 1 Full Page | 1 | print_screen: 0 prints only the scroll region |
| 46F3 | Scroll Type | 0 No Scroll, 1 Jump, 2 Slow Smooth, 3 Medium Smooth, 4 Fast Smooth | 1 | case 0Dh: code 0, 0, 5, 6, 7 to set_6dd6_and_6de0_by_code |
| 46F5 | User Defined Keys | 0 UnLocked, 1 Locked | 0 | CSI ?25 n answers ?20n / ?21n |
| 46F6 | User Features | 0 UnLocked, 1 Locked | 0 | E000:0A4C: when 1 the call E000:1EA6 is skipped (which sequence: NOT KNOWN) |
| 46F7 | VT100 | 0 Ascii, 1 UK, 2 National | 0 | case 11h at level 0 or 1: non-zero sets 3FFC := 14h and set_byte_7262(1), 0 clears both |
| 46F8 | National Character Set | 0 English, 1 German, 2 French, 3 Finnish, 4 Danish/Norwegian, 5 Swedish, 6 Italian, 7 Spanish, 8 Swiss | 0 | case 12h: set_character_set_words_by_46ec(1) |
| 46F9 | Cursor Keys | 0 Normal, 1 Application | 0 | E000:6C23: tested for 1 in the key routine for codes B0h-EDh |
| 46FA | Keypad | 0 Numeric, 1 Application | 1 | case 14h: set_54ca_and_handler(1) |
| 46FB | Representation of Bold | 0 Normal, 1 Inverse Video, 2 Underline, 3 Low Intensity, 4 Blink, 5 Bold | 5 | case 15h: 544F (the bit SGR 1 sets) := 00h, 40h, 04h, 08h, 20h, 10h |
| 46FC | Character Set Mode | 0 Multinational, 1 National | 0 | case 16h: set_character_set_words_by_46ec(0) |
| 4704 | Cursor Type | 0 None, 1 Block, 2 Line | 1 | E000:2F9C: F000:716E(1, shape, 4705); 0 passes 0, 1 flag 0, 2 flag 1 (F000:716E not read) |
| 4705 | Cursor Blink | 0 Off, 1 On | 0 | the third argument of the same call |
| 4706 | Key Click | 0 Off, 1 On | 0 | case 20h: ACIA command 9 (on) / 0Ah (off), which set / clear bit 0 of 73A7 |
| 4707 | (no text, item 1Ah) | 0 Off, 1 On | 1 | case 21h: ACIA command 0Fh (0) / 0Eh (1) |
| 4708 | Warning Bell | 0 Off, 1 On | 1 | NOT KNOWN (no reader read) |
| 4709 | Auto Repeat | 0 Off, 1 Slow, 2 Medium, 3 Fast | 2 | case 23h: ACIA 0Dh (off) or 0Ch, then 1Bh / 1Ah / 19h for 1 / 2 / 3 |
| 470A | Repeat Delay | 0 Short, 1 Long | 0 | case 24h: ACIA 18h (0) / 17h (1) |
| 470B | Caps/Shift-Lock | 0 Caps Lock, 1 Shift Lock, 2 Off | 0 | case 25h, only when 544A = 7: ACIA 08, 9122h, 1121h / 06, 9121h, 1122h / 06, 08, 9122h, 9121h |
| 470C | Default Soft Key Level | 0 PUSH KEYS, 1 ROOT, 2 FUNC. KEYS | 2 | E000:25DC: 0 -> E000:8320, 1 -> E000:8282, 2 -> E000:84C5 |
| 470D | Baud Rate Table | 0 Table 1, 1 Table 2 | 0 | ACR bit 7 of the DUART; 1 shows the 75-19200 speed list, 0 the 50-38400 list |
| 470E | Communication Channel | 0 Channel A, 1 Channel B | 0 | which DUART channel is the host line (case 28h sets it up when changed) |
| 470F | Printer Channel | 0 None, 1 Channel A, 2 Channel B | 0 | ESC W pass-through and printer output channel (E000:5CA5); CSI ?15 n answer |
| 4710 | OnLine Key | 0 Online, 1 Toggle | 0 | case 2Ah: pick_rom_lists_by_setup_and_run |
| 4711 | DMA Receiver | 0 Off, 1 Channel A, 2 Channel B | 0 | case 2Bh: refused (back to 0) for a channel whose Echo byte (471A / 4727) is 1 |
| 4712 | Scroll Type (item 25h) | 0 Disabled, 1 Enabled | 0 | NOT KNOWN: no reference to 4712 in Ghidra, no case, no page |
| 4713 | Video Timeout | 0 Off, 1 On | 1 | case 2Dh: set_7792_minutes_times_60(4713) |
| 4714 | Transparent Mode | 0 Disabled, 1 Enabled | 0 | case 2Eh: set_word_40bc_by_flag_4714; send_raw_byte_to_host also puts sent bytes on screen when set |
| 4715 / 4722 | Transmit Speed (A / B) | place in the list: Table 1 50, 110, 134.5, 200, 300, 600, 1200, 2400, 4800, 9600, 38400; Table 2 75, 110, 134.5, 150, 300 ... 9600, 19200 | 9 (9600) | DUART CSR via set_up_duart_channel_from_setup |
| 4716 / 4723 | Receive Speed (A / B) | as Transmit Speed | 9 | same |
| 4717 / 4724 | Communication Code Parity | 0 None, 1 Even, 2 Odd, 3 Mark, 4 Space, 5-8 Even / Odd / Mark / Space No Check | 0 | DUART MR1 (0-4 checked against the data sheet; what 5-8 change: NOT KNOWN) |
| 4718 / 4725 | Communication Code Stop-Bit(s) | 0 1 bit, 1 2 bits | 0 | DUART MR2 |
| 4719 / 4726 | Communication Code Length | 0 7 bits, 1 8 bits | 1 | DUART MR1; 4719 also: 7 bits sends C1 controls as ESC + byte - 40h |
| 471A / 4727 | Echo On Transmitted Codes | 0 / 1, choice texts in the ROM "External" / "Internal" | 0 | blocks DMA Receiver on that channel when 1; channel set-up |
| 471B | Channel A Interface Select | 0 External, 1 Internal | 1 | E000:2B1E: passed to F000:8986 at start (not read) |
| 471C / 4728 | Handshake on Transmit | 0 None, 1 XON/XOFF, 2 CTS/DSR (B: DSR) | 1 | channel set-up when changed (copies 5489 / 548A) |
| 471D / 4729 | Handshake on Receive | 0 None, 1 XON/XOFF, 2 DTR | 1 | acted on only for the host channel (470E); 0 clears flag 5467 |
| 471E | Modem | 0 Inhibit, 1 Leased, 2 Dialled | 0 | case 38h: pick_rom_lists_by_setup_and_run; E000:3362 picks a break path by it |
| 471F / 472A | Transmission Delay | 0 None, 1 20 ms, 2 40 ms, 3 60 ms | 0 | set_7371_or_7373_by_level(channel, value) |
| 4720 / 472B | Handshake Threshold | 0 1/16, 1 1/8, 2 1/4 Buffer | 0 | channel set-up when changed |
| 4721 / 472C | Inverted Busy Signal | 0 No, 1 Yes | 0 | set_flow_control_settings(channel, receive, transmit, 4721 / 472C) |
| 472D | Sound Level | 0 Low, 1 Medium, 2 High | 1 | case 47h: ACIA 15h / 14h / 13h |
| 472E | Status Line | 0 Off, 1 On | 1 | case 48h: set_word_7024_c000_or_8200, set_word_6ffc_8307_or_8302 |
| 472F | Printed Data Type | 0 Multinational, 1 National Only, 2 Nat + Linedraw | 1 | read by the print routines E000:7958, 8218, 7B10 (not read) |
| 4730 | CAPS On at Power Up | 0 Off, 1 On | 0 | case 4Ah: ACIA command 5 (on) / 6 (off) |
| 4731 | 25 Lines Display | 0 Off, 1 On | 0 | last text row = 24 + 4731 (E000:8AAA) |
| 4732 | TD Cursor Pad | 0 Off, 1 On | 0 | NOT KNOWN: no reference found |
| 4733 | Compose Sequence | 0 Three Stroke, 1 Two Stroke | 0 | read at E000:6882, 7185, 719E (not read) |
| 4734 | Soft Key Nationality | 0 Permanent, 1 Transient, 2-10 English ... Swiss | 0 | read at E000:82D7, 94DD, 951C, 9552 (not read) |
| 4735 | Nat. Char. Set = Keyb. Nat. | 0 No, 1 Yes | 1 | case 4Fh: 46F8 from 46EE; with 1 the National Character Set line is left off the DISPLAY page |
| 4736-473C | Printer Type (PT88/PT89, DEC Mono, Epson), Print Direction, Print Density, Sixel Graphics Level, Sixel Print Option, Mouse Channel, Mouse Resolution | as the texts | 0 | NOT KNOWN: no reference to these bytes found, and no page shows them |
| 473D | Menu Language | 0 English, 1 German, 2 French | 0 | case 57h: set_byte_7263(1 / 2 / 3), redraw. So 7263 is the menu language |
| 473E | <X]-Key | 0 Delete, 1 Backspace | 0 | E000:33CB: the key code 7Fh is sent as 7Fh (0) or 08h (1) |
| 473F | Prefix on Control/Alt Key | 0 Disabled, 1 Enabled | 1 | read at E000:6405, 70E0 (not read) |
| 4740 | 8 Bit Character Set | 0 DEC Supp., 1 ISO Latin | 0 | case 5Ah: loads table entry 1 / 6 at 80h (0) or 4 / 9 at A1h (1) |
| 4741 | Cursor Update | 0 Slow, 1 Fast | 0 | read at E000:0738, 0962, 0E0D, 0E9E, 49E9 (not read) |

Bytes 46F4 and 46FD-4703 have no menu item in the table (46F4 is the back-space key choice read
at E000:6D4B; how it is set: not read).

**Against ND-12054-1** (the manual describes the ND native firmware, not this VT220 ROM):
- Most of the manual's set-up items (editing modes, Graphic rendition comb, Overstrike, colours,
  the GRAPHICS MENU, TAB RACK, TERMINAL ID) have no item in this ROM's table.
- Baud rate tables: the manual's Table 1 has 75 and 150; this ROM's 50-38400 list has neither.
- Start values: the manual says Table 2, Channel B and OnLine key Toggle are the defaults; this
  ROM's start values are 470D = 0 (Table 1), 470E = 0 (Channel A), 4710 = 0 (Online).
- Video timeout is in the manual's SYSTEM MENU; here it is on the CONVENIENCE page.
- Agrees: Printer channel None, DMA receiver Off, Video timeout On; Mouse channel's choices.

## Still to do for C1

- The device-string meanings; the set-up items still marked NOT KNOWN or "not read" above.
- U15 placement: the start code at F000:FF8E-FFB0 programs the chip selects: LMCS 3FF8,
  UMCS C038, MMCS 41F8, PACS 0039, MPCS A0BF. UMCS C038 makes the upper chip select cover
  C0000-FFFFF (256 KB), so U5 (F0000) and U15 (code used at C0000 and E0000) both sit in
  that block. Which address lines select U15 inside it is board wiring, not readable
  from the code.
- Version: the self-test screen shows "Firmware Revision Levels" / "Emulator  :", but the
  number is built at run time; no version text is stored in the ROMs. CORRECTED 10 December 2026: U5 holds "05.4" (FCA3:0E82) and U15 names itself "VT 220 Emulation", "TDV 1200/17 SW : 967200" and "RUBY" (see README-Ghidra.md "Which firmware this is").
- 80186 or 80188: the program uses the 80186/80188 control block (DMA at FFC0, timers),
  which both chips have, so the code alone cannot tell them apart. U5 is one 64 KB image
  holding consecutive bytes, which fits an 8-bit bus (80188), **GUESS, NOT VALIDATED**:
  a photo of the chip settles it. New evidence, 10 December 2026: the start-up writes SYSBUS = 0 into the
  82586 configuration pointer (FFFFF6), which tells that chip it sits on a 16-bit data bus
  (82586 Reference Manual 1983, section 3.1.1). That points to a 16-bit board bus and so to the
  80186 rather than the 80188 - still NOT VALIDATED until the chip is seen.

## TDV 2200/9 S (program /TDV2200-9S-main, U93 at 0000, U32 at 8000)

### Control-code table at 2473 (validated)

32 two-byte entries, handler for code n at 2473 + 2n:

| Code | Handler | Code | Handler |
|---|---|---|---|
| 00 | 24B3 ignored | 10 | 266A |
| 01 | 24B3 ignored | 11-14 | 24B3 ignored |
| 02 | 24B4 | 15 | 2681 |
| 03 | 24BA | 16 | 2692 |
| 04 | 24C0 | 17 | 269A |
| 05 | 24E6 | 18 | 26BF |
| 06 | 24F7 | 19 | 26C2 |
| 07 | 2508 | 1A | 24B3 ignored |
| 08 | 250F | 1B | 26D2 (ESC) |
| 09 | 2551 | 1C | 26ED |
| 0A | 257F | 1D | 26F4 |
| 0B | 2593 | 1E | 24B3 ignored |
| 0C | 259A | 1F | 26FA (US) |
| 0D | 25A0 | | |
| 0E | 25AB | | |
| 0F | 265D | | |

24B3 is a single RET. What each other handler does is not read yet.

## Open spec cases (TDV 2200/9 S)

1. **US (1Fh)**, handler 26FA, read from the code: it acts only when RAM byte 5953 holds
   47h ("G"); otherwise US is ignored. When it acts, it sends 1Fh to I/O port 80 (waiting for
   bit 1 of port 90), and switches the receive routine (word 5800) to 97A9. From then on
   every received byte is sent to port 80 (as 82h followed by the byte AND 7Fh) and nothing
   is written to the text screen, until CAN (18h), which puts the normal receive routines
   back (5804 := 2370, 5800 := 2320). So in "AAAA US Z" the Z goes to port 80, which is why
   it is not shown. **GUESS, NOT VALIDATED**: port 80/90 is the graphics option and 5953 = G
   means it is fitted; the hidden cursor is not explained by this code yet.

### ESC handling (TDV 2200/9 S, validated)

ESC (handler 26D2) reads the next byte. With set-up byte 5F22 = 0 (Extended Control off)
only ESC Q is taken, and it sets 5F22 := 1; any other byte returns to the normal receive
routine 2320. With 5F22 not 0 the byte goes to the dispatch at 2718:

| After ESC | Handler |
|---|---|
| [ | 284B (CSI) |
| A to L | 2996 |
| N | 28C0 |
| O | 28D1 |
| P | 8C9B |
| ^ | 2746 |
| # | 279A |
| anything else | ignored |

The chain also tests H (48h) -> 2777, but that test can never be reached: H is inside A-L
and has already gone to 2996. So 2777 is dead code from ESC.

### CSI reader (TDV 2200/9 S, 284B, validated)

- Each byte is taken AND 7Fh.
- Up to 15 parameters, each one byte (0-255), separated by `;`.
- A parameter above 255, a 16th parameter, any intermediate byte 20h-2Fh (space included)
  or any private marker 3Ch-3Fh (`< = > ?`) marks the sequence bad, and it is dropped when
  its final byte arrives. **So the 2200/9 S acts on no CSI with an intermediate or with
  `?`** (no `CSI ? ... h`, no `CSI SP ...`).
- A control byte (below 20h) inside the sequence ends it at once; the parameters are
  cleared and the control byte itself is not acted on.
- A final byte (40h and up) of a good sequence goes to 34A5.

### CSI finals (TDV 2200/9 S, validated)

Finals 40h-5Fh go through the word table at 34B0 (helper 3EDB jumps to entry final AND 1Fh);
finals 60h and up go through the compare chain 350D-352B. Handlers (what each does is not
read yet):

| Final | Handler | Final | Handler |
|---|---|---|---|
| @ | 3895 | R | 3565 |
| A | 35D3 | S | 352E |
| B | 35E8 | T | 359C |
| C | 35FB | U | 34F0 |
| D | 360E | X | 363E |
| H | 3623 | Z | 3A11 |
| J | 3735 | g | 3A3C |
| K | 372F | h | 3AC3 |
| L | 3901 | i | 3BAC |
| M | 3906 | l | 3B30 |
| P | 389A | m | 3B3A |
| | | n | 3A77 |

Every other final, including `c`, `d`, `f`, `r`, `E`, `F`, `G`, drops the sequence (28B5).
So the 2200/9 S gives **no answer to CSI c** and has no `CSI r` scroll margins, no `CSI f`.

4. **CSI i with no parameter** (handler 3BAC, read from the code): with set-up byte 5F28 not
   2, `CSI i` and `CSI 0 i` print the screen (routine 9923: optional form feed, CR, the
   screen rows, optional form feed). Every printed byte goes through 99C4, which loops until
   the printer buffer takes the byte (unless byte 5818 is set). While it loops, no received
   byte is handled, so the `*` after `CSI i` is not shown and the cursor does not move.
   **GUESS, NOT VALIDATED**: that the measured machine had no printer taking the bytes, so
   the buffer filled and the terminal kept waiting; the buffer size is not read yet.
   Also: `CSI 5 i` sends every received byte to the printer until exactly `ESC [ 4 i`.

6. **ESC # 6** (handler 279A, read from the code, not finished): ESC # is acted on only when
   set-up byte 5F24 = 2; otherwise it is ignored. `ESC # 6` acts only when RAM byte 581B =
   48h, and `ESC # 5` acts only when it is not. Each then walks the row column by column
   through routines 0142/0145/0148/0181, which are not read yet. **GUESS, NOT VALIDATED**:
   581B = 48h means "this row is double width", so `ESC # 6` changes a double-width row
   back, and on a normal row holding "AB" it does nothing. Needs 581B and 0142-0181 read.
   Progress on case 6: byte 581B is written with 48h at 23F1 and with 41h at 297B (the
   routine that ends at 2995); 0142 jumps to 146C, 0148 to 13B1. What sets each path is
   not read yet, so the double-width guess above stays unvalidated.
   23F1 (581B := 48h) is called from 3B27 (inside a CSI handler near CSI l at 3B30) and from
   9612 (a set-up/reset path). 297B (581B := 41h) has no direct CALL/JMP found; it is
   reached by a fall-through or a table not read yet. Case 6 stays open.

5. **ESC ^** (handler 2746, read from the code): saves the cursor, moves to row 19h (row 25),
   saves set-up byte 5F29 and sets it to 1, and sets byte 581B := 48h. The code at 297B is
   the way back: 581B := 41h and 5F29 restored. So `ESC ^` starts a message on row 25.
   What ends it (which byte reaches 297B) is not read yet.

   **Correction to case 6:** 581B is not a double-width marker. It is 48h while the row-25
   message is open (set by ESC ^ and at 23F1) and 41h otherwise. So `ESC # 6` acts only
   inside an ESC ^ message, and `ESC # 5` only outside one. On a normal row holding "AB",
   `ESC # 6` does nothing **if** 581B is 41h at that moment. **Settled by measurement, 12 December
   2026:** spec case B-esc-23-36 (`AB, ESC # 6, CD` on a plain screen in set-up state B) shows the
   row rewritten as character + space pairs with attribute 0Eh (the loop at 2807-2831, from column
   50h down), and the cursor at column 8. So on a plain screen 581B is 48h, ESC # 6 acts, and the
   "48h = message open" reading above is not the whole story (23F1 via 9612 at reset, not read). What `ESC # 5` does to the row
   (routines 146C/1487/13B1) is still not read.

3. **SO Y SI** (SO handler 25AB, read from the code, not finished): what SO does depends on
   set-up byte 5F24.
   - 5F24 = 1: SO selects something through 25DB/00A3 and stores it in 581D and 5823
     (a character-set shift, GUESS, NOT VALIDATED).
   - 5F24 = 2 or more: SO is ignored.
   - 5F24 = 0: SO starts its own receive loop (25C2). SI (0Fh) ends it; ESC is skipped; any
     other control byte goes to the normal control handling (232D); every byte 20h and up
     goes to 25F2, which turns it into a code by range: 20h-2Fh -> 2, 30h-3Fh -> 2658,
     40h-4Fh -> 1, 50h-5Fh -> 4, 60h-6Fh -> 0Fh, 70h-7Eh -> 0, 80h+ -> AND 7Fh and again.
     The code is then ORed with 10h and passed to 00A9, and 0Fh to 009D. So `Y` (59h)
     gives code 4 (14h to 00A9). What 00A9 and 009D draw is not read yet.

2. **Bytes 80h-FFh** (normal receive 2320, read from the code): every byte 7Fh and up has
   bit 7 removed. What then happens depends on set-up byte **5F24**, not on Extended Control
   (5F22):
   - 5F24 = 0: the byte goes through the SO graphic mapping (25F2, see case 3); codes below
     20h go to the control table.
   - 5F24 = 1: 80h-9Fh act as the C0 control 00h-1Fh; FFh is dropped; A0h-FEh are printed
     after 009D selects the character set held in 581D (the set chosen by SO, case 3).
   - 5F24 = 2 or more: FFh is dropped; the 7-bit byte is handled exactly as if it had been
     received, so 80h-9Fh act as C0 controls and A0h-FEh print as 20h-7Eh.
   So with Extended Control off, a byte C1h shows `A` when 5F24 is 2 or more. Which menu
   choice gives which value of 5F24: Attr. = 0, Underline = 1, SGR = 2 (validated, see the
   set-up menu section below).

### Set-up menu (TDV 2200/9 S, strings read from the ROM)

Menu texts found by Ghidra's string list, 8851-92C0: "Selection: Cursor up and down keys",
"Enter: ENTER key Exit: ESC key", "Locked", "Error in EAROM, call System Operator.", Key Click,
Auto Repeat, Key Rollover, Enabled/Disabled, Keyboard CAPS on power up, Display Type Select
(Normal/Inverse), Time-out, Representation, Carriage Return, Smooth, Clear Lamps, PUSH-key
Programming (Allowed/Prohibited), Numeric Pad (Numeric/Function), Preceding, Local/Rem.
(Remote), Form-feed (Before/After), Terminal Nationality (Norwegian, Danish, Swedish, USASCII,
French, German, English, Swiss, Finnish, Icelandic), Simultaneous, Transparent,
External/Internal, Toggle, Clock, Leased/Dialed, Inhibit, Stop Bits, Delay, Break Length,
Format, Char., and the page titles CONFIGURATION, Convenience, Communication.

Which menu line writes which RAM byte (5F22 Extended Control, 5F24, 5F28, 5F2F, ...) is not
read yet; the menu table near 8D90 is next.

Menu table layout (read from the bytes at 8D98 onward): each line is the label text, a 00,
then one byte (a setting number), then the number of choices, then the choice texts (some
words are stored as one-byte tokens 80h-B6h). Examples: Key Click = 14h (2 choices),
Auto Repeat = 15h, Key Rollover = 31h, CAPS on power up = 33h, Display Type = 1Bh,
**Extended Control = 22h** (2 choices), PUSH-key Programming = 27h, Clear Lamps = 20h
(3 choices), and setting 24h has 3 choices "Attr.", "SGR", and a third.
**Validated** (menu code 1A86-1AA2, reached from 8652 through 0160 -> 1904; CORRECTED 10 December 2026: 8652 is code, a compare chain on the page number (1 -> lines at 8D98, 2 -> 8E40, ...), not a table):
the menu reads the setting number n from the table, uses RAM 5F00h + n as the current value
and 5EB8h + n as a second copy, and shows `*` beside a line whose two copies differ. So
Extended Control is 5F22, and 5F24 (cases 2, 3, 6) is the 3-way
"Attr. / SGR / ..." setting.
Search for the store code: no `MVI H,5Fh` / `MOV L,A` pair found by byte search (patterns
26 5F 6F, 6F 26 5F, 26 5F 7E/77/5E: none). The four hits of 26 5F are LDA/STA 5F26, not an
index. So the setting-number to RAM link is still a GUESS; next: read the menu's ENTER
handler (string 8876 "Enter: ENTER key") to find where a choice is stored.

Menu word tokens (read from the pointer table at 920D, words at 928B-9467): the table lists
63 words in order: Bell, Both, Char., Code, key, Editing, Even, Following, Length, Line, Mode,
None, Odd, Off, On, Online, Page, Parity, Communication, Printer, Roll, Speed, Stop,
Handshake, Transmission, Type, Wrap, XON/XOFF, " of", Rendition, " bit", (empty), the baud
rates 50-19200, Underline, and the attribute names Inv/Und/Low ... Blnk, Switches,
Convenience, Function, PUSH, Tabulation-Rack, Permanent, Reset to Initial, CONFIGURATION,
Prohibited. **Validated** (token code 1E25-1E41, table base 920B stored in 5DFC at 8CE9):
a byte t of 80h or more in menu text is replaced by the word at pointer [920Bh + 2 x (t - 80h)].
80h is "Graphic", 81h "Bell", 8Eh "Off", 8Fh "On", 82h "Both". So Key Click's choices are
On/Off, Clear Lamps' are Both/Key/Syn, and **setting 24h (RAM 5F24) is "Graphic Rendition
Mode"** (80h 9Eh 8Bh), with choices starting "Attr." and "SGR" (the third not decoded yet).

Whole menu decoded with the validated token rule (menu bytes 8E40-9240). Lines that matter
for the commands (setting number = RAM 5F00h + n, validated):

| RAM | Menu line | Choices in table order |
|---|---|---|
| 5F22 | Extended Control Mode | Off, On |
| 5F24 | Graphic Rendition Mode | Attr., Underline, SGR |
| 5F28 | Printer Mode | Local/Rem., Remote, Log |
| 5F2F | Printer Form-feed | None, Before, After, Both |
| 5F2C | Underline Representation | 14 attribute combinations |
| 5F1F / 5F23 | Beginning / End of Line Wrap | Stop, Wrap |
| 5F29 | Roll/Page Mode | Roll, Page |
| 5F2A | Roll Type | Step, Smooth |

Choice order = stored value: checked for 5F2F, where the print-screen code (9923) sends a
form feed before when bit 0 is set and after when bit 1 is set, matching None=0, Before=1,
After=2, Both=3. **VALIDATED for every line, 12 December 2026** (menu_draw_choice_row,
19F0-1A53): the choice cursor C runs 1 to the number of choices (5E39), the arrow keys (B3h /
B4h / B8h) move it, and ENTER (EDh) stores C - 1 through the pointer to 5F00h + n kept at 5E35
(1A41-1A45); drawing a line shows choice (value + 1) (1A60-1A65). So the stored value is the
choice's place in the table counted from 0: 5F24 Attr. = 0, Underline = 1, SGR = 2; 5F28
Local/Rem. = 0, Remote = 1, Log = 2; and so on for every line.
So: CSI i is ignored with Printer Mode = Log (5F28 = 2); ESC # works only with
Graphic Rendition Mode = SGR (5F24 = 2); SO's graphic loop runs with
Graphic Rendition Mode = Attr. (0); and 80h-FFh print as 7-bit text with SGR.
Item rule (read from the bytes): a token word is a whole choice by itself, a plain text choice
ends with 00. This gives every line the right count (Clear Lamps: Both, Key, Syn = 3;
Form-feed: None, Before, After, Both = 4), so 5F24's choices are Attr., Underline, SGR.

## TDV 2215 (program /TDV2215-main, U31 at 0000, U32 at 2000, U33 at 4000)

Read 20 December 2026 from the 8085 code in Ghidra. Every row names the address that shows it.
Names in backticks are the Ghidra names given that day. The firmware names itself with the text
"TDV 2215" and "Rev. Lev. 11 /" at 221C-2238. Cursor: row in RAM 5E17 (1-25), column in 5E16
(1-80).

### How a received byte is handled (TDV 2215)

As on the 2200/9 S, the word at RAM 5800 holds the routine for the next host byte. The main
loop 20CD takes a byte (CALL 00BE) and jumps through 5800 with the byte in A.
`set_host_handler_and_loop` (20C6) puts a new routine in 5800; `restore_host_handler_and_loop`
(20C3) copies the default from 5802 back to 5800; `return_to_main_loop` (20C9) only loops.
Set-up line Send Receive Mode (5F2B) picks the default (21ED-2215): Simultaneous (0) gives
`host_byte_normal` (215F); Transparent (1) gives `host_byte_transparent_display` (21D4), which
writes every byte to the screen as its 7-bit value (3675) and acts on none.

`host_byte_normal` (215F):

- 20h-7Eh: written to the screen (`put_char_and_advance`, 3629).
- 00h-1Fh: through the control table `ctrl_code_table` (2973, one word per code, jump at 25A6).
- 7Fh and up (`host_byte_7f_and_up`, 2175): bit 7 removed, then by set-up byte 5F24
  (Graphic Rendition Mode):
  - 5F24 = 0 (Attr.): the byte goes through the graphic mapping 2B4C (as SO below); codes below
    20h go to the control table.
  - 5F24 = 1 (Underline): below 20h acts as the C0 control; 7Fh and FFh dropped; 20h-7Eh
    printed after 009D is called with byte 581A.
  - 5F24 = 2 (SGR): 7Fh and FFh dropped; every other byte handled as if received with bit 7
    clear (80h-9Fh act as C0 controls, A0h-FEh print as 20h-7Eh).

### Set-up lines the commands depend on (TDV 2215)

Menu lines read from the bytes at 3B82-3E99, with this ROM's token rule: a byte t of 80h or more
is the word at pointer [3921h + 2 x (t - 80h)] (`menu_token_word_pointers`; code 1F4B-1F5F, base
3921 stored in 5DFC at 2034). Each line is text, 00, setting number n, number of choices, choices.
The setting lives at RAM 5F00h + n: CSI h / l writes 5F00h + n with n taken from the table at 3E9A
(34CC), and the numbers there match the menu lines.

| RAM | Menu line | Choices in table order |
|---|---|---|
| 5F0C | Cursor Type | Line, Block |
| 5F14 / 5F15 | Key Click / Auto Repeat | On, Off |
| 5F16 | Bell | On, Off |
| 5F1F / 5F23 | Beginning / End of Line Wrap | Stop, Wrap |
| 5F20 | Clear Lamps | Both, key, Syn |
| 5F21 | Carriage Return | CR, CRLF |
| 5F22 | Extended Control Mode | Off, On |
| 5F24 | Graphic Rendition Mode | Attr., Underline, SGR |
| 5F25 | Margin Bell | On, Off |
| 5F27 | PUSH-key Programming | Allowed, Prohibited |
| 5F28 | Printer Mode | Local/Rem., Remote, Log |
| 5F29 | Roll/Page Mode | Roll, Page |
| 5F2A | Roll Type | Step, Smooth |
| 5F2B | Send Receive Mode | Simultaneous, Transparent |
| 5F2C | Underline Representation | 14 attribute combinations |
| 5F2E | Vertical Editing Mode | Following, Preceding |
| 5F2F | Printer Form-feed | None, Before, After, Both |

Stored value = place of the choice counted from 0. **This ROM's menu ENTER code was not read**;
the rule agrees with every use read here: CR also does LF when 5F21 is not 0 (CRLF, 2AE7); print
screen sends FF before for bit 0 and after for bit 1 of 5F2F (3EF9-3F12); CSI m and ESC # act only
with 5F24 = 2 (SGR); BEL sounds only with 5F16 = 0 (On, 1061).

### Control characters (TDV 2215, `ctrl_code_table` 2973, validated)

Handlers are named `ctrl_xx` in Ghidra.

| Code | Handler | Action read from the code |
|---|---|---|
| 00, 01 | 20C9 | ignored |
| 02 STX | 29B3 | sets bit 3 of port 60, 5E26 := 1 (0043 = 1489). Bit 3 is VOF (video off) by the schematic names in RetroCore's `TdvControlPorts`, not checked here |
| 03 ETX | 29B9 | clears bit 3 of port 60, 5E26 := 0 (0040 = 1476): video on, same source |
| 04 EOT | 29BF | column 1, then clears the cursor row (0106 = `clear_row_h` 1726: 00 into all 80 cells, attribute 0). On a double-width row (SGR mode) writes spaces into every second column instead |
| 05 ENQ | 29ED | once (bit 0 of 584D): sends code 01h to the keyboard, port 11 (004C = 1028) |
| 06 ACK | 2A05 | once (bit 1 of 584D): sends code 02h to the keyboard |
| 07 BEL | 2A13 | Bell = On: sends 24h to the keyboard (0055 = 1061), repeated until taken; Bell = Off: nothing |
| 08 BS | 2A1C | column - 1; at column 1 with Beginning of Line Wrap = Wrap goes to column 80 of the row above; two columns on a double-width row |
| 09 HT | 2A6C | only with Extended Control on: to the next tab stop, or column 80 if none (`next_tab_stop_column` 4133) |
| 0A LF | 2AA1 | Printer Mode = Log: prints the row first (`log_print_row_if_log_mode` 36D1). Down one row; at row 25 in Roll mode scrolls up (Step 152A or Smooth 1571, by 5F2A); in Page mode stays |
| 0B VT | 2ABD | down one row, never scrolls |
| 0C FF | 2AC9 | Log: prints the row and sends FF to the printer; then scrolls up one row (36A5) |
| 0D CR | 2ADC | column 1 (column 2 on a double-width row); with CRLF also does LF |
| 0E SO | 2AF1 | Attr.: starts the graphic loop 2B14 (same as the 2200/9 S, case 3); Underline: the attribute picked by 5F2C (2B35) is set for the text that follows; SGR: ignored |
| 0F SI | 2BB7 | Underline mode: attribute 0 for the text that follows; otherwise ignored |
| 10 DLE | 2BC8 | cursor address: next byte AND 1Fh = row - 1, the byte after AND 7Fh = column - 1 (2BD4-2C0D); row 19h+ or column 50h+ drops it. Any byte value is taken, controls too |
| 11-14 | 20C9 | ignored |
| 15 NAK | 2C10 | once (bit 2 of 584D): sends code 03h to the keyboard |
| 16 SYN | 2C25 | unless Clear Lamps = key: for each bit b set in 584D sends b + 1 + 8 (09h, 0Ah, 0Bh) to the keyboard through 004F, then 584D := 0 (`clear_lamps` 3607) |
| 17 ETB | 2C32 | clears row 25 and moves the scroll offset 5E1A back one (155B Step, 1589 Smooth): the screen scrolls down one row |
| 18 CAN | 2C5F | moves the cursor as after a written character (`advance_after_char` 362C: margin bell, End of Line Wrap) and writes nothing |
| 19 EM | 2C65 | clears the screen and homes the cursor (0109 = `clear_screen_and_home` 1752) |
| 1A SUB | 20C9 | ignored |
| 1B ESC | 2C7B | starts a sequence (below) |
| 1C FS | 2C9B | up one row, stops at row 1 (0088) |
| 1D GS | 2CA7 | cursor home, row 1 column 1 (0067 = 1343) |
| 1E RS, 1F US | 20C9 | ignored |

**GUESS, NOT VALIDATED:** keyboard codes 01h-03h light keyboard lamps 1-3 and 09h-0Bh put them out
(from the menu line "Clear Lamps" and the 2200/9 S notes; the keyboard itself was not read).
ENQ does **not** answer the host.

### ESC handling (TDV 2215, validated)

ESC (2C7B) reads the next byte. With Extended Control off (5F22 = 0) only ESC Q is taken
(5F22 := 1, `esc_extended_control_off` 2C8E); any other byte is handled as a normal received byte
(2159). With 5F22 not 0 the byte goes to `esc_final_dispatch` (2CB0):

| After ESC | Handler | Action |
|---|---|---|
| [ | 2CD6 -> 2D4C | CSI (below) |
| N x | 2DC0 | x = 20h writes a space; x 21h-7Eh writes x OR 80h; anything else dropped |
| O x | 2DD2 | x = 20h writes a space; x 30h-4Fh writes x + 50h (80h-9Fh); anything else dropped |
| P | 2DE9 | device string, only `ESC P P` (below); any other byte after ESC P is handled as a normal received byte |
| ^ | 2CEE | message on row 25 (below) |
| H | 2D17 | sets a tab stop at the cursor column (`set_tab_stop_at_cursor` 418E: '+' in the 80-byte row at 58A8) |
| # | 2D3E | only with SGR (5F24 = 2): `ESC # 5`, `ESC # 6` (below) |
| anything else | 20C3 | dropped |

What the screen codes 80h-9Fh and A1h-FEh written by ESC N / ESC O look like: NOT KNOWN
(character ROM not read).

**ESC # 5 / ESC # 6** (`esc_hash_line_width` 2F3E). RAM 5818 is 48h on a normal row and 40h on a
double-width row (36E9-373D: with SGR, a row whose cell holds attribute 0Eh; entering doubles the
cursor column, leaving halves it). `ESC # 6` acts only on a normal row: the characters of the left
half are spread to every second column and the row gets attribute 0Eh (2F93-2FBA). `ESC # 5` acts
only on a double-width row: every second character is moved back to the left half and the rest
of the row is written 00 (2F4A-2F83). Other bytes after `ESC #` are dropped.

**ESC ^ message** (`esc_caret_row25_message` 2CEE, 2EB3-2F3B): saves the cursor (5898), goes to
row 25 column 1, saves Roll/Page (5F29) and sets Page, attribute 0. Bytes 20h-7Eh are written one
after another on row 25; other controls and 7Fh+ are dropped. ESC followed by `\` ends the text;
ESC followed by any other byte: that byte is taken as a message byte. After `ESC \` the terminal
waits, handling no host byte, until keyboard routine 00BB returns FBh (2EE9-2EF2); then 019F runs,
the cursor goes back, the attribute is set again by 5F24, and 5F29 is put back. Which key gives
FBh on the 2215 keyboard: NOT KNOWN (on the 2200/9 S table it is CLEAR).

### Device string ESC P P (key programming, TDV 2215, validated)

`ESC P P d1 d2 hh hh ... ESC \` (2DF4-2E89):

- d1 d2: two digits '0'-'9' only (2EA0); key number k = 10 x d1 + d2 - 1.
- k 0-7: 12 bytes, k 8-11: 32 bytes, k 12-15: 48 bytes, k 16 and up: refused, the sequence
  ends (`pushkey_length_for_number` 1EA5). So keys 01-16.
- Then pairs of hex digits (0-9, A-F, a-f, 2E8C), each pair one byte, at most the key's length;
  a pair beyond the length drops the whole sequence (2E32), and so does a bad digit.
- ESC fills the rest with spaces, and only `\` after it stores the text (0166 = 1E2D, into the
  set-up store); any other byte drops it. A failed store goes to 2871 (not read).
- Set-up line PUSH-key Programming (5F27) is not tested on this path.

### CSI reader (TDV 2215, `csi_collect` 2D4C, validated)

Same shape as the 2200/9 S:

- Each byte AND 7Fh. Up to 15 parameters, each 0-255, separated by `;`.
- A value above 255, a 16th parameter, an intermediate 20h-2Fh or a private marker 3Ch-3Fh
  (`< = > ?`) marks the sequence bad (584F := FFh); it is dropped at its final.
- A control byte (below 20h) ends the sequence at once; the control is not acted on (2DB3).
- A good final (40h and up) goes to `csi_final_dispatch` (2FC6), a compare chain.

### CSI finals (TDV 2215, `csi_final_dispatch` 2FC6, validated)

A missing or 0 first parameter counts as 1 where a count n is taken (33DB).

| Final | Handler | Action |
|---|---|---|
| @ | 3264 | calls 0115 (17A3) with n; not read. **GUESS, NOT VALIDATED**: insert n characters (DEC meaning of the final) |
| P | 3269 | calls 011B (1816) with n; not read. **GUESS, NOT VALIDATED**: delete n characters |
| J | 3104 | erase in display: 0 cursor to end, 1 home to cursor, 2 whole screen (0109); other values dropped |
| K | 30FE | erase in line: 0 cursor to end of row, 1 start of row to cursor, 2 whole row (0106) |
| L | 32ED | calls 0190 (Vertical Editing = Following) or 0193 (Preceding), n times; not read. **GUESS, NOT VALIDATED**: insert lines |
| M | 32F2 | calls 0196 (Following) or 0199 (Preceding), n times; not read. **GUESS, NOT VALIDATED**: delete lines |
| X | 300F | writes 00 into n cells from the cursor, running on into the next rows |
| Z | 33FB | back tab: to the previous tab stop, or column 1 (`previous_tab_stop_column` 4151) |
| g | 3422 | `CSI g` / `CSI 0 g` clears the tab stop at the cursor column; `CSI 3 g` clears all; other values dropped |
| h | 34A5 | for each parameter steps its set-up value up by one, stopping at the last choice (table below) |
| l | 3512 | for each parameter sets its set-up value to 0 |
| m | 351C | attributes, only with SGR (5F24 = 2) (below) |
| n | 345B | `CSI 6 n`: cursor report (below); any other value: nothing |
| i | 358E | printer (below); ignored with Printer Mode = Log (5F28 = 2) |

Every other final, including A B C D H f r c, drops the sequence (300C -> 2DB3).
J and K 0/1 hand the end point to 010C (1778), whose inner loop was not read.
With Attr. mode (5F24 = 0), J, K, X, @, P, L and M stop at a marker cell (a cell byte 10h-1Fh,
`ANI F0h / CPI 10h`), so they act inside one field.

**CSI m** (`csi_m_attributes` 351C): parameters are taken from the last one back
(`csi_pop_last_param` 33E3) and ORed: 0 -> 0, 2 -> 2, 4 -> 4, 5 -> 8, 7 -> 1
(`sgr_code_to_attr_bits` 3583); 8 -> 0Fh and stops; 50 -> attribute writing off (00A6) and
5819 := 10h; other numbers ignored. A result of 0Eh or 0Fh from the OR is dropped. On a normal row
the value goes to the attribute register (port 70, 00A3) and is kept in 5819. `0` adds nothing,
so it does not cancel the other numbers in the same sequence. Which bit gives which look: NOT
KNOWN from the code.

**CSI h / CSI l numbers** (`csi_mode_table` 3E9A: number, setting n, number of choices):

| Number | RAM | Menu line | Number | RAM | Menu line |
|---|---|---|---|---|---|
| 7 | 5F2E | Vertical Editing Mode | 54 | 5F25 | Margin Bell |
| 31 | 5F1F | Beginning of Line Wrap | 55 | 5F15 | Auto Repeat |
| 32 | 5F21 | Carriage Return | 56 | 5F2C | Underline Representation (14) |
| 36 | 5F23 | End of Line Wrap | 60 | 5F2A | Roll Type |
| 40 | 5F2D | Printer Code Format (5) | 61 | 5F20 | Clear Lamps (3) |
| 42 | 5F0B | Printer Speed (12) | 62 | 5F24 | Graphic Rendition Mode (3) |
| 43 | 5F09 | Printer Handshake | 66 | 5F22 | Extended Control Mode |
| 47 | 5F29 | Roll/Page Mode | 67 | 5F30 | Communication Handshake (3) |
| 53 | 5F14 | Key Click | 68 | 5F0C | Cursor Type |
| 69 | 5F28 | Printer Mode (3) | 72 | 5F2F | Printer Form-feed (4) |
| 79 | 5F32 | Delay (4) | | | |

Lines without a count have two choices. Unknown numbers are skipped. Afterwards 4285 and 013F
run (not read). If Extended Control is off and 5F24 = 2, 5F24 is set to 0. If 5F24 changed, the
screen is cleared (0109) and the receive routine is chosen again (21ED).

**CSI i** (`csi_i_print` 358E): `CSI i` / `CSI 0 i` print the screen (`print_screen` 3EF0): FF
first if 5F2F bit 0, CR, rows 1-25 each ended by CR LF (blanks at the end of a row are not sent;
cells with attribute 0Fh are left out), FF last if bit 1. Every printer byte waits in
`printer_put_byte_wait` (3F97) until the printer takes it (unless 5815 is set). `CSI 5 i`: every
following byte goes to the printer until exactly `ESC [ 4 i` (string at 35F0,
`printer_passthrough_byte` 35AE); a part that did not match is sent to the printer. Other values
dropped.

### Answers sent to the host (TDV 2215)

One host command answers: **CSI 6 n** (`csi_n_cursor_report` 345B): `ESC [ r r ; c c R`, row and
column always two decimal digits (`byte_to_two_decimal_digits` 37AB), e.g. `1B 5B 30 35 3B 30 39 52`
for row 5 column 9. On a double-width row the column is halved. Only the LAST parameter is
checked, so `CSI 1;6 n` answers too. Each byte goes through `send_byte_to_host` (2557 -> 00CA,
which writes port 00).

No answer to ENQ, `CSI c`, `ESC Z` or any other host byte: the other callers of 2557 (23C6-258E)
are in the code reached through RAM 5804, not through the host routine word 5800.

### TDV 2215 against TDV 2200/9 S

| Item | TDV 2200/9 S | TDV 2215 |
|---|---|---|
| ESC finals (Extended Control on) | [ A-L N O P ^ # (H dead code) | [ N O P ^ H # |
| ESC + byte, Extended Control off | back to the normal receive routine | the byte is handled as received (printed, or acted on if a control) |
| ESC H | dead code | sets a tab stop |
| ESC A-G, I-L | 2996 | dropped |
| CSI finals | @ A B C D H J K L M P R S T U X Z g h i l m n | @ J K L M P X Z g h i l m n |
| CSI A B C D H R S T U | acted on | dropped |
| US (1Fh) | graphics port 80 when 5953 = 'G' | ignored |
| Double-width marker | 581B: 48h / 41h | 5818: 48h / 40h |
| Default receive routine | 2320 | 215F, or 21D4 with Send Receive = Transparent |

### Keyboard codes: what each one does (TDV 2215, read 20 December 2026)

Read from the 8085 code in /TDV2215-main. Each row names the address that shows it.

**How a key code arrives.** The main loop 20CD takes a host byte (00BE) and then a key. At 2127 it
first takes the next byte of the string at the pointer in RAM 5808 (a push key's text, below); when
that is empty it asks the keyboard (00BB, 213F). Either way the code goes through 214E, which jumps
through RAM 5804. 5804 is set to `key_code_dispatch` (21BA) at 20BD. So a push key's text and a
typed key take the same path, byte by byte. There is no 128-word key table as on the 2200/9 S:
21BA splits by range into compare chains (234C, 23D1) and two jump tables, `key_b0_bf_table` 238B
(16 words, index code AND 0Fh, jump at 25A0) and `key_e0_ff_table` 2421 (32 words, index code AND
1Fh, jump at 25A6).

**Sending** (`send_byte_to_host` 2557): stores the byte in 5812; with Send Receive Mode =
Transparent (5F2B not 0) calls 3675 with A = 3 first (not read); waits until the delay count 5816
is 0; calls 22FB, then 00CA (port 00) until it takes the byte; then 5816 := Delay (5F32). No
set-up line changes the byte itself: Carriage Return (CRLF) is not tested on this path.

**"Ext"** below means: only with Extended Control Mode on (5F22 not 0, test 2592); with it off the
key does nothing. ESC = 1Bh, CSI = 1B 5B (2589).

| Code | Address | What happens |
|---|---|---|
| 00h-7Fh | 21BC -> 2531 | the byte is sent as it is |
| 80h-91h, 93h, 96h, 97h, 9Bh-9Dh | 236C -> 2537 | Ext: sends ESC, then code - 40h (80h -> `ESC @`, 81h -> `ESC A` ... 9Dh -> `ESC ]`) |
| 92h, 94h, 95h, 98h | 2356-2367 | ignored |
| 99h | 2351 -> 252F | sends 09 (HT) |
| 9Ah | 234C -> 252F | sends 0A (LF) |
| 9Eh, 9Fh | 236F | ignored |
| A0h-AFh | 237D | push key 01-16 (code AND 0Fh = key 0-15): 0169 (1E72) copies the key's text from the set-up store to RAM 581C (12, 32 or 48 bytes by `pushkey_length_for_number` 1EA5), ends it with 00 and cuts trailing spaces; 5808 := 581C. Each byte then goes through 21BA as if typed (2127): bytes below 80h are sent, bytes 80h and up act as key codes |
| B0h | 238B -> 2547 | Ext: sends `CSI @` |
| B1h | 23AB | sends 1C (FS) |
| B2h | 23B0 | sends 0B (VT) |
| B3h | 23B5 | sends 18 (CAN) |
| B4h | 23BA | sends 08 (BS) |
| B5h, B6h, B7h | 238B | ignored |
| B8h | 23BF | sends 1D (GS) |
| B9h, BAh, BBh | 238B | ignored |
| BCh | 2547 | Ext: sends `CSI L` |
| BDh | 2547 | Ext: sends `CSI M` |
| BEh | 23C9 | sends `00` (30 30) |
| BFh | 23C4 | sends `000` (30 30 30) |
| C0h | 23D1 -> 2547 | Ext: sends `CSI P` |
| C1h, C2h | 2408 | ignored |
| C3h | 2411 | sends 0C (FF) |
| C4h | 2416 | sends 17 (ETB) |
| C5h | 23E0 -> 2547 | Ext: sends `CSI U` |
| C6h | 23E5 -> 2547 | Ext: sends `CSI V` |
| C7h-C9h | 2408 | ignored |
| CAh (TAB left) | 23EA -> 2547 | Ext: sends `CSI Z` |
| CBh, CCh | 2408 | ignored |
| CDh, CEh, CFh | 23EF-23FB -> 252F | sends 0D (CR), 0E (SO), 0F (SI) |
| D0h-D6h | 2408 | ignored |
| D7h | 2403 -> 2547 | Ext: sends `CSI g` |
| D8h-DAh | 2408 | ignored |
| DBh | 23FE -> 240B | sends 1B (ESC) alone, Extended Control not tested |
| DCh-DFh | 2408 | ignored |
| E0h-E9h | 2461 | sends `0`-`9` (code AND 0Fh OR 30h) |
| EAh | 2468 | sends `-` |
| EBh | 246D | sends `.` |
| ECh | 2472 | sends space |
| EDh | 2477 | sends 0D (CR) |
| EEh | 23BA | sends 08 (BS) |
| EFh | 2421 table | ignored |
| F0h (ERPAGE) | 2481 | sends 19 (EM) |
| F1h (ERLINE) | 247C | sends 04 (EOT) |
| F2h | 2486 | Ext: sends `CSI N` |
| F3h-F7h | 2421 table | ignored |
| F8h (MODE) | 2494 | local, nothing sent: 5804 := 249E, then jumps through RAM 580A (set to 20C9 at 202E, the only store found). The next key: 5804 := 21BA again; if it is not F8h it is handled as usual; if it is F8h, 36DE, 0040, 25B4 (A = 1) and 3755 run, then 20BD. What those do: NOT KNOWN (not read) |
| F9h (BREAK) | 24BA | local, no byte sent: 00D6 (0E48) sets bit 4 of 5E1F and writes it as register 5 of the chip at port 01; waits for the next key code (00BB, 24BD), which is used up; then 00D9 (0E5D) clears that bit (only when 5D51 = 3, 0E62). What bit 4 does on the line: NOT KNOWN from this code |
| FAh (LINE) | 24C9 | local: calls 3FB8 (58A5 := 1, DE := 10h, then 3FE2). What it does: NOT KNOWN (3FE2 not read) |
| FBh (CLEAR) | 24CF | local, nothing sent: if 5815 is set, 5815 := 0 and 013C runs (not read). Then Clear Lamps (5F20) = 2 (Syn): code 08h to the keyboard (24ED, 004F); otherwise 35FB: code 08h to the keyboard, 5817 := 0, then `clear_lamps` 3607. Also the key that ends an `ESC ^` message (2EE9) |
| FCh (PRINT) | 24F8 | by Printer Mode (5F28): Local/Rem. prints the screen (`print_screen` 3EF0), nothing sent; Remote: Ext: sends `CSI i`; Log: nothing |
| FDh (PRINT) | 2517 | Printer Mode = Remote only: Ext: sends `CSI 4 i`; otherwise nothing |
| FEh, FFh | 2421 table | ignored |

Counts over 80h-FFh (128 codes): 67 send bytes (some only with Extended Control on, FCh and FDh
only by Printer Mode), 16 send a push key's stored text, 4 local only (F8h, F9h, FAh, FBh),
41 ignored. NOT KNOWN: what MODE does on its second press, what LINE does, what bit 4 written by
BREAK does on the line.

**Against the 2200/9 S** (U93 3D09): no string table; each code is a compare or a jump-table
entry. 00h-7Fh are sent as they are, where the 2200/9 S (by its findings file, not re-read here) looks codes below A0h up by
(code AND 7Fh).
Escape and CSI keys depend on Extended Control Mode; push keys are fed back through the key path.

## Comparison grid (C4) - TDV 1200 against TDV 2200/9 S

Only what has been read from the ROMs above. TDV 2215 column filled 20 December 2026 (see the TDV 2215 section).

| Item | TDV 1200 | TDV 2200/9 S | TDV 2215 |
|---|---|---|---|
| CSI private marker `?` `<` `>` | acted on (`?` and `<` modes, `CSI > c`) | sequence dropped | sequence dropped (2D4C) |
| CSI intermediate (`SP`, `"`, `$`) | acted on (`"p`, `$w`, `SP` via ESC) | sequence dropped | sequence dropped (2D4C) |
| `CSI c` device attributes | answers | dropped, no answer | dropped, no answer |
| `CSI f`, `CSI r` | acted on | dropped | dropped |
| `CSI E F G d` | not in the final list | dropped | dropped |
| `CSI g h i l m n` | acted on | acted on | acted on |
| `CSI R S T U X Z` | not in the final list | acted on | X and Z acted on; R S T U dropped |
| `CSI A B C D H` | acted on | acted on | dropped |
| ESC finals | 7 8 = > D E H M N O P [ \ Z c n o \| } ~ # ( ) * + SP | [ A-L N O P ^ # (with Extended Control on) | [ N O P ^ H # (with Extended Control on) |
| ESC with Extended Control off | no such switch | only ESC Q (turns it on) | only ESC Q; any other byte is handled as received |
| 8-bit controls 80h-9Fh | C1, act as ESC + (byte - 40h) | top bit removed, then act as C0 (Graphic Rendition Mode = SGR) | same (2175) |
| US (1Fh) | not a graphics entry | sends the following bytes to port 80 until CAN, when 5953 = "G" | ignored |
| `CSI i` print screen | csi_i_media_copy | prints; ignored with Printer Mode = Log (GUESS on value) | prints (3EF0); ignored with Printer Mode = Log (5F28 = 2) |
| `ESC ^` row-25 message | not in the ESC list | opens a message on row 25 | opens a message on row 25 (2CEE) |

5b. **ESC ^ message, how it ends** (28F5-297F, read from the code): after ESC ^ every byte
   20h-7Eh is written on row 25 one place after another; control bytes and 7Fh and up are
   dropped; ESC followed by anything but `\` is dropped. `ESC \` ends the text. The terminal
   then **waits**, looping on routine 00BB until it returns FBh, and handles no host byte in
   that time. After that it puts back what row 25 held (saved at 58A3), puts the cursor back
   where it was before ESC ^ (saved at 58A0), and sets 581B back to 41h.
   **VALIDATED 12 December 2026**: 00BB is a jump to 0CCC, get_keyboard_byte, and keyboard code
   FBh is CLEAR - Ctrl+F4 (key F54) on the NOTIS 4580 keyboard, from its measured code table
   (`src/RetroTerm.Core/Terminal/Emulators/TDV/Tdv4580KeyboardTables.cs`; `docs/spec/Keyboards/keyboard-spec.md`).
   ESC followed by a byte other than `\` (2936 -> 28F8): that byte is looked at again as a message
   byte, so a printable one is written. RetroTerm does all of this since 12 December 2026.
   00BB jumps to 0CCC, which takes one byte from a queue (0EF7: pointers 5DBD/5D9D) with
   interrupts off and returns carry set when the queue is empty. Supporting evidence (not
   proof): in RetroTerm's measured NOTIS 4580 keyboard table the key F54 (F4, cap CLEAR) sends
   FBh in its fourth column. **GUESS, NOT VALIDATED**: the queue at 5D9D-5DBD is the keyboard
   queue and FBh is CLEAR, so the message stays until CLEAR is pressed.
   The queue is filled by 0EEB (vector 018D), called at 0452 from code that runs on the
   interrupt path (0403-045D, RIM and a jump through 5C12/5C1C). Which interrupt (keyboard
   or line) is not read yet, so the CLEAR reading stays a GUESS.

3b. **SO Y SI, what is drawn** (read from the code): in the SO loop (Graphic Rendition Mode =
   Attr., 5F24 = 0) the byte `Y` (59h) becomes code 4 (25F2), and 2602 passes 4 OR 10h =
   **14h to 00A9**. 00A9 (148E) stores that byte straight into screen memory: page 60h + the
   row (row plus the scroll offset 5E1A, wrapped at 19h = 25 rows), column L - 1, waiting
   for bit 7 of RIM (the display's free time) before it writes. Then 0Fh goes to 009D
   (13D4), which writes the low 6 bits to port 70 the same way. So `SO Y SI` writes one
   screen cell holding 14h, a byte below 20h, i.e. a marker cell, not a letter Y; SI ends
   the loop. **GUESS, NOT VALIDATED**: the cell bytes 10h-1Fh are attribute markers whose
   low 4 bits pick the attribute (Y gives 4); the character generator ROM U63 would show how
   a 14h cell is drawn. The mapping by range is read: 20h-2Fh -> 12h, 40h-4Fh -> 11h,
   50h-5Fh -> 14h, 60h-6Fh -> 1Fh, 70h-7Eh -> 10h, 30h-3Fh -> 2658 (not read).

### TDV 1200: bytes inside a string (read 10 December 2026)

The string state E000:195B (`state_string_until_st_or_esc`) ends on 9Ch (8-bit ST) or on ESC \
(E000:1986). Every other byte goes to E000:3CBA (`string_byte_run_controls`):
0A-0D are ignored; the other bytes below 20h run as normal C0 controls (`c0_control_dispatch`);
80h-9Fh run as C1 controls (`c1_control_dispatch`); 20h-7Fh and A0h-FFh are dropped.
ESC followed by anything but \ goes to the normal ESC final dispatch (E000:0984).
Entered from six places at E000:153D-16BF: one is in state_dcs_p_f_body (a DCS reader, named earlier); the other five (E000:1545, 1599, 15F0, 165A, 1698) are the next states of the same DCS: state_dcs_p_f_body sets the next-byte handler 40BC to 1545, 1545 sets 1599, 1599 sets 15F0 or 165A, 15F0 sets 1599 or 165A, 165A sets 1698, 1698 sets 165A (each a MOV [40BC] found by byte search, no other setter). Validated. In each case the jump is taken when the byte is not one the reader accepts, so the rest of that string is skipped up to ST. Whether OSC, APC or PM also reach it is not read.

### TDV 1200: the DCS read by state_dcs_p_f_body (read 10 December 2026)

Read from E000:1520-16E8 (state_dcs_p_f_body and state_dcs_p_f_step1..5):
- step 1 (1545): decimal digits build a key number in 52A7. 1 to 16 is accepted (0 only if
  52A2 is 0); anything else goes to the ignore state 195B.
- step 2 / step 3 (1599, 15F0): bytes are taken as hex digits (hex_digit_value_or_minus1, 0-9 A-F
  a-f); a byte that is not a hex digit goes to the ignore state. The digits are stored through
  the pointer 3FCC, first set to 52B8. A '/' switches the pointer to 52A8 and moves to step 4.
- steps 4 and 5 (165A, 1698) read the part after '/'; not read in detail yet.
So the string is: key number (1-16), hex digits, '/', label text. VALIDATED against ND-12054-1
section 6.2 (page 116): DCS P XX data/text ST loads PUSH-key XX (1-16), data as two hex digits
per character, '/' then the label text; DCS F is PROGRAM-key loading. 52B8 holds the key data,
52A8 the label.
DIFFERENCE from the manual: the manual says that after a format error "subsequently received
characters will be treated as normal characters". This ROM (01.0) goes to the ignore state
E000:195B instead, which drops printable bytes up to ST. The manual is for version 3.03.

### TDV 1200: two reports ending in "/" (E000:047C)

E000:047C (send_report_slash_b_or_slash_c) sends one of two reports to the host, read from the code:
- arg2 not 0: ESC [ row ; column / B (E000:0429), row from 6D26, column from 6D25.
- arg2 0: ESC [ n1 ; n2 ; n3 / C (E000:038C) about the cell at row arg1, column arg2: n1 = cell word >> 10,
  n2 = 2 bits of the cell word, n3 = a per-row value. Meaning of the bits: not read.
No direct call to E000:047C was found by byte search; what triggers it is not found.
A text search of ND-12054-1 (version 3.03) for "/B", "/C" and <2F> found no such report (a search, not a full read): its cursor report is
CPR, CSI line ; column R (section 5.8). So these two reports are either only in ROM 01.0 or
undocumented; not settled.

### TDV 1200: CSI v and CSI w in ROM 01.0 vs the manual

csi_final_dispatch picks its handler from a word table at E000:4E60, index = final - 40h (read).
- CSI v (entry 36h, E000:4A40): calls the routine whose address is in 40C2 with (a stored value - 1) AND 0Fh,
  then state5440_step(A0h). Where that value comes from is not traced.
- CSI w (entry 37h, E000:4A5C): csi_w_handler, which ends with state5440_step(CFh).
- CSI h / CSI l: E000:503C(1) / E000:503C(0).
ND-12054-1 (version 3.03) section 5.49 names CSI n v NDRREC, restore rectangle, n = 0-3, and CSI s w
NDSSKL, set soft-key level. The ROM's CSI v does not do what 5.49 describes (no rectangle code seen;
the save-rectangle final u is absent from this ROM's table). What CSI v does in ROM 01.0: not settled.

### TDV 1200: csi_w_handler (E000:4ED8) and the label sets

Read: csi_w_handler switches on the byte at 5498 (0-4), not on a value passed in. 1: 54B1 := 0, load_table_73b4(10,1),
state5440_step(C9) twice, E000:6DB5. 2: 5440 := 0, load_table_73b4(10,1), E000:85E0, E000:6DB5.
3: 5440 := 0, load_table_73b4(10,1), init_labels_4050, E000:6DB5. 0 and 4: load_table_73b4(9,1), E000:6DC0 if 544A = 7,
state5440_step(CF). It does not call select_label_set_0_to_7 (E000:87AD). Where 5498 is set, and whether
this is the manual's NDSSKL (CSI s w, set soft-key level): not read / GUESS, NOT VALIDATED.
select_label_set_0_to_7 picks one of 8 label sets for 4050-405E (the 8 function-key label slots
drawn by draw_8_labels_4050) and sets the routine pointer 40C2 for some of them.
Resolved: 5498 is the first CSI parameter. state_dcs_final clears 5498-549E on entry (E000:3DF8-3E0A, read)
and csi_run_single_digit stores parameter 1 there. So csi_w_handler switches on its first parameter:
1, 2, 3 each have their own branch, 0 and 4 share one, 5 and up do nothing.
ND-12054-1 5.55 NDSSKL (CSI s w): 1 PUSH-key level, 2 PROGRAM-key level, 3 TERMINAL-key level, 4-6 the same
with labels suppressed, default 1. ROM 01.0 matches in having levels 1-3; it has no 5 or 6, and 0 and 4 go
the same way (not to level 1 as the default would). Which level each ROM branch is: not checked.
Validated 2026-12-10: CSI 2 w calls enter_program_key_level (E000:85E0), which draws the 8 soft-key labels
and sets 40C2 to start_program_key_playback, so the soft keys play the strings loaded by DCS F into table 40DC.
That is ND-12054-1's "2 = PROGRAM-key level". DCS P sets 52A2 := 1 and stores into a separate table at 019C;
DCS F sets 52A2 := 0 and stores into 40DD + slot x 61h. Levels 1 and 3 not checked yet.
CSI 3 w calls enter_terminal_key_level (E000:8282, was init_labels_4050): sets 40C2 := select_label_set_0_to_7, so soft keys switch the terminal's own label sets. CSI 1 w (PUSH-key level) goes through state5440_step(C9) twice; not settled.
PUSH keys: enter_push_key_level (E000:8320) sets 40C2 := start_push_key_playback (E000:86D1), which plays table 01AC + n x 61h (count, then data at 019C + n x 61h + 11h = where DCS P stores). Both key tables are 16 slots of 61h; slot layout PUSH: count +10h, data +11h (what +0..+0Fh holds: not read; a 16-character label there is a GUESS, NOT VALIDATED); PROGRAM (40DC): count +0, data +1 (label position not read).

### TDV 1200: DCS p1;p2;p3;p4;p5;p6 { (state_dcs_numeric_params, E000:3E6C)

Read: '{' is accepted only when byte 46EC is 2 or 3. Then 40BC := state_dcs_skip_until_st and the
parameters are checked; any failure goes to E000:4068 (not read):
p1 (5498) 0-1; p2 (5499) 1-5Eh; p3 (549A) 0-2; p4 (549B) 0-4 but not 1; p5 (549C) 0-2; p6 (549D) 0-2.
p5 and p6 both below 2 -> 5331 := 1; (p4,p5,p6) = (2,2,0|1) or (3,2,2) -> 5331 := 0; others fail.
p3 = 0 or 2: E000:3E48(1, 3Fh, 530E) then E000:3E24([547F], 21h.., 530E) in a loop from 21h (rest not read).
These six parameters line up one for one with DEC's DECDLD (soft character set load:
Pfn;Pcn;Pe;Pcmw;Pss;Pt {, Pcn 1-94, Pe erase 0-2, Pcmw 1 not allowed). That match is from memory of the DEC
documentation, which is not in this repository: GUESS, NOT VALIDATED. ND-12054-1 has no DCS { entry (text search).
Read further: E000:3E48 = read_16_bytes_557c_row_col(set, code, buffer) and E000:3E24 = write_16_bytes_557c_row_col
(set, code, buffer), index = set x 128 + code, 16 bytes each (F000:592C / F000:5A48). For p3 = 0 or 2 the ROM reads the
16 bytes of code 3Fh ('?') in set 1 into 530E and writes them to every code from 21h on in set [547F]: the erase
fills the loadable set with copies of one 16-byte pattern. 16 bytes per code, indexed by set and character code,
is a character pattern table; so this string loads character patterns (the DECDLD reading above becomes much
stronger, still not checked against a DEC manual). E000:4068 (any bad parameter) just returns, leaving
40BC = state_dcs_skip_until_st, so the rest of the string is dropped.
CORRECTION: the number/hex states belong to DCS p1;p2 | (final 7Ch, E000:3FEC), not to '{'.
state_dcs_bar_key_number (E000:406C) reads a decimal key number up to '/', accepts 17-34 except 22, 27, 30
(15 keys, mapped 0-14, table 3FD2), then state_dcs_bar_key_hex_string (E000:41EE) reads hex digits until ';'.
Shape: key/hex;key/hex... These 15 numbers are DEC's F6-F20 codes and the layout is DECUDK, from memory of DEC
documentation not in the repository: GUESS, NOT VALIDATED. The '{' path goes on at E000:42FA (via 3FB8), not read.
DCS p1..p6 { : state_dcs_brace_set_name (E000:42FA) reads up to 2 intermediates 20h-2Fh + a final 30h-7Eh into 531E; state_dcs_brace_sixel_data (E000:4366) reads bytes 3Fh-7Fh as 6-bit columns (byte - 3Fh) into 5322 (upper) and, after '/', 532A (lower), max [530A] columns; ';' and the end store one character (E000:43E8). Read in full: this is a sixel soft-character load in the shape of DEC DECDLD (DEC manual not in repo, so the name is from memory).
Soft keys: key codes A0h-A7h go to soft_key_pressed (E000:62D8) with 0-7 (handle_key_code E000:6532-6547, read), which calls the level's routine in 40C2 and sends A0h to state5440_step. CSI v makes the same two calls; so CSI n v is very likely 'press soft key n' (GUESS until [BP-4] is traced).
VALIDATED: CSI n v = press soft key n. csi_final_dispatch stores 5498 (first parameter) in [BP-4] at E000:4890 and jumps straight to 4A40, which passes (n-1) AND 0Fh to the 40C2 routine and sends A0h, exactly as soft_key_pressed does for key codes A0h-A7h. n = 0/omitted gives 15, effect not read.
Key codes in handle_special_key_code (E000:632C), read: A0-A7 and A8-AF soft keys 0-7; 86h back to TERMINAL level; DEh send_break_for_time(E9h); DFh send_break_with_output_line(0DACh); BAh E000:6E41, CAh E000:6E03, CDh E000:6DCB not understood: their callees use F000:C56C (clear_words_7024_from_index) and F000:C660(text offset, n) with offsets 064B/06BE/0695 whose segment is the open DS question (A9). Left for later.
Messages: put_text_into_7024_at_column (F000:C660) -> get_message_text_by_number (F000:53F2): number < 4E20h = group (n>>9) + index (n AND 1FFh) via far-pointer table [54DE]; >= 4E20h via [54CE]; both offset by [7263]*4. 7263 is written only by set_byte_7263 (F000:59C0); one caller (E000:26E0) passes setup byte [473D] + 1. [54DE] has no direct store in code (byte search for MOV [54DE] found none): filled some other way, not found. That 7263 is the language: GUESS, NOT VALIDATED.
Message texts: C000 holds zero-terminated texts in a row, several languages side by side (C000:514D 'LOCAL', then 'LIGNE', 'Lent', 'Rapide' = French). No word pointer to them was found in C000 by byte search, so get_message_text_by_number most likely counts texts or uses a far-pointer table built elsewhere: NOT VALIDATED. Next: read the rest of get_message_text_by_number (after F000:544A) to see how it walks to message n.
get_message_text_by_number read further (F000:544A-5470): [54DE]+group*4 (+[7263]*4) gives a far pointer to a far pointer; that points to a WORD table, entry = index*2 gives the near offset of the text in the same segment. Then the copy loop (from F000:5476) treats FFh as a flag and bytes below 20h except LF specially (calls with 1,2). C000 holds word tables of near offsets next to texts, e.g. C000:9A00.. (5CF6, 5CFA, ... 5DA2) followed by text 'RUBY..', and C000:5166.. (105C, 1066, ...). Which table is message group 3 is still open: needs [54DE], filled outside any direct store (block copy at start-up: NOT VALIDATED).
RAM 54DE: the only instruction bytes holding 'de 54' are the read in get_message_text_by_number. Block copies in ROM: far_string_copy (E000:9786) and move_stack_to_segment (F000:50FF) only. So 54DE is written through a base+index or a copy whose destination is computed; not found. PARKED; message texts of the flag row stay unknown.
Ordinary key handlers (word 40BE, by 46EC): 0 -> E000:6996, 1 -> E000:691F, 2/3 -> E000:687D. 6996 and 691F first call E000:32D5 (key code through E000:33C1 with the value from E000:328A, then range checks 80h-9Fh and 46EC) and send with send_byte_to_host; 691F treats 8Ch, 8Dh, 8Fh, 9Fh, CBh, DBh specially (E000:6BB5, 6C1F); 687D checks 46EE = 6 and the characters 22h 27h 2Ah 5Eh 60h 7Eh (the accent/dead-key characters: GUESS). Not yet understood.
E000:2AF0 (arg 0): F000:8BB6(0, 4742h, 800h, 4F42h, 100h, [4720]) then 5445 := 1, E000:2BCB. F000:8BB6 sets 731A = size>>4 (or >>2), 72EE/72ED = 0Fh/10h (or 3/4), 72F2 = first buffer. Two RAM areas 4742 (2048 bytes) and 4F42 (256 bytes) handed to one set-up routine: a pair of buffers, perhaps the line receive and send buffers (GUESS, NOT VALIDATED). Not named yet.
CLUE for the DS question (A9): E000:1A4A builds far pointers with segment C3C2h and offsets 52F8, 52FE, 5302 (chosen by setup bytes 471E, 4710, 4721). C3C2:52F8 = linear C8F18, inside the C000 ROM. So the code addresses ROM data through segment C3C2 with offsets in the 52xx range, the same range as many 'RAM' words read so far. If DS = C3C2 for this code, some of the 4xxx-5xxx addresses called RAM in these notes may be ROM constants. NOT VALIDATED; must be settled before trusting any data address.
DS question, checked: the interrupt handlers load DS = 0 (F000:1835 SUB AX,AX / MOV DS,AX in isr_nmi_vector2; F000:19B4 same in isr_timer0_timer2_vectors8_19), so in interrupt code the data words are at segment 0 (RAM). C3C2 never goes into DS by a MOV AX,imm (no 'B8 C2 C3' in the ROM); it appears only as the segment half of far pointers in tables (C000:70A0.., C000:940E..) and in E000:1A4A. So the earlier clue is withdrawn: C3C2 is a far data segment for ROM tables, not DS. DS outside interrupts: still not proven (move_stack_to_segment copies SS into DS at F000:50EE).
DS SETTLED (as read): reset_start F000:FF80 loads DS = SS = ES = 0. The only other 'MOV DS' instructions in the whole ROM (byte search 8E D8, 10 hits): interrupt handlers (DS := 0), move_stack_to_segment (DS := SS, which is 0, around a copy; saved and restored with PUSH/POP DS), and five in the checksum code at F000:161B-16DA (not checked whether they restore DS). So normal code runs with DS = 0: the data words in these notes are RAM in segment 0. C3C2 is only a far segment for ROM tables. A9 item 'DS/ES' can be answered from the code; the checksum caveat stays.
DS caveat closed: checksum_64k_segment PUSH DS (F000:1615) ... MOV DS,AX (161B) ... POP DS (162A); the other four (F000:162E, 1668, 16BC, 16D4) are interrupt-handler entries (PUSHA, STI, PUSH ES/DS) like the ones that load DS = 0. RESULT: DS = 0 for all code (as read). The queued question about DS/ES is answered from the code and comes off the list.
select_label_set_0_to_7 (TERMINAL level soft keys, jump table E000:8882), read: key0 (87C6) state5440_step(CFh) + F000:A206; key1 (87DE) new labels 046x/047x and 40C2 := soft_keys_of_label_set_1; key2 (881F) enter_program_key_level; key3 (8824) wait_until_5491_zero_if_46f3_above_1 + C000:37CC; key4 (8839) same wait + C000:3485 + E000:39CE + enter_terminal_key_level; key5 (885B) init_labels_4050_set_b; key6 (8860) new labels and 40C2 := E000:8894; key7 (887D) E000:726C. Unnamed targets C000:37CC, C000:3485, E000:8894, E000:726C, E000:39CE are next.
build_duart_mode_bytes (F000:00BA): setup 4716 (0-4) -> mode bits 10h/00h/04h/0Ch/08h, setup 4718 -> low bits 2 or 3, setup 470D -> receive mask FFh/7Fh. Parity and data-bit meaning: GUESS, NOT VALIDATED (no 2681 data sheet read).
MR1 mapping checked against MC68681 data sheet (Datasheets folder): setup 4716 0 none/1 even/2 odd/3 force high/4 force low; 4718 0 = 7 bits else 8; 20h block error mode. Write to MR1 itself not yet read.
CORRECTION: earlier note had parity from 4716 and data bits from 4718; read in full: parity = setup 4717, stop bits = 4718, data bits = 4719, speeds = 4715 (CSRA low) and 4716 (CSRA high), 470D = ACR bit 7 (baud set), NOT a receive mask. Selector 2 (5445 = 0) sets MR2 local loopback. Routine renamed write_duart_channel_mode (F000:00BA).
Speed table F000:01A4 (13 words, CS = F001 so targets +10h; case blocks disassembled in Ghidra F000:0156-01A3). Setup value -> CSR code -> rate (data sheet CSR table, ACR bit 7 = 0 / = 1): 0 -> 0 50/75; 1 -> 1 110; 2 -> 2 134.5; 3 -> 3 200/150; 4 -> 4 300; 5 -> 5 600; 6 -> 6 1200; 7 -> 8 2400; 8 -> 9 4800; 9 -> 0Bh 9600; 10 -> 0Ch 38400/19200; 11 -> 7 1050/2000; 12 -> 0Ah 7200/1800; above 12 -> 0Bh 9600. Rates read from the PDF text of the CSR table, whose code column was damaged by text extraction; rows counted 0-15 in order.
Channel 1 set-up: program_duart_channel_1_from_setup (E000:2C1D) passes setup 4722-4726 in the same order as channel 0's 4715-4719 (speed low nibble, speed high nibble, parity, stop, data bits); same 470D speed table bit (ACR is shared).
Speeds: CSR high nibble = receiver, low = transmitter (data sheet). So channel 0: 4715 transmit, 4716 receive; channel 1: 4722 transmit, 4723 receive.
PARKED: F000:49FF has no caller found (no CALL, no far pointer, no FF 49 or EF 49 bytes). It sits right after the function ending at F000:49FE. Possibly not reachable; not named.
46EC = 0 escape set: c0_control_dispatch sends ESC to state_esc_when_46ec_is_0 (E000:06F2); letters < = > A B C D F G H I J K V W Y Z ] ^ _ handled (table E000:089E). ESC Y -> state_esc_y_row_then_column (E000:08EA). Looks like the VT52 set: GUESS, NOT VALIDATED.
Cases read (46EC = 0 escape set): C = column 543F plus 1 up to the right limit; D = column minus 1 down to 1; F = select_character_set_by_code([3FFE]) with 4004 := 3FFE; G = same with 3FFC; H = cursor to row 1 column 1; I = row minus 1, or at row 1 (when 46F3 set) insert_or_delete_lines on the whole screen; J = E000:3808 (not read); K = erase_columns_in_line from the cursor column to the end of the line; Y = row/column follow; Z = when 46EC = 0 send_answer_string_by_number(0Dh), else clears 528D/528E and E000:5380(0).
Remaining cases read: '=' 46FA := 1, set_54ca_and_handler(0); '>' 46FA := 0, set_54ca_and_handler(1); '<' 46EC := 1, 40BE := ordinary_key_handler_46ec_1, E000:2E42(0) (leaves this escape set); '^' 46F1 := 1; '_' 46F1 := 0; 'W' only when 470F set: state := E000:1D85, 46F1 := 2, 5287 := 0; ']' print_screen; 'V' print_row(current row); 'J' E000:3808 = erase_columns_in_line from the cursor plus clearing the lines below (set_line_size / F000:6214 calls, not read in detail).
ESC W (46EC = 0, 470F set): bytes pass to retry_send_byte_on_port_23eb until ESC X; read in state_esc_w_pass_bytes_to_port_until_esc_x (E000:1D85).
Read: 23EB is copied from setup byte 470F (set_23eb_23ea_columns_and_470f, E000:2FD9, also 5CA5), 23EA from the line width (get_84h_or_50h_by_flag_46e9). So setup 470F picks the output channel for ESC W pass-through and retry_send_byte_on_port_23eb: 0 = none (ESC W ignored), 1 = channel 0, 2 = channel 1. That it is the printer setting: GUESS, NOT VALIDATED.
ESC # 8 -> fill_screen_with_letter_e (E000:134E): every row to single size and filled with 'E'.
state_printer_passthrough (E000:1C90): Read in full: ends on ESC [ 4 i or CSI 4 i (states 5286: 1 after ESC, 2 after ESC [ or CSI, 3 after '4'; 'i' then sets 46F1 := 0 and state := state_ground; the held bytes are not sent). Any break in the sequence flushes the held bytes and passes the byte on through passthrough_flush_held_then_take_byte.
send_rom_string_to_output_port (E000:1F8A): string table C3C2:5B9E (linear C97BE); the strings are escape sequences (ESC ( B, ESC ) 0, SI, ESC [ 0 m, ESC # n, SGR tails) sent ahead of printed rows.
Table layout checked (hexdump + code E000:2149-2189): entry (first key - 20h) x 8 in C3C2:57EC holds two far pointers: a zero-terminated list of second keys, and a parallel list of results at the same index. Example first key 'a' (lists at linear C9354 / C935E): second keys a e ' backquote ^ ~ double-quote * _ give 40h, E6h, E1h, E0h, E2h, E3h, E4h, E5h, AAh, which are @ and the ISO 8859-1 codes for ae, a-acute, a-grave, a-circumflex, a-tilde, a-diaeresis, a-ring, feminine ordinal. So key C6h is a compose key building Latin-1 characters from two keys (which physical key sends C6h: not known).
528A: set by key code 9Dh in handle_key_code (E000:64C3), cleared on 9Dh in E000:7005 (E000:7035) and at E000:272A (reset of keyboard state in E000:2646). It enables key_with_flag_528a_symbol_map (digits -> @ # dollar { [ ] }).
Read: handle_key_code tests 528B first. 528B clear: key code 9Ch sets 5289 := 1, 9Dh sets 528A := 1 (both then call E000:6F37). 528B set: E000:7005 runs instead, where 9Ch clears 5289 (and sends [54CC] through E000:354C if 54CB is set) and 9Dh clears 528A. So flag 528B decides whether 9Ch/9Dh switch their flag on or off. Whether 528B marks a key release: GUESS, NOT VALIDATED (what sets 528B not read).
528B is set by key code FBh (handle_key_code E000:644A -> E000:6491) and cleared at the end of key_9c_9d_clear_flags_when_528b unless the code is FEh or FDh. So FBh is a prefix: the next 9Ch or 9Dh switches its flag OFF instead of ON. Reading FBh as a key-release prefix from the keyboard: GUESS, NOT VALIDATED.
reset_terminal_state_esc_c (E000:2646): Read (store list): reached from esc_final_dispatch on final byte 63h (ESC c, E000:0CBE -> 0AFC: F000:8513(0), 545B := 0, then here), and from E000:6E03 and E000:457E. Puts a long list of state bytes back to start values: 544A/5482 := 63h, 40C2 := 87ADh, 23F4 := 1B7Ah, keyboard flags 5289/528A/528B := 0, character set words via set_character_set_words_by_46ec(0), 40B0 := 4000h, 40B2 := 3FFCh, 3FF0 := 5334h and some 20 more flags; calls F000:9BE6, F000:54CA, F000:A282, F000:5652, E000:304B, 293A, 2C6F, F000:59C0, E000:25DC, 7546, 73AC, 3E24, 3E48. ESC c is the ECMA-48 'reset to initial state' sequence, which fits what the code does.
E000:457E start_terminal_after_power_up_or_halt: Read in full: called (far) from F000:566E, which is reached from startup_main via F000:0C0E. If its 3rd argument [BP+0Ah] (far call) is 0: F000:8513(1) and then a jump to itself forever (the terminal stops). Otherwise: 545C := 1, 545B := 0, E000:0000, reset_terminal_state_esc_c; if that returns 0, E000:7374; 5447 := 4th argument [BP+0Ch]; F000:A318(1); 545B := 1; if 5482 is not 4, E000:75C2; then E000:1B60. So it is the start of terminal operation at power up, or a halt.
F000:566E power_up_set_up_then_start_terminal: Read (end part, F000:5760-5872): local flag [BP-4] starts at 1. If bit 0 of argument 1 is set: F000:597C(2) is stored at byte 9 of the 12-byte list pointed to by argument 2; then the flag stays 1 only if all 12 bytes of that list are 0; F000:C660(count, 1) runs. The flag becomes the 3rd argument of start_terminal_after_power_up_or_halt, so any non-zero byte in the list stops the terminal. Reading the list as power-up test results (0 = passed): GUESS, NOT VALIDATED. Before that: about 30 far calls of hardware and table set-up (F000:55AC, 5EFA, 59CC, A8CB, A9A6, 8348, 5278 x3, C0BC, 5CFE ...), not read. Also: if word [00B5] is not 5AA6h, F000:0DD8(0) and F000:2B85(argument 2) run; 4th argument passed on is byte [00B8].
F000:0C0E run_power_up_tests_into_7942: Read in full: runs the power-up tests into the 12-byte result list at 7942 (non-zero = failed) and calls power_up_set_up_then_start_terminal(flags, 7942). Tests are skipped (flags bit 0 stays 0) when word 77F6 already holds 5AA6h or byte 00C3 is set; after a run 77F6 := 5AA6h. Results: 7942 = word 0080 not 5AA6h; 7943 = argument 1; 7944 = rom_checksum_is_bad (only if 0080 = 5AA6h); 7945 = F000:0250(0,0,0Ah,1) non-zero; 7946 = F000:0250(1,0,0Ah,1) non-zero; 7947 = acia_identify_device non-zero; 7948 = F000:03A6; 7949 = dma_self_test non-zero; 794A = F000:14A0 non-zero; 794B not read; 794C = F000:?? (0CBE-0CC1); 794D = F000:0EDA. Byte 00BB := 0 before the call.  -> This VALIDATES the earlier guess: the 12-byte list is power-up test results.
F000:0250 duart_channel_256_byte_test: Read (outline): argument 1 = DUART channel (0/1 from run_power_up_tests_into_7942), argument 3 = 0Ah, argument 4 = 0/1/2 -> mode value 0/2/5. Programs the channel with write_duart_channel_mode (mode value as the last argument), clears a 256-byte buffer on the stack, sets flags 7729-7730, runs F000:1032 / 1380 / 13EC / 13B6, then compares the 256 bytes and counts differences in 7796; error bits OR-ed into 7797 (10h, 8, 20h). Returns non-zero on failure. Whether mode value 2 is the local loopback found earlier: GUESS, NOT VALIDATED (argument order of write_duart_channel_mode not checked here).
CORRECTED F000:0250, now duart_channel_loopback_test: Read: argument 1 = DUART channel (0/1), argument 3 = 0Ah, argument 4 = 0/1/2 -> mode value 0/2/5, pushed first so it is the 8th argument [BP+14h] of write_duart_channel_mode, where value 2 ORs 80h into MR2 = local loopback (checked at F000:012C/0132). So the power-up call (argument 4 = 1) runs the channel in local loopback. Clears a 256-byte buffer on the stack, runs F000:1032 / 1380 / 13EC / 13B6, then (F000:037C-0394) checks buffer byte i = i for i = 1..255; every mismatch counts +1 in 7796 and sets bit 15; error bits 10h/8/20h are OR-ed into 7797. Returns word 7796 (0 = passed).
f000:03a6 power_up_test_port_300_result_6d36: Read (outline): power-up test 7948. Calls F000:03D4 (writes 0 to port 300h, clears flags 7727/7728/777C/778A, saves and replaces words at 0:FFF6/FFFE/FFFC, builds a block at 7936-7940 pointing at 7798), then fails (returns 1, and calls F000:081C(2)) unless word 77AA = 6D36h. Which device sits at port 300h: not known.
f000:14a0 power_up_test_ports_ff50_to_ff66: Read (start only): power-up test 794A. Uses I/O ports FF50/FF52/FF56/FF58/FF5A/FF5E/FF60/FF62/FF66 in groups of three, writing 4000h to them. That these are the 80186 built-in timer registers: GUESS, NOT VALIDATED (no 80186 data sheet checked).
f000:0eda power_up_memory_invert_test: Read (start only): power-up test 794D. Reads ES:[1] and ES:[2] of segment [7964], calls F000:18D6, then from segment 7F00 inverts a word, reads it back and compares (F000:0F18-0F3A); loop limits FF00h / F000h compared later. So a read-write memory test that inverts words in place.
UPDATED run_power_up_tests_into_7942: Read in full: runs the power-up tests into the 12-byte result list at 7942 (non-zero = failed) and calls power_up_set_up_then_start_terminal(flags, 7942). Near routine, so argument 1 = [BP+4], argument 2 = [BP+6]. Tests are skipped when word 77F6 already holds 5AA6h or byte 00C3 is set; after a run 77F6 := 5AA6h and flags bit 0 := 1. Entries: 7942 = word 0080 not 5AA6h; 7943 = argument 1; 7944 = rom_checksum_is_bad (only if 0080 = 5AA6h); 7945 / 7946 = duart_channel_loopback_test channel 0 / 1 non-zero; 7947 = acia_identify_device non-zero; 7948 = power_up_test_port_300_result_6d36; 7949 = dma_self_test non-zero; 794A = power_up_test_ports_ff50_to_ff66 non-zero; 794B = never written here (a byte search for 4B 79 finds no write anywhere; it stays at its start value); 794C = argument 2; 794D = power_up_memory_invert_test. Byte 00BB := 0 before the call.
CORRECTION: 794B is written through the list pointer in power_up_set_up_then_start_terminal (byte 9 := F000:597C(2), F000:5776), not 'never written'. The empty byte search proved nothing.
E000:6E03 key_ca_reset_terminal: Read in full: key code CAh (handle_special_key_code E000:6372 -> 63A7) and E000:7050 (E000:70CB) call this. F000:8513(0); 545B := 0; 545C := 0; reset_terminal_state_esc_c; if it returns 0, E000:7374; 545B := 1; E000:75C2; 545C := 1. Same reset as ESC c and as at power up, so key CAh resets the terminal from the keyboard. Which physical key sends CAh: not known.
E000:7050 key_with_flag_5289_decimal_code_and_commands: Read in full: called by handle_key_code when flag 5289 is set (key 9Ch held, see key_9c_9d_clear_flags_when_528b). Key codes E0h-E9h build a decimal number: 54CC := 54CC x 10 + (code - E0h), 54CB := 1; when 9Ch is switched off again, key_9c_9d_clear_flags_when_528b sends [54CC] through E000:354C. So holding key 9Ch and typing digit codes E0h-E9h enters a character by its decimal code. Other codes with 5289 set: 1Bh -> E000:3A97([54B0]); 9Ah -> E000:78DE; BAh -> E000:6E41; DEh -> E000:6DCB (or E000:73E8(CDh) when handler 40BE is 73E8); DFh -> key_ca_reset_terminal; D7h -> nothing; any other -> returns 1 (and E000:1F46(48h) if 473F is set). E000:6F12 runs at the end unless a digit was taken. Where 54CC is cleared to 0 before a number starts: not read.
E000:6F12 clear_decimal_code_54cc (54CC := 0, 54CB := 0). E000:6F37 set_keyboard_mode_2_or_3: F000:9BE6(3) if 5289/528A/5449 set (or 46FA set and 54CA 0), else F000:9BE6(2).
E000:6F37 renamed send_acia_byte_2_or_3_by_key_flags (was set_keyboard_mode_2_or_3, a guess name): Read in full: calls call_handler_73ac(3) when 5289 or 528A or 5449 is set, or when 46FA is set and 54CA is 0; otherwise call_handler_73ac(2). Word 73AC holds 0236h (only writer found: F000:98E9 in acia_reset_buffers), and call_handler_73ac runs with CS = F975h (callers use CALLF F975:0496), so the handler is F975:0236 = F000:9986 acia_command_dispatch. Its table at F975:042C (linear F9B7C) sends commands 2 and 3 to F000:9BD8: acia_send_after_wait_73a8(command) then set_73a3_73a4_from_bits_73a6. So this sends byte 02h or 03h out through the ACIA. What the device at the far end does with 02h / 03h: not known.
Key codes while 9Ch is on, mapped to named routines: 9Ah -> print_screen; DFh -> key_ca_reset_terminal; 1Bh -> set_54b1_and_step_5440_with_c9([54B0]); BAh -> E000:6E41; DEh -> E000:6DCB.
E000:227D compose_end_restore_key_handler: 40BE := 40C0 (saved key handler); if 5468, E000:5A32(3).
e000:238e printable_character_handler_full: Read (start): the handler in word 40C8 that state_ground calls for every byte 20h-7Eh, with (byte, word 4004). This is the full version, used unless 46E9, 546D, 546A, 547B and 3FFA are all 0 (see set_word_40c8_238e_or_22a0). Sets 544B := 84h (132) when 46E9 is set, else 50h (80), and halves it when F000:6716([543E]) returns bit 0 set. That 544B is the line length in columns (80 or 132, halved for double-width lines): GUESS, NOT VALIDATED.
e000:22a0 printable_character_handler_short: Read (start): the short version of the 40C8 printable-character handler (20h-7Eh from state_ground), chosen when 46E9, 546D, 546A, 547B and 3FFA are all 0. If 5459 is set and F000:6716([543E]) returns bit 0, 544B := 28h (40). Then a switch on a word 1-13h read through its second argument, with calls to F000:7276, 5646, 59B4, 8292 (not read).
e000:25dc: Read (start): called by reset_terminal_state_esc_c and csi_h_l_set_reset_mode. Switch on setup byte 470C: 0 -> F000:A206(0Ah,1), E000:8320, E000:6DB5; 1 -> F000:A206(0Ah,1), E000:8282, E000:6DB5; 2 -> F000:A206(9,1), (E000:6DC0 if 544A = 7), E000:84C5. Meaning of 470C: not known.
e000:293a: Read (outline): called by reset_terminal_state_esc_c. For i = 0..5Bh: i in 8..46h goes through a jump table at E000:2955 (cases not read), every other i runs E000:5CB8(i). Then E000:8AAA, and 547A := get_byte_00b2. Looks like a pass over 92 setting numbers that applies each one: GUESS, NOT VALIDATED.
e000:5cb8 apply_setup_byte_n: Read (entry and two callers): argument n is the index of a setup byte counted from 46E6. Checked on two calls in csi_h_l_set_reset_mode: mode 12 writes 471A then calls this with 34h (46E6 + 34h = 471A); mode ?8 writes 4709 then calls with 23h (46E6 + 23h = 4709). Cases n = 4..5Ah go through the jump table at E000:6223; the rest do nothing. Each case puts that setting into effect (case bodies not all read).
e000:293a apply_all_setup_bytes: Read (outline): called by reset_terminal_state_esc_c. For n = 0..5Bh (setup bytes 46E6..4741): n in 8..46h through the jump table at E000:2955 (cases not read), every other n via apply_setup_byte_n(n). Then E000:8AAA, and 547A := get_byte_00b2.
Jump table of apply_setup_byte_n at E000:6223 (hexdump, entry = n - 4, E000:62D1 = nothing): 52 setup bytes have a case. Checked cases: bytes 4715-471A (n = 2Fh-34h) all go to E000:604D -> set_up_duart_channel_from_setup(0); bytes 4722-4727 (n = 3Ch-41h) all go to E000:60ED -> set_up_duart_channel_from_setup(1). Before that, if 4711 = 1 and 471A = 1 (channel 0) or 4711 = 2 and 4727 = 1 (channel 1), 4711 := 0. Full case list in ghidra-command-lists.md.
Case list (n, setup byte, case address):
n=04 byte=46EA -> E000:5CD8
n=06 byte=46EC -> E000:5CDE
n=08 byte=46EE -> E000:5CE9
n=0B byte=46F1 -> E000:5D93
n=0D byte=46F3 -> E000:5DD9
n=11 byte=46F7 -> E000:5E39
n=12 byte=46F8 -> E000:61CB
n=14 byte=46FA -> E000:5D8B
n=15 byte=46FB -> E000:5E77
n=16 byte=46FC -> E000:5CE1
n=20 byte=4706 -> E000:5EC5
n=21 byte=4707 -> E000:5EF0
n=23 byte=4709 -> E000:5F03
n=24 byte=470A -> E000:5F45
n=25 byte=470B -> E000:5F58
n=27 byte=470D -> E000:5FC9
n=28 byte=470E -> E000:5FD2
n=29 byte=470F -> E000:5FF3
n=2A byte=4710 -> E000:609C
n=2B byte=4711 -> E000:5FF9
n=2D byte=4713 -> E000:6039
n=2E byte=4714 -> E000:6047
n=2F byte=4715 -> E000:604D
n=30 byte=4716 -> E000:604D
n=31 byte=4717 -> E000:604D
n=32 byte=4718 -> E000:604D
n=33 byte=4719 -> E000:604D
n=34 byte=471A -> E000:604D
n=35 byte=471B -> E000:60C1
n=36 byte=471C -> E000:6062
n=37 byte=471D -> E000:606E
n=38 byte=471E -> E000:609C
n=39 byte=471F -> E000:60A2
n=3A byte=4720 -> E000:60B5
n=3B byte=4721 -> E000:60C6
n=3C byte=4722 -> E000:60ED
n=3D byte=4723 -> E000:60ED
n=3E byte=4724 -> E000:60ED
n=3F byte=4725 -> E000:60ED
n=40 byte=4726 -> E000:60ED
n=41 byte=4727 -> E000:60ED
n=42 byte=4728 -> E000:6102
n=43 byte=4729 -> E000:610E
n=44 byte=472A -> E000:6134
n=45 byte=472B -> E000:613F
n=46 byte=472C -> E000:6153
n=47 byte=472D -> E000:6172
n=48 byte=472E -> E000:618F
n=4A byte=4730 -> E000:61AB
n=4F byte=4735 -> E000:61BE
n=57 byte=473D -> E000:61D0
n=5A byte=4740 -> E000:5D58
Setup byte cases read (apply_setup_byte_n): 470F -> E000:5CA5. 4711 (0, 1 or 2): 0 -> set_up_duart_channel_from_setup([470E]) and E000:730E; 1 is accepted only while 471A = 0, 2 only while 4727 = 0 (then the same set-up of channel [470E]); otherwise E000:6E2F and 4711 := 0. So 4711 names channel 1 or 2 (0 = none) and cannot name a channel whose last setup byte (471A / 4727) is 1. 4713 -> F000:59CC([4713]). 4714 -> E000:2630. 471C -> set_up_duart_channel_from_setup(0) when it differs from copy 5489; 471D compared with copy 548B, acted on only when 470E = 0.
More setup cases read: each serial channel has bytes that are compared with a copy and only acted on when changed. Channel 0: 471C (copy 5489) -> set_up_duart_channel_from_setup(0); 471D (copy 548B) acted on only when 470E = 0. Channel 1: 4728 (copy 548A) -> set_up_duart_channel_from_setup(1); 4729 (copy 548C) acted on only when 470E = 1; 472B (copy 548E) -> set_up_duart_channel_from_setup(1); 472C (copy 5490) -> E000:60E2(1, 4729, 4728, 472C). 472A -> E000:60AA(1, 472A) (shared with a channel 0 case). 472D: 2 -> E000:5F2F(13h), 1 -> (14h), other -> (15h). 472E -> F000:C646(472E) and F000:C5A8(472E). So 470E picks which channel (0 or 1) the 471D / 4729 setting is used for.
Setup cases that send a command through the ACIA: E000:5F2F is call_handler_73ac(command) = acia_command_dispatch. 4707: 0 -> 0Fh, non-zero -> 0Eh; 470A: 0 -> 18h, non-zero -> 17h; 4730: 0 -> 6, non-zero -> 5; 472D: 2 -> 13h, 1 -> 14h, other -> 15h; 4709 = 1 -> 1Bh (E000:5F37, rest not read). So these setup bytes are passed on to the device behind the ACIA (which device: not known). Other cases: 46FB: 0 -> 544F := 0, 1 -> 544F := 40h (rest not read); 46FA -> E000:6FE6(1); 46F1 = 2 and 46EC = 0 -> 40BC := 1D85h (state_esc_w_pass_bytes_to_port_until_esc_x); 470D -> set_up_duart_channel_from_setup([470E]); 470E (copy 5483) -> set_up channel [470E] when changed; 4710 and 471E -> pick_rom_lists_by_setup_and_run; 4735 non-zero -> E000:5C3E then set_character_set_words_by_46ec(1); 46F8 -> set_character_set_words_by_46ec(1); 473D compared with copy 5484; 4740 / 46E9 checked at E000:5D58.
Checked: setup byte 4709 (case E000:5F03): sends 0Ch if non-zero, 0Dh if zero, then 19h if 3, 1Ah if 2, 1Bh if 1. acia_command_dispatch table at F975:042C (linear F9B7C, hexdump): commands 2, 3, 4 and 0Bh-1Fh go to F975:0488 (= F000:9BD8: send the command byte as it is through acia_send_after_wait_73a8); command 1 -> F975:025E, 5 -> 02C6, 6 -> 02DE, 7 -> 029E, 8 -> 02B6, 9 -> 02EE, 0Ah -> 02F6, 20h onwards have their own handlers. So the setup bytes 4707, 4709, 470A and 472D reach the far device as plain command bytes 0Ch-1Bh; 4730 (commands 5 / 6) has its own handlers. (This replaces the earlier unchecked line '4709 = 1 -> 1Bh'.)
ACIA command handlers read (bytes disassembled in Ghidra first): command 1 (F000:99AE): F000:9890, sends 01h, then waits up to 500 x F000:54CA(1) for word 73A8 to become 06D8h or 0794h, then sends 1Dh. Command 7 (99EE): if bit 7 of 739B clear, sends [73A0] and sets bit 4 of 73A6; command 8 (9A06): sends [73A1] and clears bit 4 of 73A6. Command 5 (9A16): if bit 7 of 739A clear, sends [739E] and sets bit 3 of 73A6; command 6 (9A2E): sends [739F] and clears bit 3. Command 9 (9A3E): sets bit 0 of 73A7; 0Ah (9A46): clears it. All end at F000:9BD8 (send through acia_send_after_wait_73a8, then set_73a3_73a4_from_bits_73a6). So 73A6 / 73A7 keep the on / off state of these commands, and the bytes actually sent for 5-8 come from 739E-73A1 (who fills those: not read).
Correction / addition: word 73A8 is not an answer value but a receive-state handler address: it is set to 052Ah (E000-side default, acia_reset_buffers / reset_7605_and_set_73a8 / F000:9D1A), to 06D8h when byte FFh arrives (F000:9CC8 in F000:9C7A) and to 0794h for a digit 30h-39h (F000:9E39 in acia_send_ff_command). So command 1 sends 01h and waits (500 tries) until the receive state has moved to 06D8h or 0794h. The command-5..8 byte table 739E-73A1 is set to 05h, 06h, 07h, 08h by acia_reset_buffers (F000:991B..), so by default commands 5-8 send their own number; F000:9A8A and 9A98 change entries (not read).
REPLACES previous entry about 73A8 (wrong words 'handler address', 'E000-side default'): Correction / addition: word 73A8 is a receive state value, not an answer. It is set to 052Ah by acia_reset_buffers, reset_7605_and_set_73a8 and F000:9D1A; to 06D8h when byte FFh arrives (F000:9CC8 in F000:9C7A); to 0794h for a digit 30h-39h (F000:9E39 in acia_send_ff_command). Whether 73A8 is also used as a routine address: not checked. So command 1 sends 01h and waits (500 tries) until the state is 06D8h or 0794h. The command-5..8 byte table 739E-73A1 is set to 05h, 06h, 07h, 08h by acia_reset_buffers (F000:991B..), so by default commands 5-8 send their own number; F000:9A8A and 9A98 change entries (not read).
E000:304B set_setup_to_start_values: Read: called by reset_terminal_state_esc_c and E000:9398. Clears all 92 setup bytes 46E6-4741, then sets the start values: 46E7=1 46E8=1 46EC=2 46ED=3 46EE=4 46F0=1 46F2=1 46F3=1 46F4=2 46FA=1 46FB=5 4704=1 4707=1 4708=1 4709=2 470C=2 4713=1 4715=9 4716=9 4719=1 471B=1 471C=1 471D=1 4722=9 4723=9 4726=1 4728=1 4729=1 472D=1 472E=1 472F=1 4735=1 473F=1; also 5455=1 5456=40h 5457=1 5458=35h, word 3FF6=07C5h, 3FF8=9; F000:8348(1). Read with the validated serial tables: both channels start at speed code 9 = 9600 send and receive, parity byte 0 = none, data byte 1 = 8 bits. If argument 1 is non-zero: F000:58A6(1B7Ah, 98h, 1), then F000:58A6(1B7Bh + i, setup byte i, 1) for all 92 bytes, then 5455-5458 to 1C06-1C09. That 1B7A.. is the kept copy of the setup (non-volatile store) and 98h its marker: GUESS, NOT VALIDATED.
F000:58A6 write_byte_or_word_to_address: Read: far call (address, value, size). size non-zero -> byte [address] := value; size 0 -> word [address] := value. A plain memory write in DS (segment 0). So set_setup_to_start_values copies the setup to 1B7A.. (marker 98h at 1B7A, the 92 bytes at 1B7B.., then 5455-5458 at 1C06-1C09) with ordinary writes. Whether memory 1B7A.. is battery-backed: NOT KNOWN from code; it needs the memory map / board.
F000:5652 read_byte_or_word_from_address. Read: reset_terminal_state_esc_c reads byte [1B7A] (read_byte_or_word_from_address); if it is not 98h it calls set_setup_to_start_values(1), which writes the start values AND the 98h marker into 1B7A..; then it loads all 92 setup bytes 46E6.. from 1B7B... So 1B7A is a kept copy of the setup checked by a marker byte 98h. E000:8A40 also points at 46E6 and 1B7B (words 46DE / 46E0) before calling C000:067A and F000:AB84 (not read: GUESS, NOT VALIDATED, it is the setup save / copy). Whether 1B7A.. survives power-off: still not known.
E000:8A40 / F000:AB84: Read (start only): E000:8A40 (callers E000:8AEA, E000:8FB0) fills a block at 46DC: word 46DC = argument 1, word 46DE = 46E6 (working setup), word 46E0 = 1B7B (kept copy), byte 46E2 = argument 2, word 46E3 = 4028; calls C000:067A and F000:6602, then F000:AB84(46DC, 1). F000:AB84 sets up a table at 769C-76AE, calls F000:C35C(0,0), then loops on F000:A6B8 reading a code and compares it with C1h, B1h and more. That this is the interactive setup screen working on both the working setup and the kept copy: GUESS, NOT VALIDATED; F000:AB84 not read past F000:ABFB.
F000:AB84: Code loop read: F000:A6B8 gives a code; B1h or C1h -> 760A + 1 (up to byte [[76EC]+6]); B7h or C7h -> 760A - 1 (down to 1); B4h or C4h -> 760A := 1; DDh or EDh -> F000:AC92 then F000:ACA0; after each, F000:AB42(760A). Loop ends when 7611 is non-zero; returns 7610. So 760A is a current line / item number moved up, down and home by these codes. That B1h/C1h etc. are cursor keys, and that this is the setup screen: GUESS, NOT VALIDATED (which keys send these codes is not known).
F000:AB42 / AC92 / ACA0: Read: F000:AB42(n): if the previous item 76F2 is 1..19h it calls F000:71DC(0, 76F2+3, 0Dh, 35h); then 76F2 := n and F000:71DC(40h, n+3, 0Dh, 35h). So the old item row (n+3) is redrawn with attribute 0 and the new one with 40h, columns 0Dh..35h (that the arguments are attribute, row, first and last column: GUESS from the pattern, F000:71DC not read). F000:AC92: F000:AC6E(760A - 1). F000:ACA0: if 76EE > 1, F000:AE54; then, if 7610 = 0, calls far `[54FE]([76EF])` and puts the result in 7611 and 7610 (ends the loop when non-zero).
F000:71DC set_attribute_bits_on_screen_cells, F000:AB42 move_highlight_to_item: Read (start): F000:71DC(attribute, row, column, count). Attribute byte goes into the high byte and is masked with 7C00h (bits 10-14 of a screen word). Row is 1-based: the row start comes from the row address table at word [6D00] (entry row-1), then + column*2 + 6 gives the first screen word. Count 0 skips the work. So AB42 sets attribute 40h (bit 14) on row n+3 from column 0Dh for 35h cells and clears it on the old row. Which attribute bit 14 is (inverse, bright): NOT VALIDATED. F000:AC6E(i): F000:5BEA(word i of the list at [[76EC]+7], 76EE, 76B0).
F000:5BEA: Read (start): F000:5BEA(number, out1, out2). Numbers from 4E20h (20000) up: number - 4E20h, base = far pointer at 54D2/54D4. Below 4E20h: base = far pointer from the table at far [54E2], entry (number shr 9), 4 bytes each, and only the low 9 bits of the number are kept. Entry address = base + number*4; bytes 2 and 3 of the entry go to out1[0..1] (rest not read). So it is a lookup of 4-byte entries by a number, with two banks. Connected to the earlier open item 54DE message tables: GUESS, NOT VALIDATED. Search for a direct write of word 54FE (C7 06 FE 54) found nothing: search-limited, the handler may be set another way.
F000:ACB7: Read: CALLF [54FE] here is entry 0 of the 4-byte far-pointer table at 54FE, which is filled through swap_entry_in_table_54fe (F000:55FA: stores a new far pointer at entry n and returns the old one; entries 15h-19h are refused while byte 557A = 2). Other readers of the table: read_key_for_menu (F000:A707), F000:AD46, F000:AE54. Which routine is put in entry 0 for the setup screen: not read yet (needs the callers of swap_entry_in_table_54fe with n = 0).
Followed: the only caller Ghidra lists for swap_entry_in_table_54fe is write_far_list_range, whose callers fill entries 2-9 (list C3C2) and 3-9 (list FCA3). Nothing found that sets entry 0 (54FE/5500): search-limited (indirect writes or a block copy would not show). Left open.
E000:2A5A apply_group_of_setup_bytes_8_20_to_23_4a: Read: called by E000:4510. Sets 546E := 1, 5472 := 0, 5471 := 0, calls E000:2A01; 5497 := 46F8 + 1 if 46FC is set, else 0; then apply_setup_byte_n for n = 8, 20h, 21h, 22h, 4Ah, 23h (setup bytes 46EE, 4706, 4707, 4708, 4730, 4709); 5451 := 4709, or 2 when 4709 is 0; E000:7546; if 544A = 7: apply_setup_byte_n(25h) (470B), call_handler_73ac(6C20h), E000:6EFA. Note 6C20h is far above the ACIA command numbers 1-2Eh read so far; what it does there: not read.
Read: acia_command_dispatch takes a word: low byte = command number (1..2Eh via the table), high byte = a parameter kept in [BP-2]. Command numbers outside 1..2Eh go straight to F000:9BD8 (sent unchanged). So 6C20h = command 20h with parameter 6Ch. Command 20h (F975:02FE = F000:9A4E): byte 7398 := parameter, then exit at F000:9BE4 (nothing sent from this path). What 7398 controls: not read.
Read: 7398-739D is a list of 6 bytes. In F000:9C7A, a received byte (7604) below 80h is compared with each of the 6; on a match at index i it calls F000:9C08(i) (which takes a byte from table 73B6/73B7 by [7604]*4, choosing by bit 0 of 73A6; rest not read). acia_reset_buffers sets 739D := 0Dh (and 739E-73A1 := 5-8, the command 5-8 bytes). Command 20h sets entry 0 (7398) to its parameter, so apply_group_of_setup_bytes_8_20_to_23_4a (when 544A = 7) makes 6Ch the first special received code. What a match does for the terminal: not read past F000:9C39.
F000:9C08: Read: F000:9C08(i), i = index of the matched special code. flag = (bit 0 of 73A6 is 0); byte = 73B7 + [7604]*4 if flag, else 73B6 + [7604]*4. Calls handler table entry 7 (far [551A] = 54FE + 7*4) with a pointer to that byte; if it returns non-zero, calls the near routine whose address is the word at FCA3:(1156h + i*4 + flag*2) (linear FDB86 + ...) with argument i, then F000:9F18. Always clears bit 0 of 73A6 at the end. So each of the 6 special received codes has two routines in a table at linear FDB86 (the table itself: not dumped yet).
Table at linear FDB86 (hexdump, CS = FCA3, so linear = FCA30 + word): code 0: 0678, 0678; code 1: 0678, 0678; code 2: 063C, 09F2; code 3: 0662, 09F2; code 4: 06A6, 0678; code 5: 06A6, 0678. Linear targets: 0678 -> FD0A8, 063C -> FD06C, 09F2 -> FD422, 0662 -> FD092, 06A6 -> FD0D6 (= F000:D0A8 etc.; not read).
CORRECTION of the FDB86 table targets: the call is a NEAR call (CALL word ptr ES:[BX]), so the target segment is the caller's CS F975, not FCA3; the addresses F000:D0A8 etc. given before are WRONG (those bytes are text strings such as 'speed too high!'). Right targets (linear F9750 + word): 0678 -> F000:9DC8, 063C -> F000:9D8C, 0662 -> F000:9DB2, 06A6 -> F000:9DF6, 09F2 -> F000:A142 (bytes before it are C3 90, the routine starts at F000:A144 with ENTER: the table word points 2 bytes early, or Ghidra's start is off; not settled). Read: 9D8C sends [739F] if bit 3 of 73A6 is set else [739E] through F000:081C, then flips bit 3 (a toggle between the command-5 and command-6 bytes). 9DB2 sets bit 4 of 73A6 and sends [73A0] (the command-7 byte). 9DC8 builds a bit (1 shl (i+1)) and tests bit 0 of 73A6 (rest not read). 9DF6: if the received byte equals [739C] sets bit 5 of 73A6, else bit 6; then, if bit 7 of 739B is clear, clears bit 4 and sends [73A1] (rest not read).
Settled: table target 09F2 = F000:A142 is a single RET (C3), followed by a NOP (90) before the next routine at A144. So for special codes 2 and 3 with flag on, nothing is done.
E000:9398 setup_screen_action_by_number: Read: a switch on argument 1 (called from a table in E000:8AEA, address word at E000:8F94; E000:8AEA also calls E000:8A40, the setup-screen start). 0 -> E000:95C2(1); 1 -> E000:36FC(1,1) then E000:3808; 2 -> E000:2AF0(0) and (1) (set_up_duart_channel_from_setup for both channels) and 46F1 := 0; 3 -> E000:561A, then if 5445 and 5467 are set and the channel chosen by 470E has its 471D / 4729 setting on: E000:5A32(2) and E000:730E; 4 -> keeps 46EC, 46E9, 4731, calls set_setup_to_start_values(0) (start values without writing the kept copy), then puts back 46E9 (with F000:8513(0), E000:39CE(0), E000:56CE, E000:75C2 when it differed) and acts on 4731 changes (F000:7362(543E, 543F)). So case 4 is 'set the setup to the start values' with three settings kept. That these are the actions of the setup screen's command lines: GUESS, NOT VALIDATED.
E000:8AEA: Read (first part): callers soft_keys_of_label_set_1 (E000:95C2) and E000:8FB0. Switch on argument 1 (0..7, jump table CS:8F99). The cases fill a list of words at 4028 (the list E000:8A40 hands to the setup screen as 46E3), one number per line, in this order of appearance in the code: 5D 17 18 62 19 05 1B 44 1C 1D 0D 26 4E 1E 1F 45 | 03 01 11 12 15 4B | 06 07 0F 10 16 4F 65 14 13 09 | 0B 0C 0A 49 | 4A 08 02 00 4D 5E 5F 60 (the bars are where the code jumps to a shared end; which case number owns which list: not mapped yet). Numbers go up to 65h, above the 5Ch setup bytes, so they are not just setup byte numbers. That each list is one page of the setup screen and each number one setup line: GUESS, NOT VALIDATED.
E000:8AEA Case map (jump table E000:8F99, hexdump): 0 -> 8C44 (E000:87AD(1), then E000:95C2(1)); 1 -> 8B1D list 5D 17 18 62 19 05 1B 44 1C 1D 0D 26 4E 1E 1F 45; 2 -> 8C56 list 03 01 11 12 15 4B; 3 -> 8D18 list 06 07 0F 10 16 4F 65 14 13 09; 4 -> 8DDE: E000:8251, word 4050 := 1, 4056/4058/405A := 047D/0479/047B, word 40C2 := 8FB0, E000:8243; 5 -> 8E05 list 0B 0C 0A 49; 6 -> 8E5C (choices on 473D = 0/1/2, then list 4A 08 02 00 4D 5E 5F 60); 7 -> 8F6F: E000:8251, 4050 := 1, 4052-4058 := 0686-0689, word 40C2 := 9398 (setup_screen_action_by_number). Cases 4 and 7 look like they set four soft-key labels (numbers 047x, 068x) and a handler in 40C2: GUESS, NOT VALIDATED (what reads 4050-405A and 40C2 not read).
Validated: word 40C2 is the soft-key routine (soft_key_pressed at E000:62EE calls [40C2] with the soft key number 0-7, from key codes A0h-A7h, validated in an earlier session). So E000:8AEA case 7 makes the soft keys run setup_screen_action_by_number (soft key 0-4 -> actions 0-4), and case 4 makes them run E000:8FB0. E000:8251 clears 8 words 4050-405E (one per soft key); case 4 / 7 then put numbers in some of them; E000:8243 passes 4050 to F000:C146(4050, 0). That 4050-405E are the 8 soft-key label numbers and F000:C146 draws them: GUESS, NOT VALIDATED (F000:C146 not read).
Checked 10 December 2026: state_ground (E000:02B4) sends bytes below 20h to c0_control_dispatch (E000:04A8), which subtracts 5 and accepts 0..16h only (codes 05h-1Bh, table CS:058C); anything else, GS 1Dh included, goes to E000:05BA = LEAVE/RET: ignored. So no Tektronix entry on GS in the ground state.
Validated 10 December 2026: word 73A8 IS a routine address. New function F000:9BF8 call_receive_state_routine_73a8 (was undisassembled bytes): ENTER, byte argument at [BP+6] (far call), CALL word ptr [73A8], RETF. So the values 052Ah / 06D8h / 0794h are receive-state ROUTINES in the CS F975 code (linear F9750 + value = F000:9C7A / F000:9E28 / F000:9EE4: CS F975 is an inference from acia_command_dispatch, not read for these). Far callers (bytes 9A A8 04 75 F9 = CALLF F975:04A8): F000:1949 and F000:9B02, both in bytes Ghidra has NOT disassembled (F000:1949 lies just after isr_int2_vector14 at F000:18E4). Likewise word 73AC: call_handler_73ac (F000:9BE6) does CALL word ptr [73AC]. The undisassembled search hits F000:3218, 4C47, 7B68, 93B0, 93B6, 95A4, 9C02 all read as real code in the hexdump (CALLF [55xx] and CALLF ES:[55xx] with ES from words 7954 / 795C): the auto-analysis missed whole routines here.
F000:18E4 isr_int2_acia_receive (was isr_int2_vector14): Body disassembled 10 December 2026 (Ghidra had only PUSHA/STI). INT2 = the ACIA U28 MC68B50 (ports 80 status, 81 data, README-Ghidra.md). Sets 77F8 := 1; reads status port 80. Path A (7732 set, or word 7792 non-zero and equal to 7794): F000:195A, then 7733 := 1 unless status = 83h, data port 81 -> 7734. Path B: if status bits 4-6 set (bits per the MC6850 data sheet: 4 framing error, 5 overrun, 6 parity error - bit meanings from the data sheet, not re-read tonight) builds BL = 1 for bit 5, 2 for bit 6, 4 for bit 4 and calls F000:A2C2(BL); if bit 0 (receive data full) reads data port 81 and calls call_receive_state_routine_73a8(byte). Ends with OUT FF22 := 8000h (80186 end-of-interrupt register) and the POP/IRET at F000:1957.
f000:162e: Body disassembled 10 December 2026. Timer 1 interrupt: if 772C set, 772B := 1; else if F000:587E returns non-zero: OUT FF5A := [7790], OUT FF5E := E008h. End-of-interrupt OUT FF22 := 8000h, IRET. That FF5A/FF5E are timer 1 max-count-A / mode registers of the 80186: from the 80186 register map, NOT re-read tonight.
f000:16bc: Body disassembled 10 December 2026. INT0 default handler: 77F8 := 1, end-of-interrupt (OUT FF22, AL only), IRET. Nothing else. (At start-up vector 12 is replaced by the far pointer at offset 5546 in segment [7962] when that is not zero - README-Ghidra.md.)
f000:16d4: Body disassembled (start) 10 December 2026. INT1: 77F8 := 1; loop: IN port 05h AND [7739] -> BL; 0 -> end (F000:1827). Bit 2: F000:938A(0), OUT port 02h := 40h then 50h. Bit 1: IN port 03h, and unless 773D is set calls F000:9410(byte). Port 05 read / 02 write / 03 read are DUART registers (DUART on ports 00-0F, README-Ghidra.md); their names from the MC2681 data sheet (interrupt status, command, receive holding of channel A): GUESS, NOT VALIDATED tonight. Rest from F000:1722 not read.
f000:18ae: Body partly disassembled 10 December 2026: DMA 1 interrupt: if 772A set, 7729 := 1. Ghidra has DATA defined at F000:18C3-18D1 inside this handler (uint words), so the rest is not disassembled: needs clear_listing of F000:18C3-18D5 and disassembly (not done yet).
F000:18AE isr_dma1_calls_9530: Fixed 10 December 2026: Ghidra had words of data at F000:18C3-18D1; cleared and disassembled. DMA 1 interrupt: if 772A set, 7729 := 1 and JMP to the end-of-interrupt; else CALLF F898:0BB0 = linear F9530 = F000:9530; then OUT FF22 := 8000h (end of interrupt), POP DS/ES, POPA, IRET. F000:9530 not read yet.
F000:9530: Body disassembled 10 December 2026 (was a function with no instructions). Called from isr_dma1_calls_9530. If 72F0 = 0: to F000:95AC (not read). Else 72EA += 1; if 72EB = 72EE: 72EB := 0, AX := [72F2]; else 72EB += 1, AX := read_dma_destination_low(1) (DMA channel 1). 7314 := AX; F000:1032(0, AX, [731A]). Then if 72EA = 72EE and 72EF = 0: 72EF := 1, handler table entry 0Fh (CALLF [553A]) with 0. Else if 72EA = 72ED: duart_opcr_from_7738_masked(0) and table entry 10h (CALLF [553E]) with 8. Rest from F000:95AC not read. Note: F000:1032 has the name duart_set_output_lines_mode from an earlier session but is called here with three values (0, address, [731A]); that name needs re-checking.
F000:1032 duart_mode_and_dma1_receive_setup (was duart_set_output_lines_mode): Re-read 10 December 2026; old name duart_set_output_lines_mode covered only mode 2. Arguments: mode [BP+6], address [BP+8], count [BP+A]. Mode 2: DUART OPCR := 4, interrupt mask updated, return. Mode 3: to F000:10D1 (not read). Modes 0 and 1: 80186 DMA channel 1 set up: FFD6 := 0, FFD4 := address, FFD2 := 0, FFD8 := count, FFD0 := 3 (mode 0) or 0Bh (mode 1) - so the source is I/O port 03h or 0Bh, the DUART receive data of channel A or B; OPCR := 14h / 24h. Register names FFD0 source low, FFD2 source high, FFD4 destination low, FFD6 destination high, FFD8 count: from the 80186 map (FFD4 already cited from M80C186 Table 13 on read_dma_destination_low); the others NOT re-read tonight. So: DMA 1 copies received DUART bytes into a buffer, and isr_dma1_calls_9530 / F000:9530 restarts it with the next buffer address.
F000:1032: Mode 3 read 10 December 2026: does nothing (jumps straight to LEAVE/RETF at F000:10D1). Modes 0 and 1 end by writing the DUART interrupt mask (port 05) twice and FFDA := A366h (DMA channel 1 control word; the bit meaning not decoded tonight, the register name from the 80186 map, NOT re-read).
F000:9530 dma1_duart_receive_buffer_done: Second half read 10 December 2026 (F000:95AC-9624): the same steps for DUART channel B with its own bytes: if 7350 = 0 return; else 734A += 1, ring index 734B against 734E (reset to 0 and take [7322], or read_dma_destination_low(1)); 7344 := address; duart_mode_and_dma1_receive_setup(1 = channel B, address, [731E]); at 734A = 734E (734F flag) table entry 16h (CALLF [5556]) with 0; at 734A = 734D duart_opcr_from_7738_masked(1) and entry 17h (CALLF [555A]) with 8. Channel A uses 72EA-72F2/7314/731A and entries 0Fh/10h. So: per channel a buffer count, a 'full' limit (72EE/734E) and an 'almost full' limit (72ED/734D). Calling those limits full / almost full is a GUESS, NOT VALIDATED - read the entries' routines first. RETF at F000:9624.
Checked 10 December 2026, far table entry 0Fh (offset 553A): no writer found by the byte patterns C7 06 3A 55, A3 3A 55, 89 1E 3A 55 (search-limited). Callers pass an event number: 0 from dma1_duart_receive_buffer_done (F000:9583) and store_received_byte_queue_72ea (F000:9479), 1 from FUN_f000_9046 (F000:90DC), 2 from reset_duart_receive_buffers (F000:89E1). FUN_f000_3172 (F000:31B0) loads ES := [7954] and tests ES:553A OR ES:553C for zero before calling: so the same table offsets are also read in ANOTHER segment, given by word 7954 (and 795C at F000:4C3E). Whether that segment is 0 (the same table) or a separate copy, for example on an option board: NOT KNOWN, find the writer of 7954 next. Entries 0Fh/10h/16h/17h look like routines a separate program installs to be told about DUART receive events: GUESS, NOT VALIDATED.
F000:3172: Checked 10 December 2026: no writer of word 7954 or 795C found. Byte patterns A3/C7 06/89 1E/89 16/8C 06/8C 1E with 54 79 and A3/C7 06/89 16 with 5C 79: zero hits. The bare bytes 54 79 occur only at F000:31B2/3215/3226 (this routine, all reads), F000:CBD8 (inside the text 'Keyboard Type:') and 8 places in C000 that are not disassembled. Search-limited: 7954 may be filled by a block copy or by a pointer, not a direct store. Not settled.
Checked 10 December 2026: the C000 hits for bytes 54 79 are text ('Typ', 'Type' in the setup texts of several languages: C000:3C78, 43C5, 4CE9 read), not code. So no direct reference to word 7954 outside F000:3172 is known.
F000:16D4 isr_int1_duart: Whole body read 10 December 2026 (F000:16D4-1827). Loop while (IN 05 AND [7739]) != 0, one bit per pass. Read in the code: bit 1: IN 03, give the byte to F000:9410 (channel A receive) unless 773D set. Bit 5: IN 0B, to F000:94A0 (channel B) unless 773E set. Bit 0: channel A send: if 772D set send counting bytes from 7730 to port 03 (test mode? ends by reading port 01 and setting 7796 bit 14 when its top bits are set); else take the next byte from queue F000:9626 into 77FA and OUT 03 (and echo it to F000:9410 when 7736 = 1); queue empty: OUT 02 := 08h. Bit 4: the same for channel B on ports 0B/09/0A with F000:967E and 7737. Bit 2: F000:938A(0) then OUT 02 := 40h, 50h; bit 6: F000:93BC(0) then OUT 0A := 40h, 50h. Bit 7: F000:938A(1). The code's use (bit 1 reads 03, bit 0 writes 03, same pattern +8 for channel B) agrees with the MC2681 interrupt status layout bit 0 transmit ready A, 1 receive ready A, 2 break change A, 4/5/6 the same for B, 7 input port change: data sheet NOT re-read tonight. Command values 08h (transmitter off?) and 40h/50h (reset error / reset break change?): GUESS, NOT VALIDATED. Renamed isr_int1_duart.
Correction 10 December 2026, from store_received_byte_queue_72ea (F000:9410, the same buffer filled byte by byte without DMA): 72EB is the block index and wraps at 72EE (so 72EE = last block number of the ring), 72EA counts filled blocks, and a byte is DROPPED when 72EA = 72ED (F000:9426). So 72ED is the most filled blocks allowed; on reaching it the code calls duart_opcr_from_7738_masked and table entry 10h with 8. The earlier 'full / almost full' wording on dma1_duart_receive_buffer_done is replaced by: 72EE = ring size limit (event entry 0Fh once, flag 72EF), 72ED = stop limit (entry 10h). Calling the OPCR change 'stop the sender' (flow control) is a GUESS, NOT VALIDATED.
F000:9626 duart_a_next_byte_to_send: Read 10 December 2026 (body disassembled). Takes the next byte to send on DUART channel A into the byte the argument points to, returns AX 1 (byte given) or 0 (nothing). First a single priority byte: if 7353 set, gives [7352] and clears 7353. Else if count 735E = 0 or 7354 = 0: returns 0 (7354 = sending allowed? GUESS, NOT VALIDATED). Else ring buffer: read pointer 7358, start 735A, end 735C (wraps to start), count 735E decremented. Channel B twin: F000:967E.
F000:967E duart_b_next_byte_to_send: Read (start) 10 December 2026, body disassembled. Channel B twin of duart_a_next_byte_to_send, NOT identical: priority byte 736E/736F as A's 7352/7353; then calls F000:0796(1, &local, &local2, &local, &local, 1) and, when the returned byte differs from 7372, stores it in 7372 and calls far table entry 18h (CALLF [555E]); then ring count 736A and flag 7370 as A's 735E/7354. What F000:0796 returns (a line-status byte?) is a GUESS, NOT VALIDATED. Rest from F000:96DA not read.
F000:967E: F000:0796 is duart_read_input_lines (named earlier): with channel argument 1 it reads DUART input port 0D bit 4 into the first pointer. So channel B, before each byte it sends, reads an input pin and reports a change of it through far table entry 18h. Which pin (a clear-to-send line?): GUESS, NOT VALIDATED.
f000:938a: Read 10 December 2026 (body disassembled). Small forwarder from isr_int1_duart: argument 0 (break change A, bit 2) -> far table entry 12h (CALLF [5546]); argument 1 (input port change, bit 7) -> duart_read_input_lines(0,...) then entry 11h (CALLF [5542]).
f000:93bc: Read 10 December 2026. Forwarder for break change on channel B (isr_int1_duart bit 6): argument 0 -> far table entry 19h (CALLF [5562]); other argument values: nothing (rest not read past F000:93CA).
f000:93ce: Read 10 December 2026. Takes a status byte; clears its bit 1 when 72F1 is set; if anything is left calls far table entry 10h (CALLF [553E]) with it. Channel A. Callers not read.
f000:93f0: Read 10 December 2026. Channel B twin of F000:93CE: mask bit 1 when 7351 set, then far table entry 17h (CALLF [555A]). Callers not read.
F000:195A idle_counter_port_0180_off_on: Read 10 December 2026 (near routine, body disassembled). Limit 7792 (0 = off), counter 7794, activity byte 77F8 (every interrupt handler sets 77F8 := 1). If no activity since the last call: 7794 += 1, and when it reaches 7792 calls port_0180_set_mode(0, [7728]) and keeps the result in 7728. If there was activity and 7728 = 0 (at the limit already): port_0180_set_mode(1). Then 7794 := 0, 77F8 := 0. Called from isr_int2_acia_receive (F000:1909) when 7792 is non-zero and equal to 7794; other callers not searched. This looks like 'switch something at port 0180 off after a quiet time, back on at the next key or byte' - a screen saver is the obvious guess: GUESS, NOT VALIDATED (what is at 0180-0183 is unknown).
Checked 10 December 2026: the quiet-time limit 7792 is written only by set_word_7792 (F000:142C, the one A3 92 77 hit), called only from set_7792_minutes_times_60 (F000:59CC): limit := value x 60, value 1 taken as 10. Callers: power_up_set_up_then_start_terminal (F000:5698) with 10; apply_setup_byte_n (E000:603F) with setup byte 4713 (= 46E6 + 2Dh); FUN_e000_2c6f. So setup byte 2Dh sets the quiet time and 0 switches it off. That the unit is minutes (x 60 of a once-per-second count) needs the call rate of idle_counter (F000:195A) - NOT measured; the ACIA interrupt is one caller, others not searched.
Checked 10 December 2026: the second caller is isr_timer0_timer2_vectors8_19 (F000:19EB): it adds 1 to 7726 every tick and only every 4th tick (7726 AND 3 = 0) calls the far routines at 77ED / 77F2 (when 77EC / 77F1 = 1) and then idle_counter (F000:195A). So the quiet-time count goes up once per 4 timer ticks. The timer's tick rate (its count register and the clock) was not read, so 'minutes' for setup byte 2Dh is still NOT VALIDATED.
Checked 10 December 2026 for the quiet-time unit: init_timers starts timer 0 with max counts 1Ah and 9 alternating, mode E007h. Bit 2 of that mode is set, which per the existing comment (M80C186 Table 15) is EXT: timer 0 counts edges on its input pin T0IN, not the processor clock. Timer 2 (2000, mode C001h) has no interrupt bit. So the timer 0 tick rate depends on what drives pin T0IN on the board - not in the ROM. Setup byte 2Dh as minutes stays NOT VALIDATED; needs the schematic or a measurement.
F000:C146 draw_8_labels_from_list: For 8 entries of the word list arg1: a value below 7530h (30000) is formatted as a number by F000:53F2; 30000+k is text: the lookup arg2 + 15A0h + 2 x value wraps at 64K to arg2 + 2k, so entry k of the text-pointer table at arg2 (arithmetic checked 10 December 2026: 2 x 7530h + 15A0h = 10000h). Each is drawn by F000:C41A at column 13n+4 (n 0-3) or 13n+15 (n 4-7): 4, 17, 30, 43 and 67, 80, 93, 106 - two groups of four. 26 callers, among them draw_8_labels_4050 (E000:8243) with the soft-key word list 4050 that clear_soft_key_words_4050 clears, and draw_labels_calculator (C000:33A3). Evidence for 'soft-key labels': 8 entries, the 4+4 layout and the 4050 list used by the 8-key routine 40C2 (keys A0h-A7h). Still not seen on a screen, so 'labels of the 8 soft keys' remains a strong GUESS, NOT VALIDATED by a picture.
E000:8FB0 soft_keys_setup_pages_8fb0: Read (start) 10 December 2026. A soft-key routine: E000:8DF9 in FUN_e000_8aea (the label-set switch) stores 8FB0 in word 40C2 (the soft-key routine word, keys A0h-A7h give 0-7) after loading labels 4050-405A (405A := 047Bh) and drawing them (E000:8243). Argument [BP+4] = soft key 0-7. Key 0: soft_keys_of_label_set_1(1). Key 3: builds the setup-screen item list at 4028 with item numbers 20h, 21h, 22h, 23h and more depending on 471A / 4727 (rest not read). Key 4: E000:90B4, key 5: E000:91DF (not read). Keys 1, 2, 6, 7: to E000:92FA (end, not read). Which label set number this is: not read (the case of FUN_e000_8aea that reaches E000:8DF3).
Checked 10 December 2026: soft_keys_setup_pages_8fb0 is installed by case 4 of FUN_e000_8aea (switch on argument 0-7 with no subtraction, table CS:8F99 = 8C44 8B1D 8C56 8D18 8DDE 8E05 8E5C 8F6F; 8DDE is entry 4). Case 4 clears the soft-key words (clear_soft_key_words_4050), sets 4050 := 1, 4056 := 047Dh, 4058 := 0479h, 405A := 047Bh, installs 8FB0 in 40C2 and draws the labels (E000:8243). 047xh are below 7530h, so by draw_8_labels_from_list they would print as numbers unless draw_8_labels_4050 changes them first: NOT checked - read E000:8243 before naming the label texts.
F000:C146 CORRECTION: CORRECTED 10 December 2026 (the earlier text said 'formatted as a number' - wrong): F000:53F2 is get_message_text_by_number. So for 8 entries of the word list arg1: a value below 7530h (30000) is a MESSAGE NUMBER, copied as text into a local buffer by get_message_text_by_number (message tables chosen by [7263], see that routine); 30000+k is entry k of the text-pointer table at arg2 (arg2 + 15A0h + 2 x value wraps at 64K to arg2 + 2k: 2 x 7530h + 15A0h = 10000h, checked). Each drawn by F000:C41A at column 13n+4 (n 0-3) or 13n+15 (n 4-7). 26 callers, among them draw_8_labels_4050 (E000:8243, arg2 = 0) with the soft-key word list 4050, and draw_labels_calculator (C000:33A3). That the 8 are the soft-key labels: strong GUESS (8 entries, 4+4 layout, list 4050 of the 8-key routine 40C2), not seen on a screen.
Checked 10 December 2026: the texts of soft-key messages 0479h/047Bh/047Dh (case 4 of FUN_e000_8aea) cannot be read statically yet - the message pointer table [54DE] is filled at run time and its writer is not found (line 551 above). Left open.
Read 10 December 2026: F000:4C42 inside FUN_f000_4C0A (a switch on its argument, cases from F000:4C2C on): one case calls far table entry 11h at offset 5542 in the segment given by word 795C (MOV ES,[795C]; CALLF ES:[5542]) with two arguments from [BP+8]/[BP+A]. Like F000:3172 with word 7954: the same table offsets are used in other segments. Writers of 7954/795C not found (searched).
Read in the hexdump only, 10 December 2026 (bytes not disassembled by Ghidra; routine starts not found): F000:7B5A: CMP word [6DE2],0 / if above 0 DEC [6DE2] / PUSH [6DE2] / CALLF [5512] (far table entry 5) / then if 6DE2 = 0: 7260 := 0, 6DDC := 0. F000:7E51: CALLF [5522] (entry 9) after F000:7E38-7E4F pushes 6DBA/6DBB/6DBC, then 7261 := 0, RETF at F000:7E5A; a new routine starts at F000:7E5C (ENTER 0Ah). So the 6DB8-6DE2 block belongs to a third user of the far table (entries 5 and 9; entries 2-9 are the ones write_far_list_range fills). Decoded by eye from the hex - disassemble before relying on it.
10 December 2026: the code F000:7A86-7E5A was not disassembled at all; disassemble_bytes from F000:7A86 gave 299 instructions (now in the listing). F000:7A86 starts PUSH DI / PUSH SI (no ENTER) and the routines in it end in near RET, so they are near routines called from code in the same running CS. create_function at F000:7A86 failed (reason cut off). No caller found: the word 7A86 occurs only as stack offsets in FUN_f000_b49c, and near calls in another CS would use a different offset. Uses RAM 6DD2-6DE2 and 7922/7928. Not read further.
F000:75B6 (FUN_f000_75b6, no callers known): near-calls F000:7E5C; uses 725E, 6D39, 6DB5/6DB6/6DB9, 6DE4-6DEC, 68C8/68CC. The F000:75B6-7E5A block is one subsystem around RAM 6D39-6DEC; what it serves is not read (10 December 2026).
e000:97dc: Read 10 December 2026: compiler helper, 32-bit signed divide. Far routine, the CALLEE removes its 8 bytes of arguments (RETF 8). Dividend at [BP+6] (low) / [BP+8] (high), divisor at [BP+A] / [BP+C]; both made positive (DI counts the negatives), quotient in DX:AX, negated when exactly one was negative. Two paths: divisor high word 0 (two DIV) or the shift-and-correct estimate. Note: unlike the compiled routines (caller removes the arguments), these helpers clean up themselves.
e000:98ac: Read 10 December 2026: compiler helper, 32-bit signed remainder (twin of long_signed_divide_32 at E000:97DC). RETF 8. Arguments as there; the result DX:AX takes the sign of the dividend (only the dividend sign is counted in DI).
F000:5A98 word_to_hex_text: Read 10 December 2026: word_to_hex_text(value [BP+6], buffer [BP+8], width [BP+A]). Writes the hex digits of value lowest first (0-9 as 30h+, A-F as 37h+), continuing until value is used up AND width digits are written; width 0 or more pads with '0', a negative width pads with spaces to -width. Puts 00 at the end and reverses the string in place. Far routine, caller removes arguments. No calls.
F000:7EF6 set_7924_7926_from_row_table_6d02: Read 10 December 2026 (near routine, no calls, in the F000:75B6-7FD8 block): 725C := word table 6D02 [entry 6DB7] + 2 x 6DB8 - 2 (so 6D02 is a table of row start addresses, 6DB7 a row and 6DB8 a column of words - GUESS, NOT VALIDATED). Then picks two word addresses 7924 / 7926 from that row by 6DD7/6DB6 or 6DDA/6DDB/6D3B depending on flags 6DDC and 6DD2, moves 6DB8 by one (up or down) and stores it in 6D9E + 6DB7. What the two addresses mark (a span to change on a line?) is not read.
F000:62D2 advance_n_with_wrap_6d36_6d37: Read 10 December 2026 (near routine, no calls). Arguments (near call, from [BP+4]): a = byte, b = byte, out1 ptr, out2 ptr, n = word. If b + n stays within 6D37 (6D37 - b + 1 > n): out1 := a, out2 := b + n. Else wraps: width = 6D37 - 6D36 + 1, out1 := a + (b + n - 6D37 - 1) / width (+1 when the remainder lands past the edge), out2 := 6D36 + remainder - 1, with fix-ups at the edges. Read as: move n places from (a, b) inside the band 6D36-6D37 and wrap into the next a. That a is a row, b a column and 6D36/6D37 the left/right margins is a GUESS, NOT VALIDATED.
F000:518E word_to_decimal_text: Read 10 December 2026: word_to_decimal_text(value [BP+6], buffer [BP+8], width [BP+A]); twin of word_to_hex_text (F000:5A98). Width negative: pad with spaces to -width (else with '0'). Width + 400h or more: value taken as unsigned (400h subtracted from width); otherwise value is signed: a negative value is negated, one place of width is kept for the sign and '-' is put in front. Digits by DIV 10, lowest first, then 00 and the string reversed in place. Far routine, no calls.
F000:7BA6 build_word_list_67c8_68b2: Read (start) 10 December 2026, 186 instructions, no calls. Runs when 6DD1 is set (clears it). Writes word values with high byte 8Ah or 87h (low byte from 6DCE - 6D3C, 6DBE, 6DB5 ...) and the constants C000h and 01E2h-01E5h into word slots 67C8/67CC/67CE/67D2, 68B2/68BA/68BE/68C0/68C4 and 6728. The 01E2-01E5 values next to C000h look like entries of a list read by display hardware (a row list or display list) - GUESS, NOT VALIDATED; find who reads 67C8/68B2 (DMA or a video chip) first. Part of the F000:75B6-7FD8 block using RAM 6D36-6DEC.
Checked 10 December 2026: the only other code holding the addresses 6728 / 68B2 / 67C8 is FUN_f000_c6b6, which stores them AS VALUES into a list through SI/BX (F000:C7C8 MOV [SI],6728; F000:C931 MOV [SI],68B2 then SI += 2; F000:C954 MOV [BX],67C8, then 7260 := 2, 725E := 1). So the word blocks built here are linked by pointers into a chain or list - fits a display/row list walked by something else; still no hardware reader found, so the display-list reading stays a GUESS, NOT VALIDATED.
F000:8658: Read (start) 10 December 2026, 266 instructions, no calls. Two sets of arguments, each a number p (bytes [BP+6] and [BP+C]) with values after it; each value is cut down to the limit from per-p byte tables 6D4A+p and 6D3E+p (the SUB / SBB CL,CL / AND / ADD pattern = smaller of the two). Callers: FUN_c000_0c7a, FUN_c000_0041, FUN_c000_253e, terminal_soft_key_3_page_and_line_size (C000:37CC). So 6D3E / 6D4A look like per-page limits (columns and lines?) - GUESS, NOT VALIDATED; that this copies an area from one page to another is a GUESS too. Rest not read.
E000:7536 switch_flag_5469_on / E000:7546 switch_flag_5469_off: set or clear 5469 through toggle_flag_5466_to_546a(4), only when it differs (10 December 2026).
F000:6214 rows_and_7c00_between_6d36_6d37: Read (first 40 of 69 instructions) 10 December 2026. Arguments: first row [BP+6], row count [BP+8], flag [BP+A]. For each row: row address from the word table at [6D00] (entry first+i-1); if flag set writes 8301h into the row's first word; then for each word from column 6D36 to 6D37 (row address + 6 + 2 x column) does AND 7C00h - keeps bits 10-14 and clears the rest. So screen cells are words and 6D36/6D37 are a column range. That bits 10-14 are attributes and the low bits the character (so this clears text but keeps attributes) is a GUESS, NOT VALIDATED.  F000:1A48 = wrapper with flag 1.
F000:856E: Read (start) 10 December 2026: arg1 below 7530h (30000) is a message number, fetched by get_message_text_by_number into a local buffer; 30000 or more means use the text pointer at [BP+E]. Then skips leading spaces. Same 30000 rule as draw_8_labels_from_list. What it does with the text after that is not read.
F000:3F3A: Read (start) 10 December 2026: calls FUN_f000_8368(arg1, arg2), then FUN_f000_c5c2(i, arg3 high byte OR arg4) for i = 1..84h (132 times), then FUN_f000_c60a(1), sets 7132 := 010Fh and walks a word list from 68CE. Purpose not read.
F000:856E write_text_on_row_centred_if_col_0: Read 10 December 2026: write_text_on_row(text: message number below 30000 or pointer at [BP+E] when 30000+, row [BP+8], column [BP+A], mode [BP+C]). Leading spaces skipped, length counted. Column 0 = centre: (40 if mode bit 0 set else 80, minus length) / 2. Calls FUN_f000_7294(row, mode) then FUN_f000_6ab6(text, 0, row, column). Mode bit 1: does the same on row+1 with mode bits changed (AND FDh OR 4) - a second line for double-height text is a GUESS, NOT VALIDATED. That bit 0 means double-width (40 columns) is a GUESS from the 40/80 choice.  F000:1A8E = row 25 centred wrapper.
F000:6AB6 put_text_at_row_column: Read (start) 10 December 2026: put_text(text [BP+6], count [BP+8], row [BP+A], column [BP+C]). Count 0: calls FUN_f000_6b1e(text, row, column, 0) for a zero-ended text. Otherwise loops count times, one character per column (column incremented each time). Called by write_text_on_row_centred_if_col_0 after set_line_size.. The mode passed to the text writer goes to set_line_size (F000:7294).
f000:1a72 write_text_at_row_column_far: far wrapper: write_text_on_row_centred_if_col_0(text arg3, row arg1, column arg2, 0, 0) - mode 0.
e000:9794 long_divide_in_place: far, RETF 6: *ptr (32-bit at arg1) := long_signed_divide_32(*ptr, arg2:arg3). Compiler helper for x /= y on a long.
f000:7542 rebuild_list_unless_7260_is_2: if 7260 = 2 calls FUN_f000_c6b6(0,0,0,0) (the routine that links the 6728/68B2/67C8 word blocks); else sets 725E := 1 and 725F := 1 (a request flag for later - GUESS, NOT VALIDATED).
e000:8218 check_472f_and_1f8a_18: returns 1 if byte 472F is not 1, or if FUN_e000_1f8a(18h) returns nonzero; else 0. What 472F and 1F8A(18h) test is not read.
e000:8218 send_rom_string_18_unless_472f_is_1: CORRECTED same day: if byte 472F = 1 returns 1 without sending; else send_rom_string_to_output_port(18h) and returns 1 if it went, 0 if it gave up.
e000:78aa send_5454_spaces_to_output_port: sends byte 20h (space) count [5454] times through retry_send_byte_on_port_23eb; on success clears 5454 and returns 1, returns 0 if a send fails. So 5454 is a count of spaces still owed to the output port (padding?) - the use is a GUESS.
c000:33dc duart_send_byte_if_78fd_2_or_more: if byte 78FD is 2 or more: put_byte_in_duart_send_ring(78FD - 1, byte arg); returns 1 when that fails... (returns 1 only on the failure branch; read the JZ again before relying). 78FD - 1 picks the DUART channel - GUESS.
c000:0c7a two_page_area_with_7: near wrapper: two_page_area_limited_by_6d3e_6d4a(8 byte args, 7).
c000:33dc duart_send_byte_retry_if_78fd_below_2: CORRECTED same day (the first name had the test the wrong way round): if byte 78FD is 2 or more, returns 1 at once. If 78FD is 0 or 1, calls put_byte_in_duart_send_ring(78FD - 1, byte arg) again and again until it returns nonzero (ring had room), then returns 1. Always returns 1.
f000:1ac0 write_number_at_row_column: write_number(row [BP+6], column [BP+8], value [BP+A], width [BP+C], hex flag [BP+E]): hex flag set = word_to_hex_text(value, buffer, width); else word_to_decimal_text(value, buffer, width + 400h = unsigned). Then put_text_at_row_column(buffer, width, row, column).
f000:2467 write_digit_if_word_bits_set: near: if word at (arg1 + 5) AND arg2 is nonzero: write_number_at_row_column(row arg5, column arg4, value arg3, width 1, decimal). Writes nothing when the bits are clear (does not blank the place).
c000:253e two_page_area_with_7_second_copy: byte-for-byte the same body as C000:0C7A (two_page_area_with_7): two_page_area_limited_by_6d3e_6d4a(8 byte args, 7). Two copies in the ROM.
F000:45F4 run_timer_test_and_flag_failures: Read 10 December 2026: r = power_up_test_ports_ff50_to_ff66() (timer register test); sets 101 := 1; if r AND 7: 100 := 1, copies word CE to FB when FB is 0 and C3 = 1, and sets FD / FE / FF to 1 for result bits 0 / 1 / 2. So FD-FF are one failure flag per tested timer - GUESS from the bit-per-flag shape, NOT VALIDATED (check which bit 14A0 sets for which timer).
f000:25d7 show_label_page_from_table_66e6: near, (n [BP+4], x [BP+6]). Calls FUN_f000_1cfb; when 66C4 is set and n = 1 (or 66C4 clear): list pointer := word table 66E6 entry n; if not the end marker FEDCh, draw_8_labels_from_list(list, 0) then write_text_centred_row_25(message 72h). So a page of 8 soft-key labels plus a fixed message on row 25. Rest not read.
f000:4b98 pick_label_page_1_to_4: (n, flag): 66C4 := flag; n 1-4 calls show_label_page_from_table_66e6(0/1/2/3, D0h/D7h/DEh/E5h) (n = 2 only when the far words ES:5542 / 5544 in segment [795A] are nonzero); other n returns 1. Single caller FUN_f000_4648.
f000:4c0a case_0_to_3_with_far_entry_11h: switch on byte arg 0-3; case 2 calls the far routine word at ES:[5542] with ES = [795C] - that is entry 11h of the 54FE-style table in the segment held in 795C (writer of 795C still not found). Case 3 calls FUN_f000_8986(0). Rest not read.
F000:4B0E pick_case_1_to_3_with_word_ce: Read 10 December 2026: 66C4 := 1; n = 1/2/3 calls case_0_to_3_with_far_entry_11h(0/2/3, 0, word [CE], D0h/DEh/E5h) and returns its result; other n returns 1. Same D0/DE/E5 values as pick_label_page_1_to_4 - the two are siblings choosing by the same number.
F000:4648: Read (first 40 instructions) 10 December 2026: if word C7 = 4312h, clears interrupts, clears C7, calls FUN_f000_1cfb, FUN_f000_1d29 and FUN_f000_1dff(0Dh, 104h). C4 := 1 or 2 by the byte argument; 103 := 1, C9 := 0, C6 := 0; calls FUN_f000_1c41; with the argument set and FUN_f000_4da8 true, fills six locals with 6Bh and one with 4Ch. Calls pick_label_page_1_to_4 later. 4312h in C7 looks like a 'warm start' marker word - GUESS, NOT VALIDATED (find who writes 4312h to C7).
Read 10 December 2026: tail of FUN_f000_221b writes C7 := 4312h, BB := 1, 77F6 := 0, saves B5 into 166 and clears B5, then CALLF F000:FF80 - the same address the reset vector at F000:FFF0 jumps to. So 4312h in C7 is a software-restart marker: the firmware restarts itself through the reset code, and F000:4648 sees 4312h, clears it and skips part of the start-up (proven by these two reads; what exactly is skipped is not read).
F000:2268 show_50h_wait_then_restart: Read 10 December 2026: draw_labels_only_5th_1e; FUN_f000_1aa4(50h); if C6 set busy_wait_delay_count(5DCh = 1500); if C9 clear calls the empty routine 4B97 and then software_restart_via_reset_entry. Only caller FUN_f000_229c. Message 50h is probably shown before the restart - text not read (message table filled at run time).
F000:221B: Restart start read 10 December 2026: port_0180_set_mode(0); wait_while_7798_set_or_timeout; CLI; FUN_f000_2090(0); if C9 = 0: 104 := 1 and 164 += 1 (164 counts restarts? GUESS); 166 := B5, B5 := 0; then the 4312h marker and the jump to the reset entry. Callers: show_50h_wait_then_restart, FUN_f000_2e21 (which also tests 4312h), FUN_f000_4648.
f000:1a5f set_current_attribute: set_6dc0_and_6dc6(arg, 1): word 6DC6 := (arg shifted left 8) AND 7C00h - the cell bits 10-14 that rows_and_7c00_between_6d36_6d37 keeps when it clears text. So 6DC6 is the attribute written with new characters - GUESS that 6DC6 is used that way, NOT VALIDATED (find its readers).
f000:1aa4 write_row_25_with_attribute_20h: set_current_attribute(20h) (cell bit 13), write_text_centred_row_25(arg), set_current_attribute(0). Which look bit 13 gives (inverse? blink?) is not known.
Checked 10 December 2026: store_character_in_cell (F000:6858) and store_character_at_cursor (F000:82C8) both build the cell word as character OR (other bits AND 0380h) OR word [6DC6], then store it in the screen row. So 6DC6 IS OR-ed into every stored character cell: it holds cell bits 10-14 for new characters (proven). Which look each of bits 10-14 gives is still not read.
Checked 10 December 2026: 13 callers of set_6dc0_and_6dc6 (F000:7152). The ones read (E000:2C6F reset_terminal_state path, E000:38BE erase path) set 0 or save F000:6602's value, set 0, work, then put the old value back - none of those maps an escape code to a bit. Which escape sets which of cell bits 10-14 is still open; next place to look: F000:B21A, F000:A9AE, F000:AD46, F000:B96E (unread callers).
Checked 10 December 2026: the 16 calls of set_6dc0_and_6dc6 in F000:A9C4-BA7E pass constants (0, or 40h = cell bit 14 at F000:B0CB right after a write with 4000h) around menu-style text drawing (write_text_on_row_centred_if_col_0, label tables 76B2). None reads an escape parameter. So the escape-to-attribute mapping is not in these callers; it must be in E000 code that writes 6DC6 or calls F000:7152 with a computed value - search E000 next.
Settled 10 December 2026 by reading E000:4F6A (its comment says CSI m; Ghidra name is csi_w_handler - the name and the comment disagree, check which final byte dispatches to it before renaming): the attribute byte 5443 is passed to set_6dc0_and_6dc6, which shifts it left 8 into the cell, so cell bit 10 (04h) = underline (parameter 4), bit 13 (20h) = blink (parameter 5), bit 14 (40h) = reverse (parameter 7), and the bold bit is whichever bit byte 544F holds (chosen at set-up). F000:1AA4 renamed write_row_25_blinking.
E000:4F6A renamed csi_m_set_attributes (was csi_w_handler, wrong): csi_final_dispatch E000:48AC jumps through CS:4E60 with index final - 40h; the entry pointing at E000:4A2E (which calls 4F6A) is at E000:4EBA = index 2Dh = final 6Dh 'm'. Checked 10 December 2026.
f000:4390 ram_word_invert_test_1f00_or_7f00: segment := arg (1F00h when arg is nonzero... read: 1F00h, but 7F00h with 3 passes when arg is 0); reads the word at segment:0, writes its inverse, reads back and inverts, puts the original back, compares. A read-back test at linear 1F000 or 7F000 - that this probes how much RAM is fitted (124K vs 508K edge) is a GUESS, NOT VALIDATED.
f000:4d20 test_c000_words_bits_1000_4000: arg 4 or 5 picks a pair of bit masks (arg 4: 1000h and 4000h); tests those bits in the words at C000:0002 and C000:0004 and adds 4 to a count per bit set. Segment C000 is ROM in this map, so what these bits report is not known - read the rest before relying.
F000:4DA8 start_up_tests_message_0_on_fault: Read 10 December 2026: test results OR-ed together: test_c000_words_bits_1000_4000(4), (5), ram_word_invert_test_1f00_or_7f00(0, 0Dh, 6) - argument 0 = segment 7F00h, three passes; then FUN_f000_444e(6000h, 2, 7, 2000h) and FUN_f000_42b8(200h, 7) which must both return nonzero, else counted as a fault. Any fault: rows_and_7c00_with_flag_1(25, 1) clears row 25 and write_text_centred_row_25(message 0); no fault: FUN_f000_41e8. Returns the fault byte. Called from F000:4648 (the start-up routine that tests the 4312h restart marker).  F000:4390 comment corrected: arg 0 = 7F00h.
F000:444E ram_byte_invert_test_two_addresses: Read (start) 10 December 2026: segment := first argument (6000h from start_up_tests_message_0_on_fault, so linear 60000); reads byte at segment:0 and byte at segment:0 + fourth argument (2000h); writes the inverse at segment:0, reads it back inverted, and reads the far byte again. Comparing the far byte before and after shows whether a write at one address also appears 2000h away - an address-line (aliasing) check is a GUESS from that shape, NOT VALIDATED until the compare and the other two arguments (2, 7) are read.
F000:444E: Read in full 10 December 2026 (arguments: start offset/segment 6000h, limit n = 2, table index 7, step 2000h): loops over places step apart until the address reaches FF00h; at each, writes the inverse of the byte and reads it back. Counts places where the read-back matches (byte is writable) and the byte 'step' further on did not change. When the count equals n, returns find_entry_in_rom_table_0e8e(count, 7); otherwise returns 1 (fault). So it counts writable, non-aliasing places in steps of 2000h - that it measures the fitted RAM (and table 0E8E entry 7 names the size) is a GUESS, NOT VALIDATED.
f000:7416 set_6dd7_6dd8_6dd2_6dda: only when 7260 = 0: 6DD7 := arg1, 6DD8 := arg2, 6DD2 := arg3; 6DDA := arg1 - 6DB8 + 1 when arg1 is above 6DB8, else 1; then compares arg1 + arg2 with 6DB8 + 6DB6 and stores a clipped value. 6DD7/6DD2/6DDA are the inputs set_7924_7926_from_row_table_6d02 reads, so this sets up that block's work - what the numbers mean (a span of rows?) is not read.
f000:bb54 step_field_7934_with_76xx_tables: when byte 7934 = 50h: index 7609 x 61h + 1ACh points into a table; compares that byte with 7606, counts it down when below 7606 and nonzero; then draws with write_text-style calls using 7934 - 7606 + 1. Purpose (a setup field or a scroll position) not read - rest not read.
F000:6EB8: Read (start) 10 December 2026: mask := 7C00h, or 0 when bit 0 of arg [BP+C] is set; returns at once when arg1 = arg4 (same row) or the count arg [BP+8] is 0; then uses NOT mask and column 6D36 - so it moves or copies cells between two rows, keeping only bits 10-14 (attributes) or nothing. Which way and what count means is not read.
F000:6EB8 copy_rows_between_6d36_6d37: Read 10 December 2026: copy_rows(destination row [BP+6], count [BP+8], source row [BP+A], flags [BP+C]). For count rows copies the cells from column 6D36 to 6D37 (width 6D37 - 6D36 + 1 words, row addresses from the table at [6D00], +6 + 2 x column) from source row to destination row; when the destination is below the source it starts from the last row so overlapping rows are not overwritten. Flag bit 0 selects how the cell bits are combined (mask 7C00h, else 0): the rest of the combine loop is not read. Only caller FUN_f000_6e54. This is the work under a scroll or line insert/delete - GUESS from the shape, NOT VALIDATED.
F000:6E54 shift_rows_and_blank_gap: Read 10 December 2026: near (row r [BP+4], end e [BP+6], direction [BP+8], n [BP+A]). count := e - n. Direction set: copy_rows_between_6d36_6d37(destination r + n, count, source r, 1) and then clear the gap rows_and_7c00_between_6d36_6d37(r, n, 1); direction clear: copy from r + n to r and clear the n rows at r + count. Only caller insert_or_delete_lines (F000:6BEC) - so copy_rows is the line insert/delete move (confirmed for this caller). Which direction is insert is not read in the caller here.
F000:6952 fill_row_cells_with_character: Read (first 60 instructions) 10 December 2026: (character [BP+6], row [BP+8], column [BP+A], count [BP+C]). The character goes through lookup_byte_in_far_list_54ee(character, byte 7262) first. Cell address = row table [6D00] entry row + 6 + 2 x column. Which cell bits are written or kept depends on 6DC1 (0, 1, 2) and 6DC0: it uses word 6DC8 AND 0380h (cell bits 7-9) and current_cell_attribute_bits (6DC6, bits 10-14), with keep-masks 7C00h, 0380h or 7F80h. Callers include erase_columns_in_line and show_label_page_from_table_66e6. So it fills count cells of a row with one character; cell bits 7-9 are a second group set from 6DC8 (what they mean - character set? - is not read).
Checked 10 December 2026: word 6DC8 (cell bits 7-9, OR-ed into stored cells together with 6DC6) is written only by set_6dc1_and_6dc8 (F000:7276: 6DC8 := arg shifted left 7) and once at F000:61FE. 8 callers of 7276: printable_character_handler_short (E000:22FE, 2360 - bit 7 set or clear by a code 1/2/3/0Ah at [arg]), printable_character_handler_full (E000:254D - bit 8 when SI is below 14h, bit 9 when byte 547B is set), erase paths E000:37CA/37D6/38D6/3930, soft_key_pressed (E000:62E0). Because the printable-character handlers set them per character, bits 7-9 most likely select the character set / glyph page - GUESS, NOT VALIDATED (read what the display does with bits 7-9, or the code at [arg] in the short handler).
Settled 10 December 2026: word 4004 is the pointer to the active character set word (3FFC or 4000, switched in c0_control_dispatch at E000:0522/053D - the SI/SO pair - and by ESC paths), and printable_character_handler_short switches on the word it points to (codes 1-13h) before calling set_6dc1_and_6dc8. So cell bits 7-9 (word 6DC8) are set from the active character set code: they select the character set / glyph page of each stored character (proven link; which code gives which bit pattern is per case and not tabled yet).
Read 10 December 2026, printable_character_handler_short E000:22C5-236D, value v passed to set_6dc1_and_6dc8 (cell bits 7-9 = v shifted left 7): active character set code 0 or 14h and above: v = 0 (via E000:235C); 1: v = 1; 2: v = 2, and because bit 1 is set it also runs F000:5646, F000:59B4(0), F000:8292(character), F000:59B4(old) instead of the normal store; 3: v = 3; 0Ah: the character, less 5Fh when 60h or above, gives v = 3 when it lands in 0Bh-19h and v = 0 otherwise; any other code: v = 0. What set codes 1, 2, 3 and 0Ah are (which ESC sequence picks them) is in select_character_set_by_code, not read here.
Settled 10 December 2026 from the existing comments on state_designate_charset_level1 / level2: character set code 0Ah = DEC special graphics (final '0'), code 1 = DEC supplemental (final less-than) or Latin-1 supplemental (final A when 46FC is clear), codes 14h-1Ch = the national replacement sets (UK, German, French, Norwegian-Danish ...), code 0 = ASCII. So cell bits 7-9: 3 for the special-graphics line-drawing characters j-x (6Ah-78h), 1 for the supplemental set, 0 for ASCII and the national sets (those are handled by the 7262 lookup instead). Codes 2 and 3 are not produced by either designate state - where they come from is not found yet.
e000:7374 status_row_message_64b_at_column_46h: port_0180_mode_query(1), then put_text_into_7024_at_column(message 64Bh, column 46h) - writes message 64Bh near the right of the status row 7024.
e000:738c status_row_message_645_and_set_54af: clear_words_7024_from_index(0Dh, 0) blanks the status row from position 0Dh; put_text_into_7024_at_column(message 645h, column 1Eh); 54AF := 1.
e000:73e8 on_cd_clear_54af_and_redraw_status: if the byte argument is CDh: 54AF := 0, set_40be_by_46ec, E000:5AA2 (the status row redraw). Pairs with status_row_message_645_and_set_54af, which sets 54AF := 1. What key or code CDh is, not read here.
e000:5c92 clear_flag_5467_then_set_546f: if 5467 is set: toggle_flag_5466_to_546a(2) flips it to 0; then set_546f_then_40c8.
e000:75d4 status_message_64b_unless_6fdc: if FUN_f000_6fdc(byte 5444) returns 0: status_row_message_64b_at_column_46h.
f000:1d8a write_title_on_rows_1_2: rows_and_7c00_with_flag_1(row 1, 2 rows) clears rows 1-2, then write_text_on_row_centred_if_col_0(text arg, row 1, column 0 = centred, mode 3, 0). Mode 3 = both line-size bits (the 40-column bit and the second-row bit), so a big title over rows 1-2 - double width and height is a GUESS until set_line_size is read.
f000:ae33 draw_labels_76da_after_ab42: FUN_f000_ab42(byte 760A), draw_8_labels_from_list(list 76DA, 0), 7932 := 1.
f000:aca0 call_far_entry_0_unless_7610: if 76EE is above 1 calls FUN_f000_ae54; if 7610 is 0: result := far routine at [54FE] (entry 0 of the far routine table) called with byte 76EF; stores it in 7611 and 7610. Entry 0 of the 54FE table - writer still not found.
f000:6fdc save_page_state_if_page_exists: (page n = byte arg): returns 0 when row table word 6D02 + 2n is 0 (page not set up). Otherwise result 1 and saves the current page's values (6D6D, 6D6C, 6D6F, 6D71 ...) into per-page byte tables 6D61, 6D56, 6D7D ... at index 6DB7 (the current page). Rest (loading page n) not read.
F000:6FDC switch_to_page: Read in full 10 December 2026: switch_to_page(n). Returns 0 when page n has no row table (word 6D02 + 2n = 0). Otherwise saves 9 values of the current page (6D6C-6D71, 6DB8, 6DB9) into per-page tables 6D56/6D61/6D72/6D7D/6D88/6D93/6D9E/6DAA at index 6DB7, calls FUN_f000_70c0(n), sets 6DB7 := n and 6D39 := 6D3E + n, loads page n's values back through FUN_f000_5E5A, 5E98, 5ED6 (twice) and 730A, then rebuild_list_unless_7260_is_2 (the display word-list rebuild). Returns 1. So 6DB7 is the current page number, 6D02 the per-page row tables, and the display list is rebuilt on every page switch. That 6DB8/6DB9 are the cursor column/row is a GUESS (they are saved per page beside the margins).  E000:75D4 renamed switch_to_page_5444_or_status_message_64b.
f000:331e write_text_with_attribute: (text [BP+4], attribute byte [BP+6], reverse flag [BP+8], row [BP+A], column [BP+C]): when the flag is set, attribute OR 40h (reverse, cell bit 14); set_current_attribute(attribute); write_text_at_row_column_far(text, row, column). The attribute is not set back to 0 afterwards.
f000:25af blank_or_message_5a_row_25_column_45: if 66C4 is set: fill_row_cells_with_character(space, row 25, column 2Dh = 45, 24h = 36 cells); else write_text_at_row_column_far(message 5Ah, row 25, column 45). Clears or fills the right part of row 25.
e000:6e41 key_ba_toggle_flag_5467: key code BAh handler (per the comment on toggle_flag_5466_to_546a): when 5445 is set and one of the set-up conditions on 470E / 471D / 4729 holds, toggle_flag_5466_to_546a(2) flips 5467 and set_546f_then_40c8.
f000:a318 set_word_b0_then_mode_4_and_levels: word B0 := 93h when the argument is 0, else 100h; port_0180_set_mode(4); if that returns nonzero, apply_screen_levels.
e000:6849 printable_via_20ba_store: saves 40BE in 40C0, sets 40BE := 20BAh, calls load_far_pointers_from_c3c2_57ec(byte - 20h), clears word 5308, and when 5468 is 0 toggle_flag_5466_to_546a(3). What handler 20BA is, not read.
f000:9fbe acia_send_0b_then_queue_if_flag: when 73A6 bit 8 is set and the entry 73B4[2 x byte 7604] has bit 15 set after NOT (so bit 15 clear in the table): acia_send_byte(0Bh); then acia_queue_byte_if_allowed(byte arg).
f000:1dca write_label_and_number_at_row: write_text_at_row_column_far(text [BP+8], row [BP+4], column [BP+6]), then write_number_at_row_column(number [BP+C], row same, column [BP+A], 4, 1) - a label followed by a number on one row. Meaning of the 4 and 1 (digits / flags) not read.
c000:3204 write_message_copy_on_row: copy_far_string_by_number(message [BP+4]) into a 3Ch-byte local buffer, then write_text_on_row_centred_if_col_0 with first argument 7530h (30000) and the buffer plus the three bytes [BP+6], [BP+8], [BP+A]. 30000 matches the message-number rule (30000 or more = pointer), so the buffer is passed as text: GUESS, NOT VALIDATED until the argument order of F000:856E is checked for this call.
c000:323b write_text_then_message_on_row: write_text_on_row_centred_if_col_0(text [BP+8], row [BP+4], [BP+6], 1, 0), then write_message_copy_on_row with the same row and [BP+A].
c000:3a3e choose_39ce_or_3914_by_flag: if byte [BP+6] is 0: FUN_c000_3914([BP+C], [BP+8], [BP+A]); else FUN_c000_39ce([BP+C]). Neither callee read yet.
C000:3204 checked: Read 10 December 2026, checked against F000:856E: copy_far_string_by_number(message [BP+4]) into a 3Ch-byte local buffer, then write_text_on_row_centred_if_col_0(number 7530h = 30000, row [BP+6], column [BP+8], mode [BP+A], pointer = buffer). 30000 tells F000:856E (CMP [BP+6],7530h) to take the text from the pointer argument [BP+E], which is the buffer - validated by reading the call. Column 0 centres. Returns 0.
C000:1226 number_entry_add_decimal_point: Read 10 December 2026: when byte 787F is 0Ah and flag 7885 is 0 (no point typed yet): init_once_78c8; then, if count 7884 is not above limit 7880, appends to the text buffer at 7886: a '0' first when the buffer is empty, then '.'; sets 7885 := 1 and calls FUN_c000_1114(7, 0). So 7886 is a number being typed, 7884 its length, 7880 the maximum, 7885 'decimal point already typed'. That 787F = 0Ah means a numeric entry field is a GUESS, NOT VALIDATED.
C000:1114 draw_number_entry_right_aligned: Read 10 December 2026 (row = byte [BP+4], attribute word [BP+6]): fill_cells_offset_7836(space OR attribute, row, column 5, 9 cells) blanks the field, then for each of the 7884 typed characters in 7886 stores (character OR attribute) with store_word_row_table_offset_7836 at column 0Dh - 7884 + i, plus 1 when 787F is 0Ah. So the typed number is drawn right-aligned, ending at column 0Dh (or 0Eh), inside a 9-cell field from column 5. Rest after the loop not read.
Read 10 December 2026: byte 787F is the number base, 0Ah (10) or 10h (16). FUN_c000_21C0 at C000:2369 toggles it: 0Ah -> 10h (and calls C000:18EE), anything else -> 0Ah. The decimal point (number_entry_add_decimal_point) is only accepted in base 10, and the field shifts one column in base 10. So the C000 number entry is a number typed in decimal or hexadecimal - a built-in calculator is a GUESS, NOT VALIDATED (fits the 9-cell right-aligned field, the decimal point and long_divide_in_place, but no message text read yet).
Read 10 December 2026: segment C000 holds the set-up menu texts in several languages (German at C000:3C4A on: Tastenklick, Warnsignal, Sendegeschwindigkeit ...) and the menu titles TASCHEN-RECHNER (C000:49C5, German 'pocket calculator') and CALCU-LATRICE (C000:596C, French). So the ROM has a built-in calculator page; that the number entry at 7884-7886 with base 787F (10/16) is that calculator is now strongly supported but the link from the title to FUN_c000_21C0 is not traced yet - still GUESS, NOT VALIDATED.
Read 10 December 2026: FUN_c000_24A4 is the key loop of the number entry: draws cells, 7883 := 4, C000:1666, then repeatedly takes a key with call_handler_73aa (F000:A282) and passes it to FUN_c000_21C0 (which toggles the base 787F among others) until that returns 0. Its only caller is soft_keys_of_label_set_6 at E000:8938, the soft-key set installed by TERMINAL soft key 6. So the number entry is a tool started from a soft key; that this soft key is the one labelled TASCHEN-RECHNER / calculator is still not traced (the label text 06CA... not read).
Read 10 December 2026, soft_keys_of_label_set_6 key 6 (E000:88B8): installs soft-key labels messages 06CA-06D1 into 4050-405E, F000:9BE6(2), F000:A206(0Bh,1), blanks the status row from position 0Dh, writes message 06D4 at column 1Ah, picks 84h or 50h columns by 46E9, then (E000:8938) runs number_entry_key_loop. So the number entry is started by key 6 of soft-key set 6, with its own 8 soft-key labels 06CA-06D1 and status text 06D4. Reading message 06D4 / 06CA through get_message_text_by_number (F000:53F2) is the step that settles 'calculator'.
Read 10 December 2026, German texts in order at C000:49B5: 'sonder funktion', 'TASCHEN-RECHNER', 'KALENDER', 'be. res. beend.', then at C000:4A2C the line 'PF1: +  PF2: *  PF3: /  PF4: %'; the French block at C000:595E has the same order (fonct. locale, CALCU-LATRICE, CALEN-DRIER, ..., same PF line). The PF line is a calculator help line (the four PF keys are the operators), which fits the status message 06D4 written when key 6 starts number_entry_key_loop. That message 06D4 IS this line is still GUESS, NOT VALIDATED: the message number to string mapping goes through runtime tables [54DE]/[7263] not traced yet. Also seen: the ROM has a KALENDER (calendar) tool next to the calculator.
Read 10 December 2026, number_entry_handle_key structure: the key byte is searched for in a key list through the far pointer at 7838/783A (REPNE SCASB loop at C000:21FE); its position CX is the key's meaning. CX below the base 787F = a digit (C000:2248). CX 10h-28h jumps through the 25-entry table at CS:2414: 10h->223E, 11h->2236, 12h-15h->2250, 16h->2262, 17h-18h->227E, 19h->2286, 1Ah->22A4, 1Bh->22AA, 1Ch->22BE, 1Dh->22E6, 1Eh->2316, 1Fh->2334, 20h->2342, 21h->2366 (toggle base 10/16), 22h->23D6, 23h->2384, 24h->23EA, 25h-28h->23F0, 23F6, 23FC, 2402. Which physical key is at which position needs the key list at [7838] (set at run time, not traced). So the PF1-PF4 = + * / % link is not closed from the code yet.
SETTLED 10 December 2026: the C000 number entry IS a calculator. Key list pointer 7838/783A is set by init_text_writer_state from init_text_writer_from_settings_1c06 (E000:2004) to C3C2:52CE = ROM C000:8EEE, read there: positions 0-0Fh '0'-'9','a'-'f' (digits, up to the base 787F); 10h AFh, 11h A7h, 12h '+', 13h '-', 14h '*', 15h '/', 16h '%', 17h '=', 18h EDh, 19h A6h, 1Ah '.', 1Bh A1h, 1Ch A9h, 1Dh 7Fh (delete), 1Eh A3h, 1Fh A2h, 20h A4h, 21h A5h (toggles base 10/16), 22h A0h, 23h A8h, 24h B7h, 25h B1h, 26h B3h, 27h B5h, 28h ABh. Handlers: + - * / share C000:2250, % C000:2262, = and EDh C000:227E, '.' C000:22A4. The key codes 80h and up are the terminal's own function-key codes (which physical key sends each is not mapped here). The functions init_text_writer_state / init_text_writer_from_settings_1c06 are therefore misnamed: they set up the calculator state.
E000:1FE0 calculator_init_from_settings_1c06: Read again 10 December 2026: reads settings 1C06 and 1C07 into bytes 5455/5456 and calls calculator_init_state(key list C3C2:52CE = C000:8EEE, 0, pointer 5455, pointer 5456). So settings 1C06/1C07 are calculator settings (which ones - for example the saved base or decimal places - not read). Renamed from init_text_writer_from_settings_1c06, which was wrong.
e000:8aaa set_row_count_24_plus_4731: 5493 = 544D = 5492 := setting byte 4731 + 18h (24). When the result is exactly 24, rows_and_7c00_between_6d36_6d37(row 25, 1, 1) clears row 25. Then if 543E is above the new count, 543E is decremented (rest not read). So 5493 is the last text row: 24 plus 4731 extra rows.
e000:6eaf xon_xoff_in_set_up_state: when one of the set-up conditions on 470E / 471D / 4729 holds: byte argument 11h (XON) or 13h (XOFF) is compared with flag 5467 (rest not read). XON/XOFF by the 11h/13h values; the full effect not read.
f000:730a set_page_values_9e_aa: (page [BP+6], a [BP+8], b [BP+A]): stores a into 6D9E[page] and b into 6DAA[page]; when page is the current page 6DB7 also sets 6DB8 := a and 6DB9 := b (rest not read). These are the per-page copies switch_to_page saves; cursor column/row is still a GUESS.
e000:7dc8 send_character_by_range: byte below 20h: retry_send_byte_on_port_23eb(byte + 5Fh); 21h-7Eh: the same with the byte itself (20h itself falls to the A0h test and returns 0); A1h-FEh: E000:7FE4(byte); anything else returns 0. Returns 1 when the send worked. Control codes mapped up by 5Fh (to 5Fh-7Eh) - whether that is the printer's control-picture form is a GUESS.
c000:3bf2 duart_ring_put_then_more: put_byte_in_duart_send_ring(byte [BP+6], [BP+8]); when it returns 0 (not put) does more work with the two arguments (not read).
e000:7400 status_message_for_code_5448: byte 5448 = E8h: clears the status row from 0Dh and writes message 695h at column 1Eh. Otherwise (5448 AND 0Fh) - 1 picks through the table at CS:746A one of messages 464h, 465h, 466h, 468h, 467h, or none; the chosen message goes to the status row at column 1Eh. Then 5448 := 0. So 5448 is a pending status-message code shown once.
c000:069b apply_pending_window_77fd: when 77FD is set and 77FC is 0: set_window_6dba_6dbc(7809, 7807, 7808) and FUN_f000_c6b6(7805, 7806, 7804, 7803); then 77FD := 0. A pending window change applied once.
F000:9D1A acia_send_dc2_if_entry_flag: Read 10 December 2026 (n = byte arg): 73A8 := 52Ah; picks a mask from bits of 73A6: bit 1 or 2 with bit 5 or 6 -> 400h; bit 1 or 2 alone -> 800h; otherwise 1000h. When 73B4[2n] AND mask is nonzero: acia_send_byte(12h); then FUN_f000_9C7A(n). 12h is DC2 - what the ACIA side does with it, and what 73A6 / 73B4 hold, not read.
c000:18ee calculator_on_switch_to_hex: called by calculator_handle_key when the base goes from 10 to 16 (C000:2375). Works on the 32-bit value at 783C (the calculator's current value); first tests its sign (high word below 0 sets a negative flag). Rest not read - converting the value for hex display is a GUESS, NOT VALIDATED.
f000:c35c long_to_text_with_word_to_decimal: (32-bit value [BP+6]/[BP+8]): copies it to locals and calls word_to_decimal_text with width -4 into a local buffer (start of a long-to-text conversion; rest not read).
f000:9c7a acia_select_entry_7604: (n): when 73A6 bit 7 is set, 7604 := n; when n is FBh, 73A6 OR 1 (rest not read).
e000:71f0 show_character_table_if_4714: when setting byte 4714 is set: clears row 25 (rows_and_7c00_between_6d36_6d37(25,1,1)), then for rows 4-10h and four column groups at 0, 0Ch, 18h, 24h, stores 8 consecutive cell words with store_word_in_row_table_6d00(value, row, group + 1..8), the value counting up from 0. So it fills the screen with a table of every cell code (13 rows x 32 = 416 codes, 0-19Fh), which covers the glyph pages through cell bits 7-8 too. A character-set display page; the trigger 4714 not read.
f000:b144 step_field_76f5_and_redraw_marks: 76F5 += 8, 76F4 += 7, wrap both to 0 when 76F5 reaches 7933; draw_8_labels_from_list(76F6 + 2 x 76F5, 0); then reads a byte from the list at [76EC]+2 indexed by 76EF and, when it lies in 76F4..76F4+7, store_mark_2a_or_space(position, 1). Paging through a label list 8 at a time with an asterisk mark on the chosen one - GUESS from the 8-label step and the 2Ah mark.
F000:BAC0 field_insert_blank_underlined_cell: Read 10 December 2026 (start): calls insert_or_delete_characters with row 7607, column 7606, a count 7934 - 7606 (+1) and a flag that is 1 when 7934 = 50h (80), then when 7934 is 50h stores cell 420h (space with bit 10 = underline) at row 7607, column 7606 with store_word_in_row_table_6d00, then increments the byte at 1ACh + 61h x [7609] + ... (rest not read). So: insert one blank underlined cell in a field on row 7607 up to column 7934 - an editing field of the set-up / block mode screens is a GUESS.
f000:1cfb box_rows_3_to_21_title_row_11: clears rows 3-21 (rows_and_7c00_with_flag_1(3, 13h)), fills row 10 with 80 underlined blanks (fill_cells_wrapping(420h, row 0Ah, column 1, 50h)), then write_text_on_row(message 1Dh, row 0Bh, centred, mode 1). A screen layout with an underline above a centred title.
f000:1d29 box_rows_22_to_25_title_row_23: the same pattern lower down: clears rows 22-25, fills row 22 (16h) with 80 underlined blanks, writes message 1Bh centred on row 23 (17h), mode 1.
f000:2b1a confirm_then_software_restart: unless word B5 already holds 5AA6h, asks FUN_f000_1BD5(2Eh) (a yes/no question, GUESS); on yes: BB := 1, 77F6 := 0, B5 := 5AA6h, port_0180_set_mode(0), then CALLF F000:FF80 (the reset entry) - a confirmed software restart. 5AA6h in B5 is a marker that survives the restart (GUESS, NOT VALIDATED - B5 is in RAM).
f000:3d57 call_3f3a_row_25_attr_40: FUN_f000_3F3A(row 25, byte arg, 0, 40h): something on row 25 with attribute 40h (reverse).
e000:6dcb clear_status_and_pending_flags: blanks the status row from 0Dh; if 5464 set: 5464 := 0 and, unless 5469 is set, 40BE := 73E8h (on_cd_clear_54af_and_redraw_status), status_message_for_code_5448 and E000:5AA2; if 5469 set: 54AF := 0.
f000:bc58 move_mark_to_choice: store_mark_2a_or_space(old choice 760F, space); 760F := new choice; store_mark_2a_or_space(new, mark); then F000:BA38(byte at [76EA]). Moves the asterisk mark from the old choice to the new one in a choice list.
c000:11d6 calculator_add_digit: init_once_78c8; when the typed length 7884 is below the limit 7880 + 7885 (decimal point allowance): drops a lone leading '0' (length 1 and 7886 = '0'), converts the key with C000:10F8 and appends it at 7886[7884], length + 1 (rest not read). The calculator's digit entry, called from calculator_handle_key for positions below the base.
f000:4ff2 label_message_and_value_row: write_text_at_row_column_far(text [BP+4], row [BP+6], column 30h); copy_far_string_by_number(message [BP+8]) into a local buffer; writes that buffer at column 39h on the same row (rest not read). A label at column 48 and a value text at column 57.
f000:a7d2 status_row_mark_80_or_132: picks 49h when 6DB5 is 50h (80 columns), else 78h; if byte B2 is set, writes message (that value) at status position 6 and clears B2, else at position 5 (rest not read). Shows the column-mode indicator on the status row - which message 49h / 78h is, not read.
f000:3f3a fill_row_132_with_word: (row [BP+4], [BP+6], high byte [BP+8], low byte [BP+A]): F000:8368(row, [BP+6]), then for positions 1 to 84h (132) F000:C5C2(position, ([BP+8] shifted left 8) OR [BP+A]) - fills a whole 132-position row with one cell word (rest not read). call_3f3a_row_25_attr_40 uses it with row 25.
f000:b90a hex_digit_key_in_choice_5: when choice 760F is 5: accepts keys 0-9, A-F, a-f (others skipped) and passes them to F000:5C82, then works on the field at [76EA] (rest not read). A hexadecimal value field in a set-up page.
c000:06df mark_one_of_choices_5_to_7: clears the marks at positions 5, 6, 7 (store_mark_2a_or_space(n, 0)), then marks 5 if 77FF is set, else 6 if 7801, else 7 if 7800 (rest not read).
E000:9326 soft_key_cases_0_7_codes_4a_50: Read 10 December 2026: switch on byte arg 0-7 through CS:9380. One case calls enter_terminal_key_level; one sets 5480 := 0 and set_cursor_position_near(1, 1) (cursor home) then E000:36BC-style call with (32h, 4Ah); others push 4Bh, 4Dh, 4Ch or 50h to a shared call at E000:9376/9378; one, when 5445 is set and 46EC is 2 or more, calls E000:36BC(31h, 40h). Looks like a soft-key handler that sends or performs codes 4Ah-50h (case-to-value order not tabled yet).
f000:418a run_duart_loopback_test_and_record: unless 66C4 is set, first calls FUN_f000_4011([BP+4], [BP+C], [BP+E]); then duart_channel_loopback_test([BP+4], 0Ah, [BP+8], [BP+6]); when the test returns nonzero (fault) and the first call returned nonzero, fill_word_and_merge_record([BP+E], result, [BP+A]). Part of the start-up / service tests: runs one DUART channel loopback test and records a fault (record layout not read).
f000:bc8e redraw_label_page_76da_with_mark: (7609 below 8 -> page 0 else 1): FUN_f000_B49C(page flag), 76E8 := page + 14h, draw_8_labels_from_list(76DA, 0), store_mark_2a_or_space(760F, mark). Redraws the label page and the asterisk on the chosen entry.
e000:7ed6 send_escape_when_5453_changes: (code): returns at once when code equals byte 5453; otherwise 5453 := code, sends 1Bh (ESC) through E000:1F8A (returns 0 if that fails), then switches on the code (30h and others) to send the rest (rest not read). Sends an escape sequence only when a mode byte changes - the device (printer or host) not settled.
e000:65c6 key_code_to_value_with_modifier: (key code, modifier flag): CBh and above -> other paths; 90h -> A8h with modifier else 24h; also cases 9Fh, B8h, B9h (rest not read). Translates special key codes into character values depending on a modifier - which modifier (Shift?) is a GUESS.
f000:03d4 start_up_clear_port_300_and_save_top_words: OUT 300h := 0; clears 7728, 777C, 7727, 778A; 7936 := 8100h, 7940 := 7936h; saves the words at FFF6, FFFE, FFFC into locals and writes 0 to each (rest not read - a RAM or interrupt test at the top of the segment is a GUESS).
E000:470C csi_slash_final_at_or_a_state: Read 10 December 2026: a parser state (installed as a pointer, as csi_state_byte E000:467C refers to 470Ch). When the stored intermediate byte 528E is '/' (2Fh): 40BC := 2B4h, then final '@' calls choose_39ce_or_3914_by_flag(1, 0, 0, setting 470E) and final 'A' calls it with (0, 5498, 5499, 470E); other bytes: controls below 20h go to c0_control_dispatch, 80h-9Fh to c1_control_dispatch. So CSI ... / @ and CSI ... / A are two private sequences - what the C000:39CE / 3914 pair does (and so what these sequences mean) not read.
c000:39ce report_cursor_position_csi_slash_b: (port): reads two bytes with read_bytes_6d26_6d25 (6D26 and 6D25), then sends ESC [ a ; b / B on the port through duart_ring_put_then_more, the numbers written by C000:3860 (decimal digits, GUESS). So CSI / A asks the terminal, and it answers ESC [ a ; b / B. That 6D26/6D25 are cursor row/column is a GUESS (they are what read_bytes_6d26_6d25 returns, not traced).
c000:3914 report_cell_csi_slash: (port, row, column): reads the cell word at row/column (read_word_in_row_table_6d00) and the line size bits of the row (F000:6716), then sends ESC [ p1 ; p2 ; p3 ... with p1 = (cell bits 10-15) OR (line size bits shifted left 5), p2 = cell high byte AND 3 (glyph page bits 8-9), p3 = the character (low byte); the final byte not read yet. So CSI r;c / @ reads back the character, attribute and line size at a screen position.
c000:3a3e csi_slash_report_cell_or_cursor: dispatcher for csi_slash_final_at_or_a_state: flag 0 -> report_cell_csi_slash(port 470E, row, column); flag 1 -> report_cursor_position_csi_slash_b(port 470E).
C000:3860 send_decimal_number_on_port (decimal digits, validated). C000:3914 report_cell_csi_slash answer ends with / C (validated): ESC [ attr/linesize ; page ; char ... / C.
C000:39CE: Read 10 December 2026, validated: set_cursor_position (F000:7368) stores the row argument in 6D26 and uses it to index the row table (entry row-1) with the column argument to make the cell pointer 6D34, and stores the column in 6D25 (F000:7394). So 6D26 = cursor row and 6D25 = cursor column. CSI / A therefore makes the terminal answer ESC [ row ; column / B (decimal), sent on the port in setting 470E.
f000:5efa display_init_default_words: (start) sets the display defaults: 6DC2 := 0Fh, 6DCA := 8408h, words 68A8-68B0 := 8200h, 8100h, 8000h, 8800h, 8F00h, 6726 := 8750h, 6DB5 := 50h (80 columns), clears 6DD3/6DD4/6DD6/6DE2, 6DE4/6DF0/6DFE/6DF6 := 8301h, 6DF2 := 107h, 6DE6 := 10Fh, 6DE8/6DEC := 8750h (rest not read). The 8xxxh words look like display-list command words (top bit set) - their meaning is a GUESS, NOT VALIDATED.
c000:19c0 calculator_binary_operation: (a, b): loads the 32-bit values 783C[a] and 783C[b] with their flag bytes 7870[a] and 7870[b] (rest not read). So 783C is an array of 32-bit calculator registers with a flag byte each at 7870 - the operation done on them not read.
f000:5cfe set_page_row_table_and_build: (page [BP+6], row table pointer [BP+8], ... flag [BP+E]): saves the old 6D02[page] and stores the new row table pointer there; the flag 1 path depends on byte B9 = C4h (rest not read). Sets up the row table of a screen page.
f000:2051 ram_test_address_and_inverted_patterns: (three word args passed to all four): fill_words_with_own_offset, ram_test_check_address_pattern, fill_words_with_inverted_offset, ram_test_check_inverted_pattern - one RAM area tested with its own address pattern and then its inverse.
f000:1cc7 wait_any_key_with_optional_prompt: (flag [BP+6]): when the flag is set writes message 23h centred on row 25 (write_text_centred_row_25); drain_input_73aa; then loops on call_handler_73aa until a key comes; when the flag is set clears row 25 again. A 'press any key' wait - message 23h text not read.
c000:2192 calculator_finish_then_set_mode_7883: finish_number_entry; with arg 0 calls FUN_c000_20AA([BP+6], [BP+8]), else FUN_c000_2128; then 7883 := [BP+A] and FUN_c000_15AE (callees not read).
e000:5960 limit_column_543f_to_line_length: x := get_84h_or_50h_by_flag_46e9 (132 or 80), halved when the current row 543E has line size bit 0 (double width); when 543F is above x - 1... (the compare against x+1 at E000:598E) 543F := x; then uses 543F and 543E (rest not read). Keeps the column 543F within the line length of the current row.
c000:15ae calculator_show_operator: draws the pending operator 7883 as a character at row 2, column 7 (store_word_row_table_offset_7836): 0 '+', 1 '-', 2 '*', 3 '/', 4 '=' (read from C000:15D2 and C000:162E-1640); then C000:129A(2) and more (rest not read). So 7883 is the pending calculator operator, 0-4 = + - * / =.
c000:20aa calculator_apply_pending_operator: switch on the pending operator 7883 (0-4): each case calls calculator_binary_operation(register arg, 1, 0, case value) - applies + - * / to the calculator registers (rest of each case not read).
c000:2128 calculator_percent_or_finish: when operator 7883 is 3 ('/'): C000:1DF0(0, 1, 0) and flag 7870 += 2; otherwise (not 4 '='): flag 7870 -= 2, C000:1B58(0, 1, 0), then cases on 7883 = 0 / 1 (rest not read). Called by calculator_finish_then_set_mode_7883 for the non-zero argument - the percent path is a GUESS.
c000:1df0 calculator_divide: (a, b, ...): loads registers 783C[a], 783C[b] with flag bytes 7870[a], 7870[b], handles signs, and calls long_signed_divide_32 (4 times) and long_signed_remainder_32 - the calculator's divide; reset_entry_783c_7870 and FUN_c000_16DE at the end.
c000:1b58 calculator_multiply: (a, b, ...): same register loading and sign handling; calls long_multiply twice plus long_signed_divide_32 / long_signed_remainder_32 for scaling - the calculator's multiply.
c000:19c0 calculator_add_subtract: (a, b, ...): renamed from calculator_binary_operation: loads two registers with their flag bytes and uses long_signed_divide_32 only for scaling (no multiply or remainder) - the add/subtract path. That flag byte 7870[n] is the number of decimal places of register n is a GUESS, NOT VALIDATED (fits the scaling divides and calculator_percent_or_finish adding 2).
C000:16DE calculator_normalise_register: base 10 only; zero -> 7870[n]=80h; negative -> negate (first 40 instructions).
e000:7566 clamp_column_543f_and_set_cursor: read whole: x = 132 or 80 (get_84h_or_50h_by_flag_46e9); column 543F := x when 543F is above x; on a double-width row (row 543E line size bit 0) 543F := x/2 when above it; then set_cursor_position(543E, 543F) and clear_546d_and_set_40c8. So 543E/543F are the row/column the cursor is about to be placed at.
f000:1bd5 key_choice_menu_8_labels: draws 8 soft-key labels (label 21h, 20h, then 6Bh for keys 2-7) with draw_8_labels_from_list, sets rows flag, writes message [BP+4] centred on row 25, then reads a key function code with read_key_function_codes and acts on codes 0-1 (rest not read). A soft-key choice prompt.
f000:2fd4 dma_self_test_repeat_loop: loops: count += 1; result := dma_self_test; byte EC := 1; on a failure fill_word_and_merge_record(EC, result, count) and, when C3 is 0, writes text 28h at row 11h column 1 and FUN_f000_248F(EC, 11h, count); loops until C6 is set, or C9 clear and C5 set; finally C9 := 0. Repeats the DMA self test and shows failures with a run counter. Meaning of C3/C5/C6/C9 not traced.
c000:0757 popup_window_state_init: (page [BP+4], a [BP+6], b [BP+8]): 7809 := page, 780A := a, 780B := b; sets 7803-7806, 780C, 77FE to 1 and 77FF-7802 to 0; read_table_6d9e_6daa(page, 7807, 7808) saves that page's two per-page bytes; then uses 780D-780F with set_window_6dba_6dbc / set_6dcc_67c2_6cc6 / FUN_f000_C6B6 (rest not read). Sets up the state of a pop-up window over a page (the 77FD-780F block) - what each flag means not traced.
c000:0d92 place_box_within_screen: reads the box origin bytes at far pointers 782E and 7832 into 7836 (row) and 7837 (column), each at least 1; when [BP+4] - 8 is above the row, row := [BP+4] - 9; when [BP+6] - 0Fh is above the column, column := [BP+6] - 10h; then draws with draw_box_16_rows (rest not read). Keeps a 16-row box placed inside the screen.
C000:3403 print_screen_rows_1_24_as_text: rows 1-24 x 80 columns, non-printables to space, CR after each row, LF if 78FE; guarded by 78FD; sent via C000:33DC.
C000:3403: dump only sent when 78FD=1, on serial send ring 0 (78FD-1); 78FD>=2 drops bytes. Physical port of ring 0 not validated.
f000:75b6 rebuild_display_words_when_725e: only when 725E is set (then cleared): x = (6D39 - 6DB9 + 1) wrapped into 0..6DB5-1 (6DB5 = 80 per display_init_default_words), 6DE8 and 6DEC := x OR 8700h; 68C8 := 6DE4, 68CC := 6DEC; then by row count 6DB6 (18h or 19h) and 6DBF picks word 33h or 35h and points 6932 or 6936 at 68AA, then build_pointer_pairs / store_pair_* and port_0280_queue_word (rest not read). Rebuilds the display command words after a change; the meaning of the 87xxh word is a GUESS, NOT VALIDATED.
e000:76cc handle_status_record_from_port_0180: (far, record pointer [BP+6]): saves and clears 54B4 and 546E; first byte FFh -> 5461 := 1 and returns 1; otherwise 5461 := 0 and, when 5461 was set before, switches on (first byte - 1) = 0..6 through the table at CS:777A (case 0: 5460 := 1, 545E := 1, 544A := byte; others not read). Uses port_0180_query_when_545b / port_0180_mode_query. What the record is, NOT VALIDATED.
f000:8eda duart_reset_link_and_send_p: (.., a [BP+6], b [BP+8], c [BP+A], flag [BP+C]): with flag set, drains ring 792A with FUN_f000_9046 until empty, clears 7374, 7375, 792F and sends 50h ('P') with duart_send_byte_wait; with flag clear zeroes *a, *b, *c and reads ring 792A (rest not read). Name from the first half only.
E000:6721 function_key_to_answer_string: key codes 83h-8Fh (table CS:67BD) and 99h/9Ah/9Bh/B6h/D2h... -> send_answer_string_by_number(20h-34h, 44h-47h, 4Ah); one case print_screen. Per-key mapping not tabulated.
E000:6721 table: Table at CS:67BD (13 entries, key 83h + n) lined up against the PUSH addresses: 83h->string 22h, 84h->23h, 85h->24h, 86h->no string (67FF, the default path), 87h->26h, 88h->27h, 89h->28h, 8Ah->29h, 8Bh->2Ah, 8Ch->2Bh, 8Dh->2Ch, 8Eh->21h, 8Fh->2Dh. From the compares: 99h->4Ah, 9Ah->print_screen, 9Bh->47h, B6h->20h, D2h->30h. Strings 25h, 2Eh, 2Fh, 31h-34h, 44h-46h are reached from compares not lined up yet. Which physical key gives each code: still open (keyboard table).
E000:6721 COMPLETE: Complete map, read 10 December 2026 from the jump table at CS:67BD and the compare chain at E000:67D7-6844. Key code -> answer string: 83h->22h, 84h->23h, 85h->24h, 87h->26h, 88h->27h, 89h->28h, 8Ah->29h, 8Bh->2Ah, 8Ch->2Bh, 8Dh->2Ch, 8Eh->21h, 8Fh->2Dh, 99h->4Ah, 9Bh->47h, B6h->20h, BBh->44h, D0h->2Eh, D1h->2Fh, D2h->30h, D3h->31h, D4h->32h, D5h->33h, D6h->34h, DCh->25h, EEh->45h, EFh->46h. 9Ah->print_screen. 86h and every other code -> FUN_e000_6BB5(code) then FUN_e000_6C1F. Which physical key gives each code: not validated.
e000:6bb5 key_special_esc_break_actions: read whole: (key code): 1Bh -> send_byte_to_host(ESC); BAh -> key_ba_toggle_flag_5467; DEh -> send_break_for_time(E9h); DFh -> send_break_with_output_line(DACh); C6h -> only when 46EC is below 2: saves output pointer 40BE into 40C0, 5308 := 1, 40BE := 20BA (printable_via_20ba_store) and, when 5468 is 0, toggle_flag_5466_to_546a(3). DEh/DFh are the two BREAK keys (short break and long break with the line held), name from the callees.
e000:6c1f key_codes_b0_ed_to_host: (key code): codes B0h-EDh through the jump table at CS:6CCD. Seen cases: send CR (0Dh) and, when 46EF is non-zero (new-line setting, GUESS), also LF (0Ah); send answer string number (0Fh, 11h, 13h, 15h, 16h ... minus 1 when 46F9 = 1); send byte 8Fh. Per-code map not built yet.
E000:6C1F MAP: Full map read 10 December 2026 from the table at CS:6CCD (62 entries, code B0h + n) and its cases. s = 1 when byte 46F9 = 1, else 0. B0h -> bytes 9Bh 5Ah (8-bit CSI then Z: CSI Z, back tab); B1h and C1h -> answer string 11h - s; B2h -> 09h (TAB); B3h and C3h -> string 15h - s; B4h -> string 16h; B5h and C5h -> string 13h - s; B7h and C7h -> string 0Fh - s; BCh-BFh -> strings 19h-1Ch; DDh -> CR (0Dh), plus LF (0Ah) when 46EF is non-zero; E0h-E9h -> byte 8Fh (8-bit SS3) then 70h-79h (p-y), the VT100 application-keypad codes for 0-9; EAh -> string 1Eh; EBh -> string 1Fh; ECh -> string 1Dh; EDh -> CR the same way as DDh when 46FA is 0, else string 18h. All other codes in B0h-EDh do nothing. That E0h-E9h are the numeric keypad digits follows from the SS3 p-y bytes (VT100 standard); the physical keys are NOT VALIDATED.
e000:6d4b key_backspace_or_back_tab_by_46f4: setting 46F4 = 0 -> sends BS (08h) to the host; 46F4 = 1 -> sends 9Bh 5Ah (8-bit CSI Z, back tab); otherwise (local back tab): column 543F = 1 -> answer string 14h; else looks for a tab stop left of the column with find_set_flag_in_7614(0, column) (rest not read). So one key whose meaning is chosen by set-up byte 46F4.
e000:783a printer_send_start_strings: only when 5452 is 0: send_rom_string_to_output_port(1), then string 1Dh when 46FC is 0 or string 1Eh + 46F8 otherwise, then string 1Ch (rest not read); returns 0 when a send fails. Sends the set-up strings to the output (printer, GUESS) port before a print.
f000:7a46 set_7920_and_refresh_display_words: (a): 7920 := a; when 725E is set: 7928 := 6DE0, 7922 := 6DDE, 725E := 0, then set_6dfa_6e02_from_7928, FUN_f000_76D2 and port_0280_queue_word(7266, 0); otherwise only set_6dfa_6e02_from_7928 and FUN_f000_76D2.
f000:3ace test_screen_fill_rows_4_to_16: F000:099A(7Fh), F000:7152(0,0); picks a fill word 15Fh when (byte ES:[0Ah] of segment 7958) AND 0Ch = 4, else 7Fh; for rows 4 to 10h calls F000:68C4 twice per row (columns 5 and 35h, width 18h) with that word and with it OR 0800h (an attribute bit), then F000:1A5F(0). A test pattern screen (two blocks of the same character, the second with an attribute) - which test, NOT VALIDATED.
f000:4e22 write_test_result_line: (row, text [BP+6], flag [BP+8], flag2 [BP+A], number [BP+C]): writes text at row, column 1; with the flag writes message 46h at column 0Dh (flag2 path not read); when C3 is set writes message 24h at column 20h; then write_number_at_row_column(row, 25h, number, 4 digits, 1) (rest not read). One line of a test result list.
c000:1666 calculator_highlight_rows: uses the calculator box origin 7836 (row) / 7837 (column): set_attribute_bits_on_screen_cells(40h, row+6, column+4, 0Bh), then the same for rows +8 and +7 (rest not read; calls calculator_show_operator). Puts attribute 40h (reverse, bit 14 of the cell is 4000h - 40h in the high byte) on 11 cells of three calculator rows.
f000:0cec duart_init_ports_and_state: F000:0742(0) and F000:0742(1) (per channel), then 773D, 773E, 772D := 1, 7739-773B := 33h, 773C := FFh; writes 33h to the DUART interrupt mask (port 05); when 778B is set: 7738 := 0, OPCR (port 0D) := 0, reset output bits (port 0F) := FFh, 778B := 0, 77F9 := 0; then set output bit 3 (port 0E := 08h), 7738 := 4, OPCR := 04h, ACR (port 04) := 70h (rest not read). Start-up set-up of the 2681 serial chip.
f000:7492 move_cursor_if_changed_with_step_hook: (a, b, c): when a, b, c differ from 6DD7, 6DD8, 6DD2 (or word 6DE2 is 0 and 6DDC set): 6DE2 += 1 (or += 6DD9), calls the far hook `[5512](6DE2)`, then set_6dd7_6dd8_6dd2_6dda(a, b, c) (rest not read). The far pointer 5512 is set at run time - target not traced.
C000:0E60 box_move_up_one_row: row 7836 > 1 -> decrement and redraw.
c000:0fae box_move_left_one_column: when the box column 7837 is above 1, decrements it and redraws (two_page_area_with_7, draw_box_16_rows); at column 1 does nothing.
c000:104c box_move_right_one_column: when column 7837 + 10h is below the line length 7882, increments 7837 and redraws; else does nothing.
C000:0F00 box_move_down_one_row: row 7836+9 < 7881 -> increment and redraw. 7881 rows / 7882 columns limit.
f000:10d4 choose_port_0280_word_set_by_mode: saves 7777-777A; 7779 := (7779 AND 3Fh) OR byte BC; with arg [BP+8] set picks the word set 77C0/77C2/77C4 = 6F14h/1A6Ah/146Fh or 6E14h/1A6Ah/146Eh (by AL AND 40h), clears bit 7 of 7779; otherwise, by byte BC = 40h, picks B722h/2CB0h/B722h... (rest not read); later port_0280_write_start and delay_far. Three-word parameter sets for the port 0280 device (the display controller, GUESS) chosen by mode byte BC - meaning of the words NOT VALIDATED.
f000:a05a acia_entry_check_bits_73b4: (n): far pointer FCA3:(116Eh + 3 * entry 73A3); when 73A6 bit 0 is set and entry 73B4[7604] has bit 2000h, skips; otherwise tests the word at that far pointer against 73B4[n] (rest not read). Checks a status bit of the ACIA device table entry n.
f000:76d2 build_display_list_for_rows: x = (6D39 - 6DB9) wrapped into 0..6DB5-1 (like rebuild_display_words_when_725e), 6DE8/6DEC := x OR 8700h; 7266 := 6DF0, 7268 := 68A8, 726A := 6DE4; then uses 6DD2, 7924, 7926 with build_pointer_pairs / store_pair_6e06_6f00 / store_pair_6ffc_7012 (rest not read). Builds the list of pointer words the display reads row by row - GUESS from the callee names.
e000:74e0 apply_columns_80_or_132: 544B := 50h (80), or 84h (132) when 46E9 = 1; port_0180_mode_query(0); F000:8368(19h, width); unpack_entry_group_0_or_5(0 for 132 columns, 1 for 80); set_7262_from_46f8_46fc; port_0180_query_when_545b; set_word_40c8_238e_or_22a0 (rest not read). Applies the 80/132-column setting 46E9.
e000:63ac key_code_dispatch_ctrl_and_special: (key code): 32h, 38h, 39h, 51h, 53h, 86h have their own cases (86h -> key_86_back_to_terminal_key_level; 51h/53h push answer string 11h/13h ...); codes 40h-5Fh send (code - byte 5449) to the host with send_byte_to_host - so with 5449 = 40h they become control codes 00h-1Fh (GUESS for the value of 5449); other cases go to function_key_to_answer_string and xon_xoff_in_set_up_state (rest not read).
E000:4510 run_pending_flag_actions: 5460 -> setup group, 5462 -> input lines (if 470E), 5463 -> line entry + 5445, 54B2 -> push/program key level by 40C2.
f000:28ca show_message_for_status_code: (code): 81h -> message 42h, 82h -> 91h, 84h -> 92h, 88h -> 93h, 90h -> 98h, C0h -> 97h, any other code -> no message; then writes the message (write_text_at_row_column_far, fill_cells_wrapping, set_acia_rts_bit_73a6 appear later, not read). Bit 7 plus one other bit picks one of six messages - which device gives these codes and the message texts NOT VALIDATED.
e000:7e1f printer_output_character: (character [BP+4], a [BP+6], b [BP+8]): printer_send_start_strings(b) (fails -> returns 0); send_escape_when_5453_changes(a); character 20h and up (some range, compare not read in full) gets 5Fh added and, when 5478 is 0, a 0Eh (SO, shift out) is sent first with retry_send_byte_on_port_23eb and 5478 := 1, 5479 := 0 (rest not read). Sends one screen character to the printer port with the needed charset switching - name GUESS from the SO byte and callees.
f000:b082 setup_field_add_to_value: (delta): value := delta + 76F4, stored at (word [76EC]+2)[76EF]; draw_8_labels_from_list(76DA, 0); fill_cells_wrapping(row 760A + 3, column 32h, width 10h, 4000h attribute); set_6dc0_and_6dc6(1, 40h); then writes text (write_text_on_row_centred_if_col_0) (rest not read). Changes the value of the current set-up field and redraws it highlighted.
e000:7fe4 printer_translate_char_a1_to_fc: (character): codes A1h-FCh go through the jump table at CS:8125 (5Ch entries) and pick a replacement byte (seen 21h, 59h, 4Fh, 63h, 53h ...) and sometimes send an extra byte first with retry_send_byte_on_port_23eb or a ROM string with send_rom_string_to_output_port; other codes keep FFh (no replacement). Translates the supplemental (8-bit) characters into what the printer can print - per-code table not built.
f000:ad46 setup_redraw_field_values: from the field block at word [76EC] (+2 current values, +4 another copy): for each field, set_6dc0_and_6dc6(1, n), compares the two copies at index 76EF and writes the value with write_text_on_row_centred_if_col_0 at row 11h, column 31h (rest not read). Redraws the values of the current set-up page.
F000:AB84 menu_run_with_key_handlers_769c: handler table 769C-76AE (default 03A6h; 19CAh, 0A36h, 09B5h, 0990h, 0982h set), then read_key_for_menu loop.
e000:8a40 run_menu_with_record_46dc: (a, flag): wait_until_5491_zero_if_46f3_above_1; fills the menu record 46DC = a, 46DE = 46E6, 46E0 = 1B7B, 46E2 = flag, 46E3 = 4028h; release_77fe_and_725f; saves get_byte_6dc7; result := menu_run_with_key_handlers_769c(46DC, 1); FUN_e000_39CE(0); restores with set_6dc0_and_6dc6(1, saved); apply_pending_window_77fd; returns the menu result. Read whole.
f000:ba38 show_message_26_with_hex_on_row_25: when 760F is 4 clears rows 1-19h (rows_and_7c00_between_6d36_6d37); set_6dc0_and_6dc6(0, 0); writes message 26h at row 19h column 0Bh; restores the attribute; then formats numbers with word_to_hex_text into a local buffer and stores them on the row (rest not read).
F000:1B0F test_screen_reset_to_80x25_page_0: F000:8368(19h,50h), build_line_table_6e06(1), switch_to_page(0).
f000:b96e entry_field_type_character: (character): with 7608 = 1 sets attribute 4 first; characters 20h-7Eh: when 7608 = 1 stores map_fd_fe_to_word(character) in the cell at row 7606 / column 7607 (store_word_in_row_table_6d00), otherwise store_character_in_cell; then entry_field_cursor_right (rest not read). Typing a printable character into an entry field.
e000:5b72 margin_bell_and_line_end_check: x = 132 or 80, halved on a double-width row; when 5481 is 2 skips; when setting 46EB is set and 5472 is 0 and the column 543F equals x - 8 and 5471 is 0: call_handler_73ac_16_when_4708 (sound, GUESS: the margin bell 8 columns before the line end), then 5471 := 5472 := 0... (rest not read). Setting 46EB = margin bell on/off is a GUESS, NOT VALIDATED.
f000:3172 test_menu_screen_and_key: draws the framed screen (write_title_on_rows_1_2, box_rows_3_to_21_title_row_11, box_rows_22_to_25_title_row_23), soft-key labels with draw_8_labels_from_list and reads a key with read_key_function_codes (order and cases not read).
e000:1c26 terminal_loop_housekeeping: x := get_word_73a6 (key/ACIA flags word); margin_bell_and_line_end_check; when 54AF is clear: 5464 set -> status_row_message_645_and_set_54af, else when 470E = 5483 and 5486 = 5445 -> limit_column_543f_to_line_length; setting 4728 = 2 -> channel_b_hardware_flow_from_input; 545D set -> call_handler_73ac_2d_or_2e and clear it; flags x AND 6 -> call_handler_73ac(3) ... send_acia_byte_2_or_3_by_key_flags. Periodic work of the terminal main loop (GUESS that it is called each pass of the main loop).
f000:ae54 setup_build_field_handler_list_76f6: 76F4 := 0; for 7 slots: when the slot is within 76EE copies 76B2[slot] to 76F6[...] and puts 0D72h (a handler offset) in a local list, else stores 0 and the default handler 03A6h (rest not read). Builds the per-field handler list of the current set-up page.
E000:25DC apply_keyboard_mode_470c: 470C 0 push level, 1 terminal level, 2 table 9 + 84C5.
f000:3b47 draw_frame_rows_cols: (top row, left column, bottom row, right column): fill_cells_01e6 on the top and bottom rows and store_word_down_rows_01e7 down the left and right columns, then the corners with store_word_in_row_table_6d00 (rest not read). Draws a rectangular frame with line-drawing cells (01E6h, 01E7h - the glyph numbers are a GUESS for horizontal / vertical line).
e000:7ce6 printer_send_char_counting_spaces: (character, flag, b): on the first character (5452 = 0) sends ROM string 0 to the output port, then b, sets 5479 and 5452; a space with flag 0 only counts up 5454 (saved spaces) and returns 1; any other character first sends send_escape_when_5453_changes and send_5454_spaces_to_output_port, then the character (rest not read). Trailing spaces on a printed line are held back and only sent when a real character follows.
f000:3244 test_main_menu: when word C7 is 4312h calls FUN_f000_229C and sets C5 := 1; otherwise draws the frame screen with title 4Bh, the 8 soft-key labels 25h, 9Bh, 9Ch, 0Eh, 9Dh, 0Fh, 10h, 55h and reads a key with read_key_function_codes; keys 0-7 go through the jump table at CS:18C3 (rest not read). A menu screen of the power-up test part (GUESS from its callers being test routines - not checked).
f000:8368 set_screen_rows_and_columns: (rows [BP+6], columns [BP+8]): columns 84h (132) -> wide := 1; 6DB5 := 84h when wide else 50h (80); 6DB6 := rows; 6DBF := 1 when columns is 1 (a third mode) else 0; then choose_port_0280_word_set_by_mode(rows, wide, ...) and the set-up calls set_line_end_column_6d38, build_line_table_6e06, set_port0180_channel_and_7265 ... (rest not read). Sets the screen size (rows and 80/132 columns) and reprograms the display for it. Called as (19h, 50h) for 25 x 80.
e000:56ce switch_columns_80_132_esc: (wide): 544B := 84h (132) or 50h (80); clears rows 1 to 5492 (rows_and_7c00_between_6d36_6d37); 544C := 1, 544D := 5492; when the new width differs from the old (get_84h_or_50h_by_flag_46e9): set_cursor_position_near(1, 1); 46E9 := wide; FUN_e000_39CE(1); clear_546d_and_set_40c8 ... (rest not read). Changes between 80 and 132 columns, clearing the screen and homing the cursor - the escape sequence that calls it not traced (DECCOLM-like, GUESS).
f000:4011 duart_output_input_loopback_test: uses a local list of codes 0, 1, 6, 7, 8, 9, 0Eh, 0Fh; for n from 7 down splits n into bits (n AND 4, n AND 2, n AND 1), sets those as DUART outputs (duart_set_output_bits_by_channel), waits (busy_wait_delay_count) and reads the inputs back (duart_read_input_lines), writing results on screen (rest not read). A test of the serial chip's modem output and input lines (needs a loop-back plug, GUESS).
e000:59ac draw_status_row_line_state: when setting 470E is non-zero: 5445 := finish_run_return_782a, then writes into the status-row buffer 7024 (store_cell_in_7024): position 2 'B', 3 ':', 4 and 5 spaces, 8 cell 01D7h, 9 cell 01D8h when 5445 is 0 else 01DAh (rest not read). Draws a 'B:' field with two state glyphs on the status row - what B stands for (channel B line state, GUESS) NOT VALIDATED.
f000:9046 dma_ring_read_byte: (flag [BP+6], out pointer [BP+8]): with flag clear goes straight to the end; when 72EA is 0 and 72F0 is 0 reads the current DMA destination (read_dma_destination_low(1)) into 7314 and compares with the read pointer 7316 - equal means empty, returns 0; otherwise copies byte [7316] to *out, 7316 += 1 with interrupts off (save_flags_and_disable_interrupts / restore_flags), wraps at 7318 ... (rest not read). Takes one received byte from the ring that the DMA channel fills.
e000:7ae6 print_one_cell: (row, column): reads the cell (read_cell_plain_character); when setting 46FC is set and 472F is 1 or 2 re-reads it mapped (read_cell_character_mapped) and uses that; then sends it through the printer helpers (printer_send_start_strings, send_escape_when_5453_changes, printer_send_char_counting_spaces, printer_output_character, send_character_by_range, send_5454_spaces_to_output_port) (rest not read). Prints one screen cell.
e000:39ce reapply_display_settings: (flag): switch_to_page_5444_or_status_message_64b; with flag 1: port_0180_mode_query(0) when 545B is clear, then apply_columns_80_or_132; build_line_table_off unless the key handler 40C2 is 9392h or 544A is 7; build_line_table_6e06(5476); set_word_6ffc_8307_or_8302(5476 set and 472E set); then set_word_7024_c000_or_8200, apply_setting_4704_port_0180 and others (rest not read). Re-applies the display set-up after a change; called with 1 from switch_columns_80_132_esc.
c000:129a calculator_format_register_to_text: (register n): 7884 := 0, 78C9 := 0; loads 783C[n] and flag 7870[n]; zero gives the text '0' in 78A8; otherwise repeatedly divides by the base with long_signed_divide_32 / long_signed_remainder_32 and turns each remainder into a digit with hex_nibble_to_ascii, building the text in 78A8 and copying it reversed to 7886 (rest not read). Turns a calculator register into its digit text for display.
f000:49ff serial_test_menu_9600: clears rows 1-19h, writes message 53h on row 2; draws 8 soft-key labels (25h, 6Bh, 9Eh, A0h, 57h, 58h, 6Bh, 16h) and reads keys; calls set_channel_to_fixed_9600_8n, FUN_f000_4885, drain_input_73aa and store_mark_2a_or_space (marks a choice with '*') (order not read). A test screen for a serial channel at a fixed 9600 baud, 8 bits, no parity - which test, NOT VALIDATED.
f000:451c test_settings_page_from_0080: clears rows from 15h, writes message 59h on row 3, draws the lower box; when word 0080 is not 5AA6h runs start_up_tests_message_0_on_fault; copies the 8 bytes 015C-0163 into 66FE-6705 (zeroing 015C first when 0080 is not 5AA6h); copy_rom_tables_fca3_0e8e_0e96; then a soft-key menu (key_choice_menu_8_labels, copy_defaults_into_0080_block) (rest not read). A page that edits a block of 8 saved bytes kept with the 5AA6h marker at 0080 - what the 8 bytes are NOT VALIDATED.
f000:272a test_menu_with_marks_66c6: C6 := 0, 66C4 := 1; init_tables_66d6_and_66c6; draws the framed screen with title 6Ch; loop: blank_or_message_5a_row_25_column_45, soft-key labels from 66C6, marks choices 0 and 1 with '*' or space (store_mark_2a_or_space), reads keys (read_key_function_codes, call_handler_73aa) (rest not read). A test selection screen where choices are toggled with marks.
F000:5032 show_numbers_line_row_24: row 24: message 99h, number ES:[0E7E] (seg 795E), '/', ROM string 11h, '/', number [794E]. Version/part line GUESS.
c000:3065 calendar_place_and_draw_box: (a, b): 78EC := a, 78ED := b; reads the box origin bytes at far pointers 78F0 / 78F2 into 78E8 (row) / 78E9 (column), each at least 1; keeps the box inside: row at most a - 0Ah... (a - 9 compare), column at most b - 1Ah; then draws it (draw_box_27_rows, draw_bracket_pair, draw_date_numbers_78e0_78e2 ...) (rest not read). The calendar's version of place_box_within_screen (box 27 columns wide).
f000:bd68 setup_menu_key_table_and_labels: fills 769C-76AE with the default handler 03A6h, then sets 8 label/handler pairs: label 01h -> 19CAh, 18h -> 1CBAh, 19h -> 1CE8h, 09h -> 1D62h, 0Ah -> 1E16h, 16h -> 1C8Eh, 17h -> 1D22h, then 0 (end); draw_8_labels_from_list(76DA, 0); then status-row and display calls (rest not read). The soft-key menu of a set-up screen: each label number with its handler routine.
F000:3052 dma_test_menu: title 9Dh, labels 25h/6Bh/14h/16h, key 5 marked by C6, calls dma_self_test_repeat_loop.
f000:a9ae menu_draw_page_from_record: (record [BP+6], start row [BP+8]): 76EC := record, 760A := start row; set_6dc0_and_6dc6(0, 1); select_screen_page(0); clears rows 1-19h; writes the title text number record[0] on row 3; reads record[2], record[4] and record[6] (item count) and draws the items and soft-key labels (rest not read). Draws a menu page described by a record: title, item list, labels. Called by menu_run_with_key_handlers_769c.
e000:84c5 set_up_key_level_entries_44_47: when 544A is 6: set_bit4_in_entry_73b4 on entries 44h-47h; when 46EC is 1: loads entry 45h (544A = 6) or 46h into a record, sets bit 4 (OR 10h) and saves it back; then on 544A = 7 / 5476 builds the line table on or off and draws or clears the soft-key labels (rest not read). Sets bit 4 in four entries of the ACIA table 73B4 - what bit 4 and entries 44h-47h mean NOT VALIDATED.
F000:4885 serial_link_test_loop: loops on duart_reset_link_and_send_p (flag 0 then 1), tests result bit 20h; called from serial_test_menu_9600.
c000:326f info_page_messages_rows: select_screen_page(0); clears rows 1-19h; set_6dc0_and_6dc6(0, 1); writes message 3 on row 3 and message 4 on row 3 column 1 (write_message_copy_on_row); centred text on row 7 with attribute 200h; then more rows (write_text_then_message_on_row, format_00bd_00be_00bf) (rest not read). A full-screen page of fixed messages and one formatted value - which page NOT VALIDATED.
f000:248f test_result_line_for_record: (record [BP+4], row [BP+6], number [BP+8]): when record[0] is 0 writes text 17h at row, column 0Dh and stops; else (when C5 is set) writes text 3Dh at column 1, the number at column 0Fh in 4 digits, then checks record word +5 and writes digits for set bits (write_digit_if_word_bits_set) (rest not read). Writes one result line of a test table.
E000:9532 run_b21a_with_saved_page_state: saves 7263/6DC7, runs FUN_f000_b21a(0), restores, then 8282 (result 0) or 87AD(1).
F000:B21A setup_screen_with_key_menu: clears screen, handlers 19CA/17B0/1844/18E4.., hex entry; which page not validated.
f000:8de4 duart_link_handshake: (channel [BP+6]): 792A := channel, 792F := 3, clears 792C, 792D, 7374, 7375; reads one received byte (dma_ring_read_byte); when there is none waits 3E8h counts, sends a space (20h, duart_send_byte_wait), waits 32h, reads again and compares with 44h 'D' ... (rest not read). A short exchange with the device on the serial link: send a byte, expect a letter back. What device answers NOT VALIDATED.
f000:3c2b test_screen_draw_frames: writes text 4Eh at row 2 column 0Dh; fill_cells_01e6 and store_word_down_rows_01e7 for a line across row 17h and down column 28h; then four frames 7 x 12 at (1,13h), (1,1), (45h,1), (45h,13h) (draw_frame_rows_cols) (rest not read). A test pattern of frames in the four corners of the screen.
f000:3626 key_echo_test_wait_byte: writes text 12h at row 1Ah column 0Dh; F000:081C(1); then waits (counter 7FFFh) for a byte from the handler call_handler_73aa, repeats until a byte or timeout; FFh ends it (rest not read). A test that waits for input bytes and shows them - keyboard or line, NOT VALIDATED.
c000:28b3 calendar_draw_month: days_in_month(78E0) and day_of_week(78E0) for the month in 78E0 (set to 1 when 0); draw_date_numbers_78e0_78e2; brackets at rows 9-0Ah and 10h-13h (draw_bracket_pair); then lays the day numbers out in a grid from column 4/5 with set_attribute_bits_on_screen_cells for highlights (rest not read). Draws one calendar month.
f000:4e96 start_up_test_results_page: clears rows from 3, writes message 1Fh on row 3; when byte CC is 1 writes text 3Dh at row 4 column 1 and the number in word CE at column 0Eh; then shows bytes/words F3, F4, F6 ... (rest not read). Shows saved results of the start-up tests (the C0-FF area) - which fields NOT VALIDATED.
f000:a346 menu_with_handlers_4ae_4c2: fills soft-key handler table 769C.. with 03A6h, then label 1 -> 19CAh and handlers 04AEh, 04B3h, 04B8h, 04BDh, 04C2h; label list 76DA = 1,0,0,0,0,0,0 and 76E8 = 4; draw_8_labels_from_list; then a table of words 5F9h, 5F4h, ... stored with store_word_in_table_6e06 (rest not read). A menu screen whose handlers sit at 04AEh-04C2h, 5 bytes apart (a jump table, GUESS).
f000:2090 ram_test_all_banks: (first 32 instructions) memory size from byte 91 (shifted left 13 = 8 KB units); tests 6000h onwards with ram_test_address_and_inverted_patterns; acia_poll_receive_check_D; when C9 is clear tests 0400h-2000h too; moves the stack (move_stack_to_segment 200h); then for each bank from byte 8F fills and checks with fill_words_with_own_offset / fill_words_with_inverted_offset / ram_test_check_*, logging failures (ram_test_log_failing_address) (rest not read). The whole memory test.
f000:1dff test_result_table_from_list: (row [BP+4], list [BP+6]): copies 11 words from the list into locals; writes text 4Eh at row, column 1; when the first is 0 writes text 17h at column 0Dh and ends; otherwise (when C5 set) writes labels and numbers (write_label_and_number_at_row, store_character_in_cell) (rest not read). Writes one result row from an 11-word list.
f000:353d acia_line_test_screen: (only call list read) resets the test screen to 80x25 page 0, sets attributes, runs FUN_f000_334c, power_up_test_port_300_result_6d36, port_0180_set_mode, acia_send_byte, busy waits, waits for bytes (call_handler_73aa) and a key (wait_any_key_with_optional_prompt). A test of the second serial chip (6850 ACIA) line - order and pass rule NOT VALIDATED.
f000:229c start_up_test_results_screen: when word C7 is 4312h (a marker saying results are waiting): port_0180_set_mode(3), draws both boxes; clears C9 and C6; message 4Fh centred on row 25; when C6 is clear writes the result table from the list at 0104h on row 0Dh (test_result_table_from_list); then clears 0103, C9, C6 and C7 (so the results show once). Also calls show_50h_wait_then_restart, init_word_table_0134, clear_12_words_set_0164 and a soft-key menu.
f000:b49c setup_hex_value_page: (flag): 8 or 0 by flag; set_6dc0_and_6dc6(0, 1); title 13h centred; then writes numbers as decimal text (word_to_decimal_text) and characters into cells (store_character_in_cell_with_set_7263, put_text_at_row_column) (rest not read). The page drawn by setup_screen_with_key_menu - field meanings NOT VALIDATED.
e000:2c6f terminal_screen_init: C000:000E(1, 0, 0); set_page_row_table_and_build for page 1 (19h rows, 84h, table 23F6h) and page 2 (19h rows, 50h columns, table 07ACh); 543E := 1, 543F := 1 (cursor row and column 1), 5443 := 0; set_6dc0_and_6dc6(0, 1); 5483 := setting 470E ... (rest not read). Sets up the terminal's screen pages and cursor after start or reset.
c000:0041 popup_window_open: (a, b, c): F000:892A into two locals; 77FC := 0; when 77FE is clear runs popup_window_state_init(a, b, c), otherwise C000:069B; then a local table of words 1, 209h, 207h, ... (rest not read). Opens a pop-up window (calculator, calendar and others start here, GUESS).
c000:271a calendar_write_labels: calls C000:2706(n, text) for n = 1..7 with texts 457h, 465h, 465h, 46Bh, the high nibble of 78E4, 44Dh, 46Fh, ... (rest not read). Writes the fixed labels of the calendar box - which text is which NOT VALIDATED.
c000:2ba0 calendar_move_to_day: (day): ignored when day equals 78EB or is more than 78EB + 9; when 78EE is 0 draws brackets at rows 9-0Ah (draw_bracket_pair), 78F9 := 0, 78EE := 1; with 78EE = 1 and 78F9 = 0 sets 78E0 := 0 ... (rest not read). Moves the calendar selection - exact rule NOT VALIDATED.
e000:8aea build_soft_key_labels_by_mode: (mode 0-7): saves settings 46E9, 4731, 46EC; jumps through the table at CS:8F99 by mode; each case stores label numbers into 4028.. (5Dh, 17h, ...). Fills the soft-key label list for one of eight screens.
f000:2b85 test_clear_saved_area_on_marker: resets the test screen; B5 := word 0166, 0166 := 0; F000:9890; waits 1F4h counts; F000:9BE6(1Eh); when B5 is not 5AA6h and word 0080 is 5AA6h and word CA is not 5AA6h (order as read, NOT VALIDATED) clears 1F80h words from 0080 (REP STOSW) ... (rest not read). Clears the saved 0080 block depending on the 5AA6h markers at 0166, 0080 and CA.
f000:2e21 start_up_test_step_counter: when word C7 is 4312h and word CE is 1: port_0180_set_mode(3), CC := 1; when CD is set port_0180_set_mode(0); CE += 1; then with 0168 = 1 / C3 checks sets other modes (rest not read). Steps through the repeated start-up test runs, counting them in CE (shown by start_up_test_results_page).
f000:334c acia_test_screen_header: clears rows from 1; writes text 2Fh at row 2 column 21h; text 46h or 18h at row 2 column 2Ch by byte F8; message 44h centred on row 9 ... (rest not read). Header of the ACIA line test screen.
f000:3d91 serial_loopback_test_cases: saves B2, B4, B3; B3 := 2, C9 := 0; F000:3D1A, drain_input_73aa; loops over test case 1..4, clearing rows from 1 and running one case each (rest not read). Restores B2-B4 afterwards (GUESS). Which serial loopback each case is NOT VALIDATED.
f000:4648 start_up_test_run: (flag) (first 28 instructions): 0103 := 0; when C7 is 4312h clears it, draws both boxes and the result table from 0104h on row 0Dh; C4 := 1 or 2 by flag, 0103 := 1, clears C9 and C6, F000:1C41 ... (rest not read). Runs the start-up test sequence once (flag picks mode 1 or 2) - exact steps NOT VALIDATED.
f000:7dc4 display_refresh_pending_725f: (bytes were undefined; disassembled 10 December 2026, 43 instructions; first 30 read): returns at once unless 725F is set; clears 725F; by 7260: 1 -> rebuild_display_words_when_725e, 2 -> sets 725F again and, when 725E is clear, set_7920_and_refresh_display_words(6DD2) then F000:7A86; later clears 725E ... Runs a display refresh that was asked for by setting 725F.
f000:7fd8 scroll_region_rows: (top [BP+6], count [BP+8], bottom [BP+0Ah], direction [BP+0Ch]) (bytes were undefined; disassembled 10 December 2026, 47 instructions; first 30 read): when direction is 0, bottom += 1; returns when top equals bottom; computes the rows to move (bottom - top) and works with a 228h-byte local buffer ... (rest not read). Moves a block of screen rows up or down - scroll direction meaning NOT VALIDATED.
f000:c6b6 set_region_6dcc_6dd0: (first 28 instructions): F000:84EC; when [BP+6] is non-zero: with 6DCC clear stores 6DD0 := a - 1, 6DCF := a + e - 1 (rows), 6DCE := b - 1 and the column end from b + d; with 6DCC set the same without the -1 ... (rest not read). Sets a screen rectangle (rows 6DD0-6DCF, columns 6DCE-...) - used for a window or scroll area, NOT VALIDATED.
F000:7A86 display_scroll_step_7928: counter 7922 reload 6DDE, 7928 += 6DE0 vs 16; smooth scroll GUESS. A5 finished: no FUN_ left in TDV1200-main.
RAM 0000:46e6 setup_bytes_92: The 92 setup bytes 46E6-4741; apply_setup_byte_n (E000:5CB8) acts on one, apply_all_setup_bytes (E000:293A) runs them all.
RAM 0000:46ec setup_operating_level: Operating level (one of the setup bytes).
RAM 0000:470e setup_serial_channel_select: Which serial channel (0 or 1) the 471D / 4729 settings apply to.
RAM 0000:4715 setup_serial_channel_0: Serial channel 0 settings 4715-471A, given to set_up_duart_channel_from_setup.
RAM 0000:4722 setup_serial_channel_1: Serial channel 1 settings 4722-4727, given to set_up_duart_channel_from_setup.
RAM 0000:1b7a saved_setup_marker_98: Marker 98h of the saved setup copy; 1B7B.. holds the 92 bytes, 1C06-1C09 four more. ESC c loads it, or writes the start values when the marker is missing.
RAM 0000:4050 soft_key_label_words: One word per soft key 0-7 (label numbers), 4050-405E.
RAM 0000:40bc parser_state_routine: Near address of the current received-byte parser state routine (CALL [40BC]).
RAM 0000:40be key_routine: Near address called through CALL [40BE] for keys.
RAM 0000:40c2 soft_key_routine: Routine run when soft key 0-7 is pressed (key codes A0h-A7h), CALL [40C2].
RAM 0000:40c8 printable_character_routine: Routine for printable characters 20h-7Eh, CALL [40C8].
RAM 0000:54fe far_pointer_table_54fe: Table of far pointers, 4 bytes each; changed through swap_entry_in_table_54fe.
RAM 0000:7398 acia_watched_codes: Six special codes 7398-739D watched for in bytes received through the ACIA.
RAM 0000:739e acia_command_bytes_5_8: Bytes 739E-73A1 sent for ACIA commands 5-8 (05h-08h after acia_reset_buffers).
RAM 0000:73a6 acia_command_on_off_bits: On/off bits of the ACIA commands (73A6 and 73A7).
RAM 0000:73a8 acia_receive_state: ACIA receive state routine: 052Ah, 06D8h after FFh, 0794h after a digit.
RAM 0000:7942 power_up_test_results: Power-up test results 7942-794D, one byte per test; any non-zero byte halts the terminal.
RAM 0000:769c menu_key_handler_table: Soft-key handler words; CALL [BX+769C] at F000:A748; filled by the menu routines (03A6h = no action).
RAM 0000:76da menu_label_list: Label numbers for draw_8_labels_from_list, filled with 769C.
RAM 0000:783c calculator_registers: Calculator 32-bit registers, 4 bytes each.
RAM 0000:7870 calculator_register_flags: One flag byte per calculator register.
RAM 0000:787f calculator_number_base: Calculator number base, 10 or 16.
RAM 0000:7881 popup_box_row_limit: Row limit for the pop-up box movement (box_move_up_one_row / box_move_down_one_row).
RAM 0000:7882 popup_box_column_limit: Column limit for the pop-up box movement (box_move_left_one_column / box_move_right_one_column).
RAM 0000:78a8 calculator_digit_text_reversed: Digits built by calculator_format_register_to_text, last digit first.
RAM 0000:7886 calculator_digit_text: The digit text copied in order from 78A8 for display.
RAM 0000:78e0 calendar_month: Calendar month number (set to 1 when 0) used by calendar_draw_month, days_in_month, day_of_week.
RAM 0000:78e8 calendar_box_row: Calendar box top row (at least 1), kept on screen by calendar_place_and_draw_box.
RAM 0000:78e9 calendar_box_column: Calendar box left column (at least 1), kept on screen by calendar_place_and_draw_box.
RAM 0000:7316 dma_ring_read_pointer: Read pointer into the DMA receive ring; dma_ring_read_byte takes [7316] and wraps it at 7318.
RAM 0000:7314 dma_ring_write_position: Current DMA destination (where the next received byte lands), read by dma_ring_read_byte.
RAM 0000:7024 status_row_buffer: Status-row cell words, written with store_cell_in_7024 (draw_status_row_line_state).
RAM 0000:0080 saved_block_0080: Start of a saved block (1F80h words cleared by test_clear_saved_area_on_marker); word 5AA6h here marks it valid.
RAM 0000:00c7 start_up_results_waiting_4312: Word 4312h means start-up test results are waiting to be shown (start_up_test_results_screen clears it).
RAM 0000:00ce start_up_run_count: Count of repeated start-up test runs (start_up_test_step_counter), shown by start_up_test_results_page.
RAM 0000:7263 current_attribute_7263: Byte read with get_byte_7263 and written with set_byte_7263; saved and restored around set-up screens - meaning (attribute) GUESS.
RAM 0000:725f display_refresh_requested: Set to ask for a display refresh; display_refresh_pending_725f clears it and acts by 7260.
RAM 0000:7928 scroll_scan_line_offset: 0-15 offset stepped by display_scroll_step_7928 (smooth-scroll scan line GUESS).
RAM 0000:7726 timer_tick_count: Added 1 every timer tick by isr_timer0_timer2_vectors8_19 (F000:19EB); every 4th tick (AND 3 = 0) runs the 77ED/77F2 hooks and idle_counter.
RAM 0000:77ec timer_hook_1_enabled: When 1, the timer interrupt calls the far routine at 77ED every 4th tick.
RAM 0000:77ed timer_hook_1_far_address: Far address called every 4th timer tick when 77EC is 1.
RAM 0000:77f1 timer_hook_2_enabled: When 1, the timer interrupt calls the far routine at 77F2 every 4th tick.
RAM 0000:77f2 timer_hook_2_far_address: Far address called every 4th timer tick when 77F1 is 1.
RAM 0000:772a dma1_done_enable: DMA 1 interrupt: when 772A is set, it sets 7729 := 1.
RAM 0000:7729 dma1_done_flag: Set to 1 by the DMA 1 interrupt when 772A is set; cleared when the channel is programmed.
RAM 0000:772c timer1_done_enable: Timer 1 interrupt: when 772C is set, it sets 772B := 1.
RAM 0000:772b timer1_done_flag: Set to 1 by the timer 1 interrupt when 772C is set.
RAM 0000:772d duart_a_send_counting_test: When set, the DUART channel A send interrupt sends counting bytes from 7730 (a test mode, GUESS) instead of the queue.
RAM 0000:7739 duart_input_port_mask: Mask ANDed with DUART input port 05h in the polling loop.
RAM 0000:773d duart_a_receive_no_forward: When set, a byte received on DUART port 03h is not passed to F000:9410.
RAM 0000:7727 power_up_flag_7727: Cleared by F000:03D4 with 7728, 777C and 778A (meaning NOT VALIDATED).
RAM 0000:77f6 tests_done_marker_5aa6: Word 5AA6h here means the start-up tests are skipped (with byte 00C3).
RAM 0000:7792 idle_count_7792: Word compared with 7794; when non-zero and equal path A runs idle handling (F000:195A) - exact meaning NOT VALIDATED.
RAM 0000:7794 idle_limit_7794: Word compared with 7792 (the limit for the quiet-time count, GUESS).
RAM 0000:7790 port_ff5a_value: Value written to peripheral port FF5Ah (with FF5Eh := E008h) when F000:587E returns non-zero.
RAM 0000:77f8 acia_interrupt_seen: Set to 1 at the start of every ACIA receive interrupt (isr_int2_acia_receive, F000:18E4).
RAM 0000:7732 acia_path_a_force: When set, the ACIA receive interrupt takes path A: idle_counter (F000:195A), 7733 := 1 unless status is 83h, data byte -> 7734.
RAM 0000:7733 acia_path_a_byte_ready: Set to 1 by ACIA receive path A unless the status byte is 83h.
RAM 0000:7734 acia_path_a_byte: Data byte read from ACIA port 81h on path A.
RAM 0000:7792 acia_path_a_count_7792: CORRECTED 10 December 2026: word used by the ACIA receive interrupt - path A runs when it is non-zero and equal to 7794. Earlier name idle_count_7792 was a guess; meaning NOT VALIDATED.
RAM 0000:7794 acia_path_a_compare_7794: CORRECTED 10 December 2026: word compared with 7792 in the ACIA receive interrupt (path A). Earlier name idle_limit_7794 was a guess; meaning NOT VALIDATED.
RAM 0000:778a power_up_flag_778a: Cleared by F000:03D4 with 7727, 7728 and 777C (meaning NOT VALIDATED).
RAM 0000:77ef timer_hook_1_far_segment: Segment half of the far address at 77ED (CALLF [77ED] at F000:19DC reads 77ED-77F0).
RAM 0000:77f4 timer_hook_2_far_segment: Segment half of the far address at 77F2 (CALLF [77F2] at F000:19E7 reads 77F2-77F5).
RAM 0000:778e nmi_mode_word: Word checked in the NMI handler (isr_nmi_vector2): 6996h runs F000:2B5D, 5AA5h runs F000:5878 (F000:184F-1864); the handler also sets 77F6 := 6996h. Meaning of the two values NOT VALIDATED.
RAM 0000:7789 nmi_flag_7789: Set to 1 in the NMI handler (isr_nmi_vector2, F000:1675), with 778A.
RAM 0000:778a nmi_flag_778a: Set to 1 in the NMI handler (F000:1670) and cleared by F000:03D4 with 7727, 7728, 777C (meaning NOT VALIDATED).
RAM 0000:6000 ram_test_word_6000: Word written and read back by the memory test at F000:214F / F000:2157 (ram_test_all_banks); start of the 6000h test area.
RAM 0000:7952 initial_data_block_7952: Start of the block filled by copy_initial_data_to_7952 (REP MOVSW/MOVSB at F000:0A4C). Ghidra's references to 7954 and 7955 come from the same copy (its guess of ES:DI), not separate variables.
TDV1200 F000 module map from far-call segments (10 Dec 2026, byte scan of U5): F001 0010-1A2F, F1A3 1A30-517F, F518 5180-5CCF, F5CD 5CD0-897F, F898 8980-974F, F975 9750-A30F, FA31 A310-C13F, FC14 C140-C55F, FC56 C560-FF7F, FFF8 FF80-FFFF. Module ends = next start, not checked byte by byte.

**Marked in Ghidra, 10 December 2026 (/TDV2200-9S-main):** the tables at 2473 and 34B0 are now word
data with references, and their handlers carry the names ctrl_XX and csi_final_XX (XX = the code or
final byte in hex; 24B3 = ctrl_ignored_ret; names already given were kept: c0_so_handler, c0_esc,
c0_us_graphics_passthrough). Script: WordTableHandlers.java in the user's ghidra_scripts folder.

**Labels in Ghidra, 10 December 2026 (/TDV2200-9S-main):** setup_menu_lines (8D98, page 1),
setup_menu_word_pointers (920B), setup_menu_select_page_lines (8652, the page compare chain;
page 2 lines at 8E40). The other pages' line addresses are not read yet.
- Set-up pages from the 8652 chain (10 December 2026): 1-3 menu line blocks 8D98, 8E40, 9032;
  4 PUSH-KEY MENU (setup_page4_push_key_menu 88D9, gate 876E on setting 5F27); 5 Tabulation rack
  (setup_page5_tabulation_rack 9F26); 6 setup_page6_enter_module_at_59aa (8D3A): copies 59AB.. to the
  RAM vector block 5C10-5C2D, resets the stack and jumps to XX07 of a page XX whose first two bytes
  are 80 80 (what that page is: NOT VALIDATED).

**Port 11 is the keyboard - VALIDATED 10 December 2026 (/TDV2200-9S-main 0B59):** at start-up the
firmware sends set-up byte 5F14 (menu line "Key Click", setting 14h) to port 11 as code 21h (off) or
22h (on), and 5F15 ("Auto Repeat", 15h) as 28h or 29h. Keyboard settings go to that device, so the
MC6850 at ports 10/11 is the keyboard line. The port-11 routines now carry keyboard names
(send_byte_to_keyboard, keyboard_rx_buffer_put/get, keyboard_receive_handler 042D, ...).

**R4 - every I/O port the TDV 2200/9 S main firmware uses (IoPorts.java, 10 December 2026, 159 IN/OUT):**
ports 00 01 02 03 10 11 18 19 20 21 22 23 30-36 3A 3C 3D 3E 50 60 70 80 90. Chip per port, with where the
claim comes from (RetroCore = TdvFamily TdvTerminalMachine.cs, written from the TDV 2215; NOT checked on a 2200 board):
- 00-03 Z80 SIO/2 (RetroCore). Firmware agrees: WR3/WR5 bits and commands 30h/18h/10h match the SIO datasheet.
- 10-11 MC6850 keyboard (RetroCore). Firmware agrees: Key Click and Auto Repeat settings are sent there (0B59).
- 18-19 MC6850 printer (RetroCore). Firmware: 97h master reset, printer settings 5F08/5F0A applied after it.
- 20-23 8253 timer (RetroCore: OUT0/OUT1 clock the SIO channels, OUT2 the printer ACIA). Firmware writes the
  baud_divisor_table values there - consistent, not checked further.
- 30-3E TMS9927 video timer (RetroCore). Firmware: reset_start writes 3A/3C/3D/3E, rst7_5_handler (VSYNC per
  RetroCore) writes 3C/3D, the smooth scroll steps 35 and writes the scroll row to 36.
- 50 control latch 1 (RetroCore: C0 C1 NVSEL V24EN ECSA /SSE /SETSEL DISBRD). Firmware agrees on bit 2 NVSEL:
  with it set, 6000+ reads the set-up store (EAROM).
- 60 control latch 2 write (ATRW CHRW BKCUR VOF CEN /SELDOM /BAC /DISSEL) / status read (RXPR1 MOBAC /CAR /CI).
- 70 attribute register (RetroCore). Firmware writes the attribute before each screen write.
- 80/90 graphics board link, only when byte 5953 = 'G' (firmware); 90 read = status, 80 = data.

**TDV 2200/9 S cursor position report - VALIDATED 10 December 2026 (csi_device_status_report, 3A77):**
`CSI 6 n` answers `ESC [ r r ; c c R` with row and column always two digits (leading zero, e.g. `ESC [ 0 5 ; 0 9 R`).
When RAM 581B is not 48h the column sent is (column + 1) / 2 (halved; which mode sets 581B that way not read).
Any parameter other than 6: no answer.
- RAM 581B (11 December 2026): 'H' normal, 'A' when (Graphic Rendition = SGR) the cursor cell holds attribute 0Eh;
  entering 'A' doubles the cursor column (2c-1), leaving halves it; the cursor report and tab commands halve the
  column while 'A'. Double-width line is a GUESS, NOT VALIDATED.
