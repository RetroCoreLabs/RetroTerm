# TDV emulation changes

Every change made to RetroTerm's C# TDV emulation from 4 December 2026 on, written so the C port
(RetroTermWeb) and the TypeScript port can make the same change and copy the same test. Ronny,
4 December 2026.

Each entry gives the input bytes (hex and readable), which terminal models and modes it applies
to, the old and the new behaviour, the manual section or firmware bytes behind it, the C# files
and methods changed, the tests with their exact expected results, and any open question.

## What each change touches

| Change | Parsing (every terminal) | TDV only |
|---|---|---|
| 1. ND private mode list `CSI > n h/l` | no | yes: TDV 1200, TDV 2200, TDV 2215 |
| 2. 2115 compatible mode shows sequences as text | no (done in the TDV input loop, before the shared parser) | yes: TDV 2215 only |
| 3. VEM, mode 7 (IL and DL direction) | yes: IL and DL now go through two virtual methods | yes: TDV 1200, TDV 2200, TDV 2215 |
| 4. A '?' sequence that is not SM/RM never reaches the mode tables | no | yes: every TDV |
| 5. SGR obeyed only in the GRM switch's SGR position | no | yes: TDV 2215 only |
| 6. NDSSKL `CSI s w` and SEE `CSI s Q` / `CSI > s Q` | no | yes: TDV 1200 only |
| 7. Mode 61, the Clear Lamps switch, decides whether SYN clears the lamps | no | yes: TDV 2215 only (every TDV until change 8) |
| 8. Mode 61 is a TDV mode on the TDV 2215 only | no | yes: TDV 1200 and TDV 2200 lose it |
| 9. PM, the privacy message, on the last line until CLEAR | no (done in the TDV input loop, before the shared parser) | yes: TDV 2215 only |

## Left unfixed on purpose

No manual held here describes these, so no behaviour is invented. Each one is reported as an
unhandled mode and does nothing. The ports must not invent behaviour for them either.

- **Mode 30** (`1B 5B 33 30 ... 6C` = `<ESC>[30...l`, sent by SINTRAN at program start for TDV
  2200 types 53, 80, 83, 90, 93, 100, 103). Counted as `mode 30 reset`.
- **Mode 78** (`1B 5B 37 38 6C` = `<ESC>[78l`, and `CSI 78 h/l` in one table file; SINTRAN TDV
  2200/9S 25 types 100 and 103). Counted as `mode 78 set` or `mode 78 reset`.

Both are BUGS.md B44.

## 1. ND private mode list: a `>` list never becomes plain modes

**Input.** Any `CSI > n1 ; ... nn h` or `l`. Examples:

| Hex | Readable | Where it comes from |
|---|---|---|
| `1B 5B 3E 32 30 68` | `<ESC>[>20h` | test only |
| `1B 5B 3E 38 3B 39 6C` | `<ESC>[>8;9l` | SINTRAN start text for TDV 1200/1, types 110 and 113 |
| `1B 5B 3E 68` | `<ESC>[>h` | what `<ESC>[><BS>h` (`1B 5B 3E 08 68`, SINTRAN types 100 and 103, one table file) leaves once the BS has been carried out |

**Applies to.** TDV 1200, TDV 2200, TDV 2215, in every mode.

**Old behaviour.** A `>` list that held no defined mode (1 to 7) lost its `>` and went to the
plain ANSI modes. `<ESC>[>20h` switched on LNM (line feed also returns the carriage).
`<ESC>[>8;9l` was counted as plain modes 8 and 9. An empty list (`<ESC>[>h`) vanished without
being counted.

**New behaviour.** A `>` list is always the ND private table. Modes 1 to 7 are obeyed as before.
Any other number, and an empty list, is not acted on and is counted as an unhandled sequence
named `CSI > mode <n> set` / `CSI > mode <n> reset`, or `CSI > mode (none) set` / `reset`.

**Source.** ND Display Terminal 1200, ND-12054-1, section 5.64, pages 104 to 106: the `>` table
lists modes 1 to 7 only; RM and SM have no default; "For undefined parameters the sequences are
ignored and a parameter error occurs."

**C# changed.** `src/RetroTerm.Core/Terminal/Emulators/TDV/TDVEmulatorBase.cs`: `HandleModeList`
(a `>` list is always taken over), new `HandleNdPrivateModeList`.

