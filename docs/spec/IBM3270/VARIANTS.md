# IBM 3270 terminal and printer variants: what Hercules takes, what RetroTerm does, what is left

Companion to `MODELS.md` (what each IBM 31xx/32xx device is). This file answers three questions:

1. Which terminal and printer types can be attached to Hercules, and to TK5 (MVS 3.8J) in
   particular, and which of them RetroTerm already does.
2. For each variant RetroTerm does not do: what it did, whether any software uses it (on TK5
   first), what it would be worth to a RetroTerm user, and roughly how much work it is.
3. A short ranked list of what is most worth doing.

Rules for reading it: a fact carries its source in brackets. **UNVERIFIED** means no source in
hand confirmed it. **ESTIMATE** marks a work size, which is a judgement, not a measurement.
Source tags not listed at the end of this file are the ones in `MODELS.md`.

Work sizes, in RetroTerm terms:

- **Small** - a name in a list, a size, a picture; a day or less, plus tests.
- **Medium** - a new piece of the emulator (new orders or structured fields, a new drawing
  layer, a new connection kind); several days, new tests, a TK5 or x3270 check.
- **Large** - a new terminal family or a whole subsystem (new data stream, new protocol); weeks.

---

## 1. What Hercules can attach

Read from the Hercules (SDL Hyperion) source kept beside TK5 on this machine, `console.c` and
`printer.c`, commit `e4b3c8b8` of 14 November 2026 [HS]. The TK5 system on this machine ships
its own Hercules build; that it has the same rules as that source is **UNVERIFIED** (the
measurements in `TN3270-NEGOTIATION.md` section 9 agree with it).

### 1.1 Device types a Hercules configuration can define

| Device statement | What it is | How a client reaches it |
|---|---|---|
| `3270` | Local (channel-attached, non-SNA) 3270 display. Hercules reports itself to the guest as a 3274-1D control unit with a 3278-2 on it [HS console.c, device id bytes] | TN3270 to the Hercules console port (`CNSLPORT`) |
| `3287` | Local 3270 printer, reported as 3287 model 1 [HS] | TN3270 with terminal type `IBM-3287-1` |
| `SYSG` | The "integrated 3270 console" of the service processor, at most one [HS] | TN3270, same port |
| `1052`, `3215` | Printer-keyboard consoles, line by line | Plain telnet: any terminal type that does not start with `IBM-` [HS negotiate_ttype] |
| `3215-C`, `1052-C` | The same consoles typed at the Hercules panel itself, no network [TK5 intcons.cnf] | Not over the network |
| `1403`, `3211`, `3203` | Line printers [HS printer.c HDL_DEVICE] | Write to a file, a pipe, or `sockdev`: a TCP port a print spooler connects to and receives the text [HS printer.c lines 637, 1532-1567] |
| `3505` / `3525` | Card reader / punch; the reader can listen on a socket (`sockdev`) | TK5's port 3505, which RetroTerm's SUBMIT already uses |

A group name may follow the device statement (`03C0 3270 TCAM`) [TK5 tk5.cnf]; a client asks for
the group with the `@` suffix (below).

### 1.2 The terminal types Hercules accepts over TN3270

From the table `tttab` in `console.c` [HS]. Only the screen size ("model") and whether extended
attributes (colour, highlighting) may be used depend on the name:

| Terminal type sent | Screen | Extended attributes |
|---|---|---|
| `IBM-3278-2` .. `IBM-3278-5` | 24x80, 32x80, 43x80, 27x132 | no |
| `IBM-3278-2-E` .. `IBM-3278-5-E` | same | yes |
| `IBM-3279-2` .. `IBM-3279-5` | same | no |
| `IBM-3279-2-E` .. `IBM-3279-5-E` | same | yes |
| `IBM-3277-2` | 24x80 | no |
| `IBM-3179-2` | 24x80 | no |
| `IBM-3180-2` | **27x132** (the source comment says "Yes, '5' !!") | no |
| `IBM-DYNAMIC` | from the Query Reply | yes |
| `IBM-3287-1` | the only printer name; treated as 132 columns | no |
| anything not starting `IBM-` | becomes a 1052/3215 line-mode console | - |

