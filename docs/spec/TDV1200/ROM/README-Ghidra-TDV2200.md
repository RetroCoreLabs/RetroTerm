# Loading the TDV 2200 family firmware into Ghidra

Two main-board firmwares are in this folder: the TDV 2215 and the TDV 2200/9 S (ND-320). Both
run on an **Intel 8085**. In Ghidra the language is **8085:LE:16:default** (the name as Ghidra
shows it in the language list; pick the 8085 entry if the name differs in your version).

Where the facts come from:
- RetroCore runs both firmwares unpatched. The chip addresses below are copied from its machine
  files: `(RetroCore repository) Nuget\RetroCore.Machines.TDV2200\src\TDV2200Machine.cs`
  (MachineRom attributes, lines 60-95) and
  `(RetroCore repository) Nuget\HackerCorpLabs.Emulation.Machines.TDV2215\src\TDV2215Machine.cs`
  (lines 82-93).
- The 8085 is named in TDV2200Machine.cs (line 19) and in the TDV2215 README ("Intel 8085").

## TDV 2200/9 S - folder `TDV-2200S Base Unit TDV-2200-9S`

| Chip | File | Size | Load at |
|---|---|---|---|
| U93 | `965090-24 -1-.27128.u93` | 16 KB | 0000-3FFF |
| U32 | `965094-24 -3-.2764.u32` | 8 KB | 8000-9FFF |

The gap between 4000 and 7FFF is not ROM. 6000-7FFF is the screen RAM and set-up store window;
5800-5FFF is work RAM (from `(RetroCore repository) Nuget\_shared\docs\tdv2200-9s-hardware-facts.md`).

The graphics board (TD720) has its own **Z80** and its own firmware. Load it as a **separate
program** with language **z80:LE:16:default**: U61 `067141 92AF.2764.u61` (8 KB) at Z80 address
0000 and U53 `067142 229C.2764.u53` (8 KB) at 2000 (TDV2200Machine.cs lines 90-99).

## TDV 2215 - folder `TDV-2200 Base Unit TDV-2215`

| Chip | File | Size | Load at |
|---|---|---|---|
| U31 | `961264-10.2764.u31` | 8 KB | 0000-1FFF |
| U32 | `49032-2-11.2764.u32` | 8 KB | 2000-3FFF |
| U33 | `49032-11-3-.2716.u33` | 2 KB | 4000-47FF |

## Not program code - do not load as code

| File | What it is |
|---|---|
| `*.u63` | character generator (the dot patterns of the letters) |
| `*.82S129.u27`, `*.74S471.u67`, `*.82S131.u55` | PROMs: memory mapper and attribute logic |
| `965115 -2-.27128.u63` (9 S) | character generator, 16 KB: the second 8 KB holds accented letters |
| the `Keyboard *` folders | keyboard ROMs: key-code tables. Which processor reads them is unknown; not checked |

## Steps (one Ghidra program per firmware)

1. File > Import File, pick the **first** chip (U93 for the 9 S, U31 for the 2215).
2. Format: **Raw Binary**. Language: **8085:LE:16:default**.
3. Options: Block Name `U93` (or `U31`), Base Address `0000`. Do **not** run analysis yet.
4. Open the program. File > Add To Program, pick the next chip. Options: Base Address as in the
   table (`8000` for the 9 S U32; `2000`, then `4000` for the 2215 U32 and U33). Repeat per chip.
5. Window > Memory Map: check the blocks sit at the addresses above, and untick **W** (write)
   on every ROM block, so the analyser does not treat them as RAM.
6. Add uninitialised RAM blocks so references resolve (9 S: 5800-5FFF work RAM, 6000-7FFF
   screen / set-up window).
7. Entry points: the 8085 starts at **0000**. The RST vectors are at 0008, 0010, 0018, 0020,
   0028, 0030, 0038, plus 0024 (TRAP), 002C (RST 5.5), 0034 (RST 6.5) and 003C (RST 7.5).
   Disassemble at each (key D) before running Auto Analyze.
8. Analysis > Auto Analyze.

## Known places in the 9 S firmware (read 09-DEC-2026 with a disassembler)

These come from one disassembly pass, not checked by a second reader:
- 2473: the table of control codes (2 bytes per code); ESC at 2473 + 1Bh x 2 = 24A9 points to 26D2.
- 284B-28BF: reading a CSI sequence.
- 3EDB: the CSI final table (indexed by final AND 1Fh).
- 91BA: the CSI h / l mode table (mode number, set-up byte at 5F00 + n, count).
- 8D90-91B9: the set-up menu table.
