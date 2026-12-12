# TDV 1200 / TDV 2200 / TDV 2215 Keyboard Complete Reference

This is the one keyboard document for the TDV terminals in RetroTerm. It answers three questions:

1. Which PC key presses which TDV key (the PC key map, spec version 1.1.0).
2. What each TDV key sends to the host, in each mode.
3. What the ND 246 keyboard looks like, with its national key labels, and what still has to be
   checked on a real terminal.

## Sources

This document was merged on 12 December 2026 from three documents:

- `docs/TDV-KEYBOARD-COMPLETE-REFERENCE.md` (this file, the key tables)
- `docs/KBD-ND-246.md` (the ND 246 layout and its twelve national variants)
- `docs/TDV-KEYBOARD-HARDWARE-VALIDATION.md` (the editing-key checklist for real hardware)

The two others are left in place; the owner decides whether they go.

Everything here was checked against these files, which are the truth. Where this document and one
of them disagree, the file below is right and this document is wrong:

| What | File |
|---|---|
| Which PC key presses which TDV key | `src/tests/RetroTerm.Tests/TDV/Spec/pc-keymap.json`, **spec version 1.1.0** (generated 11 December 2026), and the code made from it, `src/RetroTerm.Core/Terminal/Emulators/TDV/Tdv2200PcKeyMap.cs` |
| How the defaults are built from that map | `src/RetroTerm.Core/Terminal/Input/TDVKeyBindingConfiguration.cs` (`SetDefaults`) |
| How a PC key press is turned into bytes | `src/RetroTerm.Core/Terminal/Input/KeyboardMapper.cs` (`TDV2200KeyboardMapper.MapKey`, and the tab rule near line 879) |
| Every TDV key: name, VK code, sequences | `src/RetroTerm.Core/Terminal/Emulators/TDV/TDV2200KeyRegistry.cs` |
| What the real keyboard ROM and firmware send | `src/RetroTerm.Core/Terminal/Emulators/TDV/Tdv4580KeyboardTables.cs` and `Tdv4580Keyboard.cs` (made from `src/tests/RetroTerm.Tests/TDV/Spec/keys.json`) |
| The measured keyboard spec | `docs/spec/Keyboards/keyboard-spec.md` |

---

## Read this first - the corrections this document has had

> **Corrected 27 August 2026** after the nd-120 Verilog session nearly built an FPGA terminal from
> the tables below. They had been written in VT220 shape - arrows as `ESC[A/B/C/D`, function keys
> as `ESC[nn~`, PUSH keys as `ESC[?n~`, plus Page Up/Down, Insert, Delete and End keys that a TDV
> does not have - and every one of those was wrong. HOME had its two modes the wrong way round.
>
> A TDV is not a VT220 with extras.
>
> **Corrected again 2 September 2026, after measuring F1 on the live D100.** The 27 August sweep
> missed two rows and they contradicted this document's own summary line, which gives HJELP as
> `ESC[46_`:
>
> - **G53 HJELP** was listed as VK **112** sending **`ESC[28~`** - the same VT220 `ESC[nn~` shape
>   that sweep was supposed to remove. The registry has it at VK **0**, sending `ESC[46_`.
>   (Since 7 December 2026 PC F9, F11 and Alt+H press HJELP through the PC key map; see below.)
> - **F51** was listed as "PUSH SI", VK 0. The registry has it as the terminal's **own F1 key**,
>   VK **112**, sending `ESC[50_` - and that is what a live D100 received when the F1 key was
>   pressed through the real key path on 1 September 2026. (Since 7 December 2026 PC F1 presses
>   P1 instead; see "PC keys today".)
>
> **Corrected a third time on 29 September 2026, and this time every row is checked by a machine.**
> Three whole tables were removed because they contradicted the registry: a VT220-shaped
> "F1-F20" table (`ESC[11~` to `ESC[34~`), a PUSH-key table giving `ESC[?1~` to `ESC[?8~`, and an
> "Alt+key" table from a key scheme that no longer exists. Some thirty other rows had the wrong VK
> code, the wrong key on a grid position, or a VT sequence next to the real C0 byte.
> `TdvDocumentFunctionKeyRowsTests` now reads EVERY table row that names a grid position and checks
> its VK code and every `ESC[nn_` and `0xNN` it states against the registry.
> `TdvKeyboardDocumentMatchesTheRegistryTests` guards the arrows and HOME by their text.
>
> **The 2115 mode switch was wrong here until 12 December 2026.** This document used to say 2115
> compatibility mode is entered with `CSI ? 40 h` on the 2200 and 2215. Checked against the
> Tandberg and ND manuals on 11 September 2026: mode 40 is PCF, the printer code format (TDV 2215
> Functional Specifications section 8.7.1); the 2115 switch is mode 66, it carries no private
> marker, and **reset** is the side that enters 2115 mode - `CSI 66 l`. The way out is `ESC Q`.
> `docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md` quotes the manual and section for every
> statement about modes. The mode text below now follows it.
>
> **Corrected a fourth time on 12 December 2026, for the PC key map (spec 1.1.0).** The old text
> said Tab is the TAB key, PC Backspace is not on the TDV grid (and, in the hardware checklist,
> sends `0x08` like the left arrow), PC Delete is STRYK, F1 to F8 are the TDV's own F1 to F8,
> F9 to F12 send nothing, and no PC key reaches the PUSH keys. None of that is true any more. See
> "PC keys today".

### What the VK column means now

Every grid table below has a VK column. It is the **registry's** VK code for the key
(`TDV2200KeyRegistry.cs`), and a test insists it matches. Since 7 December 2026 it is **not** what
decides which PC key presses the key. The order RetroTerm uses (`TDV2200KeyboardMapper.MapKey`):

1. The key bindings. Their defaults come from the PC key map (pc-keymap.json 1.1.0), plus
   RetroTerm's own Alt keys where the map does not use the same PC key. A user can change them in
   the Keyboard menu; they are saved in `tdv-key-bindings.json`.
2. The Ctrl rule shared with the VT terminals: Ctrl+letter is its C0 code, Ctrl+Space is NUL.
3. Only when nothing above answered: the registry's VK code.

So a VK of 0 no longer means "no PC key reaches it" (PC Tab reaches TABRIGHT, VK 0), and a VK of
112 no longer means PC F1 presses that key (PC F1 presses P1). The "PC key" columns give what
happens with the default bindings.

---

## Table of Contents

