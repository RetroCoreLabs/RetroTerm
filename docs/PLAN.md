# RetroTerm — what is left to do

**Full path:** `docs\PLAN.md`
**Updated:** 24 December 2026
**Next:** the "Without Ronny" queue below, from Q1e down (Q1a to Q1d done).



## Without Ronny: the queue to finish on our own (written 23 December 2026)

Work through this from the top, one item per helper, test first, push when green. Skip an item
another session holds (ask it first). Anything that needs Ronny goes to the "Queued for Ronny"
list below and is asked at the end in one go. Items only Ronny, a machine we cannot run or a
missing source can settle are NOT in this queue.

Q0. Look at what was drawn (found 24 December 2026: these changes were tested but never rendered and looked at)
- [ ] Q0a. ndterm national letters from the ROM, all 12 sets: render (C and web) and look at the picture.
- [x] Q0b. Done 24 December 2026: STX/ETX, the mode 62 erase and CSI X over a row end rendered, the PNGs looked at, pinned in Tdv2200FirmwareChangesRenderTests (all three red with the fixes broken). Print screen draws nothing on the screen; its printer bytes are checked one by one in Tdv2200PrintScreenFollowsTheFirmwareTests.
- [ ] Q0c. ndterm web STX blanking: read real canvas pixels if the web tests can, otherwise say it was not looked at.