Any other `IBM-` name is refused and Hercules asks for the client's next terminal type [HS].
**There is no model 1 (12x80) entry**: a 3278 model 1 cannot be asked for by name.
The source has **no TN3270E** code at all (no hit for "TN3270E" in `console.c` [HS]), which
agrees with `IBM3270-INTRODUCTION.md`: TK5 is always plain TN3270.

### 1.3 The `@` suffix

`negotiate_ttype` in `console.c` [HS]: an `@` in the terminal type splits it. If what follows
reads as a hexadecimal number it is a **device number** (`IBM-3278-2@0C2`); otherwise it is a
**group name** (`IBM-3278-2@TCAM`). This settles the "NOT VERIFIED" note in
`TN3270-NEGOTIATION.md` section 9 (the measurements there, `@00C2`, `@C3`, `@TCAM`, match).
A display name may only get a `3270` device and `IBM-3287-1` only a `3287` [HS line 3023-3026].

### 1.4 What TK5 is set up with

From `conf/tk5.cnf`, `conf/extcons.cnf`, `conf/intcons.cnf` of the TK5 on this machine [TK5]:

- `00C0`-`00C6`: seven local 3270 displays under **VTAM** (TSO).
- `00C7`: one **3287** printer under VTAM, fed by JRP (see `IBM3270-INTRODUCTION.md` section 11).
- `03C0`-`03C7`: eight local 3270 displays in group **TCAM**, a second, independent way into TSO.
- `0010 3270 CONS`: an MVS operator console as a 3270 (external console configuration); the
  internal one is `0009 3215-C`.
- `0002 3211`, `000E`, `000F`, `030E` `1403`: line printers, all written to files (`prt/`,
  `log/hardcopy.log`). None is a socket.
- `000C 3505` on port 3505 (`sockdev`): the card reader.

Screen sizes on TK5 [TK4 manual p.21-22; TK5 manual, ETPS]:

- VTAM terminals ask the terminal what it is (Query), so any 3278 model works.
- TCAM terminals do not: "all TCAM controlled non SNA 3270 terminals are generated as model 4",
  so a TCAM session must be a **model 4** (the TK4- manual; that TK5 keeps this is UNVERIFIED).
- RFE (the ISPF-like menu) does not start in colour on TCAM terminals because no Query is sent
  [TK4 manual, known issues].
- ETPS, the emergency editor, wants a model 2, 3 or 4; default device `0C0` as a model 4.
- The MVS console has a "3277-2 display console" layout limited to 12 PF keys [TK4 manual,
  known issues] - so the 3277 is still a thing MVS itself knows about.

### 1.5 Which of these already work with RetroTerm

Checked in the source, read only: `src/RetroTerm.Core.Protocols/ConnectionFactory.cs`,
`src/RetroTerm.Ibm3270/*.cs`, and the RetroIO package `RetroIO.Protocols.Tn3270`.

