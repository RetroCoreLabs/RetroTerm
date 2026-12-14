# ND Display Terminal 1200 - general product information (18 December 1989)

Copied as given by Ronny on 14 December 2026, from the Norsk Data sheet "ND DISPLAY TERMINAL 1200 /
GENERAL PRODUCT INFORMATION", page 1 of 1, dated 891218.

Where it sits in the family (Ronny, 14 December 2026): TDV 2100 series, then TDV 2200, then TDV 1200.

## Specifications

| Item | Value |
|---|---|
| CRT type | 14" (356 mm diagonal), white phosphor |
| Text area size, W x H | 240 x 180 mm, ±2% |
| Refresh rate | 70 Hz, non-interlaced |
| Dot frequency (at 80/132 cpl) | 38.322 MHz / 42.154 MHz |
| Line frequency | 38.36 kHz |
| Resolution (at 80/132 cpl) | 9x16 / 6x16 (box), 7x9 / 5x9 (char) |
| Communication type | Current-loop, V.24, V.11 |
| Communication speed | 50 - 38400 Baud |
| Operating temperature | 0 - 40 degrees Celsius |
| Operating humidity (relative) | 15 - 80 % |
| Operating atmospheric pressure | 86 - 106 kPa |
| Radiated and conducted noise | Complies with VDE 0871 class B and FCC rules part 15 subpart J class B |
| Safety, conforms to | VDE 0805 / IEC 435 / CSA 154; VDE 0806 / IEC 380 and UL std. 478 |
| Keyboard slope | 5.5 or 11 degrees |
| Dimensions W x H x D (terminal) | 332 x 292 x 333 mm |
| Keyboard, slope 5.5 degrees | 467.5 x 30 (mid row) x 191 mm |
| Keyboard, slope 11 degrees | 467.5 x 36 (mid row) x 191 mm |
| Weight | 9.2 kg terminal, 1.4 kg keyboard |
| Voltage | 230 V or 115 V (switch selectable), +10 -15 %, 47 - 63 Hz |
| Power consumption | 45 W |

## Models

The terminal is available as 1200/1 and 1200/7, which are based on much the same hardware:

- **1200/1** is the standard NOTIS terminal, with a NOTIS keyboard.
- **1200/7** is a VT220/NOTIS combination terminal that emulates the DEC VT220, giving access to the
  UNIX environment as well as any multi-vendor environment. The emulations run one at a time; the
  active emulation controls the keyboard and all ports.

The hardware difference between the 1200/1 and the 1200/7 is:

- the keyboard: the 1200/7 has both NOTIS and VT220 keytop legends;
- the processor board: the 1200/7 has one additional crystal, for 132 characters per line.

## What follows from the numbers (worked out here, not on the sheet)

- 38.322 MHz / 38.36 kHz = 999 dot clocks per scan line at 80 columns; 80 x 9 = 720 of them are text.
- 42.154 MHz / 38.36 kHz = 1099 dot clocks per scan line at 132 columns; 132 x 6 = 792 are text.
- 38.36 kHz / 70 Hz = 548 scan lines per frame.
