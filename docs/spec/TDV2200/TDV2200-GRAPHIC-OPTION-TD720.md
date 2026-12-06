# TDV 2200 graphic option (TD720) and NOTIS-BG

The one document for the graphic option of the Tandberg TDV 2200/9 S terminal: what the board
is, how it works, what the host sends it, what NOTIS-BG expects from it, and what RetroTerm must
do. Last updated 2026-12-05.

**Labels.** Every fact carries one of these:

- **ROM** - read in the board's or the terminal's firmware in Ghidra, and read again by hand.
- **ROM?** - read in the firmware by a Ghidra agent, NOT read a second time. Check before use.
- **WIRE** - seen byte by byte in a capture of NOTIS-BG on a SINTRAN machine.
- **BG** - read in the code of the NOTIS-BG C04 programs.
- **ND / WEB** - from a Norsk Data document or a named web source.
- **GUESS** - not checked. Not to be built on (rule: no guess is used before it is validated).

Nothing here was run on real hardware.

---

## 1. In short

1. The graphic option is a plug-in board with its own **Z80** and firmware by **Digital
   Engineering, Inc.** (1984). It draws **Tektronix 4010/4014** pictures on a **720 x 336**,
   one-colour bitmap, plus its own extra commands. (ROM, WEB 5)
2. **NOTIS-BG asks the terminal `US ESC " 17 h` at start-up** and waits about 2 seconds. The
   real board answers with `TD720 FW067 V1.4 (C) Copyright Digital Engineering, Inc. 1984` and
   CR. No answer = "This terminal has no graphic option". This was the cause of that message on
   RetroTerm, on a 7-bit and an 8-bit line alike. (BG, WIRE, ROM)
   RetroTerm answers only `TD720 FW067 V1.4` and CR, without the copyright line (Ronny,
   6 December 2026). NOTIS-BG C04 on D102 started with graphics on that reply, and none of its
   C04 files contains the words TD720, FW067 or Digital Engineering, so it does not compare the
   text. (WIRE, BG)
3. On an **8-bit SINTRAN line** the host talks differently (mode 78): `9B` for CSI, `AA x` for
   `ESC N x`, and function keys as one byte. (WIRE)
4. **Still not seen:** NOTIS-BG drawing a chart. No drawing bytes are captured.

---

## 2. History

| Fact | Label |
|---|---|
| Digital Engineering, Inc., 630 Bercut Drive, Sacramento, California, made "Retro-Graphics" boards: add-in cards that give a text terminal Tektronix graphics. First product 1979, went out of business by 1986. | WEB (1), (2), (4) |
| Its other boards: RG-512 (Lear Siegler ADM-3A, 1979), VT640 (DEC VT100, 1980), DM800 (Datamedia), GEN.II / RG1000 (TeleVideo, 1982). One board design per make of terminal. | WEB (1), (2), (3), (4) |
| Tandberg showed the "TDV 2200S graphics display terminal" at SIGGRAPH 1985: "emulates the Tektronix 4010 and 4014 protocol", 720 x 336. | WEB (5) |
| The ROM's copyright text is the only link between Digital Engineering and Tandberg. No source names "TD720". | ROM |
| "TD720" = Tandberg, 720 dots wide. | GUESS |
| Digital Engineering's 1982 manual describes a different command language with no `ESC "` commands, so the board's extra commands can only be read from the ROM. | WEB (1) |

---

## 3. The hardware

### Two processors

| Board | CPU | ROMs | Ghidra program | Label |
|---|---|---|---|---|
| Terminal (main board) | Intel 8085 | U93 (16 KB) at 0000, U32 (8 KB) at 8000 | `TDV2200-terminal` | ROM |
| Graphic option | Zilog Z80 | U61 (8 KB) at 0000, U53 (8 KB) at 2000; RAM 8 KB at E000 | `TDV2200-graphics` | ROM |

The dumps (and the 256-byte address PROM U27) come from the public GitHub repository
Supermagnum/Tandberg. Their notes, with the full ROM reading, are in the README of the ROM folder
kept outside the repositories (session retroterm-ibm owns that reading and the two Ghidra
programs).

No schematic of the 2200/9 S main board or of the graphic board has been found. The 1980 TDV 2200
hardware manual (`OCR/TDV-392894-0-EN_combined.md`) is the older board, not this one.

### The picture (ROM)

