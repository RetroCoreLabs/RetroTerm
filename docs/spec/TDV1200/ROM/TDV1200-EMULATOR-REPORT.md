# TDV 1200 in RetroCore: what it would take

First draft 10 December 2026, written too early. Brought up to date 13 December 2026 with what was
read in Ghidra since then. Every line is labelled:

- **ROM**: read in the TDV 1200 firmware in Ghidra (program `/TDV1200-main`); the address is given.
- **PHOTO**: read off the board photos (the TDV-1200 Photos folder in the Tandberg hardware archive,
  outside git).
- **MANUAL**: from an ND or Intel manual; the document is named.
- **RC**: checked in the RetroCore source (Nuget folder); last checked 13 December 2026.
- **WEB**: from terminals-wiki; not checked.
- **from <document>**: taken from that document and not checked again for this report.
- **NOT KNOWN**: nothing should be built on it until it has been read, measured or photographed.

The detailed evidence is in `README-Ghidra-TDV1200.md` (start-up, ports, chips, texts),
`TDV1200-FIRMWARE-SEQUENCES.md` (every sequence, compared with ND-12054-1) and the TDV 1200 part of
`ghidra-command-lists.md`, all in this folder. This report sums them up.

---

## 1. Short answer

1. The processor board can be built in RetroCore. It has an Intel 80186 (or 80188), two serial
   chips, three static RAM chips and two ROMs. RetroCore already has the CPU instructions and both
   serial chips. (ROM, PHOTO, RC)
2. **The main missing piece is the 80186's own built-in devices**: the interrupt controller, three
   timers, two DMA channels and the chip-select registers. The firmware uses all of them, and
   RetroCore still has none of them (searched again 13 December 2026). (ROM, RC)
3. **An Intel 82586 network chip (or something that is set up exactly like one) sits at I/O 0280
   and 0300.** The start-up writes the 82586's set-up blocks word for word as Intel's manual
   describes them. RetroCore has an 82586. Which chip on the board it is, is NOT KNOWN. (ROM,
   MANUAL, RC)
4. **The screen cannot be built yet.** No display chip has been tied to any port or memory address.
   The picture is made on a separate video board (WEB: "J7 - to video board"), which is not in the
   photos, and no ROM or schematic for it is here. (PHOTO, NOT KNOWN)
