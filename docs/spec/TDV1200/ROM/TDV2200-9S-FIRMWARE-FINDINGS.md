# TDV 2200/9 S main firmware - what the code does

Read from the ROMs in `ROM-Files/TDV-2200S Base Unit TDV-2200-9S/` (`965090-24 -1-.27128.u93` at 0000,
`965094-24 -3-.2764.u32` at 8000) in Ghidra, program `/TDV2200-9S-main`, December 2026.
Every routine named below carries the same text as a Ghidra comment.

Labels used:
- **VALIDATED** - read in the code AND it agrees with a manual (named).
- **Read** - read in the code; no manual checked.
- **GUESS** - not proved; do not build on it.

Manuals used: TDV 2115 manual (RetroTerm `docs/spec/TDV2115/TDV2115.md`), TDV 2200/9 S User's Guide
(RetroTerm `docs/spec/TDV2200/OCR/TDV-2200_9-User-s_Guide-ND_combined.md`).

## Control characters (table at 2473, one word per code)

| Code | Handler | What it does | Status |
|---|---|---|---|
| 00, 01, 11-14, 1A, 1E | 24B3 | nothing (XON 11 / XOFF 13 are taken earlier, in the main loop) | Read |
| 02 STX | 24B4 | with the graphics board: code 87h to the board; flag 5E19 := 1 | Read (87h meaning: GUESS, wait for the board firmware) |
| 03 ETX | 24BA | with the board: code 86h; flag 5E19 := 0 | Read |
| 04 EOT | 24C0 | cursor to column 1 and clear the row | Read |
| 05 ENQ | 24E6 | lamp 1 on | VALIDATED (TDV 2115: "Light 1 comes on") |
| 06 ACK | 24F7 | lamp 2 on | VALIDATED |
| 07 BEL | 2508 | bell (keyboard code 24h), unless the Bell set-up says off | Read |
| 08 BS | 250F | cursor left; wraps to the row above only with Begin Line Wrap | Read |
| 09 HT | 2551 | tab forward, only with Extended Control on | Read |
| 0A LF | 257F | cursor down; at the bottom scrolls only in Roll mode (Step or Smooth roll); prints the line first in printer Log mode | Read |
| 0B VT | 2593 | cursor down, never scrolls | Read |
| 0C FF | 259A | print line in Log mode, then scroll | Read |
| 0D CR | 25A0 | column 1; with the Carriage Return set-up also a line feed | Read |
| 0E SO | 25AB | see "Attributes" below | VALIDATED |
| 0F SI | 265D | ends an SO block; in Underline mode resets the attribute | Read |
| 10 DLE | 266A | DLE row column: two bytes, each AND 7Fh plus 1, cursor goes there (0 = first row/column) | Read |
| 15 NAK | 2681 | lamp 3 on | VALIDATED |
| 16 SYN | 2692 | clear the lamps, depending on the Clear Lamps set-up | VALIDATED (TDV 2115) |
| 17 ETB | 269A | screen moves down one row (Step or Smooth by Roll Type) | Read |
| 18 CAN | 26BF | cursor one place right without writing (two on a double-width line) | Read |
| 19 EM | 26C2 | clear screen and home | Read |
| 1B ESC | 26D2 | Extended Control off: following bytes are shown as text, except ESC Q, which turns Extended Control on. On: ESC sequence | VALIDATED (TDV 2115 for the "off" rule; the ESC Q exception is not in the part of the manual read) |
| 1C | 26ED | cursor up | Read |
| 1D | 26F4 | cursor home | Read |
| 1F US | 26FA | graphics board only: sends 1Fh to the board, then every host byte goes to the board (graphics mode) | Read |

## ESC sequences (dispatch at 2718)