- 720 x 336 dots, one colour. Drawing stops at x 719 and y 335; y 0 is the bottom line.
- Picture memory is a window at C000-DFFF in four banks, chosen by port 00 bits 0-1:
  line n is in bank n mod 4 at C000 + (n div 4) x 96. 96 bytes = 768 dots per line, 720 drawn.
  Leftmost dot in bit 7.
- Tektronix coordinates 0-1023 x 0-779 are scaled with rounding: x' = x x 719 / 1023,
  y' = y x 335 / 779. The 4014's extra-precision byte is not used (ROM?). `ESC " 5;1 h` turns
  scaling off.
- A display controller sits at ports E0/E1 (register select / data); which chip is not known.
- How the text screen and the picture are mixed into one video signal: **not known**.

### The link between the two processors (ROM)

- **Graphic board side:** port 40h data both ways, port 20h status (bit 6 = byte from the
  terminal waiting, bit 5 = may send). Both sides poll; no interrupt seen.
- **Terminal side:** port 80h data, port 90h status (bit 0 = byte from the board waiting,
  bit 1 = board can take a byte).
- The link only runs when the terminal's set-up store byte 000Bh holds `G` (graphic option
  fitted). With `G` set and no board, the terminal would wait for ever (ROM?).
- **Host to board:** US (1Fh) starts graphics mode; from then on every host byte goes to the
  board as 82h + the byte, until a CAN (18h) has passed (ROM?).
- **Board to host:** bytes below 80h go to the host unchanged. So the identify text and the
  ESC ENQ report reach the host exactly as the board sends them.
- Link control bytes 80h-8Bh (ROM?): 83h + byte = a printer byte, 88h = end of hard copy,
  86h/87h switch port 00 bit 5, 81h/82h select keyboard or host data.

---

## 4. What the host sends: the board's command set

### Tektronix part (ROM, dispatch at 023B and 0284 in U61)

| Received | What it does |
|---|---|
| GS 1D | Draw lines (vector mode) |
| FS 1C | Point plot |
| RS 1E | Incremental plot |
| US 1F | Back to text (alpha) mode |
| CR | Carriage return, leaves graph mode |
| BEL | Bell |
| CAN 18 | Leave graphics (only when the mode byte F072 is 3) |
| ESC FF | Clear the picture |
| ESC ENQ | Report status and position (section 5) |
| ESC SUB | Cross-hair; works from the display controller's light-pen registers (ROM?) |
| ESC ETB | Hard copy |
| ESC 0-3 | Character size 1-4 |
| ESC lower-case letter | Line style |

### The board's own commands

| Command | What it does | Label |
|---|---|---|
| `ESC " n h` | Numbered commands through the table at 0430 (n 1-18) | ROM |
| `ESC " 17 h` | **Identify** (section 5) | ROM |
| `ESC " a ; b l` | Set the two end bytes sent after every reply (FF = none). Reset: CR and none. | ROM |
| `ESC " 1;n h` | Choose one of 5 ROM fonts (n 0-4) or 3 downloadable sets (7-9). All fonts 7 x 6 dots, advance 9. | ROM |
| `ESC " 3;w;h h` | Character width and height 1-10 each | ROM? |
| `ESC " 5;1 h` | Scaling off: coordinates are dots | ROM? |
| `ESC " 8;x1;y1;x2;y2 h` | Fill a box | ROM? |
| `ESC " 9 h` | Clear the picture | ROM? |
| `ESC " 14;y1;y2 h` | Hard copy of a range of lines | ROM? |
| `ESC " 18 h` | Jumps outside the ROM: a firmware fault. | ROM |
| `ESC " p1;p2;p3 C` | Read p3 dots back from (p1, p2), 6 dots per byte | ROM? |
| `ESC '` | Define a downloadable character | ROM? |
| `ESC *` ... `#` | Write dots straight into the picture, 6 per byte, with repeat codes | ROM |
| `ESC / a/b/c` | Define user line patterns; `ESC / d` writing mode (OR, AND NOT, XOR) | ROM? |

**Not in this ROM** (ROM?): polygon fill, fill patterns, selective erase, circle arcs, rotated
text. The GPGS-F manual says its TDV 2200 driver (number 63) has all of these (WEB 6), so either
GPGS draws them on the host or the manual describes another firmware.

---

## 5. Replies the board sends