1. [How a key press becomes bytes](#how-a-key-press-becomes-bytes)
2. [PC keys today](#pc-keys-today)
3. [Terminal Comparison](#terminal-comparison)
4. [Key Modes Overview](#key-modes-overview)
5. [Navigation Keys](#navigation-keys)
6. [Editing and Navigation Function Keys](#editing-and-navigation-function-keys)
7. [Function Keys F1-F8](#function-keys-f1-f8)
8. [PUSH Keys P1-P8](#push-keys-p1-p8)
9. [Soft Keys S1-S8](#soft-keys-s1-s8)
10. [Application Keys](#application-keys)
11. [System Keys](#system-keys)
12. [Control Keys](#control-keys)
13. [Numeric Keypad](#numeric-keypad)
14. [Modifier Keys](#modifier-keys)
15. [Where the bytes sent differ from the registry columns](#where-the-bytes-sent-differ-from-the-registry-columns)
16. [Editing keys and what real hardware still has to confirm](#editing-keys-and-what-real-hardware-still-has-to-confirm)
17. [The ND 246 keyboard layout](#the-nd-246-keyboard-layout)
18. [Complete Grid Position Reference](#complete-grid-position-reference)

---

## How a key press becomes bytes

There are two steps, the same two the real hardware takes (`Tdv4580Keyboard.cs`):

1. **The keyboard.** Its ROM (965313) holds four codes per key: normal, shifted, shift lock and
   control. The modifier picks one. Ctrl with Shift gives the control code. CAPS belongs to the
   terminal, so with CAPS on the keyboard sends the normal code. A key whose control code is empty
   sends **nothing at all** with Ctrl held.
2. **The terminal.** It turns the keyboard code into host bytes. Codes from 80h up are function
   keys: one control byte with Extended Control off, `ESC [ nn _` with it on. These bytes were
   **measured** by running the real firmware (`keys.json`), not read from a table in the firmware.

`TDV2200KeyRegistry.GetSequence` sends every key that is not a character key through those two
steps. The registry's own sequence columns (shown in the tables below) are what the tests check
this document against; where the two steps give something else, the
[differences section](#where-the-bytes-sent-differ-from-the-registry-columns) says so.

Character keys (letters, digits, punctuation, space, the pad digits) send the PC's typed text,
which follows the chosen national layout (`TDV2200KeyRegistry.CharacterKeyText`).

**The two modes.** "Extended Control on" is set-up state B, RetroTerm's default and the owner's
chosen default (pc-keymap.json `setupStates`). "Extended Control off" is set-up state A, the 2115
compatible mode; this document also calls it "2115 mode".

---

## PC keys today

From `pc-keymap.json` spec version 1.1.0 as RetroTerm uses it. The map is RetroCore's PC map plus
the nd-120 terminal's Alt keys where they do not clash (owner's decision 7 December 2026).

**The rules in the map:**

- **Modifiers:** PC Shift and Ctrl are the TDV keyboard's Shift and Ctrl on every mapped key. Alt
  is used only by the Alt+letter keys. Alt+Shift on an Alt key is that key shifted (Alt+Shift+S is
  STRYK shifted, `ESC[11_`). Ctrl+Alt is not passed on, because Windows reports AltGr that way.
- **Tab** (owner's decision 11 December 2026, `KeyboardMapper.cs` near line 879): PC Tab is TAB
  RIGHT (A49, the same key as Alt+T); NOTIS-BG moves to the next form field only on A49. Ctrl+Tab
  is the TAB key left of Q (F47, TAB+ TAB-, which NOTIS-WP uses to set and remove tab stops), sent
  **without** the TDV's Ctrl. Ctrl+Shift+Tab is F47 shifted. Shift+Tab is A49 shifted. Until then
  (owner, 6 December 2026) PC Tab was F47.
- **Backspace** (owner, 11 December 2026): PC Backspace presses DEL (E14, `0x7F`), the same as PC
  Delete. The left arrow B47 stays on PC Left. Until 11 December it pressed Left (`0x08`), and
  before 7 December it sent `0x08` directly.
- **Windows key** (owner, 9 December 2026): the map gives left Windows to FUNK (G51), but only for
  terminals with no operating system under them (the nd-120 FPGA terminal, ndterm on the RP2350
  PC). RetroTerm does not use the Windows key; FUNK is on Alt+U and F10.

### Keys that are bound by default

| PC key | TDV key | Grid Pos | Extended Control on sends |
|---|---|---|---|
| Escape | ESC | G0 | `0x1B` |
| Backspace | DEL | E14 | `0x7F` |
| Delete | DEL | E14 | `0x7F` |
| Tab | TABRIGHT | A49 | `ESC[40_` (Shift: `ESC[41_`) |
| Ctrl+Tab | TAB | F47 | `ESC[16_` (Ctrl+Shift+Tab: `ESC[17_`) |
| Enter (main and pad) | RETURN | C13 | `0x0D` |
| Page Up | ROLLUP | D47 | `ESC[28_` |
| Page Down | ROLLDN | D49 | `ESC[32_` |
| End | SLUTT | G54 | `ESC[48_` |
| Home | HOME | B48 | `0x1D` |
| Left | LEFT | B47 | `0x08` |
| Up | UP | C48 | `0x1C` |
| Right | RIGHT | B49 | `0x18` |
| Down | DOWN | A48 | `0x0B` |
| Insert | INNS | D99 | `ESC[82_` |
| F1 to F8 | P1 to P8 | G1 | the PUSH key's stored text (G1 to G8) |
| F9 | HJELP | G53 | `ESC[46_` |
| F10 | FUNK | G51 | `ESC[42_` |
| F11 | HJELP | G53 | `ESC[46_` |
| F12 | SLUTT | G54 | `ESC[48_` |
| Alt+S | STRYK | G47 | `ESC[10_` |
| Alt+A | ANGRE | D48 | `ESC[30_` |
| Alt+M | MERK | G9 | `ESC[00_` |
| Alt+F | FELT | G10 | `ESC[02_` |
| Alt+V | AVSN | G11 | `ESC[04_` |
| Alt+N | SETN | G12 | `ESC[06_` |
| Alt+O | ORD | G13 | `ESC[08_` |
| Alt+J | JUST | E48 | `ESC[24_` |
| Alt+K | KOPI | G48 | `ESC[12_` |
| Alt+Y | FLYTT | G49 | `ESC[14_` |
| Alt+P | SKRIV | G52 | `ESC[44_` |
| Alt+U | FUNK | G51 | `ESC[42_` |
| Alt+H | HJELP | G53 | `ESC[46_` |
| Alt+X | SLUTT | G54 | `ESC[48_` |
| Alt+I | INNS | D99 | `ESC[82_` |
| Alt+T | TABRIGHT | A49 | `ESC[40_` |
| Alt+R | TABLEFT | A47 | `ESC[38_` |
| Alt+G | FIELDRIGHT | C49 | `ESC[36_` |
| Alt+D | FIELDLEFT | C47 | `ESC[34_` |
| Alt+E | NEWPARA | E13 | `ESC[86_` |
| Alt+B | GUILLEMETS | E47 | `ESC[22_` |
| Alt+C | SINGLEGUILLEMETS | E49 | `ESC[26_` |
| Alt+W | SEARCH | F48 | `ESC[18_` |
| Alt+Q | REPLACE | F49 | `ESC[20_` |
| Alt+Z | MODE | C99 | `ESC[84_` |

With Extended Control off, each of these keys sends its 2115-mode byte from the tables further down
(Tab then sends `0x09`, the TABRIGHT byte).

### RetroTerm's own Alt keys that are kept

`TDV2200KeyRegistry.InitializeAltMappings`; kept where the map does not use the same PC key
(`TDVKeyBindingConfiguration.SetDefaults`, and `Tdv2200PcKeyMapDefaultsTests`):

| PC key | TDV key | Keys |
|---|---|---|
| Alt+1 to Alt+8 | P1 to P8 | G1 to G8 |
| Alt+F1 to Alt+F8 | P1 to P8 | G1 to G8 |
| Alt+Shift+F1 to Alt+Shift+F8 | P1 to P8, shifted | G1 to G8 |
| Alt+L | FELT | G10 |
| Alt+Backspace | ANGRE | D48 |
| Alt+Delete | STRYK | G47 |
| Alt+Page Up | ROLLUP | D47 |
| Alt+Page Down | ROLLDN | D49 |

The other old RetroTerm Alt keys (Alt+H, Alt+D, Alt+U, Alt+P, Alt+S, Alt+M, Alt+F, Alt+X, Alt+A,
Alt+R, Alt+E, Alt+W, Alt+K, Alt+V, Alt+J, Alt+I) are taken by the map and press the map's key.
For example Alt+S is STRYK now, not SLUTT, and Alt+D is FIELDLEFT, not REPLACE.

### Map entries RetroTerm leaves out, and why

From `TDVKeyBindingConfiguration.SetDefaults`:

- **Character keys** (letters, digits, punctuation, space, the pad digits): the map pairs each PC
  key with a TDV key, but RetroTerm sends the PC's typed text, which follows the national layout.
- **Keys with no sequence of their own** count as character keys there too, so these map entries
  are not bound: **Pause = LOKAL (G14)**, **Caps Lock = CAPS (E0)**, **Scroll Lock = LOCK (C0)**.
  Pause therefore sends nothing. What Scroll Lock does in the app: not checked.
- **Left Windows key = FUNK**: a bare modifier key cannot be a binding source (and see the
  Windows key rule above).
- **Ctrl+F11 = Ctrl+HJELP**: given by the modifier rule from the F11 binding. HJELP has a control
  code (F8h) that sends nothing to the host: on the real terminal Ctrl+HJELP is MODE, the set-up
  menu (keyboard-spec 6.8.5). Whether RetroTerm opens its set-up menu on it: not checked.
- **Pad ENTER**: Windows reports it with the same key code as the main Enter key, so it cannot be
  told apart; both press RETURN (C13).

### Where the two source maps disagreed

The map lists these PC keys under `conflicts`; all were decided for RetroCore's map by the owner on
7 December 2026. The nd-120 terminal's choice is what was **not** taken:

| PC key | Taken (RetroCore) | Not taken (nd-120) |
|---|---|---|
| Page Up | ROLLUP (D47) | ROLLDN (D49) |
| Page Down | ROLLDN (D49) | ROLLUP (D47) |
| F1 to F4 | P1 to P4 | the TDV's F1 to F4 (F51 to F54) |
| F5 to F8 | P5 to P8 | the TDV's F5 to F8 (E51 to E54) |
| F11 | HJELP (G53) | SKRIV (G52) |
| F12 | SLUTT (G54) | ANGRE (D48) |

### TDV keys no PC key reaches by default

The TDV's own F1 to F8 (F51 to F54, E51 to E54), LF (D13), the pad SPACE (D54), LOKAL (G14) and
LOCK (C0). Use the virtual keyboard, or bind a PC key to them in the Keyboard menu. Ctrl+J gives
the same byte as LF through the Ctrl+letter rule.

Two keys are still reached only through the registry's VK code (step 3 above), and neither has
been checked in the app:

- **Print Screen** (VK 44) to SKRIV (G52). Whether the window ever receives Print Screen: not checked.
- **VK 192** to NEWPARA (E13). On a Norwegian PC layout VK 192 is the Ø key (the map's NordicOE,
  C10); what the Ø key sends in RetroTerm: not checked.

---

## Terminal Comparison

**Not re-checked in the 12 December 2026 merge** (it is not part of the key map); the 2115 mode
line was corrected from `docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md`.

### TDV1200 vs TDV2200 vs TDV2215 Overview

| Feature | TDV1200 | TDV2200 | TDV2215 |
|---------|---------|---------|---------|
| **Base Class** | TDVEmulatorBase | TDVEmulatorBase | TDVEmulatorBase |
| **Keyboard Mapper** | TDV1200KeyboardMapper | TDV2200KeyboardMapper | TDV2215KeyboardMapper |
| **2115 Compat Mode** | Yes: enter `CSI 66 l`, leave `ESC Q` | Yes: enter `CSI 66 l`, leave `ESC Q` | Yes: enter `CSI 66 l`, leave `ESC Q` |
| **Firmware ID (2DA)** | 120 | 220 | 115 |
| **Primary DA** | `ESC[?1;2c` | `ESC[?220;0c` | `ESC[?1;2c` |
| **2115 Mode DA** | `ESC[?1;0c` | `ESC[?115;0c` | `ESC[?1;0c` |
| **Extended Mode** | Implicit | Implicit | Explicit (`CSI?1h/l`) |
| **Transparent Mode** | No | No | Yes (`CSI?2h/l`) |
| **Max Scrollback** | 1500 | 1000 | 10000 |
| **Era** | ~1985 | ~1988 | 1983 |

`TDV1200KeyboardMapper` and `TDV2215KeyboardMapper` are names for `TDV2200KeyboardMapper`
(`KeyboardMapper.cs`), so all three terminals use the same PC key map.

### Keyboard Sequences: IDENTICAL Across All Three

**All TDV terminals use the SAME keyboard escape sequences.** Note the terminator is an UNDERSCORE (`_`, 0x5F), which is outside the ANSI final-byte range — an ECMA-48 parser will not terminate on it. Shifted is the unshifted number PLUS ONE throughout.

| Key Type | Sequence Format | Example |
|----------|-----------------|---------|
| Function F1-F8 | `ESC [ nn _` | F1 = `ESC[50_`, shifted `ESC[51_` |
| ND function keys | `ESC [ nn _` | HJELP = `ESC[46_`, SLUTT = `ESC[48_` |
| PUSH P1-P8 | **nothing** | Programmable; no fixed sequence exists (`IsProgrammable`, every sequence null) |
| Arrow keys, ALL modes | C0 control code | Up = `0x1C` (FS) — never an escape sequence |
| Application keys | `ESC [ nn _` | MERK = `ESC[00_`, shifted `ESC[01_` |
| Numeric pad in pad function mode | `ESC [ nn _` | KP0 = `ESC[68_`, pad ENTER = `ESC[81_` |

### Character Set Defaults

| Terminal | G0/G1 Default | G2 | G3 |
|----------|---------------|-----|-----|
| TDV1200 | GraphicsI | GraphicsII | Math |
| TDV2200 | USASCII | GraphicsI | GraphicsII |
| TDV2215 | GraphicsI | GraphicsII | Math |

### Device Identification Responses

| Query | TDV1200 | TDV2200 | TDV2215 |
|-------|---------|---------|---------|
| Primary DA (`CSI c`) | `ESC[?1;2c` | `ESC[?220;0c` | `ESC[?1;2c` |
| Secondary DA (`CSI > c`) | `ESC[>120;0;0c` | `ESC[>220;0;0c` | `ESC[>115;0;0c` |
| In 2115 mode (Primary) | `ESC[?1;0c` | `ESC[?115;0c` | `ESC[?1;0c` |
| In 2115 mode (Secondary) | `ESC[>115;0;0c` | `ESC[>115;0;0c` | `ESC[>115;0;0c` |

### Font Rendering

| Terminal | Font Class | Cell Size | Rendering |
|----------|------------|-----------|-----------|
| TDV1200 | SystemFontRenderer | System | Vector/System font |
| TDV2200 | FontTDV2200 | 8x14 | Authentic bitmap |
| TDV2215 | FontTDV2215 | 9x14 | Authentic bitmap |

### Key Takeaway

**For keyboard validation: One test suite works for ALL THREE terminals.** The only differences are in device identification responses and font rendering, not in keyboard input sequences.

---

## Key Modes Overview

### TDV Extended Mode (Extended Control on, the default)
- Uses `ESC [ nn _` — CSI, two decimal digits, UNDERSCORE terminator
- NOT VT220 compatible. There is no VT100/VT220 fallback anywhere: a key with no TDV
  equivalent returns null and sends nothing
- **Arrow keys and HOME do NOT send escape sequences in any mode** — see Navigation Keys
- All three terminals behave identically in this mode

### TDV2115 Compatibility Mode (Extended Control off)
- All three terminals: entered by `CSI 66 l` (a RESET of plain mode 66, no `?`), left by `ESC Q`.
  In 2115 mode the terminal discards the ESC of a control sequence, so `CSI 66 h` cannot get in;
  `ESC Q` is the way out (`docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md`, which quotes the
  manuals). `CSI ? 40 h`, which this document used to give, is PCF, the printer code format.
- Uses C0 control codes for navigation keys
- More limited functionality, matches original TDV2115 hardware

### Application Cursor Mode (DECCKM)
- Enabled by CSI ? 1 h, disabled by CSI ? 1 l
- **Has no effect on a TDV.** DECCKM rewrites `ESC [ A` into `ESC O A`, and a TDV never
  sends either — its arrows are the C0 bytes below in every mode. This applies to the
  VT100/VT220 mappers, which are different classes.

---

## Navigation Keys

VK is the registry's code (see "What the VK column means now"). PC key is what reaches the key
with the default bindings.

| Grid Pos | Key Name | VK Code | Extended | 2115 Mode | PC key | Notes |
|----------|----------|---------|----------|-----------|--------|-------|
| C48 | Up Arrow | 38 (VK_UP) | `0x1C` (FS) | `0x1C` | Up | `AlwaysSameCode` |
| A48 | Down Arrow | 40 (VK_DOWN) | `0x0B` (VT) | `0x0B` | Down | `AlwaysSameCode` |
| B47 | Left Arrow | 37 (VK_LEFT) | `0x08` (BS) | `0x08` | Left | `AlwaysSameCode`; the byte is BS. PC Backspace does NOT press this key (it presses DEL, E14, since 11 December 2026) |
| B49 | Right Arrow | 39 (VK_RIGHT) | `0x18` (CAN) | `0x18` | Right | `AlwaysSameCode` |
| B48 | HOME | 36 (VK_HOME) | `0x1D` (GS) | `0x1D` | Home | `AlwaysSameCode`. Corrected 31 August 2026 - this row previously gave DLE for 2115 mode with no citation; `docs/spec/Keyboards/keyboard-spec.md` §6.8.3, which cites the TDV-2200/9 User's Guide (ND-30.003.04 EN) directly, shows that was an OCR error in an early pass superseded by a fresh OCR marking HOME "is always" GS |
| D47 | ROLLUP | 33 (VK_PRIOR) | `ESC[28_` / shift `ESC[29_` | `0x06` (ACK) | Page Up, Alt+Page Up | The key with the up arrow |
| D49 | ROLLDN | 34 (VK_NEXT) | `ESC[32_` / shift `ESC[33_` | `0x05` (ENQ) | Page Down, Alt+Page Down | The key with the down arrow |
| C47 | FIELDLEFT | 0 | `ESC[34_` / shift `ESC[35_` | `0x0C` (FF) | Alt+D | |
| C49 | FIELDRIGHT | 0 | `ESC[36_` / shift `ESC[37_` | `0x17` (ETB) | Alt+G | Name alias INSERT in the registry |
| A47 | TABLEFT | 0 | `ESC[38_` / shift `ESC[39_` | `0x15` (NAK) | Alt+R | |
| A49 | TABRIGHT | 0 | `ESC[40_` / shift `ESC[41_` | `0x09` (HT) | Tab, Alt+T | PC Tab since 11 December 2026 (tab rule) |
| G47 | STRYK | 0 | `ESC[10_` / shift `ESC[11_` | `0x04` (EOT) | Alt+S, Alt+Delete | 2115 byte added to the registry 27 September 2026; the PC Delete key moved to E14 on 6 December 2026 |
| E14 | DEL | 46 (VK_DELETE) | `0x7F` | `0x7F` | Delete, Backspace | `AlwaysSameCode`; 7F measured on the real 9 S firmware, 6 December 2026. Shift and Ctrl send 7F too |
| C13 | RETURN | 13 (VK_RETURN) | `0x0D` | `0x0D` | Enter | `AlwaysSameCode` |
| G54 | SLUTT | 35 (VK_END) | `ESC[48_` / shift `ESC[49_` | — | End, F12, Alt+X | SLUTT is EXIT. There is no separate END key on a TDV |

### Arrow Keys with Modifiers (xterm-style)

**These rows describe the xterm and VT mappers, not a TDV.** A TDV arrow is `AlwaysSameCode`: it
sends the same C0 byte with or without Shift or Ctrl (the 4580 ROM gives the arrows the same code
in all four columns), and Alt+arrow is not a TDV key.

| Key + Modifier | VK + Modifier | Sequence |
|----------------|---------------|----------|
| Shift+Up | 38 + Shift | `ESC [ 1 ; 2 A` |
| Ctrl+Up | 38 + Ctrl | `ESC [ 1 ; 5 A` |
| Alt+Up | 38 + Alt | `ESC [ 1 ; 3 A` |
| Shift+Down | 40 + Shift | `ESC [ 1 ; 2 B` |
| Ctrl+Down | 40 + Ctrl | `ESC [ 1 ; 5 B` |
| Alt+Down | 40 + Alt | `ESC [ 1 ; 3 B` |
| Shift+Right | 39 + Shift | `ESC [ 1 ; 2 C` |
| Ctrl+Right | 39 + Ctrl | `ESC [ 1 ; 5 C` |
| Alt+Right | 39 + Alt | `ESC [ 1 ; 3 C` |
| Shift+Left | 37 + Shift | `ESC [ 1 ; 2 D` |
| Ctrl+Left | 37 + Ctrl | `ESC [ 1 ; 5 D` |
| Alt+Left | 37 + Alt | `ESC [ 1 ; 3 D` |

### Modifier Parameter Encoding (xterm)
| Modifier | Parameter |
|----------|-----------|
| Shift | 2 |
| Alt | 3 |
| Shift+Alt | 4 |
| Ctrl | 5 |
| Shift+Ctrl | 6 |
| Alt+Ctrl | 7 |
| Shift+Alt+Ctrl | 8 |

---

## Editing and Navigation Function Keys

The orange and brown keys around the main block that are not arrows. Every one sends `ESC [ nn _`
in extended mode, shifted is nn plus one, and the 2115-mode column is the single C0 byte from
`docs/spec/Keyboards/keyboard-spec.md` section 6.8.3.

| Grid Pos | Key Name | VK Code | Extended | Shifted | 2115 Mode | PC key |
|----------|----------|---------|----------|---------|-----------|--------|
| F47 | TAB | 9 (VK_TAB) | `ESC[16_` | `ESC[17_` | `0x09` (HT) | Ctrl+Tab (Ctrl+Shift+Tab shifted). Plain Tab presses TABRIGHT (A49) |
| F48 | SEARCH | 0 | `ESC[18_` | `ESC[19_` | `0x11` (DC1) | Alt+W |
| F49 | REPLACE | 0 | `ESC[20_` | `ESC[21_` | `0x14` (DC4) | Alt+Q |
| E13 | NEWPARA | 192 | `ESC[86_` | `ESC[87_` | `0x08` (BS) | Alt+E |
| E47 | GUILLEMETS | 0 | `ESC[22_` | `ESC[23_` | `0x1A` (SUB) | Alt+B |
| E48 | JUST | 0 | `ESC[24_` | `ESC[25_` | `0x12` (DC2) | Alt+J |
| E49 | SINGLEGUILLEMETS | 0 | `ESC[26_` | `ESC[27_` | `0x13` (DC3) | Alt+C |
| D99 | INNS | 45 (VK_INSERT) | `ESC[82_` | `ESC[83_` | `0x07` (BEL) | Insert, Alt+I |
| D13 | LF | 10 | `0x0A` | `0x0A` | `0x0A`, `AlwaysSameCode` | none by default |
| D47 | ROLLUP | 33 (VK_PRIOR) | `ESC[28_` | `ESC[29_` | `0x06` (ACK) | Page Up |
| D48 | ANGRE | 0 | `ESC[30_` | `ESC[31_` | `0x15` (NAK) | Alt+A, Alt+Backspace |
| D49 | ROLLDN | 34 (VK_NEXT) | `ESC[32_` | `ESC[33_` | `0x05` (ENQ) | Page Down |
| C99 | MODE | 0 | `ESC[84_` | `ESC[85_` | `0x05` (ENQ) | Alt+Z |
| C47 | FIELDLEFT | 0 | `ESC[34_` | `ESC[35_` | `0x0C` (FF) | Alt+D |
| C49 | FIELDRIGHT | 0 | `ESC[36_` | `ESC[37_` | `0x17` (ETB) | Alt+G |
| A47 | TABLEFT | 0 | `ESC[38_` | `ESC[39_` | `0x15` (NAK) | Alt+R |
| A49 | TABRIGHT | 0 | `ESC[40_` | `ESC[41_` | `0x09` (HT) | Tab, Alt+T |

---

## Function Keys F1-F8

A TDV2200 has eight function keys, F1 to F4 on the F row and F5 to F8 on the E row. F1 is the
terminal's OWN F1 (`ESC[50_`), measured on a live D100 on 1 September 2026. It is not HJELP, which
is a separate key (G53). In the registry F2 and F3 are the only keys with a Ctrl variant; on the
real firmware the Ctrl codes of F1 to F4 do more (see the
[differences section](#where-the-bytes-sent-differ-from-the-registry-columns)). In 2115 mode F5
to F8 send the plain characters shown rather than a control byte.

**No PC key reaches these eight keys by default.** PC F1 to F8 press the PUSH keys P1 to P8
(pc-keymap 1.1.0, decided for RetroCore's map over the nd-120 one). Use the virtual keyboard or
bind a PC key to them.

| Grid Pos | Key Name | VK Code | Extended | Shifted | Ctrl | 2115 Mode |
|----------|----------|---------|----------|---------|------|-----------|
| F51 | F1 | 112 (VK_F1) | `ESC[50_` | `ESC[51_` | — | `0x1E` (RS) |
| F52 | F2 | 113 (VK_F2) | `ESC[52_` | `ESC[53_` | `ESC[54_` | `0x1F` (US) |
| F53 | F3 | 114 (VK_F3) | `ESC[55_` | `ESC[56_` | `ESC[57_` | `0x18` (CAN), see note |
| F54 | F4 | 115 (VK_F4) | `ESC[58_` | `ESC[59_` | — | — |
| E51 | F5 | 116 (VK_F5) | `ESC[60_` | `ESC[61_` | — | `000` |
| E52 | F6 | 117 (VK_F6) | `ESC[62_` | `ESC[63_` | — | `00` |
| E53 | F7 | 118 (VK_F7) | `ESC[64_` | `ESC[65_` | — | `0`, see note |
| E54 | F8 | 119 (VK_F8) | `ESC[66_` | `ESC[67_` | — | `+` |

Note: the 2115-mode column is the registry's (User's Guide section 7.2). The measured firmware
sends ESC for F3 and `=` for F7 in 2115 mode, and that is what RetroTerm sends; see the
differences section.

Ctrl+F4 on the TDV keyboard is CLEAR (keyboard code FBh): nothing goes to the host. See
"CLEAR" in the differences section.

PC keys F9 to F12 are no longer "no TDV equivalent": F9 and F11 press HJELP, F10 presses FUNK,
F12 presses SLUTT.

---

## PUSH Keys P1-P8

Grid positions G1 to G8, the brown keys at the left of the top row. They are **programmable**: the
registry flags them `IsProgrammable` and gives them no sequence at all, so `GetSequence` answers
null for every one of them in every mode. What a PUSH key sends is whatever the user has stored in
it - Keyboard menu, "Configure PUSH Keys...", saved in `tdv-key-bindings.json`.

**PC keys:** F1 to F8, Alt+1 to Alt+8 and Alt+F1 to Alt+F8 press P1 to P8. Shift with F1 to F8,
and Alt+Shift+F1 to F8, give the shifted PUSH key. The VK column of the registry still says 0, as
the grid reference shows. With Ctrl held a PUSH key sends nothing, even when it is programmed: its
ROM flag byte 05 has no bit 3 (965313 ProcessKeyWithCTRL; `Tdv2200PcKeyMapDefaultsTests.CtrlOnAPushKeySendsNothing`).

An earlier version of this document gave them `ESC[?1~` to `ESC[?8~` and a DCS form for the shifted
keys. No manual held here says that and the registry never did; the table is gone.

---

## Soft Keys S1-S8

**Not in the registry, and not checked by anything.** The only place these appear in the source is
`src/RetroTerm.Core/Terminal/Emulators/TDV/TDVKeyboardMapper.cs`, a name-keyed mapper that nothing
calls, and no manual in `docs/spec/` has been found to cite them. Treat the table as a claim.

| Key Name | VK Code | Sequence | Hex |
|----------|---------|----------|-----|
| SOFT1 | 0 | `ESC [ ? A` | `1B 5B 3F 41` |
| SOFT2 | 0 | `ESC [ ? B` | `1B 5B 3F 42` |
| SOFT3 | 0 | `ESC [ ? C` | `1B 5B 3F 43` |
| SOFT4 | 0 | `ESC [ ? D` | `1B 5B 3F 44` |
| SOFT5 | 0 | `ESC [ ? E` | `1B 5B 3F 45` |
| SOFT6 | 0 | `ESC [ ? F` | `1B 5B 3F 46` |
| SOFT7 | 0 | `ESC [ ? G` | `1B 5B 3F 47` |
| SOFT8 | 0 | `ESC [ ? H` | `1B 5B 3F 48` |

---

## Application Keys

The orange keys on the top row: text editing on the left, file and program control on the right.
Shifted is the number plus one.

| Grid Pos | NO Label | EN Label | VK Code | Extended | Shifted | 2115 Mode | PC key |
|----------|----------|----------|---------|----------|---------|-----------|--------|
| G9 | MERK | MARK | 0 | `ESC[00_` | `ESC[01_` | —, see note | Alt+M |
| G10 | FELT | FIELD | 0 | `ESC[02_` | `ESC[03_` | `0x02` (STX) | Alt+F, Alt+L |
| G11 | AVSN | PARA | 0 | `ESC[04_` | `ESC[05_` | `0x01` (SOH) | Alt+V |
| G12 | SETN | SENT | 0 | `ESC[06_` | `ESC[07_` | `0x03` (ETX) | Alt+N |
| G13 | ORD | WORD | 0 | `ESC[08_` | `ESC[09_` | — | Alt+O |
| G14 | LOKAL | LOCAL | 0 | (local mode - not transmitted) | | | none (the map's Pause is not bound) |
| G47 | STRYK | - | 0 | `ESC[10_` | `ESC[11_` | `0x04` (EOT) | Alt+S, Alt+Delete |
| G48 | KOPI | COPY | 0 | `ESC[12_` | `ESC[13_` | `0x10` (DLE) | Alt+K |
| G49 | FLYTT | MOVE | 0 | `ESC[14_` | `ESC[15_` | `0x19` (EM) | Alt+Y |
| G51 | FUNK | FUNC | 0 | `ESC[42_` | `ESC[43_` | `0x16` (SYN) | F10, Alt+U |
| G52 | SKRIV | PRINT | 44 (VK_SNAPSHOT) | `ESC[44_` | `ESC[45_` | — | Alt+P; Print Screen only through the registry's VK (not checked) |
| G53 | HJELP | HELP | 0 | `ESC [ 46 _` | `ESC[47_` | — | F9, F11, Alt+H |
| G54 | SLUTT | EXIT | 35 (VK_END) | `ESC[48_` | `ESC[49_` | — | End, F12, Alt+X |

Note on G9: the measured firmware sends SO for MERK in 2115 mode; see the differences section.

G11 was registered as "AVSH" until 27 September 2026; the keycap photo `docs/spec/Keyboards/keys/G11.png`
reads AVSN (short for "avsnitt", paragraph). `docs/KBD-ND-246.md` still says AVSH; it is wrong.

---

## System Keys

| Grid Pos | Key Name | VK Code | Sequence | PC key |
|----------|----------|---------|----------|--------|
| G0 | ESC | 27 (VK_ESCAPE) | `0x1B` | Escape |
| D13 | LF | 10 | `0x0A` (LF), `AlwaysSameCode` | none by default |
| E14 | DEL | 46 | `0x7F` (DEL), `AlwaysSameCode` | Delete, Backspace |
| C13 | RETURN | 13 (VK_RETURN) | `0x0D` (CR) | Enter |
| B54 | ENTER (numeric pad) | 13 (VK_RETURN) | `0x0D` (CR); `ESC[81_` in pad function mode | pad Enter (arrives as Enter, so it presses C13) |
| A5 | SPACE | 32 (VK_SPACE) | the space character; the registry holds no sequence for it | Space (typed text) |
| D0 | CTRL | 162 (VK_LCONTROL) | (modifier only) | Ctrl |
| B99 | SHIFT (L) | 160 (VK_LSHIFT) | (modifier only) | Shift |
| B11 | SHIFT (R) | 161 (VK_RSHIFT) | (modifier only) | Shift |

**Corrected 12 December 2026:** this section used to say the PC Backspace key (VK 8) is not on the
TDV grid. Since 11 December 2026 PC Backspace presses DEL (E14) and sends `0x7F`, the same as PC
Delete (pc-keymap 1.1.0; `Tdv2200PcKeyMapDefaultsTests.BackspaceSendsWhatDelSends`). Ctrl+Backspace
is Ctrl+DEL, also `0x7F` (`CtrlBackspaceIsCtrlDel`). Grid E13, which sits where a PC has Backspace,
is NEWPARA and sends `ESC[86_` - see Editing and Navigation Function Keys; it is on Alt+E.

Ctrl+Space sends NUL: A5 has no sequence of its own, so this comes from the Ctrl rule shared with
the VT terminals (`MapUniversalControl` in `KeyboardMapper.cs`).

---

## Control Keys

TDV2115 mode control codes (C0 character set). These are the codes a HOST sends to the terminal;
they are listed here because in 2115 mode several keys send the same bytes back.

| Key Name | TDV2115 Code | Hex | Description |
|----------|--------------|-----|-------------|
| VIDEO_OFF | STX | 0x02 | Turn video off |
| VIDEO_ON | ETX | 0x03 | Turn video on |
| ERASE_LINE | EOT | 0x04 | Erase to end of line |
| LIGHT1_ON | ENQ | 0x05 | Turn on LED 1 |
| LIGHT2_ON | ACK | 0x06 | Turn on LED 2 |
| BELL | BEL | 0x07 | Terminal bell |
| CURSOR_LEFT | BS | 0x08 | Move cursor left |
| TAB | HT | 0x09 | Horizontal tab |
| LINE_FEED | LF | 0x0A | Line feed |
| CURSOR_DOWN | VT | 0x0B | Move cursor down |
| ROLL_UP | FF | 0x0C | Roll screen up |
| CURSOR_RETURN | CR | 0x0D | Carriage return |
| UNDERLINE | SO | 0x0E | Enable underline |
| NORMAL | SI | 0x0F | Disable underline |
| CURSOR_LOAD | DLE | 0x10 | Start binary positioning |
| LIGHT3_ON | NAK | 0x15 | Turn on LED 3 |
| LIGHTS_OFF | SYN | 0x16 | Turn off all LEDs |
| ROLL_DOWN | ETB | 0x17 | Roll screen down |
| CURSOR_RIGHT | CAN | 0x18 | Move cursor right |
| ERASE_PAGE | EM | 0x19 | Erase page |
| CURSOR_UP | FS | 0x1C | Move cursor up |
| CURSOR_HOME | GS | 0x1D | Move cursor home |

---

## Numeric Keypad

The pad keys send their character. In **numeric pad function mode** (spec section 6.8.4) each pad
key sends `ESC [ nn _` instead, including ENTER. The pad has a SPACE key (D54) and a minus (C54);
it has no plus. `docs/KBD-ND-246.md` gives D54 as minus and C54 as plus; both are wrong.

The PC's pad keys send their typed text (the map pairs NumPad0 with A51 and so on, but these are
character keys and are not bound). Whether a PC pad key sends the pad function sequence when pad
function mode is on: not checked.

| Grid Pos | Key Label | VK Code | Sequence | Pad function mode |
|----------|-----------|---------|----------|-------------------|
| A51 | 0 | 96 (VK_NUMPAD0) | `0` | `ESC[68_` |
| B51 | 1 | 97 (VK_NUMPAD1) | `1` | `ESC[69_` |
| B52 | 2 | 98 (VK_NUMPAD2) | `2` | `ESC[70_` |
| B53 | 3 | 99 (VK_NUMPAD3) | `3` | `ESC[71_` |
| C51 | 4 | 100 (VK_NUMPAD4) | `4` | `ESC[72_` |
| C52 | 5 | 101 (VK_NUMPAD5) | `5` | `ESC[73_` |
| C53 | 6 | 102 (VK_NUMPAD6) | `6` | `ESC[74_` |
| D51 | 7 | 103 (VK_NUMPAD7) | `7` | `ESC[75_` |
| D52 | 8 | 104 (VK_NUMPAD8) | `8` | `ESC[76_` |
| D53 | 9 | 105 (VK_NUMPAD9) | `9` | `ESC[77_` |
| A53 | . | 110 (VK_DECIMAL) | `.` | `ESC[78_` |
| C54 | - | 109 (VK_SUBTRACT) | `-` | `ESC[79_` |
| D54 | SPACE | 0 | space | `ESC[80_` |
| B54 | ENTER | 13 (VK_RETURN) | `0x0D` (CR) | `ESC[81_` |

OCR correction (keyboard-spec 6.8.4, verified 2026-02): the original OCR misread the D51 to D53
terminator as `3F` (`?`) instead of `5F` (`_`). A fresh OCR confirmed all pad keys end in `_`.

---

## Modifier Keys

| Grid Pos | Key Name | VK Code | Purpose | PC key |
|----------|----------|---------|---------|--------|
| B99 | SHIFT (Left) | 160 (VK_LSHIFT) | Modify key output | Shift |
| B11 | SHIFT (Right) | 161 (VK_RSHIFT) | Modify key output | Shift |
| D0 | CTRL | 162 (VK_LCONTROL) | Control key modifier | Ctrl |
| E0 | CAPS | 20 (VK_CAPITAL) | Caps Lock toggle | the PC's own Caps Lock (the map's Caps Lock = CAPS is not bound) |
| C0 | LOCK | 20 (VK_CAPITAL) | Lock mode toggle | none bound (the map gives Scroll Lock; not checked in the app) |
| C99 | MODE | 0 | Terminal mode switch; sends `ESC[84_` | Alt+Z |
| D99 | INNS | 45 (VK_INSERT) | Insert/Expand mode; sends `ESC[82_` | Insert, Alt+I |

---

## Where the bytes sent differ from the registry columns

The tables above give the registry's columns, because the tests check this document against them.
What RetroTerm actually sends for a key that is not a character key comes from the 4580 ROM codes
and the measured firmware (`Tdv4580KeyboardTables.cs`, made from keys.json spec version 1.0.0).
Compared key by key on 12 December 2026, they agree everywhere except here:

| Key | Mode or modifier | Registry column says | RetroTerm sends (measured firmware) |
|---|---|---|---|
| MERK (G9) | Extended Control off | nothing | 0x0E (SO) |
| F3 (F53) | Extended Control off | 0x18 (CAN) | 0x1B (ESC) |
| F7 (E53) | Extended Control off | `0` | `=` |
| any key whose ROM control code is empty | Ctrl held | the normal or shifted sequence | nothing. Of the keys with sequences, only these have a control code: the arrows, HOME, RETURN, LF, DEL, FUNK, SKRIV, HJELP, SLUTT, F2, F3, F4 |
| F2 (F52) | Ctrl, Extended Control off | `0x1F` (the registry has no Ctrl column in this mode) | nothing |
| F3 (F53) | Ctrl, Extended Control off | `0x18` | nothing |
| FUNK, SKRIV, HJELP, SLUTT (G51 to G54) | Ctrl | the normal sequence | nothing (codes FDh, FCh, F8h, F9h): on the real terminal these are local actions - STOP PRINT, START PRINT, MODE (set-up menu), BREAK (keyboard-spec 6.8.5) |
| F4 (F54) | Ctrl | the normal sequence | nothing: this is CLEAR, code FBh |
| ESC (G0) | Shift | (no shifted column) | 0x1B; with Ctrl nothing (no control code) |
| DEL (E14) | Shift, Ctrl | (no column) | 0x7F |

The F3 and F7 differences are open: keyboard-spec 6.8.3 (from User's Guide section 7.2) gives CAN
and `0`, the firmware measurement gives ESC and `=`. Which is right on a physical terminal: not
checked. MERK sending SO disagrees with keyboard-spec 6.8.3, which lists G9 among the keys with no
code with Extended Control off.

### CLEAR

CLEAR is Ctrl+F4 on the TDV keyboard (F54, keyboard code FBh). It sends nothing to the host. On the
real terminal it turns off the application LEDs (L1 to L4) and the error LEDs (WAIT, CAR, ERROR),
and restores the picture if the screen was blanked by the time-out (keyboard-spec 6.8.5). After
`ESC \` ends a privacy message, the TDV 2200 main board waits for exactly this code (U93 293E) and
then removes the message; RetroTerm does the same (`TDV2200Emulator.IsClearKey`,
`TerminalSession.TryGiveKeyToGraphicsBoard`).

No PC key presses CLEAR by default: PC Ctrl+F4 is Ctrl on P4, which sends nothing. From the code
(not run): click F4 on the virtual keyboard with Ctrl, or bind a PC key to F54 and hold Ctrl with it.

On the TDV 2215 layout 961292-2 the CLEAR code FBh sits on G13 instead (keyboard-spec 4.2). That is
a different keyboard; RetroTerm's tables are the 2200's 965313.

---

## Editing keys and what real hardware still has to confirm

This part comes from `docs/TDV-KEYBOARD-HARDWARE-VALIDATION.md` (created 26 June 2026). It covers
the editing keys (E13, E14, G47 STRYK, B47 left arrow, PC Backspace and Delete) and Ctrl, because
those had spec conflicts or PC-key questions.

**Status, 12 December 2026:** still no physical ND 246 / TDV-2200/9 hardware for a wire capture.
What has changed since June: the real firmware has been run in RetroCore and its bytes measured
(keys.json), and that answers several of the open questions below. A measurement of the real
firmware in an emulator is not the same as a capture from a physical terminal; the second is still
wanted.

### Which source wins

Use sources in this order until hardware proves otherwise:

| Priority | Source | What it tells you |
|----------|--------|-------------------|
| 1 | **TDV-2200/9 User's Guide** §7–8 | Bytes on the serial line (host view), per Extended Control switch position |
| 2 | **Keyboard EPROM layout** (`docs/spec/Keyboards/keyboard-spec.md` §3–4) | Internal keyboard-microcontroller codes before terminal firmware translation |
| 3 | **Terminal firmware** (2215 ROM notes in `docs/spec/TDV2200/Testing2215/`) | How received bytes affect the display (e.g. `0x08` → `handle_backspace` at `0x2a6c`) |
| 4 | **NOTIS termcap / terminfo** (`docs/TermCap.txt`; the `nd246.ti` file is not in this repository, checked 12 December 2026) | What Unix hosts *expected* — may disagree with each other and with the User's Guide |
| 5 | **RetroTerm implementation** | Best-effort emulation policy — not ground truth |

Since December 2026 there is a sixth kind of source the list did not have: the real 2200/9 S
firmware run in RetroCore, with what it sent measured key by key (`keys.json`, in
`Tdv4580KeyboardTables.cs`). Where it and the User's Guide disagree, see the differences section.

**Keyboard ROM bytes are not wire bytes.** Example: layout 965313-0 stores **E13 Normal = `0xEE`**,
but the User's Guide says the host receives **`0x08`** (Extended Control off) or **`CSI 86 _`**
(Extended Control on). The measured firmware agrees with the User's Guide on both.

### The keyboard ROM (layout 965313-0, TDV-2200/9S Norwegian)

From `docs/spec/Keyboards/keyboard-spec.md` §4.1, with the ROM codes as `Tdv4580KeyboardTables.cs`
holds them:

| Key | Label | ROM Normal | ROM Shift | ROM Ctrl |
|------|-------|------------|-----------|----------|
| E13 | NewParagraph | `0xEE` | `0xFE` | — |
| E14 | Del | `0x7F` | `0x7F` | `0x7F` |
| B47 | Left | `0xB4` | `0xB4` | `0xB4` |
| G47 | STRYK | `0xF1` | `0xD0` | — |

keyboard-spec §4.1 gives "—" for the E14 and B47 shift codes; the tables made from keys.json give
7Fh and B4h. Which one copied the ROM right: not checked here.

Internal code map (keyboard-spec appendix): `0xEE`/`0xFE` → E13, `0xF1` → G47 STRYK.

### The User's Guide - wire bytes

Source: `docs/spec/TDV2200/OCR/TDV-2200_9-User-s_Guide-ND_combined.md`

**DEL key (E14) — text behaviour (§4):** erases the character at the cursor, or moves left one
column and erases there.

**Extended Control off** (§7.1–7.2):

| Key | Wire byte(s) | Notes |
|-----|--------------|-------|
| E13 | `08` | Listed as BS; same code family as B47 ← |
| E14 | `7F` | DEL |
| B47 ← | `08` | BS |
| G47 STRYK | `04` | EOT (Ctrl+D class) |

§7.1: `<08> BS … or ◄ E13 or B47`

**Extended Control on** (§8):

| Key | Unshift | Shift | Fixed? |
|-----|---------|-------|--------|
| E13 | `CSI 86 _` | `CSI 87 _` | No |
| E14 | `7F` | `7F` | **Yes — "E14 is always DEL"** |
| B47 ← | `08` | `08` | **Yes — "B47 is always"** |
| G47 STRYK | `CSI 10 _` | `CSI 11 _` | No |

**OCR correction:** the checklist copied these from the OCR as `ESC X 36 36 _` and `ESC X 38 37 _`.
The OCR misread `5B` (`[`) as `58` (`X`) - the same error `docs/KBD-ND-246.md` records - and the
digits of 86 as 66. The bytes are `1B 5B 38 36 5F` (`CSI 86 _`) and `1B 5B 38 37 5F` (`CSI 87 _`),
which is what the registry and the measured firmware give.

**`<00>` NUL** in §7.1 is **CTRL @** (`CTRL <40>`), not a normal backspace or DEL press.

### Termcap and terminfo (what hosts expected, not the Tandberg manual)

| File | Backspace-related | Delete-related |
|------|-------------------|----------------|
| NOTIS termcap `tdv2200` (`docs/TermCap.txt` line 103) | `kb=^H`, `kl=^H` → `0x08` | (no `kd`-style delete key in the excerpt) |
| terminfo `tdv2200.ti` / `nd246.ti` | `kbs=\177` → `0x7F` | `kdch1=\E[10_` → G47 STRYK |

The terminfo files are not in this repository (searched 12 December 2026); the two terminfo values
are as the June checklist recorded them, not checked.

**Conflict:** termcap backspace = `0x08`; terminfo `kbs` = `0x7F`. The User's Guide gives `0x08` to
E13/B47 (Extended Control off) and `0x7F` to E14 always. RetroTerm's PC Backspace now sends `0x7F`,
which is what terminfo `kbs` expects; PC Left sends `0x08`, which is what termcap `kb`/`kl` expect.

### Firmware notes (2215 analysis - receive side only)

From `docs/spec/TDV2200/Testing2215/control_char_handlers_analysis.md`:

- Dispatch: `0x08` → BS handler at `0x2a6c`
- NVRAM `backspace_enable_flag` at `0x5f22` can turn backspace handling off

This does **not** say what the keyboard *sends* for E13/E14; only how the terminal reacts to `0x08`
once received.

### What RetroTerm does today (12 December 2026)

The June checklist recorded a policy that has since changed. The PC rows below were wrong by
December and are corrected from pc-keymap 1.1.0 and the tests named.

TDV keys (registry, and the measured firmware where it differs):

| Key | Extended Control on | Extended Control off (2115) | With Ctrl |
|-----|-------------|---------------------|--------------------------|
| E13 | `CSI 86 _` / `CSI 87 _` | `0x08` | nothing (ROM has no control code) |
| E14 | `0x7F` | `0x7F` | `0x7F` |
| G47 | `CSI 10 _` / `CSI 11 _` | `0x04` (registry `SimpleAscii`, and measured) | nothing |
| B47 | `0x08` | `0x08` | `0x08` |

Name aliases in the registry: `BACKSPACE` → E13, `DELETE`/`DEL` → E14 (virtual keyboard labels).

PC keys:

| PC key | June 2026 checklist said | RetroTerm sends today | Proof |
|--------|-----------------|-----------|---------------|
| **Backspace** (VK 8) | `0x08` | `0x7F` (presses DEL, E14) | `Tdv2200PcKeyMapDefaultsTests.BackspaceSendsWhatDelSends`; `TDVMapperNavigationTests` |
| **Ctrl+Backspace** | `0x00`, caught in the UI before the mapper | `0x7F` (Ctrl+DEL). The UI no longer catches it | `Tdv2200PcKeyMapDefaultsTests.CtrlBackspaceIsCtrlDel` |
| **Delete** (VK 46) | `CSI 10 _` (G47 STRYK) | `0x7F` (DEL, E14), since 6 December 2026 | `TDVMapperNavigationTests.Delete_SendsTDVNative_NotVT220` |
| **Shift+Delete** | `CSI 11 _` | `0x7F` | `TDVMapperNavigationTests.ShiftDelete_SendsTDVShiftedNative` |
| **Alt+Delete** | `CSI 10 _` | `CSI 10 _` (G47 STRYK), unchanged | `TDVMapperNavigationTests.AltDelete_GoesToBindings_NotRegistry` |
| **Left arrow** (VK 37) | `0x08` | `0x08` (B47), unchanged | registry, `AlwaysSameCode` |

The June list of "intentional guesses" is settled by the owner's decisions: PC Delete is E14, not
G47 (6 December 2026); PC Backspace is E14 as well (11 December 2026); Ctrl+Backspace follows the
map's modifier rule and is no longer NUL (7 December 2026).

### Hardware checks still wanted

When hardware is available, capture **raw serial bytes** (hex) for each cell. Record: terminal
model, keyboard ROM layout ID (keyboard command `0x2F`, keyboard-spec §7.3), national variant,
Extended Control switch, Numeric Pad mode, LOCK/CAPS/CTRL state.

**Priority A - editing keys.** The "Expected" columns are the User's Guide; the "Measured
firmware" column is keys.json, not a physical capture.

| ID | Key | Expected, Extended off | Expected, Extended on | Measured firmware | Modifiers to test |
|----|-----|--------------|-------------|------|-------------------|
| **HW-A01** | E13 (¶ NewParagraph) | `08` | `1B 5B 38 36 5F` | the same | None, Shift |
| **HW-A02** | E14 (DEL) | `7F` | `7F` | the same, Shift and Ctrl too | None, Shift, **Ctrl** |
| **HW-A03** | B47 (←) | `08` | `08` | the same, Shift and Ctrl too | None, Shift, Ctrl |
| **HW-A04** | G47 (STRYK / US DELETE) | `04` | `1B 5B 31 30 5F` | the same | None, Shift |
| **HW-A05** | Ctrl+E13 | User's Guide silent | User's Guide silent | nothing sent | Ctrl |
| **HW-A06** | Ctrl+E14 | User's Guide silent | User's Guide silent | `7F` | Ctrl |
| **HW-A07** | Ctrl+B47 | User's Guide silent | User's Guide silent | `08` | Ctrl |
| **HW-A08** | Ctrl+H (if distinct from E13) | compare to E13 | compare to E13 | not measured | Ctrl |

Pass: captured bytes match the User's Guide for A01 to A04; A05 to A08 confirm or correct the
firmware measurement.

**Priority B - PC mapping questions.** These have no TDV key of their own; capture is optional.

| ID | Question | RetroTerm today | Check by |
|----|----------|-----------------|-------------|
| **HW-B01** | What do SINTRAN/NOTIS programs expect for "rubout"? | PC Backspace → `7F` (DEL) | Run NOTIS on ND with a real terminal; note which key people press |
| **HW-B02** | terminfo `kbs=177` vs termcap `kb=^H` | Backspace sends `7F`, Left sends `08` | `tput kbs` on a period ND Unix; capture the real key |
| **HW-B03** | PC Delete meaning | E14 `7F` (owner's decision 6 December 2026) | Compare G47 and E14 on real hardware |

**Priority C - mode and layout variants.**

| ID | Check | Why |
|----|-------|-----|
| **HW-C01** | ROM layout 965313-0 vs 961292-2 vs 961299-3 | E13/E14 differ between the 5313 layout and the 2215 layouts 1292/1299 |
| **HW-C02** | Extended switch physically off vs on | Completely changes E13 and G47 |
| **HW-C03** | TDV-2215 vs TDV-2200/9 | The 2215 may not have Extended mode (not checked) |
| **HW-C04** | `backspace_enable_flag` / set-up menu | The firmware may ignore BS even when `08` arrives |
| **HW-C05** | Keyboard ROM check command `0x2D` → `AA` | Confirms the keyboard EPROM is present (keyboard-spec §7.3) |

**Priority D - the fixed "always" keys** (User's Guide §8, keyboard-spec 6.8.3). Confirm they are
the same with Extended Control on and off and with Shift:

| Keys listed as "always" | Expected wire byte (from the guide) |
|-------------------------|----------------------------|
| E14 | `7F` |
| D13 | `0A` (LF) |
| C13 | `0D` (CR) |
| B47 | `08` (the OCR table once showed `06`/`08` - check on hardware) |
| B48, B49, C48, A48, G0 | `1D`, `18`, `1C`, `0B`, `1B` (keyboard-spec 6.8.3 fixed keys) |

### How to capture

Setup:

1. TDV-2200/9 or ND 246 on serial (write down baud, parity, 7 or 8 data bits).
2. Extended Control switch: test **both** positions separately.
3. Note the keyboard layout sticker, or read the layout ID with keyboard command `0x2F`.
4. Use a **serial logger** (logic analyser, RS-232 tap, or the RetroTerm test server in hex-dump
   mode) - not the emulator's reading of it.

Per key:

1. Clear the log.
2. Press the key once (no repeat).
3. Write down the hex bytes in order.
4. Repeat with Shift, then Ctrl (if the key takes Ctrl by its printed labels).
5. For E14 DEL: note what happens on screen (erase at cursor, or rub out to the left).

Log format:

```text
HW-A01 | TDV-2200/9 NO | ROM 5313 | Ext=OFF | E13 | none | 08
HW-A01 | TDV-2200/9 NO | ROM 5313 | Ext=ON  | E13 | none | 1B 5B 38 36 5F
```

Store captures under `docs/spec/TDV2200/captures/keyboard/` (create it when the first capture
exists; it does not exist on 12 December 2026).

Without hardware: unit tests against the User's Guide tables (`TDVMapperNavigationTests` for E13
and E14), a cross-check of `TDV2200KeyRegistry.GetSequence()` against §7.2 and §8, and never
terminfo alone as proof for `kbs`. The 2215 firmware analysis proves the receive path for `0x08`,
not what the keyboard sends for E13.

### Open questions

| # | Question | Spec says | RetroTerm does | Status |
|---|----------|-----------|----------------|------------|
| Q1 | E13 with Extended on - is PC Backspace `08` or `CSI 86 _`? | E13 sends CSI; B47 sends `08` | PC Backspace is neither: it presses DEL (`7F`). E13 is on Alt+E | Settled by the owner, 11 December 2026 |
| Q2 | Ctrl+E13 / Ctrl+E14 wire bytes? | User's Guide silent; some documents say `00` | Ctrl+E13 nothing, Ctrl+E14 `7F` (measured firmware) | Needs a physical capture (HW-A05, HW-A06) |
| Q3 | PC Delete → G47 or E14? | No PC key; G47 = delete character, E14 = DEL | E14 `7F` | Settled by the owner, 6 December 2026 |
| Q4 | termcap `kb=^H` vs terminfo `kbs=DEL`? | Both in the June notes | Backspace `7F`, Left `08` | HW-B02 and host testing |
| Q5 | B47 Extended on: `08` or OCR typo `06`? | §8 says `08` "always" | `08`, and the measured firmware sends `08` | Physical capture (HW-A03) |
| Q6 | Does a received `7F` take the same path as `08` plus erase? | The text describes DEL behaviour | The emulator handles both | Hardware and a display test |
| Q7 | Layout 1299 E13 Normal = `08` in ROM - wire difference? | The 1299 table differs from 5313 | Registry and tables follow 5313 | HW-C01 |

### After a hardware capture

For each matrix ID mark it **CONFIRMED** (matches; update RetroTerm if needed), **DEVIATION**
(write down the difference, attach the capture, file an issue) or **N/A** (wrong keyboard or
layout for the test). Then:

1. Update `TDV2200KeyRegistry` / `TDV2200KeyboardMapper` (or keys.json) if the wire bytes differ.
2. Add regression tests with the captured hex strings.
3. Note the confirmed behaviour in `docs/spec/Keyboards/keyboard-spec.md` §6.8 footnotes.
4. Record the confirmed rows in this document, the one the registry tests pin.

---

## The ND 246 keyboard layout

This part comes from `docs/KBD-ND-246.md` (created 21 November 2025). The key labels are now taken
from `TDV2200KeyRegistry.cs` (`InitializeLabels`), because that file's tables had wrong keys on
eleven grid positions; see "What was wrong in KBD-ND-246.md" below.

**Source:** TDV-2200/9 User's Guide (ND), Part no. 408356, Publication no. 5599, November 1984.
**OCR text:** `docs/spec/TDV2200/OCR/TDV-2200_9-User-s_Guide-ND_combined.md`

### Supported national variants

The registry holds twelve label sets (`TDV2200KeyRegistry.LanguageCodes`):

1. **Norwegian (no)** - the default
2. **Danish (dk)**
3. **Swedish (sv)**
4. **German (de)**
5. **US ASCII (us)**
6. **French (fr)**
7. **SDS** - Norsk Data Standard
8. **FAO** - special variant
9. **English/UK (en)**
10. **Swiss (ch)**
11. **Finnish (fi)**
12. **Icelandic (is)**

`docs/KBD-ND-246.md` lists a thirteenth, "Keyboard", a debug view showing grid positions; it is not
a language in the registry. Whether the app still offers it: not checked.

Only Norwegian has measured codes: the 4580 keyboard ROM 965313 holds one layout, 531300, the
Norwegian ND one (read 8 December 2026). The other layouts have no ROM, so their character keys
send their printed legends through the layout's 7-bit national set
(`TDV2200KeyRegistry.CharacterKeyText`).

### The grid

Every key has a letter-number grid name:

- **Rows** A to G (A = bottom, the space bar; G = top).
- **Columns** 0 to 54 (main area, navigation area and numeric pad).
- **Column 99** is the leftmost modifier key in rows B, C and D (B99 SHIFT, C99 MODE, D99 INNS).
- Column 50 is a gap between the navigation area and the pad; the ROM has entries for A50 to G50
  but no key is there (keyboard-spec §4.1).

### Row layout (corrected)

```
G-row: ESC, P1-P8, MERK/FELT/AVSN/SETN/ORD/LOKAL, STRYK/KOPI/FLYTT, FUNK/SKRIV/HJELP/SLUTT
F-row: TAB, SEARCH (... ...), REPLACE (/aaa aaa), F1-F4 (F4 with CLEAR on Ctrl)
E-row: CAPS, 1-0, + ?, @ `, NEWPARA, DEL, GUILLEMETS/JUST/SINGLEGUILLEMETS, F5-F8
D-row: INNS/EKSP, CTRL, Q-P, Å, ^ ~, LF, ROLLUP/ANGRE/ROLLDN, pad 7 8 9 SPACE
C-row: MODE, LOCK, A-L, Ø, Æ, ' *, RETURN, FIELDLEFT/UP/FIELDRIGHT, pad 4 5 6 -
B-row: SHIFT, < >, Z-M , . -, SHIFT, LEFT/HOME/RIGHT, pad 1 2 3, ENTER (tall)
A-row: SPACE, TABLEFT/DOWN/TABRIGHT, pad 0 (wide), pad .
```

The Norwegian character legends in this sketch are the registry's and the key map's legends; the
F-row and E-row names are the registry's key names.

### National key labels

As the registry holds them (main legend, then the shifted legend under it). Not re-checked against
the User's Guide in this merge.

#### Row G (top)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| G0 | ESC | ESC | ESC | ESC | ESC | ESC | ESC | ESC | ESC | ESC | ESC | ESC |
| G1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 | P1 |
| G2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 | P2 |
| G3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 | P3 |
| G4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 | P4 |
| G5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 | P5 |
| G6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 | P6 |
| G7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 | P7 |
| G8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 | P8 |
| G9 | MERK | MRK | MERK | MERK | MARK | MARQ | MERK | MERK | MARK | MARK | MERK | MERK |
| G10 | FELT | FELT | FÄLT | FELT | FIELD | CHAMP | FELT | FELT | FIELD | FIELD | KENTTÄ | FELT |
| G11 | AVSN | AVSN | AVSN | AVSN | PARA | PARA | AVSN | AVSN | PARA | PARA | KAPPALE | AVSN |
| G12 | SETN | SETN | SETN | SETN | SENT | SENT | SETN | SETN | SENT | SENT | LAUSE | SETN |
| G13 | ORD | ORD | ORD | ORD | WORD | MOT | ORD | ORD | WORD | WORD | SANA | ORD |
| G14 | LOKAL | LOKAL | LOKAL | LOKAL | LOCAL | LOCAL | LOKAL | LOKAL | LOCAL | LOCAL | LOKAL | LOKAL |
| G47 | STRYK | STRYK | STRYK | STRYK | DELETE | SUPPR | STRYK | STRYK | DELETE | DELETE | POISTA | STRYK |
| G48 | KOPI | KOPI | KOPI | KOPI | COPY | COPIE | KOPI | KOPI | COPY | COPY | KOPIOI | KOPI |
| G49 | FLYTT | FLYTT | FLYTT | FLYTT | MOVE | DEPL | FLYTT | FLYTT | MOVE | MOVE | SIIRRÄ | FLYTT |
| G51 | FUNK | FUNK | FUNK | FUNK | FUNC | FONC | FUNK | FUNK | FUNC | FUNC | FUNK | FUNK |
| G52 | SKRIV | SKRIV | SKRIV | SKRIV | PRINT | IMPRI | SKRIV | SKRIV | PRINT | PRINT | KIRJ | SKRIV |
| G53 | HJELP | HJLP | HJÄLP | HJELP | HELP | AIDE | HJELP | HJELP | HELP | HELP | AUTA | HJÁLP |
| G54 | SLUTT | SLUT | SLUTT | SLUTT | EXIT | FIN | SLUTT | SLUTT | EXIT | EXIT | LOPPU | HÆTTA |

#### Row F

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| F47 | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- | TAB<br>- |
| F48 | ··· | ··· | ··· | ··· | ··· | ··· | ··· | ··· | ··· | ··· | ··· | ··· |
| F49 | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa | /aaa |
| F51 | F1 | F1 | F1 | F1 | F1 | F1 | F1 | F1 | F1 | F1 | F1 | F1 |
| F52 | F2 | F2 | F2 | F2 | F2 | F2 | F2 | F2 | F2 | F2 | F2 | F2 |
| F53 | F3 | F3 | F3 | F3 | F3 | F3 | F3 | F3 | F3 | F3 | F3 | F3 |
| F54 | F4 | F4 | F4 | F4 | F4 | F4 | F4 | F4 | F4 | F4 | F4 | F4 |

#### Row E (number row)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| E0 | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS | CAPS |
| E1 | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! | 1<br>! |
| E2 | 2<br>" | 2<br>" | 2<br>" | 2<br>" | 2<br>@ | 2<br>" | 2<br>" | 2<br>" | 2<br>" | 2<br>" | 2<br>" | 2<br>" |
| E3 | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># | 3<br># |
| E4 | 4<br>$ | 4<br>$ | 4<br>¤ | 4<br>$ | 4<br>$ | 4<br>$ | 4<br>$ | 4<br>§ | 4<br>$ | 4<br>$ | 4<br>$ | 4<br>$ |
| E5 | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% | 5<br>% |
| E6 | 6<br>& | 6<br>& | 6<br>& | 6<br>& | 6<br>^ | 6<br>& | 6<br>& | 6<br>& | 6<br>& | 6<br>& | 6<br>& | 6<br>& |
| E7 | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>& | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>/ | 7<br>/ |
| E8 | 8<br>( | 8<br>( | 8<br>( | 8<br>( | 8<br>* | 8<br>( | 8<br>( | 8<br>( | 8<br>( | 8<br>( | 8<br>( | 8<br>( |
| E9 | 9<br>) | 9<br>) | 9<br>) | 9<br>) | 9<br>( | 9<br>) | 9<br>) | 9<br>) | 9<br>) | 9<br>) | 9<br>) | 9<br>) |
| E10 | 0<br>= | 0<br>= | 0<br>= | 0<br>= | 0<br>) | 0<br>= | 0<br>= | 0<br>= | 0<br>= | 0<br>= | 0<br>= | 0<br>= |
| E11 | +<br>? | +<br>? | +<br>? | +<br>? | -<br>_ | +<br>? | +<br>? | +<br>? | +<br>? | +<br>? | +<br>? | +<br>? |
| E12 | @<br>&#96; | @<br>&#96; | @<br>&#96; | @<br>&#96; | =<br>+ | @<br>&#96; | @<br>&#96; | @<br>&#96; | @<br>&#96; | @<br>&#96; | @<br>&#96; | @<br>&#96; |
| E13 | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | &#96;<br>~ | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; | ´<br>&#92; |
| E14 | DEL | DEL | DEL | DEL | DEL | DEL | DEL | DEL | DEL | DEL | DEL | DEL |
| E47 | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» | «<br>» |
| E48 | JUST | JUST | JUST | JUST | JUST | JUST | JUST | JUST | JUST | JUST | JUST | JUST |
| E49 | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ | ‹›<br>›‹ |
| E51 | F5 | F5 | F5 | F5 | F5 | F5 | F5 | F5 | F5 | F5 | F5 | F5 |
| E52 | F6 | F6 | F6 | F6 | F6 | F6 | F6 | F6 | F6 | F6 | F6 | F6 |
| E53 | F7 | F7 | F7 | F7 | F7 | F7 | F7 | F7 | F7 | F7 | F7 | F7 |
| E54 | F8 | F8 | F8 | F8 | F8 | F8 | F8 | F8 | F8 | F8 | F8 | F8 |

#### Row D (Q row)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| D99 | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS | INNS<br>EXPS |
| D0 | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL | CTRL |
| D1 | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q | Q<br>q |
| D2 | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w | W<br>w |
| D3 | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e | E<br>e |
| D4 | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r | R<br>r |
| D5 | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t | T<br>t |
| D6 | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y | Y<br>y |
| D7 | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u | U<br>u |
| D8 | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i | I<br>i |
| D9 | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o | O<br>o |
| D10 | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p | P<br>p |
| D11 | Å<br>å | Å<br>å | Å<br>å | Ü<br>ü | [<br>{ | ^<br>¨ | Å<br>å | [<br>{ | [<br>{ | Ü<br>ü | Å<br>å | Ð<br>ð |
| D12 | ^<br>~ | ¨<br>^ | ¨<br>^ | +<br>* | ]<br>} | $<br>£ | ¨<br>^ | ]<br>} | ]<br>} | +<br>* | ¨<br>^ | Þ<br>þ |
| D13 | LF | LF | LF | LF | LF | LF | LF | LF | LF | LF | LF | LF |
| D47 | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ | ⇑<br>⇐ |
| D48 | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE | ANGRE |
| D49 | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ | ⇓<br>⇒ |
| D51 | 7 | 7 | 7 | 7 | 7 | 7 | 7 | 7 | 7 | 7 | 7 | 7 |
| D52 | 8 | 8 | 8 | 8 | 8 | 8 | 8 | 8 | 8 | 8 | 8 | 8 |
| D53 | 9 | 9 | 9 | 9 | 9 | 9 | 9 | 9 | 9 | 9 | 9 | 9 |
| D54 | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ | ⌴ |

#### Row C (A row)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| C99 | MODE | MODE | MODE | MODE | MODE | MODE | MODE | MODE | MODE | MODE | MODE | MODE |
| C0 | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK | LOCK |
| C1 | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a | A<br>a |
| C2 | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s | S<br>s |
| C3 | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d | D<br>d |
| C4 | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f | F<br>f |
| C5 | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g | G<br>g |
| C6 | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h | H<br>h |
| C7 | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j | J<br>j |
| C8 | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k | K<br>k |
| C9 | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l | L<br>l |
| C10 | Ø<br>ø | Ø<br>ø | Ö<br>ö | Ö<br>ö | ;<br>: | Ö<br>ö | Ø<br>ø | ;<br>: | ;<br>: | Ö<br>ö | Ö<br>ö | ;<br>: |
| C11 | Æ<br>æ | Æ<br>æ | Ä<br>ä | Ä<br>ä | '<br>" | Ä<br>ä | Æ<br>æ | '<br>" | '<br>" | Ä<br>ä | Ä<br>ä | '<br>" |
| C12 | '<br>* | '<br>* | '<br>* | #<br>' | &#92;<br>&#124; | '<br>* | '<br>* | #<br>~ | #<br>~ | #<br>' | '<br>* | '<br>* |
| C13 | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN | RETURN |
| C47 | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ | ⇐ |
| C48 | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ | ↑ |
| C49 | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ | ⇒ |
| C51 | 4 | 4 | 4 | 4 | 4 | 4 | 4 | 4 | 4 | 4 | 4 | 4 |
| C52 | 5 | 5 | 5 | 5 | 5 | 5 | 5 | 5 | 5 | 5 | 5 | 5 |
| C53 | 6 | 6 | 6 | 6 | 6 | 6 | 6 | 6 | 6 | 6 | 6 | 6 |
| C54 | - | - | - | - | - | - | - | - | - | - | - | - |

#### Row B (Z row)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| B99 | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT | SHIFT |
| B0 | &lt;<br>&gt; | &gt;<br>&lt; | &gt;<br>&lt; | &lt;<br>&gt; | Z<br>z | &lt;<br>&gt; | &gt;<br>&lt; | Z<br>z | Z<br>z | &lt;<br>&gt; | &gt;<br>&lt; | &gt;<br>&lt; |
| B1 | Z<br>z | Z<br>z | Z<br>z | Y<br>y | X<br>x | W<br>w | Z<br>z | X<br>x | X<br>x | Y<br>y | Z<br>z | Z<br>z |
| B2 | X<br>x | X<br>x | X<br>x | X<br>x | C<br>c | X<br>x | X<br>x | C<br>c | C<br>c | X<br>x | X<br>x | X<br>x |
| B3 | C<br>c | C<br>c | C<br>c | C<br>c | V<br>v | C<br>c | C<br>c | V<br>v | V<br>v | C<br>c | C<br>c | C<br>c |
| B4 | V<br>v | V<br>v | V<br>v | V<br>v | B<br>b | V<br>v | V<br>v | B<br>b | B<br>b | V<br>v | V<br>v | V<br>v |
| B5 | B<br>b | B<br>b | B<br>b | B<br>b | N<br>n | B<br>b | B<br>b | N<br>n | N<br>n | B<br>b | B<br>b | B<br>b |
| B6 | N<br>n | N<br>n | N<br>n | N<br>n | M<br>m | N<br>n | N<br>n | M<br>m | M<br>m | N<br>n | N<br>n | N<br>n |
| B7 | M<br>m | M<br>m | M<br>m | M<br>m | ,<br>&lt; | ,<br>; | M<br>m | ,<br>&lt; | ,<br>&lt; | M<br>m | M<br>m | M<br>m |
| B8 | ,<br>; | ,<br>; | ,<br>; | ,<br>; | .<br>&gt; | .<br>: | ,<br>; | .<br>&gt; | .<br>&gt; | ,<br>; | ,<br>; | ,<br>; |
| B9 | .<br>: | .<br>: | .<br>: | .<br>: | /<br>? | /<br>! | .<br>: | /<br>? | /<br>? | .<br>: | .<br>: | .<br>: |
| B10 | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ | -<br>_ |
| B11 |  |  |  |  |  |  |  |  |  |  |  |  |
| B47 | ← | ← | ← | ← | ← | ← | ← | ← | ← | ← | ← | ← |
| B48 | HOME | HOME | HOME | HOME | HOME | HOME | HOME | HOME | HOME | HOME | HOME | HOME |
| B49 | → | → | → | → | → | → | → | → | → | → | → | → |
| B51 | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 1 |
| B52 | 2 | 2 | 2 | 2 | 2 | 2 | 2 | 2 | 2 | 2 | 2 | 2 |
| B53 | 3 | 3 | 3 | 3 | 3 | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
| B54 | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER | ENTER |

#### Row A (space bar row)

| Grid Pos | Norwegian | Danish | Swedish | German | US ASCII | French | SDS | FAO | English | Swiss | Finnish | Icelandic |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A5 |   |   |   |   |   |   |   |   |   |   |   |   |
| A47 | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; | ←&#124; |
| A48 | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ | ↓ |
| A49 | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; | →&#124; |
| A51 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| A53 | . | . | . | . | . | . | . | . | . | . | . | . |

### What was wrong in KBD-ND-246.md

Corrected against the registry and the key map on 12 December 2026:

| Key | KBD-ND-246.md said | Correct | Proof |
|---|---|---|---|
| G11 | AVSH (no, dk, sv, de, sds, fao, is) | AVSN | registry; keycap photo `docs/spec/Keyboards/keys/G11.png` |
| F51 to F54 | PUSH SI, HEX SO, CLEAR, empty | F1, F2, F3, F4. SI, SO and CLEAR are their Ctrl functions (SI and SO on Ctrl+F2 and Ctrl+F3 per keyboard-spec 6.8.5, CLEAR on Ctrl+F4) | registry; Tdv4580KeyboardTables `F4 [CLEAR]`; measured F1 on a live D100 |
| E14 | @ | DEL (sends 7F) | registry; measured on the 9 S firmware |
| E12 | &#124; and &#96; | @ and &#96; (US: = +) | registry labels; key map legend for E12 |
| E13 | ´ and &#96; | NEWPARA (¶); the registry's labels are ´ and &#92; | registry |
| D13 | a wider filler key | LF (sends 0A) | registry; keyboard-spec 6.8.3 fixed keys |
| D47 / D49 | PG DN / PG UP | D47 is ROLLUP (up arrow, PC Page Up), D49 is ROLLDN (down arrow, PC Page Down) | registry; key map |
| C47 / C48 / C49 | ERASE PAGE / ERASE LINE / INSERT | FIELDLEFT / UP arrow / FIELDRIGHT | registry |
| A47 | 0 | TABLEFT | registry |
| D54 / C54 | pad minus / pad plus | pad SPACE / pad minus; the pad has no plus | registry; keyboard-spec 6.8.4 |
| D48 shifted legend | EKSP (and national words for "expand") | the registry has no shifted legend for ANGRE; EKSP is the shifted legend of D99 INNS | registry |

The D99 national labels in KBD-ND-246.md (INS/EXP, EINS/ERWE, APPND/EXP, IN.L/EXP and so on) are
not in the registry, which gives INNS/EXPS for every language. Which is right for the non-Norwegian
keyboards: not checked.

### Numeric pad and right-hand block (corrected)

| Grid Pos | Label | Function |
|----------|-------|----------|
| G51 | FUNK/FUNC | Function key; Ctrl = STOP PRINT |
| G52 | SKRIV/PRINT | Print key; Ctrl = START PRINT |
| G53 | HJELP/HELP | Help; Ctrl = MODE (set-up menu) |
| G54 | SLUTT/EXIT | Exit; Ctrl = BREAK |
| F51 | F1 | Function key 1 |
| F52 | F2 | Function key 2; Ctrl = SI (see keyboard-spec 6.8.5) |
| F53 | F3 | Function key 3; Ctrl = SO (see keyboard-spec 6.8.5) |
| F54 | F4 | Function key 4; Ctrl = CLEAR |
| E51 to E54 | F5 to F8 | Function keys 5 to 8 |
| D51 | 7 | Pad 7 |
| D52 | 8 | Pad 8 |
| D53 | 9 | Pad 9 |
| D54 | SP | Pad space |
| C51 | 4 | Pad 4 |
| C52 | 5 | Pad 5 |
| C53 | 6 | Pad 6 |
| C54 | - | Pad minus |
| B51 | 1 | Pad 1 |
| B52 | 2 | Pad 2 |
| B53 | 3 | Pad 3 |
| B54 | ENTER | Pad enter (tall) |
| A51 | 0 | Pad 0 (wide) |
| A53 | . | Pad decimal point |

KBD-ND-246.md also had an A54 row, "part of B54", for the lower half of the tall ENTER key. The
registry has no A54 key.

(The Ctrl functions of G51 to G54 and F52 to F54 are from keyboard-spec 6.8.5. On the firmware run
in RetroCore, Ctrl+F2 and Ctrl+F3 do send `ESC[54_` and `ESC[57_` with Extended Control on, so SI
and SO there may be local functions that also send a sequence; not checked.)

### Special keys

**Toggle keys with a lamp:**

1. **C0 (LOCK)**: lock key with a lamp showing when it is on.
2. **E0 (CAPS)**: caps key (KBD-ND-246.md: "depending on variant").

**Wide keys** (from KBD-ND-246.md, not checked against a photo in this merge):

- **A5**: space bar (6 key widths)
- **A51**: pad 0 (2 widths)
- **C0**: LOCK (1.5 widths)
- **E0**: CAPS (1.5 widths)
- **B99**: left SHIFT (1.5 widths)
- **B11**: right SHIFT (1.5 widths)
- **D13**: 1.5 widths. KBD-ND-246.md called it a filler key; it is LF.

**Tall keys:**

- **B54**: pad ENTER (2 rows high; KBD-ND-246.md named the lower half A54)
- **C13**: RETURN (2 rows high on some variants)

### Key colours

From the photo `docs/spec/TDV2200/kbd-ND246-2.jpeg` (as KBD-ND-246.md describes it; the registry's
`TDVKeyColor` agrees for the keys named):

- **Beige/white**: the character keys.
- **Orange**: function keys - MODE, INNS/EKSP, the application keys, the editing keys and F1 to F8.
  (KBD-ND-246.md also listed CTRL, CAPS and "@" as orange; the registry has CTRL, CAPS and the @
  key E12 as white.)
- **Brown**: the navigation block (arrows, HOME, ROLLUP/ROLLDN, FIELDLEFT/RIGHT, TABLEFT/RIGHT),
  the PUSH keys P1 to P8 and LOKAL.
- **Lamps**: red dots on the toggle keys (LOCK, CAPS).

### The CSI format, and the OCR mistake behind "ESC X"

Each function key sends `<1B 5B XX XX 5F>` (`CSI nn _`):

- `1B` = ESC
- `5B` = `[` (CSI introducer)
- `XX XX` = two ASCII digits, the key number (00 to 87)
- `5F` = `_` (final byte)

**OCR correction (2026-02):** the original OCR misread `5B` as `58`, making sequences look like
`ESC X` instead of `ESC [` (CSI). The hex values below are corrected. The same misreading had
reached the hardware checklist; see "The User's Guide - wire bytes" above.

| Key | Unshifted | Shifted | Function |
|-----|-----------|---------|----------|
| **D99** | `<1B 5B 38 32 5F>` (CSI 82 _) | `<1B 5B 38 33 5F>` (CSI 83 _) | INNS/EKSP |
| **C99** | `<1B 5B 38 34 5F>` (CSI 84 _) | `<1B 5B 38 35 5F>` (CSI 85 _) | MODE (Squiggle, ≈) |
| **D48** | `<1B 5B 33 30 5F>` (CSI 30 _) | `<1B 5B 33 31 5F>` (CSI 31 _) | ANGRE/CANCEL |

### References for the layout

1. **TDV-2200/9 User's Guide (ND)**, Part no. 408356, Publication no. 5599, November 1984, in
   `docs/spec/TDV2200/OCR/TDV-2200_9-User-s_Guide-ND_combined.md`. KBD-ND-246.md cited these line
   ranges of that file (not re-checked in this merge):
   - Appendix A: Keyboard Key Numbering (lines 1068-1080)
   - National Variations Table (lines 296-350)
   - Extended Key Labels (lines 362-408)
   - ASCII Character Variations (lines 436-450)
   - CSI Sequences (lines 835-943)
2. **Keyboard photos:**
   - `docs/spec/TDV2200/kbd-ND246-2.jpeg` - Norwegian ND 246 keyboard
   - `docs/spec/TDV2200/kbd-ND246-1.jpeg` - another view
   - `docs/spec/TDV2200/kbd.png` - drawn layout
   - `docs/spec/Keyboards/keys/` - one photo per keycap (G11.png and others)
3. **Code:**
   - `src/RetroTerm.Desktop/Models/TDV2200KeyLayout.cs` - layout
   - `src/RetroTerm.Desktop/Models/KeyboardLayout.cs` - layout enum and definitions
   - `src/RetroTerm.Core/Terminal/Emulators/TDV/TDV2200ISO646Variant.cs` - ISO 646 variants

### History of the layout notes

- **2025-11-21**: first written from the TDV-2200/9 User's Guide (KBD-ND-246.md).
- **2025-11-21**: C99, D99 and D0 positions corrected from the Norwegian layout.
- **2025-11-21**: national labels added for all the layouts.
- **2026-12-12**: merged here; labels taken from the registry, eleven wrong positions corrected.

---

## Complete Grid Position Reference

Every key in the registry, by row. The Sequence column is the extended-mode sequence, or the C0
byte for the `AlwaysSameCode` keys, or the pad-function sequence for the numeric pad. VK is the
registry's code; "PC key" is what reaches the key with the default bindings (pc-keymap 1.1.0).
"typed" means the key sends the PC's typed text for the chosen layout.

### Row G (Top Row) - Y=0

| Position | VK | Type | NO Label | EN Label | Sequence | PC key |
|----------|-----|------|----------|----------|----------|--------|
| G0 | 27 | System | ESC | ESC | `0x1B` | Escape |
| G1 | 0 | PushKey | P1 | P1 | programmable, no fixed sequence | F1, Alt+1, Alt+F1 |
| G2 | 0 | PushKey | P2 | P2 | programmable, no fixed sequence | F2, Alt+2, Alt+F2 |
| G3 | 0 | PushKey | P3 | P3 | programmable, no fixed sequence | F3, Alt+3, Alt+F3 |
| G4 | 0 | PushKey | P4 | P4 | programmable, no fixed sequence | F4, Alt+4, Alt+F4 |
| G5 | 0 | PushKey | P5 | P5 | programmable, no fixed sequence | F5, Alt+5, Alt+F5 |
| G6 | 0 | PushKey | P6 | P6 | programmable, no fixed sequence | F6, Alt+6, Alt+F6 |
| G7 | 0 | PushKey | P7 | P7 | programmable, no fixed sequence | F7, Alt+7, Alt+F7 |
| G8 | 0 | PushKey | P8 | P8 | programmable, no fixed sequence | F8, Alt+8, Alt+F8 |
| G9 | 0 | Function | MERK | MARK | `ESC[00_` | Alt+M |
| G10 | 0 | Function | FELT | FIELD | `ESC[02_` | Alt+F, Alt+L |
| G11 | 0 | Function | AVSN | PARA | `ESC[04_` | Alt+V |
| G12 | 0 | Function | SETN | SENT | `ESC[06_` | Alt+N |
| G13 | 0 | Function | ORD | WORD | `ESC[08_` | Alt+O |
| G14 | 0 | Function | LOKAL | LOCAL | (local) | none |
| G47 | 0 | Special | STRYK | - | `ESC[10_` | Alt+S, Alt+Delete |
| G48 | 0 | Special | KOPI | COPY | `ESC[12_` | Alt+K |
| G49 | 0 | Special | FLYTT | MOVE | `ESC[14_` | Alt+Y |
| G51 | 0 | Special | FUNK | FUNC | `ESC[42_` | F10, Alt+U |
| G52 | 44 | Special | SKRIV | PRINT | `ESC[44_` | Alt+P |
| G53 | 0 | Special | HJELP | HELP | `ESC[46_` | F9, F11, Alt+H |
| G54 | 35 | Special | SLUTT | EXIT | `ESC[48_` | End, F12, Alt+X |

(Alt+F4 is listed as RetroTerm's own default for P4; whether Windows lets it through before it
closes the window: not checked.)

### Row F - Y=70

| Position | VK | Type | Label | Sequence | PC key |
|----------|-----|------|-------|----------|--------|
| F47 | 9 | Function | TAB | `ESC[16_` | Ctrl+Tab |
| F48 | 0 | Function | SEARCH | `ESC[18_` | Alt+W |
| F49 | 0 | Function | REPLACE | `ESC[20_` | Alt+Q |
| F51 | 112 | Function | F1 | `ESC[50_` | none by default |
| F52 | 113 | Function | F2 | `ESC[52_` | none by default |
| F53 | 114 | Function | F3 | `ESC[55_` | none by default |
| F54 | 115 | Function | F4 | `ESC[58_` | none by default |

### Row E (Number Row) - Y=140

| Position | VK | Type | Primary | Shifted | Sequence | PC key |
|----------|-----|------|---------|---------|----------|--------|
| E0 | 20 | Special | CAPS | - | (toggle) | Caps Lock (the PC's own) |
| E1 | 49 | Normal | 1 | ! | `1` / `!` | typed |
| E2 | 50 | Normal | 2 | " (@US) | `2` / `"` | typed |
| E3 | 51 | Normal | 3 | # | `3` / `#` | typed |
| E4 | 52 | Normal | 4 | ¤ ($US) | `4` / `¤` | typed |
| E5 | 53 | Normal | 5 | % | `5` / `%` | typed |
| E6 | 54 | Normal | 6 | & (^US) | `6` / `&` | typed |
| E7 | 55 | Normal | 7 | / (&US) | `7` / `/` | typed |
| E8 | 56 | Normal | 8 | ( (*US) | `8` / `(` | typed |
| E9 | 57 | Normal | 9 | ) | `9` / `)` | typed |
| E10 | 48 | Normal | 0 | = ()US) | `0` / `=` | typed |
| E11 | 189 | Normal | + | ? (-US) | `+` / `?` | typed |
| E12 | 187 | Normal | @ | ` (=US) | `@` / `` ` `` | typed |
| E13 | 192 | Function | NEWPARA | - | `ESC[86_` | Alt+E |
| E14 | 46 | Special | DEL | DELETE | `0x7F` | Delete, Backspace |
| E47 | 0 | Function | GUILLEMETS | - | `ESC[22_` | Alt+B |
| E48 | 0 | Function | JUST | - | `ESC[24_` | Alt+J |
| E49 | 0 | Function | SINGLEGUILLEMETS | - | `ESC[26_` | Alt+C |
| E51 | 116 | Function | F5 | - | `ESC[60_` | none by default |
| E52 | 117 | Function | F6 | - | `ESC[62_` | none by default |
| E53 | 118 | Function | F7 | - | `ESC[64_` | none by default |
| E54 | 119 | Function | F8 | - | `ESC[66_` | none by default |

E11 and B10 share VK 189 (VK_OEM_MINUS); Ronny decided on 2 September 2026 to leave that pair alone.
The reasoning is in the registry beside E11. The key map gives E11 to OemPlus (VK 187) and E12 to
the map's NordicPipeSection key (VK 220), so the registry's VK codes for E11 and E12 are not the
map's; this matters only for the VK fallback, because character keys send typed text.

### Row D (QWERTY Row) - Y=210

| Position | VK | Type | Primary | Sequence | PC key |
|----------|-----|------|---------|----------|--------|
| D99 | 45 | Special | INNS/EXPS | `ESC[82_` | Insert, Alt+I |
| D0 | 162 | Modifier | CTRL | (modifier) | Ctrl |
| D1 | 81 | Normal | Q | `Q`/`q` | typed |
| D2 | 87 | Normal | W | `W`/`w` | typed |
| D3 | 69 | Normal | E | `E`/`e` | typed |
| D4 | 82 | Normal | R | `R`/`r` | typed |
| D5 | 84 | Normal | T | `T`/`t` | typed |
| D6 | 89 | Normal | Y | `Y`/`y` | typed |
| D7 | 85 | Normal | U | `U`/`u` | typed |
| D8 | 73 | Normal | I | `I`/`i` | typed |
| D9 | 79 | Normal | O | `O`/`o` | typed |
| D10 | 80 | Normal | P | `P`/`p` | typed |
| D11 | 219 | Normal | Å (NO) / [ (US) | national | typed |
| D12 | 221 | Normal | ^ (NO) / ] (US) | national | typed |
| D13 | 10 | System | LF | `0x0A` | none by default |
| D47 | 33 | Navigation | ROLLUP (Page Up) | `ESC[28_` | Page Up |
| D48 | 0 | Special | ANGRE | `ESC[30_` | Alt+A, Alt+Backspace |
| D49 | 34 | Navigation | ROLLDN (Page Down) | `ESC[32_` | Page Down |
| D51 | 103 | NumericPad | 7 | `7`; pad function `ESC[75_` | typed |
| D52 | 104 | NumericPad | 8 | `8`; pad function `ESC[76_` | typed |
| D53 | 105 | NumericPad | 9 | `9`; pad function `ESC[77_` | typed |
| D54 | 0 | NumericPad | SPACE | space; pad function `ESC[80_` | none |

### Row C (ASDF Row) - Y=280

| Position | VK | Type | Primary | Sequence | PC key |
|----------|-----|------|---------|----------|--------|
| C99 | 0 | Special | MODE | `ESC[84_` | Alt+Z |
| C0 | 20 | Special | LOCK | (toggle) | none bound |
| C1 | 65 | Normal | A | `A`/`a` | typed |
| C2 | 83 | Normal | S | `S`/`s` | typed |
| C3 | 68 | Normal | D | `D`/`d` | typed |
| C4 | 70 | Normal | F | `F`/`f` | typed |
| C5 | 71 | Normal | G | `G`/`g` | typed |
| C6 | 72 | Normal | H | `H`/`h` | typed |
| C7 | 74 | Normal | J | `J`/`j` | typed |
| C8 | 75 | Normal | K | `K`/`k` | typed |
| C9 | 76 | Normal | L | `L`/`l` | typed |
| C10 | 186 | Normal | Ø (NO) / ; (US) | national | typed |
| C11 | 222 | Normal | Æ (NO) / ' (US) | national | typed |
| C12 | 220 | Normal | ' (NO) / \ (US) | national | typed |
| C13 | 13 | System | RETURN | `0x0D` | Enter |
| C47 | 0 | Navigation | FIELDLEFT | `ESC[34_` | Alt+D |
| C48 | 38 | Navigation | ↑ | `0x1C` | Up |
| C49 | 0 | Navigation | FIELDRIGHT | `ESC[36_` | Alt+G |
| C51 | 100 | NumericPad | 4 | `4`; pad function `ESC[72_` | typed |
| C52 | 101 | NumericPad | 5 | `5`; pad function `ESC[73_` | typed |
| C53 | 102 | NumericPad | 6 | `6`; pad function `ESC[74_` | typed |
| C54 | 109 | NumericPad | - | `-`; pad function `ESC[79_` | typed |

### Row B (ZXCV Row) - Y=350

| Position | VK | Type | Primary | Sequence | PC key |
|----------|-----|------|---------|----------|--------|
| B99 | 160 | Modifier | SHIFT | (modifier) | Shift |
| B0 | 226 | Normal | < > (ISO key left of Z) | chars | typed |
| B1 | 90 | Normal | Z | `Z`/`z` | typed |
| B2 | 88 | Normal | X | `X`/`x` | typed |
| B3 | 67 | Normal | C | `C`/`c` | typed |
| B4 | 86 | Normal | V | `V`/`v` | typed |
| B5 | 66 | Normal | B | `B`/`b` | typed |
| B6 | 78 | Normal | N | `N`/`n` | typed |
| B7 | 77 | Normal | M | `M`/`m` | typed |
| B8 | 188 | Normal | , | `,` | typed |
| B9 | 190 | Normal | . | `.` | typed |
| B10 | 189 | Normal | - / _ | `-`/`_` | typed |
| B11 | 161 | Modifier | SHIFT | (modifier) | Shift |
| B47 | 37 | Navigation | ← | `0x08` | Left |
| B48 | 36 | Navigation | HOME | `0x1D` | Home |
| B49 | 39 | Navigation | → | `0x18` | Right |
| B51 | 97 | NumericPad | 1 | `1`; pad function `ESC[69_` | typed |
| B52 | 98 | NumericPad | 2 | `2`; pad function `ESC[70_` | typed |
| B53 | 99 | NumericPad | 3 | `3`; pad function `ESC[71_` | typed |
| B54 | 13 | NumericPad | ENTER (tall) | `0x0D`; pad function `ESC[81_` | pad Enter (arrives as Enter: C13) |

### Row A (Bottom Row) - Y=420

| Position | VK | Type | Label | Sequence | PC key |
|----------|-----|------|-------|----------|--------|
| A5 | 32 | System | SPACE | space | Space (typed) |
| A47 | 0 | Navigation | TABLEFT | `ESC[38_` | Alt+R |
| A48 | 40 | Navigation | ↓ | `0x0B` | Down |
| A49 | 0 | Navigation | TABRIGHT | `ESC[40_` | Tab, Alt+T |
| A51 | 96 | NumericPad | 0 (wide) | `0`; pad function `ESC[68_` | typed |
| A53 | 110 | NumericPad | . | `.`; pad function `ESC[78_` | typed |

---

## Sequence Notation Legend

| Notation | Meaning | Hex |
|----------|---------|-----|
| `ESC` | Escape character | 0x1B |
| `[` | CSI introducer (follows ESC) | 0x5B |
| `_` | Terminator of every TDV key sequence | 0x5F |

---

## Source Files Reference

- Key Registry (what each TDV key is and its sequence columns): `src/RetroTerm.Core/Terminal/Emulators/TDV/TDV2200KeyRegistry.cs`
- Keyboard ROM and measured firmware tables: `src/RetroTerm.Core/Terminal/Emulators/TDV/Tdv4580KeyboardTables.cs`, `Tdv4580Keyboard.cs`
- PC key map: `src/tests/RetroTerm.Tests/TDV/Spec/pc-keymap.json` (spec 1.1.0) and `src/RetroTerm.Core/Terminal/Emulators/TDV/Tdv2200PcKeyMap.cs`
- Default bindings: `src/RetroTerm.Core/Terminal/Input/TDVKeyBindingConfiguration.cs`
- Keyboard Layout: `src/RetroTerm.Desktop/Models/TDV2200KeyLayout.cs`
- VK Mapper: `src/RetroTerm.Core/Terminal/Input/KeyboardMapper.cs`
- Name-keyed TDV Mapper (no caller): `src/RetroTerm.Core/Terminal/Emulators/TDV/TDVKeyboardMapper.cs`
- Virtual Keyboard: `src/RetroTerm.Desktop/Controls/VirtualKeyboardPanel.axaml.cs`
- Guards on this document: `src/tests/RetroTerm.Tests/Terminal/TdvDocumentFunctionKeyRowsTests.cs` and
  `src/tests/RetroTerm.Tests/Terminal/TdvKeyboardDocumentMatchesTheRegistryTests.cs`
- Tests of the PC key map: `src/tests/RetroTerm.Tests/TDV/Spec/Tdv2200PcKeyMapDefaultsTests.cs`,
  `Tdv2200PcKeyMapBytesTests.cs`, and `src/tests/RetroTerm.Tests/TDV/TDVMapperNavigationTests.cs`

---

## Specifications Reference

- keyboard-spec.md: `docs/spec/Keyboards/keyboard-spec.md` (sections 4.1, 6.3, 6.8.3, 6.8.4 and 6.8.5 give the bytes above)
- TDV-Keys.md: `docs/spec/TDV2200/Term and keyboard info/TDV-Keys.md`
- TDV2215.md: `docs/spec/TDV2215/TDV2215.md` (Section 3.1 TDV 2115 Compatible Mode)
- keyboard_documentation.md: `docs/spec/TDV2200/DOC TDV2200/keyboard_documentation.md` (secondary; an SDL-oriented table. Its E13 Ctrl = `00` is not in the User's Guide tables and may be from the 1299 layout or an error - not checked)
- Modes: `docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md`

---

*Document generated: 2026-02-06. Key tables re-checked against the registry: 2026-09-29. Merged
with KBD-ND-246.md and TDV-KEYBOARD-HARDWARE-VALIDATION.md and checked against pc-keymap 1.1.0:
2026-12-12.*
*Path in the repository: docs/TDV-KEYBOARD-COMPLETE-REFERENCE.md*
