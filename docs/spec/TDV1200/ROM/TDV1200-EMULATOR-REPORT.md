# TDV 1200 in RetroCore: what it would take

Written 10 December 2026 for Ronny. Every line is labelled:

- **ROM**: read in the TDV 1200 firmware in Ghidra (program `/TDV1200-main`).
- **PHOTO**: read off the board photos in `TDV-1200\Photos\`.
- **MANUAL**: from an ND manual; the file is named.
- **RC**: checked in the RetroCore source (Nuget folder) today.
- **OPEN**: not known. Nothing should be built on it until it has been read, measured or photographed.

The detailed evidence is in `TDV-1200\ROM-Files\README-Ghidra.md`; this report sums it up.

---

## 1. Short answer

1. The processor board can be built in RetroCore. It has an Intel 80186 (or 80188), two serial
   chips, three static RAM chips and two ROMs. RetroCore already has the CPU instructions and both
   serial chips. (ROM, PHOTO, RC)
2. **The main missing piece is the 80186's own built-in devices**: the interrupt controller, three
   timers, two DMA channels and the chip-select registers. The firmware uses all of them, and
   RetroCore has none of them. (ROM, RC)
3. **The screen cannot be built yet.** The picture is made on a separate video board that is not in
   the photos, and no ROM or schematic for it is here. (PHOTO, OPEN)
4. **Graphics:** the TDV 1200 had a graphics option. The manual's graphics menu offers a
   1024 x 1024 graphics page, four grey levels, a mouse and printing of the graphics page. **These
   ROMs do not contain it.** They are the "1200/7" NOTIS / VT 220 firmware, and the graphics
   commands are on the option, which has not been found. (MANUAL, ROM, OPEN)

---

## 2. Which firmware this is

| Item | Value | Label |
|---|---|---|
| ROMs | U5 64 KB (`TDV1200_U5_01.0_967200.bin`), U15 128 KB | ROM |
| Texts in the ROM | "VT 220 Emulation" (message 617h), "TDV 1200/17 SW : 967200", "RUBY", U5 version "05.4" | ROM |
| Matching manual | **ND-812061-1 "ND Display Terminal 1200/7 NOTIS/VT220 Operator Guide"** (`docs\spec\TDV1200\ND-812061-1-EN.pdf`, a scan with no text layer, read from the cover today) | MANUAL |
| Not this firmware | ND-12054-1 Functional Specification describes "alpha emulator 3.03, graphic emulator 3.01". This ROM has no rectangle finals `s t u z { \| } ~` in its CSI handler, so it is not that version | ROM, MANUAL |

So the dumps are the NOTIS/VT 220 variant. The ND native variant described in ND-12054-1 (rectangles,
2115 mode, NDSSKL soft keys) needs a different ROM set, and none is here. (OPEN)

---

## 3. The chips

### Processor board (order no. 967041, rev 1.5, week 12/91)

| Chip | What it is | How it is found | In RetroCore? |
|---|---|---|---|
| CPU (under a clip, 68-pin PLCC socket) | Intel 80186 or 80188 | ROM: the reset code writes the chip-select registers at FFA0-FFA8 and uses ENTER. The marking is hidden (PHOTO). terminals-wiki says 80188 (WEB, not checked) | **Instructions: yes**, `CPU.Intelx86` level Intel80186 (RC) |
| 80186 built-in devices at I/O FF00 | interrupt controller (FF20-FF3E), timers 0-2 (FF50-FF66), chip selects (FFA0-FFA8), DMA channels 0-1 (FFC0-FFDA) | ROM: all used | **No.** Searched today for FFA0, FF22, UMCS and peripheral control block: nothing (RC). The PC chips 8259/8253/8237 in `Chips.Intel` have different registers |
| U10 MC2681P | dual serial chip (DUART), I/O 00-0F | ROM: register use checked against the MC68681/2681 data sheet | **Yes**, `Chips.Motorola\DUART\SCN2681` (RC); its use is not checked register by register |
| U28 MC68B50P | ACIA serial chip, I/O 80-81 | ROM, PHOTO | **Yes**, `Chips.Motorola\ACIA\MC6850` (RC) |
| 3.6864 MHz crystal | DUART baud clock | PHOTO | - |
| RAM: KM62256 32 KB, U17 MB8464A 8 KB, U30 M5M5165 8 KB, BAT1 battery | static RAM, part kept by battery | PHOTO; which RAM the battery keeps: OPEN | Plain memory |
| U5, U15 | the two ROMs; U15's two halves sit at C0000 and E0000 | ROM (127 far calls) | Plain memory |
| U6, U16 | empty sockets; jumper ST4 "8K RAM / 16K PROM" | PHOTO | - |
| U32 SCX6206 "TDV1002" | Tandberg custom gate array | PHOTO; function OPEN | No, and cannot be built without knowing what it does |
| U31 "967155", U12 "96715x" | programmed parts (PAL/PROM), probably address decoding | PHOTO; GUESS | - |
| Second 68-pin chip under a heat sink | marking hidden | PHOTO; OPEN | - |
| Something driven like an **Intel 82586** at I/O 0180-0183, 0200, 0280, 0300 | the start-up writes the 82586's set-up blocks exactly as its manual says (top-of-memory pointer, busy byte, control block) | ROM, checked against Intel's 82586 manual 210891-002: **the memory layout matches**. But no 82586 is visible, its control block base E00000h is above the 80186's 1 MB, and the 82586 is a network chip. So what this really is stays OPEN | `Chips.Intel\Intel82586` exists (RC) |
| Oscillators Y3 38.667 MHz, Y4 42.350 MHz | probably pixel clocks for 80 and 132 columns | PHOTO; GUESS | - |

### Video board and keyboard

| Part | What is known |
|---|---|
| Video board | The processor board has a "J7 - to video board" connector (terminals-wiki photo list). The board itself is not photographed here. Which chip makes the picture, where screen memory sits and how characters are drawn: **OPEN**. Not one IN/OUT in the ROM can be tied to a display chip yet (ROM). The display may be driven through memory, through the gate array U32, or through the 82586-like part: OPEN |
| Screen | 14 inch, 70 Hz, monochrome, 720 x 454 (terminals-wiki, WEB, not checked) |
| Keyboard | Which line it is on is OPEN. The ACIA is the first candidate, because the firmware treats key codes A0h-A7h (soft keys) and a set of special codes there (ROM), but not proven |

---

## 4. How the chips are connected (from the code)

| Wiring | Value | Label |
|---|---|---|
| Upper memory, chip select UCS | C0000-FFFFF, the two ROMs | ROM (UMCS C038) |
| Lower memory, chip select LCS | 00000-3FFFF; RAM, stack at 0000:23E8 | ROM (LMCS 3FF8) |
| Middle memory, MCS0-3 | 40000-7FFFF in four 64 KB blocks; what is there is OPEN | ROM (MMCS 41F8, MPCS A0BF) |
| I/O chip selects PCS0-6 | 128 bytes each from I/O 0000: PCS0 00-7F DUART, PCS1 80-FF ACIA, PCS2 0100 (port 0101 written FFh), PCS3 0180-0183, PCS4 0200, PCS5 0280, PCS6 0300 | ROM (PACS 0039) |
| Interrupt pins | INT0 vector 12, INT1 13, INT2 14 (ACIA receive), INT3 15 (handler works on the 82586-like part and writes port 0200), NMI restarts the terminal | ROM; INT0 and INT1 sources OPEN |
| DMA channel 1 | serial receive into a ring buffer at 7314 | ROM |
| DMA channel 0 | used by `dma0_start_transfer`; for what is OPEN | ROM |
| Timers 0-2 | timer 1 one-shot; timers 0 and 2 share a handler with the DUART work | ROM |
| Set-up memory | 92 set-up bytes in RAM at 46E6, a saved copy at 1B7A (marker 98h) | ROM |

---

## 5. What a RetroCore TDV 1200 needs, in order

1. **80186 built-in devices** as one chip in `Chips.Intel`: interrupt controller, timers, DMA and
   chip selects at FF00. This is new work and is needed before the firmware will run at all,
   because every interrupt handler ends by writing FF22. The registers come from the 80186/80188
   Hardware Reference Manual in `TDV-1200\Datasheets\`.
2. **The machine frame**, following `RetroCore.Machines.TdvFamily` and the TDV 2200 machine: ROM at
   C0000/E0000/F0000, RAM in the lower block, DUART at 00, ACIA at 80.
3. **Run the power-on test and the set-up screen with no display**, reading screen memory directly
   to see what it writes. This is the cheapest way to find the screen memory layout.
4. **Find out what is at 0180-0300.** The firmware's own use matches an 82586. A photo of the chip
   under the heat sink, or of the solder side under it, would settle it.
5. **The video board.** It needs photos of the board and its chips, or a schematic. Until then
   there is no picture.
6. **Graphics** only once the graphics option's ROM or board turns up.

What needs a person with the real terminal (steps 4 and 5): photos of the chip under the heat sink,
the chip under the clip, and the video board.

---

## 6. Feature comparison

Sources: ND-12054-1 and ND-12045 for the 1200 (MANUAL); the TDV 2215 Functional Specification,
firmware level 11 (`docs\spec\TDV2215\TDV2215.md`); the TDV 2200/9 S user guide and RetroCore's
`tdv2200-9s-hardware-facts.md`; and RetroTerm's comparison table
(`docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md` section 10).

| Feature | TDV 2215 | TDV 2200/9 S | TDV 1200 |
|---|---|---|---|
| Year / manual | 1983, firmware level 11 | mid-1980s | 1988 manuals; this board 1991 |
| Processor | Intel 8085 | Intel 8085 (same board design as the 2215) | Intel 80186/80188 |
| Display chip | TMS9927 | TMS9927 | OPEN (separate video board) |
| Screen | 25 x 80 | 25 x 80 | 25 x 80 (SINTRAN types); 720 x 454 (WEB) |
| Host lines | one, Z80 SIO | one, Z80 SIO | two: Line A and Line B (DUART), plus the ACIA |
| Printer | ACIA at 18 | ACIA at 18 | "printer channel" set-up; Centronics adapter option (WEB) |
| Set-up storage | ER3400 EAROM | ER3400 EAROM (port 50 bit 2) | battery-kept RAM (OPEN which chip) |
| Attributes | field attributes (take a screen position) | the same | both: SGR per character, and attribute mode in 2115 mode (MANUAL) |
| 2115 compatibility | yes, shows sequences as text in 2115 mode | 2115 mode `CSI 66 l` | 2115 mode or NATIVE (MANUAL) |
| Double height and width lines | not in the 2215 list | not in the 2215 list | yes, NDDHLT/NDDHLB/NDDWL (MANUAL) |
| Smooth scroll | not listed | "Smooth" set-up choice (ROM) | NDSSM, one pixel at a time (MANUAL) |
| Extra character sets | semigraphics set | national sets | G0/G1 plus single shifts to sets 1-9: Greek, maths, diacritics, NTX, Graphics II (MANUAL) |
| Soft keys on screen | no | PUSH keys | P1-P8 labels on screen, levels (MANUAL, ROM) |
| Rectangle functions | - | NDSAR, NDSREC, NDRREC, NDDWA, NDVIDEO, NDAAR, NDRAR, NDFC | in the native ND firmware only; not in these ROMs (ROM) |
| Lamps | ENQ/ACK/NAK/SYN light keyboard lamps 1-3 | `CSI ... S/T/R`, `DCS L` | `CSI ? n A/B/C` |
| VT 220 emulation | no | no | yes, in the 1200/7 firmware dumped here (ROM, MANUAL) |
| Graphics | none | TD720 option: Z80 board, Tektronix 4010/4014, 720 x 336, one colour | option: 1024 x 1024 page, 4 greys, mouse, graphics print (MANUAL). Command set: OPEN. Not in these ROMs |
| Mouse | no | Mouse Option 110073 | mouse on Line A or B (MANUAL) |
| In RetroCore today | machine exists (`Machines.TDV2215`) | machine exists (`Machines.TDV2200`) with the TD720 graphics board | nothing yet |
| In RetroTerm today | emulated | emulated | text emulation exists (`TDV1200Emulator`), built from the ND-12054-1 manual, not this firmware |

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
