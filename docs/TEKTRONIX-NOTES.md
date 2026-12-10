# Tektronix notes: what is known, where it came from, and what the test server should show

Collected 10 December 2026 while validating Tektronix in RetroTerm (the 4014 terminal, the
xterm/VT340 Tektronix mode called DECTEK, and the TDV 2200 graphics board). Every line names its
source. Lines marked NOT VERIFIED are open questions, not facts.

## Sources

| Source | Where |
|---|---|
| Tektronix 4110/4120 Series Command Reference, 070-5141-01 | `docs/spec/Tektronix/070-5141-01.pdf` (has text) |
| Tektronix 4014 user manual, 070-1647 | `docs/spec/Tektronix/4014-um.pdf` (scan, no text; being OCR'd) |
| DEC VT330/VT340 Graphics Programming, EK-VT3XX-GP-002 | `docs/spec/DEC/EK-VT3XX-GP-002_VT330_VT340_Graphics_Programming_May88.pdf` |
| xterm control sequences | `docs/spec/DEC/xterm-ctlseqs.txt` |
| xterm manual page | invisible-island.net/xterm/manpage/xterm.html (read 10 December 2026) |
| vttest 20251205, menu 11.8.6 | built on the ubuntu18 test machine; recorded with the protocol monitor |
| TDV 2200 graphics board ROM 067141 | second Ghidra, program `/TDV2200-graphics` |

## Drawing

- GS enters graph mode; the first point after GS is a move, the next ones draw.
- GS BEL xy DRAWS: "A BEL in vector mode sets the move/draw flag to draw" (070-5141-01 page 7-13).
  vttest draws every grid line as GS, start, GS, BEL, end. The TDV 2200 board does NOT do this:
  ROM 0252 sends BEL to 0EF9, which only passes it on as the bell. (BUGS.md B71)
- Line styles, 4010/4014 mode: `` ESC ` `` solid, `ESC a` dotted, `ESC b` dot-dash, `ESC c` short
  dash, `ESC d` long dash, `ESC e`-`g` solid (EK-VT3XX-GP-002 page 215). So in Tektronix mode
  `ESC c` is NOT a reset. (BUGS.md B72)
- Character sizes, aligned mode: `ESC 8` 35x74, `ESC 9` 38x81, `ESC :` 58x121, `ESC ;` 64x133.
  A real tube keeps old text at its old size; RetroTerm re-lays one grid. NOT DONE in DECTEK mode.
- `ESC FF` erases the screen and homes the cursor.

## Mode changes (xterm / VT340)

- `CSI ? 38 h` enters Tektronix mode (DECTEK). The drawing that follows in the same network block
  must be drawn, not printed (BUGS.md B72).
- `ESC ETX` goes back to VT mode: xterm "Switch to VT100 Mode" (xterm-ctlseqs line 3312). A real
  4014 ignores it.
- The drawing stays when the mode is left; only an erase removes it.

## Where the picture is shown

- xterm: a separate "tektronix(Tek)" window beside the VT window ("each have their own window",
  xterm manual; seen live with gnuplot on 10 December 2026). A VT erase cannot touch it. BUGS.md B74.
- VT340: one bitmap; CSI 2 J erases text and picture together.
- TDV 2200: no second window. Ronny, 10 December 2026: it switches to graphics, draws, and waits for
  a key before going back to text. The waiting is the HOST's: NOTIS-BG captures (5 December 2026,
  docs/spec/TDV2200/TDV2200-GRAPHIC-OPTION-TD720.md, "Switching between text and a chart") show
  nothing on the line after the last vector; a key from the terminal brings BG back, and BG sends
  US ESC FF CAN (erases picture and text) and redraws its text. Neither firmware hides the text
  (partly unverified there); RetroTerm overlays them, decided by Ronny 5 December 2026.

## Status and GIN (graphic input)

- `ESC ENQ` asks for status: the status byte (68h: bit 7 clear, bit 6 set) and four position bytes.
  vttest sends `CSI ? 38 h`, `ESC FF`, BS, `ESC ENQ` and WAITS for the answer before it draws.
- `ESC SUB` raises the cross-hair and waits for one pick. A key ends it: the key, then the
  position (4010 GIN report, 070-5141-01 page 7-335).
- After the report the 4110 moves the beam to the cross-hair and enters alpha mode (page 7-71).
  NOT DONE.
- The VT340 holds back host characters while GIN is up (EK-VT3XX-GP-002 page 227). NOT DONE.
- xterm: mouse buttons 1/2/3 send `l`/`m`/`r`, Shift gives `L`/`M`/`R`, high bit set; no end mark by
  default ("ginTerminator ... The default is "none"").
- Order of the four position bytes: 070-5141-01 page 7-335 says HiX LoX HiY LoY, all 20h-3Fh.
  Fixed 10 December 2026 (vttest decoded the old order as the opposite corner); the ND seven-byte form is still open. BUGS.md B73.

## TDV 2200 light pen (board ROM 067141, BUGS.md B69)

- `ESC " 1 q` selects the pen (F0A9); `ESC SUB` then waits for a pen hit; with no pen fitted (IN 20h
  bit 4 set) it falls back to the keyboard cross-hair.
- Report: `@`, then x and y each as bits 5-9 plus 20h and bits 0-4 plus 20h, in Tektronix units
  (dots with `ESC " 5;1h`), then the end bytes (CR after a reset).
- No continuous tracking in the firmware: one `ESC SUB`, one pick. A host follows the pen by sending
  `ESC SUB` again.

## What the test server should get

- [ ] A grid drawn with GS BEL, exactly as vttest sends it.
- [ ] Each line style `` ESC ` `` to `ESC g`, one labelled line each.
- [ ] Character sizes `ESC 8` to `ESC ;`, "Hello World!" in each.
- [ ] `ESC ENQ`: show the reply bytes and decode them.
- [ ] `ESC SUB` pick: show the key and the decoded position; repeat for tracking.
- [ ] `ESC ETX` back to VT mode with the drawing kept; `ESC FF` erase.
- [ ] TDV 2200 light pen: `ESC " 1 q`, `ESC SUB`, show the `@ XH XL YH YL CR` reply.