**Identify, `ESC " 17 h`** (ROM, routine 04F3):

```
TD720 FW067 V1.4 (C) Copyright Digital Engineering, Inc. 1984      61 characters
0D                                                                  first end byte (CR)
```

The second end byte (FF after reset) is not sent. After `ESC " 10 ; 255 l` the reply ends with
LF and nothing more.

**ESC ENQ** (ROM?, routine 07BA): a status byte (31h; +2 if a margin is set; +4 in text mode),
x as two bytes, y as two bytes (each: bits 5-9 + 20h, then bits 0-4 + 20h, in Tektronix units),
then the end bytes. With the end bytes set to CR LF (as `GRAPHIC-TERM` sets them with
`ESC "13;10l`) that is 7 bytes.

---

## 6. What NOTIS-BG expects

NOTIS-BG C04 on SINTRAN III. Code read in `BG-UI2-EN-C04:PROG` (octal addresses 022640-023041),
captures in NDInsight `Installation/Software/ND-210793/captures/2026-12-04/`.

1. At start-up, for terminal types 53, 80, 83, 90, 93, 100 and 103, BG sends
   `1F 1B 22 31 37 68` (US, `ESC " 17 h`). (BG, WIRE)
2. It polls up to 20 times, about 1.93 seconds. No input = "no graphic option" for the whole
   session; SHIFT+PRINT then only prints the message. (BG, WIRE)
3. Types 78 (Tektronix 4105) and 106 are taken as graphic terminals without asking. (BG)
4. On an answer BG reads again (up to 7 bytes into a buffer of spaces) and tests the second
   character of that second read: `O` = terminal type 116, `W` = type 106. (BG)
5. GUESS: the first read takes `TD720 `, so the second read starts `FW067 V` and gives `W`.
   Needs a run on the machine.
6. **Drawing.** BG draws through the GPGS-F library linked into it. Its printer file names
   "NOTIS terminal" as GPGS driver 20, which the GPGS-F manual lists as Tektronix 4010-4013.
   (ND, WEB 6) That BG therefore sends plain Tektronix 4010 codes is a **GUESS** until a capture
   shows it.

### Switching between text and a chart

Seen in two runs of NOTIS-BG C04 on the D102 machine through RetroTerm, 5 December 2026
(NDInsight `Installation/Software/ND-210793/captures/2026-12-05/`, `bg-identify-answered.hex.txt`
and `bg-chart-run2.hex.txt`; the bytes come from ndinsight's reading of those logs and were not
decoded a second time here). (WIRE)

**Into the chart.** SHIFT+PRINT (`ESC [ 45 _` from the terminal) asks for the chart. BG shows
"Preparing chart/page for production" on the text screen, then sends:

    1F                    US
    1B 22 35 3B 31 68     ESC "5;1h   scaling off: coordinates are board dots 0-719 x 0-335
    1B 22 37 3B 31 68     ESC "7;1h   not known
    1B 2F 30 64           ESC /0d     writing mode 0 (ROM? 02FC)
    1B 22 31 64           ESC "1d     not known
    1B 2F 31 3B 34 61     ESC /1;4a   user line pattern (ROM? 02FC)
    1B 2F 31 3B 34 3B 34 3B 34 62    ESC /1;4;4;4b   user line pattern (ROM? 02FC)
    1B 0C                 ESC FF      Tektronix: erase the picture
    18                    CAN

then `1F 1D` and the Tektronix vector stream (GS, address bytes, line styles `ESC \``, `ESC m`),
ending `1F 18` (US, CAN).

**The chart stays up until a key.** After the last vector nothing crosses the line either way.
In run 2, 3 minutes passed with no bytes; one CR from the terminal brought BG back 0.27 s later.
In run 1 BG went back by itself after 81 s with nothing sent from the terminal; why is not known.

**Back to text.** After the key BG sends:

    1F 1B 0C 18           US, ESC FF, CAN       erase the picture
    1F 1B 22 35 3B 30 68 18   US, ESC "5;0h, CAN   scaling on again

then its start text again (`ESC Q ...`, `ESC [ 78 l`, `ESC [ 1;1 H`), the identify request
`1F 1B 22 31 37 68` once more, `1B 0C 18 00`, and the menu.

