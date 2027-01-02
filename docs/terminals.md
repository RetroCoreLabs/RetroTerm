# The terminals

Which terminals RetroTerm can be, what each one does and what it does not. [Back to the front page](https://github.com/RetroCoreLabs/RetroTerm#readme)

Selectable today, in Connection → Manage Connections → Terminal: **VT52, VT100, VT102, VT220,
VT240, VT320, VT340, VT420, xterm, xterm-256color, TDV1200, TDV2215, TDV2200, TEK4014**.

The table is the planned set against what actually exists, ordered by
dependency, not preference, so each one reuses what the ones above it forced into place.

| # | Terminal | State |
|---|---|---|
| 1 | ANSI / ECMA-48 | Core is solid - against an outside set of conformance tests the disagreements went from 97 to 8, of which 7 are deliberate representation differences. No selectable profile entry yet. |
| 2 | DEC VT100 | **Shipped** |
| 3 | DEC VT220 | **Shipped** - identifies as VT200-family and its DA reply names the four extensions it really has: 132 columns, selective erase, downloadable character sets, and user-defined keys. The printer port and the national replacement sets are absent, so it does not claim them. |
| 4 | xterm / xterm-256color | **Shipped** - selectable as `XTERM` and `XTERM-256COLOR`. OSC colour queries, bracketed paste, focus reporting, mouse tracking (9/1000/1002/1003) with the SGR encoding, host-commanded resize. It identifies as VT100-class rather than claiming the VT420 features it does not have. |
| 5 | Tandberg TDV2200/9 (text) | **Shipped** |
| 6 | TDV2200 graphics (Norsk Data) | **Working end to end** - `ESC "` ground mode, graphics planes, detection reply, Tektronix vector drawing. Six `ESC "` modes are implemented (6, 8, 9, 10, 17, 24); the rest are counted rather than guessed at, because the spec names them without their parameter meanings. |
| 7 | Tektronix 4010/4014 | **Shipped** - selectable as `TEK4014` at the real 74×35 geometry. Storage-tube behaviour, `ESC FF` erase, `ESC ENQ` five-byte report, `ESC SUB` crosshair. Character sizes and the alternate-column text wrap are not implemented. |
| 8 | Tandberg TDV2215 | **Shipped** |
| 9 | Tandberg TDV1200 | **Shipped** - the C0 control codes a TDV moves its cursor with now work outside 2115 mode too, per the 2215 manual section 8.4. |
| 10 | DEC VT240/VT241 | **Shipped** - selectable as `VT240`: a VT220 with ReGIS. Pair it with a single-phosphor theme and the drawing collapses to the phosphor with the text, as a one-gun screen had to. Sixel is not claimed - no source here confirms a VT240 had it. |
| 11 | DEC VT320 | **Shipped** - selectable as `VT320`. Answers as service class 63, the VT300 family, from DEC's own table in the VT330/VT340 Programmer Reference. It claims 132 columns, selective erase, the downloadable character set and user-defined keys, and each of those four is tested. The printer port and national replacement sets are not built, so they are not claimed; ReGIS and Sixel are what separate the VT330/VT340 from this machine. Page memory included. |
| 12 | DEC VT340 | **Sixel and ReGIS shipped** - selectable as `VT340`. Sixel images land at the cursor; ReGIS draws vectors, circles and colour on a plane of its own. The ReGIS commands that draw are implemented and the rest are counted, readable through the emulator. |
| 13 | DEC VT420 | **Margins shipped** - selectable as `VT420`. DECLRMM and DECSLRM confine printing, wrapping AND editing to a column range: insert/delete character stop at the margins, and insert/delete line move only the columns inside the region. `CSI s` correctly stays SCOSC when the mode is off. The whole rectangle family is in: DECFRA, DECERA, DECSERA, DECCRA, DECCARA, DECRARA and DECSACE - whose default extent is a STREAM, not a rectangle. |
| 14 | DEC VT52 / VT102 | **Both shipped.** `VT52`: single-letter escapes, `ESC Y` direct addressing through the parser's raw-byte path, `ESC / Z` identification - and a VT-family terminal can drop into it with DECANM. `VT102`: answers `CSI ? 6 c`, so a host knows it may use the editing sequences instead of redrawing whole lines. |
| 15 | IBM 3270 | **Built** - a connection with the `TN3270` protocol gets an IBM 3278 terminal (models 2 to 5), with fields, PF/PA keys, EBCDIC code pages, IND$FILE transfers, copy and cut that blank only input fields, editable key maps and recording what you type as a script, from the IBM manuals now kept in `docs/spec/IBM3270/`. Tested against MVS 3.8J (TK5) on Hercules. Start with [the 3270 introduction](IBM3270-INTRODUCTION.md). |

## About the TDV and VT terminals

If none of the names above mean anything, this is what they are.

A **terminal** is a screen and a keyboard with no computer of its own: it sends each keystroke
down a line to a machine somewhere else, and draws whatever comes back. From the 1970s to the
early 1990s that was how almost everyone used a computer, and every manufacturer's terminal had
its own set of control codes - the escape sequences that move the cursor, clear a field, ring
the bell, switch character set.

**Tandberg Data**, in Norway, made the **TDV** series for **Norsk Data**, whose ND-100 and
ND-500 minicomputers ran universities, hospitals, banks and defence across Scandinavia. The
TDV2200 is the one SINTRAN III - Norsk Data's operating system - was written for: protected
fields, a 120-key keyboard with national layouts, message LEDs, and a graphics mode. A real ND
machine still expects one on the other end of the line, which is why this project exists.

**DEC's VT100** (1978) became the standard everyone else imitated; the VT220, VT320, VT420 and
the graphics VT240 and VT340 followed, and **xterm** is the modern program that still speaks
their language. The **Tektronix 4014** was a storage-tube graphics terminal: it drew vectors
onto a phosphor that held the image until erased.

For the TDV, the manuals are in `docs/spec/` and the modes, queries and reports are written up, with
the manual page for each, in
[`docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md`](TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md).