| Hercules device / name | RetroTerm |
|---|---|
| `IBM-3278-2` .. `-5` with `-E` | **Yes.** Offered in the connection dialog (`ConnectionFactory.Ibm3270Displays`) |
| `IBM-DYNAMIC` | **Yes.** Sent when the screen is larger than the model (`Ibm3270Emulator.DynamicTerminalType`) |
| `IBM-3287-1` | **Yes.** `Ibm3287PrinterEmulator`, output to text, PDF or printer; tested on TK5 |
| `@` device number or group | **Yes.** `Tn3270Protocol` sends the whole type with the `@` part on plain TN3270 |
| VTAM displays `00C0`-`00C6`, TCAM `03C0`-`03C7` | **Yes**, TCAM only if model 4 is picked (see 1.4) |
| 3279 colour | **Yes.** Since 29 November 2026 `IBM-3279-2` .. `-5` are offered and sent as `IBM-3279-n-E`, with the 3279's 9 x 12 matrix in the Query Reply (GA33-3056-0 p. 6-1). Hercules treats `3278-n-E` and `3279-n-E` alike [HS] |
| Programmed Symbols (Load PS) | **Yes**: RetroIO loads the sets, the Character Sets query reply announces six loadable sets (`Ibm3270QueryReplyTests`), RetroTerm draws them dot by dot (`DotSymbolStore`), and since 29 November 2026 the slot is the model's own matrix (9 x 16 on models 2-3, 9 x 12 on model 4, GA33-3056-0 p. 6-1). Open (PLAN.md): per-set plane form, dot distances, model 5 matrix. Whether any TK5 program uses PS: UNVERIFIED |
| Partitions (3290-style Create Partition, Jump) | **Being built** at the time of writing: the emulator has `Partition3270`, a JUMP key, and an uncommitted `Ibm3270PartitionKeyTests.cs`. Its state is not judged here |
| `IBM-3277-2`, `IBM-3179-2`, `IBM-3180-2` | **Yes**, since 29 November 2026: offered and sent as Hercules spells them (no `-E`, as in Hercules' table); a larger screen is refused for them, because only an `-E` terminal is asked for its size. The 3277 draws its three lights and shows upper case only (2.2). Whether TK5's TSO logs on to these names without `-E`: UNVERIFIED (measured for a plain 3278-2 only, IKT00405I) |
| 1052/3215 line console | Not a 3270 thing. A plain telnet connection gets one if Hercules defines such a console on the network; TK5 as configured here has its 3215 internal only, so **not reachable** on this TK5 |
| 1403/3211 line printers | **Yes**, as a setting of the TN3270 connection, once the Hercules printer line says `sockdev` (`LINE-PRINTER.md`). Measured on a TK5 container, not on a TK5 that writes files |
| 3505 card reader | Yes, SUBMIT (`IBM3270-INTRODUCTION.md`) |

---

## 2. The variants RetroTerm does not emulate

### 2.1 3278 model 1 (12 x 80)

- **What it did:** a half-height screen, 960 characters [D77]. Used for small data entry jobs.
- **Software:** none known that needs it. Hercules has no name for it (1.2), so a TK5 user
  **cannot get one**; RFC 1576 section 4 lists only models 2-5 (UNVERIFIED that it lists none
  below 2 - re-read if this matters).
- **Value:** none on Hercules. Only a curiosity.
- **Work: Small (ESTIMATE)** - a size in the model list - but pointless while no host accepts it.

### 2.2 3277 with indicator lamps (and the 3275)

- **What it did:** the 1971 display: no status line, three lamps beside the screen (System
  Available, Input Inhibited, Insert Mode) [I71 ch7]; 12x40 (model 1) or 24x80 (model 2).
  Older keyboard, no extended attributes.
- **Software:** Hercules accepts `IBM-3277-2` as a 24x80 screen without extended attributes
  [HS]; to MVS it is still the same `3270` device reported as a 3278-2, so the host sees no
  difference. The MVS console has a 3277-2 layout [TK4 manual] - that is a console setting in
  MVS, not something the terminal type selects (UNVERIFIED how TK5 picks it).
- **Value:** looks. A "1971 mode": lamps drawn instead of line 25, no colour. Nothing a program
  needs.
- **Work: Small to Medium (ESTIMATE)** - a terminal type name, refusing extended attributes,
  and drawing three lamps in place of the OIA (a new picture, not new data handling). The
  12x40 model 1 cannot be had from Hercules.
- **Done 29 November 2026:** `IBM-3277-2` is offered. The three indicators are drawn as IBM
  shows them in SY27-2314-5 (3277 Troubleshooting Guide, July 1975) section 6.2.1 and Diagram
  6-1: small boxes ("blips") on the tube at its right edge, top to bottom SYSTEM AVAILABLE,
  INSERT MODE and INPUT INHIBITED, level with character rows 10, 12 and 14 of a Model 2, each
  labelled on the bezel beside it; a lamp that is off is not drawn. Line 25 is empty on a 3277;
  its row holds the lit lamps' names, drawn as nothing, so READSCREEN and STATUSLINE read the
  state. Lower-case letters show as
  capitals (GA23-0061-2 p. 2-18); when each light is on follows appendix C (p. C-5 Insert Mode,
  p. C-7 an attention key lights Input Inhibited and puts out System Available). Still open
  (PLAN.md): the 3277's own way of showing the NL, EM, FF, DUP and FM codes, and accented
  lower case.

### 2.3 3279 model S3G and Programmed Symbols graphics

- **What it did:** 32x80 colour plus Programmed Symbols: up to six loadable sets of 190
  character shapes, single- or three-plane (colour) [I84 p3-15, p3-18; GA33-3056-0]. Graphics
  are drawn by loading shapes and writing them as characters. It was the terminal GDDM was
  first made for: GDDM was written "to support the 3279 colour display and the 3287 colour
  printer" (Wikipedia; GDDM Release 1.0 general information manual is dated 1979, program
  number 5748-XXH [GC33-0100-0 title page, seen through a search summary - UNVERIFIED in full]).