**So the picture is cleared with ESC FF** on the way in and on the way out. (ROM) In the board's
escape dispatch, ESC FF goes to 02DB: it sends code 84h to the main board (0EF4 -> 0C52), calls
07A6, which erases the picture (0A5E) and resets more drawing state (07E8, 061F, F07A = 0,
F099/F09A = 1), and then jumps to 0273, the same place US goes (alpha mode).

**ESC FF erases the text screen too.** The 84h the board sends makes the main board run U32
9754: cursor home (124B, HL=0101), then erase to row 25, column 80 with spaces (153E). Read and run
with both real firmwares joined by the RetroCore session (Tdv2200GraphicsLinkTests,
EscFfInGraphicsMode_ErasesTheTextScreenToo), 5 December 2026. So NOTIS-BG's preamble (US ... ESC FF
CAN) erases its own form before the chart, and the way out (US ESC FF CAN) erases the chart and the
text again, after which BG sends its form or menu again. An earlier version of this section said
the text screen is never cleared around the chart; that was true only of an emulation that did not
act on 84h.

**What RetroTerm does (Ronny's decision, 5 December 2026):** text and graphics are shown overlaid; a
dot is lit when either picture lights it. ESC FF in graphics mode erases the picture, erases the
whole text screen and homes the cursor. So the switch is:

- text to graphics: US, then draw (NOTIS-BG erases first with ESC FF);
- graphics to text: US ESC FF CAN, which erases both; the host then writes its text again.

**What the two firmwares do about it** (emu-tdv2200-9, 5 December 2026):

- `ESC " 7 ; n h` (board 0463): n=0 SETS graphics port 00 bit 5 (0D81), n=1 CLEARS it (0D79),
  any other n does nothing. (ROM - 0463 and 0D79/0D81 read again here)
- Port 00 bit 5 is also set at reset (0EAE) before the display chip is loaded and cleared at the
  end of init (008E), and the erase (0A5E) sets it while it clears the four memory banks and puts
  it back afterwards. (ROM?)
- Main-board codes 86h/87h (dispatch 0CB5 through 1BA4, AND 7) clear/set the same bit. (ROM?)
- Terminal side (U93): STX sends 87h to the board and sets 5E19 = 1; ETX sends 86h and sets
  5E19 = 0; the frame task (0576-0587) puts 5E19 into terminal port 60 bit 3. The main board
  never sends 84h/85h. (ROM?)
- In graphics mode every host byte goes to the board as 82h + byte (97A9), so ESC FF erases the
  graphics picture and never reaches the text screen; CAN ends graphics mode on the main side
  (97BF). (ROM?)

So NOTIS-BG's prelude sends no STX, ESC "7;1h CLEARS bit 5, and the text form stays in screen
memory with port 60 bit 3 unchanged. **Neither firmware hides the text.** Whatever made the chart
readable on a real terminal is in the video mixing hardware, and there is no 9 S or TD720
schematic or board photo here. NOT FOUND.

GUESS, NOT VALIDATED: port 00 bit 5 = 1 means "graphics picture blanked" (it fits the reset, the
erase, ESC "7;0h = off, ESC "7;1h = on). Port 60 bit 3 is "video off" on the TDV 2215 board; if the
9 S is wired the same, STX would blank both pictures, which seems odd, so the bit may mean
something else there.

The manual that would settle it: TDV 2200 S Reference Manual for Graphics, Tandberg 401616 (named
in the 9 S user guide's document list). Not found.

---

## 7. The 8-bit SINTRAN line (mode 78)

A SINTRAN terminal line is 7-bit or 8-bit (the line's CNTREG, bits 11-12). SINTRAN's screen
library uses a different block of the terminal table for each. (WIRE)

| | 7-bit line | 8-bit line |
|---|---|---|
| Last command of the start text | `ESC [ 78 l` | `ESC [ 78 h` (always in the 7-bit spelling) |
| Command start | `1B 5B` | `9B` |
| Clear screen | `ESC [ 2 J` | the byte `19` |
| Field character | `ESC N 8` | `AA 38` |
| Function key | `ESC [ nn _` | one byte: the key code itself (`A2` = SHIFT+PRINT, `A3` = END, proved) |

The 8-bit key code of every key comes from the 7-bit table's list for `ESC [ n _`; for n = 30
to 55 (hex): `D8 D1 8B 98 C2 92 CE 86 19 D6 09 CB 1F 9F A1 A2 BF A5 A3 A4 84 C1 8C C7 0E 95`.
Only `A2` and `A3` are proved on the wire. n = 42 (FUNK) is not settled.

Start text on both lines, after the terminal type is known (WIRE):
`ESC Q`; CSI `30;7;80 l`; CSI `62;62 h`; `ESC P L10 ESC \` to `L40`; mode 78; cursor home;
`1F`; `ESC " 17 h`; about 2 seconds later `1B 0C 18 00`.

On the terminal side (ROM?): `ESC [ 62 h/l` (set-up byte 5F24) chooses what bytes 80h and above
mean: 0 = field attribute characters, 1 = attribute changes, 2 = strip the top bit.

---

## 8. What RetroTerm must do

| # | Item | State |
|---|---|---|
| 1 | Answer `ESC " 17 h` with the identify text and the end bytes; obey `ESC " a;b l`. Behind a setting "graphic option fitted", because a TDV 2200 without the board stays silent. | To build; spec in section 5 |
| 2 | ESC ENQ reply as in section 5. | Done in RetroTerm (Ronny's decision, 2026-12-05) |
| 3 | Picture 720 x 336, Tektronix scaling as in section 3. | RetroTerm has a Tektronix 4014 engine; the 720 x 336 mapping is to check |
| 4 | Mode 78: accept `9B` as CSI in both states; draw `AA x` as `ESC N x`; send function keys as one byte when set. | To build |
| 5 | The byte `19` clears the screen in the 8-bit state. Whether it also homes the cursor: not known (BG sends `9B 3B 48` right after). | To build |
| 6 | The board's own commands (section 4). | After 1-5 |

**Test data:**

| Feed | Expect |
|---|---|
| `1F 1B 22 31 37 68` | Within 2 s: the 61 identify characters, then `0D` |
| `1B 22 31 30 3B 32 35 35 6C`, then the same request | The text, then `0A`, nothing more |
| 8-bit start text (section 7, with `9B`) | Mode 78 set, cursor 1,1, nothing shown as text |
| `19 9B 3B 48` + `BG: Create  Work-area  Archive  Services` | Screen cleared, text on line 1 |
| `AA 38` with mode 78 set | One character cell, as `ESC N 8`. Not `ª8` |

The whole 8-bit session capture is a smoke test: after feeding it, only mode 30 should be listed
as not handled.

---

## 9. Not known yet

- What NOTIS-BG sends when it draws. Next step: run BG against a RetroTerm that answers the
  identify request, and capture it.
- Whether BG takes the real reply as type 106 (the `W` guess in section 6).
- How the text screen and the picture are mixed; the display controller chip; clocks;
  interrupts; what the address PROM U27 enables on chip selects 1, 3, 4, 5, 7.
- Port 00 bit 5, ports 50h/60h on the terminal side.
- `ESC " 6`, `10`, `11`, `13` and other table entries not yet read.

---

## Sources

1. Digital Engineering, *Retro-Graphics Preliminary Reference and Installation Manual*, Dec 1982
   (GEN.II, RG1000), bitsavers `pdf/digitalEngineering/GEN.II/RG1000/`.
2. Digital Engineering, RG-512 brochure, 1980, bitsavers `pdf/digitalEngineering/RG-512/`.
3. <https://terminals-wiki.org/wiki/index.php/Category:Digital_Engineering>
4. <https://en.wikipedia.org/wiki/VT640>
5. SIGGRAPH 1985 exhibitor listing, Tandberg Data: <https://history.siggraph.org/?p=185307>
6. NORSIGD, *GPGS-F User's Guide*, 8th edition, 1995, appendix E (drivers 20 and 63). A copy is
   in NDInsight: `Developer/Graphics/GPGS-F-Users-Guide-8th-edition-1995.pdf`.

The RetroCore emulator session's own checked hardware facts: RetroCore repository,
`Nuget/_shared/docs/tdv2200-9s-hardware-facts.md`.

In NDInsight: the NOTIS-BG product page `Installation/Software/ND-210793/README.md`, the
captures `Installation/Software/ND-210793/captures/2026-12-04/`, and the graphics libraries
`Developer/Graphics/GKS-AND-GPGS-GRAPHICS-LIBRARIES.md`. The Technovision CAD workstations are
in `../Technovision/TECHNOVISION-CAD-WORKSTATIONS.md`.
