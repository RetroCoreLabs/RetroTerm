# Vista TN3270 compared with RetroTerm's 3270 terminal

Written 30 November 2026. This is an analysis only: no code was changed, built or tested for it.

**How it was made.** The Vista web site was read on 30 November 2026 (mostly through a tool that
returns a summary of each page, so short quotes may not be word for word; the notes pages were read
as raw text). Every claim about RetroTerm below was then checked by reading the code at RetroTerm
commit `a648bf9` and RetroIO commit `3bf671d`, and every claim about IBM behaviour by reading the
manuals in `docs\spec\IBM3270\IBM-manuals\` (text pulled out of the PDFs with `pdftotext`).
Anything not checked that way says so where it appears.

Code paths: RetroTerm paths are relative to this repository. The 3270 display itself (fields,
orders, query replies, keyboard lock) lives in the separate RetroIO repository, in
`src\RetroIO.Protocols.Tn3270\src\Display3270.cs`; it is called **Display3270** below.
**The emulator** means `src\RetroTerm.Ibm3270\Ibm3270Emulator.cs` in this repository.

**The data stream manual** means GA23-0059-4, *3270 Data Stream Programmer's Reference* (December
1988). **The operator's guide** means GA27-2890-4, *3278 Display Station Operator's Guide*.

## 1. What Vista is

Vista TN3270 is a Windows-only 3270 terminal program, written and sold by one person (Tom Brennan,
a former IBM mainframe systems programmer) since 1998, for $30. It runs 3278 models 2 to 5 and a
screen size the user picks (up to 200 x 200 in the V1.30 test version), with TN3270E, TLS through
OpenSSL, IND$FILE file transfer, a large macro language, an editable keyboard, toolbar and keypad,
and many kinds of copy and paste aimed at TSO, ISPF and JCL users. It has no 3287 printer session
and no graphics (no 3179G, no GDDM). The latest release is V1.29 (January 2025); V1.30 is a test
version dated 22 November 2026.

## 2. Bugs or likely bugs in RetroTerm

Each item: what the evidence is, whether it is verified, where in the code, what the IBM manual
says, and how big a fix is.

### 2.1 Shift+Enter sends ENTER, not NEWLINE

- **Evidence.** The default key map has no key for NEWLINE at all. Key lookup falls back from
  Shift+key to the plain key when Shift+key has no entry of its own, so Shift+Enter becomes ENTER
  and sends the screen to the host. Vista (note 17, note 42) and many other 3270 programs use
  Shift+Enter for NEWLINE; a user who expects that sends an unfinished screen.
- **Verified** by reading the code, not by pressing the key:
  - `src\RetroTerm.Core\Configuration\Ibm3270KeyMaps.cs` line 875: `Add(b, "Enter", ..., "ENTER")`,
    and no NEWLINE entry anywhere in `BuildRetroTermDefault` (lines 841 to 892);
  - same file, lines 467 to 477 (`Resolve`): with no Shift entry, `chord.WithoutShift()` is
    looked up; line 598 states the same rule in words (`ShiftRule`);
  - the other built-in map ("x3270 / wc3270 style") has NEWLINE on Ctrl+J only (line 941).
- **IBM manual.** The 3278 has its own NEWLINE key; no IBM manual says which PC key should give it.
  So this is a usability choice, not a breach of a manual. It is a "likely bug" because the
  fallback turns a common habit into an accidental send.
- **Fix size.** One line in the default map, plus a key map test. Small. Whether to do it is a
  question for Ronny (section 7), because the default map is his choice of 22 and 29 November 2026.

### 2.2 ERASE INPUT and CURSOR SELECT have no PC key

- **Evidence and verified by reading.** Neither built-in map binds ERASEINPUT or CURSORSELECT
  (`Ibm3270KeyMaps.cs`, lines 841 to 952). They are reachable:
  - ERASE INPUT: the special keys bar (the emulator, line 1127, `keys[32]`) and the on-screen
    keyboards (`src\RetroTerm.Ibm3270\Ibm3270Keyboards.cs` lines 142 and 521);
  - CURSOR SELECT: the on-screen 3278 keyboard (`Ibm3270Keyboards.cs` line 140) and SENDKEY
    from a script or MCP. It is not on the special keys bar.
  A user can bind either one in their own key map.
- **IBM manual.** No manual decides PC keys. Vista has no default PC key for Erase Input either.
- **Fix size.** Small (two map entries), but which PC keys to use is Ronny's choice. Not a defect.

### 2.3 Highlight value X'F8' (intensify) is not handled

- **Evidence.** The research notes claimed GA23-0059-4 lists X'F8' as a highlight value and the
  emulator does not draw it.
- **Verified, and the claim is only half right.** The data stream manual lists X'F8' in one place
  and leaves it out in another:
  - p. 4-18, the attribute itself: *"Following are valid settings for the highlighting value
    byte: X'00' Default, X'F0' Normal\*, X'F1' Blink, X'F2' Reverse video, X'F4' Underscore. All
    others reserved."*
  - p. 6-56, Query Reply (Highlight): *"The attribute values listed in the query reply are
    accepted by the device. The following attribute values are the only valid values: X'00'
    Default, X'F0' Normal Highlight, X'F1' Blink, X'F2' Reverse Video, X'F4' Underscore, X'F8'
    Intensify."*
  So X'F8' is a value a display MAY offer in its query reply; a host should send only what the
  reply offered.
- **What RetroTerm does.**
  - Display3270 line 5258 to 5260: the Highlight query reply offers five pairs, X'00', X'F0',
    X'F1', X'F2', X'F4'. X'F8' is not offered, so a host following the manual will not send it.
  - Display3270 stores whatever highlight byte arrives, without a check: SFE and MF at line 5461,
    SA at line 5550. The emulator (lines 2817 to 2835) draws F1 blink, F2 reverse, F4 underscore,
    and anything else as normal. So X'F8' from a host shows as normal text.
- **Conclusion.** Not a bug: RetroTerm does not claim intensify and does not get asked for it.
  There is one small loose end: a reserved highlight value is stored silently, while a reserved
  character set value is rejected with a protocol error (Display3270 lines 5515 to 5535). Whether
  a reserved highlight value should also be rejected is not settled by the manual pages read here;
  see section 7.
- **Fix size.** None needed. Offering X'F8' would be a feature: small in Display3270, plus a
  rendering choice for "intensify" on a colour screen.

### 2.4 Vista's own fixed data stream defects, checked one by one against RetroTerm

Vista's change lists (V1.23 and V1.27) name seven data stream faults it had and fixed. For each:
does RetroTerm have the same fault?

| Vista fault (change number) | RetroTerm | Where | IBM manual |
|---|---|---|---|
| **EAU at the end of the buffer with no SBA before it** (P0846, VM/370 logon screen on Hercules): Vista read the next bytes, `FF EF`, as an address | **Not the same fault, verified by reading.** `FF EF` is telnet IAC EOR, the end of the record. RetroTerm cuts records at IAC EOR before the display sees them (`src\RetroTerm.Ibm3270\Tn3270Protocol.cs` lines 325 and 616 to 618), so those bytes can never be read as an address. An order that needs an address and finds the record ending is refused with a protocol error ("Buffer address cut short by the end of the record", Display3270 `ReadAddress`, lines 5376 to 5383). **Cannot be told without a test** whether the VM/370 logon screen then looks right: the write stops at that point. No VM/370 recording exists in either repository. Vista's wording is also unclear: "EAU" may mean the Erase Unprotected to Address order (X'12'), which takes an address, rather than the Erase All Unprotected command (X'6F'), which does not | Tn3270Protocol.cs 616; Display3270 3753 to 3758, 5376 to 5404 | p. 4-3, as the code cites it: a bad address stops the write with a negative response |
| **An invalid address in EAU loops for ever** (P0624) | **Does it right, verified by reading.** An address with the reserved flag bits B'10', or past the end of the screen, is refused and the write stops (`ReadAddress` lines 5391 to 5401). The Erase Unprotected to Address and Repeat to Address loops step with wrap-around until they reach the stop address, which is always inside the screen, so they end after at most one full screen | Display3270 3719 to 3781, 5376 to 5404 | p. 4-3, p. 4-4 |
| **Reply mode not reset to zero on a reset from the host** (P0861) | **Does it right, verified by reading.** Erase/Write and Erase/Write Alternate with the WCC reset bit put the reply mode back to Field (Display3270 lines 3598 to 3602). The Clear key does it too (lines 2937 to 2953, through `ResetToImplicit`, line 5976 to 5979), and so does a new BIND (lines 593, 602). UNBIND and the switch to NVT mode keep the reply mode on purpose (lines 643, 900; the code cites Table C-1 note 13) | Display3270 3598, 2946, 5962 | p. 3-6 step 6a: *"If bit 1 of the WCC is set to B'1': a. Resets the inbound reply mode to Field."* p. 7-15, Clear: *"The reply mode will be set to the default (field reply mode)."* |
| **Read Modified All did not return the AID correctly** (P0631, screen locked with CA-Supersession) | **Does it right as far as reading can tell.** Read Modified All sends the last AID, the cursor address and every modified field, even after a short-read key such as PA1 or Clear: the short-read cut-off is skipped when `all` is true (Display3270 line 5636). Vista does not say what exactly was wrong, so a matching fault cannot be ruled out without a CA-Supersession trace | Display3270 1909 to 1911, 5617 to 5660 | p. 3-13: Read Modified All *"will always cause both the addresses and the data from all modified fields to be sent ... independent of the AID code. This includes those AID codes that would normally result in a short read"* |
| **Code page missing from the Character Sets query reply** (P0632) | **Does it right, verified by reading.** The base set's entry carries the character set and code page numbers of the session's code page (`AppendUInt16(_codePage.CharacterSet)`, `AppendUInt16(_codePage.Number)`), and the Graphic Escape set carries code page 310 | Display3270 5194 to 5226 | p. 6-21 to 6-28 (the GF flag means the CGCSGID fields are present) |
| **Attention did not unlock the keyboard** (P0621) | **Different from Vista, and Vista's fix goes against IBM.** RetroTerm's Attn leaves the keyboard lock exactly as it was: plain TN3270 sends a PA1 short read and a telnet BREAK; TN3270E sends telnet IP (only when an SNA session is bound, otherwise Minus Function). Neither unlocks. **One possible fault, not verified by a test:** the operator's guide says ATTN *disables* the keyboard with the clock symbol until the program answers; RetroTerm does not set that lock after Attn on an unlocked keyboard | the emulator 1186 to 1210; Display3270 2740 to 2751 | GA27-2890-4 p. 3-32: *"While your display station is signaling the program, the Time message comes on in the Operator Information Area, disabling your keyboard. Most programs, when responding to this key, turn off the Time message. However, this is up to the program."* So the host unlocks, not the Attn key |
| **Read Buffer wrongly unlocked the keyboard** (P0659) | **Does it right, verified by reading.** The Read Buffer command only builds and sends the reply; it does not touch the lock or acknowledge an inbound operation | Display3270 1883 to 1885, 5686 to 5720 | p. 3-11 (Read Buffer says nothing about the keyboard); the keyboard is restored by a write with the WCC keyboard-restore bit or by EAU (p. 3-20, p. 3-23) |

**Fix size for the Attn lock question:** small in Display3270 (set the wait lock when Attn is sent,
as an AID key does), plus a test. Whether to do it depends on how hosts answer a telnet IP or BREAK
in practice (TSO, CICS, VM on Hercules); see section 7.

### 2.5 Keys typed while the keyboard is locked are thrown away

- **Verified by reading.** Display3270 `Type` (lines 2054 to 2060) refuses a key while the
  keyboard is locked, with the comment *"A real 3278 has no type-ahead; keys pressed while locked
  are refused (KEYBOARD.md section 5; decided 22 November 2026)."* An AID key is refused the same
  way (`Attention`, lines 2903 to 2908). The only queue is the one the manual asks for while a
  trigger field is being checked (lines 2919 to 2926, 3145 to 3155).
- **IBM manual.** Matches the 3278: a locked keyboard does not take keys. Vista instead keeps a
  type-ahead buffer and has an "Immediate" flag per key so Attn and PA keys skip it (help
  keyedit.htm).
- **Conclusion.** Not a bug; a deliberate choice already made. Whether to add a type-ahead option
  is in section 3.

### 2.6 No keepalive on the TN3270 connection

- **Verified by reading.** No TCP keepalive option and no telnet NOP timer anywhere in RetroTerm
  or RetroIO's 3270 code. The only keepalive in RetroTerm is the WebSocket gateway's
  (`src\RetroTerm.Core.Protocols.WebSocket\Gateway\GatewayListener.cs` line 477). The 3270
  socket is made by `src\RetroTerm.Core.Protocols\TcpConnector.cs`, which sets no socket options.
- **Effect.** Vista note 47 describes the case: a session idle behind a router or firewall that
  drops idle connections looks connected, and the break shows only on the next Enter. Not tested
  in RetroTerm.
- **IBM manual.** Not covered by any 3270 manual. RFC 854 defines the telnet NOP command.
- **Fix size.** Small to medium: a timer that sends IAC NOP, a setting per connection in Manage
  Connections and on CONNECT/CONNSAVE, and tests.
- **Done, 30 November 2026.** `src\RetroTerm.Core.Protocols\TelnetKeepalive.cs` sends IAC NOP
  every N seconds on Telnet and TN3270 connections (`keepalive` on CONNECT, CONNSAVE and
  terminal_open, and a box on the Protocol tab of Manage Connections; 10 to 3600 seconds, or 0
  for off).
- **Default 240 seconds, 30 November 2026 (Ronny).** It was first built off by default; Ronny
  decided it is on at 240 seconds, as in Vista, for new connections and for saved ones that
  never stored a keepalive (`TelnetKeepalive.DefaultSeconds`). Off is stored as 0, so it stays
  off after a save and a load.

### 2.7 No TLS

- **Verified by reading.** No `SslStream` and no TLS code in `src` outside tests, and none in
  RetroIO's 3270 package. Real mainframes often accept TN3270 only over TLS (port 992 is the usual
  one). Vista has TLS 1.0 to 1.3 through OpenSSL.
- **Fix size.** Medium: .NET's `SslStream` does the work, but certificate checking, the
  "accept this certificate" choice, the settings and tests make it more than a wrapper. Hercules
  and TK5 need none of it, so it matters only for real hosts.

### 2.8 No print screen

- **Verified by reading.** No print-the-screen action for a 3270 tab: no menu item (the menus in
  `src\RetroTerm.Desktop\MainWindow.axaml` lines 15 to 164 have none), no 3270 key, no command.
  "PrintScreen" appears only as a PC key name (`Ibm3270KeyMaps.cs` line 337). The TDV side has its
  own print key (`TerminalEmulatorBase.cs` line 3450), which is not the 3270 path.
- RetroTerm already turns 3287 printer output into text, PDF or a system printer
  (`src\RetroTerm.Ibm3270\Printer3287.cs`), so the output side exists.
- Also not handled, verified: the Start Print bit in a display's WCC (host-asked print of the
  screen). Only the 3287 printer acts on it (`Printer3287.cs` line 529); the display ignores it.
  Vista added this in 2017 (C0948). The data stream manual's text on that bit for a display
  was not read for this document.
- **Built, 30 November 2026.** GA23-0059-4 p. 3-3 (Table 3-2, bit 4): *"Start-printer bit. When set to 1,
  initiates a local-copy operation of the display surface at the completion of the write operation. When no
  printer is available, a negative response (0801) is returned."* Page 8-3: the copy is *"a replica of the
  screen"*, *"Display lines containing all nulls are suppressed"*, and *"If the write-type command includes
  data, the screen will be updated prior to print execution."* The display now prints its screen after such a
  write, to a PDF in the connection's printer folder; PRINTSCREEN and the View menu print it on demand. A
  partitioned screen (p. 8-6, 8-7) is not built and is said as an error (PLAN.md).
- **Fix size.** Medium: a print action and settings, using the existing PDF path.

### 2.9 Screen save as text exists; as HTML it does not

- **Corrected.** The research notes said "no text screen save". That is wrong: the SNAPSHOT
  command writes the screen as plain text to a file (`src\RetroTerm.Core\Commands\Builtin\TerminalControlCommands.cs`
  lines 325 to 350), and SCREENSHOT saves a PNG (`ScreenshotCommand.cs` line 80). Both are
  script and MCP commands only; there is no menu item for either.
- **HTML save: verified missing.** Nothing writes a screen as HTML. Vista V1.29 has it, and V1.30
  keeps underline and reverse video in it (P1010).
- **Fix size.** Small for a menu item over SNAPSHOT; small to medium for HTML with colours,
  underline and reverse.

### 2.10 The program's command line is ignored

- **Verified by reading.** `src\RetroTerm.Desktop\Program.cs` line 33 hands `args` to Avalonia
  and nothing else; no `desktop.Args` or `GetCommandLineArgs` anywhere in `src\RetroTerm.Desktop`.
  So a shortcut or a `tn3270://` link cannot open a session. Vista takes host, port, LU name,
  model, TLS level, a macro and more on its command line.
