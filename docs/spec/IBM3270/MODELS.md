# IBM 3270 family and the 31xx terminals: what every model is

What each IBM 32xx device in the 3270 family is, plus the 31xx terminals, several of which
are NOT 3270 terminals at all (they are ASCII terminals on a serial line, or 5250 terminals for
IBM's midrange machines). Every fact carries a source tag like **[I84]**; the tags are listed
under "Sources" at the end. Anything no source in hand could confirm is marked **UNVERIFIED**.
Wikipedia was used only to find where to look; a fact that rests on Wikipedia alone is marked
UNVERIFIED.

Words used below:

- **Coax** - the single coaxial cable that joins a 3270 display or printer to its control unit.
- **Control unit** - the box (3271, 3272, 3274, 3174, 3276) that talks to the mainframe and
  serves a cluster of displays and printers. A 3270 display has no host connection of its own.
- **CUT / DFT** - two ways a display can work on a 3274 or 3174. CUT ("control unit
  terminal"): the control unit does the 3270 work and the display is a plain screen and
  keyboard. DFT ("distributed function terminal"): the display runs the 3270 work itself and
  can hold several host sessions on one cable [I84 p3-7].
- **OIA (Operator Information Area)** - the status line under the data area (the "line 25")
  that shows the terminal, cluster and system status [I84 ch1 "Highlights"; D77 ch1].
- **Indicator lamps** - the older way: separate lights beside the screen [I71 ch7].
- **5250** - a different IBM terminal family, for System/34, /36, /38 and AS/400, on twinax
  cable. Not 3270.
- **ASCII terminal** - a character terminal on an RS-232C (or RS-422A / current loop) serial
  line, like a DEC VT100. Not 3270.

## Summary table

| Model | What it is | Family / cable | Introduced | Screen (rows x columns) | Colour | Status line |
|---|---|---|---|---|---|---|
| 3271 | Remote control unit | 3270 | 1971 [I71] | - | - | - |
| 3272 | Local (channel) control unit | 3270 | 1971 [I71] | - | - | - |
| 3274 | Cluster control unit, up to 32 devices | 3270 | 1977 [D77] | - | - | - |
| 3174 | Subsystem control unit, replaces 3274 | 3270 | June 1986 [ZG86] | - | - | - |
| 3276 | Control unit built into a display, up to 8 devices | 3270, remote line | 1977 [D77] | 12x80, 24x80, 32x80, 43x80 by model [D77] | Mono | OIA [D77] |
| 3275 | Remote display with its own control function | 3270, remote line | 1971 [I71] | 12x40 / 24x80 [I71] | Mono | Lamps [I71] |
| 3277 | Display, models 1 and 2 | 3270, coax to 3271/3272 | 1971 [I71] | 12x40 / 24x80 [I71] | Mono | Lamps [I71] |
| 3278 | Display, models 1 to 5 | 3270, coax | 1977 (models 1-4) [D77]; model 5 by May 1979 [D79] | 12x80, 24x80, 32x80, 43x80, 27x132 [D77, D79] | Mono | OIA [D77] |
| 3279 | Colour display | 3270, coax | UNVERIFIED (1979, see below) | 24x80 or 32x80 by model [I84] | 4 or 7 colours, S3G graphics [I84] | UNVERIFIED |
| 3178 | Low-price display | 3270, coax | March 1983 [L178] | 24x80 [I84] | Mono | UNVERIFIED |
| 3179 | Low-price colour display | 3270, coax | March 1984 [L179] | 24x80 [L179] | 7 colours [L179] | UNVERIFIED |
| 3179 G | Colour graphics display | 3270, coax | June 1985 [L179G] | 24x80 or 32x80 [L179G] | 8 colours, 720x384 dots [L179G] | UNVERIFIED |
| 3180 | Multi-format display (model 1) | 3270, coax | by Nov 1984 [I84] | 24x80, 32x80, 43x80, 27x132 [I84] | Mono | UNVERIFIED |
| 3191 | Economy display | 3270, coax | June 1986 [L191] | 24x80 (A, B); 32x80 (D, E, L) [I88] | Mono | OIA [I88] |
| 3192 | Display, models C D F G L W | 3270, coax | Feb 1987 [L192C] | up to 24x80, 32x80, 44x80, 27x132 by model [I88] | 7 colours (C F G) or mono [I88] | UNVERIFIED |
| 3193 | Portrait image display | 3270, coax (DFT) | June 1986 [L193] | up to 48x80, plus images [I88] | Mono | UNVERIFIED |
| 3194 | Display with diskette drive | 3270, coax | June 1986 [L194] | up to 24x80, 31x80, 44x80, 27x132 by model [I88] | Colour or mono [I88] | UNVERIFIED |
| 3290 | Flat plasma panel, up to 4 sessions | 3270, coax | UNVERIFIED (1983) | up to 62x160 [I84] | Orange on black [I84] | UNVERIFIED |
| 3270 PC (5271) | IBM PC with 3270 sessions | 3270, coax | Oct 1983 [L270PC] | 24x80 host, 25x80 DOS [I84] | Mono or colour monitor [I84] | UNVERIFIED |
| 3270 PC/G, PC/GX | 3270 PC with graphics displays | 3270, coax | by Nov 1984 [I84] | 32x80 or 49x80 (5279); 50x80 (5379) [I84] | 8 or 16 colours [I84] | UNVERIFIED |
| 3295 | Plasma monitor for the 3270 PC | 3270 PC monitor | Oct 1984 [L270PC2] | up to 9,920 characters [L270PC2] | Orange on black [L270PC2] | - |
| 3284 / 3286 | Printers, 480 or 1920 char buffer | 3270, coax to 3271/3272 (3284-3 on a 3275) | 1971 [I71] | - | - | - |
| 3287 | Table-top printer | 3270, coax | by 1977 [D77]; colour 1C/2C by 1984 [I84] | 132 print positions [I84] | Mono, or 4 colours | - |
| 3288 | Line printer | 3270 | UNVERIFIED | - | - | - |
| 3289 | Line printer | 3270, coax | by 1977 [D77] | 132 positions [I84] | - | - |
| 3262 / 3268 | Line printer / matrix printer | 3270, coax | by 1984 [I84] | 132 positions [I84] | 3268-2C: 4 colours [I84] | - |
| 3299 | Multiplexer: 8 devices on one coax | 3270 | by Nov 1984 [I84] | - | - | - |
| 3471 | InfoWindow, replaces 3191 A/B | 3270, coax | June 1989 [L471] | 1920 characters [L471] | Mono | UNVERIFIED |
| 3472 | InfoWindow, replaces 3192 | 3270, coax | Sept 1989 [L472] | 1920, 2560, 3440, 3564 characters [L472] | Mono or colour | UNVERIFIED |
| 3101 | ASCII terminal | **ASCII, serial** | by Nov 1979 [M101] | 24x80 + status line [I101] | Mono | 25th line [I101] |
| 3161 / 3163 | ASCII terminals | **ASCII, serial** | June 1985 [L161] | 24x80 + 25th line [L161] | Mono | 25th line [L161] |
| 3162 | ASCII terminal, 132 columns | **ASCII, serial** | Sept 1986 [L162] | 25 or 29 lines x 80 or 132 [L162] | Mono | UNVERIFIED |
| 3164 | ASCII colour terminal | **ASCII, serial** | Feb 1986 [L164] | 24x80 + 25th line [L164] | 8 colours [L164] | 25th line [L164] |
| 3151 | ASCII terminal | **ASCII, serial** | June 1987 [L151] | 24/25 lines x 80 or 132 [L151] | Mono | UNVERIFIED |
| 3196 | Display | **5250, twinax** | June 1986 [L196] | 1920 characters [L196] | Mono | - |
| 3197 | Colour display | **5250, twinax** | C models Feb 1987 [L197] | 24x80 + status line [L197] | Colour | status line [L197] |
| 3102, 3104 | Printer / display (see below) | UNVERIFIED | UNVERIFIED | UNVERIFIED | UNVERIFIED | UNVERIFIED |

"by <date>" means the earliest source in hand already lists it; the real announcement may be
earlier.

## What RetroTerm emulates

Checked in the source (read only), November 2026:

- **IBM 3278 models 2, 3, 4 and 5** - the only displays a TN3270 connection offers:
  `src/RetroTerm.Core.Protocols/ConnectionFactory.cs`, `Ibm3278Models` =
  `IBM-3278-2` ... `IBM-3278-5`, with screens 24x80, 32x80, 43x80 and 27x132
  (`Ibm3278ModelSizes`, from RFC 1576 section 4 and x3270's `3270ds.h`). Model 1 (12x80) is not
  offered. The name sent to the host carries `-E` (for example `IBM-3278-2-E`,
  `src/RetroTerm.Ibm3270/Tn3270Protocol.cs`), which tells the host the terminal understands the
  extended data stream (colour, highlighting).
- **3279 colours** - `src/RetroTerm.Ibm3270/Ibm3270Emulator.cs` calls itself "an IBM 3278/3279
  display station": it draws 3279 base colour (colour from field type when the host sends no
  colour) and extended colour, in x3270's RGB values. There is no separate 3279 model name to
  pick; the screen size comes from the 3278 model.
- **The OIA (line 25)** - drawn by the emulator, with IBM's symbols (see recent commits and
  `KEYBOARD.md`).
- **IBM 3287 printer** - `IBM-3287-1` (`ConnectionFactory.Ibm3287`,
  `src/RetroTerm.Ibm3270/Ibm3287PrinterEmulator.cs`, `Printer3287.cs`).
- **Keyboards** (`src/RetroTerm.Ibm3270/Ibm3270Keyboards.cs`): the 3278 87-key Typewriter
  keyboard, the 3278 Data Entry keyboard, the 3278 Data Entry Keypunch keyboard, and the 122-key
  "KB 3270 Plus" keyboard in the style of the 3270 PC.
- **Other displays of Hercules' table** (since 29 November 2026): `IBM-3279-2` .. `-5`,
  `IBM-3277-2` (its three indicators beside the screen as in SY27-2314-5 Diagram 6-1, upper case only), `IBM-3179-2` and
  `IBM-3180-2` (`ConnectionFactory.Ibm3270Displays`).
- **Not emulated:** every other model in this file - no 3277 model 1, no 3279 programmed-symbol
  graphics, no 3290 panel, no 3179 G / 3192 G graphics, and none of the ASCII or 5250 31xx
  terminals as such (RetroTerm's VT emulators are a separate thing).

---

## Control units and multiplexers

### 3271 and 3272 Control Units (1971)
- 3271: remote control unit on a phone line; 3272: local control unit on the System/360 or
  /370 channel. Each in model 1 (for 480-character devices) and model 2 (1920-character) [I71].
- Up to 32 devices per control unit; a model 1 control unit takes only model 1 displays and
  printers, a model 2 takes either [I71].
- Display cable up to 2000 feet from a 3271/3272 [I71, table 8-1].

### 3274 Control Unit (1977)
- Floor-standing; up to 32 displays and printers, to the host by channel (local) or by a
  communications line (remote) [D77]. Described as new in the May 1977 manual [D77].
- Has "Type A" ports (for 3278-style devices) and "Type B" ports (for the older 3277-style
  devices, "Category B") [I84 ch6; D79].

### 3174 Subsystem Control Unit (1986)
- Announced 17 June 1986 (EMEA letter ZG86-0224): large models 01L, 01R, 02R, 03R; small models
  51R, 52R, 53R [ZG86]. Very small models 81R and 82R followed in February 1987 [ZG87].
- Connects 3270 terminals to the host, including through 3299 multiplexers [I88 ch7].
- That it was later renamed "Establishment Controller": UNVERIFIED (Wikipedia only).

### 3276 Control Unit Display Station (1977)
- A table-top display with a control unit inside, for remote use: its own screen plus up to
  seven more 3278 displays and 3287 printers, eight in all [D77].
- Models 1-4 use BSC line protocol (1200 to 7200 bit/s); models 11-14 use SNA/SDLC (up to
  9600 bit/s) [I84 p6-10].
- Screen by model: 1/11 = 12x80, 2/12 = 24x80, 3/13 = 32x80, 4/14 = 43x80 [D77].
- A 3279 cannot attach to a 3276 that has the SDLC/BSC switch feature [I84 p6-11].

### 3299 Terminal Multiplexer
- Sits between a 3274 and up to eight terminals, so one coax runs from the control unit, up to
  1500 m (4,920 ft); four 3299s give 32 terminals [I84 ch7].
- Does not attach to a 3274 model 51C or a 3276 [I84, figure note 4]. Models 2 and 3 are
  listed in 1988 [I88 ch8].
- Year introduced: UNVERIFIED (already in the November 1984 manual [I84]).

## Displays

### 3275 Display Station (1971)
- A display with a remote control function built in, for a site that needs a single display;
  can drive one 3284 model 3 printer [I71].
- Model 1: 480 characters (12 rows x 40); model 2: 1920 characters (24 x 80) [I71].
- Status: the three on-screen indicators of the 3277 plus five more lamps, off the screen, for
  the communication line [I71 ch7].

### 3277 Display Station (1971)
- The original 3270 display, coax to a 3271 or 3272 [I71].
- Model 1: 12 rows x 40 columns (480 characters); model 2: 24 x 80 (1920) [I71 appendix C].
- **Indicator lamps, not an OIA**: "Three indicators are found on all 3277 display stations",
  in a vertical row to the right of the screen [I71 ch7].
- Keyboards: Typewriter, Data Entry, Data Entry Keypunch, Operator Console, APL, Text [I84 p3-19].
- Graphics: a special order (RPQ) attaches a non-IBM graphic storage display, tablet and
  plotter [I84 p3-19]. That this is the "3277 GA" driving a Tektronix 4013/4015: UNVERIFIED
  (Wikipedia only).

### 3278 Display Station (models 1-4 in 1977, model 5 by 1979)
- The monochrome display of the 3274 generation; coax to a 3274 Type A port or to a 3276
  [D77; I84 p3-18].
- Screens [D77; D79; I84 p3-17]:
  - Model 1: 12 x 80 (960 characters)
  - Model 2: 24 x 80 (1920)
  - Model 2A: 24 x 80, the system console of 4300 and 308x processors [I84]
  - Model 3: 32 x 80 (2560)
  - Model 4: 43 x 80 (3440)
  - Model 5: 27 x 132 (3564), or 24 x 80 [D79; I84]
- That models 3, 4 and 5 can switch to 24 x 80 is stated for model 5 only [I84]; for 3 and 4 it
  rests on the "alternate size" in the data stream, which is not re-checked here.
- Keyboards: Typewriter, Data Entry, Data Entry Keypunch, APL, Text, Overlay, Attribute Select
  [I84 p3-17]; selector light pen optional [I84].
- Features: Programmed Symbols (up to six sets of 190 user-defined shapes, the way a 3278 does
  monochrome graphics), extended highlighting (blink, reverse, underscore) [I84 p3-18].
- **OIA**: the 1977 manual introduces "an Operator Information Area at the bottom of each
  display screen" with the 3274/3278 generation [D77 ch1].
- Model 5 attaches to every 3274 except model 21B [I84 p3-18].

### 3279 Color Display Station
- IBM's colour 3270 display; coax to a 3274 Type A port, or (base colour only) to a 3276
  [I84 p3-16].
- Models [I84 p3-15]:
  - S2A: 24 x 80, base colour - four colours (white, red, blue, green) chosen by field type
  - S2B: 24 x 80, extended colour - seven colours (adds pink, yellow, turquoise) per field or
    per character, plus extended highlighting
  - S3G: 32 x 80, extended colour plus Programmed Symbols (graphics)
  - 2C: 24 x 80 colour console for 4300 processors
  - 02X / 03X: customer-chosen features, 24 x 80 / 32 x 80
- The 1988 manual also lists models 2A, 3A, 2X, 3X, 2B, 3B as 3279 models, in the list of displays the 5209 Link Protocol Converter supports [I88 p8-5; the scan reads "28", taken here as 2B]. That
  2A/3A are base colour and 2B/3B extended colour, 24 / 32 rows: UNVERIFIED beyond the model
  list (Wikipedia says so).
- A switch picks base colour or green monochrome [I84 p3-16].
- Keyboards: Typewriter, Data Entry, Data Entry Keypunch, APL, Text, Overlay, Operator Console,
  Attribute Select [I84 p3-15].
- Year: **UNVERIFIED**. Wikipedia says 1979; the earliest 3279 document found is IBM
  GA33-3056-0, a 1979 colour and programmed-symbols manual (title only seen, on sharktastica).
- OIA: UNVERIFIED for the 3279 specifically (it is a 3274-generation display like the 3278).

### 3178 Display Station (1983)
- Announced 8 March 1983: compact, low-price, 1920-character 12-inch screen, "function
  equivalent to the base function provided by the IBM 3278 Model 2" [L178].
- 24 x 80 on all models; keyboards by model: C1 75-key Data Entry, C2 87-key Typewriter, C3 and
  C4 87-key Typewriter with numeric pad [I84 p3-13].
- Attaches to a 3274 Type A port, a 3276, or a 4321/4331 processor [I84 p3-14].

### 3179 Color Display Station (1984) and 3179 G (1985)
- 3179 (model 1): announced 20 March 1984; 7-colour, 1920-character, 14-inch; plug compatible
  with 3279 S2A, S2B, 2A, 2B, 2X [L179].
- 122-key Typewriter keyboard with 24 PF keys; can emulate a 3178, 3278 or 3279 keyboard
  [I84 p3-2].
- Attaches to a 3274, 3276, or a 4321/4331 processor [I84 p3-3].
- 3179 G1, G2: announced 18 June 1985; eight colours, 1920 or 2560 characters (24 or 32 lines),
  14-inch, with an all-points-addressable (every dot settable) screen of 720 x 384 dots; the
  3979 Expansion Unit adds a mouse and plotter port [L179G].
- That the 3179 G works only in DFT mode and needs microcode loaded from the control unit:
  UNVERIFIED (Wikipedia only).
- **Not the same machine:** the 3179 **model 2** is a 5250 (twinax) display for System/36 and
  /38 - the 3197 C models are "follow-on products to the IBM 3179 Color Display Station
  Model 2", which use the same twinax cable as the 3196 and "other IBM 5250" devices [L197].

### 3180 Display Station (model 1)
- Low price with four screen formats: 24 x 80, 32 x 80, 43 x 80, 27 x 132 - "3278 Models 2
  through 5 screen formats" [I84 p3-4].
- 122-key keyboard, Typewriter or Data Entry layout [I84 p3-4].
- Attaches to a 3274, a 3276, or a 4300 processor [I84 p3-5].
- Year: UNVERIFIED (Wikipedia: 20 March 1984; present in the November 1984 manual [I84]).
- As with the 3179, the 3180 **model 2** is a 5250 twinax device [L197].

### 3191 Display Station (1986)
- Announced 16 June 1986: economy monochrome, 1920 characters, 12-inch, green or amber-gold
  [L191]. Models D and E (14-inch, 1920 or 2560 characters) announced 16 June 1987 [L191DE].
- Screens: models A and B 24 x 80 plus the OIA; models D, E and L 32 x 80 plus the OIA [I88].
- Keyboards: 102-key Enhanced, 104-key and 122-key typewriter [I88]. Model L has a selector
  light pen [I88].
- Attaches to a 3174, 3274 or 3276 Type A port, and to 4321/4331/4361 and 4701/4702 [L191].
- That it is CUT only: UNVERIFIED (Wikipedia only).

### 3192 Display Station (1987)
- C models announced 17 February 1987 as the replacement for the 3179 model 1: 7 colours,
  1920 or 2560 characters, 14-inch [L192C]. G models (colour graphics, follow-on to the 3179 G)
  also 17 February 1987 [L192G]; W models (black on white) 26 January 1988 [L192W].
- Screens by model [I88]:
  - C: 7-colour 14-inch, 24x80 or 32x80
  - D: green 15-inch, 24x80, 32x80, 44x80, 27x132
  - F: 7-colour high-resolution 14-inch, 24x80, 32x80, 44x80, 27x132
  - G: 7-colour 14-inch, 24x80 or 32x80 (graphics; Wikipedia says 16 colours - UNVERIFIED)
  - L: as D, with selector light pen
  - W: black on white 15-inch, 24x80, 32x80, 44x80, 27x132
- Keyboards: 102-key Enhanced (not G), 104- and 122-key typewriter, APL2 versions on G [I88].
- Note the 44-row format on the 3192, against 43 on the 3278 model 4; the W models are said to
  give "1920, 2560, 3440 or 3564" characters [L192W], and 3440 = 43 x 80. Whether a 3192 really
  shows 44 rows: UNVERIFIED (the 1988 manual says 44).

### 3193 Display Station (1986)
- Announced 16 June 1986: high-resolution portrait monochrome 15-inch display for document
  images (letter or A4) as well as text; images from a 3117/3118 scanner, decompressed in the
  terminal [L193].
- 880 x 1152 dots; 3278 model 2, 3, 4 screens and 80 x 48; up to two logical terminals and
  eight partitions [I88 p3-7].
- Model 1: 122-key typewriter keyboard; model 2: 102-key Enhanced [I88].
- DFT attachment to 3174 (except 81R, 82R) and 3274 [I88].

### 3194 Display Station (1986)
- Announced 16 June 1986: "advanced function" display with a 3.5-inch diskette drive, up to
  four host sessions and two notepads with windows, keystroke record/play [L194].
- 1988 models: C 12-inch colour, 24x80 or 32x80; H 14-inch colour, 24x80, 31x80, 44x80, 27x132;
  D 15-inch mono, same formats as H [I88]. Note 31 rows here, not 32 [I88].
- 1.44 MB diskette, file transfer, can run one session as an ASCII session [I88].
- Keyboards: 102-key Enhanced, 104- and 122-key typewriter [I88].
- That it is DFT: UNVERIFIED (Wikipedia; the 1988 manual lists "3194 Display Station (CUT mode)" among the
  displays the 5209 Link Protocol Converter supports [I88 p8-5], so it has a CUT mode as well).

### 3290 Information Panel
- Flat orange-on-black plasma panel, up to 62 rows x 160 columns (9,920 characters) [I84;
  I88 p3-10].
- Up to four logical terminals at once (four 3278-2 screens, or two 3278-3, two 3278-4, two
  3278-5 [I84] / one 3278-5 [I88] - the two manuals differ) and up to 16 partitions [I88].
- Typewriter or APL keyboard; six sets of Programmed Symbols [I88].
- Attaches to certain 3274 models and to any 3174 except 81R and 82R [I84; I88].
- Year: UNVERIFIED (Wikipedia: announced 8 March 1983).

### 3270 Personal Computer (5271), 1983
- Announced 18 October 1983: an IBM PC (system unit 5271 models 2, 4, 6) that runs up to four
  3270 host sessions, two notepads and one PC DOS session at once, in windows [L270PC].
- Screen: 24 x 80 in host sessions, 25 x 80 in a DOS session, on a 5151 mono or 5272 colour
  monitor [I84 p3-6].
- Keyboard: host keys printed black, PC-only keys printed blue [I84 p3-7].
- Attachment: DFT (one to four sessions, emulating 3178, 3179, 3278 except model 1, or 3279),
  or CUT (one session, as 3178, 3179, 3278-2 or 3279 S2A), by coax to a 3274 Type A port
  [I84 p3-7].
- Models 24 and 26 (October 1984) drive the 3295 plasma monitor (orange on black, up to 9,920
  characters, 960 x 768 dots) [L270PC2].

### 3270 PC/G and 3270 PC/GX
- Graphics versions of the 3270 PC with system unit 5371 [I84 p3-9]:
  - PC/G: 5279 colour display, 14-inch, 720 x 512 dots, text 32 x 80 or 49 x 80, 8 colours
  - PC/GX: 5379 display, 19-inch colour (C01) or mono (M01), 960 x 1000 dots, text 50 x 80,
    16 colours on colour
- Graphics need DFT mode; CUT mode gives one host session [I84 p3-10].

### InfoWindow 3471 and 3472 (1989)
- 3471, announced 20 June 1989: compatible with the 3191 models A and B; green or amber-gold
  14-inch mono, up to 1920 characters [L471].
- 3472, announced 5 September 1989: compatible with the 3192; 14-inch colour, 14-inch green or
  amber-gold, or 15-inch green; formats of 1920, 2560, 3440 and 3564 characters (24x80, 32x80,
  43x80, 27x132) [L472].
- Successors (InfoWindow II 3481/3482, 1992) and the 3476/3477/3486-3488 numbers were seen only
  as titles of announcement letters; what they attach to is UNVERIFIED here.

## Printers

### 3284 and 3286 (1971)
- 3284: printer at 40 characters per second; models 1 and 2 (480 and 1920 character buffer) on
  a 3271/3272, model 3 on a 3275 [I71].
- 3286: printer at 66 characters per second, models 1 and 2 [I71].
- Both count as "Category B" devices when on a 3274 [D79 figure].

### 3287 Printer
- Table-top dot-matrix printer, bidirectional, 132 print positions [I84 p5-8]:
  - Model 1: 80 characters per second; model 2: 120
  - Models 1C and 2C: four colours (red, green, blue, black) in positions 1-120
- Attaches to a 3274 Type A or Type B port, or a 3276 [I84 p5-8].
- In the May 1977 manual [D77]; RetroTerm emulates it as `IBM-3287-1`.

### 3288 Line Printer
- Named as a Category B device on the 3274 [D79]. Speed, year: UNVERIFIED.

### 3289 Line Printer
- Model 1: 155 lines per minute; model 2: 400; 132 positions; 3274 Type A or 3276 [I84 p5-10].
- Listed in the May 1977 manual [D77].

### 3262 and 3268 Printers
- 3262 models 3 and 13: line printer, 650 and 325 lines per minute [I84 p5-5].
- 3268 model 2: dot-matrix, 340 characters per second; 2C prints four colours and graphics
  [I84 p5-6].
- That a 3268-1 was an R-loop printer for the IBM 8100: UNVERIFIED (Wikipedia only).

## 31xx terminals that are NOT 3270

### ASCII terminals (serial line, no coax, no control unit)

- **3101 Display Terminal** - "a compact keyboard display terminal" with an ASCII keyboard
  [M101, dated November 1979]. 24 x 80 plus a separate 25th line for operating mode, error and
  keyboard status [I101]. RS-232C / V.24, 20 mA current loop, or RS-422 depending on model, up
  to 9600 bit/s [I101; L161 says the 3101 tops out at 9.6K bit/s].
- **3161 and 3163 ASCII Display Stations** - announced 18 June 1985; 12-inch, 24 x 80 plus a
  25th indicator row (called the Operator Information Area there); RS-232C up to 19,200 bit/s;
  both emulate the 3101 model 881; the 3163 adds smooth scroll, windows, double-size letters
  [L161].
- **3164 ASCII Color Display Station** - announced 7 February 1986; the 3163's functions in eight
  colours, 14-inch; 24 data lines and a 25th status line; model 11 RS-232C, model 12 RS-232C or
  RS-422A [L164].
- **3162 ASCII Display Station** - announced 2 September 1986; 14-inch green or amber-gold, 25 or
  29 lines by 80 or 132 characters; 3101 and 3161 modes built in, cartridges emulate DEC
  VT220/100/52, Wyse 50 and TeleVideo 925 [L162].
- **3151 ASCII Display Station** - announced 16 June 1987; 14-inch, logic inside the monitor;
  models 110/160 80 columns, 310/360 and 410/460 132 columns; 24/25 lines; RS-232C; cartridges
  for Wyse 50 and DEC emulation [L151].
- An ASCII terminal can reach a 3270 host only through a protocol converter such as the 3708 or
  3710 [L162 mentions 3708/3710 conversion cartridges].

### 5250 terminals (twinax, for System/36, /38, AS/400)

- **3196 Display Station** - announced 16 June 1986 as "a new member of the 5250 Information
  Display System"; 12-inch, 1920 characters [L196].
- **3197 Color Display Station** - C models announced 17 February 1987 as 5250 devices, 24 x 80
  plus an operator status line, twinax [L197]. W models 1988 (title of letter 188-008 seen
  only).
- **3179 model 2, 3180 model 2** - 5250 twinax displays [L197]. Same numbers as the 3270
  models 1, different family.

### Not confirmed
- **3102** - UNVERIFIED. No source in hand says what it is (it may be a printer for the 3101;
  not confirmed).
- **3104** - UNVERIFIED. Wikipedia calls it a low-cost display for the IBM 8100 loop; no IBM
  source in hand.
- **3178, 3179, 3180, 3191, 3192, 3193, 3194** - all 3270 coax devices (see above), even though
  they are numbered 31xx.

---

## Sources

IBM manuals on bitsavers.org (`http://www.bitsavers.org/pdf/ibm/3270/` unless noted):

- **[I71]** GA27-2739-1, *An Introduction to the IBM 3270 Information Display System*, May 1971.
- **[D77]** GA27-2851-0, *3270 Information Display System Description, Configuration and
  Physical Planning*, May 1977.
- **[D79]** GA23-0040-0, *3270 Description and Configuration: 3278 Model 5, 3287, 3289*, May 1979.
- **[I84]** GA27-2739-18, *3270 Information Display System Introduction*, November 1984.
- **[I88]** GA27-2739-22, *3270 Information Display System Introduction*, October 1988.
- **[I101]** GA18-2051-3, *An Introduction to the IBM 3101 Display Terminal*, August 1980
  (bitsavers `pdf/ibm/3101/`, read from the archive.decromancer.ca mirror).
- **[M101]** *IBM 3101 Display Terminal Repair Center Maintenance Information*, November 1979
  (bitsavers `pdf/ibm/3101/`, title and description seen in a search result only).
- **[ZG87]** ZG87-0138, *IBM 3174 Subsystem Control Unit Enhancements and New Models*,
  February 1987 (bitsavers `pdf/ibm/3174/`, title seen only).

IBM announcement letters, copies at `https://sharktastica.co.uk/resources/docs/txt/` (3197 at
`https://sharktastica.co.uk/resources/docs/`):

- **[L178]** 183-034, IBM 3178 Display Station, 8 March 1983.
- **[L270PC]** 183-129, IBM 3270 Personal Computer, 18 October 1983.
- **[L179]** 184-039, IBM 3179 Color Display Station, 20 March 1984.
- **[L270PC2]** 184-136, 3270 PC new system units and 3295 Plasma Monitor, 25 October 1984.
- **[L179G]** 185-076, IBM 3179 Color Graphics Display Station Models G1 and G2, 18 June 1985.
- **[L161]** 185-078, IBM 3161 and 3163 ASCII Display Stations, 18 June 1985.
- **[L164]** 186-026, IBM 3164 ASCII Color Display Station, 7 February 1986.
- **[L196]** 186-111, IBM 3196 Display Station, 16 June 1986.
- **[L191]** 186-117, IBM 3191 Display Station, 16 June 1986.
- **[L193]** 186-118, IBM 3193 Display Station, 16 June 1986.
- **[L194]** 186-119, IBM 3194 Display Station, 16 June 1986.
- **[ZG86]** ZG86-0224, New IBM 3174 Subsystem Control Units, 17 June 1986 (EMEA).
- **[L162]** 186-167, IBM 3162 ASCII Display Station, 2 September 1986.
- **[L192C]** 187-026, IBM 3192 Color Display Station C Models, 17 February 1987.
- **[L192G]** 187-028, IBM 3192 G models, 17 February 1987 (seen through a search summary, not
  read in full).
- **[L197]** 187-029, IBM 3197 Color Display Station C Models, 17 February 1987.
- **[L191DE]** 187-125, IBM 3191 Display Station Models D and E, 16 June 1987.
- **[L151]** 187-132, IBM 3151 ASCII Display Station, 16 June 1987.
- **[L192W]** 188-007, IBM 3192 Display Station W Models, 26 January 1988.
- **[L471]** 189-096, IBM InfoWindow 3471 Display Station, 20 June 1989.
- **[L472]** 189-132, IBM InfoWindow 3472, 5 September 1989.

Used only as pointers (no fact rests on them alone without an UNVERIFIED mark):
`https://en.wikipedia.org/wiki/IBM_3270`, `https://en.wikipedia.org/wiki/IBM_3101`.

RetroTerm source (read only): `src/RetroTerm.Core.Protocols/ConnectionFactory.cs`,
`src/RetroTerm.Ibm3270/Ibm3270Emulator.cs`, `src/RetroTerm.Ibm3270/Tn3270Protocol.cs`,
`src/RetroTerm.Ibm3270/Ibm3270Keyboards.cs`, `src/RetroTerm.Ibm3270/Ibm3287PrinterEmulator.cs`.
The screen sizes there cite RFC 1576 section 4 and x3270 `include/3270ds.h`.