- **Software on TK5:** **GDDM is not on MVS 3.8J.** GDDM is an IBM licensed program
  (5748-XXH, later part of OS/390 as a priced element [IBM GDDM product page]); MVS 3.8J is
  the last public-domain MVS, and nothing in the TK5 documentation folder names GDDM (the
  docs list was read: BREXX, RFE, RPF, INTERCOMM, MAP3270 and others, no GDDM) [TK5 doc].
  That **no** free program on TK5 loads Programmed Symbols: UNVERIFIED - nothing was found,
  which is not proof. On z/OS and z/VM with a GDDM licence, programs such as GDDM's own
  ICU (charts), ADMCHART and APL2 graphics use it (UNVERIFIED which of these drive PS rather
  than all-points graphics).
- **Value:** low for a TK5 user today; real for someone who connects RetroTerm to a licensed
  z/OS or z/VM (for example a Master-the-Mainframe style system - UNVERIFIED that those have
  GDDM enabled). Also lets a user write a BREXX or assembler program that draws with loaded
  symbols on TK5.
- **Work: Small to Medium (ESTIMATE)** - most of it already exists (`DotSymbolStore`, Load PS
  handling). What is left: check the Character Sets query reply announces the loadable sets,
  the three-plane colour sets, and a test with a real Load PS stream (x3270 does not do PS, so
  the oracle has to be the manual GA23-0059 / GA33-3056).

### 2.4 3179-G, 3192-G, 3270 PC/G and PC/GX: all-points graphics (GDDM)

- **What it did:** a screen where every dot can be set: 720x384 on the 3179-G [L179G],
  720x512 or 960x1000 on the PC/G and PC/GX [I84 p3-9]. The host sends drawing orders
  (lines, arcs, area fill, images) in Graphics Data structured fields; the terminal draws
  them over the text. Needs DFT mode [I84 p3-10]; that the 3179-G needs microcode loaded from
  the control unit: UNVERIFIED.
- **Software:** GDDM only, on licensed MVS/XA and later, VM and VSE. Not on MVS 3.8J (see 2.3).
  Hercules itself passes any bytes through, so a licensed z/OS under Hercules could drive it,
  but Hercules has no terminal type name that announces it - the client would have to say so
  in the Query Reply (UNVERIFIED that GDDM decides on the Query Reply alone).
  x3270 does not do it either (UNVERIFIED; no graphics support is listed in its manual as far
  as known).
- **Value:** rare and impressive - business charts from the 1980s drawn as IBM drew them. Only
  for users with a licensed IBM system that has GDDM; none on TK5. RetroTerm already draws
  ReGIS, Sixel and Tektronix vectors, so the drawing layer exists.