**Tests.** `src/tests/RetroTerm.Tests/TDV/NdPrivateModeListTests.cs`, each on an 80 x 25 screen:

- `AnUndefinedNdPrivateModeIsNotTakenForAPlainMode` (TDV1200, TDV2200, TDV2215): send `abcde`,
  then `1B 5B 3E 32 30 68`, then `0A`. Expected: cursor column 5 (row 1); no unhandled entry
  `mode 20 set`; one unhandled entry `CSI > mode 20 set`.
- `TheTdv1200StartTextsEightAndNineAreParameterErrorsNotPlainModes` (TDV1200): send
  `1B 5B 3E 38 3B 39 6C`. Expected unhandled entries `CSI > mode 8 reset` and
  `CSI > mode 9 reset`; none named `mode 8 reset` or `mode 9 reset`.
- `AnEmptyNdPrivateModeListIsCountedRatherThanLost` (TDV2200): send `1B 5B 3E 68`. Expected
  unhandled entry `CSI > mode (none) set`.
- `ADefinedNdPrivateModeIsStillObeyed` (TDV1200): `1B 5B 3E 34 68` turns key click on,
  `1B 5B 3E 34 6C` turns it off; nothing is counted as unhandled.

**Open questions.**

- A list mixing a defined and an undefined mode (`<ESC>[>4;8h`): the defined mode is still
  obeyed. Whether the manual's "the sequences are ignored" means the whole sequence is not plain
  enough to act on. Asked; BUGS.md B47.
- The parameter error is counted but not latched: report 5's error bits stay 0. BUGS.md B46.
- `<ESC>[><BS>h`: the BS inside the sequence is carried out (the cursor moves one column left)
  before the sequence ends. No manual or firmware note held here says what a TDV does with a
  control character inside a control sequence. Unchanged and asked; BUGS.md B45.

## 2. TDV 2215 in 2115 compatible mode: every sequence except ESC Q is shown as text

**Input.** Any ESC while the Extended Control switch is OFF (2115 compatible mode, entered with
`1B 5B 36 36 6C` = `<ESC>[66l`). Examples:

| Hex | Readable | Result |
|---|---|---|
| `1B 5B 32 4A` | `<ESC>[2J` | `[2J` shown as text, nothing erased |
| `1B 5B 36 36 68` | `<ESC>[66h` | `[66h` shown as text, stays in 2115 mode |
| `1B 51` | `<ESC>Q` | leaves 2115 mode (Extended Control ON), nothing shown |
| `1B 08` | `<ESC><BS>` | ESC dropped, BS carried out |

**Applies to.** TDV 2215, only while in 2115 compatible mode, and only to an ESC that arrives
outside a sequence. Not the TDV 1200 or TDV 2200 (open question below).

**Old behaviour.** Every sequence was carried out in 2115 mode as in extended mode, and
`<ESC>[66h` left 2115 mode.

**New behaviour.** The ESC is held until the next byte arrives (also across two reads). If that
byte is `Q`, `ESC Q` is carried out and 2115 mode ends. Otherwise the ESC is dropped and the byte
is handled as ordinary input: a C0 control is carried out, anything else is shown, and so is the
rest of the sequence.

**Source.** TDV 2215 Functional Specifications, section 3.1: "Only control codes from the C0-set
will be accepted. If control sequences are received, the ESC code will be ignored, while the rest
of the sequence will be displayed ... The only exception from this rule is ESC Q which turns the
Extended Control switch (EC) on". Section 7.9.2 says the same for C1 commands.

**C# changed.** `src/RetroTerm.Core/Terminal/Emulators/TDV/Components/TDVInputProcessor.cs`:
`ProcessInput` (holds the ESC; new field `_escHeldIn2115`, cleared in `Reset`).
`TDVEmulatorBase.ShowsSequencesAsTextIn2115Mode` (new, false), overridden true in
`TDV2215Emulator`.

**Tests.** `src/tests/RetroTerm.Tests/TDV/Tdv2215CompatibleModeEscapeTests.cs`, TDV2215 80 x 25,
each first sent `1B 5B 36 36 6C`:

- `AControlSequenceIsShownAsTextWithoutItsEsc`: send `1B 5B 32 4A 1B 5B 35 3B 31 30 48`.
  Expected row 0 columns 0 to 8 = `[2J[5;10H`, cursor row 0 column 9, still in 2115 mode.
