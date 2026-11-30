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

B33 was fixed on 30 November 2026 and is gone from this file: `HostFilesTests` compared every `*.part`
file in the machine's shared temp folder before and after View, so any other program turned it red.
View receives into memory and is given no PC path, so it has no file of its own there to leave; the
comparison is gone and the test (now `ViewReturnsTheTextReceivedIntoMemory`) checks the text that
comes back.

## B36 - TDV NDVIDEO (alpha video on/off) is not built, and the code had it under the wrong byte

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
demo screen sends `ESC [ ? 1 < 7F` as text. Open until the parser and renderer work is done.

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

Not yet checked: the desktop app's own path (the Avalonia window, the MCP HTTP server and its
transport), which the headless tests do not run. Needs the same steps on the published RetroTerm
against the TK5 test container (never Ronny's TK5), with the MCP traffic log open.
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

## B12 - SSH to "localhost" still waits about 2 seconds when the host listens only on IPv4

"localhost" resolves to ::1 first and 127.0.0.1 second here, and Windows reports a refused
connect to ::1 only after about 2 s. Every connection RetroTerm opens itself now goes through
`src\RetroTerm.Core.Protocols\TcpConnector.cs`, which tries IPv6 and IPv4 with a 100 ms head start
each (RFC 8305) and keeps the first that answers: telnet, TN3270 (and the 3287 printer, which uses
the same connection), SUBMIT's card reader and the RETH Ethernet backend. Measured 23 November
2026 against TK5 on `localhost`: 3270 and 3505 took 2015 to 2069 ms before and 107 to 141 ms after
(127.0.0.1 directly: under 1 ms both before and after).

What is left is SSH. `src\RetroTerm.Core.Protocols.Net\SSHConnection.cs` hands the host name to
SSH.NET, which opens the socket itself, and SSH.NET 2026.0.0 has no public way to give it a socket
connected elsewhere (its constructors take only a ConnectionInfo or host, port and credentials).
Measured the same day: SSH.NET against `localhost:3270` (an IPv4-only listener) failed after
5083 and 5032 ms, against `127.0.0.1:3270` after 3015 and 3011 ms, with a 3 s read timeout set in
both - the 2 s difference is the connect. Fixing it means either a change in SSH.NET or connecting
the socket in RetroTerm and running SSH over it; neither is done.

## B22 - Once, PF3 from TK5's ISPF menu under s3270 showed CLST020 instead of READY

Seen once on 24 November 2026 in a Scenario10 run with s3270: PF3 from the ISPF primary menu showed
"CLST020 LIST data set not allocated" instead of READY. It did not happen again and the cause is not
known. If it comes back, keep the s3270 trace of that run.

## B24 - 3270 printer: code page 310 X'81' and X'82' (the double bars) print as nothing

`src\RetroTerm.Ibm3270\Printer3287.cs` line 607: a Graphic Escape byte goes through
`CodePage.Cp310.ToUnicode`, which gives nothing for X'81' and X'82'. What the printer output then
holds for them was not checked.

- **The screen is fixed (24 November 2026).** `Ibm3270Emulator.CellFor` marks the cell with
  `TerminalEmulatorBase.EdgeBarCharacterSet` and `SystemFontRenderer.DrawEdgeBars` draws the lines
  on the cell edges, as GA27-2837-9 fig. 10-41 (p. 10-42) shows them: X'81' left and right, X'82'
  top and bottom. Pixel tests `DoubleVerticalBarGraphicIsALineOnTheLeftAndRightCellEdges` and
  `DoubleHorizontalBarGraphicIsALineOnTheTopAndBottomCellEdges` (`Ibm3270CodePage310GlyphTests`),
  red with the fix broken, green with it.
- **Why the printer is still open:** the printer's output is text, and no Unicode character has
  either shape (║ ═ U+2016 are centred lines; U+258F, U+2595, U+2594, U+2581 are one edge each).
  What a 3287 prints for them is not in the manuals held. Not seen from TK5 (EBCDIC.md, "TK5").
- **Checked again 30 November 2026.** The manual that draws the shapes covers the printer as well:
  GA27-2837-9 fig. 10-41 is titled "APL/Text Feature, 2-Byte I/O Interface Code (3274, 3179, 3278,
  3279, and 3287 Model 1 or 2)" (list of figures, p. 10-42). So a 3287 prints the same lines on the
  cell edges as the screen shows. The defect is therefore not a missing source but the output form:
  `Printer3287` makes lines of TEXT (`Printable`, the SCS Graphic Escape case), and text has no
  character for a line on a cell edge. Choosing what the text holds instead (the screen's copy
  text ║ and ═, or a blank as now, or an output that draws, such as the planned PDF export) is
  Ronny's call; nothing is changed until then.

## B23 - Binary IND$FILE: s3270 types one blank more than RetroTerm, so the file-transfer-binary oracle case is red

`src\tests\RetroTerm.Tests\Oracle\HostStreamOracleTests.cs`, case `file-transfer-binary` (recording
`Oracle\Recordings\file-transfer-binary.txt`, made on TK5 24 November 2026).

- **Measured, 24 November 2026:** every file transfer record of the replay is the same in RetroTerm
  and s3270, both 16384-byte upload blocks, the Read Modified resends, the download blocks and the
  file that comes back. The only records that differ are the two typed IND$FILE commands:
  - PUT: RetroTerm `IND$FILE PUT RTTFB.DATA RECFM(F) LRECL(80) BLKSIZE(3120)`, s3270
    `IND$FILE PUT RTTFB.DATA  RECFM(F) LRECL(80) BLKSIZE(3120)` (two blanks after the name; record 10,
    `... 4B C4 C1 E3 C1 40 D9 ...` against `... 4B C4 C1 E3 C1 40 40 D9 ...`, and the cursor one further).
  - GET: RetroTerm `IND$FILE GET RTTFB.DATA`, s3270 `IND$FILE GET RTTFB.DATA ` (a blank at the end;
    record 23).
  In ASCII mode the two type the same command, `IND$FILE PUT name ASCII CRLF` (`file-transfer` and
  `file-transfer-large` are green). How x3270 builds the command was not read (its source is not on
  this machine); what is measured is only that the extra blank comes where binary mode has no
  `ASCII CRLF` after the name.
- **Which is right:** the IND$FILE syntax of the 1986 FTTERM guide (IND-FILE-TRANSFER.md section 2)
  separates the operands by blanks and TSO takes both forms; TK5 accepted RetroTerm's. Nothing in
  RetroTerm is wrong, so there is nothing to fix here, and the comparison is not loosened for it.
- **What would make it green:** an s3270 that does not add the blank, or a decision by Ronny to drop
  this case from the oracle (it is the only binary transfer compared offline; the live round trip in
  `HostStreamRecorderTests` checks the binary file comes back byte for byte).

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

## B27 - OPCOM progress tests fail now and then when the whole suite runs

Seen 28 November 2026, twice, each time in a full suite run and never when the class runs on its
own: `OpcomProgressReportingTests.AFailedCommandSaysSoAndSaysWhy` once, and
`OpcomProgressReportingTests.AMemoryDumpCountsItsWordsUpAsTheyArrive` once. Both passed again on
the next run, and three runs of the class alone were green. The cause is not known; a test that
waits on the wall clock instead of on a signal would fail this way on a busy machine, but that has
not been checked. Not fixed.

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