- **Work: Large (ESTIMATE)** - new query replies (Graphics / "Drawing Order" capabilities),
  the GDDM graphics data stream (its order set is in the 3270 data stream manual's graphics
  part and the GDDM manuals on bitsavers), a vector layer over the 3270 text, and no free host
  to test against. Testing would need a z/OS with GDDM.

### 2.5 3290 screen splitting (partitions, several logical terminals)

- **What it did:** a 62x160 plasma panel showing up to four logical terminals at once, and up
  to 16 partitions (host-made windows, each with its own buffer, scrolling, and a Jump key to
  move between them) [I84; I88 p3-10].
- **Software:** two different things. (a) **Several logical terminals**: each is a separate
  host session; RetroTerm already shows several sessions as tabs, so this is a layout question
  only. (b) **Explicit partitions** (Create Partition structured field): used by host programs
  written for the 3290 and by some GDDM applications (UNVERIFIED which). On TK5: no program
  found that sends Create Partition (UNVERIFIED).
- **Value:** (a) low - tabs already do the job; a "4 sessions side by side" view would be a
  nice look. (b) low on TK5, some on licensed systems.
- **Work:** (a) **Medium (ESTIMATE)** - a split window layout. (b) **already in progress** in
  this checkout (see 1.5); size left is not judged here.

### 2.6 3191 / 3192 / 3471 / 3472 look

- **What it did:** the same 3270 data stream as a 3278/3279 in newer, cheaper boxes; 3192 adds
  a 44x80 format and the W models black-on-white [I88; L192W]. The OIA symbols are drawn
  differently on later models (UNVERIFIED in detail).
- **Software:** nothing needs them; a host cannot tell (Hercules has no names for them).
- **Value:** looks only: green or amber-gold phosphor, the 3192-W paper-white, the 3191 font.
  `src/RetroTerm.Core/Fonts/Ibm3191Glyphs*.cs` exists untracked in this checkout, so a 3191 font
  is already being worked on.
- **Work: Small (ESTIMATE)** each - a font and a colour theme. The 44-row screen would need
  `IBM-DYNAMIC` on Hercules (no model name for it).

### 2.7 3270 PC (5271) and its keyboard

- **What it did:** an IBM PC with up to four host sessions, two notepads and a DOS session, in
  windows [L270PC]. Copy between windows.
- **Software:** the 3270 PC Control Program on the PC side; the host sees 3278/3279s.
- **Value:** RetroTerm already has the "KB 3270 Plus" keyboard and tabs. The notepads and
  copy/paste between sessions are the 3270 PC's own idea and RetroTerm's clipboard already
  covers it. Little left.
- **Work: Small (ESTIMATE)** for anything left (for example a 3270 PC style status line); the
  whole program is not worth copying.

### 2.8 Printers 3284, 3286, 3288, 3289, 3262, 3268

- **What they did:** 3284/3286 (1971, 40 and 66 characters per second, 480 or 1920 character
  buffer) [I71]; 3288 line printer (UNVERIFIED details); 3289 line printer 155 or 400 lines a
  minute [I84 p5-10]; 3262 line printer, 3268 dot matrix, 3268-2C four colours [I84 p5-5, 5-6].
- **Software:** on Hercules only the 3287 exists as a 3270 printer; any other printer name is
  refused (`IBM-3287-1` only [HS]). The host program cannot tell the 3270 printers apart beyond
  buffer size. Colour 3287-1C/2C and 3268-2C printing comes from GDDM (not on TK5).
- **Value:** none on Hercules. The line printers that matter on TK5 are the **1403/3211**
  (system printers), which are not 3270 at all (next item).
- **Work:** nothing to do for 3270 printers beyond 3287. A colour 3287 (honour the colour
  attributes in the PDF) would be **Small (ESTIMATE)** but has no free host program to use it.

### 2.9 1403 / 3211 line printers over a socket (found while researching)

- **What it is:** Hercules can make a line printer a TCP listener (`sockdev`); a print spooler
  connects and receives the printed text, with carriage control as LF, CR (overprint) and FF
  [HS printer.c]. (The `crlf` option is refused together with `sockdev`.) On TK5 these printers carry the JES2 job output (SYSOUT) and the hardcopy log.