- **Fix size.** Small to medium: open a saved connection by name, or host and port, at start.

## 3. Things Vista does that RetroTerm should consider

| What | Why it helps | Rough size | Recommendation |
|---|---|---|---|
| **Shift+Enter = NEWLINE** in the default map | Stops an accidental send for users with that habit (2.1) | Small | **Adopt**, if Ronny agrees (section 7) |
| **Keepalive per connection** (Vista: telnet NOP every N seconds, default 240 in V1.30) | Idle sessions behind firewalls stay up, and a dead line is found early | Small to medium | **Adopt** |
| **TLS** | Needed to reach most real z/OS hosts | Medium | **Adopt** when a real host is in scope; Hercules does not need it |
| **Print screen** with a date and time header and per-model page layout | The most used print feature in Vista; RetroTerm has the PDF path already | Medium | **Adopt** |
| **Save screen as HTML** (keeping colour, underline, reverse) and a menu item for the text save | Pasting host output into documents and mails | Small to medium | **Adopt** |
| **Start-up command line** (saved connection name, or host and port; a `tn3270://` link) | Desktop shortcuts and links open a session directly | Small to medium | **Adopt** |
| **Host data set and member lists in IBM Host Files** (Vista runs LISTCAT and LISTDS and shows a pick list) | No more typing data set names by hand | Medium | **Maybe**: useful, but it drives TSO screens, which is fragile |
| **Several files in one IND$FILE transfer** (wildcards, PDS members) | Moving a library at once | Medium | **Maybe** |
| **CMS (VM) IND$FILE** | VM/370 on Hercules is a common hobby host | Medium | **Maybe**: only if VM hosts are in scope (`docs\spec\IBM3270\IND-FILE-TRANSFER.md` section 2.2 already describes it) |
| **Screen undo** (back to what the host last sent) | Saves retyping a spoiled panel | Small | **Maybe**: Reset plus Erase Input already covers much of it |
| **Look back at earlier host screens** (Vista PrevScreen/NextScreen, 20 screens) | See a message that was overwritten | Small to medium | **Maybe**: RECORDSTART already records a film of screens |
| **Smart right-click select for JCL** (Vista SelectJCL: data set name, the part inside brackets, the value after `=`) | Fast copying for TSO and JCL users | Medium | **Maybe** |
| **Read text at a row and column in scripts** (Vista `Screen(row,col,len)`, `OnScreen`) | Scripts that check one spot instead of the whole screen | Small | **Adopt** |
| **ISPF-aware column in the status** (shows the data set column, not the screen column, in ISPF Edit) | Handy when editing fixed-column data | Small to medium | **Maybe** |
| **Type-ahead option** with "immediate" keys (Attn, PA) that skip it | Fast typists do not lose keys | Medium | **Maybe, off by default**: the 3278 has none, and that choice was made on 22 November 2026 |
| **Turn blinking off** (Vista's default is "normal text") | Some people find blinking hard to read | Small | **Maybe** |
| **Mouse wheel = PF7/PF8** | Scrolling ISPF and browse with the wheel | Small | **Maybe**: whether RetroTerm already does something with the wheel on a 3270 tab was not checked |
| **Double-click moves the cursor and presses Enter** | Picking ISPF menu items with the mouse | Small | **Maybe**: risk of accidental sends |
| **Keepalive time and other values in the status line** | Little value in RetroTerm's real-3278 status line | - | **No** |

## 4. Where RetroTerm is already ahead

- **3287 printer sessions over TN3270E**, both SCS (LU1) and 3270 (LU3), with text and PDF output
  and ASSOCIATE (`src\RetroTerm.Ibm3270\Printer3287.cs`). Vista has no printer session at all
  (note 24).
- **Hercules line printer** (1403/3211 over a socket device), see `docs\spec\IBM3270\LINE-PRINTER.md`.
- **Programmed symbols** (Load PS) and **APL and Graphic Escape** through code page 310 with
  IBM's own dots. Vista has the Graphic Escape set only.
- **Partitions** (explicit partitions, scrolling, Jump) and field validation (mandatory fill,
  mandatory entry, trigger), which Vista lists as not supported (help support_restrictions.htm).
- **Cross-platform**: Vista is Windows only.
- **Scripting from outside** through the MCP server and the script DSL with WAITSCREEN, FIELDS,
  HOSTSEND and HOSTRECEIVE; Vista has a local macro language and a DOS command.
- **A protocol trace that decodes** the 3270 and SCS data streams (`Ibm3270TraceDecoder.cs`,
  `ScsTraceDecoder.cs`); Vista's trace is raw TCP/IP only (support.html).
- **Combined modifier keys** (Ctrl+Shift+key); Vista allows one modifier at a time (note 2).
- **Several ports and LU names on one host** with no "alias" trick: each saved connection carries
  its own host, port and LU name.
- **Every data stream rule is written with a manual page next to it** in Display3270, and Vista's
  seven fixed data stream faults were checked above: four are handled as the manual says, one
  (Attn) differs from Vista in IBM's favour, and two need a host test to be sure (section 2.4).
- **IND$FILE replaces a local file only when the host says the transfer is complete**
  (`docs\MCP-AND-SCRIPTING.md`, HOSTRECEIVE).

## 5. Things that are only different and need no action

- **One window per session** (Vista, up to 36) against **tabs with pop-out windows** (RetroTerm).
- **Status line**: Vista's is a template the user fills with variables (time, host, transaction
  time); RetroTerm draws IBM's own line 25 operator information area.
