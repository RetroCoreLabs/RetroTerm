# Known defects in the code

Defects found in the source and not yet fixed. Each entry names the file and lines, the evidence,
and how far it has been checked. Fix it or leave it here; never work around it.

B1 and B2 were fixed on 8 October 2026 and are gone from this file:

- B1, NDSAR read the attribute from the wrong parameter. NDSAR, NDAAR, NDRAR and NDFC now take the
  two corners first, counted from 1, then the attributes or characters, as ND-12054-1 sections 5.50,
  5.36, 5.46 and 5.43 give them. NDDWA counts from 1 too (section 5.41). NDSAR resets what the cells
  had, and the attribute numbers are the SGR table of section 5.67.
  `src\tests\RetroTerm.Tests\TDV\TdvRectangleSequencesFollowTheManualTests.cs` is written from the manual.
- B2, two dead `$y` reply helpers and a `?` where `>` is expected. The helpers are deleted and the
  secondary DA default answers `>`.

B25 was fixed on 24 November 2026 and is gone from this file: a connection saved with CONNSAVE
opened in Manage Connections as already changed. Three causes, all fixed at the root. The protocol
has one stored spelling, `ConnectionFactory.ProtocolName` ("Telnet", "SSH", "TN3270", "Serial",
"Gateway", "OpcomSimulator"), written by CONNSAVE and by the window's radio buttons; a terminal
name is stored as `EmulatorFactory.CanonicalName` gives it; a file with the old lower-case words
is read in those spellings by `ConnectionProfileViewModel.LoadFromConfiguration`. Opening a
connection no longer runs the "port follows the protocol" rule (it rewrote a stored port that
equalled another protocol's default, so an SSH connection on 3270 opened as 22). And a stored serial
port that is not plugged in now is kept in the port list instead of being blanked. Tests:
`ConnSave3270WindowTests` (every protocol, an old file, and IsDirty after each CONNSAVE round trip).

B24 was fixed on 30 November 2026 and is gone from this file: the 3287 printed code page 310 X'81' and
X'82' (the double bars) as nothing. Ronny chose the box characters: X'81' (Double Vertical, lines on the
left and right cell edges) prints as ║ U+2551 and X'82' (Double Horizontal, top and bottom edges) as ═
U+2550, in 3270 data and in SCS alike, through one rule (`AlternateCharacterText`) that the screen's copy
text uses too. The PDF output used to turn every character above U+00FF into '?'; the job's lines now
reach `PdfPrintSink.WriteLine` as Unicode. Tests: `Printer3287Tests` and `Printer3287ScsTests`
`TheCodePage310DoubleBarsPrintAsTheBoxCharacters`, and
`Ibm3287PdfPaperTests.TheDoubleBarsReachThePdfAsTheBoxCharactersNotAsQuestionMarks` (the PDF font's
ToUnicode table names U+2551 and U+2550, plain and tractor sheets).

B33 was fixed on 30 November 2026 and is gone from this file: `HostFilesTests` compared every `*.part`
file in the machine's shared temp folder before and after View, so any other program turned it red.
View receives into memory and is given no PC path, so it has no file of its own there to leave; the
comparison is gone and the test (now `ViewReturnsTheTextReceivedIntoMemory`) checks the text that
comes back.

B12 was fixed on 30 November 2026 and is gone from this file: SSH to "localhost" waited about 2 s
against an IPv4-only listener, because SSH.NET opens its own socket from the host name and tries
::1 before 127.0.0.1, and Windows reports the refused ::1 only after about 2 s. SSH.NET 2026.0.0
cannot be handed a socket (its only constructor that takes a service factory is internal), so
`SSHConnection.ResolveAnsweringAddressAsync` finds the address that answers with `TcpConnector`
(IPv6 and IPv4 together) and SSH.NET is given that IP. The cost: the SSH server sees one extra
TCP connection, opened and closed before its banner. `SshConnectAddressTests` asserts on the
address handed to SSH.NET, not on time.

B23 was settled on 1 December 2026 and is gone from this file: in a binary IND$FILE command s3270
types one blank more than RetroTerm (two after the data set name on a PUT, one at the end of a GET).
x3270's `Common/ft.c`, function `ft_go`, joins PUT/GET, the name and an opening bracket with blanks,
and on TSO the bracket is an empty word, so a blank always follows the name. RetroTerm's one blank
follows IND-FILE-TRANSFER.md section 2 and TK5 accepts it. Ronny decided the oracle accepts that one
known s3270 difference: `HostStreamOracleTests.WithoutS3270ExtraBlank` removes exactly that blank and
moves s3270's cursor back by one, in the typed command only; every other byte is still compared, and
a RetroTerm command changed to two blanks fails the case.

B27 was fixed on 1 December 2026 and is gone from this file: `OpcomProgressReportingTests` failed now
and then in a full suite run (`AFailedCommandSaysSoAndSaysWhy`, `AMemoryDumpCountsItsWordsUpAsTheyArrive`).
`OpcomProtocol.CompleteCurrentCommand` completed the caller's task before it reported the outcome; the
task resumes its awaiters on another thread, so under load the test read the status list while the
watchdog or settle timer thread had not yet added the FAILED or done report. The outcome is now
reported first. `TheOutcomeIsReportedBeforeTheCallerIsToldTheCommandFinished` fails with the old order
and passes with the new one.

## B93 - On GitHub the theme editor's list box runs past its card at 640 by 420 (FIXED 27 December 2026)

**Cause and fix** (Ronny chose "Claude fixes RetroFrame", 27 December 2026): the editor shows only
after `ThemeManager.LoadUserThemes`, which the app always calls at start (App.axaml.cs) and the
tests called only in `EveryThemeInThePickerWorksTests`, on the one ThemeManager the whole run
shares. So the cut-off test saw the editor only when that test had run before it: always on the
runner, not on this PC. The fault itself was real in the app. RetroFrame a992a81 puts each list box
on its own line, as wide as the card up to 240, and wraps each colour row (its test
`Editor_FitsANarrowCard`, seen red with the old MinWidth). `AppearanceIsNotCutOffTests` now loads the
user themes itself, so the editor is always in the page it checks; it went red here with the old
package and green with the new one. RetroTerm takes RetroFrame 0.1.0-local.20261227113549, and the
workflows pack 2db8400. That build also brings RetroFrame 2db8400: the status text had lost its
11 size when it became a selectable text (RetroFrame 7813048, a style matched TextBlock by exact
type); `WindowChromeStyleTests.TheChromeUsesTheSharedTypeScale` caught it.

What follows is the first finding, kept for the record.


`AppearanceIsNotCutOffTests.NothingInAppearanceIsCutOffAtTheRightEdge(640, 420, "smallest")` fails
on the GitHub build runner in every run read on 27 December 2026 (eight runs, back to the KEYMAP
commit) and passes on the development machine. The message: `"None yet" ends at 165, the card's
content ends at 139` and the same for `"A copy of Dark"`. Both texts belong to RetroFrame's theme
editor (`src/RetroFrame.Avalonia/src/Controls/ThemeEditor.cs` in the RetroFrame repository, line
53): the theme ComboBox has `MinWidth = 180`, wider than the 139 the card has at the smallest window
size on the runner. Why the card is wider on this machine is not measured yet (the runner's fonts
are the first thing to check). The fix is in RetroFrame, then a new RetroFrame package here; the
test stays red until then.

## B92 - BellServiceAudibleTests.Play_DoesNotBlockCaller failed once under the fast gate (open)

24 December 2026, fast gate: failed in 500 ms. Alone it passed 3 times of 3, in 142-175 ms. The test
times BellService.Play() with a stopwatch and asserts under 25 ms, so a busy machine can fail it
whether or not Play blocks. The failure text was not kept. Next: assert on what Play does (the
waveOutOpen work handed to another thread) instead of on the clock.

## B91 - ScreenPrintPictureTests.APrintedTdv2200ScreenCarriesTheDrawnPicture failed once (open)

24 December 2026, in a run of every test with "Print" in its name: `Assert.False(picture.IsPrinted(0, 335))`
got True. It passed alone twice, and the same filtered run passed 436 of 436 straight after. The
change being tested (the paper's CR) does not reach the dot printer model, which keeps its own head
position. Next: find what state another test leaves behind for the graphics board or the dot printer.

## B90 - TDV 2215 CLEAR key: the ERROR lamp and the printer restart have nothing to act on in RetroTerm (open)

Read in the 2215 listing, 24 December 2026 (RetroCore DOCS TDV2215_ROM_U31_U32_disassembly.lst):

- CLEAR (FBh) is 24CF. If 5815 is set, 5815 := 0 and 013C runs (JMP 0999). 0999 clears the printer
  buffer 5DC0-5DF5 (0A6E) and programs the printer port again (OUT 18h, speed from 5F08/5F0A).
  Then, unless Clear Lamps is SYN, 35FB sends 08h to the keyboard through 004F, sets 5817 := 0
  and clears L1-L3 (3607). With SYN it only sends 08h through 004F.
- 08h is the ERROR lamp. 22E8 lights it (08h through 004C, 5817 := 1) when 5814 is set; 2340
  reads and clears 5814 on every pass of the main loop.
- 5814 is set by the handlers 22CA (vector 5C2C) and 22D1 (vectors 5C26 and 5C2A). 22CA also
  sets 5815. 5C2C is reached from the printer port receive code at 04EF-0524 when a byte from the
  printer (port 19h) is not XON or XOFF and the store at 114B returns with carry. While 5815 is
  set, the print loop 3F9A sends nothing.
- 5C26 and 5C2A were not followed to their interrupts. By the manual (6.5.3) they are the host
  line errors: overflow, parity.

So the manual's "clear the ERROR indicator and reinitialize printer routines" (6.3.6) is: put
out lamp 08h, and after a receive problem on the printer port, empty the printer buffer, set
the port up again and let printing go on.

Why nothing is built: RetroTerm has no ERROR lamp, no bytes from the printer back to the
terminal, and no parity or overflow on the host line (it is a socket). None of the conditions
that light the lamp or set 5815 can happen. To close it: either decide the lamp is never lit and
remove this from the plan, or build the printer return channel first. The TDV 2200's CLEAR was
not read for this.

## B89 - TDV 2200: CTRL with the number pad's own space key (D54) is not measured (open)

24 December 2026, measured on the 9 S firmware in RetroCore (Tdv2200NumberPadCtrlTests): CTRL with
every other number-pad key sends nothing in Numeric and in Function mode, and RetroTerm follows it
(TDV2200KeyRegistry.GetSequence, Tdv2200NumberPadWithCtrlSendsNothingTests). D54 has no PC key in
the RetroCore rig, so it was not pressed, and RetroTerm leaves it as before. To close it: press the
4580's D54 by its keyboard-line code in the rig, with and without CTRL.

## B88 - Ibm3287PrinterSessionHostTests.APrinterWhoseHostWentAwayPrintsAgainOnceReconnected failed once under the full fast gate (open)

24 December 2026, fast gate run: failed in 69 ms; alone it passed 3 times of 3. The gate printed
only its name, so the message was not kept. The test file had another session's uncommitted
changes at the time. Next: run the full fast gate with the whole output kept, read the message,
fix the cause.

## B87 - TDV printing: what the 24 December 2026 work left open (open)

Built that day from the TDV 2215 firmware (print_screen 3EF0, the row loop 3F1C, LOG 36D1, FF 2AC9;
`docs\spec\TDV1200\ROM\ghidra-command-lists.md`, "TDV 2215") and ND-12054-1 5.35
(`Tdv2215PrinterFollowsTheFirmwareTests`, `Tdv1200MediaCopyPrintsTheWorkAreaTests`). Left:

- **Where the 2215 firmware and its manual disagree, the firmware is followed.** 7.4.1 says an FF is
  sent before every hard copy; 3EF0 sends one only by the Printer Form-feed switch (4.2.15, default
  NONE). 7.4.3 says FF is never sent in LOG; 2AC9 sends FF to the printer after the row. 7.4.1 says
  only 20h-7Eh are sent; the row loop sends 7Fh as well (it blanks below 21h and from 80h).
- **The paper starts with an empty line.** The TDV 2200 and 2215 send a CR before the first row,
  as the firmware does. `HostPrintCollector` ends a line at a bare CR, as a printer with line feed
  after CR does, so the first line of the page is empty. A printer without that setting would print
  the first row on the first line. Which printer RetroTerm's paper copies is asked of Ronny.
- **The XON/XOFF around a hard copy** (7.4.1 Fig. 7.2) is still B86 (mode 67 not built).
- **The 1200's work area corners.** ND-12054-1 5.41 gives l1, c1 and l2, c2 as the upper left and
  lower right corners, and with Origin Mode the upper left one is home 1,1, so the corners are inside.
  `TDVWorkAreas.IsInWorkArea` (src\RetroTerm.Core\Terminal\Emulators\TDV\TDVWorkAreas.cs, lines
  70-80) treats the boundary rows and columns as outside, and `ShiftWorkAreaLine` in TDV1200Emulator
  follows it. Print screen uses the corners as inside (the manual). Not yet checked what else reads
  `IsInWorkArea`; not fixed.

## B86 - TDV 2200: modes 40, 42, 43, 67, 79 and 86, and the host XON/XOFF handshake, are not built in either program (open)

The 9 S firmware takes all of these through its mode table 91BA
(`docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md`, "SM / RM numbers" and the set-up table),
so a host can set them. Neither RetroTerm nor ndterm (RetroTermWeb) does anything with them today:
they are not in RetroTerm's TDV mode table (`TDVEmulatorBase.ModeTable.cs`), and ndterm reports them as
not carried out (`rt_report_mode` in `c/src/tdv_modes.c`). Each is left out for a stated reason:

- 40 Printer Code Format, 42 Printer Speed, 43 Printer Handshake (5F09), 79 Transmission Delay (5F32:
  None / 14 ms / 28 ms / 42 ms): they set the printer port and the line (parity and data bits, baud
  rate, the printer's XON/XOFF, a pause between sent characters). Neither program has a serial printer
  port or a timed line, so there is nothing for them to act on. Holding the value alone would only be a
  number nothing reads.
- 86 Display Type (5F1B: Normal / Inverse): no source says what Inverse looks like on the 9 S. To close
  it: measure CSI 86 h in the RetroCore rig (the video control output, not only the character cells).
- 67 Communication Handshake (5F30: Off / XON/XOFF / DTR) and the host XON/XOFF: the 2215 manual (4.3.5
  and 7.4) says the terminal sends XOFF when it cannot take input (a print screen without a print
  buffer, for one) and XON when it can again. On the 9 S that depends on the receive buffer levels; the
  handshake code at 3C1A is only read in part, and the levels are not read. To close it: read 3C1A and
  the receive interrupt's buffer counts, or measure a print screen with the handshake on in the rig
  once its printer port is wired.

Done in the same piece of work (23 December 2026), so not part of this entry: margin bell (54), Bell
set-up, key click (53; the TDV 2200 starts Off, measured), Printer Mode with LOG (69), Printer Form-feed (72, in RetroTerm too since 24 December), the CSI 5 i relay.

## B85 - TDV 2200 and 2215: the margin bell on a double-width line has no measurement (open, left out)

The margin bell on a single-width line is built in RetroTerm (`TDVEmulatorBase.CheckMarginBell`,
`TdvMarginBellTests`) and in ndterm (`margin_bell` in `c/src/tdv2200.c`, and the web version), from
the measurement of 23 December 2026 on the real 9 S firmware in RetroCore
(`Nuget/RetroCore.Machines.TDV2200/tests/Tdv2200MarginBellTests.cs`): one ring on the 72nd character,
none after CSI 54 h, again on the 72nd after CSI 54 l.

A double-width line is left out on purpose, because the two sources disagree and neither is measured:
the TDV 2215 manual 7.8.7 says "the bell will sound when position 32 of a double-width line is
entered", and `docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md` line 126 reads the 2200's
9542 as ringing at 41h = cell 65, character 33 (read, not run). Both programs ring no margin bell on
a double-width line today. To close it: measure ESC # 6 then 40 characters in the RetroCore rig, then
build what it shows in both programs, test first.

The same section of the findings (lines 129-130) also says the check is skipped when RAM 5DF9 bits
1-2 are both set, and calls that the manual's "high speed data transfer" as a GUESS; it is not
validated, so nothing is built for it.

## B84 - TDV 2200: ESC P T A / ESC P T C were written down as answering the host; the real 9 S firmware answers nothing (closed 23 December 2026, no code change)

`docs\spec\TDV1200\ROM\TDV2200-9S-FIRMWARE-FINDINGS.md` said ESC P T A ESC \ and ESC P T C ESC \
read the cell at the cursor and answer with three decimal digits, and the plan (T-B1c) called them
missing in RetroTerm and ndterm. Measured 23 December 2026 on the real firmware in RetroCore
(`Nuget/RetroCore.Machines.TDV2200/tests/Tdv2200ReadCellTests.cs`, with a count of every address the
8085 runs): U32 8C72 runs for each request and both readers run (13B7 the attribute, 1472 the
character), but the next byte is fetched with 21F1, which waits by taking over the NORMAL receive
vector 5800; ESC is a control byte and goes the other way, so 21F1 comes back with A = 00h, the check
for 1Bh at 8C8D fails every time, and 8B8C (send three digits) is never reached. The host gets no
byte and the screen does not change. The code at 8C72-8C9A was read by the retro-tdv session with
z80dasm; the measurement is what settled it.

RetroTerm and ndterm already answer nothing and change nothing; both now have a test that pins it
(`src\tests\RetroTerm.Tests\TDV\Tdv2200ReadCellTests.cs`, ndterm `c/tests/test_tdv.c` read_cell).
Neither test was seen red, since no code changed.

## B83 - TDV 2200: the PC number pad's ENTER cannot send ESC [ 81 _ in Numeric Pad Function Mode (open, 23 December 2026)

Fixed the same day: the other PC pad keys (NumPad0-9, Subtract, Decimal) typed their digits while the
host had set the pad to Function mode with CSI 80 h. The key mapper always asked the key table for
Numeric mode, and the window only handed pad keys to the mapper in VT application keypad mode. Now
the TDV 2200 reports the mode to the key path and the pad keys send the codes of the TDV-2200/9
User's Guide section 9.2 (A51 0 sends ESC [ 68 _, and so on) in state B; in state A (Extended Control
Mode off) they still type the digit, as 9.2 requires. Tests:
`src\tests\RetroTerm.Tests\TDV\Tdv2200NumericPadFunctionModeTests.cs`.

Still open: pc-keymap.json maps PC NumPadEnter to the 4580 ENTER key B54 (9.2: ESC [ 81 _ in Function
mode), but the generated `Tdv2200PcKeyMap.cs` has no entry for it, and the key path works on Windows
virtual-key codes, where pad ENTER and the main Return key are both 13. Avalonia does tell them
apart through `PhysicalKey.NumPadEnter`, which the canvas does not pass to the mapper. So PC pad ENTER
presses C13 Return and sends CR in every mode. Fixing it means carrying the physical key to the
mapper; not done.

## B82 - SidePanelTests.DoubleClickAndEnterNeverOpenASecondOneTheRowMenuDoes failed once in a full fast gate (open, 23 December 2026)

Failed once in the fast gate run after commit 0c158144 (11,593 passed, 1 failed, 1 skipped), while
another session's test run was going at the same time. It passed on its own the same day, and all five
SidePanelTests passed together. The failure message was not kept, so the cause is not known. Not
validated, only a place to look: the test makes a double click from two mouse clicks in a row, and
whether Avalonia counts them as a double click may depend on the time between them.
Run alone 40 times in a row on 26 December 2026 (net11.0 build, nothing else running): 0 failures, so
it does not fail on its own. Next: when it fails again in a full gate, keep the full failure message and
read it before any theory.

## B81 - TDV PAGE mode, STX/ETX/EOT, GRM erase, CLEAR and the lamps, NDVIDEO: what was done from the manuals on 23 December 2026, and what is left open

Done (plan items T-C1 to T-C5), each from a quoted manual line and, where it exists, the firmware:

- PAGE mode (2215 4.2.8, 2200/9 S firmware LF 257F and End of Line Wrap, ND-12054-1 5.33): a line feed
  or a wrap on the bottom line no longer rolls, on the 1200, 2200 and 2215, in 2115 mode too; RI on the
  top line no longer rolls down on the 1200 (5.62). `TdvPageModeTests`.
- TDV 2215 STX, ETX and EOT with Extended Control on (8.4, firmware ctrl_code_table 2973); STX blanks the
  drawn screen and keeps the text (8.4 "Blanks the screen without erasing the display memory"); EOT
  erases the whole row and goes to column 1 (8.4, firmware 29BF), in both states.
  `Tdv2215VideoAndEraseLineOutside2115ModeTests`, `TdvTextVideoAndGrmEraseRenderTests`.
- TDV 2215: a change of GRM by CSI 62 h / l erases the screen and homes the cursor (4.2.3, firmware
  "If 5F24 changed, the screen is cleared (0109)"). `TdvTextVideoAndGrmEraseRenderTests`.
- TDV 2215 CLEAR key: clears L1-L3 in BOTH and KEY, not in SYN (4.2.10, 6.3.6, firmware 24CF).
  `ClearLampsSwitchTests.TheClearKeyClearsTheLampsUnlessTheSwitchIsSyn`.
- TDV 1200 NDVIDEO, `CSI n DEL` (ND-12054-1 5.59): the parser takes DEL as the final byte on the 1200,
  1 hides the text picture (buffer kept), 0 shows it. `Tdv1200NdVideoTests`. See B36.

Left open, each with no source or outside these items:

- TDV 2200 STX/ETX, GRM erase, CLEAR and the lamps: FIXED 23 December 2026 from a measurement on the real
  9 S firmware (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt, cases 3 to 5; tests
  `Tdv2200OpenCasesFollowTheFirmwareTests`, each red first). STX switches the video off (VOF, 5E19 = 01,
  memory and cursor kept) and ETX back on, in states A and B; the picture is now blanked. CSI 62 l in
  state B erases the screen and homes the cursor (`TdvGraphicRenditionModeTests` pinned no erase and now
  pins the erase). Ctrl+CLEAR (keyboard code FBh, F54 with Ctrl) sends nothing and clears lamps 1-3 of
  the lamp byte with Clear Lamps Both or Key; SYN clears them with Both or Syn; lamp 4 never. The
  plain and shifted CLEAR (9B, BF) send ESC [ 58 _ and ESC [ 59 _ and clear nothing (already right).
  Still open on the 2200: the byte STX also puts in the latch to the graphics board (86h) is not
  modelled; what FBh does to the lamps while a privacy message is up is not measured (only the message
  is removed). FIXED 23 December 2026: SENDKEY takes `ctrl=true` (`SENDKEY F54 ctrl=true` is Ctrl+CLEAR,
  test `SendKey_CtrlClear_SendsNothingAndPutsOutLampsOneToThree`), and the 2200 has one lamp set:
  measured in RetroCore (`Tdv2200EnqAckNakLampTests`), ENQ, ACK and NAK set bits 0 to 2 of the same
  byte as CSI n S, and SYN clears them whichever lit them, so the 2115 handler now lights the message
  lamps on the 2200 and `KeyboardLights` reads them (test
  `EnqAckNakLightTheSameLampsAsCsiS_SoCtrlClearPutsThemOut`, red first). Not measured: the same on the
  1200 and the 2215, which keep two sets. The 2215 firmware's "Extended Control
  off and 5F24 = 2 sets 5F24 to 0" is not done.
- TDV 1200: the CLEAR key and the lamps; its manual has no mode 61. Not changed. On the 2215, whether
  CLEAR also clears the lamps while a privacy message is up (the 2EE9 path) is not read; only the
  privacy message is removed there.
- TDV 2215 with video off: `TDV2115CompatibilityHandler` still skips cursor moves, erases and rolls while
  STX is in force (`_videoOn` checks). 8.4 says only that the screen is blanked; whether the firmware's
  flag 5E26 gates anything else is not read.
- TDV 1200 in 2115 mode: ND-12054-1 chapter 8.3 says STX and ETX are "ignored" and lists ENQ, ACK, NAK
  and SYN as ignored; RetroTerm acts on all of them in 2115 mode on the 1200. Not changed here.
- TDV 1200 page mode: 5.9 (CR with CRLF on the last line, "CR is ignored") keeps the column-1 move here;
  the "parameter error" of 5.33, 5.60 and 5.62 is not latched.
- TDV 2215 VT on the bottom line in 2115 mode rolls the screen (`TDV2115CompatibilityHandler` 0x0B);
  8.4 says "No effect if already on the bottom line". Not changed here.
- TDV 2200: whether `CSI n DEL` ends a sequence (the 9 S CSI reader takes "a final byte (40h and up)",
  ghidra-command-lists.md, and drops finals not in its table) was not checked by a test against the spec
  suite, so the 2200 parser still breaks the sequence on DEL.

## B80 - TDV 2200: CR with the CRLF set-up, LF, a CR or LF right after ESC [, and CSI n X differed from the 9 S firmware (fixed 22 and 23 December 2026)

Measured on the real TDV 2200/9 S firmware in RetroCore, 22 December 2026:
docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt. Tests:
src\tests\RetroTerm.Tests\TDV\Tdv2200CrLfSoAndEraseFollowTheFirmwareTests.cs (one per case, 22 results).

Fixed, each test red first:
- A received CR with the Carriage Return set-up at CRLF (CSI 32 h) now goes to column 1 of the next row,
  in state A and state B, and an echoed RETURN the same way (Q1 b, c, e). RetroTerm's CR never moved down.
- A received LF keeps the column whatever the set-up (Q1 d). RetroTerm's base returned the carriage under
  mode 32/20 set; the TDV 2200 now overrides that (LineFeedReturnsInNewLineMode). Tdv2215AnsiModeTableTests
  watched LF for mode 32 and now watches CR, as measured.
- State B: a CR or LF straight after ESC [ does nothing and ends the sequence, so "41 42 1B 5B 0D 31 6D 41"
  shows A B 1 m A (Q1 d).
- CSI n X erases over the end of the row into the next and stops after row 25, column 80 (Q3).

Already matched, kept as tests: the RETURN key sends 0D in both states; CR with the CR set-up; CSI 32 h/l
send nothing and leave the cursor; ESC [ 1 m in state B; state A ESC [ drawn as text ('[' as cell 02/40);
the state A SO block (marks 11/0F, the rest of the screen attribute 01, E at column 5).

Only for the TDV 2200: the 2215 and 1200 are unchanged (nothing measured on them).

Fixed 23 December 2026, measured on the same firmware (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt,
cases 1 and 2; tests src\tests\RetroTerm.Tests\TDV\Tdv2200OpenCasesFollowTheFirmwareTests.cs, red first):
a CR or LF after a parameter (ESC [ 1 CR, ESC [ 1 LF, ESC [ 1 ; CR) also does nothing and ends the
sequence, in the CR and CRLF set-ups ("41 42 1B 5B 31 0D 6D 41" shows A B m A, cursor col 5). CR with
CRLF on row 25 rolls the screen in Roll mode and does not in Page mode (CSI 47 h), the cursor at row 25
col 1 both ways; RetroTerm already did both, now kept as tests. Still not measured: a CR or LF after an
intermediate byte inside ESC [; it goes the ordinary way.
Odd line in the measurement, not acted on: with Echo Internal the A key (C1) sent 16h and drew nothing.

## B79 - Tektronix ESC ENQ: the status byte is 68h, which the 4014 manual does not allow (fixed, 22 December 2026)

`Tek4014Emulator.IdentificationStatusByte` is 68h. The 4014 user manual, "Status Byte
Definition" (REV. C, January 1977, `docs/spec/Tektronix/4014-um.pdf`), numbers the bits 1
(lowest) to 8: bit 7 always 0, bit 6 always 1, bit 5 hard copy unit (0 = ready), bit 4 vector
(1 in graph mode), bit 3 graph mode (0 = graph mode), bit 2 margin 2, bit 1 auxiliary unit (0 =
connected). 68h has bit 7 (40h) set. With no hard copy and no auxiliary unit the byte is 35h in
alpha, 37h at margin 2, 39h in graph mode. The TD720 board ROM, routine 07BA, sends 35h in text
mode as well (`docs/spec/TDV2200/TDV2200-GRAPHIC-OPTION-TD720.md`).

Where 68h came from: `docs/spec/Tektronix/nd-graphic-terminal-analysis.md`, "Example valid status
byte", with its bits counted from 0. The ND test program graphic-term-b00 it analyses only stores
the byte and checks that 7 bytes came. Ronny decided on 22 December 2026: the manual, in C and C#.
The C library (RetroTermWeb `c/src/tek4014.c`, commit 2ac203c, test `tek4014_status_byte`) does
it already. Not touched here: the DECTEK (xterm/VT340) answer of B72, which has its own source.

Fixed: `Tek4014Emulator.CurrentStatusByte` builds the byte from the terminal's state (graph mode
from the plotter, margin 2 from `ActiveMargin`). The manual ties the margin bit to no mode, so graph
mode at margin 2 gives 3Bh, as the C library does. Tests in `Tek4014EmulatorTests`:
`EscEnqInAlphaAtMarginOneSendsStatus35h`, `EscEnqInAlphaAtMarginTwoSendsStatus37h`,
`EscEnqInGraphModeSendsStatus39h`, `EscEnqInGraphModeAtMarginTwoSendsStatus3Bh`, and
`EscEnqAnswersWithFiveBytesAndNoModelIdentification` changed from 68h to 35h. All five failed on the
old code (each read 68h) and pass with the fix.

## B77 - TDV 2200 light pen: one tab reported every hit at the top-left corner (closed, not reproduced, 13 December 2026)

Test server, graphics menu K, on a TDV 2200 tab opened over MCP, hits made with MOUSECLICK (right
button) at three points across the picture. All three reports were `@  8+` on the wire (trace ids
62456, 62471, 62486), that is x 0, y 779: the top-left corner, the place a pointer at surface 0,0
gives. Three later runs of the same steps on new TDV 2200 tabs reported the right points
(132,644 / 512,388 / 894,109), with and without screenshots taken before the clicks, so it is not
reproduced and the cause is not known. The tab that failed was later cut off by a test server
restart, so it could not be tried again.

Not known (a guess, not checked): whether the failing tab differed in having been opened while
another tab was selected, or in its canvas not yet being laid out when the pen started. Earlier the
same night an RetroTerm process ended with no crash.log entry and no Windows event (around 01:10);
nothing ties the two together.

`OnATdv2200AClickIsTheLightPenHit` now checks the position of the hit, by a real click and by
MOUSECLICK, so a wrong place fails it; it passes, which matches the later runs, not the first.
Next step when it is seen again: TRACEREAD on that tab, and read the canvas's scale and offset.

Closed 13 December 2026 by Ronny: he may have been using the app at the same time and upset the run; not reproduced, so left alone. Reopen if it is seen again.

## B72 - xterm/VT340 Tektronix mode (DECTEK): no Tektronix ESC command worked, and ESC c reset the terminal (partly fixed 10 December 2026)

Found 10 December 2026 from the same vttest grid trace (ubuntu18, xterm tab). In DECTEK mode
`TerminalEmulatorBase.ConsumeGraphicsByte` hands only the coordinate stream to the shared plotter;
every ESC sequence goes to the ordinary VT parser. So:

- ESC c (Tektronix short-dash line style, sent between vttest's grid lines) runs RIS
  (`TerminalEmulatorBase.cs` line 2182 -> `ResetToInitialState`, which sets TektronixMode false at
  line 1541): the terminal resets and leaves Tektronix mode in the middle of a picture.
- ESC ETX (xterm: "Switch to VT100 Mode", `docs\spec\DEC\xterm-ctlseqs.txt` line 3312), which vttest
  sends to come back to its menu, is logged as unrecognised, so the menu is written to the Tektronix
  screen and the window stays blank.
- ESC FF (erase), ESC ` and ESC a-g (line styles), ESC 8 to ESC ; (character sizes), ESC ENQ, ESC SUB,
  ESC ETB and ESC / 0-2 d do nothing or the VT thing. `Tek4014Emulator.HandleExecute` (lines 206-261)
  and `HandleEscapeSequence` (351-409) have all of them, but only for the 4014 terminal.

The fix belongs in one place shared by both (CLAUDE.md "one behaviour, one place"), not a second copy
in the base class. ESC ETX is xterm's own; a real 4014 ignores it (same document, line 3295), so the
4014 terminal must not take it.

**Fixed 10 December 2026:**

- ESC ` and ESC a-g are the vector patterns in DECTEK mode too (DEC VT330/VT340 Graphics Programming,
  EK-VT3XX-GP-002, "Select Vector Patterns", page 215). The table is `TektronixEscapeTable`, now used
  by both terminals. `DecTekModeTests.AHardResetTakesTheModeWithIt` said ESC c resets in this mode;
  the manual says it is short dash, and the test is rewritten to it
  (`InTektronixModeEscCIsTheShortDashPatternNotAReset`).
- ESC FF erases the Tektronix screen; ESC ETX goes back to the VT terminal (xterm only).
- A fourth fault found on the way: CSI ? 38 h in the middle of a network block left the rest of the
  block to the text parser, so the coordinates that followed were never drawn. Entering the mode now
  stops the parser, as printer controller mode does.
- `DecTekVttestGridTests`, built from the recorded vttest bytes: each of the three behaviours, taken
  out on its own, turns its tests red.

- ESC ENQ answers in DECTEK mode, exactly as the 4014 terminal does (status 68h, then the GIN
  position, through the same GinRouter). A second live run showed vttest sends CSI ? 38 h, ESC FF, BS,
  ESC ENQ and waits for that answer before it draws; without it the window stayed empty.
  `DecTekVttestGridTests.EscEnqInTektronixModeAnswersWithFiveBytes`, red without the answer. Which
  position belongs in the answer (the beam or the cross-hair) is NOT verified, for either terminal.

**Character sizes done, 10 December 2026:** text written in DECTEK mode goes into the picture at
the alpha cursor (TektronixAlphaCursor, TektronixTextLayer), in the size in force, drawn with the
tab's own font scaled to the cell height (Ronny's choice that day; the 4014's own character shapes
are not available). PAGE and the VT340's erase-all clear it with the vectors.
TektronixTextLayerTests and TektronixGinMouseTests.TheFourTektronixSizesAreDrawnIntoThePicture
(dectek-text-four-sizes.png looked at). **Still open:** ESC ETB, ESC CAN and ESC / 0-2 d (writing
modes); the Tektronix 4014 terminal (Tek4014Emulator) still lays text into its grid at one size
at a time.

## B71 - Tektronix: GS BEL xy moved instead of drawing, so vttest's grid was empty (fixed 10 December 2026)

Found driving vttest 20251205 (menu 11.8.6, "Draw a grid") on ubuntu18 in an xterm tab: the screen
stayed empty. The wire trace showed every grid line as GS, start, GS, BEL, end. Tektronix 4110/4120
Command Reference (070-5141-01, page 7-13): "A BEL in vector mode sets the move/draw flag to draw, so
that GS BEL xy causes a vector to be drawn". RetroTerm passed BEL on as a bell only, so both points
were moves. Fixed in TektronixVectorDecoder.BellDrawsNextVector, on for Tek4014Emulator and the
xterm-style Tektronix mode (TerminalEmulatorBase), OFF for the TDV 2200 board, whose drawing loop
only passes BEL on as the bell (board ROM 067141, 0252 -> 0EF9, link byte 85h). TektronixBellDrawsTests,
built from the recorded vttest bytes: red with the draw line removed, green with it.

## B76 - RetroTerm crashed drawing the screen when vttest started its Tektronix test (fixed 10 December 2026)

crash.log, twice: IndexOutOfRangeException in TerminalRenderer.StoreCells, the moment vttest 11.8.6
sent its screen-size requests on an ubuntu18 VT340 tab. The renderer holds one of three published
frames for a whole draw; the pump skipped only the frame last published, so two publishes during one
draw (a resize, then output) rewrote the frame being drawn at the new size. FrameHandoffTests showed
it (the held frame went from 80 to 132 columns) before the fix. Now a reader holds its frame
(AcquireFrame, ReleaseFrame), the pump skips held frames and adds one when all are held. The same
vttest run live did not crash afterwards. Not proved: that this was the only cause.

Found in the same live runs and fixed: on a VT340 the arrow keys in a pick went to the host instead of
moving the cross-hair (EK-VT3XX-GP-002 page 228, one pixel, ten with shift), and the cross-hair did
not start at the centre (page 227); and LOCALKEY pressed keys without releasing them, so with
auto-repeat off (vttest sends CSI ? 8 l) every repeated press was dropped.

## B75 - xterm/VT340 Tektronix mode: lines drawn between mouse clicks landed a quarter of the way to the click (fixed 10 December 2026)

Ronny's report, through the RetroCore session: vttest 11.8.6.4 (mouse clicks, drawing lines between) on
ubuntu18 drew in the wrong place. The click itself was right (TektronixGinMouseTests
.AClickOnADrawnPointReportsThatPoint finds a drawn cross in the rendered window, clicks it and gets its
own position back). The fault was ESC ENQ: vttest works out its scale from ESC ENQ after ESC FF BS and
after ESC FF LF (tek4014.c, tek_get_screensize); RetroTerm reported the cross-hair, x 0 y 779, to both,
so vttest used scale 1 and drew 10-bit clicks as 12-bit points. Now the answer is the 4014 beam and
alpha cursor (TektronixAlphaCursor, xterm 406 Tekproc.c rules): live, vttest logs "screensize 726,1022",
"scale 4.2", as on xterm. Also done the same day, XTERM only, from xterm 406 Tekproc.c CASE_REPORT: the
status byte is 34h (36h in margin 2), and ESC ENQ while a pick is waiting ends the pick and sends the
cross-hair position with no status byte. Still open: on the VT340, the status byte (EK-VT3XX-GP-002
page 212 says "status information" without giving it; 68h is kept, unverified) and GIN, during which
the manual says all host input is held back until the pick ends (pages 212 and 220; not built, ESC ENQ
still answers at once); the 4014 manual's own margin rules (no text layer).

## B74 - XTERM terminal: the Tektronix picture is erased by a VT erase; on a real xterm it is a separate window (fixed 11 December 2026)

Live, 10 December 2026: vttest 11.8.6 test 5 draws its grid, then at once sends US, ESC ETX, CSI 2 J and
its menu. RetroTerm draws the Tektronix picture under the text for every terminal, and erase-all
(HandleEraseInDisplay mode 2) clears the planes, so the grid is gone a moment after it was drawn.

- **VT340: right.** Text and graphics are one bitmap on a VT340, and erase-all takes both.
  `DecTekVttestGridTests.OnAVt340CsiTwoJAfterEscEtxErasesTheGridWithTheText` pins it.
- **XTERM: wrong.** xterm manual, DESCRIPTION: the VT and Tektronix screens "each have their own window
  so that you can edit text in one and look at graphics in the other", and "both windows may be
  displayed at the same time"; "The active window can be chosen through escape sequences". The Tek
  window is erased by ESC FF (PAGE) or the tek-page and tek-reset actions (ctlseqs, "Tektronix 4014 Mode";
  manual, MENUS). Nothing in CSI 2 J (ctlseqs, ED) mentions the Tek window.

Seen by Ronny, 10 December 2026: gnuplot (~/gnu.sh on ubuntu18) in a real xterm, run from WSL over SSH,
opened a SEPARATE window titled "tektronix(Tek)" holding the plot, beside the VT window. Decided the
same day: XTERM tabs get the picture beside or over the text, kept until the host erases it in
Tektronix mode. The TDV 2200 is different and stays so: the physical terminal has no room for a
second window; it switches to graphics, draws what is sent, and waits for a key before going back to
text (Ronny, same day). The wait is NOTIS-BG's, not the terminal's: TDV2200-GRAPHIC-OPTION-TD720.md,
"Switching between text and a chart" (wire captures, 5 December 2026).

**Fixed, 11 December 2026 (Ronny chose "Separate pop-out window").** An XTERM tab that enters
Tektronix mode (CSI ? 38 h) draws the Tektronix picture and its text on a picture of its own
(`TerminalEmulatorBase.TektronixGraphics`), shown in a window of its own titled "<tab> - Tektronix"
(`Views/TektronixWindow.cs`). The window opens the first time the tab enters the mode, takes the
tab's colours, sends its keys to the same session, holds the cross-hair and mouse picks, and closes
with the tab. The tab draws only its VT text. ESC FF erases the Tektronix window and leaves the VT
text; CSI 2 J erases the VT text and leaves the Tektronix window. Script and MCP:
`ui.tab.tektronix open=true|false`. A VT340 is unchanged: one screen for text and picture.
`TektronixWindowTests` (6 tests, four of them red with the split or the theme hookup broken, the
open-on-entry one red with its check broken).

Not verified: whether a real xterm shows the Tek window again by itself when the host re-enters
Tektronix mode after the user closed it. RetroTerm opens it again on each entry into the mode.
## B73 - Tektronix GIN reports: the four position bytes were in the wrong order with the wrong tags (fixed 10 December 2026; ND form left at X first by Ronny's decision, 13 December 2026)

**Fixed, 10 December 2026.** Settled live with vttest 11.8.6 test 3 on ubuntu18: the cross-hair at the
top-left, a key pressed, vttest printed "key: 120 (0,779)". vttest's tek4014.c reads x from bytes 1-2
and y from bytes 3-4 (`new_x = tek_coord(report, 1); new_y = tek_coord(report, 3);`, five bits each)
and prints `(new_y, new_x)`, so it had decoded x=779, y=0: the opposite corner. `TektronixGinEncoder.Encode`
now sends lead, HiX, LoX, HiY, LoY, every byte 20h-3Fh, as the manual says. Three sources agree: the
4110 manual, vttest/xterm and the TDV 2200 board ROM. `TektronixGinPickTests.ACrossHairAtTheTopLeftDecodesAsVttestReadsIt`
is red with the old order and green with the new. `GinRoutingTests` were changed to the manual's layout.

**Still open:** `EncodeNorskData` (the ND graphic terminal's seven-byte answer) keeps the old layout,
HiY LoY HiX LoX with tags 60h/40h, because nothing verified says what an ND sends. The 4014 user
manual's GIN section, once OCR'd, and the ND test program's parser read first-hand, decide it.

The original finding:

`TektronixGinEncoder.Encode` sends lead, HiY, LoY, HiX, LoX, with LoY tagged 60h and LoX 40h (the
host-to-terminal vector order). Two primary sources read on 10 December 2026 say otherwise:

- 4110/4120 Series Command Reference (070-5141-01, page 7-335), the 4010 GIN report: "4010-xy-report
  = HiX-report LoX-report HiY-report LoY-report", and "These are all seven-bit ASCII characters with
  high-order bits "01"", so X FIRST and every byte 20h-3Fh.
- TDV 2200 graphics board ROM 067141 (B69): the light-pen report sends x then y, each as bits 5-9
  plus 20h and bits 0-4 plus 20h.

What the encoder is pinned to: `docs\spec\Tektronix\nd-graphic-terminal-analysis.md`. Its "Encoding
example (cursor at X=512, Y=390)" was WRITTEN by the analysis, not recorded, and the ND test program's
parser it describes masks each byte with 1Fh, so the tags never mattered to it. Its claim that the
host reads Y first comes from another session's Ghidra reading of graphic-term-b00.test and has NOT
been checked here.

**Checked 13 December 2026 in Ghidra (graphic-term-b00.test, ram:c751-c776): the program does not
say.** The bytes were stored masked with 7Fh; the code then stores `(b1 AND 3E0h) OR (b2 AND 1Fh)` and
`(b3 AND 3E0h) OR (b4 AND 1Fh)` with no shift, so on a 7-bit byte the 3E0h mask keeps only the tag
bits, not coordinate bits, and no X or Y is named. The function then loads the byte count and leaves
through 6910h; nothing in it reads the stored words back. This is the ESC ENQ identify answer, not
the pick; the pick is decoded by 696Ah in the run-time library, which is not in this file. So the
analysis document's "Y first" and its tags 60h/40h are interpretation, not code. The order stays
the one the 4014 manual (page 3-31, X first), vttest/xterm and the TDV 2200 board ROM agree on, which
is what RetroTerm sends. Closing the ND form would need the TP-LIB routine at 696Ah or a capture
from a real ND graphic terminal. Ronny decided 13 December 2026: leave it, X first stands. The 4014 user manual (070-1647, `docs\spec\Tektronix\4014-um.pdf`) is a scan with no
text; Ronny is OCR'ing it, and its GIN section decides what the 4014 terminal sends.

Affects every GIN report: the ESC ENQ status reply and the B70 picks on the 4014 terminal and in DECTEK
mode, and the ND graphics module. Not changed until the order is settled.

## B70 - Tektronix GIN: no mouse click or key ever reaches the cross-hair (mostly fixed 10 December 2026)

Fixed 10 December 2026:
- The 4014 terminal: while ESC SUB waits, the cross-hair follows the mouse, a click moves it (a real
  4014 has no mouse), and a typed key ends the pick: the key, then four position bytes, then the
  cross-hair comes down. No end mark follows, xterm's default ("ginTerminator ... The default is
  "none"", xterm manual).
- xterm/VT340 Tektronix mode (DECTEK): ESC SUB arms GIN and draws a cross-hair on its own plane; the
  cross-hair follows the mouse; buttons one, two and three end the pick with l, m and r (L, M, R with
  Shift), high bit set, as the xterm manual's "Tektronix Pointer" section and gin-press bindings say;
  a key ends it too. ESC ENQ no longer cancels a waiting pick; leaving the mode does.
- `TektronixGinPickTests` (7) and `TektronixGinMouseTests` (4, through the real canvas, with the PNG
  `dectek-gin-crosshair.png`): 4 and 3 red without the ESC SUB case and the click hook.

Still open:
- The position bytes' order: fixed under B73 (X first).
- After a pick the 4110 moves the beam to the cross-hair and enters alpha mode (070-5141-01 page 7-71);
  not modelled (the vector decoder has no way to set the beam from outside).
- Fixed 11 December 2026: the VT340 holds back all host data while GIN is up ("the terminal buffers
  all host input until you leave GIN mode", EK-VT3XX-GP-002 page 220) and acts on it after the pick
  report. `AVt340HoldsHostInputBackUntilThePickEnds` red without it. xterm still acts on host data at
  once: what a real xterm does is not checked.
- What a VT340 sends for a mouse button in Tektronix GIN is not verified; DECTEK follows xterm.
- `NorskDataGraphicsModule.ShowCrosshair` (the ND graphics terminal) is still not wired to the mouse.

Original finding:

Found 10 December 2026 while preparing vttest's Tektronix menu, whose two mouse tests need it.
`Tek4014Emulator.EnterGinMode` and `MoveCrosshair` and `NorskDataGraphicsModule.ShowCrosshair` exist,
but nothing in `src\RetroTerm.Desktop` calls them (searched for every caller of `MoveCrosshair(` and
`TryBuildReport(`: the only report built is the ESC ENQ status reply). So a host that asks for a GIN
pick (ESC SUB on a 4014) waits for ever: the mouse does not move the cross-hair and no pick is sent.

## B69 - TDV 2200 graphics board: the light pen, read in board ROM 067141 (built 10 December 2026; two parts open)

**Built 10 December 2026**, the ROM read again first (0379 sends final 71h to 0394, which stores p in
F0A9 through 1BC6 only when it is 0 or 1; 02E4 picks 1EB1 when F0A9 is not 0; 1EF6-1F19 the report;
1C70 the text point back). ESC " 1 q selects the pen, ESC SUB waits for a hit with no cross-hair, the
keys still go to the host, host bytes are held and read after the hit, and a mouse click on the
picture is the hit: '@', x, y (Tektronix units, or dots with ESC " 5 ; 1 h), the end bytes.
Td720LightPenTests (3, the hit test red with ESC " 1 q not stored) and
TektronixGinMouseTests.OnATdv2200AClickIsTheLightPenHit. Still open: the line drawn after a hit with
ESC " 16 ; 1 h (0811, start point not read), and tracking, which the firmware does not do (a host
follows the pen by sending ESC SUB again); a test-server page.

Read in Ghidra on 10 December 2026 (program /TDV2200-graphics, U61). What the HOST sees:

- **Choosing it:** ESC " 1 q stores 1 in F0A9 (0394; 0 or 1). ESC SUB then runs 1EB1 instead of the
  keyboard cross-hair 1BF7 (02E4-02F0). RetroTerm ignores ESC " q today (TDV2200Emulator, ESC SUB
  case).
- **No pen fitted:** 1EB1 first calls 0D99 (IN 20h, bit 4). When that bit is 1 it jumps to 1BF7, so
  a board with no pen gives the keyboard cross-hair.
- **While waiting:** no cross-hair is drawn, no 81h is sent (so the keys still go to the host), and the
  loop 1F1C reads no host bytes, so CR, ESC ENQ and ESC FF do not end it. Only a pen hit does.
  1F7E writes 40h to port C0h; 1F31-1F7D follow the pen switch (IN 20h bit 2) with 10-tick timers and
  set and clear port 00 bit 6 (0D89, 0D91). What bit 6 drives is not known.
- **A hit:** 0DB0 (IN 20h bit 3) reads the 6845 light-pen address (R16, R17 through ports E0h/E1h)
  and port 60h, and 1F93-20A4 turn them into a board dot (F005 x, F007 y). 1EC6-1EF4 take two
  readings and start again unless both are equal.
- **The report to the host (1EF6-1F19):** 0D91; 080B (F059 set: the following printable bytes are
  skipped, as after every reply); the byte at F324, which only 1F8C writes, always 40h ('@'); then
  0741: x and y, each as (bits 5-9) + 20h and (bits 0-4) + 20h, in Tektronix units through 0B65/0B9B
  unless ESC " 5 ; 1 h is in force (then dots); then 0764, the end bytes F0A7 and F0A8 (CR and nothing
  after a reset). So: 40h XH XL YH YL CR, the keyboard pick's form with '@' as the key.
- **After it:** the hit point goes into F018/F01A; with ESC " 16 ; 1 h (F060) 0811 draws a line (from
  where is not read); 1C70 puts the board's text point F014/F016 back and returns to the idle loop.

Not read: the x and y arithmetic in 1F93-20E5 in full (not needed when the mouse gives the dot
directly), the start point of the F060 line, and what the write of 0 to address 0000 at 1EBB does.
Ronny, 5 December 2026: a mouse click on the picture is the pen hit. To build: ESC " q, the
1EB1 branch, a click on the picture handed to the board as a dot, the report above, a unit test from
these bytes, and a test-server entry that sends ESC " 1 q ESC SUB and shows the reply.

## B68 - TDV 2200: RetroTerm's ROM font differs from the 9 S character ROM in 28 glyphs (FIXED 9 December 2026)

**Fixed 9 December 2026:** the 28 glyphs were rewritten from the U63 dump, dot pictures in the comments too; all 1018 glyphs of FontTDV2200 now equal U63 at 16 times n (checked against the dump, 0 differ). Tdv2200FontMatchesCharacterRomTests pins the 28 to the ROM bytes: 28 red before, 28 green after.

Found 9 December 2026 by comparing FontTDV2200 glyph n with character-generator ROM U63 (965115 -2-)
at 16 times n. They differ at 100h, 13Ch-13Fh, 17Fh, 1A2h, 1ACh, 1B3h, 1BCh and 2E0h-2F1h. Where the ROM
has a letter or a symbol the font has a placeholder grid of dots: 13C-13F are the Icelandic Ð Þ ð þ in
the ROM, which the Icelandic nationality uses for @ [ ` {, so those show as grids. 100h (# on page 1,
used for # in Norwegian) sits one row lower in the font. Where the font came from is not known; the fix
is to take those glyphs from U63.

## B67 - TDV 2200: the PC Windows key does not press FUNK, as pc-keymap.json says (decided 8 December 2026: left to Windows)

**Decided by Ronny on 8 December 2026, asked twice** (another session reported the opposite answer; he
confirmed this one): the left Windows key is left to Windows and keeps opening the Start menu. RetroTerm
sends nothing for it, and FUNK is reached with Alt+U, which the same map also gives it. The two cases
below are taken out of the byte check, and Tdv2200PcKeyMapBytesTests.TheWindowsKeyIsLeftToWindows
records the decision. What was found:

Found 8 December 2026 by Tdv2200PcKeyMapBytesTests, which presses every PC key of the shared spec's
key map through RetroTerm's real PC key path and compares with the bytes keys.json measured. Two
cases are red:

- `ThePcKeySendsWhatTheFirmwareSent(index: 88, pcModifier: "none")`: LWin should send FUNK (G51),
  ESC [ 42 _; RetroTerm sends nothing.
- `ThePcKeySendsWhatTheFirmwareSent(index: 88, pcModifier: "shift")`: Shift+LWin should send
  ESC [ 43 _; RetroTerm sends nothing.

The cause: a key binding in RetroTerm is a key plus modifiers, and the Windows key is a modifier key on
its own, so TDVKeyBindingConfiguration.SetDefaults leaves it out. Pressing it alone also opens the
Windows Start menu when it is released, unless the app takes the key first. Whether RetroTerm should
take the Windows key at all is not decided. The entry comes from the nd-120 terminal's map.

## B66 - TD720 board hard copy: the picture is drawn; the printer's own text and the main board's side are not (open)

Found 8 December 2026 while building the board's hard copy (ESC ETB and ESC " 14 ; y1 ; y2 h, read in
board ROM 067142: 2737, 2749, 25E1, 2875, 2924; Td720HardCopy). The board sends ESC A 8, then for every
band of 8 dot rows LF ESC K n1 n2 and one byte per column, then CR LF. RetroTerm now hands exactly those
bytes to the terminal's print sink as one job. Open:

- Built 8 December 2026: EpsonDotPrinter (a 9-pin ESC/P printer: ESC K, ESC A, CR, LF, from the EPSON
  ESC/P Reference Manual C-183, C-58, R-62, R-68) draws the dots; the picture is shown in Printed Files,
  drawn in the PDF and saved as a PNG beside the text file. The sheet is 720 x 344 dots: the board's LF
  before the first band feeds 8 rows. Still open: the printer has no font, so text bytes mixed with a
  picture move the head and print nothing (which printer the TDV 2200 was sold with, and so its font,
  is not known); any ESC command but K, A and [ is skipped as ESC and one byte. The board's copy
  itself sends only ESC A, ESC K, CR and LF, so neither affects it.
- Fixed 9 December 2026: the tractor-paper PDF and preview draw the picture too, from the first print
  line, as ink on the paper so the pale bands show through (HardCopyPictureOutputTests, three tests;
  two red before the fix, the band test red with the ink drawn over the paper).
- Where the bytes leave the terminal is not fully read: the main board writes them through port 18h
  (U93 0D4E, reached from 00B2), not the host line at port 00h, and drops them while its flag 5818 is
  set. Which connector port 18h is, and what sets 5818, is not read.
- After the copy the board sends 88h to the main board (2797). The main board's table 9729 has eight
  entries (80h-87h); what 88h does is not read.
- Between printed lines the board checks for a byte from the main board (0C93) and stops the copy when
  handling it sets F013. RetroTerm makes the copy at once, so nothing arrives in the middle.
- ESC " p1 ; p2 ; p3 ; p4 n with p4 of 4 or more makes the board loop for ever (041B jumps back to
  040C). RetroTerm ignores p3 and p4.

## B65 - TD720 board: the graphics-text mark does not blink on screen, because the board's tick rate is not known (open)

Found 7 December 2026. The board's blinking graphics-text mark is built (NorskDataGraphicsModule.BoardTick
and BoardByteArrived, read in board ROM 067141: nine dots inverted at the text point, the first flip 2
ticks after the board takes the text or after any byte, then one every 20 ticks, taken away by every
byte). A tick is one NMI, which the handler at 0D3E counts. What drives the NMI, and so how fast the
mark blinks, is not in the ROM: RetroCore's Td720GraphicsBoard takes the NMI from outside, and
RetroCore's TDV2200Machine feeds it the main board's frame tick and marks that as an assumption. So
nothing in RetroTerm calls BoardTick and the mark never shows. Closing it needs the NMI source: the
board's schematic, or a measurement on a real TDV 2200 (time between two flips of the mark).

New lead, read 11 December 2026 (board ROM 0DF3-0E2D): at start-up the board times the NMI against its own
processor. It waits for one NMI, sets F048 = 2 and counts turns of a 49-cycle loop (0E02-0E0A: 16 + 4 + 4 + 7
+ 6 + 12 Z80 cycles, counted from the code) until F048 reaches 0, so the count is two NMI periods. It then
picks one of three screen timings by that count: below 0838h (2104), 0838h-0874h (2104-2164), or above. CORRECTED
the same day: the two bounds only split the count into three bands, so they do NOT say the NMI period is
near 51 500-53 000 Z80 cycles (2104 x 49 / 2 and 2164 x 49 / 2); a count anywhere below 2104 or above 2164
is just as valid. One NMI period in seconds is that number divided by the Z80 clock; with the clock known the
blink (20 ticks) follows. GUESS, NOT VALIDATED: a 2.5-2.6 MHz clock would make the NMI a 50 Hz frame tick, a
3.1-3.2 MHz clock a 60 Hz one. The board's crystal is still needed. Checked 11 December 2026: the TDV 2200 service manual in docs/spec/TDV2200/OCR (TDV-392894-0) has the main
board and the display memory synch board (20 MHz crystal) but no graphics board, so it does not give it.

Part done, 11 December 2026: Ronny chose a 50 Hz tick until the crystal is known. TDV2200Emulator is now an
IPeriodicTickSource (20 ms, marked ASSUMPTION in the code), and TerminalSession runs its tick on the session
thread and publishes a frame when the mark or the cross-hair flips. Tdv2200TextMarkTests
TheTerminalsClockTicksTheBoard is red with the tick taken out, green with it. Stays open for the real rate.

Photo of the board (Ronny, 11 December 2026; Digital Engineering "Retro-Graphics", 1984, S/N 0974, ROMs
067141 92AF at U61 and 067142 229C at U53): there is NO crystal on the board. Read from the photo: the
processor is an SGS Z8400BB1 (Z80 CPU), the display controller a Hitachi HD46505RP-2 (HD6845P). So the
clock comes from outside the board - the ribbon cable J2 to the terminal, or the part with a white label
in the top-right corner, which the photo cannot read (light reflection). The Z80's speed grade from the
marking and where the clock comes in are NOT VALIDATED.

Photo of the main board (Ronny, 11 December 2026; "TDV2200 S MAINBOARD", level 3, week 50 of 1985, ROMs
965090-24 and 965094-24): two crystals in metal cans, one beside the 8085 at the top left and X2 at the
right-hand edge, next to the TMS9937 video controller. Neither marking can be read in the photo. Which one
(if either) reaches the graphics board through its cable is not known.

Service manual TDV-392894-0 (Ronny, 11 December 2026; the PDF is in the sintran.com mirror, library/libother):
its schematics are of the ORIGINAL TDV 2200 mainboard (drawing 961041, 1980: 8085 and a CRT 5027), not the
2200/9 S board above (TMS9937), and it has no graphics board. Read on its sheets: the 8085 crystal is
4.9152 MHz (sheet 1, so the 8085 clock out is 2.4576 MHz) and that clock goes out on the extension
connector W10 pin 5 (CLK, page 35, with the address, data and control buses); the CRT clock crystal X2 is
20.2752 MHz (sheet 3). GUESS, NOT VALIDATED: if the graphics board takes its Z80 clock from that CLK, it runs
at 2.4576 MHz; a 50 Hz NMI would then give a start-up count of about 2006 (below 0838h, the first band).
Whether the 2200/9 S board uses the same crystal and the same connector is not known.

The same ticks drive the board's cross-hair (ESC SUB, built 7 December 2026): it blinks every 20 ticks
when ESC " 12 ; 1 h is in force (F04A), and the step of a held arrow starts at 1 again once 5 ticks have
passed without a press (F048 = F05F = 5). Without ticks the cross-hair never blinks, and an arrow pressed
again after any pause still takes the grown step.

## B64 - TD720 board: dots outside the 720 x 336 picture are dropped (open)

Found 7 December 2026 while building the board's own picture (docs\PLAN.md T7). The board's memory holds
rows of 768 dots (96 bytes, ROM 0A07-0A11) in four banks, and its routines add a column offset (F2BB,
set at start-up by 0E2D from the screen timing) and write row 335 - y with no bounds check in the line
walk (0811-0972). So a dot with x past 719, or with y below 0 or above 335 (possible when coordinates
are dots, ESC "5;1h, or past 1023 or 779 in Tektronix units), lands in memory the screen does not show
or in another row. Td720Picture keeps only the shown 720 x 336 and drops such a dot. What the screen
then shows has not been measured; RetroCore's emulated TDV 2200 with the real firmware can answer it.

## B63 - The test run wrote the user's real push-key settings file (fixed 7 December 2026)

Found 7 December 2026. `ProgrammableKeysDialog.OnClosing` saves `TDVPushKeyConfiguration.Instance`
to `DataFolders.InSettings("push-keys.json")`, and nothing in the test run points `DataFolders` away
from the real settings folder (`%APPDATA%\RetroTerm` when no data root is set). Two window tests open
and close that dialog (`WindowContentFitsTests`, `WindowMinimumSizeTests`), so whatever other tests
programmed into the shared push keys is written to the user's real file. Measured: after the
7 December fast gate the real file held "p1", "push2" to "push8" from the TDV key tests, and
"shift p1" from an unknown source. Older tests program "test1" and so on the same way, so this is not
new. The same singletons also LOAD from the real folder when a test does not reset them first, so a
test's result can depend on the user's own saved keys (M4_2c did).

The root fix is a settings folder of the test run's own for the whole assembly. It is not a one-line
change: `AppStorage.ResetForTesting` and `AppStorage.Begin` set the settings folder back to the old
real one, and `AppStorageTests` asserts that.

Fixed by moving the old real folder itself: `DataFolders.OldRoot` can be pointed elsewhere by the
test assembly only (`UseOldRootForTesting`, internal). `src\tests\RetroTerm.Tests\TestRunSettingsFolder.cs`
is a module initializer that points it at %TEMP%\RetroTerm.Tests\ plus the process id before any test
runs, deletes that folder when the run ends, and deletes folders of earlier runs whose process is gone.
`AppStorage` resets now land in that folder. Proved: with the redirect switched off, the two window
tests rewrote the real push-keys.json; with it on, the real file kept its time through the whole fast gate
(11182 passed, 318 failed, all B61).

## B62 - TD720 board: ESC " 10, 24, 27 and 30 h did not do what the board does (fixed 7 December 2026, except the blinking mark)

Read in the board's ROM (067141, Ghidra, 7 December 2026), not run. The `ESC " n h` dispatcher at
0421 takes p1 from F07F and returns without doing anything when its high byte is not zero, when it
is 0, or when it is 19 or more (`CP 13h` then `RET NC`); otherwise it jumps through the word table at
0430 (18 entries, index n, the same indexing as entry 6 -> 12F2).

 - **10** (entry 10 -> 04B1) stores p in F062 through 1BC6, only when p is 0 or 1. F062 is set to 1
   at start (0091-009F). The idle loop (0109-0126) reads it: while it is not zero, every 20 timer
   ticks (F048) it calls 09B0, which flips F063 and redraws a 9-row mark at the board's text
   position F014/F016 (09BA, 09D1); when a byte arrives, 09A5 takes the mark away if it is showing.
   So `ESC " 10 ; 0 h` switches off the board's blinking graphics-text cursor, and `; 1` switches it
   back on. RetroTerm takes 10 as showing and hiding the cross-hair (NorskDataGraphicsModule
   HandleSet case 10), from an ND document. The blinking text cursor is not built.
 - **24, 27, 30**: past the end of the table, so the board does nothing. RetroTerm draws a circle
   for 24 (from an ND document) and counts 27 and 30 as unhandled.

Ronny decided on 7 December 2026 to follow the ROM. Now 10 stores the switch
(NorskDataGraphicsModule.TextCursorEnabled, on at start, only 0 or 1 accepted), and 24, 27 and 30 draw
nothing and are counted as unhandled. Pinned in NorskDataGraphicsModuleTests
(ModeTenSwitchesTheGraphicsTextCursorNotTheCrossHair fails with the 0-or-1 guard removed).

**Still open:** the blinking mark itself is not drawn. It goes into the board's own picture, which
comes with PLAN.md T7; the blink is motion, which only Ronny can judge on screen.

## B61 - TDV 2200 against the shared TDV 2200 spec: 77 of 654 host cases fail (stays red)

`src\tests\RetroTerm.Tests\TDV\Spec\Tdv2200SpecHostSequenceTests.cs` runs every host case of the
shared TDV 2200/9 S spec (`src\tests\RetroTerm.Tests\TDV\Spec\host-sequences.json`, version 1.0.0,
measured by running the terminal's real firmware in RetroCore; the README beside it says how).
Measured 7 December 2026: **335 cases pass, 318 fail** (323 and 330 before the replies below
were changed the same day). Every failing case is red under its own id,
and the failure message prints each wrong cell, the cursor and the reply bytes. There is no skip
list; a case goes green only when RetroTerm does what the firmware did.

**FS, GS, RS and US with the graphics board fitted. DECIDED: follow the firmware measurement** (Ronny,
12 December 2026): the text screen acts on them (cursor moves, text keeps printing) even though the
board also gets them.
NOT applied yet, and why (12 December 2026). The main board ROM gives the line to the board only on US
(26FA sets the host-byte handler 5800 to 97A9) and takes it back on CAN (97A9 -> 97BF restores 2320); FS,
GS and RS are its own text controls (26ED, 26F4, 24B3). Coding that alone broke 25 graphics tests,
among them the NOTIS-BG chart stream (Tdv2200NotisBgChartTests), which sends US ... ESC FF CAN and then
draws with GS: under the ROM alone NOTIS charts would not draw. NOTIS-BG drew on real TDV 2200s, so the
graphics board most likely reads the host line by itself as well - GUESS, NOT VALIDATED. What settles
it: the graphics board schematic or the board/main-board wiring (does the board's serial input see the
host RxD directly?). Until then RetroTerm keeps its graphics behaviour and these cases stay red.

**CSI L and CSI M, fixed 12 December 2026** (3901 / 3906 from the table at 34B0): the lines move and the
cursor stays where it was; the ROM never puts it at the line home, unlike ECMA-48. B-csi-4C, -2-4C, -4D,
-2-4D; 81 to 77. **CSI Z** (back tab) waits on the tab stops; **the roll cases** (FS x12, then FF or ETB)
wait on FS, which is not applied (FS/GS/RS/US above).

**ESC O, fixed 12 December 2026** (U93 28D1). Not a shift into set 3 on this ROM: the next byte 20h is a
space, 30h-4Fh becomes page 0 code + 50h, 50h-6Fh code - 50h (not in ATTR. mode), any other byte is taken
and nothing written. Followed as ESC ( was on 8 December. B-esc-4F, B-esc-O-two; 85 to 83. Six tests that
pinned set 3 on the 2200 follow the ROM; the 2215 keeps SS3.

**ESC # on this ROM** (2740 -> 279A, read 12 December 2026): only in SGR mode, and only 5 (back to single
width) and 6 (double width) act. 6 rewrites the row as character + space pairs in screen memory with
attribute 0Eh. ESC # 3, 4 and 8 do nothing, so RetroTerm's double height and screen-fill test pattern are
extra functions and stay, with B-esc-23-33, -34, -38 red (the rule of 12 December). B-esc-23-36 differs only
in how the row is stored (RetroTerm keeps one cell per character and marks the line double width); not changed.

**ESC [ a, ESC ] a, ESC n, ESC o** stay red: RetroTerm's CSI a, OSC and the locking shifts are extra
functions. **ESC ^ (privacy message), fixed 12 December 2026** (2746 -> 28F5): the 2215's privacy message, on the 2200
too, with the cursor on row 25 while the message is written and until CLEAR (the ROM writes it through the
cursor, 290A/292D); after ESC \ the ROM waits for keyboard code FBh (293E) before it restores row 25 and the
cursor. FBh is CLEAR, Ctrl+F4 on the 4580 (Tdv4580KeyboardTables, F54); while a message is up that press now removes it, from every key surface (TerminalSession.TryGiveKeyToGraphicsBoard). 83 to 81.

**ESC A to ESC L, fixed 12 December 2026** (U93 2996, jump table 29A8, 2A16). Each takes the next host
byte c as it comes and writes code (c - 20h + offset) on character-generator page (n - 1) / 4 + 1, offset
((n - 1) mod 4) x 40h, letter n from A = 1. RetroTerm's TDV 2200 font gained character sets 5 to 7 and
set 1 for pages 2 and 3 (a cell holds its set in three bits, and the 2200 never used set 1 except as a
copy of set 0). Thirteen cases, 98 to 85.

**SGR, fixed 12 December 2026** (csi_m, U93 3B3A). The firmware starts from 0 and ORs in one value per
parameter from its table at 3BA1 (0 -> 0, 2 -> low intensity, 4 -> underline, 5 -> blink, 7 ->
inverse); any other parameter is skipped, so the TDV 2200 has no bold, italic, rapid blink,
strike-through or colour, and "5;0" is blink. 8 gives invisible; a table result of 0Eh or 0Fh is thrown
away. Eight older tests that expected bold on the 2200 now follow the ROM; the screenshot test that is
the only check of how bold is drawn marks its rows bold directly. Six cases, 104 to 98.

**What the CSI table of this ROM holds, read 12 December 2026. DECIDED: NOT applied.** Ronny, 12 December
2026: RetroTerm's TDV 2200 KEEPS its extra functions (it had been decided before; do not ask again).
These cases stay red on purpose, as a record of where RetroTerm does more than the 9 S ROM. The final byte goes through a table at 34B0 for 40h-5Fh (@ A B C D H J K L M P R S T U X Z
act, every other final ends the sequence at 28B5) and a compare chain at 350D for 60h and up (g n h l m
i act, nothing else). A CSI with an intermediate byte or a private marker (? > = <) is marked invalid at
28A6 and ignored whole. So on this ROM DA (CSI c), CNL, CPL, CHA, CHT, SD, HPA, HPR, VPA, VPR, HPB,
DECSTBM, the CSI p/q/s/t/} work-area and rectangle commands and every CSI > mode are ignored, and IL
and DL keep the cursor column. RetroTerm does all of them (about 40 cases red). End of Line Wrap is
mode 36 (table at U32 91BA: mode, set-up byte, positions; 36 -> 5F23), not CSI > 2 h.

**Tab stops. DECIDED: like the original terminal, if that can be found** (Ronny, 12 December 2026). Open:
the factory tab-stop bits of a real TDV 2200/9 S are not known yet. Searched 12 December 2026: the
TDV 2200/9 S User's Guide (6.4) and TDV 397262 (Configuration Menu) say only that the tab rack is set in
the Configuration Menu and kept in the EAROM, and give no factory setting; ESC H cannot set a stop on
this ROM (2777 is never reached). If an erased ER3400 reads as all ones, a new terminal has a stop in
every column, which is what the spec run shows - GUESS, NOT VALIDATED (needs the ER3400 datasheet's
erased state, or a real terminal's tab rack menu). HT moves to the next '+' in the 80-byte tab rack at 5954
(9E99), which start-up builds from set-up memory bits (9E6F). The spec run had every column set, but
RetroCore erases the whole set-up chip and writes only the 11 set-up bytes, so those bits are an erased
chip, not a measured factory setting (A/B-c0-*-09, *-tab-*, B-csi-5A: twelve cases).

**Attribute marks in ATTR. mode, fixed 12 December 2026** (U93, read in Ghidra). In Graphic
Rendition Mode ATTR. (state A) SO starts the attribute loop (25AB -> 25C2): every byte 20h-7Eh is an
attribute byte Y written as an invisible mark (25F2: code V OR 10h, attribute 0Fh), SI ends it, ESC
is skipped, any other control ends it and runs. A host byte 80h and up whose 7-bit value is 20h-7Eh
does the same without SO (235A). The main loop (2251) gives every cell after a mark its V up to the
next mark; RetroTerm repaints the screen the same way after each mark. SGR is ignored outside the SGR
position (csi_m 3B3A reads 5F24), as on the 2215; two tests that pinned SGR working in ATTR. on the
2200 now follow the ROM. 113 to 104.

**DLE, EOT, EM and high bytes, fixed 12 December 2026** (U93, read in Ghidra). DLE (266A) takes each
coordinate byte AND 7Fh and moves only when row 1-25 and column 1-80 are both on the screen (2442),
else it does nothing; RetroTerm masked the row to 5 bits and set the two halves separately (ten cases).
EOT (24C0) puts the cursor in column 1 and clears the row, in both set-up states (four cases; a test
that kept EOT off on the 2200 as "one source short" now follows the ROM). EM (26C2) also homes the
cursor (four cases). A host byte of 7Fh and up loses bit 7 in ground state (2333): in SGR mode 7Fh is
dropped and the rest is the 7-bit byte (2367), in attribute mode 7Fh is dropped and a control runs as
that control (nine cases). 140 to 113. Still red in that group: a 7-bit byte 20h-7Eh in attribute
mode writes an attribute mark (25F2; A-high-C1, -DB, -E1, -A0, -8E), which goes with SO Y SI, and
B-high-9b-43, which needs the ESC C character bank. The DLE, EOT, EM and high-byte rules are applied to
the TDV 2200 only; the 1200 and 2215 ROMs are not read for them.

**End of line and FF, fixed 12 December 2026** (U32, read in Ghidra): after a character at column 80
the firmware reads set-up byte 5F23, End of Line Wrap, and with 0 (Stop, the factory value and state B)
the cursor stays, so the next character overwrites column 80 (94E3-94EB). A bare FF rolls the whole
screen up one row and leaves the cursor (259A -> 955B). RetroTerm's TDV 2200 now starts with wrap off
(a host turns it on with CSI 36 h: the mode table at U32 91BA maps mode 36 to 5F23; a CSI with a private marker such as > is dropped by the ROM at 28A6) and rolls on FF. Six cases went green (A/B-col79-two,
A/B-row24-col79, B-c0-top-0C, B-c0-mid-0C); Tdv2200WrapAndRollTests. Still red, and waiting on a
decision: A/B-roll-ff, A/B-roll-ff-ff and A/B-roll-etb only fail on the cursor, because FS (cursor up
on the main board) goes to the graphics board as point plot in RetroTerm and the text cursor does not
move. The firmware run, with the board fitted, moved the text cursor and printed the next characters.

**Cursor moves, fixed 9 December 2026** (read in main board ROM U93, the readings first made by the
RetroCore session and checked here byte by byte): every move ends in 2442, which moves the cursor only
to row 1-25 and column 1-80 and otherwise leaves it where it was, never stopping it at the edge. CUU and
CUD drop a count of 19h or more, CUF and CUB one of 50h or more (35D3-360E, count from the first
parameter, 0 meaning 1, 39EF). CUP (3623) takes the LAST parameter as the column and the one before it
as the row, so CSI 5 H is row 1 column 5. A parameter over 255 drops the sequence (28A6). CSI f and
CSI b do nothing: the firmware's lower-case finals are only g n h l m i (350D). Twelve cases went green
(B-cup-*, B-move-*, B-csi-2-41, B-csi-2-48 and the other CSI 2;4 H cases that only failed on the
move). TDV2200Emulator.HandleFirmwareCursorMove.

**National characters, fixed 9 December 2026** (Ronny: follow the ROM). Every byte 20h-7Eh goes
from the ordinary byte handler (U93 2320) to U32 94AB and 2B2C, which turns the 16 national positions
# $ % & ' @ [ \ ] ^ _ ` { | } ~ into a page 1 code from the table at 2A2C, one column per set-up
nationality (5821, copied from the set-up's 5F36 at 21B2, changed by CSI n U at 34F0). RetroTerm now
stores them the same way, in character set 3 (U63 page 1, glyph for glyph), with a Nationality setting
that defaults to Norwegian (Tdv2200NationalCharacters). The spec test reads set 3 and 4 back as page 1
(attribute 40h). 63 cases went green.
Read 13 December 2026, for national positions while another set is shifted in: the firmware has no
lasting shift to be in. The page bits (5E02 bits 6-7) are stored at one place only, 1367 (in 1362,
reached through 0181). The national path 94B7/94BF and the single-character path 2A1A/2A26 (ESC O and
friends) set the page for one character and put it back to 0 straight after; the other callers of 0181
(27D1, 27EA, 280F, 2827, 283A, 2919, 2921, 8AA6, 8AB0, 9523, 952B) were not read. SO (0Eh, 265D) acts
only in Underline mode (5F24 = 1) and SI (0Fh, 266A) is a cursor address, so neither shifts a set.
So every national position goes through the table at 2A2C whatever came before it. RetroTerm's
locking shifts (ESC n, ESC o) are its own extras, kept on purpose; no spec case covers national
positions under them.

How to read the lists below: each observation names the case it was read from, by comparing the
spec's expected values with what RetroTerm did. Where several cases look alike that is said as a
pattern, and none of it has been checked in the firmware's own code yet. Case ids are
`<state>-<group>-<rest>`; the groups list the `<rest>` parts.

How the cells are compared (the test's own header has the detail): the terminal stores a code and an
attribute byte. RetroTerm's cell is read back as the code the host sent and the attribute's low four
bits. The terminal also stores some characters in banks picked by the attribute's upper four bits
(40, 80, C0): the Norwegian letters in state A (A-esc-5B: `[` is 02/40) and whatever `ESC A` to
`ESC L` select (B-esc-42: `ESC B a` is 81/40). RetroTerm has no such banks, so those cells fail until
it does; the spec's README says the upper bits are not decoded yet.

Not tested yet: `keys.json` (1476 key cases) and `pc-keymap.json` (117 PC keys). RetroTerm turns a
TDV key press into bytes in three places (the on-screen keyboard, the PC keyboard mapper and
SENDKEY), and they do not agree with each other (the on-screen keyboard sends VT220 arrows); see
Phase T in `docs\PLAN.md`.

**Replies.** The terminal sends nothing for `CSI c`, `CSI 0 c`, `ESC Z`, `CSI 5 n` or `CSI x` in
either state (A-csi-0c, B-csi-c, B-esc-Z, B-csi-5n, B-csi-78); RetroTerm sends a device attributes,
status or parameter report. `CSI 6 n` is the only case with a reply and it gives two digits a number:
`ESC [ 04 ; 08 R` from row 3, column 7 (B-csi-6n-r3c7). **Fixed for state B, 7 December 2026**
(Ronny's decision; the VT, ANSI and xterm terminals still answer): the TDV 2200 now sends nothing
for those five and reports the cursor with two digits, and the B cases pass. The A cases (A-csi-c,
A-csi-0c, A-esc-Z, A-csi-5n, A-csi-6n-r3c7 and the A-csi-66... ones) still fail, because in state A
the terminal shows the CSI as text, which is the next paragraph.

**State A shows what state B obeys.** With Extended Control off the terminal drops only the ESC and
shows the rest: `ESC J a` shows `J a` (A-esc-4A), `CSI 2 m AB CSI 0 m C` shows `[2mAB[0mC` with `[`
as 02/40 (A-sgr-2). RetroTerm also drops the byte after the ESC, and still obeys CSI.

**Control bytes.**
 - GS homes the cursor (A-c0-top-1D); RetroTerm leaves it.
 - EOT leaves only the next character, at 0,0 (A-c0-top-04, B-c0-top-04); RetroTerm writes spaces
   and does not home.
 - EM in state B erases and homes (B-c0-top-19); RetroTerm erases without homing.
 - FF in state B erases and leaves the cursor where it was (B-c0-top-0C); RetroTerm moves down.
 - FS and RS in state B do not move the cursor (B-c0-top-1C, B-c0-top-1E); RetroTerm moves it.
 - After US the cursor is not shown (A-c0-top-1F, B-c0-top-1F); RetroTerm shows it. This is the
   firmware with the graphics board fitted.
 - SO in state A writes an attribute cell, 14/0F, and underlines every cell after it to the end of
   the screen (A-c0-top-0E, A-so-y-si); RetroTerm does not do attribute mode (the remarks on TDVEmulatorBase.GraphicRenditionMode say so).
 - A high byte in state A can write an attribute cell too: `C1` gives 11/0F and the rest of the
   screen inverse (A-high-C1). In state B, `E1` is stored as 61 and `A0` as 20 (B-high-E1,
   B-high-A0); RetroTerm stores them as they came. `9B` does not move to the next line (B-high-9B).

**Tabs.** A freshly booted terminal has no tab stops: in state A HT does nothing (A-tab-plain: `HT A
HT B` puts A at 0,0 and B at 0,1), in state B it moves one column (B-tab-plain: A at 0,1, B at 0,3).
RetroTerm has a stop every 8 columns. `ESC H` is not a tab set in state B: it stores AD/80
(B-tab-esc-h).

**Cursor moves that would leave the screen are not made.** Pattern, from four cases: `CSI 1;81H`,
`CSI 30B` and `CSI 90C` leave the cursor where it was (B-cup-1-81H, B-move-30B, B-move-90C), and so
does `CSI 2 A` from row 1 (B-csi-2-41); RetroTerm stops at the edge. `DLE 20 20` and `DLE 38 6F`
leave it at 0,0 (A-dle-2020, B-dle-386F); RetroTerm moves to 0,32 and 24,0. GUESS, NOT VALIDATED:
another session reads DLE as taking no offset, which would make both of those off the screen too.
`CSI 5H` puts the cursor at 0,4 (B-cup-5H) and `CSI 12;40f` does not move it (B-cup-12-40f).

**Right edge and bottom row.** A character at column 79 overwrites column 79 (A-col79-two,
B-col79-two); RetroTerm wraps. 24 VTs from row 0 reach row 24 (B-row24-col79); RetroTerm stops at
row 23. After `TOP CR`, 24 VT, `BOT CR`, 12 FS and FF the cursor is at 12,0 (A-roll-ff); RetroTerm
24,0.

**ESC sequences in state B.** `ESC SP a` and `ESC ( a` show `a` (B-esc-20, B-esc-28); RetroTerm takes
the `a` into a sequence. `ESC A` to `ESC L` store the next character in a bank (B-esc-42, B-esc-46).
`ESC O a` stores 11/00 (B-esc-O-two); RetroTerm stores `a` in its font 3. `ESC ^ H I ESC \` writes HI
on row 24 and leaves the cursor at 24,2 (B-esc-privacy); RetroTerm writes on row 0. `ESC [ a` does not
move the cursor (B-esc-5B).

**SGR in state B.** SGR 1, 3, 6 and 9 store no attribute (B-sgr-1, B-sgr-3); RetroTerm sets bold,
italic and the rest.

**CSI with one final in state B.** Each case types three lines, puts the cursor at row 1, column 3
and sends one CSI. `CSI E` does not move (B-csi-45), `CSI ^` scrolls nothing (B-csi-5E), `CSI s`
leaves the row as it was (B-csi-73); RetroTerm moves, scrolls and shifts.

The failing cases, every one:

 - A-c0 (18): mid-04, mid-09, mid-0E, mid-19, mid-1B, mid-1C, mid-1D, mid-1E, mid-1F, top-04, top-09, top-0E, top-19, top-1B, top-1C, top-1D, top-1E, top-1F
 - A-col79 (1): two
 - A-csi (8): 0c, 5n, 66h-then-csi-c, 66l-esc-q-csi-c, 66l-then-csi-c, 6n-r3c7, c, x
 - A-dle (5): 2020, 252A, 386F, 3920, 4040
 - A-esc (107): 20, 21, 22, 23, 23-30, 23-31, 23-32, 23-33, 23-34, 23-35, 23-36, 23-37, 23-38, 23-39, 24, 25, 26, 27, 28, 29, 2A, 2B, 2C, 2D, 2E, 2F, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 3A, 3B, 3C, 3D, 3E, 3F, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 4A, 4B, 4C, 4D, 4E, 4F, 50, 52, 53, 54, 55, 56, 57, 58, 59, 5A, 5B, 5C, 5D, 5E, 5F, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 6A, 6B, 6C, 6D, 6E, 6F, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 7A, 7B, 7C, 7D, 7E, O-two, Z, privacy
 - A-high (8): 8E, 9B, 9b-43, A0, C1, DB, E1, FF
 - A-roll (3): etb, ff, ff-ff
 - A-row24 (1): col79
 - A-sgr (26): 0, 1, 10, 11, 12, 2, 21, 22, 24, 25, 27, 28, 3, 4, 5, 50, 6, 7, 8, 9, pair-1-4, pair-2-5, pair-4-7, pair-5-0, pair-7-8, pair-empty
 - A-so (2): si, y-si
 - A-tab (5): at-col-20, csi-3g, esc-h, esc-h-csi-0g, plain
 - B-c0 (18): mid-04, mid-09, mid-0C, mid-19, mid-1B, mid-1C, mid-1D, mid-1E, mid-1F, top-04, top-09, top-0C, top-19, top-1B, top-1C, top-1D, top-1E, top-1F
 - B-col79 (1): two
 - B-csi (51): 0c, 2-41, 2-45, 2-46, 2-47, 2-48, 2-49, 2-4C, 2-4D, 2-5A, 2-5E, 2-60, 2-61, 2-63, 2-65, 2-66, 2-6A, 2-70, 2-71, 2-72, 2-73, 2-74, 2-78, 45, 46, 47, 49, 4C, 4D, 5A, 5E, 5n, 60, 61, 63, 64, 65, 66, 66l-then-csi-c, 69, 6A, 6n-r3c7, 70, 71, 72, 73, 74, 78, 7D, c, x
 - B-cup (6): -5H, 1-81H, 12-40f, 26-1H, 5H, 99-99H
 - B-dle (5): 2020, 252A, 386F, 3920, 4040
 - B-esc (42): 20, 21, 22, 23-33, 23-34, 23-36, 23-38, 24, 25, 26, 27, 28, 29, 2A, 2B, 2C, 2D, 2E, 2F, 41, 42, 43, 44, 45, 46, 47, 48, 49, 4A, 4B, 4C, 4E, 4F, 5A, 5B, 5D, 5E, 6E, 6F, O-two, Z, privacy
 - B-high (7): 9B, 9b-43, A0, C1, DB, E1, FF
 - B-move (2): 30B, 90C
 - B-roll (3): etb, ff, ff-ff
 - B-row24 (1): col79
 - B-sgr (6): 1, 3, 6, 9, pair-1-4, pair-5-0
 - B-tab (4): at-col-20, esc-h, esc-h-csi-0g, plain

## B40 - Tk5PrinterTests on the TK5 test container: JRP prints PRT4 jobs but nothing reaches device 00C7 (stays red)

**First cause, fixed 2 December 2026.** The JRP console answered `APPLICATION UNKNOWN TO VTAM`:
the container runs TK5's minimal start script STARTMIN, which does not start JRP. Ronny decided
(2 December 2026) to start JRP in the test container. `Tk5TestContainer.StartJrp` now types
`V NET,ACT,ID=AJRP` (answer `IST093I AJRP ACTIVE`) and `S JRP` (answer `JRPI101 INITIALIZATION
COMPLETE`, `JRP904I - JRP WAITING FOR COMMAND.`) into Hercules' stdin, the two commands TK5's full
script STARTSTD issues (read from a STARTSTD container's hardcopy). `S JRP` alone ends `JRPE100 ACB
NOT AVAILIBLE`, ABEND U0005. The test now logs on to the JRP console, starts PRT4 (`$SPRT4` answers
INACTIVE, as on the full TK5 on 23 November) and submits both jobs.

**Still red: the printer gets 0 bytes.** Measured 2 December 2026, every run the same:

- Hercules attaches RetroTerm's printer to 00C7 (`HHC01018I 0:00C7 COMM: client ... devtype 3287:
  connected`, ttype IBM-3287-1).
- JRP writes `JRPI400 ... BEGINNING ON PRT4(CUU0C7)` and `JRPI403 ... ENDED ON PRT4(CUU0C7)` one
  second apart, and the job is purged.
- `D NET,ID=CUU0C7,E` before and after: `STATUS= ACT`, `ALLOC TO=` empty, `SIO= 00000000`. VTAM
  never started one I/O on 0C7. No IEA000I for 0C7 at VTAM start (the terminals 0C0 to 0C6 get
  `IOE`, see Tk5TestContainer remarks).
- The same with the image's full script (`-e TK5_START_SCRIPT=STARTSTD`, which starts JRP itself):
  0 bytes, SIO 0. So it is not how JRP is started.
- `V NET,INACT,ID=CUU0C7` + `V NET,ACT,ID=CUU0C7` with RetroTerm's printer connected, before or
  after `$SPRT4`: still 0 bytes, SIO 0. (With s3270 posing as IBM-3287-1 and the node cycled after
  one job had already "printed", the next job did reach the device: VTAM logged
  `IEA000I 0C7,IOE,0D,...` seven times. Not explained, not reproduced with RetroTerm.)
- JRP's own log (JRPLOG, after `P JRP`) says nothing about PRT4.

**The full TK5's printer setup, read 3 December 2026** (from its disk images with Hercules'
read-only `dasdcat`, the running system not touched), to compare against the test image:

- Hercules: `00C7 3287`; 00C0 to 00C6 are `3270` (conf/tk5.cnf).
- SYS2.SYSINLIB(JRPINIT): `NOWTOR`, `COMMCHR=$`, `SMFID=253`, then `PRT4 LPP=56, MLIN=0, S=N,
  C=G, LU=CUU0C7, LGMD=S3270, SCS=N, DRAIN`.
- SYS1.VTAMLST(L3274), `L3274 LBUILD SUBAREA=2`: the terminals are `CUU0C0`..`CUU0C6 LOCAL
  TERM=3277,CUADDR=0Cn,ISTATUS=ACTIVE,LOGTAB=ETHLOGVM,LOGAPPL=NETSOL,FEATUR2=(MODEL2,PFK)`; the
  printer is only `CUU0C7 LOCAL TERM=3286,CUADDR=0C7,ISTATUS=ACTIVE` (no LOGTAB, LOGAPPL or
  FEATUR2).

**The test image against the full TK5, measured 3 December 2026 (evening): the MVS side is the
same.** Read from the image's own untouched disks (a second container started with the
entrypoint replaced, because the running Hercules holds the disk files open and dasdcat then
cannot read members; and its output must go to a file, since this dasdcat build fails with
`ftruncate: Invalid argument` when writing to a pipe):

- conf/tk5.cnf: the same `00C0`..`00C6 3270`, `00C7 3287`.
- JRPINIT and SYS1.VTAMLST(L3274): word for word the same as above.
- SYS2.PROCLIB(JRP): the same (`EXEC PGM=JRP100`, `JRPDATA DD ...SYS2.SYSINLIB(&M)`).
- The twelve JRP load modules in SYS2.LINKLIB (JRP100 to JRP400): byte for byte the same
  (SHA-256 of each member compared).
- What IS different: Hercules. The full TK5 runs SDL Hercules 4.9.1.11612 (built
  7 December 2025); the image runs 4.10.0.11783-SDL-DEV (built 18 October 2026).

**The device trace (Hercules `t+0C7`, CCW trace), read in order:**

- Switched on before VTAM started (19:48:29; NET started 19:48:31). When VTAM activated L3274 it
  wrote to every terminal 0C0 to 0C6, and each write failed with `IEA000I 0Cn,IOE,05,0200`
  (nobody connected). On 0C7: not one CCW line. VTAM does no I/O on the printer at activation.
- During a full Tk5PrinterTests run: RetroTerm's printer connected to 0C7 (`HHC01018I`), JRP
  logged `JRPI400 ... BEGINNING ON PRT4(CUU0C7)` and `JRPI403 ... ENDED` in the same second, and
  from the trace being switched on to the printer disconnecting there is not one CCW line for
  0C7. Hercules' `devlist 0C7` afterwards: `IO[3]` for its whole life (0C0: `IO[42]`).
  `D U,,,0C7,1`: `3286 A`. `D NET,ID=CUU0C7,E`: `STATUS= ACT`, `ALLOC TO=` empty, `SIO=
  00000000`: no program ever held a session with the printer, yet JRP says it printed.
- Control, the same trace on 0C0: connecting a terminal makes Hercules raise attention
  (`HHC01305I 0:00C0 CHAN: attention`), VTAM answers with its channel programs, and every CCW
  is logged. So the trace works, and the absence on 0C7 is real.
- Hercules never raises attention for a printer when a client connects
  (console.c `raise_device_attention`: `devclass != 'P'`). That rule dates from 2016 (d160706f),
  so both Hercules builds have it; it is not the difference.

So JRP accepts the job and ends it without VTAM ever starting a session or an I/O on CUU0C7, with
identical MVS software on both systems. Next to measure: JRP's VTAM requests for PRT4 (a VTAM
buffer trace or GTF on CUU0C7 and on JRP's application, to see whether its session request is
refused and what the return code is), and the same test against the image with Hercules 4.9.1 in
place of 4.10.0-DEV.

**Hercules is not the cause, measured 3 December 2026 (night).** Between the two builds (Ronny's
ee86c4de and the image's a7423980, 171 commits) console.c, which carries every 3270 and 3287
client, gained only the WebSocket console transport (3557ce18), a listening-socket error fix and
spelling fixes; channel.c is reformatting, device tracing and the `mips` counters. Nothing touches
printers. To measure rather than read: Hercules was built from source at ee86c4de on Debian trixie
and put in place of /opt/hercules in an image built on the test image (it reports `4.9.1.11612-SDL-gee86c4de`,
the same string as Ronny's TK5), and Tk5PrinterTests ran against it: the same failure, `Job 1: no
print file after 120000 ms. The host sent 0 bytes to the printer`. That image was removed again.
What is left that differs from the 23 November run that printed: the host (Ronny's TK5 is the
Windows build; the container is Linux) and whatever state the full TK5's disks have that the
image's do not. Neither is measured.

Not known: why VTAM or JRP never drives 0C7 on this image while the same test printed on the full
TK5 on 23 November 2026. Nothing points at RetroTerm: no byte reaches it. Next to measure: a VTAM
I/O trace on CUU0C7 (`F NET,TRACE,TYPE=IO,ID=CUU0C7`) during a job, and JRP's PRT4 definition in
SYS2.SYSINLIB(JRPINIT) on the image against the full TK5's.

## B39 - IND$FILE upload with a 32767-byte buffer: s3270's Transfer never answers (TK5; stays red)

`Tk5TransferBufferSizeTests` with `bufferSize: 32767`. On 24 November 2026 this upload lost block 2
with no error on either side (IND-FILE-TRANSFER.md Open question 2). On 2 December 2026, on the TK5
test container, the same upload did not end at all: the s3270 `Transfer(...)` action gave no answer,
and the test waited until xUnit's 30-minute timeout. **This is the test that held the earlier
Hercules run for about 13 hours**: then there was no test timeout and no deadline on an s3270
action.

Fixed so a hang cannot hold a run again: every live TK5 test has an xUnit Timeout
(`Tk5Scenario.TestTimeoutMs` / `LongTestTimeoutMs`), every s3270 action has a deadline (2 minutes,
5 for a Transfer) after which our s3270 process is stopped and the test fails naming the action
(`S3270Terminal.RunAsync`), and every docker command is bounded (`Tk5TestContainer.Docker`).

The stuck host session outlives the client: after s3270 was stopped, TSO kept HERC03 logged on and
every later test as HERC03 was refused with `IKJ56425I LOGON REJECTED, USERID HERC03 IN USE`. So
the 32767 case now logs on as HERC02, which no other test uses (`Tk5Settings.AsDefaultUser`).

The records, read in order from the stuck run of 2 December 2026 (the test's wire summary): the
DDM Query Reply offers `7FFF` both ways; block 1 (a 32757-byte record) goes up, the host answers
`F6` and s3270 sends block 1 again; then the host sends TWO Set Cursor + Get in a row, as on
24 November. From there the two sides are out of step: s3270 sends block 2, the host `F6`, s3270
sends block 3 twice, the host `F6`, block 3 a third time, then three Gets in a row are answered by
block 4 (1821 bytes) and two Get-past-end-of-file errors (`D046 08 69 04 22 00`). After that the host
never sends the Close: for five minutes it repeated Set Cursor + Get, each answered with the same
end-of-file error, with short `F1` writes between, over 100,000 records. So the host's IND$FILE
loops, s3270's Transfer waits for a Close that never comes, and neither side gives up.

Still open, and why the test stays red: why the host asks twice at 32767 (24 November found the
first doubled Get too). IBM gives the DFT buffer as 2K
to 32K (SS-HCS12-1372-00 p. 24) and RetroTerm keeps 16384 and refuses above 32639
(`HostFileTransferSettings.CheckBufferSize`), so RetroTerm itself is not exposed. The wire trace of
the stuck transfer (the test's `Tk5WireTap` output) is the next thing to read: which record the host
sent last and what s3270 answered.

## B38 - 3270 line 25: the cursor position is one column further right than wc3270 draws it (accepted, not a defect)

Found 2 December 2026 running the TK5 comparisons against the TK5 test container: every
`EveryScreenOf...MatchesS3270` test failed only on line 25, where RetroTerm draws `023/012` in
columns 74-80 and the test's copy of wc3270's line 25 (`S3270Terminal.Wc3270Line25`, written from
wc3270\screen.c draw_oia) has it in columns 73-79 with a blank after it.

IBM cannot settle it: the 3278/3279 operator information area has no cursor position at all; it ends
with the printer status at position 64 (SY27-2512-6 p. 2-3, figures 2-4 and 2-5). RetroTerm draws it
because Ronny put it back on 30 November 2026 (`Ibm3270Emulator.WriteCursorPosition`, the last seven
columns). So RetroTerm is not wrong by IBM and neither is wc3270; it is a place each program chose.

The comparison now accepts exactly that one-column shift and nothing else
(`Tk5Screen.OnlyTheCursorPositionColumnDiffers`, pinned by `Line25CursorPositionComparisonTests`): a
different position, or any other difference on line 25, still fails. Decided by Ronny, 2 December 2026:
the cursor position stays on line 25 where RetroTerm draws it. Do not ask about it again.

## B37 - Tests that failed once under load and passed on a rerun; causes not found

- `SubmitCommandTests.AReaderThatResetsTheConnectionIsAFailure` failed once in a full local run on 1 December 2026 (STARTTLS builder) and passed 12 of 12 alone and in two later full runs. It failed again in a full local run on 2 December 2026 (8 ms; the Put back work, which does not touch it) and the class passed 12 of 12 alone straight after. Twice now: it is a real defect in the test or the code, not luck.
- `RecordCommandOnARealWindowTests.WithFfmpegSetInPreferencesTheRealWindowsFilmGetsAnMp4` and `AFilmOfTheTerminalHoldsOneFramePerChangeWithItsRealDuration` both failed in one full local run on 2 December 2026 (other sessions' suites were running on the machine at the same time) and all ten tests of the class passed when the class was run alone straight after. Not caused by that day's change, which touched only the live TK5 tests.
- `MvsMfConnectionWindowTests.TheFindButtonFillsTheAddressAndTicksTheBoxWhenMvsMfAnswers` failed once on GitHub (build run for commit 03e6e5b, the test ran 5 s) and passed on the next run of the same code.

Both look like a wait on something that is slower under load, but that is not checked. Neither may be fixed by a longer wait or a rerun (CLAUDE.md, "Never wait on the clock and then assert"); find what each one waits for.

## B36 - TDV NDVIDEO (alpha video on/off): built for the TDV 1200 on 23 December 2026 (B81); two parts open

Found 30 November 2026 while clearing the "TDV1200 alpha and graphics mode switching are empty
cases" plan item. ND-12054-1 (ND Display Terminal 1200), section 2.8 and section 5.59: NDVIDEO is
`CSI n DEL` (final byte hex 7F), default n=0, "0 Turn on alpha video, 1 Turn off alpha video". It
hides or shows the TEXT picture; it is not a switch between an alpha mode and a graphics mode. The
same manual's "Graphics video status" set-up switch (initial setting On) says whether graphics stay
visible while working in alpha. The TDV 2200 table in `docs\spec\TDV2200\Testing2200_9S\nd_csi_sequences.md`
gives the same `<7F>`.

RetroTerm had it on the less-than sign (hex 3C) in the TDV1200, TDV2200 and TDV2215 dispatch, with
two empty cases that silently swallowed it, and two tests (`TDV1200EmulatorTests`,
`TDVEmulatorBaseTests`) that asserted nothing. Now `TDVEmulatorBase.HandleVideoToggle` counts the
less-than form as an unrecognised sequence, and both tests check that.

Not built, because it needs two things that do not exist: the shared parser
(`EscapeSequenceParser`) has to take DEL as the final byte of a TDV CSI sequence (ECMA-48 ignores DEL
inside a sequence, so this is a TDV-only rule), and the renderer has to be able to hide the text
plane while leaving graphics on screen. Also still wrong: `EscapeSequenceDecoder` (the protocol trace)
names the less-than final "NDVIDEO" (`EscapeSequenceDecoderTests` line 165), and the test server's
demo screen sends `ESC [ ? 1 < 7F` as text.

**Built 23 December 2026 (B81):** on the TDV 1200 the parser takes DEL as a CSI final
(`EscapeSequenceParser.DelEndsControlSequence`), `TDV1200Emulator.HandleAlphaVideo` keeps the state,
and the published frame is drawn empty while it is off (`ScreenFrame.BlankText`); the buffer keeps the
text. Read, not stated by the manual: the cursor goes with the text, and the state starts on and RIS
puts it on. Still open: the protocol-trace name and the test server's demo line above, and the TDV
2200 (see B81).

## B35 - TDV 2200 graphics extension operations: the manual that defines them is not held

Found 30 November 2026 while clearing the plan item "TDV graphics extension operations do nothing,
and the test says otherwise". `TDV2200Emulator.HandleGraphicsExtensionOperation` (three overloads)
were empty bodies, and `TDV2200EmulatorTests.HandleGraphicsExtensionOperation_ShouldProcessCorrectly`
called one and asserted nothing. Nothing in the program calls them: `CSI 1 >` goes to
`HandleModeControl`, which counts it as unrecognised.

The TDV 2200/9 User's Guide lists the manual that would define the graphics: "TDV 2200 S Reference
Manual for Graphics", ND number 401616 (`docs\spec\TDV2200\OCR\TDV-2200_9-User-s_Guide-ND_combined.md`
line 49). It is not in `docs\spec`, and no other document held says what a graphics extension
operation is. So the three methods now throw `NotImplementedException` naming this entry, and the test
is `HandleGraphicsExtensionOperation_IsNotImplementedYet`. Open until manual 401616 is found.

## B34 - SCREENSHOT area=window failed once on GitHub with "Index was outside the bounds of the array"; cause not found

`ScreenshotCommandOnARealWindowTests.AreaWindowSavesTheWholeWindowWithTheTerminalInsideIt` failed once
on GitHub (run 46334172846, commit 21b238a, 30 November 2026) with `render failed: Index was outside the
bounds of the array.` `MainWindow.RenderVisualToPng` kept only `ex.Message`, so the failing line is
unknown. It now returns `ex.ToString()`, so the next failure names the line.

What was looked at and ruled out, by reading (not proved):
- `TerminalCanvas.Render` and `TerminalRenderer.Render` / `TryRenderFromCache` / `RepaintDirtyRows` /
  `DrawRow`: each takes `LatestFrame` once and indexes only that frame; the row cache is rebuilt when
  the frame's width or height changes, so a cache sized from one frame is not indexed with another.
  `DrawRowRule` and `DrawIndicatorLamps` read `LatestFrame` again, but bound-check against that frame.
- The test is a VT100 tab, so the 3270 lamp and rule code does not run in it.

Tried to reproduce: 15 runs of the screenshot test class, then 25 runs of the screenshot and window
render classes with every core kept busy. 0 failures. Not yet read: Avalonia's own window render
path, the status bar and the special-keys bar (added after the failing commit, so not the cause of
that run). Open until a run with the full stack trace shows the line.
## B32 - TDV 2200: RetroTerm reaches three of the eight character sets in its ROM

Found 30 November 2026 while checking why the TDV 2200 character sheet
(`CharacterSheetRenderTests`) showed the sets RetroTerm calls Math and Greek as plain US ASCII.

**What the ROM holds.** The TDV 2200 ROM in `src\RetroTerm.Core\Fonts\FontTDV2200.cs` has 1018
glyphs, eight banks of 128. Printed as dots and read one by one:

- bank 0: character set 1 (ASCII, with the national letters at 0x00-0x1F);
- bank 1: Greek letters, mathematics, bars, box drawing, arrows - what the TDV-2200/9 User's Guide
  (`docs\spec\TDV2200\OCR\TDV-2200_9-User-s_Guide-ND_combined.md`, section 10.2) calls character
  set 2, "ESC A: the Greek alphabet, mathematical characters and graphic symbols";
- bank 2: accented Latin letters (A-grave to z-dot, and loose accents);
- bank 3: accent marks over small shapes (only codes 0x40-0x47 were looked at);
- bank 4: small raised letters (0x40-0x47 looked at);
- bank 5: card suits, outlined and filled (0x40-0x47 looked at);
- bank 6: boxed and stroked symbols that look like APL (0x40-0x47 looked at);
- bank 7: not looked at.

**What RetroTerm reaches.** Font number 0 (bank 0), font number 2 (bank 1, by SS2, LS2 or the
designation RetroTerm calls Graphics I) and font number 3 (bank 2, by SS3, LS3 or Graphics II).
The designations RetroTerm numbers 3 to 9 (`ESC ( 3` ... `ESC ( 9`, its Math, Greek, Diacritics,
Box, NIX, T and ND) all fall back to bank 0, which is why the sheet showed them as ASCII. Those
numbers are RetroTerm's own; no manual in the repository gives them.

**So the answer to the plan item:** the 2200 ROM does have Greek and mathematics, in bank 1, and
RetroTerm shows them correctly when the host selects set 2 the way the manual says. The Math and
Greek rows of the sheet were never real character sets. What is NOT known is how a host selects
banks 3 to 7: the 2200/9 guide lists 15 sets with lead-ins ESC A to ESC L (and gives ESC A twice),
and the bank order in the ROM does not follow that list (bank 2 is accented letters, but the guide
calls set 3 "subscripts, superscripts"). No guess is made. To fix it needs the 2200 firmware
(`docs\spec\TDV2200\DOC TDV2200\ROM-disassm.pdf`) read for the code that picks the bank, or a real
terminal.

Also open from the same work: a bare SI (0x0F) on the TDV 2215 does not end a locking shift
(LS2, `ESC n`); only `ESC SI` does in `TDV2215Emulator`. Whether a real 2215 behaves so is not
known - no manual in the repository describes SI on the 2215. And the 2215 ROM has raised and
lowered digits at 0x00-0x1F of set 3, which no host byte reaches, since those codes are control
codes on the wire.

## B31 - 3270 intensified fields are drawn brighter than their scheme colour (fixed 30 November 2026)

Found 30 November 2026 while looking at the colour scheme pictures
(`src\tests\RetroTerm.Tests\Avalonia\Ibm3270ColourSchemeTests.cs`, the `ibm3270-scheme-*.png`
it writes). An intensified 3270 field gets `CharacterAttributes.Bold` from
`Ibm3270Emulator.CellFor`, and `TerminalRenderer` (the colour step after "Apply Bold attribute
by brightening the color") moves every bold colour 40 per cent of the way to white. So an
intensified field is never drawn in its scheme colour: in IBM 3279 the red of an intensified
unprotected field shows pink, in Reverse the black of an intensified protected field shows grey
on white, and in Green screen and Amber the bright colour turns almost white.

Not verified: whether a real 3279 or x3270 brightens an intensified field on top of its base colour. NOT fixed with the colour
schemes because it changes how IBM 3279 draws, which had to stay exactly as it was; it needs
Ronny's decision and, before that, a check of what a 3278 (monochrome, where intensified IS
brighter) and x3270 actually do. The scheme test checks the intensified base colours in the cells,
not in the pixels, and says why.

**Settled by the manual, 30 November 2026** (read from the PDFs in `docs\spec\IBM3270\IBM-manuals\`):
- A 3279 shows intensify as a COLOUR, not as brighter. GA33-3056-0 p. 3-5 and 4-12: base colour
  mode is protected+intensified = white, unprotected+intensified = red, protected = blue,
  unprotected = green. p. 3-6 and 4-14: monochrome mode is green, intensified fields white. p. 3-2,
  4-11, 5-7: with extended colour, an intensified field with no colour is white, and a field with a
  colour is that colour. No held manual says a given colour is also drawn brighter.
- A 3278 shows intensify as a brighter level (GA23-0059-4 p. 1-7; GA27-2890-4 p. 2-14, the
  contrast knob on p. 2-9 sets how much), and ignores colour values (GA33-3056-0 p. 3-4).
- So the fix: 3270 cells are not brightened by the renderer; intensify only picks the scheme's
  base colour (the schemes already carry the four). Whether a "3278" connection should keep a
  brighter level comes from the scheme too (Green screen two-tone already has a normal and a bright
  green).
- Related, also from the manual: a non-display field shows nothing at all, underscore and colour
  included (GA23-0059-4 p. 4-16, "non-display ... will override any extended field or character
  attribute"; p. 1-7). RetroTerm already does this; the comment in `Ibm3270Emulator.CellFor` cites
  p. 4-13 and should cite p. 4-16.

**Fixed 30 November 2026.** `Ibm3270Emulator.CellFor` no longer marks an intensified cell Bold, so the
renderer's bold brightening never reaches a 3270 cell; intensify picks the scheme's base colour and
nothing else. VT and TDV terminals keep bold drawn brighter (`AVt100KeepsDrawingBoldBrighter`). Green
screen shaded had unprotected intensified in web3270's red slot (#007700, darker than normal #00BB00);
it is now the bright #00FF00. `Ibm3270ColourSchemeTests.EachSchemeDrawsItsColoursAndTheBorderIsTheCellBackground`
checks all four base colours in the pixels for every scheme and that intensified differs from normal;
with the Bold flag put back it fails for all seven schemes. The non-display comment now cites p. 4-16.
## B30 - 3270 line 25 "blink" after Enter: measured, it is what the host sends (closed, not a defect)

Reported 29 November 2026 by Ronny, by eye: some line-25 symbols go out for a few milliseconds around
Enter. Measured the same day against the TK5 test container (s3270 with its trace on, plain TN3270;
the host refused TN3270E): an Enter on a TSO command line is answered by TWO records, a Write with WCC
X'C1' (no keyboard restore) and, 1 to 30 ms later, a Write with WCC X'C3' (restore). After the logon
password the gap is about 1.3 seconds. Between them line 25 shows "X SYSTEM" instead of X and the
clock, which is the flash.

x3270 does exactly the same (`Common/ctlr.c`, end of `ctlr_write`: a Write without restore while
waiting clears the wait and calls `vstatus_syswait`; the s3270 trace logged
`OIA_TWAIT OIA_LOCKED -OIA_TWAIT -> OIA_LOCKED`), and so does RetroIO. GA23-0059-4 p. 2-9 agrees
(only a write with restore, Reset or an SNA end bracket removes System Lock). Headless,
`Line25PublishedStatesTests` shows no half-built frame. So RetroTerm shows what the host asks for;
nothing to change. Decoded trace kept outside the repository.
## B29 - MCP terminal_send after IBM.CLEAR on a 3270 tab did not return; cause not found

Reported 29 November 2026 by a session driving Ronny's TK5 over the retroterm MCP tools (build
1.10.26.11 from 697ccdf with uncommitted changes), at about 11:32: `terminal_sendkey IBM.CLEAR`,
then `terminal_send "LISTC LVL(HERC02)\r"`, which did not return within 120 seconds; the MCP server
connection then closed. Whether RetroTerm crashed is not known.

Checked, 29 November 2026:

- RetroTerm writes no log file for that time: `%LOCALAPPDATA%\RetroTerm\Logs` (where
  `Logger.cs` writes) does not exist on this PC, and `%USERPROFILE%\.retroterm` holds only the TK5
  test settings file. The Windows Application event log has no RetroTerm entry between 11:00 and
  12:30, so there is no .NET crash report for it. No RetroTerm process is running now.
- Not reproduced headless. `src\tests\RetroTerm.Tests\Ibm3270\Ibm3270SendAfterClearTests.cs` runs
  CLEAR and then the SEND on a 3270 session over an in-memory connection, with the host silent and
  with TSO's blank-screen answer, and the same steps through the `CommandRegistry` the MCP tools
  call (WAITFOR READY, SENDKEY IBM.CLEAR, SEND); every step returns within milliseconds.
- Found on the way, and fixed: the `terminal_waitfor` before it timed out because the
  tail of a 3270 tab was always line 25 (fixed the same day, `Ibm3270WaitForTailTests`).

Measured 29 November 2026 against the TK5 test container with s3270: CLEAR on the ISPF primary menu got NO reply from the host for over four minutes (x3270's clock stayed on). So a silent host after CLEAR is real TK5 behaviour, and a SEND that waits for the keyboard to unlock would wait that long. Whether RetroTerm's SEND waits for the unlock, and why the MCP connection then closed, is still open.

Checked in the code, 29 November 2026: SEND on a 3270 tab (`TerminalSession.SendInputAsync`) did NOT
wait for the unlock. It typed straight into the locked keyboard, every key was refused, and SEND
reported success for text that never went in. Fixed: before each piece of text and each Enter or Tab
it reads the lock on the session thread, and on a locked keyboard it stops at once and fails with
`the 3270 keyboard is locked (waiting for the host), so nothing was typed ...`, naming WAITUNLOCK and
SENDKEY IBM.RESET. It never waits for the host, so a silent host cannot hold SEND or the MCP call
(`Ibm3270SendAfterClearTests`, three new cases). This does not explain the 120 s hang or the closed
MCP connection seen on 29 November: the old code returned within milliseconds headless too. That
part stays open until the steps are run on the published app against the TK5 test container.

Run on the published app, 2 December 2026 (src\publish\RetroTerm.exe, build 1.10.26.11 from
20eafb2 of 30 November, the copy Ronny has), against the TK5 test container as HERC04, through
the retroterm MCP tools: log on, ISPF menu, `terminal_sendkey IBM.CLEAR` (41 ms), then
`terminal_send "LISTC LVL(HERC04)
"`, which failed at once (1 ms) with the locked-keyboard message.
The host stayed silent after CLEAR, as measured on 29 November: `terminal_waitunlock` with a
150-second timeout ran its full 150 s and returned the timeout in words, and the MCP server went on
answering afterwards (`terminal_status`, then port 5715 still listening). So on this build neither
the 120 s hang nor the closed MCP connection happens: an MCP call longer than 120 s completes, and
the server keeps listening. What held the call on 29 November (an older build with the SEND that
typed into a locked keyboard) and why the server stopped listening from about 15:50 that day are
still not known; nothing seen in this run reproduces either. Left open until it is seen again.
## B3 - Rectangle functions: what the manual leaves open

`src\RetroTerm.Core\Terminal\Emulators\TDV\TDVEmulatorBase.cs`, `TryReadRectangle` and
`HandleFillCharacter`.

- **One to three corner parameters.** NDSAR, NDAAR, NDRAR, NDFC and NDDWA ignore a sequence with
  one, two or three parameters. The manual gives a default only for NO parameters ("full screen or
  whole work area") and says nothing about a partial list, so ignoring is a choice, not a reading of
  the manual.
- **NDFC with more than one character.** Section 5.43 says NDFC fills the rectangle "with a
  character or a string of characters", at most ten, but not how a string is laid out over the
  rectangle (repeat along each line, along the whole rectangle, restart per line). A string is
  counted as an unrecognised sequence and draws nothing. The test
  `NdfcWithAStringOfSeveralCharactersIsNotImplementedYet` pins that and must change when this is
  settled. Not checked against a real terminal.
- **Parameter errors are not latched.** The manual says an invalid rectangle "occurs as a parameter
  error"; this program ignores the sequence and records no error (NDRQ report type 5, bit 7).
  See the notes at `TDVEmulatorBase.cs` lines 623 and 2011.

## B4 - Origin Mode is DEC's, not the TDV's

Checked 8 October 2026 by reading the code and the manual, no terminal.

ND-12054-1 section 4.8 says that with Origin Mode on, line and column numbers are relative to the
work area and the cursor cannot leave it. The switch is private mode 6, `CSI ? 6 h` (table at the
start of the "ND Private Sequences" section of 5.64). `TerminalEmulatorBase.cs` keeps mode 6 as DEC's
DECOM, which is relative to the SCROLL REGION (`RowAddressingOrigin`, line 5194) and has no idea of
the TDV work area (`TDVWorkAreas`).

What follows from it:

- CUP, HVP and the rectangle functions NDSAR, NDAAR, NDRAR and NDFC never treat their coordinates as
  work-area relative.
- NDDWA (section 5.41) is also meant to put the cursor in the home position. It does not.

Fixing it means deciding how the TDV work area and the DEC scroll region relate when both exist, and
reading section 4.8 and 5.41 for what the cursor boundary is. Do it from the manual, with tests
written first.

## B5 - TDV `CSI m` and the manual's SGR table disagree

`src\RetroTerm.Core\Terminal\Emulators\TerminalEmulatorBase.cs` `HandleSgr`, line 3771, which the
three TDV classes inherit.

ND-12054-1 section 5.67 lists SGR 0 reset, 1 ignored, 2 low intensity, 3 ignored, 4 underlined,
5 slow blink, 6 ignored, 7 inverse, 8 invisible. `HandleSgr` is the ECMA-48 one: 1 is bold, 3 is
italic, 6 is rapid blink, 9 is strikethrough and 30 to 49 set colours. The rectangle functions now
follow the manual's table (so NDAAR with 1 does nothing), while a plain `CSI 1 m` still gives bold.
The 2215 test `Ndrar_RemovesTheAttributeFromTheRectangle` used to set bold with `CSI 1 m`, which is
how this was seen.

Not decided: whether the real terminals ignore SGR 1 (the manual says so for the 1200), whether the
TDV 2200 and 2215 differ, and what the 'Graphic Rendition Mode' switch (mode 62, ATTR / UNDERLINE /
SGR, `TDVEmulatorBase.cs` line 799) changes. Needs the 2215 and 2200 manuals read for their own SGR
tables before anything is changed.

## B6 - Widening pulls history back onto the screen; libvterm's corpus says it should not

`src\RetroTerm.Core\Terminal\Buffer\TerminalBuffer.cs`, `ResizeWithReflow`. Decided 10 October 2026
after Ronny's welcome screen came back from a shrink-and-grow with its logo in pieces.

`ResizeWithReflow` used to re-lay out the screen only. Narrowing pushed rows into scrollback at the
narrow width and widening never re-wrapped or pulled them back. When the window gets WIDER it now
takes the history and the screen as one document, so the rows a shrink wrapped are rejoined and, when
widening leaves room, come back onto the screen. Two limits, both measured: narrowing leaves old
history alone, and widening folds history in only from the row after the last old line that is longer
than the new width. The ring holds a fixed number of ROWS, and re-wrapping every old line at every
width a drag passes through deleted the oldest history of a full ring (10,000 rows became 3,308 over
one drag).

The libvterm script `69screen_reflow.test`, "Shell wrapped prompt behaviour", last step (`RESIZE 5,16`),
expects the opposite for that one case: the screen keeps its five rows in place, a blank row appears at
the bottom and the first prompt stays in history. We disagree on five assertions there (screen rows 0
to 3 and the cursor). They are recorded in `ExpectedFailures` in
`src\tests\RetroTerm.Tests\Conformance\LibVtermConformanceTests.cs` with the reason.

This is a choice, not a mistake: libvterm's scrollback lives in the host, outside the terminal, so it
cannot reflow history or pull anything back. Ours is in the buffer. Not decided: whether xterm,
Windows Terminal or a real DEC terminal fill a screen from history like this. DEC terminals could not
resize at all, and no capture of the others is held here. If a capture of xterm shows it keeps the
rows in place, this entry becomes a real defect and the old rule comes back.

## B7 - `TerminalSession_ShouldSendTDV2215SecondaryDA_WithCorrectFirmwareID` fails inside the full suite

`src\tests\RetroTerm.Tests\Session\TerminalSessionRealConnectionTests.cs`, the test of that name.

- **Seen:** red once, 23 November 2026, in a full run (`Category!=Hercules`; 1 of 7,256, reported
  time 2 ms). Run alone three times straight after, it passed each time. The run printed only the
  name, not the message, so the cause is NOT known.
- **What is known:** the test talks over a real socket on fixed port 9991 (no other test uses it)
  and waits with `Task.Delay(200)` and `Task.Delay(500)` before it asserts that a reply arrived.
  That is the shape CLAUDE.md ("Never wait on the clock and then assert") says fails on a busy
  machine. But a 2 ms failure did not reach those waits, so the sleep may not be the whole story.
- **Not done:** not reproduced, not fixed. The next step is to catch the message: run the file
  repeatedly in the full suite with `--logger "console;verbosity=normal"` until it fails. Then
  replace the sleeps with a deadline poll on the received replies, as
  `TerminalSessionTestServerIntegrationTests.WaitForResponseAsync` does.

**Decided 24 November 2026 (Ronny):** RetroTerm keeps PA1 then break, as the current x3270 source does (its comment says IBM PCOMM does the same). The defect left is the test's reference: Tk5AttnTests compares with the installed s3270 4.5ga6, which sends break only, so it stays red until it runs against an s3270 built from current x3270.

## B10 - TK5 printer: a JRP job begins on PRT4 and no byte ever reaches the printer

`src\tests\RetroTerm.Tests\Hercules\Tk5PrinterTests.cs` (category Hercules, needs TK5) starts
PRT4 from the JRP console and prints two class G jobs through RetroTerm's 3287 session, with every
byte recorded by a relay in front of it. Found 23 November 2026. Usually green; red when this happens.

What is known, from the Hercules log (`mvs-tk5\log\3033.log`) and the relay:

- Three jobs of the 24 submitted that day: JOB00676 (17:18:56), JOB00692 (17:42:58) and JOB00697 (17:49:19).
  For each, JRP logged `JRPI400 ... BEGINNING ON PRT4(CUU0C7)` and never `JRPI403 ... ENDED`, and the
  relay saw NO byte from the host to the printer after the telnet negotiation. JOB00676 was the
  first job after starting PRT4, JOB00692 the second, JOB00697 the first.
- In the runs that worked, the printer sent the host nothing after the negotiation (IAC WILL/DO
  TERMINAL-TYPE, BINARY, END-OF-RECORD). For the three failed jobs the printer's side was not
  decoded (the failure report showed only the host's side then; it shows both now).
- Hercules sends a write to a 3287 client the moment the channel program runs it
  (`source\hyperion\console.c`, `loc3270_execute_ccw`, the `write:` block and `sendto_client`), and
  answers with channel end and device end at once. So the write was not run, or not issued.
- The begun job is not lost: the next time PRT4 was started, JRP printed it first (JOB00692 and
  JOB00697 both came out at the start of the next run). The test prints such leftovers before its
  own jobs and leaves them out of the checks.

What is not known: whether RetroTerm's printer, Hercules or JRP holds the job. Next step, on the
Hercules console (which only Ronny can type into): `t+00C7` before a run, `t-00C7` after; the CCW
trace then shows whether VTAM issued a write to 00C7 for the job that hung, and what came back.

**Traced 23 November 2026 (Ronny typed `t+00C7` in the Hercules console; four runs of
`Tk5PrinterTests`, one lost a job). From `mvs-tk5\log\3033.log`:**

- Job 716, 19:38:39: `JRPI400 HERC03P1 JOB00716 BEGINNING ON PRT4`, then at once
  `HHC01334I 0:00C7 CHAN: ORB ... CCW:00813010`, the write (`ccw 0D813048 ... C8D9E3E3...`,
  "HRTT PRINTER JOB"), `stat 0C00` and the I/O interrupt, then `JRPI403 ... ENDED`.
- Job 717, 19:38:49: `JRPI400 HERC03P2 JOB00717 BEGINNING ON PRT4` and then NOTHING for 00C7:
  no ORB, no CCW, no interrupt, until the test drained PRT4 at 19:40:47.
- At the next start, 19:41:10, job 717 begins again and its writes go out at once.

So MVS never started a channel program for the lost job. No byte was ever offered to the device,
so neither RetroTerm nor Hercules' 3287 code is involved: the job is held inside JRP (or the MVS
I/O path below it) before any I/O is issued. Why JRP stops there is not known; JRP is TK5's own
printer program and its source is not in this repository. RetroTerm cannot fix it; the test
reports it when it happens.
## B11 - JRP console screen: message pieces in odd places, not compared with s3270

While the JRP console showed messages as they happened (PF1), RetroTerm's screen had pieces of
messages where none should be: `JRP100I OK` starting in column 69 of a row that already had one,
a lone `0` in column 1, `,S=N` at the end of the PF key legend row and `000000` at the end of the
`Enter JRP command ==>` row (23 November 2026, `Tk5PrinterTests` output). JRP writes one record per
message line: SBA to the line, SF, SA, then the text, some of it 81 characters after the SF, so it
runs one position into the next row (decoded from the console's records the same day). Whether a
real 3270 and s3270 show the same pieces has NOT been checked; the screen was not compared. The
test reads JRP's answers from the records, not the screen, so it does not depend on this. Next
step: run the same JRP keys in s3270 and RetroTerm and compare the screens, as the guide tests do.

## B9 - 3270 Attn at TSO's READY: the screen after the next Enter differs from s3270

`src	ests\RetroTerm.Tests\Hercules\Tk5AttnTests.cs` (category Hercules, needs TK5) logs in,
goes to READY, presses Clear, Attn, then Enter, in s3270 and in RetroTerm, and compares every
screen. Found 23 November 2026. It is red. Cause found the same day: the two terminals send
different bytes for Attn, and the two x3270 sources disagree about which is right.

Measured, 23 November 2026, same steps, s3270 run with `-trace -tracefile`:

- s3270 (`s3270 v4.5ga6`, the copy named in tk5-tests.json) sends for Attn only `FF F3`
  (IAC BREAK). No PA1. Its Enter then sends `7D 40 40` and the host answers
  `F1 C3 11 C1 50 1D C8 D9 C5 C1 C4 E8 40 1D 40 11 C2 60 13`: Write, WCC C3 (reset, restore,
  reset MDT), SBA row 2 col 1, SF intensified, `READY `, SF default, SBA row 3 col 1, IC.
- RetroTerm sends `6C` (PA1, short read) and then IAC BREAK. Its Enter sends `7D 40 40`, and the
  host answers with TWO records: `F1 C1 11 5D 7F 1D 40 1D C8 4F 1D 40 11 C1 50 13` (Write, WCC C1:
  reset and reset MDT but NOT restore; SBA 1919, SF, SF intensified, `4F` = a bar at row 1
  col 2, SF, SBA row 2 col 1, IC) - this is TSO answering the PA1 - and then the same READY
  record s3270 got.
- RetroTerm applies both records correctly: the second Write does not erase, so the bar from the
  first stays on row 1. The screens differ because the HOST was sent different things.

Why the bytes differ: x3270's `Common\kybd.c` Attn_action, plain TN3270 case, read
23 November 2026 from github.com/pmattes/x3270:

- tag `4.5ga6` (the installed s3270): `net_break(0)` only.
- `master`: `ctlr_read_modified(AID_PA1, false); net_break(0);`, commented "This is what PCOMM
  does in plain TN3270 mode: PA1, then TELNET BREAK". RetroTerm (`Ibm3270Emulator` ATTN,
  RetroIO `Display3270.Attn`) follows master. The commit that added it was not found.

No IBM manual held here describes Attn on a plain TN3270 connection, so neither version is the
spec. Open: which one RetroTerm should follow is Ronny's decision. Following 4.5ga6 makes the
test green; following master needs an s3270 built from master as the oracle.

## B22 - Once, PF3 from TK5's ISPF menu under s3270 showed CLST020 instead of READY

Seen once on 24 November 2026 in a Scenario10 run with s3270: PF3 from the ISPF primary menu showed
"CLST020 LIST data set not allocated" instead of READY. It did not happen again and the cause is not
known. If it comes back, keep the s3270 trace of that run.

## B26 - Telnet: TERMINAL-TYPE IS is sent without the host asking (RFC 1091)

Found 28 November 2026 while fixing the window-size option next to it. When the host sends
`IAC DO TERMINAL-TYPE`, `src\RetroTerm.Core.Protocols.Net\TelnetConnection.cs` answers
`IAC WILL TERMINAL-TYPE` and at once sends `IAC SB TERMINAL-TYPE IS <name> IAC SE`. RFC 1091 has
the client send IS only in reply to the host's `IAC SB TERMINAL-TYPE SEND IAC SE`, and a host that
sends SEND gets no IS for it (the subnegotiation is not read). Hosts used so far accept the early
IS, which is why nothing has failed. Not fixed: it needs the client to read the SEND
subnegotiation, and a test against a host that only answers SEND.
The window-size option beside it (RFC 1073, NAWS) was fixed the same day: the size now goes out
after the WILL, and only once the host has asked.

## B28 - Media and other unnamed PC keys send a VT function-key sequence

Found 28 November 2026 by the new Key Reference test (`KeyReferenceFollowsTheTerminalTests`),
which presses every Avalonia key on a real terminal canvas. `TDVKeyBindingConfiguration.AvaloniaKeyToVK`
(`src\RetroTerm.Core\Terminal\Input\TDVKeyBindingConfiguration.cs`) ends its table with
`_ => avaloniaKey`: a key it does not name is handed on as its Avalonia number, as if that number
were a Windows key code. Several Avalonia numbers are the codes of other keys, so on a VT tab the
browser keys and the volume keys send F11 to F20 sequences (BrowserBack sends `ESC [23~`, the F11
code; VolumeUp sends `ESC [34~`, F20), and Help sends what Page Up with Ctrl+Alt+Shift sends. The
Key Reference page shows them, because it lists what the keys really send. Not fixed: the same
conversion feeds the TDV key-binding popup and the virtual keyboard, so returning "no key" for an
unnamed key needs those checked too.



## B42 - The zoom dropdown in the bottom row does nothing in the release build

Reported by Ronny on 2 December 2026 in the Release publish of `ui-style-guide` 9cae92b: picking
a percentage in the bottom row's zoom dropdown does not zoom the terminal, and Ctrl+plus does not
move the dropdown. NOT reproduced headless. `ZoomDropdownTests` captures the keyboard for the
terminal as the app does, clicks the real dropdown with the mouse, clicks 150% in its list, and the
terminal's zoom becomes 150 and the picture grows (`zoom-dropdown-150.png`); a ZOOM step then moves
the dropdown. The handlers (`OnZoomSelectionChanged`, `SyncZoomSelector` in
`src\RetroTerm.Desktop\MainWindow.axaml.cs`) look right, nothing sets the zoom back, and the window
has no activation handler. What the headless test does not have: the list as a separate popup
window, and the real window's size and monitor scale. The dropdown, the View menu's zoom entries
and the ZOOM command now all go through ZOOM (one behaviour, one place), but the reported fault
stays open until it is seen in the real window and its cause found.

## B43 - TDV 2200 DCS L: two firmware rules for a malformed string are not done

The TDV 2200 does DCS L n s ST (lamp n 1 to 4; s 0 off, 1 on, 2 blink) as the TDV 2200/9 S
firmware, Rev. Lev. 22, does at 8B9E (`TDV2200Emulator.HandleDCSSequence`, tests
`TDV2200LampControlTests`). The rules come from the new-planc session's C core (RetroTermWeb
c/src/parser.c, test dcs_lamps), not from a reading of the ROM bytes in this repository. Not done:

- A wrong n (8BA3, 8BA4): the firmware leaves the string and what follows is ordinary input. Here
  the rest stays inside the DCS until ST and is thrown away.
- A byte other than ESC after s (8BB1): the firmware takes it and ends the string; what follows
  is ordinary input. Here it is kept inside the DCS until ST.

Both need the shared escape reader (`EscapeSequenceParser`) to let an emulator end a DCS in the
middle and hand the remaining bytes back as ordinary input. It cannot, and it hands DCS payload on
in chunks and at ST, not one byte at a time.

What SINTRAN sends is known and works: PED's start text, captured from a live session to D100 on
20 August 2026 (`PedStartupCaptureTests`), is four separate strings, ESC P L10 ESC \ through
ESC P L40 ESC \, each ended by ST. So the two missing rules only matter for a host that sends a
malformed DCS L.

## B44 - TDV modes 30 and 78: no manual held here says what they do (stays open)

SINTRAN sends `ESC [ 30 ... l` at program start for TDV 2200 types 53, 80, 83, 90, 93, 100 and
103, and `ESC [ 78 l` (one table file also `CSI 78 h`) for types 100 and 103. Neither the TDV 2200/9
User's Guide, the TDV 2215 Functional Specifications nor ND-12054-1 lists mode 30 or 78. Nothing is
invented: both are counted as unhandled (`mode 30 reset`, `mode 78 set/reset`) and do nothing.
Needs a manual or the firmware bytes.

## B45 - TDV: a control character inside a control sequence (kept as is 4 December 2026; to measure on hardware)

SINTRAN types 100 and 103 (one table file) send `ESC [ > BS h` (`1B 5B 3E 08 68`). The shared
parser carries out the BS (the cursor moves one column left) and then ends the sequence as
`CSI > h`, an empty ND private mode list, which is counted as `CSI > mode (none) set`. No TDV manual
or firmware note held here says what a TDV does with a C0 control inside a sequence, so this is not
changed. Asked.

**Decided by Ronny, 4 December 2026:** keep it as it is (the BS is carried out, as ECMA-48 and the
VT terminals do), and measure it on a real terminal when one is connected: send
`1B 5B 3E 08 68` (`ESC [ > BS h`) after writing `ABC` at column 1 and see whether the cursor ends at
column 3 (BS obeyed) or column 4 (BS ignored), and whether anything is shown. The same probe can be
run against RetroCore's TDV 2215 emulator, which runs the real 2215 firmware (B58). A probe script
for this belongs in the TestServer's TDV menu so it can be pointed at any terminal.

## B46 - TDV: CSI parameter errors are counted, not latched (open)

ND-12054-1 sections 5.52 and 5.64 say an undefined parameter is ignored and "a parameter error
occurs"; report 5 bit 7 is the CSI parameter error (5.48). The emulator counts the sequence as
unhandled but latches no error, so `ErrorConditionBits` stays 0.

## B47 - TDV 1200: a '>' mode list mixing defined and undefined modes (open, asked)

`ESC [ > 4 ; 8 h`: mode 4 is defined (key click), 8 is not. ND-12054-1 5.64 says "For undefined
parameters the sequences are ignored and a parameter error occurs." Whether that ignores the whole
sequence or only the undefined number is not plain. Today mode 4 is obeyed and 8 is counted
(`TDVEmulatorBase.HandleNdPrivateModeList`). Asked.

## B48 - TDV 1200: are sequences shown as text in 2115 mode? (open, asked; TDV 2200 settled from its ROM)

The TDV 2215 Functional Specifications (3.1, 7.9.2) say that with Extended Control OFF the ESC of
every sequence except ESC Q is ignored and the rest displayed; that is done for the TDV 2215 since
4 December 2026. ND-12054-1 5.64 says only "To exit from 2115 mode, the sequence 1B 51 must be
sent", and the TDV 2200/9 User's Guide says "Attr. Off" makes the terminal TDV 2115 compatible.
Neither states the text rule, so the TDV 1200 and TDV 2200 still carry out sequences in 2115 mode.
Also open: 2215 section 7.9.1 says "ESC 0 will turn the Extended Control switch on", while 3.1 and
7.9.2 say ESC Q. ESC Q is done; ESC 0 is not.

**TDV 2200 main board ROM, read 8 December 2026 (U93 965090):** control byte 1Bh goes through the
table at 2473 (3EDB) to 26D2. While 5F22 is clear, 26D9 reads the next byte: Q sets 5F22 (26E1),
anything else goes to 2320, the ordinary byte handler, so it is shown as text and the ESC is gone.
That is the 2215 rule, on the TDV 2200 too. 5F22 sits among the set-up bytes (5F20, 5F24, 5F2A)
and nothing in either ROM clears it outside the set-up load; GUESS, NOT VALIDATED: it is the
"Attr. Off/On" set-up item. Not built: RetroTerm's TDV 2200 still carries out sequences in 2115
mode (ShowsSequencesAsTextIn2115Mode is false for it). **Built 8 December 2026 (Ronny decided to
follow the ROM):** the TDV 2200 now drops the ESC and shows the next byte in 2115 mode, and only ESC
Q leaves it; the measured cases agree (B-csi-66l-then-csi-c shows CSI C as text after CSI 66 l;
B-csi-66l-esc-q-csi-c). 82 measured host cases went green (B61 317 to 235). Five tests that left
2115 mode with CSI 66 h, answered the secondary DA or reset with ESC c in 2115 mode were rewritten to
the ROM. B48 stays open for the TDV 1200 only. With 5F22 set, 26E7 reads ONE byte after ESC and dispatches it at 2718 ([, A-L, N, O,
P, ^, H, #); any other byte, intermediates 20h-2Fh other than # included, ends the sequence with
nothing done. Built for ESC ' only (TDV2200Emulator.ConsumeByteAfterEscape,
Tdv2200TextModeEscApostropheTests), which also turns the measured case B-esc-27 green (B61 now
317). Tried the same day for every byte 20h-2Fh but #: 13 existing tests go red, among them the
national character set choice ESC ( x (TDV2200AdvancedFeaturesTests ISO646), the ten character sets
(TDVTerminalTestsComprehensiveTests), ESC " in text mode (Tdv2200NotisBgChartTests) and the
Norsk Data modes report. Those features came from documents; the ROM and the measured cases B-esc-20
and B-esc-28 say the main board drops them. **Built 8 December 2026 (Ronny decided to follow the
ROM):** with extended control on, ESC plus any byte 20h-2Fh but # is dropped in the terminal's own
text. 14 more measured host cases went green (B61 235 to 221). The tests were rewritten: ESC % and
ESC ( change nothing and the next byte is shown; tests that sent ESC " or ESC / without a US now send
the US first, which is what ND hosts send (NOTIS-BG capture 2026-12-05 line 1387: 1F 1B 22 35 3B 30 68
18; GRAPHIC-TERM's detection burst starts with US, nd-graphic-terminal-analysis.md). A host that sends
ESC " without US gets nothing done, as on the real terminal.

## B49 - TDV 1200 manual: chapter 4.4 and section 5.64 disagree about mode 7 (open, asked)

ND-12054-1 section 5.64 (the RM/SM table) gives mode 7 "Vert. editing mode" as Reset FOLLOWING,
Set PRECEDING, the same as TDV 2215 Functional Specifications 8.7.1 (RM FOL, 1.SM PRE). Chapter
4.4 of the same ND-12054-1 prints SET MODE: FOLLOWING and RESET MODE: PRECEDING, and its wording
of the direction ("FOLLOWING - A line insertion causes the contents of the cursor line and the
following lines to be shifted up") also disagrees with the 1200 User Guide ND-12045-1 (Display
menu: Following moves the cursor line and the lines below DOWN on an insert). Since 4 December
2026 the two tables and the User Guide are followed (VerticalEditingModeTests). Chapter 4.4 is
taken to be a misprint; that is not proven. Also not stated anywhere: whether PRECEDING is
bounded by the top of a scrolling region (it is, mirroring FOLLOWING), and the TDV 2200/9 S
User's Guide lists the switch but not its number (the 2215's number 7 is used for the 2200 too).

## B50 - TDV 1200 and TDV 2200: does the Graphic Rendition Mode switch block SGR? (decided 4 December 2026; start position open)

The TDV 2215 Functional Specifications say SGR has effect only in the switch's SGR position (4.2.3
"In the ATTR. state the terminal will not react to the SGR code"; 8.7 SGR "effect only if the GRM
switch is set to SGR"); that is done for the TDV 2215 since 4 December 2026. The TDV 2200/9 S
User's Guide lists the same three positions (Attr. / Underline / SGR) and says SGR goes with
Extended Control On, but does not state the rule. ND-12054-1 5.64 gives the TDV 1200's mode 62 only
two positions, ATTRIBUTE and UNDERLINE (no SGR position), "included for historical reasons", and
its SGR section 5.67 does not mention the switch. So the TDV 1200 and TDV 2200 still obey SGR in
every position, and the TDV 1200 still walks three positions (ATTR, UNDERLINE, SGR) like the 2215.
Also not done on any model, though 4.2.3 states it: "When the GRM switch is changed, the screen
will be erased", and the ATTR and UNDERLINE meanings of SO and SI.

**Decided by Ronny, 4 December 2026:** SGR stays on in every position on the TDV 1200 and TDV 2200.
The TDV 1200 no longer walks to an SGR position: SM stops at UNDERLINE, as ND-12054-1 5.64 gives
it (TDV-EMULATION-CHANGES.md entry 10). Still open: the 1200's position after a reset, which its
manual does not give, and the screen erase and SO/SI meanings from 2215 4.2.3. Ronny wants these
checked against real firmware where it exists (see B58).

## B51 - TDV 1200 NDSSKL and SEE: what the manual leaves out (open, asked)

NDSSKL (ND-12054-1 5.55) and SEE (5.65) are decoded since 4 December 2026 (docs/TDV-EMULATION-CHANGES.md
entry 6). What the manual held here does not say, so is not done or is kept as it was:

- **The editing extent at power on.** SEE's parameter default is 0 (the entire page), but no
  power-on value is given. It stays the active line, which is what ICH and DCH did before.
- **How the soft-key level is shown.** The level and the "suppress labels" choice are kept, but
  nothing draws the soft-key labels by level. ND-12045-2 describes the three soft-key sets
  (CTRL+P6, P7, P8) but not which NDSSKL level each one is, nor how NDSSKL 4 to 6 relate to ND
  private modes 5 and 6 (PUSH-key and PROGRAM-key labels).
- **ICH with too little room.** 5.30: "If there is not enough space for the characters to be
  inserted within the editing extent, the sequence is ignored." Not done; the characters are
  shifted off the end as before.
- **Origin Mode and the Horizontal Editing Mode.** 5.30 says the shifted part also depends on the
  Origin Mode switch, and chapter 4 has a PRECEDING setting that shifts towards the start. Neither
  is done; shifting is always towards the end.
- **The work area's edges.** TDVWorkAreas counts its boundary columns as outside the work area;
  SEE '>' follows that rule. Whether NDDWA's edges are inside or outside has not been checked
  against 5.40 NDDWA.

## B52 - TDV 1200 status line: the manuals say too little to build it (open, asked)

What the manuals held here say:

- ND-12045-2 (User Guide) page 54, "Error messages on the status line": error messages are
  written "on the status line, just above the soft key labels in the bottom of your screen". First
  "ERROR! (Push CLEAR key)" appears; CTRL + P5 replaces it with the message itself, for example
  "Receive Buffer Overflow (Push CLEAR key)"; CTRL + P5 again goes on.
- ND-12045-2 page 56 and ND-12045.1 page 43: the power-on self-test messages (Configuration
  Error, RAM Test Error, PROM Checksum Test Error, Communication Error Ch.A / Ch.B / with
  Keyboard, CRT / DMA / Timer Controller Error) go on the status line.
- ND-12054-1 (Functional Specifications) 5.20 DCS lists "Messages displayed on the status line"
  among the things a device control string controls, and gives no format for it.

What is missing, so nothing is built:

- Which screen row the status line is, and whether the 25 host lines move up or the status line
  covers one of them.
- Whether the host can write it: the DCS format (introducer letter, parameters, how long the text
  may be, how it is cleared) is not given anywhere held here.
- Which errors the emulator should report there at all: RetroTerm has no receive buffer that can
  overflow and no self-test, so the only listed messages that could happen are none.
- How it looks (inverse, highlighted, framed) and whether it blinks.

Needs a TDV 1200 firmware dump, another manual, or a photograph of a real terminal showing it.

## B53 - TDV 2215 privacy message: what the manual leaves out (open, asked)

PM (ESC ^ text ESC \) is built since 4 December 2026 (docs/TDV-EMULATION-CHANGES.md entry 9),
from TDV 2215 Functional Specifications 8.5 and 7.9.2. Not stated there, so chosen and written down:

- **The size of the receiver buffer.** 7.9.2: characters after ST are "stored up to the capacity
  of the receiver buffer". No capacity is given, so nothing is dropped; the held bytes grow
  without a limit until CLEAR.
- **The last line is blanked first.** The manual says the message is "displayed on the last line"
  and the line is "restored" afterwards; whether the rest of the old line stays visible beside a
  short message is not said. It is blanked.
- **ESC inside the string that is not ESC \\.** ESC is below 20 hex, so it is ignored like any
  other control code and the byte after it is taken as text.
- **The characters are drawn as plain ASCII**, not through the national ISO 646 variant or the
  character set in use, and with no attributes. Not stated.
- **CLEAR before ST.** Not described; it removes the message all the same.
- **The 4024 is UNWIRED from the 2215 (21 December 2026, Ronny).** Everything below that says the
  2215 types through, draws or names keys by the 4024 describes 20 December 2026 and is no longer
  what happens. The 4024 work (commits e810ba70, 7731f988, 8fafc1e2, fae77503) assumed the TDV 2215
  uses the "4024" keyboard and drew it from a text chart of key-matrix names with sizes made up;
  there is no photo or manual of a 4024. Photos of a TDV 2215 keyboard (the Tandberg hardware
  folder, TDV-2200 photos) show the same physical layout as the 4580/NOTIS keyboard. The defect it
  caused: a PC key on a 2215 was resolved to a 4580 grid position (PC Escape is G0, ESC) and that
  position was then looked up on the 4024 table, where G0 is DEL, so PC Escape sent 7F. Now, as
  before 20 December 2026: the desktop keyboard, the on-screen keyboard (the 4580 picture, title
  "TDV2200 Virtual Keyboard"), the special keys bar (the 4580's keys and names, FUNK and ORD
  included) and SENDKEY (TDV.ESC is G0, 1B; TDV.HJELP is accepted) of a 2215 all go through the
  TDV 2200's registry. The 4024 classes, tables and their own tests are kept, not called from any
  key surface (`Tdv2215PcKeysSendWhatATdv2200SendsTests`). What stays:
  - CLEAR: G13 (PC Alt+O, the on-screen ORD key, SENDKEY ORD or G13) still ends a 2215 privacy
    message and sends nothing (`TerminalSession.TryGiveKeyToGraphicsBoard`); with no message up,
    G13 sends the 4580's ORD (ESC [ 0 8 _).
  - PRINT: G52 (the 4580's SKRIV, PC Alt+P) sends the TDV 2200's bytes, ESC [ 4 4 _ (Shift:
    ESC [ 4 5 _). The Printer Mode setting is kept (printer_mode, Manage Connections, CONNSAVE) but
    no key reaches the code that reads it (`TDV2215Emulator.PressPrintKey`), so it changes nothing
    today: Local/Rem. no longer prints the screen and Remote no longer sends CSI i.
  - OPEN: which keyboard (item number) and legends the TDV 2215 really has; a source is needed (a
    manual, a keyboard label or a photo of the legends). The photos show the 4580 shape. Until
    then the LOCK/CAPS, MODE, BREAK and code-table items below are the 4024's and not used.
- **The CLEAR key on the 2215 (done 20 December 2026).** The 2215 now has its own keyboard, the
  4024 (`Tdv4024Keyboard`, every row of the layout file 961292 rev 2). CLEAR is G13, code FBh (line 156).
  `TerminalSession.TryGiveKeyToGraphicsBoard` takes G13 while a 2215 privacy message is up and calls
  `PressClearKey()`, from every key surface; the PC key is Alt+O (the shared PC map presses G13 with it).
  Ctrl+F4 does NOT clear on a 2215: F54 is CSI on the 4024 and unused with Ctrl. Still open:
  - the other things CLEAR does (6.3.6: the ERROR indicator, the printer routines, the lamps under
    the CLL switch);
  - **Typing on a 2215 (done 20 December 2026).** A TDV key press on a 2215 now goes position ->
    4024 code (`Tdv4024Keyboard.KeyboardCode`) -> the firmware's handling of that code
    (`Tdv2215KeyCodes`, key_code_dispatch 21BA, docs/spec/TDV1200/ROM/ghidra-command-lists.md
    "Keyboard codes: what each one does"), through `TerminalSession.PressTdv2215KeyAsync` from the
    desktop keyboard's mapped keys, the on-screen keyboard and SENDKEY. The TDV 2200 and 1200 are
    unchanged. Typed PC characters (the text path) still go out as the character's byte, which is
    what 00h-7Fh does on the 2215. Still open, each sends NOTHING and logs why:
    - LINE (FAh): 3FB8 and 3FE2 not read;
    - MODE pressed twice (F8h F8h): 36DE, 0040, 25B4, 3755 not read. MODE itself is G53 with Shift
      (settled by the keyboard ROM, below) and is pressed by SENDKEY G53 with shift and by the
      on-screen G53 with Shift;
    - PRINT (FCh, FDh) by Printer Mode (done 20 December 2026): a per-connection setting
      (printer_mode: local, the manual's default LOCAL/REM in 4.2.14; remote; log), in Manage
      Connections for a TDV 2215 and in CONNSAVE/CONNECT/terminal_open. Local/Rem. prints the screen
      through RetroTerm's local print (the CSI 0 i path) and sends nothing; Remote sends CSI i, and
      FDh CSI 4 i, with Extended Control on; Log does nothing. Still open: the host cannot set
      switch 69 (SM/RM), the line-by-line printing of Log mode is not modelled, and print_screen
      3EF0 itself is not read, so whether the 2215 adds a form feed or prints the status line is
      RetroTerm's local print rule, not the firmware's;
    - any key in Transparent operation: send_byte_to_host calls 3675 first, not read;
    - a push key whose text holds another push key code (A0h-AFh) or a local key (F8h-FDh);
    - the push key text length (12, 32 or 48 bytes by `pushkey_length_for_number` 1EA5) is not
      applied, and RetroTerm's push key store is not the 2215's set-up store (key n = code AND 0Fh
      plus 1 in RetroTerm's numbering);
    - BREAK (F9h) gives the connection RetroTerm's own break (telnet BREAK) and uses up the next
      key code (24BD); what bit 4 of the line chip's register 5 does on a real line is not read;
    - CLEAR (FBh) without a privacy message: the lamps and the rest of 24CF are not modelled;
    - Lock and Caps (done 20 December 2026, from the keyboard ROM, below) are kept by the keyboard
      (`Tdv4024KeyboardState`, held by `TDV2215Emulator.Keyboard4024`) and pressed as C0 (LOCK) and
      E0 (CAPS) through `PressTdv2215KeyAsync`, so SENDKEY TDV.LOCK / TDV.CAPS work. Still open: the
      Lock and Caps lamps (P2 bits 6 and 7) are shown nowhere, not on the on-screen 4024 either; a
      PC Caps Lock acts on typed text only, which goes out as the character's byte; with Ctrl and
      Shift both held the Lock is left latched, because the ROM lets it go only if Shift went down
      before Ctrl (CheckSpecialKeys handles CTRL first) and RetroTerm does not know the order;
    - SENDKEY names on a 2215 (done 20 December 2026): a name is looked up in the 4024's layout
      file first (`Tdv4024Keyboard.TryFindPosition`: legend, SHIFT/LOCK/CTRL/CAPS, or position), so
      TDV.ESC presses F53, and a 4580 name the 4024 does not have (TDV.HJELP) is refused. Until then
      TDV.ESC pressed G0, which is DEL on the 4024;
    - the special keys bar of a 2215 (done 20 December 2026) carries the 4024's legends (CLEAR on
      G13), or the position for a key the file gives no name, and presses keys by position;
    - a desktop key press is handed to the session thread before it is sent, while a typed
      character is sent at once, so a character typed in the same instant could overtake a key;
  - **The on-screen keyboard of a 2215 is the 4024 (done 20 December 2026).** `Tdv4024KeyVisualLayout`
    puts each key where the key grid drawing in "Keyboards Technical Info" puts its name, with its
    layout-file legend; `VirtualKeyboardPanel.Draws4024Keyboard` draws it in theme brushes only and
    sends every press to `TryPressTdv2215Key` (LOCK and CAPS included); the 4580 for the 2200 is
    drawn as before. Still open: the drawing gives no key sizes, so every key is drawn the same size
    and the space bar's width (B2 to B9) is a choice; the national layout list and key bindings are
    hidden for the 4024, as they are the 4580's;
  - **Settled by the keyboard ROM (20 December 2026).** The 8048 ROM 961292 2 (file 961292
    2.2716.u8, checked byte by byte, with its disassembly 961292 2.asm) settles what the layout file
    left open: G53 with Shift is F8h, MODE (ROM 527h = F8h, flags 427h = 34h); the file's line 103
    "G53 --- 93" is really key G51 (ROM 52Fh = 93h, flags 42Fh = 34h, Normal 4AFh = 00), so G51 is a
    4024 key with Shift = 93h; Ctrl with Shift sends the Ctrl code (ProccessKey tests Ctrl first,
    lines 267-273; the Ctrl path reads only the Ctrl table, 342-358); Lock latches like a held Shift
    until Shift is pressed (DoLOCK 452-457, DoSHIFT 445-448, line 403); keys flagged "Shift, but not
    Caps/Lock" (G54 BREAK 3Dh, G52 PRINT 3Ch, G53 MODE and G51 34h) send their Shift code only with
    Shift itself held (L0145, 325-330); Caps toggles per press (DoCAPS 469-482) and sends the Normal
    code for keys flagged "Caps as Normal", the Shift way for the rest (368-374). All in
    `Tdv4024Keyboard.KeyboardCode` and `Tdv4024KeyboardState`, Tdv4024KeyboardTests. The FUNK button
    stays off the 2215's special keys bar although G51 is a key (Ronny).
  - **Still open: BREAK G54.** Its key-table row gives FE/F9/F4, and the ROM also has a special-line
    path (ProccessBreak/StartBreak/EndBreak: F9h when pressed with Shift held, FEh when let go).
    Which one the key is wired to needs the 4024 schematic (sintran.com) or a real keyboard.
- **The TDV 1200 and TDV 2200** do not list PM; there ESC ^ goes on to the parser as before.
- **8-bit PM (9E hex)** is not recognised; only ESC ^.

**4024 review dropped (Ronny, 23 December 2026):** the 4024 is an odd keyboard little used with
SINTRAN; its code stays, not shown. Checked that day against the photo
(TDV-2215-keyboard-deskthority.jpg in the Tandberg archive) and the TDV 2215 Functional
Specifications (docs/spec/TDV2215/TDV2215-vs.md): DEL at G0 (top left) and ESC/CSI above the
number pad agree with both. Two places disagree between the manual and layout file 961292 rev 2:
the manual puts ROLL UP/DOWN either side of cursor DOWN (layout file: either side of cursor UP,
C47/C49) and PRINT in the top row above the typewriter area (layout file: G52, right block).

## B54 - TDV 2200 graphics model: the ND sources disagree with what RetroTerm assumes (open, asked)

RetroTerm's ND graphics (`ESC "` sequences, a 1024 x 780 grid) come from
`docs\spec\Tektronix\nd-graphic-terminal-analysis.md`. Where that came from (git log -S, 4 December
2026): the file was already in `a876110` ("fresh history for GitHub", 28 September 2026), so the
earlier history is gone. The file itself says it was reverse-engineered with Ghidra and nd100x traces
from `graphic-term-b00.test`, the TPE diagnostic program GRAPHIC-TERM (version B00, 1986-10-17). So
the `ESC "` byte layouts have an ND program behind them (a reading of its code, not a manual). The
resolution does not: its line is "~1024x780 (standard Tek 4014 grid)", an assumption from the Tek
4014, not from any ND document.

What real ND documents say (NDInsight search, 4 December 2026):

- ND-103200-A1 page 3: "ND 103211 Graphic Option ... Tektronix 4010/4014 compatible graphic
  terminal, with extensions for enhanced text manipulation. The resolution is 720 x 336 dots", 70 Hz.
- ND-322-A1: "Bit map raster scan, 720 x 336, 1 font down-loadable, Transparent mode".
- The Tempest terminal ND-110214 is 640 x 480, two planes (another terminal).
- ND-830005.3 chapter 7, the GRAPHIC-TERM test program, names the commands but gives no bytes:
  CLEAR-GRAPHIC, GRAPHIC-VIDEO, RECTANGLE-FILL, LINES, FONTS, PLOT-POINTS-LINES, GRAPHIC-MEMORY,
  POLYGONS, COPY-WINDOW, CIRCLES, ARCS, INKING, GRAPHIC-HARDCOPY; modes VMODE, TDMODE, PPMODE, IPMODE;
  and "Tektronix 4010 scaling" and "Tandberg scaling".

So the real screen is most likely 720 x 336 with the Tek 1024-wide addresses scaled onto it
("Tektronix 4010 scaling"), and a second "Tandberg scaling" exists whose numbers are unknown. Nothing
is changed until Ronny decides.

## B55 - TDV 1200 identity text holds "+NDGRAPHICS", which no ND source gives (open, asked)

`TDV1200Emulator` builds its capabilities text with `+NDGRAPHICS` (TDV1200Emulator.cs, the
`capabilities.Append("+NDGRAPHICS")` line). git log -S finds it already in `a876110` (fresh history,
28 September 2026); where it came from before that is lost. No ND document held here or found in
NDInsight names that string, or any TDV 1200 identity reply at all.

The TDV 1200 graphic option is real: ND-12054-1 section 3.6, and NOTIS-DRAW lists "110143 NOTIS
Terminal TDV 1200, with graphics". Its commands are not known, and RetroTerm draws no TDV 1200
graphics, so the text claims something the emulator cannot do. Not changed; Ronny decides.

## B56 - RetroCore terminal port passes telnet NOPs to SINTRAN as typed characters (RetroCore defect, open)

**Not a RetroTerm fault; written here because no RetroCore session was running (Ronny, 4 December
2026). RetroCore's own files were not touched.**

Seen on D102 (localhost:9102), served by `RetroCore.exe` from Ronny's test folder `HDLC2-TDV`
(exe dated 23 November 2026). Every 240 seconds an idle, logged-in SINTRAN line prints `??` after
the `@` prompt (`@????????` after 16 minutes).

Measured, 4 December 2026, one RetroTerm tab logged in as SYSTEM and left idle with the protocol
trace on:
- RX `3F 3F` at 11:12:00 and 11:16:00 on the tab that connected at 11:07:59, exactly 240 s apart
  and 240 s after the connect; a second tab showed the same at 11:09:23 and 11:13:23.
- 240 s is RetroTerm's default telnet keepalive (`TelnetKeepalive.DefaultSeconds`), which writes
  `IAC NOP` = FF F1 (RFC 854). Two bytes out, two `?` back: SINTRAN echoes each byte it cannot show
  as `?`.
- So the RetroCore telnet port hands FF F1 to the terminal as data. A telnet server must take IAC
  followed by a command byte (NOP is 241) as a command and drop it.

RetroCore has a filter that does this, `TelnetIacFilter` in the
`HackerCorpLabs.Emulation.Transports.Tcp` package (its AfterIac state returns to Pass on any other
command byte, dropping it). Either the 9102 terminal port does not go through that filter, or the
exe in that folder predates it. Not checked which.

nd100x is not affected: its telnet server (`src/ndlib/telnetserver.c`) drops IAC NOP the same way.

RetroTerm keeps the keepalive on by default, as Ronny decided on 30 November 2026 and again on
4 December. Since 7971c45 each NOP shows in the protocol trace as a TX `IAC NOP` line, so the cause
of a host's answer to it is visible. To close: fix the RetroCore terminal port, rebuild that exe,
and see an idle line stay clean for 10 minutes.

## B57 - GatewayLightsTests.TheLightsTakeTheThemesStatusColours failed in full runs (FIXED 4 December 2026: the window's light timer)

`src/tests/RetroTerm.Tests/Avalonia/GatewayLightsTests.cs`. Failed once in the full suite of
commit d35a9b4 (4 December 2026) with an expected colour of `#ff1e8eff`; it passed on its own, in
a run of all 1384 UI tests, and in the next full suite (9283 passed, 1 skipped, 4 December 2026).
The actual value from the failed run was not kept, so the failing line is not known for sure.

What is known:
- `#1E8EFF` is the Accent of RetroFrame's neutral "Dark" theme, which RetroTerm's Dark uses. The
  expected value is the first argument of each assert, `Colour(window, key)`, the window's resource
  at that moment. So the window's `UiAccentBrush` (or another brush with that colour) was the Dark
  one, and the light's Foreground was something else: the light had not followed the theme yet,
  or was resolved in another theme variant.
- The test class is in the `Avalonia` collection, so no other UI test of that collection runs
  beside it. The only other test class outside that collection that touches a window is
  `ProtocolMonitor3270Tests` (collection `ProtocolTracer`); it applies no theme. The
  non-collection `ThemeManagerTests` only read the theme list.
- Not checked: whether a job posted by the test before (a theme or mode change through RetroFrame's
  `Applied` event, or a window placement save) runs inside this test's `RunJobs` after
  `ApplyTheme`, and leaves the light's style on the previous theme's brush.

To close: keep the actual value when it fails again (xUnit prints both colours; save the run's output),
run the test after each test that changes the theme in turn to find the one it fails after, then
fix the shared state at its root. Not to be retried until green or marked flaky.

Seen again, 4 December 2026 afternoon: failed in a full run (9282 passed, 1 failed) after the
RetroFrame 132347 update that removed RetroTerm's own tab-scroll workaround. It has now failed in
two of the last three full runs (the settings-folder run, d35a9b4, and this one) and passed in the
tab run between them (6e4e1fd). It passes alone. Still open.

**Cause found and fixed, 4 December 2026.** Not the theme. MainWindow runs a 100 ms DispatcherTimer
(OnGatewayActivityTick) that sets the RX and TX lights from the real gateway counters: lit if a
message moved since the last tick, otherwise off. The test lit RX ("Receiving") and read it back;
when a tick fell in between, it turned RX off. Proved: with a 150 ms pause added between setting
and reading, the test fails every time with exactly the failure seen in the full runs (expected
#ff1e8eff, the accent; actual #ff555555, the dim colour), and passes with the timer stopped. The
test now stops the window's light timer first (MainWindow.StopStatusLightTimerForTesting). The app
is unchanged: in the app that tick is the point.

## B58 - The TDV questions B45, B47, B48 can be settled from real firmware: what exists (open)

Ronny, 4 December 2026: settle the open TDV behaviours against real ROMs where possible, and find
and reverse-engineer the ROMs that RetroCore does not emulate yet. Checked the same day:

- **RetroCore emulates the TDV 2215 only**, with its real 8085 firmware
  (`Nuget/HackerCorpLabs.Emulation.Machines.TDV2215` in the RetroCore repository, ROMs embedded in
  `src/Roms/Tdv2215Roms.cs`). There is no TDV 1200 and no TDV 2200/9 S machine there.
- **Its ROMs come from the public GitHub repository Supermagnum/Tandberg**, folder
  `TDV-2200/ROM-Files/TDV-2200 Base Unit TDV-2215` (U31 and U32 8 KB firmware, U33 2 KB, U63 4 KB
  character generator, U27 82S129 mapper, U55 82S131, U67 74S471).
- **The same repository holds a TDV 2200/9 S ROM set**, `TDV-2200S Base Unit TDV-2200-9S`: two
  2764 (U61 067141, U53 067142), 27128 U93 965090-24, 2764 U32 965094-24, 27128 U63 965115 (the
  character generator), 82S129 U27 965190, 82S131 U55 961127, 74S471 U67 961126. U55 and U67 are
  the same part numbers as in the 2215 set; the firmware and the mapper differ. The 2200/9 S is
  the terminal that SINTRAN types 90, 93, 100 and 103 name. Not yet looked at: whether it runs on
  the same board design as the 2215 (CPU, memory map), which decides how much of RetroCore's 2215
  machine it can reuse.
- **No TDV 1200 ROM was found.** That repository's TDV-5000 folder is PC keyboards (8051 keyboard
  controllers), not the 1200. Where a 1200 dump could come from is not known.
- **B47** (TDV 1200 mixed '>' list) needs the 1200 firmware, so it stays open. **B48** (2115 mode
  shows codes as text?) can be checked on the 2200/9 S firmware once it runs, and **B45** on both
  the 2215 and the 2200/9 S.

**First look at the ROM bytes, 4 December 2026** (downloaded and read, not disassembled yet):
- **The 2200/9 S main firmware is a close relative of the 2215's.** U93 (965090-24, 16 KB) starts
  `F3 C3 E8 01` (DI; JMP 01E8) where the 2215's U31 starts `F3 C3 E9 01` (DI; JMP 01E9), and both
  hold the text "ERROR NO.:". U32 (965094-24) holds the set-up menu texts ("Selection: Cursor up and
  down keys", "Error in EAROM, call System Operator."), so the same EAROM set-up design. The mapper
  PROM U27 differs from the 2215's in 214 of 256 bytes, so the memory map is not the same.
- **U61 and U53 are the graphic option.** U61 holds the text "TD720 FW067 V1.4 (C) Copyright Digital
  Engineering, Inc. 1984" and starts `C3 8C 0E` (JMP 0E8C). "TD720" fits the 720 x 336 dots of the
  ND 103211 graphic option (section 11 of TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md, B54). From
  memory only, not checked: Digital Engineering made the "Retro-Graphics" Tektronix 4010/4014
  add-on boards for other makers' terminals. If that holds, this is the firmware behind the `ESC "`
  graphics, and reverse-engineering it would settle B54 (the real resolution and scaling) and the
  graphics modes RetroTerm only counts today.
- No TDV 1200 firmware: NDInsight has none either (checked by NDInsight on 4 December 2026: no file
  named for tdv, 1200, 2200, 2215, 12054, 12045, rom, eprom or firmware; the ND disk images were not
  opened).

Next steps, in order: look at the 2200/9 S ROMs (load them into Ghidra as 8085, compare the memory
map with the 2215 machine's), then decide with Ronny whether RetroCore gets a TDV 2200/9 S machine;
ask NDInsight and Ronny for any TDV 1200 firmware dump.

## B59 - TDV 2200 graphics board (TD720): what its ROM says, and what is still not validated (open)

**Mode 17 settled, 5 December 2026 (Ronny: ESC "17h only answers).** The graphics plane is now always shown, as the TD720 board's picture is (its ROM has no hide command). ESC "17h only sends the identify text, and ESC "17l leaves the picture alone. NorskDataGraphicsModuleTests and NorskDataGraphicsRenderingTests are rewritten to match. The picture stays 1024 x 780 (Ronny), not the board's 720 x 336.
**NOTIS-BG chart, 5 December 2026** (ndinsight's test of build a9ca0b8):

- ESC "5;n h (do-not-scale flag F09F) is now done: coordinates are then board dots, and the ESC ENQ position is sent as dots too (0741/0752 test F09F; checked in Ghidra). F09F starts at 0 because the reset clears E000-FFFF (emu-tdv2200-9, 0E98-0EA3, not checked here).
- ESC / is parsed. The writing mode ESC /0d (draw) and /1d (erase) are done, 6 December 2026 (ROM 0351 -> 07E9; ESC FF sets draw again, 07A6 -> 07E8): erase writes vectors, text dots and fills transparent, and a line drawn again in erase mode is gone, as on RetroCore's firmware run. ESC /2d (invert) done 7 December 2026 (docs\PLAN.md T7): RetroTerm now keeps the board's own 720 x 336 dot picture (Td720Picture), every vector, point, text dot and fill goes through the board's three dot writers (table 08DD: OR, AND NOT, XOR), and the 1024 x 780 plane is painted from it. Lines are walked as the board's 0811-0972 walks them. The cross-hair (ESC /f) is counted but not drawn; RetroCore's run shows it puts nothing into picture memory.
- Line patterns done, 6 December 2026 (all read in the board's ROM in Ghidra; Td720LinePatterns.cs has the addresses): ESC ` and ESC a-d draw the board's five ROM patterns (0F4C-0F57), not the VT340's; ESC x, y, z draw the host's patterns from ESC /a and ESC /b or /c (both write F2C9; nothing writes F2D3, so ESC z stays solid); the board's own per-dot walk is run, which makes the first run of a line n dots and every later run n + 1, and starts the pattern again for every vector from its left end. The dots are worked out at 720 x 336 and spread over the 1024 x 780 plane. NOTIS-BG's line-chart grid is now dotted (NotisBgGridLineIsDottedOnTheScreen fails, solid, with ESC x broken). Not checked against a picture of the firmware's screen yet.
- Text and graphics are shown OVERLAID again (Ronny, 5 December 2026), replacing the earlier "hide the text while anything is drawn". The reason: ESC FF in graphics mode also erases the whole text screen. The board sends 84h, and the main board's routine at U32 9754 homes the cursor (124B) and erases to row 25, column 80 (153E); read and run with both real firmwares by the RetroCore session (Tdv2200GraphicsLinkTests.EscFfInGraphicsMode_ErasesTheTextScreenToo), not checked here. So NOTIS-BG's form is gone while the chart is up. RetroTerm now erases the text, homes the cursor and erases the picture on ESC FF (EscFfErasesTheTextScreenAndThePicture, fails with the text erase removed).
- Board text done, 6 December 2026: from a US until a CAN the board takes the text and draws it into its picture with its own font 0 (taken from ROM U53 at 296E into Td720TextFont.Table.cs), at its point, 9 dots per character, CR/LF/VT/BS/HT and the right, left, top and bottom edge rules as its ROM does them (00FA-0146, 0202-0283, 0647-072D, 0F8B-1148, 125D); the text screen gets none of it and its cursor is no longer parked at the last point (that stays for a TDV 2200 without the board). Measured on RetroCore's emulated TDV 2200 with both real firmwares: ABC after US drawn with these dots and absent from the text screen; HELLO with no US on the text screen only. Tdv2200BoardTextTests; four tests of the old label rule now run without the board.
- Board text size done, 6 December 2026: ESC 0 to ESC 3 set the board's F099 and F09A to 1 to 4 (ROM 0284 -> 02F3), in graphics mode and while the board has the text; each font dot is drawn as a size x size block, and the advance and line are 9 x size and 10 x size (0669, 0674, 1000-102F, 112F-1145). Measured on RetroCore's emulated TDV 2200 with both real firmwares: 2 x 2, 3 x 3, 4 x 4 dots and B at 18, 27, 36. Tdv2200BoardTextTests.EscZeroToThreeSetTheCharacterSize.
- Still not done, each named so it stays open:
  - The board draws a 9-dot graphics cursor inverted into the picture at the current point (an earlier RetroCore run). A later run (6 December 2026: GS, move to 512,384, US) showed no cursor dots at all; when, if ever, it is drawn is not known.
  - Board text, the parts not done: rotation F09E, proportional spacing F09D and font choice F0A3 (fonts 1-4 and 7-9) stay at their start-up values (0, 0, 0, read from board RAM by the RetroCore session); the commands that change them are read now (6 December 2026, Ghidra): they are ESC " n ; p ; q h through the table at 0430, whose routines store through 1BC6 (inline minimum, maximum, address; stored only in range): n 1 (046B) font F0A3, 0-4 or 7-9, then 1301; n 2 (0483) proportional F09D, 0-1; n 3 (048E) width F099 and height F09A, 1-10 each - DONE, Tdv2200BoardTextTests.EscQuoteThreeSetsWidthAndHeightApart; n 5 scaling F09F (done before); n 9 erase (0A5E); n 10 F062, 0-1; n 11 (04BC) rotation F09E, 0-1; n 12 F05C 0-1; n 13 F05D 0-2; n 15 F05E 0-1; n 16 F060 0-1; n 6 (12F2) calls 22E7, 1301 (the font routine), 1329, 1389 and 22F1, not read further; n 7 (045B) writes bit 5 of the board's output port 0 (0E63: F004, OUT (0)), cleared for p 1 (0D79) and set for p 0 (0D81). NOTIS-BG sends ESC "7;1h before each chart; what that bit drives is board hardware, not in the ROM, and RetroTerm does nothing with it; n 8 (0455) is the rectangle fill RetroTerm already has: 18EF scales the corners like vectors unless F09F is set, 191F fills through the current dot writer, so it follows the writing mode (whether its corners are inclusive like RetroTerm's is not compared); n 14 (2749) is a HARD COPY of a band of the picture: both values go through 18C2, which limits a picture row to 0-335 (14Fh); 279E sets up the band x 0 to 719 (2CFh) between the two rows, and 290D sends the Epson printer strings at 0F58 (ESC A 8, LF: 8/72 inch line spacing; ESC K: bit-image graphics) and 0F60 (CR LF) byte by byte through 0C77, then link message 88h (0C52). Read further 7 December 2026: ESC ETB (`2737`, from `02D0`) is the whole-picture hard copy (rows 335 to 0, then `2749`); nothing else in the board's ROM calls either, and no key in the spec's keys.json sends ESC ETB (KOPI sends DLE in state A; START PRINT sends nothing to the host in state A, handled by the terminal itself, not measured). F0AB picks one of two orientations (`279E` or `27D6`), F0AC sets F35A; the rows go out through `25E1` with helpers `0A47`, `2875`, `280B`, `2833`, `2924`, `0C93` (not read). `0C77` sends each byte to the main board as link message 83h followed by the byte (`0C52`); what the main board does with 83h is not read (GUESS, not checked: its printer port). Ronny decided 7 December 2026: the hard copy goes to RetroTerm's print pipeline. Not built yet. Proportional spacing DONE 6 December 2026: after every character both drawing paths reach 1108, which with F09D set waits for the host's next byte (0D08), keeps its low six bits and multiplies them by F099 as the advance; the byte is used up whatever it is (Tdv2200BoardTextTests.InProportionalSpacingTheHostsNextByteIsTheAdvance). Not modelled there: 0D08 skips bytes while the flag F059 is set; F059 turned out not to be flow control but the skip after a reply (DONE 7 December 2026, below). Slant DONE 6 December 2026: F09E (n 11) is not a rotation but slanted text: every character goes down the general path (1088), each picture row starts one dot further right than the row below it (1233-1246), and the bottom row starts at the point plus the character's drop F0A2 times F09A (1057-1076), so rows on the base line start at the point (Tdv2200BoardTextTests.EscQuoteElevenSlantsTheText). The general path's own edge clipping (1150-1191) is not compared with RetroTerm's. Still not built: and fonts other than 0 (only font 0 is copied from U53). The table takes n 1 to 18 only (042A), so RetroTerm's ESC "24 (circle) and ESC "30 handling, taken from the ND graphics spec, is not something this board does. (Size, ESC 0-3, is done: see below.) (ESC ENQ after text is done, 6 December 2026: it reports the board's one point F014/F016, which text moves on, and the margin bit (07BA, 07CB); RetroCore's firmware run answered 35 21 26 2C 20 0D after GS (0,384) US ABC, as RetroTerm now does.) Escape sequences while the board has the text, done 6 December 2026: the board's escape handler (0284) reads one byte after ESC and acts only on 30h-33h, 60h-7Ah, '/', '"', the apostrophe and '*'; for any other byte 20h-7Eh it returns at 02B6, so ESC and that byte are dropped and the rest is drawn as board text. Measured on RetroCore's emulated TDV 2200 with both real firmwares from a fresh boot: US ESC FF, ESC [ 5 ; 1 0 H Z left the text screen empty and changed picture bytes about six characters wide. RetroTerm now does the same (Tdv2200BoardTextTests.AControlSequenceWhileTheBoardHasTheTextIsDrawnAsText, which drew one character with the old code). An ESC followed by a control byte still goes to the terminal as before; the board's routine 0202 for the unlisted control bytes is not read.
  - The board's start-up banner on text row 0 at power-on is not shown. Read in the ROM: reset 00AC sends the identify text through 0790/0C5C to the main board's screen, then waits for US (00C2); the RetroCore run shows it on text row 0 with the cursor after it, and HELLO typed after it lands on the same row.
  - ESC "7;0h / 7;1h set and clear board latch bit 5; that this blanks the picture is a GUESS, NOT VALIDATED. Not acted on.
- Still open: after the last vector, BG waited 81 s before going back to its menu. The cause is not known.

Ronny, 5 December 2026: a "graphics board fitted" setting, on by default, so NOTIS-BG finds the
graphics option; the picture size and scaling only after the ROM has been read. The ROMs are the
TDV 2200/9 S set (Supermagnum/Tandberg on GitHub), loaded in Ghidra as TDV2200-terminal (8085)
and TDV2200-graphics (Z80).

Validated in the graphics ROM (U61) and built:

- `ESC " n h` goes to `0421`, which takes n from 1 to 18 and jumps through the word at
  `0430 + 2n` (routine `1BA6`). n = 17 reads `0452` = `04F3`.
- `04F3` sets the flag at `F059` to 1 (`080B`), sends the zero-ended text at `0EFE`
  ("TD720 FW067 V1.4 (C) Copyright Digital Engineering, Inc. 1984") through `0C6A`, then the
  byte at `F0A7` unless it is `FF`, then `F0A8` the same way. Reset sets `F0A7` = `0D`,
  `F0A8` = `FF`. So the reply is the text and one CR.
- RetroTerm: `TDV2200Emulator.GraphicsBoardFitted` (on by default) and the reply;
  `Tdv2200GraphicsBoardIdentifyTests` (two of four fail with the number check broken).

Not validated, so not built:

- (Settled 5 December 2026: the terminal reads the board on port 80h and sends bytes below 80h unchanged to the host, U32 96D0-971D -> 00C4 -> 0C3E.)
- (Settled 7 December 2026: `F059` is set by `080B`, which every routine that sends the host a reply calls - `04F3` identify, `07BA` ESC ENQ, `1C1C` and `1EF9` cross-hair, `2117` pixel read. While it is set the idle loop drops bytes 20h-7Eh (`0140`-`0144`) and the byte reader `0D08` skips them; a byte below 20h or of 7Fh and up clears it (`014B`-`014D`, `0D24`-`0D25`), so does `1DA3`. Built for the two replies RetroTerm sends; `Tdv2200BoardTextTests.AfterAReplyPrintableBytesAreDroppedUntilAControlByte`. Read the same day: the board's control-byte routine `0202` (CR `0662`, LF `0647`, VT `0656`, BS `062C`, HT `063B`) matches RetroTerm's; with `F0A6` set BS also runs `0683`, which erases the underline (5Fh) and grave accent (60h) dots of the cell it stepped back onto. `F0A6` is set by ESC " p r (`039F`, through `1BC6`, 0 or 1). Built: `Tdv2200BoardTextTests.EscQuoteOneRMakesBackspaceEraseTheUnderlineDotsOfTheCell`. Not modelled: with proportional spacing on, those two draws would each wait for an advance byte. Rectangle corners (n 8) read 7 December 2026: `17A9` sets the width count `F303` to |x2-x1|+1 and the height count `F305` to |y2-y1|+1, so both corners are filled, as RetroTerm already did. Not read: `17A9` limits the first y through `18C2` (rows 0-335) but the second y through `1895`, the routine it uses for the x values; `1895` limits to 0-719 (2CFh at `18B1`), so a second y of 336-719 is kept and the fill counts rows past the top of the 336-row picture; what the board writes there is not read, and RetroTerm clips at the picture's edge. GUESS, not checked: a slip in the ROM (18C2 meant). Fonts DONE 7 December 2026: ESC " 1 ; p h (`046B`) stores p in `F0A3` when it is 0-4 or 7-9; `0F7E` sends fonts 0-4 to `0F8B` (list at `0F63` through `22D0`), which takes the descriptor at 3000 + 8 x `F0A3`. All five ROM fonts are now extracted from U53 (tables 296E, 3028, 326E, 34B4, 36FA; same size; they differ only in the national positions 5B-5E and 7B-7E, plus 24, 40 or 23). `Tdv2200BoardTextTests.EscQuoteOneChoosesTheRomFont`, `Td720TextFontTests`. Fonts 7-9 DONE 7 December 2026: they are characters the host defines with ESC ' (`158A`): code, then columns, rows and drop (each AND 3Fh, drop bit 5 negative), then dot bytes of six bits from bit 5 down, packed seven into the first stored byte and eight into the rest, ended by a full stop. Each font has its own bank of the board's RAM at E000 (`1301`/`0E69`: F0A3 minus 7 into bits 3-4 of port 0; any other font selects bank 0, font 7's): 96 six-byte headers, and a store of 220 16-byte blocks (15 bytes of dots and a link, free list at EFF0, `1329`); a byte with no block free drops the rest up to the full stop (`168F`). `10F3` draws an undefined character not at all and does not advance; a defined one sets the cell to columns+2 by rows+2 (`16F4`), uses the header's drop as it is, and is drawn from the copy buffer at F0BF (`1719`). `Td720DownloadedFonts`; `Tdv2200BoardTextTests.EscApostropheDefinesACharacterForFontSeven`, `AnUndefinedCharacterInADownloadedFontDrawsNothingAndDoesNotMove`. ESC ' while drawing DONE the same day: the drawing loop (`00E3`) reaches the same escape handler (`0202` -> `023B` -> `0284`), so RetroTerm now holds ESC for the board in graph mode too (`EscApostropheWhileDrawingAlsoDefinesACharacter`). Not modelled: ESC ' while the text is the terminal's (whether the board's text loop sees those bytes and what the main board does with ESC ' are not read); a code of 80h-9Fh (the board writes past its 96 headers; counted as unhandled); banks 1-2's block 220 link (the start-up clear at `0E98` is shown only for the bank selected then). ESC " 6 h (`12F2`) clears the current font's set (`1329` + `1389`); RetroTerm's ESC " 6 h used to raise the cross-hair and arm GIN (from an ND document). Ronny decided 7 December 2026 to follow the ROM: 6 h now clears the set and 6 l does nothing in the module (every ESC " ... l sets the report end bytes, `03EB`). The cross-hair has no trigger until ESC SUB (`02C5` -> `02E4`) is built; `ShowCrosshair`/`HideCrosshair` are what it will call. Other ESC " n h meanings in RetroTerm that also came from documents rather than the ROM (10 cursor visibility, 24, 27, 30) are not yet checked against table 0430. Correction the same day: `0D08` skips XON/XOFF and every byte of 20h and up only while F059 is set, and clears it on any other control byte; only the text loop clears it on 7Fh and up (`WhileDrawingXonDoesNotEndTheSkipAfterAReply`). ESC " p q stores p in `F0A9` (`0394`, 0 or 1); `F0A9` is read only by ESC SUB (`02E4`): 0 runs the keyboard cross-hair `1BF7`, 1 runs `1EB1`, the routine for a second input device; so ESC " 1 q switches the cross-hair from the keys to that device. Which device `1EB1` reads is not read. Not built: RetroTerm has no board cross-hair yet. Why the board does it is not written anywhere; GUESS, not checked: so the host's echo of the reply is not drawn. Not modelled: what `0F7E` does with printable bytes in the idle loop when the flag is clear.)
- Which command changes `F0A7`/`F0A8` (reported by the NDInsight session as `ESC " a;b l`; the
  `l` handler at `03EB` is not read).
- **A conflict with RetroTerm's older reading of 17.** RetroTerm's graphics module treats
  `ESC " 17 h` as "show the graphics plane", taken from the GRAPHIC-TERM analysis (B54). The TD720
  path for 17 read so far only identifies. Both stay in until it is settled: the reply is added,
  nothing is removed.
- The connection setting in Manage Connections and the commands is not wired yet: the emulator
  property exists, the saved-connection field does not.
- How the board scales Tektronix addresses onto 720 x 336 (B54).

**ESC ENQ: RetroTerm's "two model bytes" are the board's report end bytes (checked in the TD720
ROM, 5 December 2026).** `07BA` sends a status byte (`07CB`: `31h`, +2 with a margin, +4 in text
mode), x and y as two bytes each (`0741`/`0775`: bits 5-9 + 20h, bits 0-4 + 20h, scaled back to
Tektronix units), then `0764`: the byte at `F0A7` and the byte at `F0A8`, each unless it is `FF`.
`ESC " p1;p2 l` (`03EB`) sets `F0A7` = p1 and `F0A8` = p2. The GRAPHIC-TERM detection RetroTerm
was built from sends `ESC "13;10l` before `ESC ENQ`, so on this board the reply is 5 bytes + CR +
LF = 7 bytes. RetroTerm's TDV 2200 sends 5 bytes + `40h 40h` ("model bytes", B54) and ignores
`ESC " l`. On the TD720 that is wrong: the last two bytes are whatever `l` set (CR and nothing
after a reset). **Changed 5 December 2026 (Ronny: do what the ROM does):** TDV2200Emulator now sends the ROM's reply - status 31h (+4 in text mode), x then y as (bits 5-9)+20h, (bits 0-4)+20h after the board's rounded round trip through dots, then the end bytes; ESC " p1;p2 l sets them (a missing number is 0); no reply without the board. NorskDataIdentificationTests rewritten to the ROM. Still not modelled: the margin bit (RetroTerm has no left margin) and ESC " 5;1 h (scaling off). The GRAPHIC-TERM analysis said a host checks status bit 6 set; the board sends 31h, bit 6 clear - not checked against that program yet. The cross-hair key report still uses the old 7-byte form.

## B60 - Ibm3270StatusLineLockTests fail inside a full run and pass alone (closed 7 December 2026: machine memory)

Seen 6 December 2026, fast gate (`Category!=Slow&Category!=Hercules`): 14 failed, 9296 passed, 1 skipped. Named among the failures: `Line25DrawsIbmsPicturesForWaitInIbmsColumns`, `WithoutTheExtendedDataStreamInsertIsAtPosition41`, `TypingOnAProtectedPositionShowsGoElsewhere`, `WhileTheSscpOwnsTheScreenColumnTwoDrawsTheSystemOperatorSymbol`, `OverflowIsXOperatorMoreThanAndInsertIsTheCaretAtPosition52`. Run straight afterwards on the same binaries with `FullyQualifiedName~Ibm3270StatusLine`, all 14 passed. The change under test was a comment and BUGS.md only; three full runs earlier the same day passed these tests. So the result depends on what ran before them in the same process (shared state, or timing), as B57 did for the gateway lights. The failure messages were not kept (the run's output was filtered); the next step is a full run with the class's messages captured, then the test that runs before it.

Second full run the same evening (results kept as a .trx outside the repository): no test failed, but the test process died part way, so 8735 of 9311 ran. Its output: Skia `SkBitmap.cpp(252): fatal error: assertf(this->tryAllocPixels(info, rowBytes)) ... [w:800 h:480]`, then `Fatal error. 0xC000001D` in `SKCanvas.DrawBitmap` called from `PdfPrintSink.ComposePage` during `PdfPrintSinkTests.AWholePrintJobGoesFromTheTerminalToAPdfFile`. Measured right after: commit charge 141.7 GB of the 143.7 GB commit limit, with 65.5 GB of physical memory free. A bitmap allocation that fails fits a machine at its commit limit; whether the 14 line-25 failures were the same thing is NOT shown, because their messages were not kept. To settle: run the full suite again when the commit charge is well below the limit, and keep the output. Done 7 December 2026, after Windows had been restarted: commit charge 59.7 GB of 143.7 GB, the same fast gate on the same commit (ffb4209), full output kept: 9310 passed, 0 failed, 1 skipped (Kermit 123 passed), the 14 line-25 tests and the PDF print test among the passes. So both runs failed with the machine at its commit limit and pass with it well below; the line-25 failures' own messages were never captured, so that they had the same cause is shown only by this pass, not by their messages. Closed; reopen if they fail again with memory free.

## B78 - Print Screen leaves out the graphics picture (FIXED 22 December 2026)

**Fixed for the TDV 2200** (Ronny chose the fix, 22 December 2026): `ScreenPrinter.Print` now passes
`TerminalEmulatorBase.PrintableScreenPicture()` with the lines, and `TDV2200Emulator` answers with
the TD720 board's own dots (Td720Picture, top row first, 96 dots an inch both ways so it keeps the
screen's shape). The PDF puts the picture on the page above the lines; a text print writes it as a
PNG beside the text file. Test: `ScreenPrintPictureTests`, seen red with the picture left out and
green with it.

**Fixed for the colour graphics too** (Ronny chose "colour, as on screen", 22 December 2026): the
base `PrintableScreenPicture` composites the graphics layer (ReGIS, Sixel, Tektronix vectors) and
hands it over as a colour DotPicture; transparent pixels stay white paper, every other pixel prints
in its screen colour, square, scaled to 7.5 inches across. The PDF and the preview draw each dot in
its colour (`PdfPrintSink.ToBitmap` reads `DotPicture.ColourAt`), a text print writes an RGB PNG.
Tests: `ScreenPrintPictureTests.AVt340ScreenPrintsItsReGisPictureInColour` (seen red with the
picture left out) and `AColourPictureWritesAnRgbPng`.

Not checked: a ReGIS screen whose background was erased to an opaque colour prints that colour
across the whole picture, since only transparent pixels count as paper.

Found 22 December 2026 while recording the tour. A TDV 2200 tab showing the NOTIS-BG car sales
column chart (drawn on the TD720 graphics board) was printed with PRINTSCREEN output=pdf (the same
command the View menu's "Print Screen to PDF" uses). The PDF page holds only the heading line
("Terminal - localhost:21010" and the date); the chart, which filled the screen, is not on it.

`src\RetroTerm.Core\Commands\Builtin\PrintScreenCommand.cs` hands the work to `ScreenPrinter.Print`,
and the ScreenPrinter sources hold no mention of graphics, vectors, Tektronix, ReGIS, Sixel or the
TD720 picture: it prints the text cells only. Graphics reach a PDF today only when the HOST asks the
TD720 board for a hard copy (ESC ETB, `TDV2200Emulator.cs` around line 1015, `Td720HardCopy.cs`).

Not yet decided: whether Print Screen should draw the picture in (as the screenshot command does).