- **Software:** every batch job on TK5 prints there. Today the user opens `prt/prt00e.txt` by
  hand.
- **Value:** **real.** "Run a job with SUBMIT, see its listing in RetroTerm" would close the
  loop that the card-reader SUBMIT opened. It needs a one-line change in the user's Hercules
  configuration (`000E 1403 <port> sockdev`, without `${TK5CRLF}`), which the user must make.
- **Done, 29 November 2026:** the "Line printer" connection. How to set it up, what Hercules
  sends and what was measured on a TK5 container: `LINE-PRINTER.md`.

### 2.10 1052 / 3215 printer-keyboard console

- **What it is:** the MVS operator console as a line-by-line terminal [HS].
- **Software:** MVS operator commands. On this TK5 the 3215 is internal (on the Hercules
  panel) and the network console is a 3270 (`0010 3270 CONS`), which RetroTerm already can
  reach with `@010` (UNVERIFIED: not tried; whether the external console configuration is the
  one in use is not checked).
- **Value:** small; the 3270 console is the better way.
- **Work: Small (ESTIMATE)** - a plain telnet tab probably already works; a check against
  Hercules is all.

### 2.11 ASCII 31xx serial terminals (3101, 3151, 3161-3164)

- **What they did:** stand-alone ASCII terminals on RS-232, with their own escape codes, used
  on IBM's AIX/RT PC, Series/1, and through protocol converters (3708/3710) to 3270 hosts
  [L161; L162; L151; I101].
- **Software:** AIX and Linux still ship terminfo entries `ibm3101`, `ibm3151`, `ibm3161`,
  `ibm3163`, `ibm3164` (UNVERIFIED for every name). On Hercules: none - Hercules has no ASCII
  full-screen terminal, only the 1052/3215 line console.
- **Value:** low. Useful only to someone with a real AIX or old RS/6000 install. RetroTerm's VT
  emulators cover what those systems normally use.
- **Work: Medium per terminal (ESTIMATE)** - a new emulator in the `TerminalEmulatorBase`
  family, its escape code table from the IBM manuals (3101 manual is on bitsavers [I101]),
  and a keyboard.

### 2.12 5250 terminals (3179-2, 3180-2, 3196, 3197)

- **What they did:** displays for System/36, /38 and AS/400 on twinax [L196; L197]. A
  completely different data stream (5250), block mode like 3270 but not the same orders.
- **Software:** IBM i (AS/400) today, reached by TN5250 (RFC 1205, RFC 2877). Hercules does
  **not** emulate an AS/400, so none of this connects to Hercules or TK5. Free hosts: public
  IBM i systems such as PUB400 exist (UNVERIFIED current terms).
- **Value:** medium for a different audience (IBM i users), zero for the Hercules goal of this
  document. Note `IBM-3179-2` and `IBM-3180-2` in Hercules' table are **3270** names that happen
  to share a number with the 5250 model 2s [HS; L197].
- **Work: Large (ESTIMATE)** - TN5250 negotiation, the 5250 data stream, a 5250 keyboard and
  status line; comparable to the whole 3270 work so far. tn5250 (open source) is an oracle to
  run.

### 2.13 Others found

- **3193 image display** and **3194 diskette display** [L193; L194]: image documents and local
  diskette; no host software on TK5; **Large** and no value here (ESTIMATE).
- **Light pen** (3278, 3191-L, 3192-L) [I84; I88]: a selector pen picks a field. MVS 3.8J
  programs may use selector-pen detectable fields (UNVERIFIED any on TK5). A mouse click as
  "pen" would be **Small (ESTIMATE)**; x3270 does this on mouse click (UNVERIFIED).
- **APL keyboard and APL character set**: APL\360 and APL programs exist for MVS 3.8J
  (UNVERIFIED which are on TK5); the 3270 APL character set is loaded with the Graphic Escape
  order. **Medium (ESTIMATE)**: a character set, Graphic Escape, and an APL keyboard layout.
