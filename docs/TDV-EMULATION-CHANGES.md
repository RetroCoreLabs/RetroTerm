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