- **Default keys**: Vista uses Left Ctrl = Reset, Right Ctrl = Enter, Esc = Attn, Pause = Clear,
  End = Erase EOF; RetroTerm uses Alt+letter as x3270 does. Both are choices.
- **Insert key**: Vista by default does not switch insert off on a second press (as a real 3270);
  RetroTerm's INSERT switches it on and off. Not compared further.
- **Configuration**: Vista saves every change at once into `.ses`, `.key` and `vista.ini` files;
  RetroTerm uses Preferences and saved connections, settable from scripts and MCP.
- **Intensified fields**: RetroTerm shows them as a colour from the scheme (the emulator,
  lines 2796 to 2803); Vista's handling is not stated.
- **Bitmap fonts with a grey border** in Vista against RetroTerm's zoom and its own IBM firmware
  fonts.
- **Code page default**: Vista defaults to 1047, RetroTerm takes a code page per connection.
- **Licensing**: Vista is paid; nothing to compare.

## 6. Vista features judged not worth copying

- **Host-run PC macros (VSTEXEC).** A TSO command lets the host send macro statements that Vista
  runs on the PC, and the macro language can start programs (`WinExec`, `ShellExecute`) and read
  and write PC files. Any program on the host, or anyone who can write to the session, could run
  things on the user's PC. The Vista pages read say nothing about a safety check. **No.**