| Sequence | Handler | What it does | Status |
|---|---|---|---|
| ESC A ... ESC L, then one byte c | 29C2-2A0F | one character from 12 graphic pages: code (c - 20h) + 00/40/80/C0, attribute mode 1/2/3 for that cell. A-D mode 1, E-H mode 2, I-L mode 3 | Read (what the pages look like is in the character ROM) |
| ESC H | - | is one of the graphic pages above. The tab-set branch at 2777 is never reached in this ROM | Read |
| ESC N c | 28C0 | c 21h-7Eh shown as code c + 80h | Read |
| ESC O c | 28D1 | 30h-4Fh -> codes 80h-9Fh; 50h-6Fh -> codes 00h-1Fh (not in attribute mode) | Read |
| ESC P ... ESC \ | 8C9B | device control string, letters P, L, T (below) | partly VALIDATED |
| ESC ^ text ESC \ | 2746 | privacy message on row 25 (only 20h-7Eh), row put back when keyboard code FBh arrives | VALIDATED (TDV 2115 PM). FBh = CLEAR key is a GUESS from that match |
| ESC # 5 | 27A0 | single-width line | VALIDATED (TDV 2115 SWL) |
| ESC # 6 | 27A0 | double-width line: first 40 characters spread to every second cell, rest cleared, row marked with attribute 0Eh | VALIDATED (TDV 2115 DWL) |
| ESC [ | 284B | CSI, below | |

### Device control strings

| Sequence | What it does | Status |
|---|---|---|
| ESC P P XX hh hh ... ESC \ | load PUSH key XX (01-16), each character as two hex digits; 12 characters for keys 1-8, 32 for 9-12, 48 for 13-16 | VALIDATED (TDV 2115 section 7.5) |
| ESC P L n m ESC \ | lamp n 1-4: m = '0' off, '1' on, '2' blink | Read (not in either manual) |
| ESC P T A ESC \ / ESC P T C ESC \ | reads the cell at the cursor (A: the attribute, 13B7; C: the character, 1472), then waits for ESC with 21F1, which ESC never reaches, so NOTHING is sent and the screen does not change (8B8C, the three-digit sender, is never called) | MEASURED 23 December 2026 on the firmware in RetroCore (BUGS.md B84); earlier text said it answers - wrong |

## CSI sequences (ESC [ ...)

Finals 40h-5Fh go through the word table at 34B0, finals 60h and up through 350D.
Parameters: a missing number means 1 where the manual says so.

| Sequence | Handler | What it does | Status |
|---|---|---|---|
| CSI n A / B / C / D | 35D3 / 35E8 / 35FB / 360E | cursor up / down (n below 25), right / left (n below 80) | VALIDATED (2200 guide 11.2) |
| CSI y;x H | 3623 | cursor to row y, column x; no numbers = home | VALIDATED (2200 guide 11.2) |
| CSI n J / CSI n K | 3735 / 372F | erase in display / in line: 0 from the cursor, 1 up to the cursor, 2 all (J: clear screen, cursor kept; K: clear row) | Read for 2; 0 and 1 from the branch layout and ECMA-48 |
| CSI n X | 363E | erase n characters from the cursor (written as 00), cursor stays, runs on over row ends, stops after row 25 | VALIDATED (TDV 2115 ECH) |
| CSI n @ / CSI n P | 3895 / 389A | insert / delete n characters (text moves right / left up to column 80) | Read |
| CSI n L / CSI n M | 3901 / 3906 | insert / delete n lines. Vertical Editing OFF: area from the cursor DOWN to row 25, lines below move. Vertical Editing ON: area from the cursor UP to row 1, lines ABOVE move | Read, row copy by row copy |
| CSI n Z | 3A11 | tab backward | Read |
| CSI n g | 3A3C | tab clear: 0 at cursor, 3 all | Read |
| CSI 6 n | 3A77 | answers ESC [ rr ; cc R, always two digits with a leading zero; other numbers: no answer | VALIDATED (TDV 2115 DSR) |
| CSI n;... S / R / T | 352E / 3565 / 359C | set / clear / blink lamps 1-4 | VALIDATED (2200 guide 11.2) |
| CSI n U | 34F0 | national character set: 1-16 -> set n-1; 20 -> the set-up choice. The guide says 1-11 | VALIDATED (2200 guide 11.2), range differs |
| CSI p;... h / l | 3AC3 / 3B30 | SM moves set-up setting p on to its next choice; RM resets it. Table at 91BA (list below) | VALIDATED (TDV 2115 SM/RM) |
| CSI p;... m | 3B3A | SGR, only in SGR mode: 0 normal, 2 low intensity, 4 underline, 5 blink, 7 inverse, 8 invisible, 50 leave unchanged; numbers add together | VALIDATED (TDV 2115 SGR) |
| CSI p i | 3BAC | media copy: ignored in Printer Mode LOG (5F28 = 2); 0 print screen; 5 printer relay until exactly ESC [ 4 i, which is not printed (a part that does not go on to match is printed, 3BDD/3BEE/3C04) | VALIDATED (TDV 2115 MC); MEASURED 23 December 2026 in RetroCore (Tdv2200PrinterRelayTests): AB printed, ESC [ 4 i ends it unprinted, the next byte is on the screen |

### SM / RM numbers (table 91BA: number, set-up byte, choices)

7 vertical editing; 31 begin line wrap; 32 carriage return; 36 end line wrap; 40 printer code format;
42 printer speed; 43 printer handshake; 47 roll/page; 53 key click; 54 margin bell; 55 auto repeat;
56 underline representation; 60 roll type; 61 clear lamps; 62 graphic rendition; 66 extended control;
67 communication handshake; 68 cursor type; 69 printer mode; 72 printer form feed; 79 transmission delay;
80 numeric pad (guide: CSI 80 h / l); 86 display type.

## Attributes

Four attribute bits, the same for SO marks and SGR (VALIDATED, TDV 2115 Fig. 4.1 and SGR):

| Bit | Meaning |
|---|---|
| 1 | inverse video |
| 2 | low intensity |
| 4 | underline |
| 8 | blink |
| all four (0Fh) | invisible |
| 0Eh | used as the double-width row mark, so SGR refuses it |

**Attribute mode (Graphic Rendition = first choice):** SO Y SI writes an invisible one-cell mark,
code 10h + bits: Y 20h-2Fh low intensity, 30h-3Fh blink, 40h-4Fh inverse, 50h-5Fh underline,
60h-6Fh invisible, 70h-7Eh normal. Control characters work inside SO ... SI, ESC is ignored.
VALIDATED against TDV 2115 Fig. 4.1 row for row.

**Double width:** RAM 581B is 'H' on a single-width line and 'A' on a double-width line. On a
double-width line the cursor moves two cells per character, and the cursor report and tab commands
use the halved column. VALIDATED.

## Lamps

RAM 5855: bits 0-3 = lamp 1-4 on, bits 4-7 = lamp 1-4 blinking. VALIDATED.

## Writing a character and the end of the line (94C8)

- After each character: margin bell check, then the cursor moves right (two cells on a double-width line). Read.
- Margin bell (9542): rings when the cursor column equals the value in 581B - 48h = column 72 on a
  single-width line, 41h = cell 65 (character 33) on a double-width line. Off when the Margin Bell set-up
  is not 0. Column 72 VALIDATED (TDV 2115: "enters position 72"); the manual says 32 for double width,
  the code gives 33. Also skipped when RAM 5DF9 bits 1-2 are both set (the manual's "high speed data
  transfer" - GUESS).
- At the last column, End of Line Wrap OFF: the cursor stays; the next character overwrites the last cell. Read.
- End of Line Wrap ON: rows 1-24 go to column 1 of the next row; on row 25 only in Roll mode (scrolls, then
  column 1) - in Page mode the cursor stays. In printer LOG mode the line is printed first. Read.

## Keyboard input path

- Keyboard bytes DCh-DFh are status bytes, not keys (042D/0465). Bit 0 is kept in 5E0B (selects a
  message in the set-up code). While bit 1 is set the main board blanks the video (port 60 bit 3, VOF in
  the RetroCore port map) and waits for a status byte with bit 1 clear. Which key or keyboard state sends
  them: not known. Read.

- A typed byte goes out through 0BFB. RAM 5DF8 (key_route) decides: 1 = into the host RECEIVE buffer
  5C2E only (local: the key is handled as if the host had sent it); 2 = to the host, plus into the receive
  buffer when the Echo set-up is on (local copy); other values = not sent.
  Refused while the host line is held (host_line_state 3). Read.
- 5DF8 is set only from bits 2-3 of a line-state table entry (line_state_apply_outputs, 9904). Read.
- 5C2E is the host receive buffer: get_host_byte (0C6B) takes every incoming byte from it. Read.
- Flow control (XON set-up on): the host receive interrupt sends XOFF (13h) when the receive buffer holds
  191 bytes or more (threshold 5E3C, set to BFh at start-up); XON (11h) is sent once it is below 33.
  Flag 5E1D marks an XOFF outstanding. Read.
- XOFF / XON FROM the host: 13h holds sending (host_line_state 5D51 0 -> 2, 0DD7), 11h resumes (0DF9).
  Values 1 and 3 of 5D51 are not settled. Read.
- Keyboard line: the firmware sets the keyboard MC6850 to 8 data bits, no parity, 2 stop bits, clock divide
  by 64, receive interrupt on (0932: 97h reset, then 92h). Read. `Keyboards Technical Info.txt` in this
  folder says RS-422, 8 bits, no parity, 2400 baud to the terminal and 600 to the keyboard - the speeds come
  from the board's clocks and are not checked.

## Printing the screen (print_screen 9923; CSI 0 i and the print key)

- Before: form feed if the Printer Form Feed set-up has bit 0 set; then CR. After: form feed if bit 1. Read.
- Rows 1-25, each ended by CR LF. Invisible cells (attribute 0Fh), cells whose attribute top bits are 2 or
  3, and characters below 21h or from 80h up (unless the attribute top bits are 1) print as blanks. Read.
- Blanks are held back and sent as spaces only before the next printed character, so no trailing spaces
  are sent. Read.
- Printer Mode set-up value 2 = LOG: LF and FF print the cursor's row before moving on (9587), and
  CSI i is ignored. Read 23 December 2026: 9587 calls 9918, which enters the print-screen row loop
  (994F) for the cursor's row only: the same cell rules, then CR LF, no leading CR and no form feed. CR
  with the CRLF set-up jumps to the LF routine (25A8 -> 257F), so it prints the row too. VALIDATED against TDV 2115 manual 4.2.14 (LOCAL/REM, REMOTE, LOG; LOG prints line by
  line); that 0 and 1 are LOCAL/REM and REMOTE in that order is taken from the manual, not checked in code.

## Power-on self test (065F, called from reset at 0239)

Order: RAM 5800-5FF0, hardware set-up, display/attribute RAM, host line loopback, keyboard self test,
non-volatile set-up store, ROM checksum. Each runs only if the one before passed. A failure shows
`ERROR NO.:` and a hex code on the screen, and keyboard code 18h is sent again and again (the manual
says the ERROR lamp blinks; that 18h does this is a GUESS).

| Code | Test routine | Manual (TDV 2115 section 10.1) | Status |
|---|---|---|---|
| 08 | RAM test 5800-5FF0 (ram_test_range 0702, code set at 0668) | system RAM is ERROR 06 in the TDV 2115 manual - this ROM shows 08 | Read (differs from the manual) |
| 0F | screen_and_attribute_ram_test 0777 (at 07C0) | display memory | VALIDATED |
| 11 | screen_and_attribute_ram_test 0777 (at 07C5) | attribute memory | VALIDATED |
| 12 | host_line_loopback_test 07D5 (at 083F) | transmit channel A, control signals | VALIDATED |
| 13 | host_line_loopback_test (at 0849) | transmit channel A, data not correct | VALIDATED |
| 14 | host_line_loopback_test (at 0844) | transmit channel A, no interrupt | VALIDATED |
| 15 | keyboard_self_test 0891 (at 08E9) | keyboard status word | VALIDATED |
| 16 | keyboard_self_test (at 08EE) | keyboard, no self-test result | VALIDATED |
| 17 | keyboard_self_test (at 08C2, expects AAh) | keyboard check-sum | VALIDATED |
| 18 | keyboard_self_test (at 08DD, expects AAh) | keyboard RAM test | VALIDATED |
| 19 | rom_checksum_test 069B (sum must be AAh) | all ROMs, check-sum not correct | VALIDATED |
| 1A | nonvolatile_memory_test 06DC | non-volatile memory configuration error | VALIDATED |


Codes 01-05 and 0E (PROM chip test, print buffer) are not in this ROM's
test list.

## Hardware seen from the code

- Port 11 (MC6850 at 10/11) is the keyboard line. Key click and auto repeat are sent to the keyboard as codes 21h/22h and 28h/29h. Read.
- Line speeds: baud_divisor_table 0B2B holds 2304, 1536, 1047, 856, 576, 384, 192, 96, 48, 24, 12, 6 =
  1 843 200 / (16 x baud) for 50, 75, 110, 134.5, 200, 300, 600, 1200, 2400, 4800, 9600, 19200 baud. The
  1.8432 MHz clock to the 8253 is inferred from that exact fit (GUESS until the board confirms); the x16
  mode is confirmed in the SIO set-up (below). Read.
- The three 8253 counters, each loaded from the speed table: counter 0 (port 20) = Receiving Speed,
  counter 1 (port 21) = Transmission Speed, counter 2 (port 22) = Printer Speed; all mode 3. So the host
  line can receive and send at different speeds. This agrees with the RetroCore TDV map (OUT0/OUT1 to the
  SIO, OUT2 to the printer ACIA). Read.
- Printer port (MC6850 at 18/19): its control byte comes from printer_acia_control_table 0B43 by set-up
  bytes 5F08 and 5F0A - 7 data bits with even or odd parity and 2 stops, or 8 data bits with none, even or
  odd parity and 1 stop; always divide by 16. That 5F08 is the printer code length and 5F0A the printer
  parity is a GUESS from this table (menu text not read yet). Read.
- Host line (Z80 SIO channel A, init_sio_channel_a 0A49) from the set-up: 7 or 8 data bits (Code Length),
  1 or 2 stop bits, parity none / even / odd, clock x16 when Communication Clock = 0, else x1 (external
  clock). Read.
- The graphics board is reached through ports 80 (data) and 90 (status, bit 1 = ready), only when RAM 5953 = 'G'. Read.
- The I/O map in the Ghidra plate comment at 0000 comes from RetroCore's TDV 2215 model and is NOT checked against a 2200 board.

## Set-up menu text (R8, started 11 December 2026)

The menu texts sit at 8DAC-93xx, partly as whole phrases and partly built from a word list at about 9320
("Bell", "bit", "Both", "Char", "Code", "CONFIGURATION", "Convenience", "Communication", "Editing", "Even",
... "Transmission") - so a menu line is a mix of literal text and word numbers (the byte codes between the
phrases; the coding is not decoded yet). Phrases and choice lists read straight from the ROM:

- Key Click; Margin (bell); Auto Repeat; Key Rollover (Enabled / Disabled); Keyboard CAPS on power up;
  Display Type Select (Normal / Inverse); Time-out;
- Attribute representation: SGR, Normal, Inv/Low, Inv/Blnk, Und/Blnk;
- Carriage Return: CR / CRLF; Beginning / End; Step / Smooth (roll); Clear Lamps; PUSH-key Programming:
  Allowed / Prohibited; Extended Control; Numeric Pad: Numeric / Function; Vertical (editing):
  Preceding / Following; Local / Remote; Log;
- Form-feed: Before / After;
- Terminal Nationality: Norwegian, Danish, Swedish, SDS, USASCII, French, German, English, FAO, Swiss,
  Finnish, Icelandic (12);
- Send / Receive: Simultaneous; Transparent; Echo; clock External / Internal; Toggle; ASY / ISO; DTR;
  Leased / Dialed; Inhibit; 7 bit / 8 bit; Stop Bits 1 bit / 2 bit; Receiving (speed); Delay 2, 14ms,
  28ms, 42ms; Break Length 0.1 / 0.5 / 1.0 / 2.0 Sec; V24 / V11;
- (printer) Format: 7even, 7odd, 8none, 8even, 8odd.

The printer Format list has the same five choices as printer_acia_control_table 0B43, so that table IS the
printer Format setting. The earlier GUESS that 5F08 is a code length and 5F0A a parity is therefore in doubt:
the menu shows ONE item; how its value is spread over 5F08 / 5F0A is not settled. Still to do: decode the
menu line coding so each line is tied to its set-up byte.

Menu record layout as seen in the bytes (Read 11 December 2026, from 8DA0 on): item text (bytes 80h and up
stand for words from the word list) ending in 00, then one byte that differs per item, then the number of
choices, then the choices (each either one word byte or literal text ending in 00). Examples: `Cursor` + word
9A, 00, 0C, 02, word 8A / `Block`; `Key Click`, 00, 14, 02, words 8F 8E; `Margin` + word 81, 00, 25, 02, 8F 8E;
`Auto Repeat`, 00, 15, 02, 8F 8E; `Key Rollover`, 00, 31, 02, `Enabled` / `Disabled`. The word codes are decoded through setup_menu_word_pointers 920B: code 80h + i uses the i-th
pointer (Read). So 8E = "Off", 8F = "On", 81 = "Bell", 8A = "Line", 9A = "Type": the lines read "Cursor Type:
Line / Block", "Key Click: On / Off", "Margin Bell: On / Off", "Auto Repeat: On / Off" (first choice = value 0,
GUESS until the menu code is read). Codes A1h-ACh are the 12 speeds "50 Baud" ... "19200 Baud" (same order as
baud_divisor_table 0B2B), ADh-B6h the attribute-display choices (Underline, Inv/Und/Low, Und/Low, Low,
Blnk/Und/Inv, Und/Inv, Inv, Inv/Low/Blnk, Low/Blnk, Blnk), B7h-BFh Switches, Convenience, Function, PUSH,
Tabulation-Rack, Permanent, Reset to Initial, CONFIGURATION, Prohibited. **The per-item byte is the set-up byte's offset from 5F00, and the first choice is value 0 - VALIDATED**
by four items whose bytes the line set-up code reads: "Transmission Code Length" = 04 (5F04: 0 = 7 bit,
init_sio_channel_a), "Transmission Code Stop Bits" = 05 (5F05), "Transmission Code Parity" = 06 (5F06:
None / Even / Odd = 0 / 1 / 2, exactly as 0A85 decodes it), "Communication Clock" = 0F (5F0F). So the menu
gives the name of every set-up byte. Examples: 0C Cursor Type (Line / Block), 14 Key Click (On / Off),
15 Auto Repeat, 25 Margin Bell, 31 Key Rollover, 36h Terminal Nationality (12 choices), 2B Send Receive
Mode, 30 Communication Handshake (Off / XON/XOFF / DTR), 26 modem (Leased / Dialed / Inhibit), 28 Printer
Mode (Local/Rem. / Remote / Log), 2F Printer Form-feed (None / Before / After / Both), 2E Vertical Editing
Mode (Following / Preceding), 34 Numeric Pad, 22 Extended Control Mode, 27 PUSH-key Programming. See the table below.

### Every set-up item and its byte (decoded from the menu records 8DA0-91DF, Read 11 December 2026)

Value 0 = the first choice. Bytes 5F03-5F07 and 5F0B / 5F0F are confirmed by the line and printer set-up
code; the rest come from the menu records alone.

| Byte | Menu item | Choices (value 0, 1, 2, ...) |
|---|---|---|
| 5F0C | Cursor Type | Line / Block |
| 5F14 | Key Click | On / Off |
| 5F25 | Margin Bell | On / Off |
| 5F15 | Auto Repeat | On / Off |
| 5F31 | Key Rollover | Enabled / Disabled |
| 5F33 | Keyboard CAPS on power up | Off / On |
| 5F1B | Display Type Select | Normal / Inverse |
| | **Function Switches** | |
| 5F0D | Time-out  | On / Off |
| 5F16 | Bell | On / Off |
| 5F24 | Graphic Rendition Mode | Attr. / Underline / SGR |
| 5F2C | Underline Representation | Underline / Normal / Inv / Low / Inv/Low / Und/Inv / Und/Low / Inv/Und/Low / Blnk / Inv/Blnk / Low/Blnk / Inv/Low/Blnk / Und/Blnk / Blnk/Und/Inv |
| 5F21 | Carriage Return | CR / CRLF |
| 5F1F | Beginning of Line Wrap | Stop / Wrap |
| 5F23 | End of Line Wrap | Stop / Wrap |
| 5F29 | Roll/Page Mode | Roll / Page |
| 5F2A | Roll Type | Step / Smooth |
| 5F20 | Clear Lamps  | Both / Key / Syn |
| 5F27 | PUSH-key Programming | Allowed / Prohibited |
| 5F22 | Extended Control Mode | Off / On |
| 5F34 | Numeric Pad | Numeric / Function |
| 5F2E | Vertical Editing Mode | Following / Preceding |
| 5F28 | Printer Mode | Local/Rem. / Remote / Log |
| 5F2F | Printer Form-feed | None / Before / After / Both |
| 5F36 | Terminal Nationality | Norwegian / Danish / Swedish / SDS / USASCII / French / German / English / FAO / Swiss / Finnish / Icelandic |
| | **Communication Switches** | |
| 5F2B | Send Receive Mode | Simultaneous / Transparent |
| 5F10 | Echo  | External / Internal |
| 5F12 | Online | Online / Toggle |
| 5F0F | Communication Clock | ASY / ISO |
| 5F30 | Communication Handshake | Off / XON/XOFF / DTR |
| 5F26 | Modem  | Leased / Dialed / Inhibit |
| 5F04 | Transmission Code Length | 7 bit / 8 bit |
| 5F06 | Transmission Code Parity | None / Even / Odd |
| 5F05 | Transmission Code Stop Bits | 1 bit / 2 bit |
| 5F07 | Receiving Speed | 50  Baud / 75   Baud / 110  Baud / 134.5 Baud / 200  Baud / 300   Baud / 600 Baud / 1200 Baud / 2400 Baud / 4800  Baud / 9600 Baud / 19200 Baud |
| 5F03 | Transmission Speed | 50  Baud / 75   Baud / 110  Baud / 134.5 Baud / 200  Baud / 300   Baud / 600 Baud / 1200 Baud / 2400 Baud / 4800  Baud / 9600 Baud / 19200 Baud |
| 5F32 | Transmission Delay | None / 14ms / 28ms / 42ms |
| 5F35 | Break Length | 0.1 Sec / 0.5 Sec / 1.0 Sec / 2.0 Sec |
| 5F0E | Communication Mode | V24 / V11 |
| 5F09 | Printer Handshake | Off / XON/XOFF |
| 5F2D | Printer Code Format | 7even / 7odd / 8none / 8even / 8odd |
| 5F0B | Printer Speed | 50  Baud / 75   Baud / 110  Baud / 134.5 Baud / 200  Baud / 300   Baud / 600 Baud / 1200 Baud / 2400 Baud / 4800  Baud / 9600 Baud / 19200 Baud |

The printer Format is byte **5F2D**. The code at 9E16 turns it into the two bytes the printer port uses:
v = 5F2D + 1, plus 1 more when 3 or above (so 0..4 give 1, 2, 4, 5, 6); 5F0A := v AND 3 (parity: 0 none,
1 even, 2 odd) and 5F08 := bit 2 of v (0 = 7 bits, 1 = 8 bits). With printer_acia_control_table this gives
exactly 7even, 7odd, 8none, 8even, 8odd. So the earlier names (5F08 printer code length, 5F0A printer
parity) are now VALIDATED - they are working copies made from 5F2D, not menu items.

### Other text in the ROM (R8, Read 11 December 2026)

Screen texts start with two bytes, row and column (GUESS from the values, e.g. 0C 17 and 11 16), then text
using the same word codes as the menu:

| Address | Text | Used from |
|---|---|---|
| 027F | `ERROR NO.:` (the self-test error line; the code number follows) | 0243 |
| 1CBB | `PUSH-KEY MENU`, then `HEX CODE : ` | 1B40 |
| 8840 | `Make Tabulation-Rack Permanent` / `Reset to Initial Tabulation-Rack` (set-up page choices) | - |
| 884F | `Selection: Cursor up and down keys`, `Enter:  ENTER key   Exit:  ESC key` (set-up page help) | 85A7 |
| 8899 | `Locked`, `yes` | - |
| 88B1 | `Error in EAROM, call System Operator` - so the set-up store is an EAROM (electrically alterable ROM) | 87E2 |
| 8ABC | `PUSH-KEY MENU`, `HEX CODE : ` (second copy) | - |

The privacy-line text is not a fixed string: the host sends it (ESC ^, read earlier). No answerback text was
seen among the strings; whether the terminal has one is not checked.

## Still open

- What codes 86h / 87h (STX / ETX) mean to the graphics board - needs the board's own firmware (plan step R10).
- The set-up menu text and strings (plan step R8).
- Smooth roll: one scan line per step is a GUESS.

## Key code string table (read 12 December 2026)

- 3D09-3E08 `key_code_string_pointers`: 128 words, one per keyboard code AND 7Fh, each a pointer into
  the byte strings from 3E0B. The reader is 3CF7-3D08: (code AND 7Fh) x 2 + 3D09h, and the word goes to
  580Eh. It is reached for the keyboard codes the compare chain at 3CC2 does not take itself (84h,
  A0h-AFh, B0h-F3h, F4h and F8h-FDh go elsewhere). Earlier imports split it into `word_table_3d47` (its
  tail) and `table_3e55` (inside the strings). Read. What each string holds: not read yet.
- Set-up menu choices are stored as their place in the menu table counted from 0, for every line
  (menu_draw_choice_row, 1A41-1A45). So 5F24 Attr. / Underline / SGR = 0 / 1 / 2. Read.

## Interrupt vectors that jump through RAM (read 12 December 2026)

Each handler pushes HL, loads a RAM word and jumps there with XTHL; RET, so the routine run is
whatever the start-up code installed:
- RST 4 and RST 5 (028A): writes H into 5E21, then the word at 5C14 (host SIO handler 0294, installed at 0956).
- RST 5.5 (0423): writes H into 5E21, then the word at 5C16.
- RST 6 (0493): the word at 5C18 (printer ACIA handler 0499, installed at 0962).
- RST 6.5 (041D): the word at 5C1C.
Read in the code. Which routines 5C16 and 5C1C hold: not read yet.

- TRAP (03E5): acts only when word 5E0C is 8080h (corrected 13 December 2026: CPI 80h on H, then H + L must be 100h; first written as 8000h), which start-up sets once it is done; then sets 5E20 to 2 if it was non-zero, otherwise
  calls the routine in RAM word 5C12. Re-enables interrupts only if they were on (RIM bit 3). Read.
- RST 7.5 (0534), first part: writes the scroll row (5E1A) to TMS9927 port 36 and the cursor (5E16) to
  ports 3D/3C, and copies IN 60 bits 2-3 into 5DF7. It moves the hardware cursor; that it is the
  frame interrupt is not proven. Rest from 05AB not read.
- Byte queues (read 13 December 2026): sending to the host (0C53) writes OUT 00 at once when host
  state 5D51 is 0, otherwise queues the byte in the 32-byte ring buffer 5D31 (header 5D53).
  get_keyboard_byte (0CCC) takes from the ring buffer 5D9D (header 5DBD). Read.
- Printer queue (0FDF, read 13 December 2026): a 32-byte ring buffer at 5DC0 when 5DFE is 0, else a
  2000-byte buffer at [5DFF] with count 5DEF and read index 5DF3 wrapping at 7CFh. read_char_at_hl
  (146C, entry 1472 for the cursor) re-reads the screen byte while RIM bit 7 is set. Read.
- Attribute writes (read 13 December 2026): 2077 sets port 60 bits 0-1 to C (old bits kept in 5E27;
  208B restores them and reloads port 70 from 5DF6). write_attribute_at_cursor (13D4) loads port 70
  with the attribute (A AND 3Fh, OR 5E02, or keeping the top two bits of IN 70 when 5EF8 is set), calls
  2077 with C = 1 (ATRW in RetroCore's latch names) and stores to the screen address. Read; the
  ATRW name is RetroCore's, not checked against a schematic.
- Printer busy line (read 13 December 2026): 0D8B compares IN 60 bit 0 with the hidden set-up byte
  5F1C (not on the menu); in printer_tx_ready (04D7) a difference stops the send. So port 60 bit 0 is
  a printer ready/busy input whose active level 5F1C chooses. Read.

## Second ROM, 8000-8FFF (read 13 December 2026, comments in Ghidra)

- 851A, the set-up main menu: C+4 lines (C = 1, or 2 when 59AA is set); keys B2/B1/B8 move, ED
  (Enter) opens, DB leaves, FC prints the screen. Enter: 1 = page 8D98, 2 = 8E40 (gate 8763),
  3 = 9032 (59C9 := 3), 4 = 88D9 (gate 876E), 5 = 9F26, 6 = 8D3A. The EXIT page has 4 lines marked
  "y"; on leaving, line 1 packs 5F00 into the store (015D), 2 the same and 59C9 := 0, 3 saves the tab
  rack (9E31), 4 unpacks it (9E6F). After leaving: keyboard 20h or 30h if 5F31 changed; 97F8 if 5F26
  or 5F12 changed; 5F26 := 2 if 5F0E is set. 87D7 shows an error text and stops for good. Read.
- 89C8, the push-key editor's key handler: FC print screen, CF next key as a plain character, CE
  read a hex byte (01C3), B8/B1/B2 choose key line 1-16, B3/B4 move. A character 00, A0-AF or F8-FF
  is refused. Read (89C8-89DB checked again by the main session).
- 8D3A (set-up page 6) writes 59AA to store index 4Fh, swaps store bytes 00-0A and 10-19 with the
  bytes 3Ah further on, copies 59AB onward to 5C10-5C2D, sets SP to 5FFD and jumps to XX07 (XX = 59AA),
  never returning. What the swapped halves mean: not known. Read.
- 842A sends the byte in 5814 through 8B41 and 0BFB until carry clears, then 5819 := 5F32. 8B56
  polls 5815 (11h -> 00D0, 13h -> 00D3), 594B (9826), 594C (9813) and 5817 (8B2E). 8B8C sends a
  number as three decimal digits. Read.

## Second ROM, 9000-9FFF (read 13 December 2026, comments in Ghidra)

- 9D94 is not a table of its own: it lies in the printer character table 9A16-9E15, read by
  printer_char_translate at 99F2-9A04 as 9A16 + 16 x character + 5821 (the national column).
  So the printer gets the national characters too. Read (99F2-9A04 checked again by the main session).
- 9511 put_host_char_on_screen writes the character (national ones through page 1, 0181 A=1/A=0),
  then cursor right with wrap (0076) and on carry clears row 1 and rolls (00F7, 006A).
- 9700 waits on the graphics link and dispatches each byte of 80h or more on its low 3 bits through
  9729 (80h 9739, 81h 973F, 82h 9748, 83h 9751, 84h 9754, 85h 9767 bell, 86h 976D, 87h ends the wait).
  82h and 83h pass the next link byte to the printer queue (9748).
- Line state machine: 9826/97F8/9805/9813 build a state from 5948, 5F26, 5DF7 and 5F12 and walk the
  table at 8477 (6 bytes a row, FFh ends); 9889 applies the result (keyboard bytes 0F/07/17 and
  0D/05/15, timer 00DF, 5DF8, 5948 := E AND 0Fh). 5948 = line state number, 594E = output word.
- 9E31 packs the 80 tab stops at 5954 (first column in bit 7) into set-up store bytes 10h-19h;
  9F96 is the tab rack editor (B4/B3 move, space clears a stop, any other key sets '+').
- 947E sends keyboard codes 10h, 09h, 0Ah, 0Bh (004F adds 8 to codes 1-8). 9605 restores state
  and resends keyboard codes from 581A and 5855. What these keyboard codes show: not known.

## Main ROM, 2000-3FFF (read 13 December 2026, comments in Ghidra)

- Main loop 2223: every handler returns through the word at 5806 (221F LHLD 5806, PCHL). While 5816
  is 0 a host byte goes to the handler in 5800; with no host byte and 5F24 = 5F2B = 0 a background
  pass gives every screen cell the attribute of the last mark (10h-1Fh) to its left (2243-2297); the
  keyboard side takes bytes from the key string at (580E), then (5808), then the keyboard, and hands
  them to the handler in 5804. 5816 is set by DC3 and cleared by DC1 from the keyboard side when 5F30 = 1.
- ESC N c (28C0, checked again by the main session): space prints a space; 21h-7Eh is written as
  c OR 80h; anything else is dropped.
- set_tab_stop_command 2777 is dead code: its only reference (273D) is never reached.
- CSI g (3A3C): 0 -> 9EFE, 3 -> 9F08. CSI n (3A77): column halved on a 581B = 41h row.
  CSI L/M without vertical editing (5F2E = 0) go to 39D3/39DA, CSI M with it to 39E1.
- 3C1A, communication handshake by 5F30 (0: carry set; 1: byte back; 2 or more: DTR/RTS set from
  5E1F, both for DC1): no caller found.
- FF-prefixed keyboard bytes (23AD): FF 80-8F are translated and sent to the host; FF C0/C1 clear and
  set 581F, which takes a further 20h off translated codes 80h and up (2B98). Which keys send them: not known.

## Main ROM, 0000-1FFF (read 13 December 2026, comments in Ghidra)

- Start-up 01E8: ports 50/60 and the TMS9927 set, stack 5FFF; a module signature at 8000/8001 runs
  0907 and jumps to 8002; otherwise the self test 065F (skipped when 5E0C is already 8080h), then 0907,
  "ERROR NO.:" on failure; then 5E0C := 8080h, modules looked for at 2100 and C000, "???" and a stop if none.
- 0907: clears RAM, sets the port copies, installs every RAM hook, unpacks the set-up store (field table:
  5F00-5F23 map to store bytes 0-10) and starts keyboard, host lines, printer and screen.
- Host SIO interrupt 0294: both channels' receive, transmit, errors and line state; XOFF (13h) when the
  receive count 5D2E reaches 5E3C (data 5C2E, header 5D2E; an older comment had these swapped).
  The keyboard interrupt fills the keyboard queue 5D9D at 0452.
- Keyboard bytes DCh-DFh (0444 -> 0465): 5E0B := bit 0; with bit 1 set the terminal waits, port 60
  bit 3 on, until the next such byte. What 5E0B is for: not known.
- RST 7.5 rest 056F-0651: port 60 bits 3 and 4, screen-off countdown 5E22 (A421h, reset by any key,
  off when 5F0D is set), printer wait count 5E29, three software timers (count and routine at
  5C00/5C02, 5C04/5C06, 5C08/5C0A), exit through hook 5C1A. Tick rate: not known.
- Printer ACIA interrupt 0499/04BA: transmit, receive (8-byte buffer 5DE4), errors, XON/XOFF when 5F09
  is set, busy wait 5E29 := 1068h. Printer control byte from table 0B43 (5F08/5F0A), divisor from 0B2B
  (5F0B).
- Screen routines 1362-1EDE: cell write, fill, copy, row save and restore (packed 3 bytes per 2 cells,
  low 4 attribute bits only, and 2 bytes per cell), delete and insert n cells (1729, 176C). 150C clears
  screen memory rows 60h-79h. 1A6B prints a set-up line label with "*" when the setting differs from
  the copy at 5EB8. 1B2F is the push-key menu editor.
- Found on the way: 093E loads HL = 258h before the wait 1F0C, which counts BC, so that wait lasts
  whatever BC holds.
- Chip register decodes in these comments (Z80 SIO, MC6850, 8253) were written from memory of the
  datasheets, not checked against a copy held here.


## Work RAM 5800-5DFF named (13 December 2026, names and plate comments in Ghidra)

87 addresses commented, 76 named, each from the code that reads and writes it (found by searching the
ROM bytes for LDA/STA/LHLD/SHLD/LXI with the address, kept only where Ghidra shows the instruction).
Main groups (full list in the Ghidra plate comments):
- Handler words: 5800 host byte handler (default copy at 5802), 5804 keyboard-side handler, 5806
  return word of the main loop; 5808 / 580E pointers into a PUSH-key text and a function-key string
  being sent as if typed.
- 5819 send_delay_ticks: set-up byte 5F32 loaded after each byte to the host (844C-8453, checked by
  the main session), counted down once per RST 7.5 interrupt (3C70-3C78); the sender waits for 0.
- CSI reader 5857-5859 (up to 15 one-byte parameters from 5859); DCS P (push-key load) buffer
  5868-5897 and helpers 5899-589C; ESC ^ saved state 589E-58A2 and the 160-byte copy of row 25 at 58A3.
- Software timers 5C00-5C0B (count and routine per slot) and the RAM vectors 5C10-5C2C (RST 1, TRAP,
  RST 7.5 chain, RST 6.5, host and keyboard byte hooks, line-change, flow-control, error hooks).
- Queues: host receive (header 5D2E), host send 5D31 (32 bytes, header 5D53), channel B receive 5D56
  and send 5D79, printer send 5DC0 (header 5DE1), printer receive 5DE4 (8 bytes), and the 2000-byte
  printer buffer at F800 (5DEF-5DFF), used only when set-up store byte 5Bh reads 'B' (2197).
- Still "meaning not known" (uses written down): 580A, 581C, 5823, 594D, 5951, 5952, 5DF9.

## RAM 5E00-5FFF named (13 December 2026, names and plate comments in Ghidra)

32 addresses commented; every address with a reference now has a comment. Main finds:
- 5E02 attr_top_bits (OR-ed into every port 70 write by 1F00); 5E18 / 5E19 decide port 60 bits 4 and
  3 at each tick (set through entries 0046-0049 and 0040-0043, so STX/ETX's 5E19 drives bit 3).
- 5E0B: bit 0 of keyboard byte DCh-DFh; 8763 then prints "Locked" (text 8899).
- 5E21: set by the RST 4/5 and RST 5.5 entries; the tick then restarts the screen-off count 5E22.
- Set-up menu state 5E2E-5E3A (page header, first and last line, the setting pointer 5F00+n at 5E35,
  the copy of the values at page open 5EB8, choice count, token text).
- Hidden set-up bytes: 5F00 = channel B code length (write register 5, 09F7-09FA, the way channel A
  uses 5F04), 5F01 / 5F02 = channel B stop bits and parity by the same pattern (meaning of the values
  not read), 5F17 = copy of Printer Handshake 5F09 (870E), 5F1C = printer busy level.
- Not known: 5E08 (a hook word jumped to at 19D9), 5E0A (read only by the keyboard self test at 08AC).

## Character generator wiring, from the TDV 2200 Hardware Manual (13 December 2026)

Source: TDV 2200 Hardware Manual, part 393541 revision 0, October 1980 (scan by Torfinn Ingolfsen,
TDV-392894-0-EN.pdf), sheet 3 of 4 of main board 961041 (read from the drawing, not the OCR, which is
wrong here). On THAT board the character generator U63 is a 2716/2732: address = character code
LC0-LC6 (latched by U64 74LS273 from the display data bus CB0-CB6), LC7 through switches SW10/SW11,
the scan row RS0-RS3, and the top address pin through SW16/SW17. No attribute line reaches U63.
U67 (74S471) there is the display memory "ADDRESS DECODER PROM", and U55 (IM5624) turns the latched
attribute bits into ATTR0-3 for the video board; neither is in the character generator's path.
The TDV 2200/9 S board has a 27128 at U63 (16 KB, two more address lines), so it is a later board
and this sheet does not show how its extra lines (the page bits 5E02 bits 6-7 / port 70) are wired.
NOT KNOWN until a 9 S main board schematic or the board itself is read.

From Torfinn Ingolfsen's notes (tingo.homedns.org comphistory/tdv2200): his ND 320 is a TDV 2200/9 S
(firmware 965090 rev 22, character generator 965115 rev 1, current loop adapter 961145); his ND 246 is
a TDV 2200/9 (not 9 S) with U31 MK37013P, U32 2764, U33 2716 and a 2732 character generator 961825, and
an ND 246 keyboard (NEC 8035 and a 2716) that works on the ND 320 terminal.

## ESC A to ESC L settled (13 December 2026)

The TDV 2200/9 S User's Guide (the scan on the NAS, NorskData/Terminaler/TDV2200, pages 32-33,
section 10.1 "The Character Generator") prints every set with its codes. Checked against the U63
dots (965115 -2-): ROM picture = bank x 100h + quarter + (character - 20h), bank 1 for ESC A-D,
2 for ESC E-H, 3 for ESC I-L, quarter 00/40/80/C0. Samples: ESC A 20h = 100h '#', ESC A 21h = 101h
'@', ESC B 20h = 140h 'A grave', ESC H 20h = 2C0h outlined heart, ESC H 24h = 2C4h filled heart,
ESC J 30h = 350h box, ESC L 20h = 3C0h dot grid (unassigned). The page bits reach U63 by wiring
not drawn in any manual held, but the mapping itself is now proven. RetroTerm's
WriteGraphicPageCharacter already does this. The Greek set is ESC N (ROM 80h-FFh, 28C0 writes c + 80h);
the OCR's "ESC A: CHARACTER SET 2" is a misreading of the scan.


## Key strings: what each keyboard code sends (U93 3D09, read 20 December 2026)

VALIDATED by reading the ROM bytes and the code that uses them. U93 3CC2 sends keyboard codes below A0h and
B0h-F3h to 3CF7: (code AND 7Fh) x 2 indexes the 128-word table at 3D09, and the word is stored in
keystring_send_ptr (580E). 229A then sends the bytes it points at, one at a time, until a zero byte. So a
code and the same code plus 80h send the same string. "(empty)" means the string is only the zero byte:
that key sends nothing through this table. Bytes are hex; printable ones are shown as their character.
Which physical key gives which code is in the keyboard ROM, not here. Codes A0h-AFh, 84h and F4h-FDh
go elsewhere first (3CC2: 83D7, 83C5, 83A9, 8381, 83D4, 83FB, 8413).

| Code | String at | Sends |
|---|---|---|
| 00/80 | 3E09 | 0E |
| 01/81 | 3E0B | 02 |
| 02/82 | 3E0D | 01 |
| 03/83 | 3E0F | 03 |
| 04/84 | 3E11 | 0F |
| 05/85 | 3E13 | 15 |
| 06/86 | 3E15 | 09 |
| 07/87 | 3E17 | 09 |
| 08/88 | 3E19 | 12 |
| 09/89 | 3E1B | 11 |
| 0A/8A | 3E1D | 14 |
| 0B/8B | 3E1F | 0 0 0 |
| 0C/8C | 3E23 | 0 0 |
| 0D/8D | 3E26 | = |
| 0E/8E | 3E28 | + |
| 0F/8F | 3E2A | 15 |
| 10/90 | 3E2C | 07 |
| 11/91 | 3E2E | 05 |
| 12/92 | 3E30 | 0 0 0 |
| 13/93 | 3E34 | 07 |
| 14/94 | 3E36 | 05 |
| 15/95 | 3E38 | 0 0 |
| 16/96 | 3E3B | 1A |
| 17/97 | 3E3D | 13 |
| 18/98 | 3E3F | = |
| 19/99 | 3E41 | 09 |
| 1A/9A | 3E43 | 0A |
| 1B/9B | 3E45 | (empty) |
| 1C/9C | 3E46 | 1F |
| 1D/9D | 3E48 | 1E |
| 1E/9E | 3E4A | ESC |
| 1F/9F | 3E4C | + |
| 20/A0 | 3E4E | (empty) |
| 21/A1 | 3E4E | (empty) |
| 22/A2 | 3E4E | (empty) |
| 23/A3 | 3E4E | (empty) |
| 24/A4 | 3E4E | (empty) |
| 25/A5 | 3E4E | (empty) |
| 26/A6 | 3E4E | (empty) |
| 27/A7 | 3E4E | (empty) |
| 28/A8 | 3E4E | (empty) |
| 29/A9 | 3E4E | (empty) |
| 2A/AA | 3E4E | (empty) |
| 2B/AB | 3E4E | (empty) |
| 2C/AC | 3E4E | (empty) |
| 2D/AD | 3E4E | (empty) |
| 2E/AE | 3E4E | (empty) |
| 2F/AF | 3E4E | (empty) |
| 30/B0 | 3E4F | 03 |
| 31/B1 | 3E51 | 1C |
| 32/B2 | 3E53 | 0B |
| 33/B3 | 3E55 | 18 |
| 34/B4 | 3E57 | 08 |
| 35/B5 | 3E59 | 16 |
| 36/B6 | 3E5B | (empty) |
| 37/B7 | 3E5B | (empty) |
| 38/B8 | 3E5C | 1D |
| 39/B9 | 3E5E | (empty) |
| 3A/BA | 3E5F | 1E |
| 3B/BB | 3E61 | 1F |
| 3C/BC | 3E63 | 02 |
| 3D/BD | 3E65 | 0E |
| 3E/BE | 3E67 | ESC |
| 3F/BF | 3E69 | (empty) |
| 40/C0 | 3E6A | 01 |
| 41/C1 | 3E6C | 16 |
| 42/C2 | 3E6E | (empty) |
| 43/C3 | 3E6F | 0C |
| 44/C4 | 3E71 | 17 |
| 45/C5 | 3E73 | 06 |
| 46/C6 | 3E75 | 05 |
| 47/C7 | 3E77 | 05 |
| 48/C8 | 3E79 | 06 |
| 49/C9 | 3E7B | 15 |
| 4A/CA | 3E7D | 15 |
| 4B/CB | 3E7F | (empty) |
| 4C/CC | 3E80 | (empty) |
| 4D/CD | 3E81 | 0D |
| 4E/CE | 3E83 | (empty) |
| 4F/CF | 3E84 | (empty) |
| 50/D0 | 3E85 | 04 |
| 51/D1 | 3E87 | 10 |
| 52/D2 | 3E89 | 19 |
| 53/D3 | 3E8B | 09 |
| 54/D4 | 3E8D | 11 |
| 55/D5 | 3E8F | 14 |
| 56/D6 | 3E91 | 1A |
| 57/D7 | 3E93 | 12 |
| 58/D8 | 3E95 | 13 |
| 59/D9 | 3E97 | 0C |
| 5A/DA | 3E99 | 17 |
| 5B/DB | 3E9B | ESC |
| 5C/DC | 3E9D | (empty) |
| 5D/DD | 3E9D | (empty) |
| 5E/DE | 3E9D | (empty) |
| 5F/DF | 3E9D | (empty) |
| 60/E0 | 3E9E | 0 |
| 61/E1 | 3EA0 | 1 |
| 62/E2 | 3EA2 | 2 |
| 63/E3 | 3EA4 | 3 |
| 64/E4 | 3EA6 | 4 |
| 65/E5 | 3EA8 | 5 |
| 66/E6 | 3EAA | 6 |
| 67/E7 | 3EAC | 7 |
| 68/E8 | 3EAE | 8 |
| 69/E9 | 3EB0 | 9 |
| 6A/EA | 3EB2 | - |
| 6B/EB | 3EB4 | . |
| 6C/EC | 3EB6 |   |
| 6D/ED | 3EB8 | 0D |
| 6E/EE | 3EBA | 08 |
| 6F/EF | 3EBC | (empty) |
| 70/F0 | 3EBD | 19 |
| 71/F1 | 3EBF | 04 |
| 72/F2 | 3EC1 | 10 |
| 73/F3 | 3EC3 | (empty) |
| 74/F4 | 3EC4 | 0F |
| 75/F5 | 3EC6 | (empty) |
| 76/F6 | 3EC6 | (empty) |
| 77/F7 | 3EC6 | (empty) |
| 78/F8 | 3EC6 | (empty) |
| 79/F9 | 3EC6 | (empty) |
| 7A/FA | 3EC6 | (empty) |
| 7B/FB | 3EC6 | (empty) |
| 7C/FC | 3EC6 | (empty) |
| 7D/FD | 3EC6 | (empty) |
| 7E/FE | 3EC7 | 08 |
| 7F/FF | 3EC9 | (empty) |