- `EscQStillTurnsExtendedControlOnAndSequencesActAgain`: send `1B 51`; expected out of 2115 mode,
  cell (0,0) not `Q`. Then `1B 5B 35 3B 31 30 48`: cursor row 4 column 9.
- `AnEscFollowedByAC0ControlIgnoresTheEscAndCarriesOutTheControl`: send `61 62 1B 08 63`
  (`ab<ESC><BS>c`). Expected row 0 = `ac`.

Older tests changed to match the manual (the TDV 2215 is left out of, or changed in, tests that
said every model still carries out sequences in 2115 mode):
`TDV2115ModeParityTests` (five tests skip the 2215), `TdvSharedBehaviourTests.EveryModelEntersAndLeavesCompatibilityModeTheSameWay`
(leaves with `<ESC>Q`), `TDV2215EmulatorTests.TDV2115Mode_IsNotLeftByCsi66hBecauseOnlyEscQLeavesIt`
(was `TDV2115Mode_ShouldDisableViaEscapeSequence`; now expects 2115 mode to stay on).

**Open questions.** BUGS.md B48: whether the TDV 1200 and TDV 2200 do the same (their manuals do
not say), and 2215 section 7.9.1's "ESC 0 will turn the Extended Control switch on", which
disagrees with 3.1 and 7.9.2 (ESC Q is done, ESC 0 is not).

## 3. VEM, the Vertical Editing Mode switch (mode 7)

**Input.**

| Hex | Readable | Result |
|---|---|---|
| `1B 5B 37 68` | `<ESC>[7h` | VEM PRECEDING |
| `1B 5B 37 6C` | `<ESC>[7l` | VEM FOLLOWING (power-on setting) |
| `1B 5B 4C`, `1B 5B 6E 4C` | `<ESC>[L`, `<ESC>[nL` | IL, direction set by VEM |
| `1B 5B 4D`, `1B 5B 6E 4D` | `<ESC>[M`, `<ESC>[nM` | DL, direction set by VEM |

SINTRAN/PED sends `<ESC>[30;7;80l` at program start (types 53 to 103), so the switch is set to
FOLLOWING there.

**Applies to.** TDV 1200, TDV 2200, TDV 2215. Not the `>` table (`<ESC>[>7h` is the decimal
separator, unchanged).

**Old behaviour.** Mode 7 was counted as an unhandled `mode 7 set` / `mode 7 reset`; IL and DL
always worked FOLLOWING. Report 2 parameter 1 bit 2 was always 0.

**New behaviour.** RM 7 is FOLLOWING, SM 7 is PRECEDING. FOLLOWING is the ordinary IL/DL.
PRECEDING, with the active line inside the scrolling region:

- IL n: the lines from the region top down to the active line move UP n lines; the top n are
  lost; the active line and the n-1 lines above it are blank. (Equal to deleting n lines at the
  region top in the part that ends at the active line.)
- DL n: the active line and the n-1 lines above it are removed; the lines above move DOWN; n blank
  lines appear at the region top. (Equal to inserting n lines at the region top in the part that
  ends at the active line.)
- The cursor does not move. A cursor outside the region does nothing, as for FOLLOWING.

Report 2 (`<ESC>[2x`) parameter 1 bit 2 (value 4) is set while PRECEDING (ND-12054-1 5.48).

