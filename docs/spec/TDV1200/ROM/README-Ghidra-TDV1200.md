# Loading the TDV 1200 (ND Display Terminal 1200) firmware into Ghidra

## The files

| Chip | File | Size | EPROM (photo) |
|---|---|---|---|
| U5 | `tingo\TDV1200_U5_01.0_967200.bin` | 64 KB | Intel D27512 |
| U15 | `tingo\TDV1200_U15_01.0_967200.bin` | 128 KB | D27C010 |

Downloaded 09-DEC-2026 from Tingo's page
<http://heim.bitraf.no/tingo/td/tandberg-tdv-1200.html> (dumped March 2021, version 01.0, part
967200). The zips in `terminals-wiki\` (from <https://terminals-wiki.org/wiki/index.php/Tandberg_TDV_1200>)
hold the same two files, byte for byte (MD5 U5 `4cee114a19ef6ced6ca8e2edb87afa85`, U15
`6a914ab4039eacec1f8705d3a16f6b1f`). Photos of the board and chips are in `..\Photos\`.

U5 starts with the text `01.0` and `05.4` at offset 4 and 0Ah (versions; meaning not known).
U15 holds German menu words (`DRUCKER`, `Blinken`, `Keiner`) among code.

## The processor: Intel 80186 or 80188 (read from the code)

- The last 16 bytes of U5 are `EA 00 00 F8 FF`: a far jump to FFF8:0000. That is the x86 reset
  entry, so U5 is the top 64 KB of the 1 MB address space.
- The code there (U5 offset FF80 onward) writes words to ports FFA0, FFA2, FFA4, FFA6 and FFA8.
  Those are the chip-select registers (UMCS, LMCS, PACS, MMCS, MPCS) of the 80186/80188's own
  peripheral block. A plain 8086 has no such registers.
- U5 also uses `C8` (ENTER), an instruction the 8086 does not have.
- 80186 or 80188 (16- or 8-bit data bus) is not settled. Each chip is a whole image, not an
  even/odd byte pair, which fits an 8-bit bus (80188) - inferred, not checked. A photo of the
  processor chip in `..\Photos\` would settle it.

In Ghidra the language is **x86:LE:16:Real Mode** (the 80186 instructions are in it).

## Where each chip goes

| Chip | Load at | Proof |
|---|---|---|
| U5 | **F0000-FFFFF** | Reset vector at its end; all its far jumps go to segments F001-FFF8 |
| U15 | **C0000-DFFFF**, inferred | The reset code sets UMCS to C038h, which on the 80186 makes the upper chip select cover C0000-FFFFF (256 KB); U5 has the top 64 KB, so U15 (128 KB) fits below it. U15's far calls name segments C000 and E000. **Not proven**: D0000-EFFFF would also fit. Check as in step 6. |

## Steps

1. File > Import File, pick `TDV1200_U5_01.0_967200.bin`.
2. Format: **Raw Binary**. Language: **x86:LE:16:Real Mode**.
3. Options: Block Name `U5`, Base Address **F000:0000** (segmented form; in Ghidra's address
   box write `f000:0000`). Do **not** run analysis yet.
4. File > Add To Program, `TDV1200_U15_01.0_967200.bin`, Block Name `U15`, Base Address
   **c000:0000**.
5. Window > Memory Map: untick **W** on both blocks. Go to `f000:fff0` (the reset entry), press
   D to disassemble, then follow the jump to `fff8:0000`. Then Analysis > Auto Analyze.
6. Check the U15 address: pick a few far calls in U15 or U5 that name a segment from C000 to
   EFFF and look whether they land on the start of a routine. If they land in the middle of code
   or in data, move U15 (Memory Map > Move) to `d000:0000` and check again. Write down which
   place was proven, and how.
7. RAM: the 80186 chip-select setup at U5 FF80 onward (LMCS at FFA2, MMCS at FFA6) tells where
   RAM and the mid-range devices are. Add uninitialised RAM blocks there so references resolve.

## Not known yet

- 80186 or 80188.
- The exact place of U15 (see above).
- Whether this firmware (01.0) is the one the manual ND-12054-1 describes ("alpha emulator
  version 3.03, graphic emulator version 3.01").
- Where the graphics code is (U15 or a separate board).

## Chip-select set-up read from the reset code (9 December 2026)

The reset entry at FFFF0 jumps to F000:FF80, which writes the 80186 chip-select registers.
Decoded with Intel's M80C186 data sheet 270500-008 (`..\Datasheets\27050008.PDF`, Tables 7-11,
Figures 14-15). Ghidra program `TDV1200-main` has these as end-of-line comments at FF94-FFB0.

| Register | Value | Meaning |
|---|---|---|
| LMCS (FFA2) | 3FF8 | LCS active 00000-3FFFF (256 KB) |
| UMCS (FFA0) | C038 | UCS active C0000-FFFFF (256 KB) |
| MMCS (FFA6) | 41F8 | mid-range block base 40000 |
| MPCS (FFA8) | A0BF | mid-range block 256 KB: MCS0-3 64 KB each, 40000-7FFFF; 7 PCS lines; PCS in I/O space |
| PACS (FFA4) | 0039 | PCS0-PCS6 at I/O 0000-037F, 128 bytes each |

What this does NOT say: which chips sit on LCS and MCS0-3 (RAM, screen memory) - that is the
board's wiring. UCS covering C0000-FFFFF fits U15 at C0000 but does not prove it (U5 + U15 are
192 KB of the 256 KB).

## Where U15 sits - settled 9 December 2026 (plan step RA2)

U15 is NOT one block at C0000-DFFFF. Every far call (`9A offset segment`) in U5 and U15 uses
segment C000 or E000 (127 calls; none use D000, C800 or D800):
- 46 calls to segment C000 land on a routine start when U15 file offset 0000-FFFF is at
  C0000-CFFFF: 35 on `ENTER` (C8), and the 3 other targets (C000:067A, C000:069B, C000:095C)
  each follow a `RETF`.
- 81 calls to segment E000 land on a routine start when U15 file offset 10000-1FFFF is at
  E0000-EFFFF: 52 on `ENTER`, 29 on `PUSH BP` (55). With U15 at C0000-DFFFF they would land in
  nothing.

So: U15 first half at C0000-CFFFF, second half at E0000-EFFFF. How the board wires this
(GUESS, NOT VALIDATED: U15's A16 driven by CPU A17) is not checked; a photo of the board traces or
a schematic would settle it. Whether anything answers at D0000-DFFFF is not known.

## Start-up code - read 9 December 2026 (plan steps A1, A2)

All from the listing of `/TDV1200-main`; register meanings from the M80C186 data sheet
(`Datasheets\27050008.PDF`, Figures 24 and 28-30, Table 4).

reset_start, F000:FF80 (reached from FFFF0 `JMPF F000:FF80`):
- CLI; DS = SS = ES = 0000; SP = 23E8 (stack in LCS RAM below 0000:23E8).
- Chip selects: LMCS 3FF8, UMCS C038, MMCS 41F8, MPCS A0BF, PACS 0039 (table above).
- Interrupt controller: in-service register FF2C := 0; INT3 (FF3E) := 17h level, priority 7;
  INT2 (FF3C) := 15h level, priority 5; INT1 (FF3A) := 14h level, priority 4; INT0 (FF38) := 03h
  edge, priority 3; DMA1 (FF36) and DMA0 (FF34) := 02h priority 2; timers (FF32) := 06h priority 6.
  All unmasked.
- CLD, then `JMPF F000:0A58` (startup_main), interrupts still off.

startup_main, F000:0A58: writes 0 to I/O ports 0300 and 0180 (peripheral chip selects, chips not
known yet), checks signature words in RAM (0082 = 4312, 77F6/0080/00B5/00CA = 5AA6), then calls
copy_initial_data_to_7952 (16h bytes from FE63:000C to 0000:7952), init_interrupt_vectors, then
F000:0C0E (enables interrupts with STI; not named yet).

Interrupt vectors (init_interrupt_vectors, F000:0B08): 20 vectors copied from FCA3:11A8 (linear
FDBD8) to 0000:0000; vectors 20-31 set to F001:1896. Vector 12 (INT0) is replaced at start-up by
the far pointer at offset 5546 in segment [7962], when that is not zero.

| Vector | Source (Table 4) | Handler |
|---|---|---|
| 2 | NMI | F000:1832 isr_nmi_vector2 (rewrites its return frame to FFF8:0000: restarts at reset_start) |
| 8, 19 | timer 0, timer 2 | F000:19B0 |
| 11 | DMA 1 | F000:18AE |
| 12 | INT0 pin | F000:16BC |
| 13 | INT1 pin | F000:16D4 |
| 14 | INT2 pin | F000:18E4 |
| 15 | INT3 pin | F000:1668 |
| 18 | timer 1 | F000:162E |
| all others | | F000:18A6 isr_unexpected_halt (PUSH 4, CALLF F000:081C, HLT) |

Every handler starts PUSHA / PUSH ES / PUSH DS / DS := 0, so DS = 0 inside the handlers too.
Which chips drive INT0-INT3 is not known yet (step A3/A4).

## Chips on the processor board, read off the photos (plan step A3, 9 December 2026)

From `Photos\01_...175445674.jpg` and `03_...175545630.jpg` (board "TDV1200 PROCESSOR BOARD",
order no. 967041, rev 11.5, week 12/91). Only what the print on the chip says:
- U5 D27512 (64 KB EPROM, label 967200 01.0 U5); U15 27C010 (128 KB EPROM, label 967200 01.0 U15).
  U6 and U16 are empty 28/32-pin sockets.
- RAM: U18 KM62256ALP-10 (32 KB static RAM), U17 8464A-10L (8 KB static RAM), U30 M5M5165P-70L
  (8 KB static RAM). Battery BAT1 beside U30 (whether it backs U30 is not traced).
- U10 MC2681P (Motorola dual serial port, DUART), with crystal 3.6864 MHz beside it.
- U28 MC68B50P (Motorola single serial port, ACIA).
- U32 SCX6206STK/N3 marked TDV1002 (a custom gate array; what it does is not known).
- U31 label 967155 -01.0- (a programmed part; type not readable); U12 has a white label (not read).
- Crystals Y3 38.6670 MHz and Y4 42.3500 MHz (dot clocks? NOT VALIDATED).
- Jumper ST4 marked "8K RAM / 16K PROM".
- The processor and U33 sit under heatsinks: their part numbers are NOT readable. 80186 or 80188
  stays open.

## I/O ports, first list (plan step A4, 9 December 2026)

Found by scanning both ROMs for `MOV DX,port` followed within 8 bytes by IN/OUT through DX, then
read in the listing. NOT complete: ports reached through a register other than an immediate, and
`IN/OUT imm8` forms, are not in it yet. Peripheral chip selects (PACS 0039, base 0000, data sheet
"Peripheral Chip Selects": each PCS is 128 bytes): PCS0 0000-007F, PCS1 0080-00FF, PCS2 0100-017F,
PCS3 0180-01FF, PCS4 0200-027F, PCS5 0280-02FF, PCS6 0300-037F.

| Port | Chip select | Used at | What is seen |
|---|---|---|---|
| 0101 | PCS2 | F000:0DAB | byte write |
| 0180-0183 | PCS3 | F000:097E-0996, F000:122D-1262, more | four byte registers written as a set from RAM 7777-777A; 0180 read back at F000:1262 |
| 0200 | PCS4 | F000:1689 (isr_int3_vector15) | byte write inside the INT3 handler |
| 0280 | PCS5 | F000:072B, F000:16B1 | byte write |
| 0300 | PCS6 | F000:03DA, F000:0A62 (startup_main writes 0) | byte write |
| FF22 | 80186 EOI register | every interrupt handler | 8000h = non-specific end of interrupt |
| FF50-FF66 | 80186 timers 0-2 | F000:1365-149B, F000:1651 | timer set-up |
| FFC0-FFCA | 80186 DMA channel 0 | F000:0620-06B0 | DMA set-up, FFCA control read at F000:06B0 |
| FFD0-FFDA | 80186 DMA channel 1 | F000:1068-10CD | DMA set-up |
| FFA0-FFA8, FF2C-FF3E | 80186 chip selects, interrupt controller | reset_start | see Start-up code |

Two scanner hits were not code: BAFE at F000:1825 and C012 at C000:51DA (inside a table).
Which chip sits on each PCS is not proven: the DUART MC2681 (16 registers) and the ACIA MC68B50
(2 registers) have not been matched to any port yet.

### Serial chips matched to ports (9 December 2026)

From the full listing (every function's disassembly), 136 IN/OUT instructions; the ones with a
fixed 8-bit port:
- **Ports 00-0F (PCS0): U10 MC2681 DUART.** Checked against `Datasheets\MC68681_DUART_includes_MC2681_Sep85.pdf`
  Table A-2 (register select RS1-RS4 = port bits 0-3): port 00 written twice in a row at F000:020C
  and F000:0211 (MR1A then MR2A, the pointer moves after the first write); 08 likewise (MR1B/MR2B);
  05 written with 33h (IMR); 0D read (input port); 0E and 0F written (set and reset output port
  bits); 01/09 read (status A/B). Port 0C (do not access on the MC2681) is never used.
- **Ports 80-81 (PCS1): U28 MC68B50 ACIA.** `Datasheets\MC6850_ACIA.txt` (Motorola data sheet text,
  archive.org): register select high = data, low = control/status. Port 80 is read and then 81
  (F000:1DAA, F000:1DB0); 80 is written (control).
Each of these IN/OUT instructions has an end-of-line comment in Ghidra naming the register.

### Count check (10 December 2026)

A pass over Ghidra's whole listing of the three ROM blocks (3000 instructions at a time,
grepping IN and OUT) finds **157 IN/OUT instructions, all in U5 (F000)**; none in U15
(C000 and E000). 61 of them use a fixed port and carry a register comment (DUART 00-0F, ACIA
80-81). 96 go through DX (47 OUT DX,AL, 44 OUT DX,AX, 4 IN AX,DX, 1 IN AL,DX); the ports of
those are the ones in the table above where the DX value was read, and not yet checked one by
one for the rest. (The earlier count of 136 came from the function listings only; code outside
a function was not in it.)

### Every IN/OUT through DX, matched to its port (10 December 2026)

For each IN/OUT DX in U5 the nearest `MOV DX,constant` before it with no jump, call or other
DX change in between was taken from Ghidra's listing. Result: every constant port is one already
in the table above (0101, 0180-0183, 0200, 0280, 0300, FF22, FF50-FF66, FFC0-FFCA, FFD0-FFDA).
No new port. **13 places take the port from a register or variable, not a constant**, so their
port is decided at run time and is still open:
F000:036D (IN AX,DX, DX = AX), F000:037B (DX from before), F000:0760-0770 (five OUTs, DX from
the local [BP-4]), F000:0E3F and F000:0E63 (DX from [BP-4]), F000:1428 (DX = AX), F000:1500,
1508-150A, 1543, 154E (DX = DI), F000:1A26 (DX from before). Their callers must be read to find
the port.
Resolved since: F000:1428 (routine F000:1410) reads port FFD4 when its byte argument is not 0,
else FFC4: the 80186 DMA transfer count of channel 1 or channel 0. F000:0E3F writes AL to a
port that is the zero-extended byte [BP-2] (set by the caller). F000:036D reads the port held in
[BP-6] and compares the word with A360h. F000:1500-154E take the port from a word table at
[BP-1Ah]. F000:1A26 writes 40h to a port pushed earlier in the same interrupt handler (end of
interrupt to FF22 follows). Callers still to read for those.

## Which firmware the manual describes (plan step A10, 10 December 2026)

ND-12054-1 (Version 1, June 1988, in RetroTerm's docs\spec\TDV1200) says on its first page:
"This manual is written on basis of the alpha emulator version 3.03, and graphic emulator
version 3.01". The ROM here is labelled 01.0 (file name of U5). The version the terminal shows
under P8 TERMINAL ID is built at run time, so no version text is stored in the ROM to compare.
What the code does show: the CSI finals s t u z { | } ~ are not in its CSI dispatch
(csi_final_dispatch E000:485C), so the rectangle commands of ND-12054-1 sections 5.36-5.70 are
not in this firmware. So this ROM is not the 3.03 the manual describes; whether 01.0 is older
or a different product line is not known.

## Map of what is read so far - start here (10 December 2026)

A quick index for the next session. Details and evidence are in the Ghidra comments and in
`ghidra-command-lists.md` (one folder up). How to read this code (calling convention, the
F975 code segment, switch tables, handler words) is in the skill `ghidra-re`, section 0f-2.

**RAM (DS = 0, so these are linear addresses):**

| Address | What it is (read in the code) |
|---|---|
| 46E6 + n, n = 0..5Bh | The 92 setup bytes. `apply_setup_byte_n` (E000:5CB8) acts on one; table E000:6223, entry n-4. `apply_all_setup_bytes` (E000:293A) runs them all |
| 46EC | Operating level |
| 470E | Which serial channel (0 or 1) the 471D / 4729 settings are used for |
| 4715-471A, 4722-4727 | Serial channel 0 and 1 settings, given to `set_up_duart_channel_from_setup` |
| 1B7A | Marker 98h of the saved setup copy; 1B7B.. the 92 bytes; 1C06-1C09 four more. `ESC c` loads it, or writes the start values when the marker is missing |
| 4050-405E | One word per soft key 0-7 (label numbers - what draws them: not read) |
| 40C2 | Routine run when soft key 0-7 is pressed (key codes A0h-A7h) |
| 40C8 | Routine for printable characters 20h-7Eh |
| 40BC | Current parser state routine |
| 54FE | Table of far pointers, 4 bytes each; changed through `swap_entry_in_table_54fe` |
| 7398-739D | Six special codes watched for in bytes received through the ACIA |
| 739E-73A1 | Bytes sent for ACIA commands 5-8 (05h-08h after `acia_reset_buffers`) |
| 73A6, 73A7 | On/off bits of the ACIA commands |
| 73A8 | ACIA receive state: 052Ah, 06D8h after FFh, 0794h after a digit |
| 7942-794D | Power-up test results, one byte per test; any non-zero byte halts the terminal |

**Routines to start from:**

| Address | Name |
|---|---|
| F000:FF80 | reset_start |
| F000:566E | power_up_set_up_then_start_terminal |
| E000:02B4 | state_ground (every received byte) |
| E000:0984 / E000:485C | esc_final_dispatch / csi_final_dispatch |
| E000:2646 | reset_terminal_state_esc_c |
| E000:304B | set_setup_to_start_values (the factory values) |
| F000:9986 | acia_command_dispatch (word argument: low byte command 1-2Eh, high byte parameter) |
| E000:8AEA | builds setup-screen line lists and soft-key sets (cases 0-7) |
| F000:AB84 | the setup-screen key loop (B1h/C1h up, B7h/C7h down, B4h/C4h first line, DDh/EDh act) |
| E000:9398 | setup_screen_action_by_number (soft keys 0-4 when the set from case 7 is active) |

**Not in the code, needs a person or the machine:** which physical keys send codes 9Ch, 9Dh,
FBh, C6h, CAh and the B1h.. setup keys; what device sits behind the ACIA; whether RAM 1B7A..
keeps its contents with the power off; what attribute bit 40h looks like on screen.

**Not found (search-limited, most routines are still unnamed):** any Tektronix or vector
graphics code. The byte GS (1Dh) in `state_ground` has not been checked yet.

## Every place the firmware calls or jumps through a table or a stored address (10 December 2026)

Found by searching the instruction bytes (see the skill `ghidra-re`, section 0f-3), then
reading each hit with `get_disassembly_range`. A hit that shows `<undefined>` is a byte not
disassembled yet: either data that happens to hold FF, or code Ghidra has not reached.

**39 compiler switch tables** (`2E FF A7` = `JMP word ptr CS:[BX+table]`), as jump site ->
table offset in CS. The CS is the segment the code RUNS in, not the F000/E000 Ghidra shows
(for F000:99A9 it is F975); work it out from the callers for each F000 one before using a
table: C000:00E1->05E4, C000:2230->2414, C000:3732->3737, E000:04C4->058C, E000:05D0->05FC,
E000:0725->089E, E000:09F7->0C30, E000:0F59->1016, E000:10D1->1144, E000:1E64->1E8F,
E000:29EF->2955, E000:3254->3279, E000:329B->32BE, E000:3B5E->3CA6, E000:48AC->4E60,
E000:5534->5578, E000:5C4F->5C78, E000:5CD3->6223, E000:5DE6->5E03, E000:6743->67BD,
E000:69C2->6AEF, E000:6C42->6CCD, E000:6FA0->6FC3, E000:7437->746A, E000:7718->777A,
E000:7A4A->7AD4, E000:8003->8125, E000:87C1->8882, E000:8B18->8F99, E000:9337->9380,
E000:95DA->9729, F000:0151->0194, F000:27E2->0E0D, F000:2D89->138C, F000:32BD->18C3,
F000:3717->1D0F, F000:99A9->042C, F000:B3C0->10E0, F000:BEB3->1C09. One more hit at F000:3945
is not disassembled.

**Near calls through a RAM word** (`FF 16`): 40BC (parser state), 40BE (key routine), 40C2
(soft keys), 40C8 (printable characters), 73AA, 73AC, 76AE. Through a table indexed by BX
(`FF 97`): F000:A748 `CALL [BX+769C]` (the table filled in F000:AB84). Through ES (`26 FF 17`):
F000:9C69, the special-code table at FCA3:1156.

**Far calls through a RAM double word** (`FF 1E`): 77ED and 77F2 (in F000:19B0, the timer
interrupt), and the far-pointer table at 54FE, entry = (address - 54FE) / 4: entries 0 (54FE),
1 (5502), 2 (5506), 5 (5512), 7 (551A), 8 (551E), 0Ah (5526), 0Bh (552A), 0Eh (5536),
0Fh (553A), 10h (553E), 15h (5552), 16h (5556), 17h (555A), 19h (5562). What each entry holds
at run time: not read (filled by write_far_list_range for entries 2-9 and 3-9; entry 0 writer
not found).

**Search hits not disassembled yet** (bytes FF 1E or FF 16 in `<undefined>` places, to check):
F000:3218, 3229, 4C47, 7B68, 7E51, 93B0, 93B6, 9585, 95A4, 9601, 961D, 96C8, 9C02;
C000:A313 (26 FF 1F).

### Far table at 54FE: who calls which entry for the serial chips (10 December 2026)

Each entry is a far routine address (4 bytes). The ROM CALLS these entries but no writer
was found for them (search-limited), so the routines behind them are installed at run time
by something not found yet. What the ROM reports through each:

| Entry (offset) | Called from | When |
|---|---|---|
| 0Fh (553A) | dma1_duart_receive_buffer_done, store_received_byte_queue_72ea (0), F000:9046 (1), reset_duart_receive_buffers (2) | channel A receive ring reached its size (72EE) |
| 10h (553E) | the same two, and F000:93CC (status byte, bit 1 masked by 72F1) | channel A reached the stop limit 72ED (value 8) |
| 11h (5542) | duart_a_line_event_to_table_11_12 (1) | DUART input pin change, after duart_read_input_lines |
| 12h (5546) | duart_a_line_event_to_table_11_12 (0) | break change, channel A |
| 16h (5556) | dma1_duart_receive_buffer_done | channel B ring size (734E) |
| 17h (555A) | the same, and F000:93EE (mask from 7351) | channel B stop limit 734D |
| 18h (555E) | duart_b_next_byte_to_send | the channel B input pin read before each sent byte changed |
| 19h (5562) | F000:93BC (0) | break change, channel B |

Interrupt handlers read in full: isr_int1_duart (F000:16D4), isr_int2_acia_receive (F000:18E4),
isr_dma1_calls_9530 (F000:18AE), timer 1 (F000:162E), isr_int0_default_eoi_only (F000:16BC).
Ghidra had disassembled only the first two instructions of most of them.

## Ports - the build sheet for an emulated TDV 1200 (A4, 10 December 2026)

Taken from every IN/OUT instruction and every `MOV DX,constant` in all 733 functions of the main
program (Ghidra disassembly, not a byte scan). Routine names are the Ghidra names. 80186
register offsets are from the 80186/80188 Hardware Reference Manual 1990 (Datasheets folder),
section 5, peripheral control block figure; the block sits at its reset place FF00.

**80186 built-in devices (peripheral control block at FF00):**

| Ports | Device (manual section 5) | Set up by |
|---|---|---|
| FF22 | Interrupt controller, end-of-interrupt register | duart_init_ports_and_state, isr_nmi_vector2, isr_timer0_timer2_vectors8_19 |
| FF2C, FF3C, FF3E | Interrupt controller (in-service, INT2 control, INT3 control) | reset_start |
| FF50-FF56, FF58-FF5E, FF60-FF66 | Timer 0, timer 1, timer 2 (count, max count A/B, mode) | init_timers, timer1_start_one_shot |
| FFA0-FFA8 | Chip-select registers | reset_start |
| FFC0-FFCA | DMA channel 0 | dma0_start_transfer |
| FFD0-FFDA | DMA channel 1 (serial receive into the ring at 7314/7316) | duart_mode_and_dma1_receive_setup |

**Chips on the board:**

| Ports | Chip | Used by |
|---|---|---|
| 00-0F | SCN2681 / MC2681 dual serial chip (DUART), register map in MC68681_DUART_includes_MC2681_Sep85.pdf | write_duart_channel_mode, duart_init_ports_and_state, duart_enable/disable_transmitter, duart_read_input_lines, duart_output_bit7_set_or_clear, isr_timer0_timer2_vectors8_19 |
| 80, 81 | MC6850 ACIA (status/control 80, data 81) | acia_send_byte, acia_set_control_rts, acia_poll_receive_check_D, isr_int2_acia_receive |
| 0180-0183 | Not identified - a 4-register device set from arguments | set_ports_0180_0183_from_args, port_0180_set_mode, out_port_0182_masked_by_7777, choose_port_0280_word_set_by_mode, startup_main |
| 0280 | Display hardware (not identified) | port_0280_write_start, start_port280_once |
| 0300 | Display hardware (not identified; written 0 at start-up) | start_up_clear_port_300_and_save_top_words, startup_main |

Not ports: `MOV DX,FCA3` and `MOV DX,C3C2` load a segment for far lists (write_far_list_*).

**Ports given in DX from an argument (checked 10 December 2026):** only five routines do it.
duart_channel_reset (F000:0742) and duart_break_start_or_stop (F000:0DE4) write command values
(1Ah, 20h, 30h, 40h, 50h, 70h, 64h) to a port picked by channel - the 2681 command register;
read_dma_destination_low (F000:1410) reads FFC4 or FFD4 (DMA channel 0 or 1);
power_up_test_ports_ff50_to_ff66 tests the timers; duart_channel_loopback_test (F000:0250) reads
a port taken from a local and compares it with A360h - which port NOT VALIDATED. So no port
outside the table above is used, except possibly the one in F000:0250. The chips at
0180 and 0280/0300 still need identifying (A3), from the board photos and from how the code drives them.

## RetroCore against the port list (A4b, 10 December 2026)

Checked in the RetroCore repository (sibling checkout), source files only:

| TDV 1200 part | In RetroCore | Fits as it is? |
|---|---|---|
| 80186 instructions (ENTER, PUSHA, BOUND ...) | `HackerCorpLabs.Emulation.CPU.Intelx86`, level Intel80186, with tests | Yes |
| 80186 built-in devices at FF00 (interrupt controller FF20-FF3E, three timers FF50-FF66, chip selects FFA0-FFA8, DMA FFC0-FFDA) | **Not found.** Searched for FF22, FFA0, peripheral control block: no device. `TOVERIFY\Intel-8086\todo-80186.md` lists the timers as still to do | No - to build. The PC parts (I8259 interrupt controller, I8253 timer, I8237A DMA in `Chips.Intel`) are different chips with different registers; their logic may be reused, their register layout cannot |
| SCN2681 dual serial chip, ports 00-0F | `Chips.Motorola\src\DUART\SCN2681`, with tests | Probably; register-by-register check against the TDV 1200 use still to do |
| MC6850 ACIA, ports 80-81 | `Chips.Motorola` ACIA MC6850 | Probably; same check |
| Device at 0180-0183 | Unknown chip | Identify first (A3) |
| Display at 0280 / 0300 | Unknown chip. RetroCore has MC6845 and MC6847 video chips; whether the TDV 1200 uses either is NOT VALIDATED | Identify first (A3, board photos) |
| Keyboard | Unknown; TdvFamily has a keyboard base class | Identify first |
| Machine frame | `RetroCore.Machines.TdvFamily` (memory map, chip selects, beeper, printer line) and the TDV 2200 machine as the pattern | Yes, as the pattern |

## Chips read from the board photo (A4c, 10 December 2026)

From `TDV-1200\Photos\01_tdv1200_processor_board_IMG_20200709_175445674.jpg` (board
"TDV1200 PROCESSOR BOARD", order no. 967041, rev. 1.5, week 12/91). Markings as printed:

| Place | Marking | What it is |
|---|---|---|
| U10 | MC2681P | Dual serial chip (ports 00-0F) |
| U28 | MC68B50P | ACIA (ports 80-81) |
| U32 | SCX6206STK/N3, TDV1002 | Signetics SCX6206 gate array, Tandberg custom part TDV1002. Largest chip with no standard function: the display logic (ports 0280/0300) is the first candidate - GUESS, NOT VALIDATED |
| U33 | Socketed chip under a metal clip | Marking hidden. The 80186 is the only processor the code fits - GUESS which socket it is |
| U39 | Square chip under a heat sink | Marking hidden. Unknown |
| U17 | Fujitsu 8464A-10L (JAPAN 9043) | 8 KB static RAM (MB8464A). CORRECTED from the close-up photo 03 (first read as R864A-101). Whether it is the battery-kept RAM holding the saved setup at 1B7A is NOT VALIDATED |
| U30 | M5M5165P-70L | 8 KB static RAM |
| beside J3, left of U17 | KM62256ALP-10 | 32 KB static RAM (its U number is not readable in the photos) |
| U31 | Label 967155 -01.0- (20 pins) | A programmed Tandberg part (PAL or small PROM, number 967155) - likely address decoding, GUESS |
| U6, U16 | Empty sockets | Room for more ROM or RAM; jumper ST4 next to U36 chooses 8K RAM or 16K PROM |
| U5, U15 | ROMs (labels) | The two ROM files |
| BAT1 | Coin cell | A battery: some RAM keeps its contents with the power off - which RAM NOT VALIDATED |
| Y3, Y4 | SXO-1100APH 38.6670 MHz, 42.3503 MHz | Two oscillators: two pixel clocks for 80 and 132 columns - GUESS |
| (yellow) | 3.6864 MHz | The usual crystal for 2681 baud rates |

Photo 04 (top half): the chip under the metal clip sits in a socket whose clip reads "ITT CANNON LCS-68" - a 68-pin PLCC socket; the 80186 comes in a 68-pin PLCC, so it fits, but the chip marking is still hidden (NOT VALIDATED). The other square chip is under a heat sink, 68-pin size by eye. Which of the two is U33 and which U39 cannot be read safely from the photos: the U33 print sits between them. U12 (upper left) carries another Tandberg label, 96715x (last digit not readable) - a second programmed part.
Close-ups read: photo 02, 03, 04 and 08. Ports 0180-0183: no chip on the board matches yet. U32 (TDV1002) and U39 are the candidates.

## What the code does with ports 0180-0183, 0280 and 0300 (A4c, 10 December 2026)

Read in Ghidra (disassembly of F000:092A, F000:06E6, F000:03D4):

- **0180-0183** (set_ports_0180_0183_from_args): four arguments, each cut to 6 bits (AND 3Fh),
  merged into the copies at 7777-777A (top two bits kept, 7777 gets bit 7 set, 777A gets C0h),
  then written 0182 <- 7777, 0181 <- 777A, 0183 <- 7778, 0180 <- 7779 (7779 also ORed with
  byte BC). Four write-only 6-bit registers with two control bits each. What they control is NOT
  VALIDATED.
- **0300**: written once with 0 at the start of start_up_clear_port_300_and_save_top_words, right
  before the set-up below. Then, in the same routine: word FFF6 <- 0, word FFFE <- 0, word FFFC <-
  7938; at 7938 a block: 7938 = 1, 793A = 7798, 793C = 0, 793E = 00E0; at 7798 a block of words
  (7798/7799 bytes 0, 779A = 0, 779C = 0084, 77A2 = 779E = 7940 ...).
- **0280** (port_0280_write_start): waits while byte 7798 is not 0 (with a count-down of 2200h),
  sets 7798 = 1, stores the argument at 7799, writes 0 to port 0280.

**This matches the start-up of the Intel 82586 co-processor, word for word:** its fixed
configuration pointer sits at the top of memory (FFF6 bus width, FFFC/FFFE address of the next
block), that next block is "busy = 1, offset of the control block, base", the control block has
status, command and list offsets, a write to one port is the reset and a write to another is the
"channel attention" that makes the chip read its command. GUESS, NOT VALIDATED: no 82586 is
visible on the photos; it could be under the heat sink or the metal clip (both 68-pin size). The
82586 manual's exact layout must be checked against these words before anything is built on it.
RetroCore's `Chips.Intel` has an 82586.

**Checked against RetroCore's 82586 (`Chips.Intel\src\Intel82586Regs.cs`), 10 December 2026:**
its configuration pointer is at FFFFF4, bus-width byte at +2 (= FFF6) and the next-block address
at +8 (= FFFC/FFFE); the next block has busy at +0, control block offset at +2, base at +4. The
TDV 1200 start-up writes exactly those places (FFF6 = 0, FFFC/FFFE = 7938; 7938 busy = 1, 793A =
7798, 793C/793E base). So the layout agrees. This is agreement with another implementation, not
with the chip's manual, so it stays NOT VALIDATED until the 82586 data sheet is read; the base
value 00E0:0000 (high word E0h) is not explained yet. The chip itself is still not seen on the board.

**Checked against Intel's 82586 Reference Manual (210891-002, June 1983, section 3.1, page 24;
bitsavers components/intel/ethernet), 10 December 2026:** the configuration pointer starts at
0FFFFF6H; byte FFFFF6 is SYSBUS (0 = 16-bit bus, 1 = 8-bit); FFFFFC holds address bits A15-A0 and
FFFFFE bits A23-A16 of the next block (ISCP). The ISCP is: +0 BUSY, +2 control block (SCB)
offset, +4 SCB base A15-A0, +6 SCB base A23-A16; all command blocks must sit in the one 64 KB
segment at that base. The TDV 1200 writes SYSBUS 0 (16-bit), ISCP at 00:7938, BUSY 1, SCB offset
7798, base 00E0:0000 as bits A23-A16 = E0h. **The memory layout is VALIDATED against the manual.**
Still open: no 82586 is visible on the photos, and a base of E00000h is above the 80186's 1 MB
(its address pins stop at A19), so either the 82586 sees a different address map or the high bits
are not wired - NOT VALIDATED either way.

**Port 0200, found 10 December 2026 (missed by the first port list):** written (OUT DX,AL, value not
set first) by the INT3 interrupt handler at F000:1668, between the 82586 work and the end-of-interrupt.
The first scan missed it because Ghidra's function for that handler ends after two instructions;
the code after it is not inside any function. So the port list was built only from code inside
functions and may miss other ports in code outside them. Meaning of port 0200: NOT VALIDATED
(GUESS: acknowledge of the 82586 interrupt).

**Byte search of both ROM files, 10 December 2026** (pattern: MOV DX,constant directly followed by
IN or OUT, every hit then read in Ghidra). U15 (C000 and E000) has none: all port work is in U5.
U5 gives the ports already listed plus two: **0200** (INT3 handler, above) and **0101**, written
FFh in duart_init_ports_and_state at F000:0DAB, just before an end-of-interrupt (8000h to FF22).
Meaning of 0101: NOT VALIDATED. This search does not see a port number loaded into DX further away
from the IN/OUT, so the list is still not proven complete.

## Strings (A8, started 10 December 2026)

Ghidra lists 715 strings: 510 in U15 (C000) and 205 in U5 (F000). None has a reference in Ghidra,
and the string addresses do not appear in the code as plain offsets. The U15 menu text is one
packed run of zero-ended strings starting at C000:3C24 ("DRUCKER", German menu words; some carry
control bytes such as 8Eh, 95h, 97h and 0Ah inside or in front). Two places load the segment C3C2
(C3C2:0004 = C3C24, the start of that run): e000:0000 passes far pointers C3C2:347E and
C3C2:349E to F000:54D8; the words at those places are lists of far pointers C3C2:xxxx (menu
records). A blind byte search for far pointers to the string starts gave mostly chance hits and
was thrown away. Next: read how menu_draw_page_from_record and F000:54D8 walk those records, so
each string is tied to its routine from the code, not from a byte pattern.

**How a text is found by its number - read and checked 10 December 2026:**
get_message_text_by_number (F000:53F2) uses a table of far pointers at RAM 54CE, 4 bytes per entry
(swap_entry_in_table_54ce, F000:55CC, writes one entry). write_far_list_range (F000:54D8) fills a
range of entries from a list in ROM: U5 fills entries 3-9 from FCA3:0024 (F000:55AC), U15 fills
entries 2-9 from C3C2:347E (E000:0000). Entry 4 (RAM 54DE) is the group table for numbers below
20000; entry 0 (RAM 54CE) the list for 20000 and up. Followed by hand from the ROM bytes:
U15's entry 4 = C3C2:645E; group 0 -> FE21:00E2 gives texts 1-3 = "exit", "enter", "- more -";
group 1 -> FDC2:018C gives text 512 = "Firmware Revision Levels", 513 = "Emulator  : ". The two
parallel tables (byte 7263 = 0 and 1) point to the same lists for these two groups.
U5's entry 4 = FCA3:000A; its group 0 texts are packed: bytes 80h and up stand for whole words
(text 3 reads "83 80, DUART 99. A!") - a word list still to find. Which of the two set-ups is in
force when both ROMs are fitted (U5's or U15's entry 4): NOT VALIDATED - depends on which runs last.

**Packed words, read 10 December 2026:** inside a text, byte FFh means "the next byte as it is";
bytes 01h-1Fh (not 0Ah) and 80h-FFh are word numbers: copy_text_by_number_7263 (F000:538A) takes
54CE entry 2 (for 01h-1Fh, word = byte - 1) or entry 3 (for 80h+, word = byte - 80h), adds byte
7263 x 4, and copies that word. 0Ah is a line break inside a soft-key label (shown as | below).

**All messages written out** (U15's table set-up, numbers below 20000 only) into
`TDV1200-messages-table0.txt`, `-table2.txt` and `-table3.txt` beside this README, one line
"number TAB text". Byte 7263 = 0: English; = 2: German (umlauts as the 7-bit national letters,
e.g. "DRUCKER MEN]" = DRUCKER MENÜ); = 3: French (shorter list). Tables 1, 4 and 5 give the same
words as table 0 for these numbers (compared by the script) - which language each is meant for
is NOT VALIDATED. The list lengths are not stored where the code reads them, so each group was
read until a pointer left the ROMs: the last entries of a group may be rubbish, and the tool that
wrote the files (a small script that follows exactly the steps above) was not checked against a
running terminal. Messages 20000 and up (54CE entry 0) are not written: that entry is filled by
code not found yet.

## Segment registers and the switch tables in Ghidra (10 December 2026)

- DS = 0 is set at all 733 routine starts (script SetDsZeroAtFunctionEntries.java in the user's
  ghidra_scripts folder, then auto-analysis): RAM byte 46EC now shows 64 users, 5445 27, 7777 12.
- Ghidra cannot be told CS in real mode: its x86 language works CS out from the instruction address
  (ia.sinc line 1108, CS = address >> 4 AND F000), so every CS: operand in U5 is read as F000.
  Tdv1200CsReferences.java adds the right reference instead (module segment x 16 + constant):
  8 switch tables, F000:01A4, 283D, 2DBC, 32F3, 373F, 9B7C, B3F0, BF19.
- Tdv1200DecodeJumpTables.java decoded all 136 cases of those tables and linked each from its
  jump (COMPUTED_JUMP). Entry count = the CMP value + 1. Check: the most common targets are each
  switch's own default (F000:9BD8 for 24 cases, BF45 for 12, B3A1 for 10), the place its range
  check jumps to. What each case does is not named yet.
- All 8 switches now carry a plate comment at their jump listing each case (10 December 2026):
  acia_command_dispatch (46 cases), the two set-up key switches on key codes B0h-C7h, write_duart_channel_mode
  (0-0Ch to a code), and four test-menu switches (F000:27E2, 2D89, 32BD, 3717).

## Which routine shows which message (A8b, 10 December 2026)

- write_text_on_row_centred_if_col_0 (F000:856E) takes the message number as its first argument
  ([BP+6], far call); a number of 7530h (30000) or more means "no number, the text is passed in".
- Every call with a constant number now has an end-of-line comment in Ghidra with its text (19 calls).
- There are TWO text sets: U15's (filled at E000:0000, entries 2-9) and U5's (filled at F000:55AC,
  entries 3-9). U5's set is written out in `TDV1200-messages-U5-table0.txt` (167 lines, language 0:
  self-test texts such as "RAM Test error!", "TEST RESULTS", "Mouse Test", "Configuration").
- The test screens (F000:1A30-517F) only make sense with U5's set (with U15's the numbers fall outside
  its lists); the set-up pages (F000:B4E5 "PUSH-key", B55F "Label:", BA6C "HEX:") read right with
  U15's set. So which set is loaded depends on when the code runs; when each set-up runs is NOT
  VALIDATED. The F000 call comments give both readings.
- The routine named acia_test_screen_header (F000:3392-33B6) shows "DOUBLE HEIGHT", "ELONGATED" and
  "ELONGATED AND DOUBLE HEIGHT" with U5's set: its name may be wrong (not renamed yet).
- The message reader is a small Python script that follows get_message_text_by_number step by step;
  it reproduces the earlier English list (1 exit, 512 Firmware Revision Levels, 1024 PRINTER MENU,
  1035 Cursor Type, 1561 PK). List lengths are not stored, so each group is read until an address
  leaves the ROMs; the last entries of a group may be rubbish.
- When each text set is loaded (read the same day): power_up_set_up_then_start_terminal (F000:566E,
  called from run_power_up_tests_into_7942 <- startup_main <- reset) loads U5's set first (F000:5689),
  then at F000:586D calls start_terminal_after_power_up_or_halt (E000:457E), which loads U15's set at
  E000:459E. So power-up screens before F000:586D show U5's texts and the terminal and its set-up pages
  after it show U15's - which fits both readings above. Whether every path through F000:566E reaches
  F000:586D was not traced.
- Table entry 0 (message numbers 20000-29999): no code in either ROM writes it. The only writer of the
  table is swap_entry_in_table_54ce, called only from write_far_list_range (start entries 3 and 2);
  the bytes CE 54 / D0 54 appear only in the two readers and that writer, and no other far call to the
  writer exists (byte searches, 10 December 2026; search-limited: a write through a computed pointer
  would not show). No call with a constant number in 20000-29999 was found either.
- acia_test_screen_header (F000:334C) renamed test_page_character_sizes_and_attributes: it makes no
  serial-port call; it shows the character-size titles and lines through write_text_with_attribute.
- draw_8_labels_from_list (F000:C146) takes a pointer to 8 label numbers (one per soft key; 30000+ means
  a text from a list at [arg2]+15A0h instead). For 12 of its 29 callers the 8 numbers are stored just
  before the call; each such call now has an end-of-line comment with the numbers and texts, e.g.
  F000:32A6 test menu: exit, VIDEO TEST, CRT TEST, RAM Test, DMA Test, Interf. Test, KEYBOARD TEST,
  - more -; C000:33D5 editing keys: exit, INSERT CHAR, DELETE CHAR, INSERT LINE, DELETE LINE, ERASE
  PAGE, (0), PRINT PAGE. Slots not stored there are marked "set elsewhere". The other 17 callers pass a
  list built elsewhere (no LEA of a local list before the call): not followed yet.
- The terminal's soft-key label pages live in RAM 4050-405E (8 words, drawn by draw_8_labels_4050 and
  state5440_action). Ten routines fill it with constants; each now has a comment listing keys 1-8:
  enter_terminal_key_level: exit, set up, host keys, COPY TO NOTE PAD, NOTE PAD, print keys, local
  function, LINE ...; soft_keys_of_label_set_1: exit, CONV. MENU, DISPLAY MENU, GENERAL MENU, comm.
  menus, PRINTER MENU, KEYBOARD MENU, clear/reset; soft_keys_of_label_set_6: the calculator keys
  (exit res, C, CE, RM, M -, M +, R <-> M, DEC/HEX, +/-, 00, 000); build_soft_key_labels_by_mode: SYSTEM
  MENU, COMM.A MENU, COMM.B MENU and CLEAR DISPLAY, CLEAR COMM., RESET TERMINAL, FACTORY DEFAULTS;
  set_up_key_level_entries_44_47: F6-F13. Slots a routine does not store are marked "set elsewhere".
  Other RAM label lists (76DA set-up, 66C6 and 66EE test pages) not done yet.
- Set-up label list 76DA (U15 texts), filled at four places, each now commented: F000:B2B6 text-entry
  keys (exit, INSERT CHAR, DELETE CHAR, ERASE STRING, WRITE TEXT, WRITE HEX, WRITE CONTROL, PUSH-key
  9-16); F000:BD86 tab page (exit, CLEAR TAB, CLEAR ALL TABS, RESTORE VALUES, STORE VALUES, SET TAB,
  SET 8 COL TABS); F000:AAF8 (exit, RESTORE VALUES, STORE VALUES, enter); F000:A388 (exit ... NEG/POS
  MODE). Test list 66C6 (U5 texts) at F000:4CB5: exit, Line B Ch 1, Periph. Ch 2, OptLineA Ch 3,
  IntLineA Ch 4, CYCLIC, EXTERNAL LOOP, ENTER. List 66EE is copied word by word from a far list
  (F000:4297): not followed.

## Which firmware this is, against manual ND-12054-1 (A10, 10 December 2026)

- ND-12054-1 (Version 1, June 1988) says in its preface: "written on basis of the alpha emulator
  version 3.03, and graphic emulator version 3.01" (product ND 110140).
- These ROMs name themselves differently. U15's text set holds message 1559 (617h) "VT 220 Emulation"
  and 1560 (618h) "TDV 1200/17 SW : 967200"; the routine at E000:96D0 passes exactly these two to the
  revision page (C000:326F, title message 512 "Firmware Revision Levels", row "Emulator  : ").
  copy_far_string_by_number (F000:5B42) gives the strings on that page: numbers 0 and 1 come from
  table entry 6 = C3C2:5E50 in U15: "RUBY" and "TDV 1200/17"; number 10h is U5's own "05.4" at
  FCA3:0E82; number 11h comes from RAM 794E (filled at run time, not followed).
- So this ROM pair is a VT 220 emulation (software number 967200), not the ND alpha emulator 3.03 the
  manual describes. Which text goes on which row of the revision page ("RUBY" after "Emulator :"?)
  is NOT VALIDATED - the row numbers were not traced.
- CORRECTION: earlier text (here and in ghidra-command-lists.md) said no version text is stored in the
  ROMs. U5 holds "05.4" and U15 holds "RUBY", "TDV 1200/17" and the two strings above.