- **Hot spots done by a macro that opens whatever URL is under the mouse** (`hotspot.mac`). Same
  risk, smaller; if wanted, a plain "open link" on click with a confirmation is safer. **No** in
  Vista's form.
- **Nine copy buffers that cycle on repeated Paste.** Easy to paste the wrong thing; the system
  clipboard plus a clipboard manager does this better. **No.**
- **PasteByTyping and the long list of paste kinds** (Overlay, Window, Flow, Repeat, Continue,
  JCL). RetroTerm's field-aware paste already covers the common case; each extra kind is a mode
  users must learn. **No**, apart from a possible JCL-aware select (section 3, "maybe").
- **Recording macros from keystrokes.** Recorded keystrokes replay blindly; RetroTerm's scripts
  wait on named screens and text, which is sturdier. **No.**
- **Per-session window border and icon colours, cursor crosshairs and a "locator" cursor that
  explodes.** Cosmetic; the colour scheme per connection already tells systems apart. **No.**
- **Settings saved automatically with "the last window to save wins".** Vista's own notes (20, 23)
  admit this loses settings. **No.**
- **Old SSL and TLS 1.0/1.1 support.** If TLS is added, offer only versions .NET still supports
  safely. **No** to the old ones.

## 7. Ronny's answers (30 November 2026)