Q1. TDV, no machine
- [x] Q1a. RetroTerm PC number pad in Numeric Pad Function Mode: done b7140db4 (User's Guide 9.2); PC pad ENTER still open as BUGS.md B83.
- [x] Q1b. T-B1c read-cell DCS T A / C: done 23 December 2026 (8998d775): the 9 S answers nothing, RetroTerm already did nothing, pinned by a test; BUGS.md B84.
- [x] Q1c. T-B1d, done 23 December 2026 (see T-B1d below; what is left is BUGS.md B85 and B86).
- [x] Q1d. Done 23 December 2026: SENDKEY ctrl=true, and the TDV 2200 lamps are one set (measured in RetroCore). The rest of B81 has no source yet and stays open there. ndterm already has one lamp set (c/src/tdv2200.c: ENQ/ACK/NAK and CSI n S both use rt_set_lamp), so it needs no change.
- [ ] Q1e. TDV hard copy rules from the 2215 manual 7.4.1 / 7.4.3 (only 20h-7Eh to the printer, XON/XOFF handshake, LOG mode by switch 69), and ND-1200 page 80 (MC 0 with Origin Mode prints the work area).
- [ ] Q1f. One declared mode table per TDV family (number, name, models, manual section, handler), Ronny's clean-up of 4 December 2026.
- [ ] Q1g. Tick the done duplicates in Phase 4 (NDVIDEO, GRM, 61 CLL, PAGE mode, STX/ETX/EOT, done as T-C1 to T-C5).

Q2. TDV, measured on the real 9 S firmware in RetroCore (method: docs\spec\TDV1200\ROM\measured-*.txt)
- [ ] Q2a. CTRL with a number-pad key in Function mode; the rest of the CLEAR key (ERROR indicator, printer wait); CR or LF after an intermediate byte inside ESC [; then both programs follow, test first.

Q3. Code health, no machine
- [ ] Q3a. B82, the side panel test that failed once: run the full fast gate until it fails, keep the message, fix the cause.
- [ ] Q3b. About 200 Task.Delay-then-assert waits in src\tests\RetroTerm.Tests (CLAUDE.md "Never wait on the clock"): replace with FlushAsync or a deadline poll, file by file, starting with TerminalSessionRealConnectionTests.
- [ ] Q3c. SessionPreflightTests (recommended 26 August 2026, never built); the two MCP roadmap items (attribute-aware screen read).
- [ ] Q3d. TestServerApp state per session instead of per process.
- [ ] Q3e. Settings folders to Documents\RetroTerm (settings, connections, scripts, key bindings, colour schemes, fonts, SSH known hosts), with a move of the old files.

Q4. 3270 against the TK5 test container (never Ronny's TK5 on 3270)
- [ ] Q4a. Phase C items 15-17: LISTCAT/LISTDS paging, second logon, TRANS messages, DFT abort reply, RECFM=U, HTTPD/FTPD, mvsMF writes and token lifetime; then the Host Files work they unblock.
- [ ] Q4b. TK5 logon with IBM-3277-2, 3179-2, 3180-2 and 3279-n-E.

Q5. Bigger features, no machine
- [ ] Q5a. 3270: clickable PF1-PF24 row, block copy and cut, macros on the script language, several sessions to one host with an LU name.
- [ ] Q5b. One keyboard window: the TDV keyboard onto the shared description (TDV panel tests kept green).
- [ ] Q5c. Every 3270 feature reachable over MCP, declared on the command metadata.

## TDV plan: RetroTerm and ndterm/ndtermx together (Ronny, 22 December 2026)

Two programs emulate the TDV terminals: RetroTerm (C#, this repository) and ndterm/ndtermx (C, the RetroTermWeb repository in WSL; since 22 December 2026 this session owns its changes and validation, Ronny). Both follow the measured TDV 2200/9 S spec. State read 22 December 2026: RetroTermWeb's c/docs/tdv-spec-bugs.md says the C library passes all 653 host sequences, 1142 keys and 117 PC keys (state of 12 December); RetroTerm fails 77 host sequences (B61, red by Ronny's decision of 12 December).

T-A. The shared spec
- [x] T-A1. (Done 22 December 2026: host-sequences.json, keys.json and the schema are byte for byte the same; pc-keymap.json has the same data (JSON compared equal) and differs only in line endings; README.md says the same about pc-keymap 1.1.0 in other words; RetroTermWeb also has SPEC.md and the font folder, which RetroTerm's tests do not use.) Check that RetroTerm's copy of the spec (src\tests\RetroTerm.Tests\TDV\Spec) is the same version and the same files as RetroTermWeb's spec/tdv2200; list every difference.

T-B. Findings that ndterm/ndtermx should have (done in RetroTermWeb directly, test first)
- [x] T-B1. (Done 22 December 2026, read-only comparison; sources checked: ghidra-command-lists.md line 390 ESC dispatch "anything else | ignored", lines 399-402 CSI with a private marker dropped, TDV2200-9S-FIRMWARE-FINDINGS.md lines 91-95 mode list without 4.) Results for ndterm (RetroTermWeb 546b9a3), each with its firmware source:
  - [x] T-B1a. (Done 22 December 2026, RetroTermWeb 5790049, not pushed: as U32 9923-9A15; test_print_screen_bytes red then green.) Print screen: ndterm sends '?' for cells outside 20h-7Eh, sends trailing spaces, never sends the form feeds; the firmware prints those cells as blanks, sends no trailing spaces, and sends FF by set-up bits (findings lines 160-164). Fix in ndterm, test first.
  - [x] T-B1b. (Done 22 December 2026, RetroTermWeb 11bdd0f, not pushed: CSI n U as U93 34F0, national positions stored by the column table at 2A2C. Left open: the 8 sets only CSI U reaches are stored and printed right but DRAWN as plain ASCII - drawing them from the character ROM changes the web version too and replaces the hand-drawn national letters, Ronny to decide; CSI 0 U stores FFh, effect not read; power-on value of 5F2F not read.) CSI n U, national set (findings line 84): missing in ndterm (only 4 sets, ESC % I/N/S/G); RetroTerm has it. Add to ndterm, test first.
  - [x] T-B1c. (Closed 23 December 2026, no code change: the real 9 S firmware answers nothing, measured in RetroCore; both programs already do nothing; tests pin it in both. BUGS.md B84.) DCS T A / DCS T C, read the cell at the cursor (findings line 65): missing in ndterm AND RetroTerm.
  - [x] T-B1d. (Done 23 December 2026 in ndterm, RetroTermWeb 251412f, 7acbaba, 2cc58e6, 46972b0, 1c34c62, c01172a: margin bell, CSI 5 i relay (measured on the 9 S), Bell set-up, modes 53, 69 with LOG, 72. Not built, with reasons: modes 40/42/43/67/79/86 and host XON/XOFF, BUGS.md B86; margin bell on double width, B85.)
  - [x] T-B1e. (Decided 22 December 2026, Ronny: ndterm keeps them, like RetroTerm.) Extras the 9 S firmware ignores but ndterm acts on: ESC c/D/E/M/7/8/=/>, ESC ( n and ESC % x set changes, CSI ? and CSI > sequences, CSI 4 h insert mode. RetroTerm keeps such extras by Ronny's decision of 12 December 2026; whether ndterm keeps them too is Ronny's call.
  - [x] T-B1f. (Done 23 December 2026 by the retro-tdv session, checked in RetroTermWeb's log: CSI n X 459539e and 47e0ff6; CR/LF inside ESC [ and CR on row 25 18a6506; STX/ETX, CSI 62 l, CTRL+CLEAR and SYN 728a438, 09e43af and b80c8b0; Page/Roll a174bc0. RetroTerm 0c158144.) CSI n X past the end of the row: measured 22 December 2026 (it runs into the next row and stops after row 25; BUGS.md B80, RetroTerm fixed). ndterm erases nothing past the screen end: check ndterm against the measurement. Also check ndterm for B80's CR-with-CRLF, LF keeps the column, CR/LF right after ESC [ or after a parameter in state B, CR with CRLF on row 25 (rolls in Roll, not in Page), and for B81's 2200 STX/ETX video off, CSI 62 l erase, Ctrl+CLEAR (FBh) and SYN clearing lamps 1-3 by Clear Lamps (all measured 23 December 2026, docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt; RetroTerm fixed).
  - [x] T-B1g. (Settled 23 December 2026, no change: ESC c is one of the extras RetroTerm keeps by Ronny's rule of 12 December 2026, and the 22 December 2026 decision names ESC c among the extras ndterm keeps too.) RetroTerm: ESC c reaches the base reset although the 9 S firmware ignores it; check against the 12 December decision before changing.
- [ ] T-B2. From now on every RetroTerm TDV fix says whether ndterm/ndtermx need the same, and does it there too.
  - [x] T-B2b. (Done 24 December 2026: TDV 2200 Printer Mode, mode 69 Local/Rem., Remote, Log; in LOG the cursor row is printed before LF, CR with CRLF, a bare FF and the end-of-line wrap (not on the bottom row in Page mode, U32 9502), and every CSI i is ignored (3BAC); Tdv2200PrinterModeLogTests, red first. The 2215 keeps its printer mode from the connection, BUGS.md B53.)
  - [x] T-B2a. (Done 24 December 2026: TDV 2200 print screen as U32 9923, mode 72 Printer Form-feed, the printer table 9A16 copied from the ROM, the stored byte per cell from TDV2200Emulator.TryGetStoredBytes, which the spec suite now reads through too; Tdv2200PrintScreenFollowsTheFirmwareTests, red first. Ronny decided 24 December that print screen follows the stored byte. Also: the TDV 2200 key click starts Off, measured; 3df75b9a had followed the 2215 manual.)

T-C. RetroTerm TDV items a manual can settle (test first, each from a quoted manual line; no source = written as none)
- [x] T-C1. (Done 23 December 2026, TDV 1200, BUGS.md B81/B36; 2200 left open.) NDVIDEO's final byte (ND-1200 manual 5.59 gives 7F)
- [x] T-C2. (Done 23 December 2026, 1200/2200/2215, BUGS.md B81.) PAGE mode does not change what the screen does
- [x] T-C3. (Done 23 December 2026, TDV 2215 only; 2200 firmware sends STX/ETX to the graphics board, 1200 no source; BUGS.md B81.) STX, ETX and EOT outside 2115 mode (2215 manual 8.4)
- [x] T-C4. (Done 23 December 2026, TDV 2215 erases on a change; 2200 no source; BUGS.md B81.) GRM, mode 62: start with the rendered test
- [x] T-C5. (Done 23 December 2026, TDV 2215 CLEAR key; 2200/1200 no source; BUGS.md B81.) 61 CLL, the lamp-clear setting (BOTH, KEY, SYN; 2215 manual 8.7.1)

T-D. Blocked on a source or hardware (each stays open until a source is found)
- [ ] T-D1. TDV 2215 keyboard: which keyboard (item number) and legends
- [ ] T-D2. Phase T items T17, T2/T3/T1/T12, T19, T8, T6, T9 and R10
- [ ] T-D3. NDSS1 to NDSS9, the character-set numbers, TDV 2200 ROM banks 3 to 7, a bare SI on the 2215
- [ ] T-D4. The two ND model identification bytes; graphics mode 8 rectangle-fill coordinates

T-E. Ronny
- [ ] T-E1. Answers on BUGS.md B45, B47 to B53

## Queued for Ronny (the loop of 20 December 2026 - asked together at the end)

Answered by Ronny 20 December 2026: mode table = obey only each model's manual; Phase C runs against the Hercules already running (not Docker); Phase P TK5 setup is the RetroCore session's; hardware facts are to be looked for in the Tandberg documentation folder (E-side HW\Tandberg) first.
Answered later the same day: the live TK5 tests use the running Hercules named in %USERPROFILE%\.retroterm\tk5-tests.json (they write data sets and jobs there; the 1 December container-only rule is dropped while the file exists); the TDV 2215 gets the real 4024 keyboard built from its layout file.

- P. (Done: checked by Ronny, 23 December 2026; no test log in the repositories.) Print a job from a RetroCore System/370 to RetroTerm's line printer: no TK5 is installed for RetroCore on this PC (no Media folder, RetroCore not running). Needs TK5 installed and booted in RetroCore (RetroCore's own install script; its sessions' work). Unblocks the last Phase P item.
- C (items 13-17). The TK5 test container: Docker is not running (neither Docker Desktop on Windows nor the docker daemon in WSL). Needs Docker started. Unblocks all of Phase C.
- R10. TDV 2200 graphics board: only port 00 bit 5 is left (T6), and it needs the schematic.
- Mode table, per row: the table already has a "only where the manual lists it" switch per row (src/RetroTerm.Core/Terminal/Emulators/TDV/TDVEmulatorBase.ModeTable.cs); only row 61 uses it. Turning it on for the others makes e.g. CSI 31 h do nothing on a TDV 1200, which a host may rely on. Needs Ronny to choose: obey only the manual, or keep all models obeying all rows.
- Phase C, live TK5 run 20 December 2026 on the Docker test container (s3270 from the wc3270 folder put on the PATH for the run): 44 tests, 40 passed. Red: Tk5AttnTests (B9, red by Ronny's decision of 24 November), the two class G print jobs (B10, no byte reached the printer this time), buffer size 32767 (B6, s3270 hangs; RetroIO item 18), and the termtest colour walk once (line 25 differed in the full run, passed when run alone: flaky, not yet in BUGS). On Ronny's own TK5 the run left HERC03 logged on after the 32767 hang (B39), so later tests were refused there.
- T17, T2/T3/T1/T12, T19, T8, T6, T9. Each waits on a hardware fact (factory tab stops, graphics board wiring, printer model, graphics board crystal, port 00 bit 5, photos and codes per keyboard) - see Phase T.
- B (items 8, 9, 9a, 9b). Ronny looks at the app: the print windows and sample PDF, the IBM keyboards and 3270 colours, Alt+Shift+letter in ISPF, Automatic Replies and All Tabs.
- D (items 18, 19). RetroIO changes (IND$FILE record size and buffer limits; refusing extended orders without -E) are in the RetroIO session's repository.

- [x] (Done 20 December 2026: Tdv4024Keyboard and Tdv4024KeyboardTables, every row of the layout file; G13 ends a 2215 privacy message from every key surface, PC key Alt+O; Tdv4024KeyboardTests. Typing on the 2215 goes through the 4024 and the 2215 firmware's code table since 20 December 2026 (Tdv2215KeyCodes); the 2215 on-screen keyboard still draws the 4580. See BUGS.md B53.) TDV 2215: build the real 4024 keyboard from its layout file (Keyboard 4024, firmware 961292 rev 2) and use it for the 2215; CLEAR is G13 = FBh (Ronny, 20 December 2026).

- [x] (Done 20 December 2026: Tdv4024KeyVisualLayout, VirtualKeyboardPanel.Draws4024Keyboard in theme brushes, the 2215 special keys bar with 4024 legends, SENDKEY names through the 4024; Tdv2215OnScreenKeyboardTests, Tdv4024KeyVisualLayoutTests. What stays open is in BUGS.md B53.) TDV 2215: draw the 4024 on the on-screen keyboard, from its layout file, themed (Ronny, 20 December 2026).
- [x] (Done 20 December 2026: Tdv2215PrinterMode, printer_mode on the connection, Manage Connections list; Tdv2215KeyCodesTests, Tdv2215PrinterModeSettingTests. What stays open is in BUGS.md B53.) TDV 2215: a Printer Mode setting (Local, Remote, Log) so PRINT sends CSI i / CSI 4 i in Remote mode (Ronny, 20 December 2026).
- [x] (Done 20 December 2026: Tdv4024Keyboard.KeyboardCode with Lock and Caps, Tdv4024KeyboardState held by TDV2215Emulator.Keyboard4024, the G51 row; Tdv4024KeyboardTests. BREAK G54 stays open in BUGS.md B53.) TDV 2215: apply what the 4024 keyboard ROM (961292 2, 8048; checked byte by byte 20 December 2026) settles: G53 with Shift = F8h MODE (ROM 527h), and the layout file's line 103 "G53 --- 93" is really G51 (ROM 52Fh = 93h, flags 42Fh = 34h); Ctrl+Shift sends the Ctrl code (Ctrl tested first); Lock latches like a held Shift until Shift is pressed, and keys flagged "Shift but not Caps/Lock" send nothing under Lock or Caps alone. BREAK stays open: the ROM has two paths (key table FE/F9/F4, or the special line: F9 with Shift held, FE on release) and which one the key is wired to needs the 4024 schematic (sintran.com) or a real keyboard. The FUNK button stays off the 2215 row (Ronny).

## TDV 2215 keyboard: the 4024 is unwired (Ronny, 21 December 2026)

The 4024 assignment had no photo or manual behind it; photos in the Tandberg hardware folder show the TDV 2215 keyboard has the 4580 shape. PC keys, the on-screen keyboard, the special keys bar and SENDKEY of a 2215 use the TDV 2200 (4580) path again; PC Escape sends 1B. See BUGS.md B53.

- [ ] TDV 2215 keyboard: which keyboard (item no.) and legends; source needed - photos show the 4580 shape
- [ ] PRINT on a 2215: the Printer Mode setting is kept but no key reaches it now (G52 sends the 2200's ESC [ 4 4 _); decide once the keyboard question above is settled (BUGS.md B53)

## Phase X - follow-ups found 14 December 2026 - ALL DONE 20 December 2026

Done that day, for the record: ESC A to ESC L draw every U63 picture in RetroTerm (ee8a9c6d, 768-code render test) and
in RetroCore (test ff8aa2a02, pushed); 7Fh inside a drawing is a coordinate again (9092add3, reported by the
notis-debug session); the TDV 1200 product sheet is in docs\spec\TDV1200; src\publish\RetroTerm.exe rebuilt.

- [x] X1. (Done: notis-debug replayed the 2713 recorded host bytes of BG-EX04, 12 of them 7Fh, into RetroTerm built from e24f4b61 and again from ba090fb9; the picture matches RetroCore's notis-bg-b04-ex04.png point for point, no stray line. Live NOTIS-BG on a real ND not tried, the machine was off.) notis-debug session to confirm NOTIS-BG chart BG-EX04 draws right in the rebuilt src\publish\RetroTerm.exe (no stray line off the top).
- [x] X2. (Done 18 December 2026: measured through both firmwares in RetroCore, 6aa034301, pushed, FFh draws exactly as 7Fh; RetroTerm follows.) FFh inside a drawing: RetroTerm still drops it (only 7Fh goes to the drawing decoder). Measure what the real firmware does (RetroCore TDV 2200 + TD720 replay), then follow it.
- [x] X3. (Done 18 December 2026: read in the listing, US 26FA sets the host-byte handler to 97A9, which sends every byte to the board AND 7Fh until CAN, so no attribute mark while the board has the line; RetroTerm test was red, row 747 instead of 715, now green.) Attribute mode: a high byte whose 7-bit value is 20h-7Eh becomes an attribute mark before the drawing decoder is asked (notis-debug, by reading only). Check it against the firmware and with a test.
- [x] X4. ndterm C library (RetroTermWeb, WSL ~/repos/RetroTermWeb, owned by its own session): ESC A to ESC L store the set (tdv_page) but nothing draws it, so the plain character shows. Answer written 18 December 2026 to docs\spec\TDV1200\ROM\answer-for-ndterm-esc-a-to-l.md (29fe7e88) for Ronny to paste into the WSL session; RetroTerm's Tdv2200GraphicSetsRenderTests is the reference. Also ask whether it has the same 7Fh drop.
- [x] X5. (Done 18 December 2026, RetroCore fd97a7895, pushed.) RetroCore TdvDisplay.cs: the comments at lines 272 and 535 and the 9 S block still call the ESC A-L picture rule a GUESS; it is proven (ff8aa2a02). Update the comments (RetroCore: tell its other sessions first).
- [x] X6. (Done 18 December 2026: real firmware behaviour, not a RetroCore fault. With End of Line Wrap off, the factory set-up, U32 94E3/94E7 leave the cursor on the last column and every further character overwrites it; the first test run sent 768 characters with no CR LF, and the last, ESC L 5Fh, is stored as FFh. Measured by Tdv2200RightMarginTests, RetroCore 93a1f08f9, pushed.) RetroCore TDV 2200: with ESC B the 64th character on an 80-column row (column 79) was stored as FFh, not as the picture code (seen in the first run of Tdv2200GraphicSetsTests). Find whether the real firmware does that or RetroCore is wrong.

### How to fix the Phase X items (plan, 18 December 2026)

Order: X3 and X4 first (they need nothing), then X2 and X6 (RetroCore replays, no machine), X5 with X6
(same RetroCore files, one heads-up to its sessions), X1 last (waits on notis-debug).

1. X1, NOTIS-BG check: send the notis-debug session the published exe's date (14 December 11:57) and ask for
   a run of chart BG-EX04 against RetroCore's correct picture (screenshots\notis-bg\notis-bg-b04-ex04.png).
   Done when they report it matches; if not, their recording becomes a RetroTerm replay test.
2. X2, FFh in a drawing: in RetroCore, replay the bytes US, ESC " 5;1h, GS, 21 FF 23 44 twice through the real
   firmware (Tdv2200SpecRig + TD720) and read where the dot lands. Write the answer as a RetroCore test, then
   a RetroTerm test that fails first, then follow the firmware in TDVInputProcessor (offer FFh to the drawing
   decoder, or keep dropping it). The firmware read decides; nothing is written before.
3. X3, attribute mode: read U93 2320-2367 and 25F2 in Ghidra (TDV2200-9S-main): is graph mode checked before a
   high byte becomes an attribute mark? Then replay in RetroCore with attribute mode on and a drawing open.
   RetroTerm test first, then the order in TDVInputProcessor follows what was read.
4. X4, ndterm: Ronny pastes the line pointing at docs\spec\TDV1200\ROM\answer-for-ndterm-esc-a-to-l.md into
   the WSL ndterm session. That session builds the drawing and its own 7Fh check. Done here when it is pasted.
5. X5, RetroCore comments: tell RetroCore's sessions, then change the GUESS comments in
   Nuget/RetroCore.Machines.TdvFamily/src/TdvDisplay.cs (lines 272, 535, the 9 S block) to the proven rule,
   citing the User's Guide figure 10.1 and Tdv2200GraphicSetsTests. Comments only, build and that test.
6. X6, column 79 FFh: in RetroCore, put 64 ESC B characters on one row so the last lands in column 79, and read
   the character and attribute RAM after each byte. Then read in Ghidra what the firmware does at the right
   margin (wrap, auto-newline, the column-79 write). If the firmware writes FFh there, it is real and the test
   says so; if not, find the RetroCore fault, test first. Nothing is guessed: until read, it stays unknown.


## Priority order (1 December 2026)

The phases below are the order of work. Each line is one item; the detail for most of them is in
the sections further down. Phases are ordered by what it costs to be wrong divided by what it
costs to find out, and by who or what each one needs.


### Phase R - reverse engineer the terminal firmwares in Ghidra (9 December 2026; Ronny: both, TDV 1200 first)
#### R-A. TDV 1200 first (ROMs `TDV-1200\ROM-Files\tingo\`, U5 and U15, version 01.0, part 967200)
Ghidra on port 8090, program `/TDV1200-main`, language `x86:LE:16:Real Mode` (decodes the 80186
extras, ENTER checked at C000:000E). Memory map settled 9 December 2026: lcs 00000-3FFFF, mcs
40000-7FFFF, u15 C0000-CFFFF, u15_high E0000-EFFFF (U15's second half; all 36 far-call targets
are function starts), u5 F0000-FFFFF; 713 functions, all FUN_. Findings go into
`TDV-1200\ROM-Files\README-Ghidra.md` (outside git), bookmarks in category `tdv1200`.
Ronny 9 December 2026: run on without asking, report the FUN_ count after each pass; names,
comments and bookmarks may be written into `/TDV1200-main`.

Phases in order. A loop can do all of A1-A8 alone (no machine, no Ronny); things that need his
clicks or a look at the real board are asked together at the end.
- [x] A3. (Closed 22 December 2026, Ronny: it changes nothing RetroTerm does; what was found stays in the firmware documents.) Processor part number (80186 or 80188) and U33: both under heatsinks in every photo; the
  other chips are listed in the README beside the ROMs (9 December 2026). Needs a photo without
  heatsinks (needs Ronny)
- [x] A4c. (Closed 22 December 2026, Ronny: it changes nothing RetroTerm does; what was found stays in the firmware documents.) Ports 0280/0300 drive an Intel 82586 (memory layout checked against its 1983 manual, see README-Ghidra.md); still to settle: which chip on the board it is (hidden under the heat sink or the clip, needs a look at the real board) and what the four 6-bit registers at 0180-0183 control

#### R-B. TDV 2200/9 S, after the TDV 1200
Rules: the retro-rom-reverse-engineering skill (method) and ghidra-re (driving Ghidra). Every name from symbols or from code that was read, never a
guess; no home-made disassembler; findings written down the same day. Ghidra on port 8090. Two
programs are open there: `TDV2200-9S-main` (imported 9 December 2026: ROMs read-only, RAM blocks
added, 270 functions, 269 unnamed) and `TDV2200-terminal` (older import, ROMs still writable, no RAM
blocks, 409 functions of which 303 carry names nobody has checked). Each step costs hours; none
needs a machine.
- [x] R-END: TDV 1200 emulator report brought up to date 13 December 2026 (82586 network chip at 0280/0300, feature
  table split into what the ROM does and what manual ND-12054-1 says). Left: what needs the board (A3, A4c: which chip
  is the 82586 and the 0180 device, the video board). 80186 or 80188 is not needed (Ronny, 13 December 2026: no cycle-exact timing).
- [x] R1. Names from `TDV2200-terminal` carried into `TDV2200-9S-main` on 10 December 2026: every one of its 303 names that
  sat on an unnamed routine was checked against the code; names the code did not support were replaced by what the code
  does (old name kept in the comment). Port 11 = keyboard and the XON/XOFF hold/resume pair were validated on the way.
  Old program kept (Ronny, 13 December 2026: keep both; TDV2200-9S-main is the reference). Nothing left.
- [x] R3. (Done 20 December 2026: the 128 key strings decoded from the ROM, table in TDV2200-9S-FIRMWARE-FINDINGS.md.) Data and code mostly separated (10 December 2026): undecoded bytes down from 10374 to about 3000, tables
  marked with their readers (baud divisors, keyboard nationality 2BA5-34A4, national characters, jump tables 29A8 and
  9729, version banner 2420). 12 December 2026: word_table_3d47 and table_3e55 were two pieces of one table,
  key_code_string_pointers at 3D09 (128 words, one per keyboard code AND 7Fh, read at 3CF7) and its strings from 3E0B.
  9D94 is part of the printer character table 9A16-9E15 (read by 99F2 with a computed address, 13 December 2026).
  Left: what each key string holds.
- [x] R4. (Closed 22 December 2026, Ronny: it changes nothing RetroTerm does; what was found stays in the firmware documents.) Ports listed 10 December 2026 (159 IN/OUT, 28 ports) and tied to chips from RetroCore's TDV machine, with
  the firmware evidence that agrees; map in the plate at 0000; every IN/OUT carries the register name and latch bit names (PortComments.java). Left: check the RetroCore bit names against the 2200 schematic when one is available.
- [x] R5. RAM variables named: done 13 December 2026 (two agents): every work-RAM address the code names directly has a
  plate comment, about 210 in all, most with a name. Left, meaning not known: 580A, 581C, 5823, 594D, 5951, 5952, 5DF9,
  5E08, 5E0A; and RAM reached only through computed pointers, which a reference search cannot find.
- [x] R6. Every routine in TDV2200-9S-main named (11 December 2026): no FUN_ left; 12 false functions made at
  internal jump targets removed (FalseFunctions.java finds them). Names say only what was read; many comments
  still end "rest not read". Left: nothing for the names - the reading goes on in R7.
- [x] R-A-SEQ. (Closed 22 December 2026, Ronny: it changes nothing RetroTerm does; what was found stays in the firmware documents.) (20 December 2026: `<6`, `<7`, `<8` read as far as the code shows, in the sequences document; left: the text of message 0674h, what RAM 7399 controls, which keys reach e000:70E0 and 6405, and what CSI w levels 0, 1 and 4 show (they load key table 9 or 10 into 73B4 and step state 5440; what those mean on screen is not traced).) TDV 1200 sequences: written and compared with ND-12054-1 in
  docs/spec/TDV1200/ROM/TDV1200-FIRMWARE-SEQUENCES.md. Only details inside called routines are left (what
  the `<6`/`<7`/`<8` stores change on screen, CSI w levels 0, 1 and 4); low value, do with R-END.
- [x] R7. A comment on every routine in TDV2200-9S-main: done 13 December 2026 (four agents by address range, every
  routine read; six wrong comments corrected). ESC A to ESC L settled the same day: ROM picture = bank x 100h + quarter +
  (character - 20h), proven by the User's Guide figure 10.1 (scan page 32-33, on the NAS) against the U63 dots, and
  RetroTerm already does it (WriteGraphicPageCharacter). Open hardware questions found on the way (TRAP wiring, tick
  rate, which timer counter clocks which line, 5E0B, 5EF8) are in TDV2200-9S-FIRMWARE-FINDINGS.md.
- [x] R8. (Closed 20 December 2026: every printable run of 6+ bytes in U93 and U32 checked against the listing; all are the set-up texts, the 2420 banner, the 9FCA/9FDB texts or tables and code bytes, all defined or commented.) Strings named and commented. Set-up menu done 11 December 2026: word table 920B decoded, all 41
  menu items tied to their set-up byte (5F00 + item byte) with every choice, table in the findings document;
  printer Format 5F2D -> 5F08 / 5F0A (9E16) read. Other texts listed and labelled in Ghidra too
  (ERROR NO., PUSH-KEY MENU, set-up help lines, EAROM error). Left: nothing known; close after a last check.
- [x] R9. (Done: the findings document is kept up to date - key strings added 20 December 2026; the listing PDF exists, E:-side ROM folder.) Findings written into a document beside the ROMs
  Started 11 December 2026: docs/spec/TDV1200/ROM/TDV2200-9S-FIRMWARE-FINDINGS.md (now with the set-up menu table) (control characters, ESC/DCS/CSI
  sequences, set-up numbers, attributes, lamps), each line marked VALIDATED / Read / GUESS; updated with every new finding.
  (ROM-Files folder, `TDV-2200S Base Unit TDV-2200-9S`, outside git), then the PDF of the listing
- [ ] R10. The graphics board's Z80 firmware (U61 at 0000, U53 at 2000) imported as its own program
  and taken through R2-R9 the same way (needed for T6 and T8)
  State checked 11 December 2026: program /TDV2200-graphics exists (Z80, 185 functions, all named), 64 have a
  comment, 121 have none, 7 say part is not read or a GUESS. Ronny, 11 December 2026: do not write the missing
  comments (low value). Left: only what T6 needs (port 00 bit 5), and that needs the schematic.

#### R-C. Host command lists for three firmwares (request written by another session, 9 December 2026)
The request is the file `ghidra-prompt.md` in the Tandberg hardware folder, outside git. It asks for the control sequences
each terminal acts on, proven from the code, written to `docs/spec/TDV1200/ROM/ghidra-command-lists.md`.
It names port 8089; the Ghidra in use here is 8090. Read only: no ROM file is changed. The
2200/9 S findings listed in that file came from a plain disassembler: each is checked in Ghidra
before it is used.
- [x] C1. (Closed 22 December 2026, Ronny: it changes nothing RetroTerm does; what was found stays in the firmware documents.) TDV 1200: written in ghidra-command-lists.md (control codes, ESC, CSI, answers, device strings, settings, rectangle commands absent); left: 80186 or 80188 (needs the chip seen, with A3) and (20 December 2026: all 75 set-up items now listed with text, byte, values; about 55 effects read) the effects of 4708, 4712, 4732, 4736-473C (no code reads them) and the partly read ones listed in the sectionords
- [x] C3. (Done 20 December 2026: command list in ghidra-command-lists.md; the open points are marked NOT KNOWN there.) TDV 2215: new Ghidra program (8085; U31 at 0000, U32 at 2000, U33 at 4000, folder
  `TDV-2200 Base Unit TDV-2215`), the same lists. Blocked: this Ghidra server has no import tool
- [x] C4. (2215 column filled 20 December 2026.) The grid is written for the 1200 and the 2200/9 S; the 2215 column waits for C3

Phase T items are read from the firmware as R reaches them: T1 to T17 each name the routine they
need, so a T item can be done as soon as its routine is understood.

### Phase T - TDV 2200 (no machine; Ghidra on the NOTIS project, ROMs U93/U63; detail in docs\BUGS.md)
B61: 77 of 654 recorded host tests still differ from the real terminal (12 December 2026; was 146). Fixed
and pushed the same day: wrap and FF roll, DLE/EOT/EM, high bytes, attribute marks, SGR, ESC A-L graphic
pages, ESC O, the privacy message with CLEAR (Ctrl+F4, code FBh), CSI L/M cursor. Every left case and its
reason is in docs\BUGS.md B61. What is left, by what it waits for:
- [ ] T17. HT, CSI Z and the tab cases (17): the original factory tab rack; neither the User's Guide nor TDV 397262
  gives it. Needs the ER3400's erased state or a real terminal's tab rack menu
- [ ] T2/T3/T1/T12. FS, GS, RS, US and the roll cases that move up with FS (16): the ROM keeps the line on the main
  board until US, which would break the NOTIS-BG chart stream; needs the graphics board wiring (does the board see
  the host line directly?)
- ND 246 against 4580: not to be pursued (Ronny, 13 December 2026). The keyboard documents stay separate as they are.
- Kept on purpose, stay red (Ronny, 12 December 2026, never ask again): the extra CSI functions, ESC # 3/4/8 (double
  height, fill pattern), ESC [ a, ESC ], ESC n, ESC o; ESC # 6 differs only in how the row is stored
Other bugs:
- [ ] T19. B66: printer has no printer font (model unknown); every ESC command except K, A and [ is skipped
- [ ] T8. B65: graphics text mark does not blink; the board's tick rate is unknown (blink is 20 ticks). Needs the schematic or a measurement
  (11 December 2026: the board ROM picks one of three screen timings from how many processor cycles one tick lasts (B65). Ronny chose 50 Hz meanwhile, built
  the same day, so the mark now blinks; the board's crystal frequency is still needed for the real rate)
Open questions:
- [ ] T6. Graphics ESC "7;0h / ESC "7;1h set and clear bit 5 of port 00; what the bit does is unknown. Needs the schematic or a measurement
- [ ] T9. Key caps (9 December 2026): the key left of Z is fixed (< plain, > shifted, as the photo, the ROM layout file and the measured codes agree). Open: the on-screen keyboard shows the NOTIS caps that the keyboard ROM's layout file names (ESC, P1-P8, MERK, FELT, AVSN, SETN, ORD, LOKAL, ANGRE, JUST ...); the photographed keyboard (imgur QcDRz58, ntKoTRD, tLIfMRS) has a different, standard cap set (DEL, P1-P8 with P9-P16 shifted, DEL LINE, INS LINE, DEL CHAR, INS CHAR, CLEAR, LINE, ER LINE, ER PAGE, PRINT, MODE, ESC, BREAK, CSI, SP, lamps L1-L4 without EXP/APP/BSY/MSG). Ronny, 9 December 2026: there were several different TDV 2200 keyboards, not one; the NOTIS one was probably unique, so RetroTerm may need one implementation and one on-screen keyboard per real keyboard. Needed first, per keyboard: photos of every cap and its ROM or measured codes (only the NOTIS 4580, ROM 965313 layout 531300, is measured). Rendered picture: src\tests\RetroTerm.Tests\Avalonia\images\rendered\keyboard-tdv2200-no.png

### Phase B - Ronny looks (one short sitting, no machine)
- [x] 7. Run `src\tools\build-release.bat` so the app has the 30 November work
- [ ] 8. Look at the print windows (Open/Print/Cancel, Printed Files) and the sample PDF
- [ ] 9. Look at both IBM keyboards in the running app, the 3270 colours against wc3270, and the two keyboard/symbol comparison pages of 28 November
- [ ] 9a. Check that Alt+Shift+letter opens the ISPF menu and does not switch the Windows keyboard layout
- [ ] 9b. Try the new Automatic Replies window, the Automatic Replies tab in Manage Connections and the All Tabs window

### Phase C - TK5 test container (one sitting, needs the machine; never Ronny's TK5 on 3270)
- [ ] 13. RetroTerm against s3270 screen for screen: the 31 film sequences (the film.psd1 files are on Ronny's PC, not here). The TK5 comparison tests are settled (2 December 2026: 41 of 44 green; the three red are BUGS.md B9, B39, B40)
- [ ] 14. B29: on the 30 November build neither the 120 s hang nor the MCP server stopping was seen (2 December 2026); left open until it is seen again
- [ ] 15. TK5 checks: LISTCAT/LISTDS paging, a second logon, TRANS error messages, the DFT abort reply, RECFM=U, HTTPD/FTPD, other terminal models, Attn
- [ ] 16. Then the Host Files work those answers unblock: data set tree, SPACE, cancel during a transfer, live error tests, job status, cancel and purge, the hidden management session
- [ ] 17. mvsMF writes, cancel and purge, token lifetime; JRP console screen (B11); line printer against Ronny's TK5

### Phase D - RetroIO session (their repository, then a RetroTerm test each)
- [ ] 18. IND$FILE: use the host's record size from the long Open (B5) and keep the buffer to 2048-32639 (B6)
- [ ] 19. Refuse extended orders on terminals without -E (3277, 3179, 3180)

### Phase E - larger features, no machine (builders, days)
- [ ] 20. Before the next release: move from the local package feed to GitHub Packages
- [ ] 22. 3270: a row of PF buttons, block copy and cut, macros, several sessions to one host, the real 3270 grid
- [ ] 24. One keyboard window: move the TDV keyboard onto the shared description, then a VT100/VT220 keyboard (needs a layout source)
- [ ] 25. Move RetroTerm's telnet client and server onto RetroIO's telnet code
- [ ] 26. Second oracle: IBM's tnz library and its test byte streams
- [ ] 27. JavaScript (Jint) as a second script language, only when real programming is needed

- [ ] 27a. ND machines over XMSG (Ronny, 1 December 2026): RetroTerm reaches them by plain telnet to an XMSG-to-telnet bridge (libxmsg `host_tad_telnet` or the XMSGGW board); no XMSG code in RetroTerm. Write down how to connect (host, port, what the bridge shows) and test it once against a bridge. Design study kept for later: `docs\XMSG-TERMINAL-AND-FILE-TRANSFER-DESIGN.md`
- [ ] 27b. XMSG/COSMOS file transfer belongs in RetroCommander, not RetroTerm (Ronny, 1 December 2026). RetroCommander already opens a COSMOS server in a file panel through *FA-SERVER (list, read, write, delete; proved against D100 HDLC line 2), so that half works there; RetroCommander has no Kermit or IBM transfer (those are RetroTerm's). Ronny decides what more, and when

### Phase F - other machines and hosts (when they exist)
- [ ] 28. VM/370 test host, then its logon screen test and the four CMS transfer checks
- [ ] 29. A TN3270E host for the printer: a real job, printer not ready, Component Disconnected, PLU name
- [ ] 30. moshix's host as a second test host; 3287 against pr3287 byte by byte
- [ ] 31. D100 sitting: OPCOM hardware tests, M4.x TDV keys, s3-config graphics, M6.5, the 17 by-hand cases
- [ ] 32. Gateway pcap and UDP multicast; Linux save picker; TDV 2200 ROM banks 3-7 and 2215 bare SI (B32)

### Phase G - cannot be settled yet (no source; see Phase 4 and the 3270 sections below)
- [ ] 33. 3270 spec gaps: split-screen print, UNBIND reply mode, query-reply gaps, partitions, the acknowledgment rule, screens over 16 383 cells, skip suppression, model 5 symbols, 3179/3180, PS keys, ISPF box lines, 3191 ROM leftovers, line-25 symbols, SCS leftovers, RFC 1143, the spec files' open questions
- [ ] 34. ReGIS and TDV items of Phase 4, VT52, and the other Phase 4 items

## Line-25 blink on 3270 tabs (Ronny, 29 November 2026)

- [ ] RetroTerm against s3270, screen for screen (Ronny's idea, 29 November 2026): play the 31 TK5 film key sequences from the video session (`film.psd1` files beside its `record.ps1`, on Ronny's PC, outside this repository; format: `type`, `key`, `waitfor`, `waitlong`, `enteruntil`, `cursorto`, `pause`, plus an `Expect` regex per beat) through RetroTerm and through s3270, and diff the screen text after every step. Covers Clear then typing (needs WAITUNLOCK now), an 8.5 MB IND$FILE binary upload, ISPF/RFE editing and KICKS forms. Against the TK5 test container, never Ronny's TK5 (needs a machine)
- [ ] The retroterm MCP refused connections from about 15:50 on 29 November 2026 while the published RetroTerm.exe was running (reported by the video session); find why the MCP server stopped listening, likely the same cause as B29 (needs a machine)
- [ ] BUGS.md B29, the part still open: the 120 s terminal_send and the closed MCP connection. SEND on a locked 3270 keyboard now fails at once in words (fixed 29 November 2026); what held the MCP call is not known. Needs the steps (SENDKEY IBM.CLEAR on the ISPF menu, then SEND) on the published app against the TK5 test container with the MCP log open (needs a machine)

## TDV emulation faults (Ronny, 4 December 2026: fix all, tests first, every behaviour from a manual)

Done so far: CSI > list, 2215 2115-mode text, VEM mode 7, 2215 SGR gated by GRM, NDSSKL and SEE, mode 61 (2215 only), PM privacy message (docs\TDV-EMULATION-CHANGES.md 1 to 9); the rectangle finals in one place; the SINTRAN start/end texts replayed in the TestServer (SintranTerminalTextsTests); the 1200 status line written up as BUGS.md B52.

- [ ] Clean-up asked for 4 December 2026: one declared mode table per family (number, name, models, manual section, handler) instead of the long switches in TDVEmulatorBase.HandleNDPrivateSequence; shared model code into TDVEmulatorBase; each step its own commit with the suite green
- [ ] Answers needed from Ronny: BUGS.md B45, B47, B48, B49, B50, B51, B52, B53
- [x] (Done 20 December 2026, Ronny chose: obey only each model's documentation; the 2200 from its firmware table 91BA.) Mode table: every row except 61 is still obeyed by all three models although its manual lists fewer; decide per row, from the manuals
- [ ] The rest of what the CLEAR key does on the TDV 2215 and 2200 (the ERROR indicator, the printer routines, the lamps under the CLL switch; BUGS.md B53). The key itself is done: G13 on the 2215 (4024 keyboard, 20 December 2026), Ctrl+F4 on the 2200.

## Settings folders (after the TDV work)

- [ ] Move settings, connections, scripts, key bindings, colour schemes, fonts and SSH known hosts to Documents\RetroTerm, logs and crash.log to the local data folder, through RetroFrame's AppFolders only (package from RetroFrame main 165e3c4; always use the copy result's UsePath, and show Needed and Free on screen when there is not enough space). Load user themes from the themes folder before the first window. Where data lives may still change (Ronny is asking about big data on C:)

## TDV character sets

- [ ] TDV 2200: find how a host selects ROM banks 3 to 7 (accents, raised letters, card suits, APL-like symbols); only banks 0-2 are reachable today. BUGS.md B32 (needs the 2200 firmware disassembly or a real terminal)
- [ ] TDV 2215: does a bare SI end a locking shift (ESC n)? RetroTerm needs ESC SI. BUGS.md B32 (needs a manual or a real terminal)

## From the web3270 comparison (Ronny, 30 November 2026)

- [ ] moshix's host (www.moshix.tech port 2300, LU optional) as a second test host beside TK5, used from RetroTerm and s3270 directly
- [ ] RetroIO item (`RetroIO.Protocols.Tn3270`, owned by the retroio session; bugs B5 and B6 in `docs\WEB3270-FILE-TRANSFER-OPTIONS.md`): (1) `IndFileTransfer.Open` reads only the Open's length and offset 14; for the long form (0x29 bytes) it should also read the host's record size at offsets 30-31, "(LIMIN - 17)" (SS-HCS12-1372-00 p.28, Figures 32 and 34), keep it for the transfer, and fill each upload block in the Get handler (today `room = limit - 1 - UploadHeader` from `_display.FileTransferLimit`) to no more than that size. Today the two agree because the host derives the value from RetroTerm's own LIMIN; it matters when a host lowers it. (2) `Display3270.FileTransferLimit` accepts 1 to 32767; IBM gives 2K to 32K (SS-HCS12-1372-00 p.24) and TK5 lost an upload block at 32767 (IND-FILE-TRANSFER.md Open question 2), so it should refuse below 2048 and above 32639 like RetroTerm's `HostFileTransferSettings.CheckBufferSize` (0, "off", stays allowed). Then RetroTerm takes the new package and adds a test with a long Open carrying a smaller record size

## From the Vista TN3270 comparison (Ronny, 30 November 2026; `docs\VISTA-TN3270-ANALYSIS.md` section 7)

- [ ] VM/370 (VM/CMS) on Hercules as a test host, in a container like the TK5 test container, never Ronny's machines (needs a machine, or Ronny to set it up). Once it exists:
  - [ ] The VM/370 logon screen test (`docs\VISTA-TN3270-ANALYSIS.md` section 2.4, Vista P0846: the logon screen ends with an order that needs an address right before IAC EOR); check the screen is drawn right and say whether RetroTerm's "Buffer address cut short" refusal is what a real 3278 would do
  - [ ] CMS file transfer (IND$FILE on CMS, `docs\spec\IBM3270\IND-FILE-TRANSFER.md` section 2.2). Built 30 November 2026 from the FTTERM manual alone and tested only on constructed screens (`HostFileTransferHostTypeTests`); on the VM/370 host, with a connection set to `transfer_host=cms`, check each of these and fix or record what differs:
    - [ ] The ready screen: is CMS's ready message `R;` (or the long `Ready;`, which RetroTerm refuses today because FTTERM p.4-41 shows only `R;`) the last line with text above the cursor, and where are the cursor and the RUNNING / VM READ status? Record the screen
    - [ ] The command: `IND$FILE PUT fn ft fm (ASCII CRLF`, `IND$FILE GET fn ft fm (ASCII CRLF`, binary with no `(` at all, and `RECFM F LRECL 80`; does VM/370's IND$FILE take each, and is a missing file mode taken as A1?
    - [ ] After the transfer: does CMS write `R;` again after the TRANS message (RetroTerm waits for it and presses no Clear), and is the next transfer accepted without any key?
    - [ ] DFT or CUT: does VM/370's IND$FILE use DFT, as TK5 does (`IND-FILE-TRANSFER.md` section 1.3)? RetroTerm has no CUT
- [ ] Host printing on VT and TDV, what is still open after the 1 December 2026 wiring (MCP-AND-SCRIPTING.md, "A VT or TDV host printing"). Each is described from the manual, not guessed:
  - [ ] A sixel picture (or any printer language) sent in VT printer controller mode prints as nothing: the shared path is text. `PdfPrintSink` can draw sixel but is not on the shared path.
  - [ ] TDV hard copy rules not followed yet (TDV 2215 Functional Specifications 7.4.1): only X'20'-X'7E' go to the printer and semigraphic and invisible characters print as SPACE. Today the screen prints as drawn (national letters and box characters included). The same section says an FF is sent before a hard copy while the PFF switch (4.2.15, default NONE) says no FF; which wins is not clear from the manual.
  - [ ] TDV hard copy handshake (7.4.1, Fig. 7.2): with the Handshake switch at XON/XOFF the terminal sends XOFF at MC and XON when the print is done. Not sent; the switch is not modelled.
  - [ ] TDV 2215 LOG mode is set by SM/RM switch 69 (PM, Printer Mode: LOC/REM, REM, LOG; 7.4.3, 8.7 table) and MC is ignored in LOG mode; switch 69 is not modelled. The 1200's `CSI > 5 i` LOG mode is built.
  - [ ] ND-12054-1 p. 80: on the 1200, MC 0 prints only the work area when the Origin Mode switch is set. Today the whole screen prints.
  - [ ] A print still open when the connection closes (printer controller mode never ended, autoprint still on) is not written; it could be written with the `-incomplete` mark the 3287 jobs use.
  - [ ] The TDV 2200 User's Guide names only the START PRINT and STOP PRINT keys (G52, G51) and Printer Mode switches; no host sequence beyond the 2215's MC is described for it, so the 2200 uses the 2215 rules.
- [ ] The host's WCC Start Print on a PARTITIONED 3270 screen: a real display prints the designated partition's viewport, as wide as the partition and left-justified (GA23-0059-4 p. 8-6 and 8-7). Not built: `Ibm3270Emulator.LocalCopy` says so as a protocol error and prints nothing. An unpartitioned screen prints (built 30 November 2026). Needs a test host that partitions the screen

**What this program is, in one line:** a Windows desktop terminal emulator (C#, Avalonia) that
speaks VT100/VT220/xterm, the DEC VT240/VT340 graphics terminals with Sixel and ReGIS, Tektronix
4010/4014 vectors, and the Norwegian Tandberg TDV1200/2115/2200/2215 used with Norsk Data ND-100
and ND-500 machines. It connects over telnet, SSH and real serial ports, and can be driven by hand
or through its own MCP server.

**Read these before touching anything, in this order:**

1. `CLAUDE.md` in the repo root — the rules, the build and test commands, where things live, how to
   drive a real machine over the `retroterm` MCP tools, and the traps that have each cost real
   time. It loads automatically, but read it rather than skim it: nearly every line is there
   because somebody broke the thing it warns about.
2. This file — what is outstanding, in priority order. The standing instructions about what NOT
   to touch are in Phase 3 (the virtual keyboard and its VK codes) and under "Standing judgement
   calls".

**This is the living plan, and the only one.** It holds outstanding work ONLY. Finished work is not
listed here — it is in the git history, and the evidence is in the M1–M8 documents beside
`docs\manual-tests\INDEX.md`. The order and who-does-what for by-hand work is in
`docs\manual-tests\RUN-SHEET.md`.

**State:** full suite without the Hercules tests, 1 December 2026: 8613 passing, 1 known red (B23), 1 skipped, plus 123 in the Kermit project.
Published `1.10.26.9`. One branch only: `main`, on GitHub under RetroCoreLabs since 28 September
2026.

---

## How this is ordered

**By what it would cost to be wrong, divided by what it costs to find out.** Not by how interesting
the work is, and not by how nearly finished something looks.

Two things earned their place at the top by being cheap to settle and expensive to leave:

- **A tool that lies costs more than a feature that is missing.** The `WireScanner` item was first
  for that reason, and it is now closed: a misleading trace had sent a whole session after a
  keyboard fault that did not exist.
- **A decision Ronny can make in two minutes unblocks work that would otherwise sit for months.**
  The Sixel scroll-and-clear question was the standing example, answered on 9 September and built
  the same day. The rule stands for the next one.

**One rule decides whether an item belongs in a phase at all:** can it be settled? An item nobody
can settle yet is in Phase 4, not at the top pretending to be work.

---

## IBM 3270 — new emulation, started 22 November 2026

Sources are in `docs\spec\IBM3270\` (README there lists each manual and what it is for). The IBM
manuals are the authority; x3270 is an oracle to run and read, never code to copy - any port is a
clean-room rewrite in C#.

### The mainframe workspace design, audited 28 November 2026

Ronny's document `RetroTerm_IBM_Mainframe_Design.pdf` (14 pages, written with ChatGPT, kept
outside the repository) was checked line by line against the source and against outside sources.
The 3270 protocol, the 3270 core and the 3287 printer are nearly all built. Files beyond IND$FILE,
jobs, a service layer and recognising host screens are not.

**Where the document is wrong**, so nobody builds from it as written:
- "@device is Hercules-specific" (p. 10): RFC 1646 defines `IBM-3287-1@LUNAME`; Hercules reads a hex
  device number after the @. TK5's printer is `IBM-3287-1@00C7`, not `@0702`; its displays are
  00C0-00C6, not 0700.
- Hercules has NO TN3270E (SDL-Hyperion console.c). The TN3270E printer features of p. 10 and the
  TN3270E suite of p. 14 cannot be tested on TK5; they need z/OS or a stand-in host.
- Stock TK5 cannot run mvsMF: TK5 has HTTPD 3.3.0, mvsMF needs 4.2.0 (4.5.1 with TK5's old RAKF).
- The model table names model 2 without -E and 3-5 with -E; RFC 2355 allows both for every model.
- "Native / raw custom framing over serial or TCP" (p. 4) names no standard; nothing to build until
  someone names the framing.
- p. 11 "no automatic keyboard input into the visible terminal" contradicts mode A, where IND$FILE
  must type into the session.
- p. 9 route table is right but leaves out create/delete data set, delete member, logout, console.

**Faults found that need fixing whatever is decided:** all eight fixed 28 November 2026. Left open from them: an upload cannot know whether the data set is already there (LISTDS on TK5 not measured, see Phase 3), so the window asks before every upload and HOSTSEND needs overwrite=yes unless APPEND; and a transfer the host has opened still cannot be stopped (see the DFT abort item).

**Phase 2, protocol (small):**
- [ ] Research: does RetroIO's telnet option code follow RFC 1143 (no endless option ping-pong)?

**Phase 3, services:**
- [ ] Profile fields: host type, provider and base URL, credential reference, job filters
- [ ] Secure credential store (Windows credential store), only once a login is ever saved

**Phase 4, files (terminal path, works on stock TK5):**
- [ ] LISTCAT / LISTDS MEMBERS reader with the `***` more-output prompt, tested on recorded TK5 screens
- [ ] Data set tree in Host Files, with DSORG, RECFM, LRECL, BLKSIZE, volume; cached with a time stamp, refreshed only on request; picking fills the full name
- [ ] SPACE and APPEND on upload
- [ ] Cancel after the host has opened the file, once the DFT abort reply is known (research below)
- [ ] Live tests: variable-length binary round trip, permission refused, data set not found
- [ ] B23 binary oracle case (already red, kept red)

**Phase 5, jobs (terminal path):**
- [ ] Job status, return code and SYSOUT through TSO STATUS and OUTPUT, as a feature (today only inside tests)
- [ ] Cancel and purge with confirmation

**Phase 6, printing:**
- Decided and built 30 November 2026 (Ronny): only a job cut short by the CONNECTION closing is marked, on the 3287 and the Hercules line printer; the quiet time is the normal end of a Hercules job and marks nothing. The mark is "-incomplete" in the file name and a last line "*** connection closed, job incomplete ***" in the text and PDF outputs (`PrintJob.MarkIncomplete`). Open: a Hercules printer that closes its socket less than the quiet time after a job's last line gets that job marked even if it was whole; nothing in the stream tells the two apart
- [ ] Print preview

**Phase 7, automation:**
- Built 30 November 2026: `HostScreenRecogniser` names a 3270 screen from its text: logon, password, READY, more output (`***`), ISPF, RFE (with REVEDIT), RPF, blank, unknown. Each rule comes from the recorded TK5 screens (`HostScreenRecogniserTests` replays every recording). On an unknown screen HOSTSEND, HOSTRECEIVE (script and MCP) and the Host Files window stop with `UnknownScreenMessage`; plain SEND still types. A script or MCP client states the screen it expects with `WAITSCREEN READY` (and the other names), Ronny's choice of 30 November 2026. Still open:
  - [ ] Running (a command or job still working), the operator console and a file transfer in progress: no recorded screen shows them, so no rule; record them on TK5 (machine) first
  - [ ] A blank screen after Clear at READY and the blank TSO shows for a moment between two writes look the same in text; tell them apart (both are "blank" today, and blank counts as READY for a transfer, as before)
  - [ ] Job status (Phase 5) is not built yet, so it has no check to stop it; it must call the same check when it is
- [ ] Opt-in hidden management session with a second user ID that never touches the visible one

**Research (no machine needed unless said):**
- [ ] TK5 (machine): how LISTCAT/LISTDS page their output; the TRANS messages for permission refused and data set not found. (Second logon measured 2 December 2026 on the test container: `IKJ56425I LOGON REJECTED, USERID HERC03 IN USE`, and a client that disconnects without LOGOFF leaves the user logged on for at least ten minutes, so the next logon is refused the same way)
- [ ] Which DFT reply aborts a transfer the host has opened (IND-FILE-TRANSFER.md 3.11, 3.13, against a TK5 trace)
- [ ] TK5 (machine): does HTTPD start at boot; what its JES2 spool CGI (`jesdd.html`) returns; whether the bundled FTPD is installed and what it can do
- [ ] Variable-length binary and load modules (RECFM=U) over IND$FILE on TK5
- Answered 30 November 2026 from Avalonia 12.1.3's source (the version RetroTerm uses): with `ShowOverwritePrompt` left unset, Windows asks (Avalonia only clears FOS_OVERWRITEPROMPT when it is false) and Avalonia's own managed picker asks, but the GTK picker on Linux does not (it passes `?? false`). Linux tries the desktop portal picker first, then GTK, then the managed one. RetroTerm left it unset on all five save pickers, so on Linux with GTK a file could be overwritten without a question; all five now set it to true (`SaveFilePickerOverwritePromptTests`).
- [ ] Linux, desktop portal save picker: Avalonia passes it no overwrite option, so whether it asks is up to the portal (GNOME, KDE). Not measured; needs a Linux desktop (machine)
- [ ] IBM's full SCS printer manual (still not held)

**Ronny's decisions, 28 November 2026:**
- Terminal path first (TSO screens: LISTCAT, LISTDS, STATUS, OUTPUT), on stock TK5. Then mvsMF as a
  second route, tested against the `ghcr.io/mvslovers/tk5` Docker container (Docker Desktop is on
  this PC). His TK5 is not changed.
- [ ] mvsMF on the connection, what is left: the tick, address, user ID and Find button are on the Protocol tab of Manage Connections (30 November 2026, `MvsMfDiscovery`: /zosmf/info on ports 8080 and 80, plain HTTP, 2 s each). Nothing uses the setting yet (RetroIO's `RetroIO.Protocols.Zosmf` is not published as a package); CONNECT, CONNSAVE and terminal_open take it as mvsmf, mvsmf_url and mvsmf_user (30 November 2026); z/OSMF on HTTPS is not tried
- The container was measured on 28 November 2026: `docs\spec\IBM3270\MVSMF.md` (HTTPD 4.3.0, mvsMF
  1.3.0, every route tried answers, a wrong password is refused; the differences from z/OSMF the
  client must handle are listed there)
- [ ] Measure mvsMF writes (PUT/POST/DELETE on data sets), cancel/purge, token lifetime
- FTP: not now.
- TN3270E printer features: accepted as tested against fake hosts only, marked "never run against a
  real host". TK5's printer is plain TN3270 at 00C7, driven by JRP; against it the quiet-time job
  split, partial jobs and every output form work.

### Ronny's review of the keyboards and symbols against IBM's pictures, 28 November 2026

Compared beside GA27-2890-4 page 3-5 (Figure 3-2) and the 3270 Plus photos in `docs\spec\IBM3270\Keyboard\`.
From now on every picture question goes to him WITH IBM's own figure beside ours, never alone.

- [ ] Ronny to look at the comparison page of 28 November 2026 (3278 Typewriter, Data Entry and Keypunch keyboards; KB 3270 Plus slant, colours, symbols and lamps; System Operator symbol; the 50 APL characters RetroTerm now draws) and approve or name what is wrong
- [ ] Ronny to look at the photo comparison page of 1 December 2026 (scratchpad `keyboard-compare\index.html`: Wikimedia Commons photos of a real IBM 3278 and a 3270 PC 122-key keyboard beside RetroTerm's keyboards in both colour styles; no openly licensed photo of a 3278 data entry keyboard was found) and say what is wrong. Colour styles are built (Ronny, 1 December 2026): Preferences, Appearance, IBM keyboard colours, and the Colours dropdown on the keyboard window: Colour guide (the default, keys coloured by what they do, with a legend strip) or IBM original
- [ ] Ronny to look at the second comparison page of 28 November 2026 (the scratchpad compare.html: 3278 keys white and charcoal with blue only for the keypunch numbers and the double-speed arrows; KB 3270 Plus PF keys now grey as on the photo, which overrides his earlier "blue is acceptable"; the System Operator symbol from his 9 x 16 pattern; line 25 drawn with IBM's pictures) and approve or name what is wrong
- [ ] Line 25 symbols not shown: the padlock (GA27-2890-4 p. 2-25, Security Key) and NUM, because RetroTerm has neither state; the reminders, programmed-symbol, shift, highlight/colour-select and printer columns stay blank because RetroIO's Display3270 does not track them (StatusLine3270 remarks). Line 25 follows IBM's columns since RetroIO 0.1.0-alpha.5 (Ronny, 29 November 2026)
- [ ] After each fix is approved beside IBM's picture: save our picture as the reference image and add a test that fails when a later change makes it look different
- [ ] Ronny to validate the 3270 keyboard and line-25 pictures again later (line 25 is drawn from the IBM 3191 ROM's own pictures since 29 November 2026, `docs\spec\IBM3270\ROM-3191.md`)

**A. Read and document — no machine, no Ronny**
- [ ] The open questions still left at the end of each spec file (data stream, EBCDIC, TN3270, keyboard, IND$FILE, 3270 PC keys) — the ones a held manual could answer were settled on 24 November 2026; the rest need a TK5 or z/OS trace, or a manual not held (named in each question)
- [ ] 3270 PC keys, what is still open (the keys themselves are written up in `docs\spec\IBM3270\3270-PC-WORKSTATION-KEYS.md` from SC23-0103-2 and 84X0982): (ExSel / Entry Assist settled 30 November 2026 from GA23-0119-1 pp. 2, 17, 19, 30-31: ExSel is a mode key on the display and Entry Assist sends nothing of its own); whether Print in a host window reaches the host; plain/Shift/Alt legends for the keys other than Jump and WS Ctrl (the summary card SX23-0231-02 is image only)
- [ ] ISPF box lines (EBCDIC.md, "The box-drawing characters ISPF uses"): find which code page 310 byte ISPF sends for a GE(ON) dash or bar, and how ISPF sets ZGE (GE supported yes/no) - needs a trace from a real z/OS ISPF, the manuals do not say


**R. RetroIO — owned by the `retroio` session since 22 November 2026** (Ronny: "talk to llm retroio for its tasks and you focus here on retroterm"). Built and committed in RetroIO `657fe47`: `RetroIO.Protocols.Telnet` and `RetroIO.Protocols.Tn3270` with the headless 3278 model 2 milestone. Handed over, still open there:
- [ ] UNBIND, Table C-1 note 13 ("allow all selections"): which reply mode that means is not in the manual, so `Unbind` leaves the mode (BIND reset done 24 November 2026; RetroIO BUGS.md Q "Tn3270 Unbind reply mode", 3270-DATA-STREAM.md section 14); needs a 3274/3174 description or a real controller trace
- [ ] Left open by GA23-0059-4 in the query replies (3270-DATA-STREAM.md 9.4a, 9.9), after B15 was fixed in RetroIO on 24 November 2026: the CB flag on a terminal with no local copy, and whether nested sizes (every RetroTerm model) also need an Alternate Usable Area. GA23-0059-07 (1992), section 6.51.5, was read 30 November 2026: its CB flag and Alternate Usable Area wording is the same as in -4, so both stay open
- [ ] The 3287 printer over TN3270E has only been tested against an in-process host written from RFC 2355 (built 24 November 2026); no real TN3270E host has sent it a job. Run it against one when a host that offers TN3270E is available
- [ ] SCS for the 3287 (`docs\spec\IBM3270\SCS.md`, from IBM's SNA manual GC20-1868-2 Part 2 Chapter 1). What is left: RPT and SW (default "bell", which a printer here cannot do), SSR X'04 50' (no default), SO, SI, SOF and SPD (not in Figure 1-3) are still refused with Command Reject; and which sense a 3287 gives for an unsupported code (neither GC20-1868-2 nor GA23-0061-2 names one)
- [ ] TN3270E printer not ready (Intervention Required, ERR-COND-CLEARED; built 24 November 2026 from RFC 2355 10.4.1 against the in-process host only): no real TN3270E host has refused or resumed a job, or sent a NO-RESPONSE record to a printer that is not ready (kept as a waiting job; the RFC does not say what to do, see Ibm3287PrinterEmulator remarks)
- [ ] Component Disconnected (status X'03'): the connection sends it and ERR-COND-CLEARED after it, but nothing in RetroTerm reports it, because the TN3270E client and the printer are one program (GA23-0061-2 p. 5-66: "cannot be contacted by a device poll"). Open: whether a Windows printer that is not there (Printer output) should be reported this way rather than as Intervention Required; not measured
- [ ] TN3270E display, still open from that work: the PLU name in a BIND is not shown. The layout is now known from IBM (SNA Formats GA27-3136-10 pp. 5-12, 5-13; with no cryptography byte 26 is X'0', byte 27 the name's length 1-17, the name from byte 28, as x3270 reads it), written up in `docs\spec\IBM3270\TN3270-NEGOTIATION.md`; only showing it is left; NVT mode shows plain text only, no ANSI escape sequences
- [ ] 3287 compared byte by byte with pr3287: not possible on this PC yet. The Windows pr3287 and wpr3287 (wc3270 folder) only print to a Windows printer (`-printer`), and every printer here either asks for a file name (Print to PDF, XPS) or is real paper; a pr3287 that writes to a file (the Linux build, or a "Generic / Text Only" printer on a file port) is needed
- [ ] JRP console screen differs from what it should be? (BUGS.md B11): compare RetroTerm and s3270 on the same JRP keys
- [ ] Move the 3287 printer code to RetroIO together with the rest of RetroTerm's 3270 code, in one planned step (Ronny, 23 November 2026: keep it in RetroTerm until then)
- [ ] Hercules line printer (built 29 November 2026, `docs\spec\IBM3270\LINE-PRINTER.md`), still open: run it against Ronny's own TK5 once he has changed a printer line to `sockdev` (only the test container has been measured); a Hercules `CODEPAGE` other than the default (RetroTerm reads code page 437 and has no setting for another); an overprinted pass that falls on ink is lost in the text and PDF files (a PDF could draw both passes); two jobs printed within the quiet time go into one file
- [ ] Move RetroIO's X.25 telnet PAD and switch command line onto the telnet library
- [ ] Publish the packages; RetroTerm takes them as NuGet packages

**B. Build in RetroTerm — no machine, no Ronny** (several items below now sit on the RetroIO model: the parser, the inbound side and local field editing are built in RetroIO; RetroTerm wires them to the screen and keys)
- [ ] On-screen keyboard in TWO layouts (Ronny, 22 November 2026): the original IBM 3278 keyboard and the 3270 PC / KB 3270 Plus 122-key keyboard. Key positions and sizes from "Physical layout -- IBM 3278.svg" (Wikimedia Commons, public domain, by Engicoder: <https://commons.wikimedia.org/wiki/File:Physical_layout_--_IBM_3278.svg>) for the 3278, and the seasip Native drawing (`Keyboard\kb3270_keytops.svg`) for the 3270 PC. The SVG still cannot be downloaded (HTTP 429 three times, the last on 22 November 2026 evening), so the 3278 layout comes from the keyboard figure in GA27-2890-4 (the 3278 Operator's Guide, already in `IBM-manuals\`). Key legends from GA27-2890-4 and KEYBOARD.md. For the 3270 PC layout, also use Ronny's top-down photo of a Key Tronic KB3270 Plus (22 November 2026). It shows two rows of PF keys (PF13-24 above PF1-12), a left block of 10 keys (Help/Clear, ExSel/Finish, PrtSc-Jump/Erase EOF, Print/Copy-Auto, cursor-select/Ctrl), Dup-PA1 / Field Mark-PA2 / PA3 above the cursor cluster, Reset and two Alt keys in the bottom row, and a numeric pad with Esc / Num Lock / ScrLk / Sys Req on top and Enter at the bottom right. Save the photo into `docs\spec\IBM3270\Keyboard\` when the keyboard work starts; it came in as a chat image and is not a file here
- [ ] ONE keyboard window for every terminal (Ronny, 22 November 2026: "use the same window but render a different layout"; chose one shared model). Built so far: the shared description (`RetroTerm.Core\Terminal\Input\Keyboards\`), one drawing control (`DescribedKeyboardView`), the IBM 3278 and KB 3270 Plus keyboards, and the window following the active tab and resizing to fit. Left:
  - [ ] The TDV keyboard moved onto the shared description, with the TDV panel tests kept green; then the old 2,275-line TDV panel is deleted. Until this stage is done the window holds the old TDV panel next to the new control, and every non-3270 tab (VT too) shows the TDV panel. Not started on 24 November 2026 because it would change what TDV users see: the shared description has square caps with three legends and a colour family, and nothing for what the TDV panel draws (round and shaped inner keys, the lamp keys, grid-position overlays, brown keys, push-key tooltips, the key-binding popup, language layouts, mirroring the physical keyboard). The description and `DescribedKeyboardView` must learn those first; then pixel-compare old and new panels
  - [ ] A VT100/VT220 keyboard description, so a VT tab also shows its own keyboard. The key names it must press through exist (`VtNamedKeys`, the SENDKEY VT names); it waits on a source for the layout - no VT100 or LK201 keyboard manual or drawing is held under `docs\spec` (the VT330/340 and VT420 programmer references are held; whether the VT420 one draws its LK401 keyboard well enough is not checked)
  - [ ] A Ronny look at both IBM keyboards in the running app (drawn and clicked headless only so far; `src\tests\RetroTerm.Tests\Avalonia\images\rendered\keyboard-IBM3278.png` and `keyboard-KB3270PLUS.png` are what the test draws)
- [ ] Look at RetroTerm's 3270 colours against wc3270 by eye (the TK5 comparison checks foreground colour per position against s3270 as a 3279 since 23 November 2026: `Scenario09IspfMenuTests`, colour run; how they are DRAWN is not checked)
- [ ] .rts: the "on printer output, run script X" hook from `docs\SCRIPTING-LANGUAGE-OPTIONS.md` (WHILE, string functions, plus/minus, READFIELD and ON-screen triggers were built 1 December 2026)
- [ ] Later, when real programming is needed: add JavaScript (Jint, pure .NET, BSD-2-Clause) as a second script language over the same CommandRegistry. Not REXX (no .NET version; Regina is native LGPL)
- [ ] BEFORE THE NEXT RELEASE: switch RetroTerm from the local folder feed (`src\nuget.config`, `..\..\localfeed`) to GitHub Packages (`https://nuget.pkg.github.com/retrocorelabs/index.json`, `0.1.0-alpha.*`). Needs a read:packages token on this PC (environment variable, never in git) and, in the release workflow, GITHUB_TOKEN with `packages: read` after RetroIO's package settings grant RetroTerm access. Until then a tag build cannot restore the 3270 packages (Ronny, 22 November 2026: stay local for now)
- [ ] Align the 3270 with wc3270 (Ronny, 22 November 2026): run the same steps in RetroTerm and in `s3270.exe` (the window-less wc3270, in the Hercules wc3270 folder) against TK5 and compare screen text and cursor after each step; then the layout, colours and keys against wc3270
- [ ] Move RetroTerm's own telnet client and telnet server onto `RetroIO.Protocols.Telnet`, one at a time, each with its own tests
- [ ] Large 3270 screens, what is left (the setting itself is built, 24 November 2026: `screen_size` on terminal_open, CONNECT, CONNSAVE, shown by CONNSHOW, stored as `Ibm3270ScreenSize`, typed into the Terminal Size box in Manage Connections, held to `Ibm3270Emulator.CheckScreenSize`; the host is told IBM-DYNAMIC):
- [ ] Screens above 16 383 cells: 16-bit addressing now works inside an explicit partition (RetroIO, 24 November 2026, 3270-DATA-STREAM.md 13.3), but implicit partition 0 is always 12/14-bit (p. 4-4, D-1), so the session's own screen size stays at most 16 383 cells; s3270 4.5 refuses such a screen too ("Exceeds protocol limit")
- [ ] Partitions, what RetroIO still lacks (3270-DATA-STREAM.md 13.3, 10):
  - [ ] Modify Partition, what stays refused (vertical case built 24 November 2026, 3270-DATA-STREAM.md 13.3): PROT (needs partition protection), PW/PH other than the cell size (one cell size, VCP 0), CW and WV other than W or 0 (no horizontal windowing), and Modify in implicit partition state (p. 5-34 does not say what it means)
  - [ ] Horizontal scrolling: stays refused. The Alphanumeric Partitions reply has no flag for it (p. 6-19: SCROLL is "vertical scrolling", plus AP and MODIFY), Table B-1 has "horizontal windowing not supported" rejects, and no page read says how a device announces it - so a host cannot learn it is there. Needs a source that names the announcement
  - [ ] Load PS, still open in RetroIO (3270-DATA-STREAM.md section 15): type 8 (vector) refused, no data format in the manual; the operator PS selection keys
  - [ ] Text partitions, protected partitions, presentation-space copy (refused out loud today)
  - [ ] The acknowledgment rule for TN3270 is RetroIO's own reading (every non-read host record acknowledges; no SNA Change Direction to read): check it against a real host or a 3174 trace
- [ ] RetroTerm, 3270 skip suppression (Load PS SKIP, p. 5-21; `Display3270.RowSuppressesSkip(row)`): NOT drawn. RetroTerm's cell has no separate skip: the programmed symbol slot (9 x 16) is scaled to the whole cell, so symbols on two rows already touch, and the manual gives no size for the skip of this display. Drawing rows "closer" would need a skip height nobody has given; needs a source for it (or Ronny's call) before it is built
- [ ] RetroTerm, 3270 programmed symbols (the cell size is the model's since 29 November 2026: 9 x 16 on models 2 and 3, 9 x 12 on model 4, GA33-3056-0 p. 6-1; `Ibm3270Emulator.SymbolMatrixHeight`): the model 5 matrix is in no held manual and stays 9 x 16; `DotDistanceX`/`DotDistanceY` are still x3270's canned 3279-2 numbers (no held manual gives points per millimetre); and the plane form of a set: GA33-3056-0 p. 6-1 gives a 3279 with PS-2 and PS-4 two single-plane sets, then one single-plane and three triple-plane sets, and a 3278 only single-plane sets, while RetroIO reports all six as triple-plane whenever `Display3270.Color` is on (RetroIO's `ProgrammedSymbolStore` has no per-set plane form; a RetroIO change, owned by the retroio session)
- [ ] RetroTerm, 3179-2 and 3180-2: colour (on) and character matrix (9 x 16) are not from any held manual - find a source
- [ ] TK5: log on with IBM-3277-2, IBM-3179-2, IBM-3180-2 and IBM-3279-n-E and see whether TSO answers as it does for a plain 3278-2 (IKT00405I) - needs a machine
- [ ] RetroIO: a display without -E (3277, 3179, 3180) still accepts the extended orders and structured fields from the host; a real one would reject them (RetroIO change, owned by the retroio session)
- [ ] RetroTerm, 3270 PS selection keys and per-dot field colour on a single-plane set: RetroIO has no PS keys yet (section 15); single-plane sets draw in the cell colour, never exercised because the colour screen is always on
- [ ] Virtual keyboard: 3270 layout with ALT key combinations for keys a PC keyboard lacks, the same way the TDV one works
- [ ] Ronny's list, 22 November 2026:
  - [ ] Real 3270 grid: a fixed character grid where each field attribute takes up a blank cell, exactly as the terminal showed it (my reading of "real 3270 grid" — confirm when the screen model is built)
  - [ ] PF keys reachable from the PC keyboard, the on-screen keyboard and a clickable row of PF1-PF24 buttons
  - [ ] Block copy and cut: select a rectangle; copy takes the text, cut also erases it but only in unprotected fields; paste puts it back field by field
  - [ ] Macros: record and replay keys and text, built on RetroTerm's existing script language so MCP and scripts get them too
  - [ ] Several sessions to one host: each tab its own TN3270 connection, with an optional LU name per connection (RFC 1646 / RFC 2355) so each tab can get a set terminal
- [ ] From ZOC (commercial terminal, emtec.com/zoc/features.html; chosen by Ronny 22 November 2026; automatic replies, typing to all tabs and the tab pictures were built 1 December 2026):
  - [ ] LOW PRIORITY: Telnet over TLS (no TLS code exists in RetroTerm or RetroIO today); for client and server, so the emulators can offer TLS too. Build implicit TLS first: TLS starts straight after the TCP connect, then all telnet negotiation runs inside it, on a configurable port with 992 (IANA "telnets") as the secure default, and the server certificate is checked. The telnet reader and encoder already work on bytes and own no socket, so TLS is a wrapper around the stream. Telnet START-TLS (a plain-text start, then a switch to TLS, from an IETF draft that expired) comes only when a host needs it. Sources from Ronny, 22 November 2026: Boston University and UCLA require TN3270 over TLS on port 992; IBM z/OS supports both forms. The IBM page was not fetched here
- [ ] **Every 3270 feature reachable over MCP** (Ronny, 22 November 2026), declared on the command metadata so the script DSL gets the same thing (CLAUDE.md, "One behaviour, one place"; `CommandSurfaceEquivalenceTests` checks it):
  - [ ] A CONNECT by stored name of a printer connection in a tab that is already open keeps the tab and does not rebuild its printer, so the 3287 printer settings do not reach it. The headless session host and the desktop tab now both go through `ConnectionPrintSettings.Apply` (1 December 2026); CONNECT needs to call it too, or hand the connection back to the tab
- [ ] Second oracle: drive IBM's Python tnz library the same way, and mine its `test\` folder for known-good byte streams

**C. Needs a machine**
- [ ] Log in to the Hercules host from RetroTerm once TN3270 works. The host is MVS 3.8J Turnkey 5 (TK5), on port 3270, which answers IAC DO TERMINAL-TYPE (`FF FD 18`), checked 22 November 2026. Logins are in the Hercules folder's README (ordinary user HERC03); never copy the passwords into this repo. The login steps make a good first end-to-end test: type the user id at `Logon ===>` and press Enter, then type the password at `ENTER CURRENT PASSWORD` and press Enter. The typed password does not show; the field is presumably marked non-display (attribute bits 4-5 = `11`) — not yet checked in a recorded session. If so, it is a ready-made test for that attribute
- [ ] On TK5 (models 3-5 DO get the bigger screen: ISPF runs on 80x32, 80x43 and 132x27, measured 23 November 2026 by `Tk5ModelSizeTests`): what Attn does (TSO answers Attn then Enter with a bar and READY; RetroTerm and s3270 differ after it, BUGS.md B9); why the `@device` connections showed only the Hercules screen within 3 s

**Done 22 November 2026:** the five spec files in `docs\spec\IBM3270\` (data stream, EBCDIC, TN3270, keyboard, IND$FILE) and the IBM manuals behind them. Facts found that steer the build: TK5 offers plain TN3270 only, never TN3270E; TK5 sends colour even to a no-colour terminal type; TK5's IND$FILE runs in DFT mode; Lucida Console has the box characters of code page 310 but 64 of its APL symbols are missing.

**Decided by Ronny, 22 November 2026:**
- Alt+letter gives the 3270 key printed on the front of the key, as on IBM's 3278 keyboard — NOT tnz's ISPF menu shortcut
- Page Up / Page Down send PF7 / PF8
- Double-click moves the 3270 cursor there and sends Enter (word select is by dragging in a 3270 tab)
- A new 3270 connection uses code page 037 (US) until the user picks another
- Keys that never reach the host (Help, WS Ctrl, Jump / Change Screen, Copy, Print, Zoom, Finish, Auto, ExSel, Pause) get a starting RetroTerm job, can be reassigned in a settings window like the PUSH keys, and show what they do in a tooltip. Align the starting jobs with what IBM's 3270 PC did, "a better experience than the old" (the 3270 PC ran 4 host sessions, 1 DOS session and 2 notepads in windows — Wikipedia, IBM 3270 PC). Keys whose 3270 meaning reaches the host (Attn, SysRq, CrSel, ErInp) send the right code
- Help menu: "Help for this terminal" opens the docs site page for the current tab's terminal type, plus a "Terminal guides" submenu listing every terminal type (pages that do not exist yet shown greyed)
- Our OWN font holding every character the 3270 needs (code pages, code page 310 APL, box pieces), not Lucida Console plus fallbacks — "maybe even from an original IBM ROM file"

- **Where the code lives** (22 November 2026, from a proposal Ronny got from ChatGPT, checked against both repos): the 3270 data stream, the 3270 screen model (buffer, fields, cursor, keyboard lock, building the reply on Enter/PF/PA — usable with no network and no window) and later the 3287 printer model go in **RetroIO**, so a future System/360/370 emulator can drive the same model as its console. RetroTerm keeps drawing, tabs, PC-key-to-3270-key mapping and where printouts go. RetroTerm takes RetroIO as NuGet packages, the way RetroCommander, RetroServer and RetroX25 already do (RetroTerm uses none today)
- **One Telnet in RetroIO** used by everything: today telnet is written four times (RetroTerm `TelnetConnection`, RetroTerm `TelnetServer`/`TelnetCodec`/`TelnetNegotiator`/`TelnetSession`, RetroIO X.25 `TelnetPadServer`, RetroIO X.25 switch `TelnetCliServer`). Build it with TN3270's needs and TLS (client and server) designed in; move the four users onto it one at a time, each with its own tests

**Settled without asking, because the rule is to do what the hardware did** (KEYBOARD.md section 9): a typing error locks the keyboard (IBM), keys pressed while locked are refused (IBM), Backspace erases left (wc3270; overruled by Ronny on 23 November 2026, the one place RetroTerm follows wc3270 rather than IBM), insert room is "one less than the blanks left in the field" (IBM), numeric-only checking follows the 3274 manual figure 6-2.

- [ ] 3270 font from the IBM 3191 ROM (done 29 November 2026, `docs\spec\IBM3270\ROM-3191.md`), what is left: the 9th column is drawn as a copy of stored dot 8 on the LEFT, read from the boxes, not from a document; confirm against a photograph of a real 3191 screen
- [ ] 3191 ROM: the 11 code page 037 characters the ROM lacks (® © ¼ ¾ × ¹ ² ³ ÷ and the two blanks) are drawn from the system font
- [ ] 3191 ROM: a 3278 model 4 has a 9 x 12 cell, the ROM's glyphs are 16 rows; every model is drawn 9 x 16 today. Find what a 3191 does for model 4
- [ ] 3191 ROM: character set 1 (base) and set 2 (Katakana) are not used; only set 3 (international). Decide whether a code page should pick the set


---

## Screen recording — why the film is an animated PNG and not MP4 (23 November 2026)

RECORDSTART / RECORDSTOP are built; nothing is left open here. Kept only because the plan item
asked for MP4 and the reason it is not MP4 has to be written down. MP4 needs a video encoder
(H.264 or similar), and .NET has none: the choices are shipping ffmpeg (a native program per
platform; its builds with an H.264 encoder are GPL) or a different operating system encoder on
each of Windows, macOS and Linux. An animated PNG (APNG) needs nothing beyond .NET itself - deflate
plus two small checksums - is lossless so terminal text stays sharp, stores each frame's own
duration, and plays in Chrome, Edge, Firefox and Safari. GIF was rejected because 256 colours per
frame means changing the picture. If MP4 is ever wanted, it is a conversion of the APNG with
ffmpeg outside RetroTerm, not a change to the recorder.

## Gateway Ethernet — code lands, the UI needs a real look

The gateway now carries the emulated machine's Ethernet (frame types `0x30`/`0x31`/`0x32`),
alongside the terminals and disks it already carried. Clean-room from RetroCore's
`Emulated.HW\Common\Network` as the specification; no shared code, no project reference.

It is configured in the APPLICATION preferences — Preferences → Gateway — not in the
per-connection dialog, because which adapter or segment this machine shares is a property of
the installation and not of any one saved host. That tab also carries the enable/disable for the
WebSocket gateway itself and its listen port, so the whole gateway is set up in one place.

Mappings: not mapped, a real host adapter (pcap), join a segment (TCP/RETH), host a segment
(TCP/RETH hub), or a multicast group (UDP). The spec grammar matches RetroCore's, so a spec is
portable between the two products.

Interop is proven, not assumed: RetroTerm's `RethTcpBackend` dialled a running nd100x
`gateway.js` ethernet segment, its handshake was accepted, and the 60-byte frame it sent arrived
byte-for-byte at an independent RETH client — `ffffffffffff 025254000001 88b5`.

- [ ] **pcap has never been run.** SharpPcap 6.3.1 is referenced and the code compiles, but no
      frame has crossed a real adapter: it needs npcap and admin rights on Windows, neither of
      which is available from WSL. First run is Ronny's.
- [ ] **UDP multicast has never been run.** Same reason — needs two hosts, or two instances, on
      one LAN.
- [ ] **HDLC (`0x10`-`0x12`) is still not implemented** in this gateway. Out of scope for the
      Ethernet work; noted so it is not mistaken for finished.

## Phase 2 — Needs Ronny, no machine. Short sittings

**Cost: about 20 minutes of looking. Needs: him.**

**The headless font-manager failures are FIXED, 10 September 2026.** Kept for the lesson.

Roughly one full run in three lost the WHOLE headless UI collection at once - 268 to 340 tests -
on one exception:

```
KeyNotFoundException: The given key 'fonts:SystemFonts' was not present in the dictionary
  at Avalonia.Media.FontManager.TryGetGlyphTypeface(...)
```

**The cause was two test classes added that day which opened about 26 windows between them and
closed NONE.** Window teardown is what releases the render and font resources a headless window
holds. They close them now, and closing them turned up a real defect in the app besides:
`TerminalPopoutWindow.TeardownAsync` dereferenced its tab unconditionally, and the constructor the
XAML loader needs leaves that field null, so closing such a window threw - on a task continuation,
because `OnClosing` is `async void`.

| State | Full runs | Red |
|---|---|---|
| Windows left open | 15 | 3 |
| Those two classes filtered out | 5 | 0 |
| Windows CLOSED, everything enabled | 10 | 0 |

Ten clean runs against a one-in-three rate is under two percent by luck.

**The lesson, and it cost most of a day: two wrong causes were pursued before the exception text
was ever read.** Thread starvation was blamed, and the socket classes were serialised into the UI
collection for nothing. Then 39 good integration tests were switched off purely because the flake
appeared the day they came back - and it failed with them off. Capturing the actual exception took
one run of a loop that kept the output; the single-variable test that found the real cause took
five. Neither was tried until three ticks in.

The runner cap at four parallel collections in `src\tests\RetroTerm.Tests\xunit.runner.json` stays. It costs
nothing measurable. It was never proven to help on its own.

**The 37 switched-off integration tests are CLOSED, 10 September 2026.** All of them run now.
The suite went from 41 skipped to 2: one genuinely needs a TestServer running by hand, and one
is the TDV mode-report question below.

Kept for the rule it produced, which is the same one the OPCOM work produced: **a note that
nobody re-checks is worth less than no note.** Every one of the 37 blamed timing, a race or a
TCP timeout. Not one of them was any of those things. What they actually were:

- A `Dispose` blocking the Avalonia dispatcher with `GetAwaiter().GetResult()`, which HUNG
  rather than failed and hid thirteen working tests behind it.
- Two readers on a channel built `SingleReader = true`, where the loser's timeout cancelled
  the winner's read and ended the session.
- A mock stream overriding `WriteAsync(byte[], int, int, ct)` while the caller used
  `Stream.WriteAsync(bytes)`, which binds to the `ReadOnlyMemory` overload - so every byte
  the server wrote went out of a dummy socket.
- `DisableReceiveLoop` documented as required for server-side connections and called by
  nobody, so a receive loop ate everything the client sent.
- Routines ending in `WaitForEnterAsync` with nobody to press Enter.
- A test calling `GetAllSentData` twice, which DEQUEUES, so it emptied its own evidence and
  then failed for finding none.

- [ ] **M6.5, a blank screen during graphics input — RETRY on a clean build.**
      Seen 29 August on Ronny's screen, all four rounds of TEXT present and no drawing at all.
      Three explanations were tried and **two were wrong and withdrawn** — the composite does ask
      for a repaint on all three paths, and `RegisGraphicsInputRepaintTests` pins that.
      What was left standing is that the binary he was running **could not be published at all**
      that day, so it was a day-old build from a dirty tree. **That is the likeliest cause and it
      is NOT proven.** The companion report from the same day — a monitor move leaving content at
      the old size — was retried on a clean build on 31 August and did NOT reproduce, which raises
      the odds here.
      **Cheap now and getting cheaper:** `1.0.26.2-4` is clean and published. If it survives that,
      it is a real rendering defect and the first reproduction with a trace beside it.

---

## OPCOM against the real machine

OPCOM debug worked against the built-in simulator and failed against the real ND-120/CX on COM11.
Four differences were measured on the wire and fixed, and the simulator was corrected to answer
the way the machine does. `docs\OPCOM-COMMAND-REFERENCE.md` now carries the measured bytes.

**The rule: a fake replies only when spoken to and is never busy.** The worst of the four
defects was invisible to every unit test for exactly that reason — a register dump keeps
printing after its last value, and a command sent during that tail is DROPPED BY THE MACHINE
with no error. Anything that talks to real hardware needs a test that talks to real hardware.
`OpcomAgainstRealHardwareTests` does, and it is off unless `RETROTERM_OPCOM_PORT` names a port.

**The memory test is measured but is NOT in the hardware suite, on purpose.** It writes memory -
bank 0 came back with address 000000 holding 177777 where it had held 114631, and that word was put
back - and it answers with a bare prompt, so the reply says nothing about whether the bank passed.
Running it again would destroy memory to learn nothing new. The recorded bytes are pinned in
`OpcomProtocolRealMachineReplayTests`.

- [ ] **Run the OPCOM hardware tests whenever the D100 is on the bench anyway.**
      `$env:RETROTERM_OPCOM_PORT = "COM11"` then
      `dotnet test src\tests\RetroTerm.Tests\RetroTerm.Tests.csproj --filter "FullyQualifiedName~OpcomAgainstRealHardwareTests"`.
      Costs 30 seconds, needs the machine at the OPCOM prompt and RetroTerm closed.
      They cross-check a block dump against single examines rather than hardcoding values, so
      they stay valid whatever the machine is doing.

---

## Phase 3 — Needs the D100. About an hour, in a sitting together

**Cost: an hour. Needs: him at the keyboard for 3b, and the machine for both.**
Setup is known to work and takes under a minute. **80 x 25 — 25 rows, not 24.**

```
open localhost:9010 as TDV2200, 80 x 25
TRACESTART, LOGSTART
SENDRAW ESC
SEND "SYSTEM\r\r"                    <- one send; splitting it bounces to a fresh prompt
SEND "set-term-type,,93\r"
```

The D100 takes several telnet lines at once, so this can run alongside anything else on 9010.

- [ ] **M4.x — the rest of the TDV key sheet.**
      Already PASS and off the list: the four arrows, F1, and HOME, in BOTH extended and 2115
      compatibility mode. What is left is the other keys on `tdv2200-key-sheet.md`, which is
      generated from `TDV2200KeyRegistry` every test run so it cannot drift from the code.
      **Lower value than it was**, because `EveryReachableKeyAgreesWithTheRegistryTests` now walks
      every reachable key through the real mapper in both modes — so mapper-versus-registry drift
      is already guarded. What the live machine adds is only what SINTRAN DOES with each byte, and
      at the `@` prompt it mostly does nothing.
      **So: worth doing inside a session that is running anyway, not worth booking one for.**
      **Do NOT touch the virtual keyboard or its VK codes** — Ronny's call, 2 September: it is
      right as it stands.

- [ ] **s3-config graphics — he types, I only watch.**
      The only ND program known to draw. Whatever it sends is the ND graphics work list, which is
      the largest remaining unknown in the ND direction.
      **His words: "s3-config has graphics and is for configuring the system, so be careful."**
      So the split is the opposite of everywhere else: every keystroke is his, I send nothing, I
      watch the trace and read `UNHANDLED` after each screen, and nothing is saved or applied.
      **Blocked on one answer first:** is there a screen in it that draws and can be reached
      without changing anything? If no, skip it and say so — an unrun case beats a reconfigured
      machine.

---

## Phase 4 — Cannot be settled yet

**Not work.** Each needs an answer, a document or a machine before anything should be built.
Nothing here should be started to look busy.

- [ ] **ReGIS grid labels sit four half-cells too high, and the obvious fix is REFUTED.**
      Measured 28 August: the grid line is on row 100 in both halves, our `100` label occupies rows
      62-74 and the hardware's 104-114. Cause is accumulated PV spacing — `T22` twice and `T4`
      earlier in the stream, never cleared. **Resetting PV per text command was tried and
      reverted:** chapter 7's own worked example returns to the baseline with `T2` then `T6`, two
      separate commands, so the value has to persist. Something else zeroes it on hardware, most
      likely the `T(E)` closing each label's temporary text control, but nothing held here says so.
      Needs a manual that answers it, not a guess. Evidence in `M6-SIXEL-AND-REGIS.md`.
      **The most likely of this phase to become work**, because it is a documentation question
      rather than a hardware one.

- [ ] **Colour map register 7.** We keep the manual's 53% grey; hackerb9's photograph measures 46%.
      Six of the seven other visible registers agree within 8, so this is a real disagreement, not
      measurement error. Needs a VT340.

- [ ] **ReGIS glyph shapes are a stand-in.** The TDV2200 character ROM stands in because the manual
      prints six example glyphs and no font. 8 wide is right; 14 rows where ReGIS stores 10 is not.
      Replacing `BuiltInGlyph` is a one-method change **if DEC's own shapes ever turn up**.

- [ ] **The ReGIS user-defined input cursor**, `S(C(I[+5,+10]"XO"))` — two characters from the
      loaded set combined into a 16 by 24 shape. Needs the soft font to become a cursor bitmap, and
      nothing in any corpus asks for it. Its syntax is stepped over rather than misread, which has
      a test.

- [ ] **NDVIDEO's final byte.** ND-1200 section 5.59 gives it as hex 7F and the ASCII form as
      `CSI n/p`; this program uses `<`, hex 3C. 7F is DEL and is outside the ECMA-48 final range
      40-7E, so the manual entry is either an OCR artefact or describes something this parser
      cannot represent. Found during the 11 September mode alignment and deliberately NOT changed -
      see section 6.5 of `docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md`. Needs a cleaner scan of
      ND-12054 or a real terminal.

- [ ] **GRM's semantics - START WITH THE RENDERED TEST.** Mode 62 itself is built and walks its
      three positions; nothing acts on the position yet. On a real 2215 (section 4.2.3): ATTR makes
      the terminal ignore SGR entirely and turns `SO Y SI` into an invisible attribute cell that
      occupies a screen position and governs everything up to the next one; UNDERLINE turns SO and
      SI into underline on and off; and changing the switch erases the screen.
      Per his instruction of 11 September, this does NOT come back as a question. The next step is
      a headless rendered test that captures what ATTR operation should put on screen - the
      attribute cell invisible, the run after it rendered in that attribute - beside what this
      program does today, and the PNGs decide. Three tests in
      `TdvGraphicRenditionModeTests` already pin today's behaviour and are meant to fail when it
      changes. The one thing a test cannot settle is the power-up position: the 2215 ships on ATTR
      and this program starts on SGR because SGR is what it does.

- [ ] **61 CLL, the lamp-clear policy.** BOTH, KEY or SYN - 2215 section 8.7.1, three positions,
      and the message lamps now exist for it to act on. Smaller than GRM and needs no decision,
      but it does need reading what each position means in section 4.2.

- [ ] **PAGE mode does not change what the screen does.** ND-1200 ND private mode 3 and 2215 ANSI
      mode 47 are held and reported as of 11 September 2026, so a host can set roll/page and read
      it back, but the screen still rolls either way. What PAGE operation does when the cursor
      leaves the last line - and what a terminal does with the rest of the page - is a behaviour
      change worth its own piece of work, with a manual open. The same is true of the key click
      (no sound is made) and the two label modes (the virtual keyboard draws its labels
      regardless, and that window is a standing DO-NOT).

- [ ] **NDSS1 to NDSS9 are not implemented, and the blocker is WHICH SET each one means.**
      ND-1200 sections 2.3 and 5.54 give nine single shifts to the alternate character sets -
      `ESC 1` to `ESC 6`, then `ESC 9`, `ESC :` and `ESC ;` (the gap is because `ESC 7` and
      `ESC 8` are NDSC and NDRC, save and restore cursor). Each takes the NEXT character from
      that set.
      **Looked at properly on 11 September 2026 and deliberately NOT built.** The single-shift
      mechanism is easy - the 2215's `_pendingSingleShift` and `TDVCharacterSetManager` already do
      it for SS2 and SS3. What is missing is the mapping: the manual names nine alternate sets and
      `FontTDV2200`'s ROM holds four (`fontNumOffset` has entries 0 to 4), so sets 5 to 9 would
      paint blanks, and nothing says our set 1 is the manual's set 1. Picking a mapping is the
      same kind of guess this whole thread exists to undo.
      Nothing is lost meanwhile: an unknown `ESC <digit>` already lands in
      `CountUnrecognisedSequence`, so a host using one shows up in UNHANDLED rather than vanishing.

- [ ] **The TDV 2200 selects its character sets with ESC-LETTER lead-ins, and this program uses
      `ESC ( n`.** TDV 2200/9 S User's Guide section 10.2, "the lead-in sequence needed to activate
      the required set": `ESC A` set 2 (Greek, mathematical, graphic symbols), `ESC 0` set 3
      (subscripts and superscripts), `ESC B` set 5 (accents), `ESC C` set 6 (NORTEXT), and on
      through `ESC L` for the fifteen sets. `TDVEmulatorBase` implements `ESC ( 0-9` and
      `ESC ) 0-9` instead, and `ESC A` currently falls through to "unrecognised".
      **The manual contradicts itself, which is why this is not built.** Section 10.1's own table
      reads `ESC A Set 0`, `ESC B Set 1`, `ESC C Set 2`, `ESC D Set 3` - zero-based and shifted
      against 10.2 - and 10.2 lists `ESC A` TWICE, for set 2 and again for set 4. The scan cannot
      settle which letter selects which set. Needs a cleaner scan of section 10, or a real 2200.
      There is also a documented clash to respect when it is built: 2215 section 7.9.1 says that
      with Extended Control OFF, `ESC 0` turns EC back ON, so `ESC 0` means one thing in 2115
      operation and another in extended operation.

- [ ] **Where the TDV character-set NUMBERS come from is not established.** The emulator maps
      `ESC ( 0` to `ESC ( 9` onto `TDVCharacterSetType` - US ASCII, Graphics I, Graphics II, Math,
      Greek, Norwegian, Swedish, Danish, Finnish, German - and the TestServer's menu prints those
      names. ND-1200 section 2.2 does list `ESC (` and `ESC )` as "Designate G0/G1 character set",
      but its table leaves the final character unspecified, and the 2215 (section 7.2) has only
      FOUR sets: standard, semigraphic, subscript/superscript, and control-code display. The
      national names look like the same invention that put Danish and Finnish into the ISO 646
      variant list. Settling it needs a manual page nobody has found yet, or a real terminal.

- [ ] **TestServerApp state is per-process, not per-session.** One instance serves every client, so
      two clients connected AT THE SAME TIME share one menu level and one detected terminal type.
      Resetting the fields on connect (11 September) fixes the sequential case, which is the one
      that bit. The real fix is moving the fields onto an object hung off the session, and nothing
      here drives two clients at once today.

- [ ] **The two ND model identification bytes.** Needs a machine that may never appear.

- [ ] **VT52.** No manual, no corpus entry. Its identity is checked (`ESC Z`) and everything else is
      inferred — the weakest row in the validation table, and written up as such.

- [ ] **IBM 3270.** No manual and no data-stream reference is held here. Building one from
      recollection would invent EBCDIC orders, AID codes and structured fields.

- [ ] **ND graphics mode 8 reads its rectangle-fill coordinates as logical space - an assumption.**
      `src\RetroTerm.Core\Terminal\Graphics\NorskDataGraphicsModule.cs` lines 242 to 249 flag it:
      the spec names "4 coords" without saying which space. By-hand case M7.2a has no result.
      Needs one `ESC "8;...h` from a real ND host and a look at where the rectangle lands.

- [ ] **Which Tektronix coordinate bytes a host may leave out came from the 4010/4014 manuals, not
      from the ND document.** `src\RetroTerm.Core\Terminal\Graphics\TektronixVectorDecoder.cs`
      lines 51 to 53 say so. gnuplot's output agrees with the rule; no hardware has confirmed it.

- [ ] **DECDLD 94-versus-96 character set offset: the source and a status document disagree.**
      `SystemFontRenderer.cs` lines 144 to 146 say the set-size parameter is read and not acted on,
      so a 94-character set would draw one place out. `docs\EMULATOR-VALIDATION-STATUS-2026-08-11.md`
      (the Pcss paragraph near line 135) says that was fixed on 17 August. One of the two is stale.
      Read `SoftFont` and the renderer and correct whichever is wrong.

- [ ] **`SessionPreflightTests` was recommended on 26 August and never built.** One test per
      by-hand session, checking before Ronny is asked anything that every picture the session shows
      him exists and carries ink, that every case names its terminal type, machine and build, and
      that the published binary is newer than the last commit touching `src\`. Ronny decides
      whether wanted.

- [ ] **Two MCP roadmap items never built:** an attribute-aware screen read (colours and protected
      fields, not just text) and a headless console MCP host reusing the Core code without the
      desktop window. Ronny decides whether wanted.

- [ ] **Six of 42 bytes came back as `?` on the nexys serial link, clustered.** A 7E1 against 8N1
      framing mismatch would fail parity on nearly every odd-population character and shred the
      whole line, so this is unexplained. Needs COM11 free and the nexys board.

- [ ] **Transmit pacing is wired for serial only.** The msec-per-character and msec-per-line
      pacing is set on serial connections in `ConnectionFactory.cs` (near line 611); telnet has
      none. The gap is general, not a serial one.

- [ ] **Three SINTRAN protocol bytes are UNSOURCED.** A `0x21 0x13` packet marker, TAD protocol
      0xDD and routing protocol 0xDE were written in the old OPEN-QUESTIONS.md, and PAD 0xDA in the
      old TODO-PLAN.md, with no manual, capture or source behind any of them. Carry them as
      "find the capture or drop", never as facts.

- [ ] **STX, ETX and EOT outside 2115 mode.** 2215 section 8.4 (`docs\spec\TDV2215\TDV2215.md` lines
      2367 to 2396) lists them in the general accepted C0 set - video off, video on, erase line -
      with no Extended Control qualifier, while the test
      `TDV2200_NormalMode_LeavesTheGenuinelyTwoOneOneFiveOnlyCodesAlone` keeps EOT off in normal
      mode. Decide with the manual open, and change the test with the citation in it.

- [ ] **TDV printing from the keyboard.** The 2200 guide
      (`docs\spec\TDV2200\OCR\TDV-2200_9-User-s_Guide-ND_combined.md` lines 805 to 809) gives
      CTRL+STOP PRINT on G51 and CTRL+START PRINT on G52 - a screen print to a local printer.
      `TDV2200KeyRegistry.cs` gives G52 `ESC[44_` and G51 `ESC[42_` and has no CTRL column for
      either. Read 2215 sections 4.2.14, 7.4 and 8.7 before building anything; DEC media copy
      (`CSI 4 i` / `CSI 5 i`) is already in the base emulator. Two more pieces of the same job,
      from Ronny's notes of February 2026: the TDV LOG mode (a running transcript, each line
      printed as the cursor leaves it, finished on disconnect or stop), and the PFF switch that
      places the form feed (none, before, after, both). The real terminal sent only 0x20 to 0x7E
      to the printer and double-width lines at double spacing.

- [ ] **Control-mode keys on the virtual keyboard.** Ronny's notes name BREAK on Ctrl+SLUTT
      (a real line break; telnet carries one as IAC BRK through `IBreakConnection`, which the VT
      bar's Break button uses since 30 November 2026, but a serial line has none yet), CLEAR on Ctrl+F4 (reset the L1 to L4, WAIT, CAR and ERROR lamps), SI on
      Ctrl+F2 (0x0F) and SO on Ctrl+F3 (0x0E), and Ctrl+End mapped to Ctrl+SLUTT. The registry
      disagrees on F2 and F3: it gives Ctrl+F52 `ESC[54_` and Ctrl+F53 `ESC[57_` (lines 350 to
      353). Settle it with the 2200 guide section 8 open before changing either.

- [ ] **Host programming of PUSH keys over DCS is built on no source.** The user side is done:
      the Configure PUSH Keys window, `push-keys.json`, the 12/32/48 capacities, and a click on
      the virtual keyboard sends the stored string. But `TDVDCSHandlerFeature` (line 90) accepts a
      payload that starts with the word `PUSH` followed by a digit, a shape no manual gives.
      Ronny's notes say the host form is `ESC P P nn <hex pairs> ESC \` with nn = 01 to 16 and
      forbidden bytes 0x00, 0xA0 to 0xAF and 0xF8 to 0xFF; the 2200 guide line 822 names a hex
      lead-in for PUSH programming. Find the format in the 2215 spec or the guide, cite it, fix
      the parser, test red before green. Needs nobody.

- [ ] **Two of Ronny's ideas, not decided:** import and export of a PUSH key set as JSON, and a
      window to type a series of hex bytes and send them to the host for testing (the MCP
      `terminal_sendraw` does this from a script, the UI has nothing). Ronny decides whether
      either is wanted.

- [ ] **A pixel test for the ReGIS glyph fix.** On 17 August the built-in ReGIS letters were
      quantised to ten rows before scaling, so `e` drew as `c` and `i` lost its dot; the fix samples
      the ROM at draw height (`docs\REGIS-GAP-2026-08-17.md` lines 154 to 161, M6.4 in
      `docs\manual-tests\M6-SIXEL-AND-REGIS.md`). No test pins it: `RegisTextAndLoadTests` says
      "nothing here asserts what a letter looks like", and `M6SixelAndRegisTests` only counts lit
      pixels. Write one that asserts an `e` at S1 or above has its middle bar. Needs nobody.

- [ ] **Two leftovers from the 8 August architecture review, not re-verified since.**
      `TerminalCanvas` tears the old renderer down on every `SetEmulator` (line 512 onwards) but
      has no end-of-life cleanup of its own: no `OnDetachedFromVisualTree`, so the last renderer
      and its blink timer live until the process ends. And the review's appendix 0q says
      `FontTDV2200` has no guard for codepoints above 0x7F; `GetFontBits` at line 18436 still
      hands anything outside the national remap straight to the base lookup. Check both against
      the source before touching either. Needs nobody.

---

## Known unimplemented features — swept out of the code, 11 September 2026

Found by searching the source for what it declares about itself rather than by remembering:
`NotImplementedException`, `TODO`, and stubs that return nothing. **Every one below was then
checked for whether its code path is actually reachable**, because a TODO in dead code is not a
missing feature - and four of the candidates turned out to be exactly that.

None of these is urgent and none is in anyone's way. They are written down so the next person does
not have to do the search again, and so a stub cannot be mistaken for a feature.

All four items found then are closed (30 November 2026): private mode 12 is built (blink on and off,
shape kept, DECRQM answers); the TDV 2200 graphics extension throws because its manual is not held
(`BUGS.md` B35); NDVIDEO is `CSI n DEL` in the manual, not the less-than sign, and is not built yet
(`BUGS.md` B36); and ESC # with a second intermediate is in no TDV manual, so it stays unhandled on
purpose.

**Four things that LOOK like missing features and are not - do not chase these again:**

| Looks like | Actually |
|---|---|
| `TDVConfiguration.ProcessDCS` - "TODO: Implement PUSH key processing" | **Dead file.** `TDVConfiguration` is referenced nowhere outside itself. PUSH-key programming is live in `TDVDCSHandlerFeature` |
| `TDVConfiguration.ProcessPM` - privacy message | Same dead file |
| `TDVCharacterSetsWrapper` - three stubbed setters, one returning 0 | **Dead class**, referenced nowhere. Its own comment says it exists "to provide test compatibility" |
| `TerminalFont` - "TODO: Implement other font styles" | **Dead file**, referenced nowhere outside itself |

**Not chased, and honest about why:** `SystemFont` still generates a placeholder pattern instead of
real glyph bitmaps (`GenerateCharacterBitmapWithSkia`), and reports fixed 8-pixel widths. It IS
constructed by `FontManager`, but `TerminalRenderer` does not call `GetCharacterBitmap` on the
drawing path, so whether any of it is reachable in the running app was not established. Worth ten
minutes before anybody treats it as either a defect or dead code.

## The unjudged by-hand cases — TRIAGED 2 September 2026

The M1–M8 documents hold **63 cases with a blank Result line**. That number sat in this plan as a
lump, which made it look either alarming or ignorable depending on the reader. Walking it turns it
into three piles:

| Pile | Count | What it means |
|---|---|---|
| Claims machine cover, and the named test EXISTS | 43 | Not a to-do. See the caveat |
| No cover, needs only an eye | **17** | The real backlog |
| No cover, needs hardware | 3 | M4.2a, M4.4, M7.3 — blocked like Phase 4 |

**Every one of the 43 claimed covers names a test that actually exists** — checked by pulling the
backticked identifiers out of each `Machine cover:` line and looking for each across the whole
suite. Nothing cites a test that was renamed or deleted. Where a case has no cover it usually SAYS
so: M8.1d's reads "none. Nothing here drives a real full-screen program."

**The caveat, stated plainly: "the named test exists" is not "the case is covered."** This repo has
already found three green tests that were testing nothing, and an assertion written from the
implementation is a defect with a guard on it. The 43 are not proven; they are merely not obviously
broken. Spot-checking a few against what their case actually asks is worth more than judging any
single case by eye.

**And the first version of this triage was itself wrong**, which is the same lesson again: its
pattern only matched backticked names without a dot, so every case whose cover named a
`Class.Method` was counted as having none. That put the backlog at 21 instead of 17 and would have
sent Ronny to look at three cases that are already covered. A tool that measures is worth no more
than the check that it measured the right thing.

### The 17 that need only an eye, grouped by what they need first

- [ ] **Seven I can drive against a host, so his part is looking rather than typing** — M2.4 tmux
      and htop, M2.5 less/git/ls, M3.1b what a real host thinks we are, M6.3 a real image from a
      real host, M6.4b ReGIS from a host, M1.3 and M3.4 vttest. The `ubuntu18` and `ubuntu18-xterm`
      connections are saved; he types the password.
- [ ] **Four that need the TestServer**, which I can start myself — M1.1 the standard tests on VT100
      then ANSI, M2.0 the TestServer first, M3.2 the DEC branch, M4.1 the TDV menu per model.
- [ ] **Four about the app itself, no host at all** — M8.1d resize while a full-screen program is
      drawing, M8.7d dragging the view when it does not fit, M8.8d graphics are dropped and it says
      so, M5.1b the four character sizes.
- [ ] **Two with no obvious route** — M5.2 a real plotting program, M3.5 conformance levels.

**Why this is worth doing before Phase 3:** the app-only four need nothing but the published build
and a few minutes. The seven host-driven ones can be prepared in advance — driven, captured, and
handed over as pictures to judge, the way M6.1a was, which is the difference between an hour of his
time and five minutes of it.

## Standing judgement calls

Not tasks. Recorded so that changing one is a deliberate act rather than a drift. Three of them
were made in prose on 11 September and sit here as paragraphs; the rest are in the table below.

**The message lamps are four, not three - Ronny, 11 September 2026.** ND-1200 section 5.52 gives
EXPAND, APPEND, BUSY and MESSAGE, and NDSLED/NDBLED/NDCLED are three operations on them. He asked
"I assume #1 is following spec? if yes, then do it", and it does. Built the same day, including the
virtual keyboard's four lamps - the one narrow exception to the standing DO-NOT on that window,
asked for and granted in the same answer.

**`ESC %` for the national version stays - Ronny, 11 September 2026.** He asked back: "i thought
changing the keyboard language would change the national version?" It does, and that settled it.
`MainWindow.OnVirtualKeyboardLayoutChanged` calls `ApplyLanguageVariant`, which sets
`TDVEmulatorBase.CharacterSetVariant`, so the dropdown is the normal route and always was. `ESC %`
is an extra host-side route on top of it. It has no source in any manual, and ISO 2022 reads
`ESC % G` as "switch to UTF-8", so the doubt is written into the builder and onto the TestServer's
screen rather than into a behaviour change.


**A UI question means write the UI test first - Ronny, 11 September 2026.** Asked how far to take
the graphic-rendition mode, he answered: *"for all ui you think you need me, start with ui unit test
first."* So anything that shows on screen gets a headless test and a rendered PNG before it gets a
question. Roughly 700 `[AvaloniaFact]` tests already capture real pixels. What still needs his eye
is only what no test can reach - whether a sound is audible, whether motion looks smooth, whether a
colour looks right on his monitor, and real hardware. When the answer is a CHOICE rather than a
fact, he gets two rendered PNGs to pick between, not a paragraph.

| Call | Where it lives |
|---|---|
| Serial parity errors are REPORTED, not hidden — the port keeps its real 7E1 framing and `ParityReplace` is 0 | Decided 31 August 2026, Ronny's call. .NET's `SerialPort` substitutes `?` for any byte failing the OS parity check; `c91f39a` turns that substitution off, so a suspect byte arrives as received and `OnSerialError` still fires. Opening the port 8N1 and masking bit 7 in software was PROPOSED by the RTC session and REJECTED: it makes substitution impossible but also stops us detecting a genuinely corrupt byte, and it would change framing for every serial connection |
| Shift-drag keeps the gesture local while a program tracks the mouse | M2.3, pinned by `MousePointerWiringTests.ShiftKeepsTheGestureForSelection` |
| The five Tektronix dash mask lengths | **JUDGED AND KEPT, 25 Aug 2026.** Ronny confirmed all five by eye on the 1:1 plane sheet and none changed — including the pair I expected to fail, dotted (1 on / 1 off) against short dash (2 on / 2 off), which reads as two clearly different styles. Still a reading of five words rather than a measurement: if a real 4014 turns up, photograph it |
| An SSH resize is not sent to a program already running | Decided 2026-08-19. `SendWindowChangeRequest` exists but on an INTERNAL interface behind `ShellStream`'s private `_channel`. Reaching it means reflecting into another library's internals, which breaks silently on an update. Telnet sends NAWS; SSH records the size so a new connection is right. Written up in M8.1d |
| ReGIS text at the bottom edge is PV spacing, not a clamp | ANSWERED 2026-08-19. `T22` in `registest.sh` is chapter 7's PV spacing: each digit moves half a display cell, so 22 lifts the label a whole cell |
| ReGIS pattern multiplier defaults to 2 | From the manual, twice. Not confirmed against hardware; no fixture can tell the difference |
| `ESC c` on a TDV2200 means the line type only in graph mode | Derived, not quoted. The ND analysis lists the line types and says nothing about the clash with the terminal reset |
| Tektronix character sizes are **not** implemented on the TDV2200 | The ND analysis lists what that terminal keeps from the 4014, and character sizes are not on it |
| A ReGIS plane write recolours a character only when it covered **half the cell or more** | Text is a cell buffer, not part of the bitmap. Below that threshold the one-pixel `V0` separator lines would repaint every letter they cross. Written up in M6.4h |
| Display zoom is measured from the FITTED picture, so 100% is the normal view | Decided 2026-08-19 after Ronny found three faults. Pinned by `DisplayZoomPixelTests` |
| A zoomed picture larger than the window follows the CURSOR, and is never centred | Centring an over-sized picture put the origin off the corner and the screen came up blank. Pinned by `M8WholeTerminalTests.M8_7b_*` |
| Changing the emulation keeps the connection, the screen and the scrollback; graphics are dropped and said so | Decided 2026-08-19. One registry command behind the menu, the DSL and MCP alike |
| ReGIS graphics input takes a CLICK to place the cursor and the arrow keys to refine it | Decided 2026-08-20 as keyboard-only, and OVERTURNED by Ronny on 31 August 2026. The original reason was that the manual describes only the arrow keys and nothing said who wins when a program is also asking for xterm mouse reports - but one-shot input SUSPENDS the host, so no program is listening for mouse reports while the cursor is up and no new text is arriving to select. The click can only round to the nearest plane pixel, because the plane is stretched into the text area, so the arrows keep their job. NOT known: whether a real VT330/VT340 took a mouse or tablet as a ReGIS locator - nothing in `docs\spec\` covers it. Pinned by `RegisGraphicsInputKeyTests` and `RegisGraphicsInputMouseTests` |
| One-shot graphics input suspends the host, and Esc cancels | The suspension is the manual's. The cancel is OURS — a real VT340 has no way out except answering, and a suspended session here would look dead |
| A host must send `R(P(I))` in the SAME command string as `R(I0)` | Not a choice, a consequence: everything after the mode change is buffered, including a later request |
| The multiple-mode position report carries the null button code | The two chapters disagree; the worked example in chapter 15 wins |
| The graphics input crosshair is white, and not from the colour map | Register 7 was the obvious pick and rendered nearly invisible — 53% grey on the default map. Found by opening the PNG; every assertion passed either way |
| The input cursor's style must be chosen BEFORE `R(I0)` | Another consequence of the suspension. Both directions have a test |
| A ReGIS screen erase does NOT move the drawing point | Chapter 4's own list. The decoder homed it to 0,0 and a test asserted that, written from the code rather than the manual. Corrected 2026-08-20 |
| Smooth scroll runs the PICTURE behind the buffer and catches up, rather than dropping lines | Decided 2026-08-25, Ronny's call. Limits: never more than a screen behind, never further back than there is history. The alternate screen keeps nothing, so it gets one line — the old approximation. Pinned by `SmoothScrollQueueTests` |
| The backarrow key sends BS at power-on, not DEL | A deliberate deviation from a real VT220, so that changing it is one decision instead of two. DECBKM still works |
| Private mode 46 is DEC's DECGPBM, not xterm's XTLOGGING | Decided 25 August 2026. The spec lists both on consecutive lines. xterm's logging is "normally disabled by a compile-time option" and this program has no logging feature to collide with, so nothing is lost, and the DEC reading sits beside 43 and 44 which are already DEC's. Pinned by `GraphicPrintBackgroundModeTests` |
| Private mode 45 is xterm's XTREVWRAP, not DEC's DECGPCS | Reverse wraparound is used by live software every day; the graphic print colour syntax by almost nothing. The mirror of the 46 decision, decided on the same ground: which one costs more to get wrong |
| NDRQ report type 1 claims emulator level 93 | Ronny's call, 11 September 2026, and it is a CHOICE not a measurement. ND-1200 section 5.48 says report 1 carries \"emulator type (3 digits in the range 050 - 100)\" and names no machine; nothing else held here does either. 93 is the terminal type every D100 session hands SINTRAN (`set-term-type,,93`) and it sits inside the range. **Whether SINTRAN's terminal-type number and the ND emulator level are the same registry is NOT established** - they may be two schemes that overlap. All three models claim it, because nothing says how they should differ. One number in `TDVEmulatorBase.EmulatorLevel`; if a real ND terminal ever answers `CSI 1 x` differently, that wins |
| `CSI 80 h` / `CSI 80 l` sets a flag and reports it, and does NOT change the keypad | Ronny's call, 11 September 2026. The numeric pad Function/Numeric switch (TDV 2200/9 S User's Guide section 11.2) is set, reset, and reported through NDRQ type 2 bit 7, which is correct and complete on the wire. Nothing touches key output, because the manual names the modes and nothing held here says which sequences Function mode SENDS - wiring it would mean inventing them - and because it sits next to the virtual keyboard and its VK codes, which are a standing do-not. The answer is in the scanned 2200 PDFs if it is anywhere, and those are images with no text layer |
| 2115 mode still OBEYS CSI here, and the manuals say a real one must not | Ronny's call, 11 September 2026, made knowing it is unfaithful. TDV 2215 section 3.1: \"Only control codes from the C0-set will be accepted. If control sequences are received, the ESC code will be ignored, while the rest of the sequence will be displayed.\" ND-1200 chapter 8 agrees. This program obeys CUP, CUD and CUF in 2115 mode and `TDV2115ModeParityTests` asserts that it does. Left alone because this is the LIVE D100 path - PED enters and leaves 2115 mode for real - and a terminal that suddenly starts displaying escapes instead of obeying them could turn a working session into junk with no warning. Worth noting an old defect where a stub broke cursor movement in 2115 mode was \"fixed\" by making it obey: the stub was closer to the manual than the fix was |
| A TDV answering DECRQM is OUR extension, using DEC's numbers and DEC's values | Decided 11 September 2026, after reading the manuals. No TDV manual has the sequence: TDV 2215 Functional Specifications section 8.7 lists every CSI sequence the terminal accepts and none carries a `$` intermediate, section 8.3.2 lists everything it sends and that is CPR alone, and the 2200's own delta list (2200/9 S User's Guide section 11.2) adds no query. The TDV's own invented answer table was DELETED; what remains is `TerminalEmulatorBase`'s, which every emulator gets, and it answers about DEC's mode numbers with DECRPM's values - 0 not recognised, 1 set, 2 reset. Kept rather than suppressed because it is a useful tool and a correct DEC answer, but it is not a claim about what a Tandberg would say. The faithful reply is NDRQ, which is on the plan above |
| A TDV2200 reports GRAPHICS and TEKTRONIX unconditionally | Decided 25 August 2026. Both are unconditionally true - the vector decoder is offered every Ground-state byte and nothing gates it. `CSI n greater-than`, which used to toggle them, appears in no manual held here and is now counted instead of obeyed |
| The wire scanner abandons a half-finished sequence after one second | Decided 25 August 2026. A split packet continues in milliseconds; the observed stale ESC waited fourteen seconds and ate the next keystroke. The abandoned bytes are reported, never dropped. Pinned by `WireScannerStaleEscapeTests` |
| Graphics scroll and clear with the text, faithfully | Ronny's call, 9 September 2026. A real VT340 keeps text and graphics in one bitmap, so a whole-screen scroll moves the picture and `ED` mode 2 wipes it. Limits kept deliberately: a scroll REGION leaves the planes alone, and `ED` modes 0, 1 and 3 do not clear them. Pinned by `GraphicsScrollAndClearTests` |
| A Sixel colour introducer with two or more numbers DEFINES, with the missing coordinates zero; only a bare number selects | Both DEC manuals say it in as many words. Decided 26 August 2026 after our old rule — fewer than five numbers means select — was found to leave a register at its power-on colour and draw the picture wrong, silently. Pinned by `SixelShortColourIntroducerTests` |
| An unknown Sixel coordinate system ignores the DEFINITION but keeps the SELECTION | "Other — Ignore sequence" is printed in the table of Pu values, which is about the assignment. Throwing the colour number away too would paint into whatever register was current instead of the one named. The reading is OURS and is not in the manual |
| DECNRCM is ON at power-on | The same shape of deviation: `ESC ( A` keeps meaning British as it always has in this program, rather than the pound sign changing meaning the day the mode was added |

---

## How work gets finished here

- **Look at the pixels, then measure.** Assertions only catch what they were told to expect. Several
  defects were found by opening the artefact when nothing had failed — including one this week,
  where a test passed green while the rendered screen was still sitting on its first line.
- **A number from an experiment is only about the thing the experiment VARIED.** 11 September 2026:
  a test harness was found that built an emulator and a connection and never joined them. After
  wiring it, cutting the wire again left 26 of 29 tests green, and that was written into a commit
  message and this plan as "26 tests still assert nothing". It meant nothing of the kind - only six
  tests ever used the connection, and the other 23 feed the emulator directly, so the wire had
  nothing to do with them. The experiment measured test PLUMBING and was read as test QUALITY.
  It felt like a measurement, which is what made it dangerous. RULE #0b in a new costume.
- **Verify a claim before acting on it, including claims in this file.** Three of this repo's own
  plan entries have been wrong, and two of them would have hidden a real defect.
- **Red before green.** Break the fix on purpose once and watch the new test fail. If it will not go
  red, the test is not testing the fix.
- **Clean-room only.** Outside code is a specification to read and an oracle to run, never something
  to copy. Corpus files are fetched, never committed.
- **Finish with** `dotnet format` → `dotnet build` (0 warnings) → `dotnet test` (quote the number) →
  **`src\tools\build-release.bat`** → `dotnet build-server shutdown`. Pass `-nodeReuse:false` to builds,
  or MSBuild worker nodes pile up and the shutdown will not clear them.
- **A GREEN BUILD DOES NOT MEAN THE APP CAN BE SHIPPED.** Debug and Release compile XAML
  differently, so a Release publish can fail on something the Debug build and every test accepted -
  it has happened, six `AVLN2000` errors, and it cost a manual-test sitting because the one artefact
  a person can actually run could not be produced. Publish after any `.axaml` or package change, and
  ALWAYS before asking Ronny to look at the app. It takes under a minute, it is the only check that
  exercises the shipping path, and it repoints `publish\current` while the old build is still
  running so nothing has to be closed.

- [ ] Line 25: the reason symbol for a mandatory-fill or mandatory-entry lock. Only "X" is shown, because neither x3270 (no such fields) nor GA23-0059-4, GA23-0061-2 or GA27-2890-4 names one. Checked again 24 November 2026: GA27-2890-4 p. 2-19 to 2-23 and GA23-0061-2 Appendix B list Time, What?, System Lock, Go Elsewhere, Too Much Data (More Than), Numeric, What Number?, Minus Function and others, and neither has a fill or entry symbol; x3270 source has no mandatory handling. Needs a 3174 or 3179/3192 operator manual. Line 25 for every lock reason is drawn by `Ibm3270StatusLineLockTests`, whose two mandatory tests are named IsNotImplementedYet