- **Magnetic stripe reader** (Set MSR Control, listed in `3270-DATA-STREAM.md`): no value.

---

## 3. Ranked: what would be most worth doing

1. (Done: line printer over a socket, 2.9, `LINE-PRINTER.md`.)
2. **Finish Programmed Symbols (2.3)** - mostly built; lets users draw on TK5 with their own
   programs and makes RetroTerm right for GDDM users on licensed systems. Small to Medium.
3. (Done: the other Hercules names, 1.2, and the 3277-2 with lights, 2.2.)
4. **3191/3192 looks (2.6)** - font and phosphor themes; the 3191 font is already under way.
   Small.
5. **APL character set and keyboard (2.13)** - only if an APL on TK5 is confirmed. Medium.
6. **Partitions / split screen (2.5)** - already in progress; a side-by-side view of several
   sessions is extra. Medium.
7. **All-points graphics for GDDM (2.4)** - impressive, but no free host and no free oracle.
   Large.
8. **5250 / TN5250 (2.12)** - a separate product line, not Hercules. Large.
9. **ASCII 31xx terminals (2.11)** - low demand. Medium each.
10. **3278 model 1, 3193, 3194, older printers** - nothing to connect them to. Not worth doing.

---

## Sources

- **[HS]** Hercules (SDL Hyperion) source, `console.c` (`tttab`, `negotiate_ttype`, device
  init) and `printer.c` (`HDL_DEVICE`, `sockdev`, `crlf`), the copy kept beside the TK5 install
  on this machine, commit `e4b3c8b8`, 14 November 2026. Upstream:
  `https://github.com/SDL-Hercules-390/hyperion`.
- **[TK5]** TK5 configuration files `conf/tk5.cnf`, `conf/extcons.cnf`, `conf/intcons.cnf`, and
  the file list of its `doc` folder, on the TK5 install on this machine (read November 2026).
- **[TK4 manual]** *MVS 3.8j Tur(n)key 4- System, User Manual* v1.00, in TK5's `doc` folder,
  pages 21-22 (TCAM screen sizes) and the "Known Issues" table.
- **[TK5 manual]** *TK5 Introduction and User Manual*, in TK5's `doc` folder, section ETPS.
- **[GA33-3056-0]** *IBM 3270 Color and Programmed Symbols*, 1979:
  `https://sharktastica.co.uk/resources/docs/pdf/IBM_GA33-3056-0_3270-Color-PS_1979_bitsavers.pdf`
  (title seen in a search result, not read).
- **[GC33-0100-0]** *GDDM and Presentation Graphics Feature General Information*, May 1980:
  `http://www.bitsavers.org/pdf/ibm/370/GDDM/` (seen through a search summary only).
- **[IBM GDDM product page]** `https://www.ibm.com/products/graphical-data-display-manager`.
- Wikipedia `https://en.wikipedia.org/wiki/Graphical_Data_Display_Manager` - used as a pointer
  only; the "made for the 3279 and 3287" sentence rests on it and is UNVERIFIED.
- RetroTerm source, read only: `src/RetroTerm.Core.Protocols/ConnectionFactory.cs`,
  `src/RetroTerm.Ibm3270/Ibm3270Emulator.cs`, `src/RetroTerm.Ibm3270/Tn3270Protocol.cs`,
  `src/RetroTerm.Ibm3270/Tn3270Connection.cs`; RetroIO `RetroIO.Protocols.Tn3270` (the query
  reply list: Summary, Usable Area, Alphanumeric Partitions, Character Sets, Color,
  Highlighting, Reply Modes, Field Validation, Field Outlining, DDM, Implicit Partition - no
  Graphics reply).
- Other RetroTerm documents: `MODELS.md`, `TN3270-NEGOTIATION.md`, `3270-DATA-STREAM.md`,
  `docs/IBM3270-INTRODUCTION.md`.