1. **Shift+Enter presses NEWLINE** in the RetroTerm default key map. Built: x3270's own base
   keymap has the same key (`x3270/fb-x3270`, `x3270.keymap.base.3270`: "Shift<Key>Return:
   Newline()"). No binding was lost: Shift+Enter had no entry and fell back to Enter.
2. **ERASE INPUT and CURSOR SELECT get the keys x3270/wc3270 use by default.** Checked in the x3270
   source (`x3270/fb-x3270` and `Common/fb-c3270`, commit c8c5e07): x3270, wc3270 and c3270 give
   neither a key in their default keymaps (only keyboard-specific maps do, such as Sun's F26 for
   Erase Input). So the default map gives them none; they stay on the special keys bar, the
   on-screen keyboards and SENDKEY.
3. **Attn on an unlocked keyboard locks it with the clock until the host answers**, as the
   operator's guide says (p. 3-32); Reset unlocks as usual where the manual allows it. The lock
   lives in RetroIO's Display3270, so this is a RetroIO item in `docs\PLAN.md`.
4. **A reserved highlight value is refused with a protocol error**, as a reserved character set
   value already is. Both checks live in RetroIO's Display3270, so this is a RetroIO item in
   `docs\PLAN.md`.
5. **TLS** is being built separately.
6. **Keys typed while the keyboard is locked** stay thrown away by default, like a real 3278. A
   per-connection option, off by default, keeps them and types them in order when the keyboard
   unlocks. Built: "Keep keys typed while the keyboard is locked" on the Protocol tab, and
   `keep_locked_keys` on CONNECT, CONNSAVE and terminal_open.
7. **VM/370 as a test host**, in a container like the TK5 one, never Ronny's machines. In
   `docs\PLAN.md`, with the VM/370 logon screen test (section 2.4) and CMS file transfer.

Keepalive, print screen and the HTML screen save are also in `docs\PLAN.md`.

## 8. Sources

Vista pages used (all on `https://www.tombrennansoftware.com/`, read 30 November 2026):

- https://www.tombrennansoftware.com/index.html
- https://www.tombrennansoftware.com/features.html
- https://www.tombrennansoftware.com/reqs.html
- https://www.tombrennansoftware.com/download.html
- https://www.tombrennansoftware.com/download_prev.html
- https://www.tombrennansoftware.com/test_versions.html
- https://www.tombrennansoftware.com/order.html
- https://www.tombrennansoftware.com/support.html
- https://www.tombrennansoftware.com/about.html
- https://www.tombrennansoftware.com/other.html
- https://www.tombrennansoftware.com/connect.html
- https://www.tombrennansoftware.com/large_screens.html
- https://www.tombrennansoftware.com/select.html
- https://www.tombrennansoftware.com/multiple.html
- https://www.tombrennansoftware.com/paste.html
- https://www.tombrennansoftware.com/edit.html
- https://www.tombrennansoftware.com/find.html
- https://www.tombrennansoftware.com/keyedit.html
- https://www.tombrennansoftware.com/tooledit.html
- https://www.tombrennansoftware.com/padedit.html
- https://www.tombrennansoftware.com/icon.html
- https://www.tombrennansoftware.com/ge.html
- https://www.tombrennansoftware.com/transfer.html
- https://www.tombrennansoftware.com/opgen.html
- https://www.tombrennansoftware.com/opdisp.html
- https://www.tombrennansoftware.com/opcurs.html
- https://www.tombrennansoftware.com/opfont.html
- https://www.tombrennansoftware.com/opcolor.html
- https://www.tombrennansoftware.com/opedit.html
- https://www.tombrennansoftware.com/opprint.html
- https://www.tombrennansoftware.com/opmisc.html
- https://www.tombrennansoftware.com/changes.html?version=123
- https://www.tombrennansoftware.com/changes.html?version=124
- https://www.tombrennansoftware.com/changes.html?version=127
- https://www.tombrennansoftware.com/changes.html?version=128
- https://www.tombrennansoftware.com/changes.html?version=129
- https://www.tombrennansoftware.com/changes.php?version=130
- https://www.tombrennansoftware.com/help/v130/main_contents.htm
- https://www.tombrennansoftware.com/help/v130/main_overview.htm
- https://www.tombrennansoftware.com/help/v130/main_features.htm
- https://www.tombrennansoftware.com/help/v130/main_terminal_models.htm
- https://www.tombrennansoftware.com/help/v130/main_status_bar.htm
- https://www.tombrennansoftware.com/help/v130/main_command_line_options.htm
- https://www.tombrennansoftware.com/help/v130/support_restrictions.htm
- https://www.tombrennansoftware.com/help/v130/encryption.htm
- https://www.tombrennansoftware.com/help/v130/function_contents.htm
- https://www.tombrennansoftware.com/help/v130/options_contents.htm
- https://www.tombrennansoftware.com/help/v130/options_display.htm
- https://www.tombrennansoftware.com/help/v130/options_cursor.htm
- https://www.tombrennansoftware.com/help/v130/options_font.htm
- https://www.tombrennansoftware.com/help/v130/options_colors.htm
- https://www.tombrennansoftware.com/help/v130/options_misc.htm
- https://www.tombrennansoftware.com/help/v130/options_general.htm
- https://www.tombrennansoftware.com/help/v130/options_copy_paste.htm
- https://www.tombrennansoftware.com/help/v130/keyedit.htm
- https://www.tombrennansoftware.com/help/v130/key_defaults.htm
- https://www.tombrennansoftware.com/help/v130/tooledit.htm
- https://www.tombrennansoftware.com/help/v130/padedit.htm
- https://www.tombrennansoftware.com/help/v130/transfer_file.htm
- https://www.tombrennansoftware.com/help/v130/transfer_multiple_files.htm
- https://www.tombrennansoftware.com/help/v130/macro_contents.htm
- https://www.tombrennansoftware.com/help/v130/macro_variables_contents.htm
- https://www.tombrennansoftware.com/help/v130/control_contents.htm
- https://www.tombrennansoftware.com/help/v130/control_user_exits.htm
- https://www.tombrennansoftware.com/help/v130/control_vistamac.htm
- https://www.tombrennansoftware.com/help/v130/notes_tn3270.htm
- https://www.tombrennansoftware.com/help/v130/function_showattributes.htm
- https://www.tombrennansoftware.com/help/v130/function_hotspots.htm
- https://www.tombrennansoftware.com/help/v130/display_contents.php
- https://www.tombrennansoftware.com/help/v130/display_index.php
- https://www.tombrennansoftware.com/notes/index.html
- Notes 1 to 48 under https://www.tombrennansoftware.com/notes/ (for example
  https://www.tombrennansoftware.com/notes/note17.html, note24.html, note42.html and
  https://www.tombrennansoftware.com/notes/note47.php); note numbers are given where each is used.

IBM manuals used, all in `docs\spec\IBM3270\IBM-manuals\`:

- GA23-0059-4, *3270 Data Stream Programmer's Reference*: p. 3-6, 3-11, 3-13, 3-20, 3-23, 4-3,
  4-4, 4-18, 6-21 to 6-28, 6-56, 7-15.
- GA27-2890-4, *3278 Display Station Operator's Guide*: p. 3-32.