5. **The firmware is a DEC VT220 with VT100 and VT52 modes** ("VT 220 Emulation", "TDV 1200/17 SW :
   967200"), not the ND native terminal described in ND-12054-1. Its sequences are now read in full
   down to the handlers (section 6). (ROM)
6. **Graphics:** the TDV 1200 had a graphics option. The manual's graphics menu offers a
   1024 x 1024 graphics page, four grey levels, a mouse and printing of the graphics page. **No
   graphics command code has been found in these ROMs** (no Tektronix or vector code found, search
   only). They are the "1200/7" NOTIS / VT 220 firmware; where the graphics commands live is NOT
   KNOWN. (MANUAL, ROM)

---

## 2. Which firmware this is

| Item | Value | Label |
|---|---|---|
| ROMs | U5 64 KB (`TDV1200_U5_01.0_967200.bin`, Intel D27512), U15 128 KB (27C010) | ROM, PHOTO |
| Texts in the ROM | message 1559 (617h) "VT 220 Emulation" and 1560 (618h) "TDV 1200/17 SW : 967200", both passed by E000:96D0 to the revision page (title 512 "Firmware Revision Levels", row "Emulator  : "); "RUBY" and "TDV 1200/17" at C3C2:5E50; U5 version "05.4" at FCA3:0E82; U5 also starts with "01.0" | ROM (from README-Ghidra-TDV1200.md) |
| Which text goes on which row of the revision page | NOT KNOWN (row numbers not traced) | - |
| Matching manual | **ND-812061-1 "ND Display Terminal 1200/7 NOTIS/VT220 Operator Guide"** (`docs/spec/TDV1200/ND-812061-1-EN.pdf`, a scan with no text layer, read from the cover on 10 December 2026) | MANUAL |
| Not this firmware | ND-12054-1 Functional Specification describes "alpha emulator 3.03, graphic emulator 3.01". This ROM has no rectangle finals `s t u z { \| } ~` in its CSI handler (table E000:4E60), so it is not that version | ROM, MANUAL |
| Languages of the texts | message tables for English (byte 7263 = 0), German (2) and French (3); tables 1, 4 and 5 give the same words as table 0 for the numbers read | ROM (from README-Ghidra-TDV1200.md). That 7263 is the language is GUESS, NOT VALIDATED (from ghidra-command-lists.md) |

So the dumps are the NOTIS/VT 220 variant. The ND native variant described in ND-12054-1 (rectangles,
2115 mode, ND single shifts) needs a different ROM set, and none is here. Whether 01.0 is older than
3.03 or a different product line is NOT KNOWN.

---

## 3. The chips

### Processor board (order no. 967041, rev 1.5, week 12/91)

The revision was first read as "11.5" (README-Ghidra-TDV1200.md, step A3), then as "1.5" from the
same photo (step A4c). "1.5" is the later reading.

| Chip | What it is | How it is found | In RetroCore? |
|---|---|---|---|
| CPU (under a clip, 68-pin PLCC socket "ITT CANNON LCS-68") | Intel 80186 or 80188 | ROM: the reset code writes the chip-select registers at FFA0-FFA8 and uses ENTER (C8, checked at C000:000E). The marking is hidden (PHOTO). terminals-wiki says 80188 (WEB, not checked). New hint: the start-up writes 0 into the 82586's bus-width byte, which tells the 82586 it is on a 16-bit bus (Intel 82586 manual 210891-002 section 3.1.1); that points to the 80186. NOT VALIDATED until the chip is seen | **Instructions: yes**, `CPU.Intelx86` level Intel80186 (RC) |
| 80186 built-in devices at I/O FF00 | interrupt controller (FF20-FF3E), timers 0-2 (FF50-FF66), chip selects (FFA0-FFA8), DMA channels 0-1 (FFC0-FFDA) | ROM: all used | **No.** Searched 10 and 13 December 2026 for FFA0, UMCS and peripheral control block: nothing (RC). The PC chips 8259/8253/8237 in `Chips.Intel` have different registers; their logic may be reused, their register layout cannot |
| U10 MC2681P | dual serial chip (DUART), I/O 00-0F | ROM: register use checked against the MC68681/2681 data sheet; port 0C (do not use on the 2681) is never touched | **Yes**, `Chips.Motorola\DUART\SCN2681` (RC); its use is not checked register by register |
| U28 MC68B50P | ACIA serial chip, I/O 80-81 | ROM, PHOTO | **Yes**, `Chips.Motorola\ACIA\MC6850` (RC) |
| 3.6864 MHz crystal | DUART baud clock | PHOTO | - |
| RAM: KM62256 32 KB, U17 MB8464A 8 KB, U30 M5M5165 8 KB, BAT1 battery | static RAM, part kept by battery | PHOTO; which RAM the battery keeps: NOT KNOWN | Plain memory |
| U5, U15 | the two ROMs; U15's first half at C0000-CFFFF, second half at E0000-EFFFF | ROM: all 127 far calls use segment C000 or E000 and land on routine starts with that placement. How the board wires it, and whether anything answers at D0000-DFFFF, is NOT KNOWN | Plain memory |
| U6, U16 | empty sockets; jumper ST4 "8K RAM / 16K PROM" | PHOTO | - |
| U32 SCX6206 "TDV1002" | Signetics gate array, Tandberg custom part | PHOTO; function NOT KNOWN (display logic is a GUESS, NOT VALIDATED) | No, and cannot be built without knowing what it does |
| U31 "967155", U12 "96715x" | programmed parts (PAL/PROM) | PHOTO; "address decoding" is a GUESS | - |
| Second 68-pin chip under a heat sink | marking hidden | PHOTO; which of the two square chips is U33 and which U39: NOT KNOWN | - |
| **Intel 82586** at I/O 0280 and 0300 | the start-up writes the 82586's set-up blocks exactly as its manual says | ROM, checked against Intel's 82586 manual 210891-002 (June 1983) section 3.1: **the memory layout matches** (see section 4). No 82586 is visible on the photos; it could be under the heat sink or the clip | `Chips.Intel\Intel82586` exists (RC) |
| Device at I/O 0180-0183 | four write-only registers of 6 bits plus two control bits each | ROM (set_ports_0180_0183_from_args, F000:092A). What chip and what they control: NOT KNOWN | - |
| Oscillators Y3 38.667 MHz, Y4 42.350 MHz | two clocks | PHOTO; "pixel clocks for 80 and 132 columns" is a GUESS | - |

### Video board and keyboard

| Part | What is known |
|---|---|
| Video board | The processor board has a "J7 - to video board" connector (WEB, terminals-wiki photo list). The board itself is not photographed here. Which chip makes the picture, where screen memory sits and how characters are drawn: **NOT KNOWN**. All 157 IN/OUT instructions are in U5; none goes to a port that can be tied to a display chip (ROM). The ports once listed as "display hardware" (0280, 0300) turned out to be the 82586 |
| Character patterns | the firmware keeps character patterns of 16 bytes per code, indexed by set x 128 + code (read_16_bytes / write_16_bytes, E000:3E48 / E000:3E24 through F000:592C / F000:5A48); the soft-character load writes them | ROM (from ghidra-command-lists.md). Where that table is and whether the video board reads it: NOT KNOWN |
| Screen | 14 inch, 70 Hz, monochrome, 720 x 454 (WEB, not checked). 80 or 132 columns (`CSI ? 3 h/l` calls switch_columns_80_132_esc E000:56CE); 24 or 25 lines (`CSI < 5 h/l`, set_row_count_24_plus_4731 E000:8AAA) (ROM) |
| Keyboard | Which line it is on is NOT KNOWN. The ACIA is a candidate (the firmware watches six special codes 7398-739D in bytes received through it), but not proven. Key codes are handled in handle_key_code / handle_special_key_code (E000:632C): A0h-A7h and A8h-AFh soft keys 0-7, 86h back to the terminal key level, DEh / DFh send a break, C6h a compose key building ISO 8859-1 letters from two keys (table C3C2:57EC), 9Ch / 9Dh switch two keyboard flags, FBh a prefix that makes the next 9Ch / 9Dh switch its flag off (ROM, from ghidra-command-lists.md). Which physical keys send 9Ch, 9Dh, FBh, C6h, CAh and the set-up keys B1h..: NOT KNOWN |
| Mouse | U5's test texts include "Mouse Test" (ROM, from README-Ghidra-TDV1200.md); the manual has a mouse on Line A or B (MANUAL). Mouse code not traced |

---

## 4. How the chips are connected (from the code)

| Wiring | Value | Label |
|---|---|---|
| Upper memory, chip select UCS | C0000-FFFFF, the two ROMs | ROM (UMCS C038) |
| Lower memory, chip select LCS | 00000-3FFFF; RAM, stack at 0000:23E8 | ROM (LMCS 3FF8) |
| Middle memory, MCS0-3 | 40000-7FFFF in four 64 KB blocks; what is there is NOT KNOWN | ROM (MMCS 41F8, MPCS A0BF) |
| Data segment | DS = 0 in all code: set at reset, every interrupt handler loads 0, the only other DS loads save and restore it. So the data addresses below are RAM in segment 0. Segment C3C2 is only a far segment for ROM tables | ROM (from ghidra-command-lists.md) |
| I/O chip selects PCS0-6 | 128 bytes each from I/O 0000: PCS0 00-7F DUART, PCS1 80-FF ACIA, PCS2 0100 (port 0101 written FFh at F000:0DAB), PCS3 0180-0183, PCS4 0200, PCS5 0280, PCS6 0300 | ROM (PACS 0039) |
| Interrupt pins | INT0 vector 12 (handler only ends the interrupt; replaced at start-up when a far pointer is stored), INT1 13 (isr_int1_duart), INT2 14 (ACIA receive), INT3 15 (handler at F000:1668 works on the 82586 blocks and writes port 0200), NMI restarts the terminal | ROM; what drives INT0 and INT3 on the board is NOT KNOWN; port 0200 as "82586 interrupt acknowledge" is a GUESS |
| Interrupt priorities | INT3 level 7, timers 6, INT2 5, INT1 4, INT0 3 (edge), DMA 2; all unmasked | ROM (reset_start F000:FF80) |
| DMA channel 1 | serial receive into a ring buffer at 7314 | ROM |
| DMA channel 0 | used by `dma0_start_transfer`; for what is NOT KNOWN | ROM |
| Timers 0-2 | timer 1 one-shot; timers 0 and 2 share a handler with the DUART work | ROM |
| Serial lines | two DUART channels, each with its own speed, parity, stop and data bits: channel 0 from set-up bytes 4715-4719, channel 1 from 4722-4726; transmit speed in the low and receive speed in the high half of the speed register, so each line can send and receive at different speeds; 13 speeds 50 to 38400 (speed table F000:01A4) | ROM (from ghidra-command-lists.md; rates read from the 2681 data sheet) |
| Set-up memory | 92 set-up bytes in RAM at 46E6, a saved copy at 1B7A (marker 98h) | ROM. Whether 1B7A keeps its contents with the power off: NOT KNOWN |
| 82586 | port 0300 written 0 (start_up_clear_port_300_and_save_top_words, F000:03D4) then the blocks are written; port 0280 written 0 after the command block is filled (port_0280_write_start). By the manual these are reset and "channel attention" | ROM; which port is which by the manual: from README-Ghidra-TDV1200.md |
| 82586 memory | the CPU writes the bus-width byte at 0000:FFF6 (0 = 16-bit bus) and the next-block address 7938 at 0000:FFFC/FFFE; at 7938: busy 1, control block offset 7798, base high byte E0h | ROM, checked in Ghidra 13 December 2026 (F000:03DA-0443). The 82586 manual puts these at FFFFF6-FFFFFE. So the 82586 finds at its FFFFFx what the CPU wrote at 0FFFx, and a base of E00000h reaches what the CPU wrote at 0000:7798: its address bits above A15 do not seem to select anything. That reading is a GUESS, NOT VALIDATED |
| What the 82586 is used for | NOT KNOWN. It is a network chip; nothing read so far sends or receives a network frame |

---

## 5. What a RetroCore TDV 1200 needs, in order

1. **80186 built-in devices** as one chip in `Chips.Intel`: interrupt controller, timers, DMA and
   chip selects at FF00. This is new work and is needed before the firmware will run at all,
   because every interrupt handler ends by writing FF22. The registers come from the 80186/80188
   Hardware Reference Manual in the TDV-1200 Datasheets folder.
2. **The machine frame**, following `RetroCore.Machines.TdvFamily` and the TDV 2200 machine: ROM at
   C0000/E0000/F0000, RAM in the lower block, DUART at 00, ACIA at 80.
3. **The 82586 at 0280/0300**, wired so that its top-of-memory pointer reads the CPU's 0000:FFF6
   (section 4). RetroCore's 82586 may fit; how its addresses are cut down to the 80186's memory is
   the open point. Without it the start-up waits on the busy byte (port_0280_write_start counts
   down from 2200h).
4. **Run the power-on test and the set-up screen with no display**, reading screen memory directly
   to see what it writes. This is the cheapest way to find the screen memory layout. Before
   F000:586D the power-up screens use U5's texts; after it the terminal and its set-up pages use
   U15's (ROM).
5. **Find out what is at 0180-0183**, and what the 82586 is for. A photo of the chip under the heat
   sink and the chip under the clip, or of the solder side under them, would settle which chips
   they are.
6. **The video board.** It needs photos of the board and its chips, or a schematic. Until then
   there is no picture.
7. **Graphics** only once the graphics option's ROM or board turns up.

What needs a person with the real terminal (steps 5 and 6, plan items A3 and A4c): photos of the
chip under the heat sink, the chip under the clip, and the video board; which keys send the
special key codes; whether the battery keeps the set-up copy.

### Still open in the firmware (no machine needed, low value)

- What the `CSI < 6`, `< 7`, `< 8` stores change on screen; `CSI w` with 0, 1 and 4 (from PLAN.md
  item R-A-SEQ).
- The meaning of the settings bytes in the set-up menu words (PLAN.md item C1).
- The cell reports `CSI / @`, `CSI row;col / A` and the `/ B`, `/ C` replies (E000:047C): reply
  fields not decoded, and what triggers E000:047C is not found.
- Message numbers 20000 and up: no code writes their table entry (54CE); not found.
- 13 IN/OUT places take their port from a register; all resolved to known ports except the one
  read by duart_channel_loopback_test (F000:0250).

---

## 6. Feature comparison

Sources: this ROM (`TDV1200-FIRMWARE-SEQUENCES.md`, ROM); ND-12054-1 and ND-12045 for the 1200
(MANUAL); the TDV 2215 Functional Specification, firmware revision level 11
(`docs/spec/TDV2215/TDV2215.md`); the TDV 2200/9 S ROM (`TDV2200-9S-FIRMWARE-FINDINGS.md` in this
folder); and, as in the first draft, the TDV 2200/9 S user guide, RetroCore's
`tdv2200-9s-hardware-facts.md` and RetroTerm's comparison table
(`docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md` section 10). Cells marked "(first draft)" come from
those last sources and were not checked again.

| Feature | TDV 2215 | TDV 2200/9 S | TDV 1200 (this ROM) |
|---|---|---|---|
| Year / manual | 1983, firmware level 11 | mid-1980s (first draft) | 1988 manuals; this board 1991 |
| Processor | Intel 8085 (first draft) | Intel 8085: its code uses RIM, RST 5.5-7.5 and TRAP (findings) | Intel 80186/80188 |
| Display chip | TMS9927 (first draft) | TMS9927: the frame interrupt writes the scroll row and cursor to ports 36 and 3C/3D, named from RetroCore's TDV model, not checked against a 2200 board (findings) | NOT KNOWN (separate video board) |
| Screen | 25 x 80 | 25 x 80 | 24 or 25 lines (`CSI < 5 h/l`), 80 or 132 columns (`CSI ? 3`) (ROM); 720 x 454 (WEB) |
| Host lines | one, Z80 SIO | one, Z80 SIO channel A (findings) | two DUART channels, each set up on its own (ROM), plus the ACIA; the U5 test page names "Line B Ch 1, Periph. Ch 2, OptLineA Ch 3, IntLineA Ch 4" (ROM) |
| Printer | ACIA (first draft) | MC6850 ACIA at 18/19 (findings) | printer channel picked by set-up byte 470F: 0 none, 1 channel 0, 2 channel 1 (ROM; that 470F is the printer setting is a GUESS); print screen, print line, auto print, printer controller (`CSI i`, VT52 `ESC W ... ESC X`); Centronics adapter option (WEB) |
| Keyboard line | not read | MC6850 at 10/11 (findings) | NOT KNOWN |
| Set-up storage | EAROM (first draft) | EAROM: the ROM's own text "Error in EAROM, call System Operator" (findings) | RAM copy at 1B7A with a battery on the board (which chip it is: NOT KNOWN) |
| Attributes | field attributes (take a screen position) | the same; 4 bits: inverse, low, underline, blink, all four = invisible; also SGR in SGR mode (findings) | per character: SGR 0 1 4 5 7 22 24 25 27 only - no low intensity (2) and no invisible (8) (ROM). ND-12054-1 has 2 and 8 and an attribute mode (MANUAL); not in this ROM's SGR |
| 2115 compatibility | yes, shows sequences as text in 2115 mode | Extended Control set-up (SM/RM 66): off shows ESC sequences as text, except ESC Q (findings) | 2115 mode or NATIVE in ND-12054-1 (MANUAL). In this ROM no 2115 mode has been found (NOT KNOWN); its modes are VT52, VT100 and VT200 (byte 46EC) |
| Double height and width lines | double-width lines (DWL / SWL, spec section 7.8) | ESC # 5 / ESC # 6 (findings) | ESC # 3 / 4 / 5 / 6 (ROM, agrees with ND-12054-1 NDDHLT / NDDHLB / NDSWL / NDDWL) |
| Smooth scroll | in the spec's feature list | "Smooth" Roll Type set-up (findings) | `CSI ? 4` accepted (VT220 name: smooth scroll; handler not traced) (ROM); NDSSM, one pixel at a time (MANUAL) |
| Extra character sets | semigraphic set | 12 graphic pages by ESC A-L, national sets by `CSI n U` (findings) | G0-G3 with DEC final bytes, line drawing, DEC supplemental, 12 national sets, soft characters (ROM). The ND single shifts ESC 0-9 : ; (Greek, maths, Graphics II...) of ND-12054-1 are NOT in this ROM |
| Soft keys on screen | no | PUSH keys (`ESC P P`) (findings) | 8 labels on screen in levels: PUSH, PROGRAM, TERMINAL (`CSI 1/2/3 w`), loaded by `DCS P` / `DCS F`; `CSI n v` presses soft key n (ROM) |
| User keys | no | no | VT220 DECUDK `DCS Pc;Pl \|`, 15 keys (ROM) |
| Soft (loadable) characters | no | no | VT220-style `DCS ... {` with sixel data (ROM) |
| Rectangle functions | - | none: not in its CSI table (findings) | in the native ND firmware only (ND-12054-1); not in these ROMs (ROM) |
| Lamps | ENQ/ACK/NAK/SYN light keyboard lamps 1-3 | ENQ / ACK / NAK lamps 1-3, SYN clears; `CSI ... S/R/T` set / clear / blink lamps 1-4; `DCS L n m` (findings) | ND-12054-1 has `CSI ? n A/B/C` (MANUAL); **this ROM refuses `?` with A, B or C** (ROM). How its lamps are driven: NOT KNOWN |
| Device attributes | not read | `CSI c` not answered (from ghidra-command-lists.md) | VT220 identity `CSI ?62;1;2;6;7;8;9c` (VT100 level: VT100, VT101 or VT102 replies), `CSI > c` = `>1;20;0c`; ND-12054-1 says `CSI 1 c` - DIFFERENT (ROM) |
| Status reports | `CSI 6 n` | `CSI 6 n`, always two digits (findings) | `CSI 5 n`, `6 n`, `? 15 n`, `? 25 n`, `? 26 n`, `CSI 1 $ w` cursor information report (ROM) |
| 8-bit controls | not read | top bit removed, then act as C0 (from ghidra-command-lists.md) | C1 controls 84 85 88 8D 8E 8F 90 9B 9C act as ESC forms; 82h moves the cursor right; 8-bit replies only at level 3 (ROM) |
| Row-25 message | not read | `ESC ^ text ESC \`, held until CLEAR (findings) | `DCS S` / `DCS B` message strings, 16 characters (ROM) |
| VT 220 emulation | no | no | yes, with VT100 and VT52 modes (ROM, MANUAL) |
| Graphics | none | TD720 option: Z80 board, Tektronix 4010/4014, 720 x 336, one colour (first draft); US (1Fh) sends host bytes to the board on ports 80/90 (findings) | option: 1024 x 1024 page, 4 greys, mouse, graphics print (MANUAL). Command set: NOT KNOWN. Not found in these ROMs |
| Mouse | no | Mouse Option 110073 (first draft) | mouse on Line A or B (MANUAL); "Mouse Test" text in U5 (ROM) |
| In RetroCore today | machine exists (`Machines.TDV2215`) | machine exists (`Machines.TDV2200`) with the TD720 graphics board | no machine; only a `TDV1200` value in the software terminal's type list (`Chips.Terminal`, TerminalBase.cs) (RC) |
| In RetroTerm today | emulated | emulated | text emulation exists (`TDV1200Emulator`), built from the ND-12054-1 manual, not this firmware - so it follows the ND native terminal, which this ROM is not |

---

## 7. What an emulator of THIS ROM must do differently from ND-12054-1

From `TDV1200-FIRMWARE-SEQUENCES.md` (ROM, compared with the manual there):

- Lacks: CNL CPL CHA CHT SEE SU SD CTC CBT HPA HPR REP VPA VPR HPB VPB; every ND rectangle and
  work-area command; the lamps `CSI ? n A/B/C`; the ND single shifts; FF as clear screen (FF goes to
  the line-feed routine); SGR 2 and 8; the SGR combination mode.
- Different: `CSI p` (soft reset / conformance level), `CSI " q` (character protection), DA, SGR 1
  (bold), `CSI v` (press soft key n, not restore rectangle).
- Adds: VT52 mode, DECSCL / DECSTR, DEC private modes, the `<` modes, DECUDK, soft characters, the
  `DCS P` / `DCS F` key strings and `DCS S` / `DCS B` messages, `CSI 1 $ w`, the `CSI /` cell
  read-back, the VT220 status reports, printer controller and auto print, G2 / G3 and locking shifts,
  `ESC # 8`, 8-bit C1 controls.
- After a bad `DCS P` string this ROM drops the rest up to ST; ND-12054-1 says the bytes are shown
  as text.

---

## Full listing as a PDF (11 December 2026)

The whole commented listing of Ghidra program TDV1200-main (the ROM bytes only, no empty RAM) is kept
beside the ROM files in the Tandberg hardware archive, TDV-1200 ROM-Files folder, as
`TDV1200-main-listing.pdf` (1357 pages) and `TDV1200-main-listing.html` (one page, 133 823 lines, with
links between addresses). Made with Ghidra's HTML exporter through the script ExportHtmlListing.java
(in the Ghidra user scripts folder), then printed by Edge in 17 parts and joined. Make it again after
more Ghidra work.

## The test-settings page's 8 soft keys (A8b, read 11 December 2026)

copy_rom_tables_fca3_0e8e_0e96 (F000:423C) builds the soft-key labels of the page drawn by
test_settings_page_from_0080. Eight saved bytes (015C-0163, copied to 66FE-6705) each hold the current
choice of one soft key. The choices of all eight keys sit in one ROM table at FCA3:0E96, 4 bytes per
choice (a value word, then a label word); key n has the number of choices given by byte FCA3:0E8E + n
(1, 3, 2, 2, 3, 2, 11, 3 = 27 entries). For each key the routine stores the chosen value in 6706 + 2n and
the chosen label number in 66EE + 2n; the page then draws the eight labels from 66EE with
draw_8_labels_from_list. Not read: what the eight values change, and which text each label number is.

Two more soft-key label lists, same numbering (read 11 December 2026):
- 0134-0142: filled by init_word_table_0134 (all 6Bh, then key 0 = 25h, key 5 = 14h, key 7 = 16h) and drawn
  by start_up_test_results_screen. 6Bh being a blank key is a GUESS, NOT VALIDATED.
- 66E6-66EC: a list of label pages for show_label_page_from_table_66e6: page 0 = list 66D6, page 1 = list
  6716, page 2 = list 66D6 again, then the end marker FEDCh (set by init_tables_66c6_6716).

## How a set-up menu page is drawn (menu_draw_page_from_record F000:A9AE, read 11 December 2026)

A page is described by a record: word 0 = the title's text number (row 3), word 2 = pointer to the current
values, word 4 = pointer to the saved values, byte 6 = number of items, word 7 = pointer to one word per
item. F000:5BEA turns an item word into its text number, its number of choices, its setting index and
the text numbers of its choices. Item i is drawn on row 4 + i: its text at column 15, then, when it has
more than one choice, a `*` at column 49 if the current value differs from the saved one, and the
current choice's text at column 50. The soft-key list 76DA-76E8 is then set to 1, 0, 0, 9, 10, 0, 0, 2
and drawn. Not read: the text behind each number, and how F000:5BEA packs an item word.