**Source.** TDV 2215 Functional Specifications 8.7.1 (7: RM FOL, 1.SM PRE), 4.1 power-on list
("Vertical Editing Mode Following"), 8.7 IL and DL ("shifted away from / towards the active
line", "following or preceding lines"). ND-12054-1 5.64 (7: Reset FOLLOWING, Set PRECEDING), 5.48
(report 2 p1 bit 2). ND-12045-1 Display menu ("Preceding: Insertion of a line will cause the line
with the cursor, and the lines above, to move up one line. If a line is deleted, the lines above
will move down one line.").

**C# changed.** `TerminalEmulatorBase.cs`: IL and DL call new virtual `InsertLinesAtCursor` and
`DeleteLinesAtCursor` (default: the old `InsertLinesWithinMargins` / `DeleteLinesWithinMargins`).
`TDVEmulatorBase.cs`: new `VerticalEditingPreceding`, overrides of both methods, `IsNDPrivateMode`
(plain 7), `HandleNDPrivateSequence` (case 7), `IsoModeBits` (bit 2), `ResetToInitialState`.

**Tests.** `src/tests/RetroTerm.Tests/TDV/VerticalEditingModeTests.cs`, each model, 80 x 25,
rows 0 to 5 hold `A` to `F` in column 0, cursor on row 3 (`D`); a blank cell is written `.`:

- `FollowingIsThePowerOnSettingAndInsertsDownward`: `<ESC>[L` gives `ABC.DE`.
- `PrecedingInsertShiftsTheActiveLineAndTheLinesAboveUp`: `<ESC>[7h<ESC>[L` gives `BCD.EF`, cursor
  row 3, no `mode 7 set` counted.
- `PrecedingDeleteRemovesTheActiveLineAndTheLinesAboveAndShiftsDown`: `<ESC>[7h<ESC>[2M` gives
  `..ABEF`.
- `ResetModeSevenReturnsToFollowing`: `<ESC>[7h<ESC>[7l<ESC>[M` gives `ABCEF.`.
- `ReportTwoParameterOneBitTwoIsSetWhilePreceding` (TDV 1200): `<ESC>[7h<ESC>[2x` answers one
  reply starting `<ESC>[2;4;`.

`PedStartupCaptureTests` and `PedExitCaptureTests` now expect `mode 7 reset` NOT counted; only
`mode 30 reset` is left.

**Open questions.** BUGS.md B49: ND-12054-1 chapter 4.4 prints the opposite direction; whether
the region top bounds PRECEDING; the TDV 2200's number for the switch.

## 4. A `?` sequence that is not SM or RM never reaches the mode tables

**Input.** `1B 5B 3F 37 24 70` = `<ESC>[?7$p` (DECRQM, "report DEC mode 7"), and any other
`<ESC>[?...` sequence whose final is not `h`, `l`, `A`, `B` or `C`.

**Applies to.** Every TDV model.

**Old behaviour.** After the lamp sequences (`?...A/B/C`), any `?` sequence fell into the TDV mode
tables whatever its final was, and was acted on as if it were SM or RM when its number matched.
Found when mode 7 got a handler: `<ESC>[?7$p` set VEM to FOLLOWING and sent no answer.

**New behaviour.** Only `h` and `l` reach the mode tables; anything else goes on to the ordinary
handling, so `<ESC>[?7$p` is answered by the shared DECRQM code (`<ESC>[?7;1$y` or `;2$y`, DECAWM).

**Source.** A mode is only set by SM (`h`) or reset by RM (`l`): ND-12054-1 5.64, TDV 2215 8.7.

**C# changed.** `TDVEmulatorBase.HandleNDPrivateSequence`: returns false for a final other than
`h`/`l` after the lamp sequences.

**Tests.** `TDVTerminalTestsComprehensiveTests.Modes_AllThreeInOneList_AreEachSetAndEachReset`
(TDV 2200): after `<ESC>[60;31;36h`, `<ESC>[?7$p` must answer a reply containing `?7;1`. It went
red with the mode 7 handler in place and this guard missing (empty reply), green with the guard.

## 5. TDV 2215: SGR is obeyed only in the Graphic Rendition Mode switch's SGR position

**Input.** `CSI Ps m` (SGR), e.g. `1B 5B 37 6D` = `<ESC>[7m`, while mode 62 (GRM) is in ATTR
(`1B 5B 36 32 6C` = `<ESC>[62l`) or UNDERLINE (`<ESC>[62l<ESC>[62h`).

**Applies to.** TDV 2215 only. Not the TDV 1200 or TDV 2200 (BUGS.md B50).

**Old behaviour.** SGR was obeyed in every GRM position.

**New behaviour.** In ATTR and UNDERLINE the SGR is ignored: no rendition changes and nothing is
counted as unhandled. In SGR (`<ESC>[62;62h` from ATTR, or power on) it is obeyed as before.
The start position is unchanged (SGR). Not done: the screen erase on a GRM change and the ATTR /
UNDERLINE meanings of SO and SI (BUGS.md B50 and the remarks on `GraphicRenditionMode`).

**Source.** TDV 2215 Functional Specifications 4.2.3 ("In the ATTR. state the terminal will not
react to the SGR code"), 8.7 SGR ("This code has effect only if the GRM switch (4.2.3) is set to
SGR"), 8.7.1 (62: RM ATTR, 1.SM UNDERLINE, 2.SM SGR).

**C# changed.** `TDVEmulatorBase.cs`: new virtual `ObeysSgrOnlyInSgrPosition` (false), override of
`HandleSgr`. `TDV2215Emulator.cs`: `ObeysSgrOnlyInSgrPosition` true.

**Tests.** `src/tests/RetroTerm.Tests/TDV/GraphicRenditionModeSgrTests.cs`, 80 x 25:

- `Tdv2215InAttrIgnoresSgr`: `<ESC>[62l<ESC>[7mX`; GRM is ATTR, cell (0,0) not Reverse.
- `Tdv2215InUnderlineIgnoresSgr`: `<ESC>[62l<ESC>[62h<ESC>[7mX`; GRM is UNDERLINE, not Reverse.
- `Tdv2215InSgrObeysSgr`: `<ESC>[62l<ESC>[62;62h<ESC>[7mX`; GRM is SGR, cell (0,0) Reverse.
- `TheOtherModelsStillObeySgrInAttr` (TDV1200, TDV2200): `<ESC>[62l<ESC>[7mX`; Reverse.

**Open questions.** BUGS.md B50: whether the TDV 1200 and TDV 2200 block SGR too; the TDV 1200's
mode 62 has only two positions in ND-12054-1 5.64 but walks three here.

## 6. TDV 1200: NDSSKL sets the soft-key level, SEE sets what ICH and DCH shift

**Input.**

| Hex | Readable | Meaning |
|---|---|---|
| `1B 5B 73 77`, s = 1..6 | `<ESC>[sw` | NDSSKL. Empty or 0 means 1. 1 PUSH, 2 PROGRAM, 3 TERMINAL; 4, 5, 6 the same with labels suppressed |
| `1B 5B 73 51`, s = 0, 1 | `<ESC>[sQ` | SEE. Empty or 0: the entire page. 1: the active line |
| `1B 5B 3E 30 51` | `<ESC>[>0Q` | SEE '>'. Empty or 0: the part of the active line inside the work area |

Only without an intermediate byte. With one the sequence goes on to the base class as before.

**Applies to.** TDV 1200 only. The TDV 2200 and TDV 2215 are unchanged.

**Old behaviour.** `CSI s w` was counted as unhandled. `CSI s Q` went to the base class, where it
is PPR (Page Position Relative) and moved to another page of memory. ICH and DCH shifted the
active line only.

**New behaviour.**

- NDSSKL sets `SoftKeyLevel` (Push, Program, Terminal) and `SoftKeyLabelsSuppressed`. Any other
  value is ignored and counted as `NDSSKL n`. Nothing on screen draws the soft keys by level yet.
- SEE sets `EditingExtent`: `Page`, `Line` or `WorkAreaLine`. Any other value is ignored and
  counted as `SEE n` or `SEE > n`.
- ICH (`CSI n @`), DCH (`CSI n P`) and insert mode follow the extent. `Page`: the cells from the
  cursor to the end of the screen are one run; what passes the end of a line continues at the
  start of the next, and what passes the end of the screen is lost. `Line`: as before.
  `WorkAreaLine`: only the cells of the active line inside the work area move, and nothing moves
  when the cursor is outside it. "Inside" is TDVWorkAreas' rule, which counts its boundary
  columns as outside.
- The extent at power on stays `Line`, which is what the 1200 did before. The manual gives SEE a
  parameter default of 0 (page) but no power-on value (BUGS.md B51).

**Source.** ND-12054-1 5.55 NDSSKL (page 98), 5.65 SEE (pages 106 and 107), 5.30 ICH ("The extent
of the shifted part depends on the setting of the 'Origin Mode' switch and the extent established
by Select Editing Extent (SEE)"), 5.19 DCH, and the Horizontal Editing Mode note in chapter 4
("Insertion and deletion of characters also depends on the editing extent").

**C# changed.** `TDV1200Emulator.cs`: `HandleSoftKeyLevelOrEditingExtent`, `SetEditingExtent`,
properties `SoftKeyLevel`, `SoftKeyLabelsSuppressed`, `EditingExtent`, overrides of
`ShiftCharactersRight` and `DeleteCharacters`, `ShiftPage`, `ShiftWorkAreaLine`, `ShiftRun`; enums
`Tdv1200SoftKeyLevel` and `Tdv1200EditingExtent`. `TerminalEmulatorBase.cs`: `DropRegisColours` is
protected instead of private.

**Tests.** `src/tests/RetroTerm.Tests/TDV/Tdv1200SoftKeyLevelAndEditingExtentTests.cs`, TDV 1200,
80 x 24:

- `NdsSklSetsTheSoftKeyLevelAndWhetherItsLabelsAreSuppressed`: after `<ESC>[3w`, `<ESC>[w` and
  `<ESC>[1w` give Push, `2` Program, `3` Terminal, unsuppressed; `4`, `5`, `6` the same suppressed.
  Nothing counted.
- `AMeaninglessSoftKeyLevelIsIgnoredAndCounted`: `<ESC>[2w<ESC>[7w`; Program, `NDSSKL 7` counted.
- `SeeSetsTheEditingExtent`: `<ESC>[Q` and `<ESC>[0Q` Page, `<ESC>[1Q` Line, `<ESC>[>0Q` and
  `<ESC>[>Q` WorkAreaLine; the page is still 1 (no PPR); nothing counted.
- `AMeaninglessEditingExtentIsIgnoredAndCounted`: `<ESC>[1Q<ESC>[2Q<ESC>[>1Q`; Line, `SEE 2` and
  `SEE > 1` counted.
- `InPageExtentIchShiftsTheRestOfThePageAcrossLineEnds`: 78 x `a`, `XYnext`, `<ESC>[0Q<ESC>[1;77H<ESC>[2@`;
  row 0 columns 76-77 blank, 78-79 `a`, row 1 starts `XYnext`.
- `InPageExtentDchPullsTheNextLineBack`: 80 x `a`, `XYnext`, `<ESC>[0Q<ESC>[1;79H<ESC>[2P`; row 0
  columns 78-79 `XY`, row 1 starts `next`.
- `InLineExtentIchStaysOnTheLine`: as the first ICH test with `<ESC>[1Q`; row 1 starts `next`.
- `InWorkAreaLineExtentNothingShiftsWhenTheCursorIsOutsideTheWorkArea`: `abcdef`, work area
  (10,5)-(30,15), `<ESC>[>0Q<ESC>[1;1H<ESC>[2@`; row 0 still `abcdef`.
- `InWorkAreaLineExtentOnlyThePartInsideTheWorkAreaShifts`: row 5 40 x `x`, work area
  (10,4)-(20,15), `<ESC>[>0Q<ESC>[6;12H<ESC>[2@`; row 5 is 11 x `x`, two blanks, 27 x `x`.

**Open questions.** BUGS.md B51.

## 7. Mode 61, the Clear Lamps switch: SYN does not clear the lamps in KEY

**Input.** `CSI 61 l` (`1B 5B 36 31 6C`) and `CSI 61 h` (`1B 5B 36 31 68`), then SYN (`16`).

**Applies to.** Every TDV model, because the mode table does not gate by model (see the remarks on
`ModeEntry`). Only the TDV 2215 manual documents mode 61.

**Old behaviour.** Mode 61 was counted as `mode 61 set` / `mode 61 reset` and did nothing. SYN
always cleared lamps L1, L2 and L3.

**New behaviour.** `ClearLampsSwitch` starts at Both (power on and reset). RM sets Both; each SM
steps Both, Key, Syn and stays at Syn. SYN clears the three lamps in Both and Syn; in Key it is
taken and does nothing. Not done: the CLEAR key clearing the lamps (no key does that yet, in any
position).

**Source.** TDV 2215 Functional Specifications 4.2.10 ("When the switch is in the SYN position,
the lamps are cleared by the SYN code <16>. When the switch is in the KEY position, the lamps are
cleared by the CLEAR key. The BOTH position combines the two above cases."), 8.7.1 (61: RM BOTH,
1.SM KEY, 2.SM SYN; "each SM increments the setting until it reaches its highest value"), the
chapter 4 power-on list ("Clear Lamps Both"), 8.4 SYN ("Affected by CLL switch (4.2.10)").

**C# changed.** `TDVEmulatorBase.ModeTable.cs`: row 61. `TDVEmulatorBase.cs`: enum
`TDVClearLampsSwitch`, `ClearLampsSwitch`, `SynClearsLamps`, `StepClearLampsSwitch`, reset to Both.
`TDV2115CompatibilityHandler.cs`: SYN clears only when `SynClearsLamps`.

**Tests.** `src/tests/RetroTerm.Tests/TDV/ClearLampsSwitchTests.cs`, TDV 2215, 80 x 25:

- `AtPowerOnTheSwitchIsBoth`.
- `Mode61WalksBothKeySyn`: `<ESC>[61l` Both; `<ESC>[61l<ESC>[61h` Key; `<ESC>[61l<ESC>[61;61h` Syn;
  `<ESC>[61;61h<ESC>[61l` Both; nothing counted.
- `SynClearsTheLampsUnlessTheSwitchIsKey`: switch set, then ENQ ACK NAK (`05 06 15`) light all
  three, then SYN (`16`): all off in Both (`<ESC>[61l`) and Syn (`<ESC>[61;61h`), all still on in
  Key (`<ESC>[61h`).

**Open questions.** None for SYN. The CLEAR key is a separate piece of work.

## 8. Mode 61 belongs to the TDV 2215 only

**Input.** `CSI 61 h` (`1B 5B 36 31 68`) or `CSI 61 l` (`1B 5B 36 31 6C`), on a TDV 1200 or TDV 2200.

**Applies to.** TDV 1200 and TDV 2200. The TDV 2215 is unchanged.

**Old behaviour (change 7 until this one).** Every model walked the Clear Lamps switch, so on a
1200 or 2200 `CSI 61 h` put SYN out of action for the lamps.

**New behaviour.** On the 1200 and 2200 mode 61 is not a TDV mode: it goes to the ANSI modes, which
do not know it, and is counted (`mode 61 set` / `mode 61 reset`) as before change 7. The switch
stays at Both, so SYN always clears lamps L1 to L3 on those models.

**Source.** Only TDV 2215 Functional Specifications 4.2.10 and 8.7.1 give mode 61. ND-12054-1 5.64
(TDV 1200 mode tables) and the TDV 2200/9 S User's Guide do not list it. Same treatment as the GRM
rule in change 5: a rule goes only to the models whose manual states it.

**C# changed.** `TDVEmulatorBase.ModeTable.cs`: `ModeEntry.OnlyWhereDocumented` (default false);
`FindMode` takes the model and refuses a marked row for a model not in `DocumentedIn`; the new
virtual `Model` (None in the base, overridden as `Tdv1200` / `Tdv2200` / `Tdv2215` in the three
emulators); `IsNDPrivateMode` is now an instance method. Row 61 is the only marked row. Every other
row is still obeyed by every model.

**Tests.** `src/tests/RetroTerm.Tests/TDV/ClearLampsSwitchModelTests.cs`, 80 x 25:

- `Mode61IsNotATdvModeOnModelsWhoseManualLacksIt` (1200, 2200): `<ESC>[61h`; switch still Both,
  one sequence counted.
- `SynStillClearsTheLampsAfterMode61OnThoseModels` (1200, 2200): `<ESC>[61h`, ENQ ACK NAK
  (`05 06 15`), SYN (`16`): all three lamps off.
- `The2215StillObeysMode61`: `<ESC>[61h`; switch Key, nothing counted.

Seen failing (4 of 5) with the row's `onlyWhereDocumented` set to false.

**Open questions.** None. Every other row also lists fewer models than obey it; changing those
is a decision per row, not done here.

## 9. TDV 2215: PM, the privacy message, replaces the last line until CLEAR

**Input.** `ESC ^ text ESC \` (`1B 5E ... 1B 5C`).

**Applies to.** TDV 2215 only (`SupportsPrivacyMessage`). The TDV 1200 and TDV 2200 manuals do not
list PM. Not in 2115 compatible mode: there the ESC is dropped and `^text` is shown, as for every
sequence but ESC Q (change 2).

**Old behaviour.** ESC ^ went to the shared parser, which does not know it, and the text was shown
at the cursor.

**New behaviour.** On ESC ^ the last line (row 25 of 25) is saved and blanked. Bytes 20-7E hex are
written along it from column 1; past column 80 each new character overwrites column 80. Every other
byte is ignored, except ESC followed by `\` (ST), which ends the message. From ST on, every received
byte is held, not processed. `PressClearKey()` puts the saved line back and then processes the held
bytes in order (a PM among them starts a new message). Reset drops the message without restoring.
The cursor does not move.

**Source.** TDV 2215 Functional Specifications 8.5 (C1 table, PM: "The string will be displayed on
the last line of the screen. The last line will be restored and normal operation will resume when
the operator pushes the CLEAR key ... Only characters in the range <20>-<7E> are accepted"), 7.9.2
("PM Privacy Message": characters outside 20-7E ignored; past the last position the character there
is overwritten; characters after termination "will be stored ... and not be processed until after
the message has been cleared by the CLEAR key"), 6.3.6 and 6.3.9 (CLEAR "will remove the message
from the screen and normal operation will resume").

**C# changed.** `Components/TDVPrivacyMessageFeature.cs` (new): Begin, TryConsume, Clear, Reset;
held bytes in an `ArrayPool<byte>` buffer. `Components/TDVInputProcessor.cs`: the feature gets every
byte first; ESC ^ with the parser in Escape state resets the parser and begins the message.
`TDVEmulatorBase.cs`: `PrivacyMessage`, virtual `SupportsPrivacyMessage` (false), `PressClearKey`,
`ReplayHeldInput`, `InvalidateScreen`, reset. `TDV2215Emulator.cs`: `SupportsPrivacyMessage` true.

**Tests.** `src/tests/RetroTerm.Tests/TDV/Tdv2215PrivacyMessageTests.cs`, TDV 2215, 80 x 25:

- `TheMessageReplacesTheLastLine`: `<ESC>[25;1HBOTTOM LINE<ESC>^PRIVATE<ESC>\`; row 25 reads
  `PRIVATE`, input held, nothing counted.
- `ClearRestoresTheLastLine`: then CLEAR; row 25 reads `BOTTOM LINE`.
- `TextAfterStIsHeldUntilClear`: `<ESC>[1;1H<ESC>^MSG<ESC>\HELD`; row 1 empty, 4 bytes held; after
  CLEAR row 1 reads `HELD`.
- `ControlCodesInTheMessageAreIgnored`: `<ESC>^A<CR><LF>B<BEL>C<ESC>\`; row 25 `ABC`.
- `PastTheLastPositionEachCharacterOverwritesIt`: 79 x `x` then `YZ`; row 25 is 79 x `x` then `Z`.
- `AMessageSplitAcrossReadsStillWorks`: `<ESC>` / `^PR` / `IV<ESC>` / `\after` in four reads; row 25
  `PRIV`, 5 bytes held.
- `ClearWithNoMessageDoesNothing`, `TheTdv1200DoesNotStartAPrivacyMessage`.

`src/tests/RetroTerm.Tests/Avalonia/Tdv2215PrivacyMessageRenderTests.cs` draws it through the real
renderer and writes `tdv2215-privacy-message-*.png`.

**Open questions.** BUGS.md B53.

## 10. TDV 1200: mode 62 has two positions, and SGR is obeyed in both

**What changed (4 December 2026).** On the TDV 1200, SM of mode 62 (Graphic Rendition Mode) walks
ATTRIBUTE, then UNDERLINE, and stays at UNDERLINE; there is no SGR position. RM still returns to
ATTRIBUTE. SGR (`CSI ... m`) is obeyed in every position, as before. The TDV 2200 and TDV 2215
are unchanged: SM walks ATTR, UNDERLINE, SGR; the 2215 alone ignores SGR outside the SGR position
(entry 4).

**Why.** ND-12054-1 5.64 gives the 1200's mode 62 only RESET ATTRIBUTE and SET UNDERLINE, and its
SGR section 5.67 does not mention the switch. Ronny decided to keep SGR always on for the 1200 and
2200 and to drop the 1200's third position (BUGS.md B50).

**Not decided.** Where the 1200's switch starts after a reset: the manual does not say, and
RetroTerm still starts every model at SGR.

**Code.** `TDVEmulatorBase.cs`: virtual `GraphicRenditionHasSgrPosition` (true), used by
`StepGraphicRenditionMode`. `TDV1200Emulator.cs`: overrides it with false.

**Tests.** `src/tests/RetroTerm.Tests/TDV/GraphicRenditionModeSgrTests.cs`:
- `Tdv1200GrmStopsAtUnderlineAndStillObeysSgr`: TDV 1200, `<ESC>[62l<ESC>[62h<ESC>[62h<ESC>[7mX`;
  the switch is UNDERLINE and the X is reverse. Failed with the override set to true.
- `Tdv2200GrmStillWalksToSgr`: TDV 2200, `<ESC>[62l<ESC>[62h<ESC>[62h`; the switch is SGR.
