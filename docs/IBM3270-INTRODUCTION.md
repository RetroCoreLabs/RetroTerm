# The IBM 3270 terminal - an introduction for people who have never used one

This page is for you if you want to use RetroTerm to log in to an IBM mainframe (for example
MVS 3.8J on the Hercules emulator, the "TK5" system) and the words *3270*, *field*, *PF key*,
*EBCDIC* or *LU* mean nothing to you yet. It explains what is different about this terminal,
which keys do what in RetroTerm, and walks you through a first login.

The details behind every statement here are in the spec files in `docs\spec\IBM3270\`
(`3270-DATA-STREAM.md`, `KEYBOARD.md`, `EBCDIC.md`, `TN3270-NEGOTIATION.md`,
`IND-FILE-TRANSFER.md`), with the IBM manual page for each.

---

## 1. A terminal that sends a whole screen at once

The terminals most people know (a VT100, an xterm, a TDV) send every key to the computer the moment
you press it, and the computer decides what to show.

A 3270 works the other way round. The mainframe sends a complete **form**: some text you can read,
and some boxes you can type into. You fill in the boxes on your own terminal. **Nothing goes to the
mainframe while you type.** Only when you press an **attention key** (Enter, a PF key, Clear, a PA
key) does the terminal send the boxes you changed, in one go, and wait for the answer.

That is why it is called a *block-mode* terminal, and it is the reason for most of what follows:

- Typing is local. Backspace, Insert, Delete and the arrow keys only change your screen.
- The mainframe sees nothing until you press Enter (or another attention key).
- After you press it, the keyboard is **locked** until the mainframe answers.

## 2. Fields: the boxes on the form

The screen is divided into **fields**. Each field starts with an invisible marker (it takes up one
character position, shown as a blank) that says what kind of field it is:

- **Protected** fields are text you can read but not change: titles, labels, messages. If you try
  to type into one, the keyboard locks and line 25 shows a locked-keyboard symbol.
- **Unprotected** fields are the boxes you type into, for example the box after `Logon ===>`.
- A field can be **numeric only**, **bright** (highlighted) or **hidden**. A password box is a hidden
  field: what you type is not shown on the screen.

The **Tab** key jumps to the start of the next box you can type into; **Shift+Tab** goes back.
**Home** goes to the first box on the screen. You rarely need the arrow keys.

A mouse click puts the cursor where you click. A double click puts the cursor there and presses
Enter, which picks a line in a menu; in Manage Connections, on the Keyboard tab, you can make a
double click select the word instead, as wc3270 does.

## 3. The attention keys: the ones that talk to the mainframe

| Key on the 3270 | What it usually means to the program | Key in RetroTerm |
|---|---|---|
| **Enter** | "Here is what I typed, do it." | Enter |
| **PF1 to PF12** | Program function keys. The program decides; in ISPF, PF1 = help, PF3 = back/exit, PF7/PF8 = page up/down. | F1 to F12 |
| **PF13 to PF24** | More of the same (often the same meaning as PF1-PF12). | Shift+F1 to Shift+F12 |
| **Clear** | Empty the screen. In TSO it gives you an empty screen to type the next command on. | Alt+C |
| **PA1, PA2, PA3** | "Program attention": sent without any of your typing. In TSO, PA1 interrupts a running command. | Alt+1, Alt+2, Alt+3 |
| **Attn** | Interrupt (see section 7 about TN3270E). | Alt+A |

PgUp and PgDn send PF7 and PF8, the page keys of most mainframe programs.

**Jump partition and scroll: Ctrl+Shift+Right, Ctrl+Shift+PgUp, Ctrl+Shift+PgDn.** A host can
split the screen into partitions (areas), each with its own cursor, and a partition can hold more
rows than fit in its area on the screen. These keys only change your own screen; nothing is sent.

| Key in RetroTerm | What it does | Name for scripts and MCP |
|---|---|---|
| Ctrl+Shift+Right | Jump: the next partition becomes the active one, and the cursor moves to it (GA23-0059-4 p. 2-5). With one partition, or no partitions, it does nothing (p. 3-20). | `IBM.JUMP` |
| Ctrl+Shift+PgUp | Shows the rows above in the active partition. IBM calls this key Scroll Down, because the data moves down the area (p. 7-17). | `IBM.SCROLLDOWN` |
| Ctrl+Shift+PgDn | Shows the rows below in the active partition. IBM's Scroll Up (p. 7-16, 7-17). | `IBM.SCROLLUP` |

Ctrl+Shift was chosen (Ronny, 29 November 2026) because the plain keys are taken: Ctrl+Tab moves to
the next RetroTerm tab, PgUp and PgDn are PF7 and PF8, and Alt+Tab belongs to Windows. At the top or
bottom of the partition a scroll does nothing, with no message, as on the real terminal (p. 7-17).
The other Ctrl+Shift keys (copy, cut, paste, find) stay RetroTerm's own.

## 4. Keys that only change your own screen

| 3270 key | What it does | Key in RetroTerm |
|---|---|---|
| **Reset** | Unlocks the keyboard after an error (for example after typing into a protected field), and turns Insert mode off. | Alt+R |
| **Erase EOF** | Erases from the cursor to the end of the box. | Alt+E |
| **Insert** | Insert mode on/off. Line 25 shows an `I` while it is on. | Insert (Alt+I turns it on) |
| **Delete** | Deletes the character under the cursor. | Delete |
| **Backspace** | Erases the character to the left, as wc3270 does. | Backspace |
| **Dup**, **Field Mark** | Special characters for data-entry programs. | Alt+D, Alt+F |
| **End** | Goes to the end of the text in the box. | End |

Keys a PC keyboard does not have (Sys Req, Erase Input, Cursor Select, Newline and the others) are
on the on-screen keyboard (Keyboard menu), and every key has a name scripts and MCP can press with
`SENDKEY`. The full list, with the IBM manual pages, is `docs\spec\IBM3270\KEYBOARD.md`.

**Copy, cut and paste.** Drag over the screen to select text; Alt+drag selects a rectangle.
Edit, Copy (Ctrl+Shift+C) copies it. Edit, Cut (Ctrl+Shift+X) copies it and then blanks the selected
cells that are in boxes you may type into, and marks those boxes changed so the blanks go to the
mainframe with the next Enter; labels and other protected text stay, as in x3270. Edit, Paste
(Ctrl+Shift+V) types the text into the boxes from the cursor. In a script, `CUT top= left= bottom=
right=` cuts a rectangle and gives back its text.

**Recording what you type.** View, Record Keys as Script... asks for a name and then records what you
type into the 3270 tab: text, keys, mouse clicks that move the cursor, and pastes. Choose the item
again (it now reads Stop Recording Keys) and it is saved in the script library as a script that
types it all again (`MACRO` does the same from a script or MCP). A password typed into a hidden box
is kept like this: on Windows encrypted for your Windows user, so only you can play it back; on
other systems RetroTerm warns that it can only be kept in a form anyone can read and asks. If you
say no, the script asks for the password each time it runs, in a window that shows only dots.

## 5. Line 25: the status line

Under the 24 (or more) lines of the screen is one more line the mainframe cannot write to. IBM calls
it the *operator information area*. RetroTerm draws it as wc3270 does:

- In the first columns: a `4`, then `A` (or `B` while TN3270E is in force, see section 7), then a
  box that is solid when you are connected to a program.
- `X Wait` or `X SYSTEM`: you pressed an attention key and the mainframe has not answered yet. Wait.
- `X` followed by a symbol (for example `X -f`): the keyboard is locked because of something you did.
  Press **Reset** (Alt+R).
- `I`: Insert mode is on.
- On the right: the cursor position as row/column.

**If typing does nothing, look at line 25 first.** Nearly always the keyboard is locked and Reset
is the answer.

## 6. EBCDIC and code pages

Mainframes do not use ASCII. They use **EBCDIC**, a different numbering of the letters, digits and
signs (in EBCDIC, `A` is hex C1, not 41). RetroTerm turns EBCDIC into the characters on your screen
and back again, so you never see the numbers.

There is not one EBCDIC but many **code pages**, one per country or language, which differ in a few
signs (`[`, `]`, `$`, `#`, national letters such as Æ Ø Å). If brackets or national letters look
wrong, the code page does not match the mainframe's. Pick it in Manage Connections, on the
**Keyboard** tab, in the 3270 code page box. When nothing is picked RetroTerm uses code page 037 (USA/Canada); 277 is Denmark and Norway.

## 7. TN3270 and TN3270E, and what an LU name is

A real 3270 was wired to a control unit next to the mainframe. Today the same screens travel over
the internet with **TN3270**: telnet, the old text protocol, with a few agreed rules on top
(RFC 1576). This is what RetroTerm uses, normally on port 23 or, for Hercules/TK5, port 3270.

**TN3270E** (RFC 2355) is a newer version. It adds two things you may meet:

- **LU names.** Inside the mainframe each terminal has a name, its *logical unit* or **LU** (for
  example `TCP00034`). With plain TN3270 the mainframe picks one for you and you never see it. With
  TN3270E you may ask for a particular one; some sites give each user or each printer a fixed LU
  name, and then you must ask for that name to get the right screen. If nobody gave you an LU name,
  you do not need one.
  In RetroTerm you ask for one by adding `@` and the name to the terminal type, for example
  `IBM-3278-2@TCP00034`. The name the mainframe gave you is shown on line 25.
- **Attn and Sys Req behave differently.** RetroTerm builds *basic* TN3270E, without the optional
  extra functions. Under it Attn has nothing to send and locks the keyboard with `X -f` (Reset
  unlocks it), and Sys Req does nothing, exactly as wc3270 does.

RetroTerm agrees on TN3270E by itself when the mainframe offers it, and falls back to plain TN3270
when it does not. TK5 does not offer TN3270E, so with TK5 you are always on plain TN3270.

**TLS.** Some sites only accept TN3270 inside TLS, the same encryption a web browser uses, usually
on port 992. Tick **Use TLS** on the Protocol tab of Manage Connections (or give `tls=on` to
`CONNECT`, `CONNSAVE` or `terminal_open`; the old `tls=true` means the same). The connection is then encrypted from its very first
byte, so TN3270, TN3270E and the 3287 printer all run inside it, and the status bar shows
`host | TLS | terminal`. RetroTerm checks the host's certificate the way a browser does: signed by an
authority this computer trusts, and issued to the host name you typed. If it is not, the connection
is refused and the message says why (for example "it is self-signed") and gives the certificate's
SHA-256 fingerprint. A home-made server often has a self-signed certificate. If you know the host is
the right one (best: compare the fingerprint with what its owner tells you), tick **Accept an invalid
certificate** (`tls_accept_invalid=true`). The status bar then shows `TLS (not trusted)`, and
`STATUS` prints the fingerprint and why the check failed. TK5 has no TLS of its own.

**STARTTLS.** Some hosts offer TLS on their ordinary telnet port instead of a separate one: the
connection starts as plain telnet and turns into TLS once both sides agree (telnet STARTTLS, option
46, draft-altman-telnet-starttls-02). Tick **Use TLS** and, under it, **Start with STARTTLS** (or
give `tls=starttls`). RetroTerm asks for it first, before the terminal type or TN3270E are
negotiated, and after the switch everything runs inside TLS, with the same certificate check and
the same **Accept an invalid certificate** tick as above. `STATUS` adds `(by STARTTLS)` to its
`tls:` line. If the host refuses, the connect fails and says so; RetroTerm never quietly goes on
without encryption. To connect in plain text, untick **Use TLS** (`tls=off`). Anything the host
sends in plain text before the switch, such as a greeting, is not shown.

## 8. Models and screen sizes

The IBM 3278 came in four models with different screen sizes:

| Model | Screen |
|---|---|
| 2 | 24 lines x 80 columns |
| 3 | 32 x 80 |
| 4 | 43 x 80 |
| 5 | 27 x 132 |

Every model starts with the 24 x 80 screen; a program that knows about the bigger one switches to it.
In Manage Connections the terminal box shows **IBM-3278** and the **size** box picks the model. Model
2 is the safe choice: every mainframe program can use it.

## 9. Moving files: IND$FILE

To copy a file between your PC and the mainframe, the mainframe has a program called **IND$FILE**.
RetroTerm drives it for you with two commands, in scripts and over MCP:

- `HOSTSEND "C:\path\file.txt" DATASET.NAME` copies a PC file to the mainframe.
- `HOSTRECEIVE "C:\path\file.txt" DATASET.NAME` copies a mainframe data set to the PC.

Run them at TSO's `READY` prompt, not inside ISPF. In a script they can also be written with IBM's
own names, `IND$PUT` and `IND$GET`. Details: `docs\MCP-AND-SCRIPTING.md` and
`docs\spec\IBM3270\IND-FILE-TRANSFER.md`.

Without a script, use **Transfer, IBM Host Files...** on a 3270 tab. Type a data set name, quoted or
not (for example `HERC01.DEMO.CNTL(HELLO)`), choose Text or Binary, and press **View** (shows the
data set as text in its own window), **Download...** (saves it to a PC file you pick) or
**Upload...** (sends a PC file you pick). For a new data set you can give RECFM, LRECL and
BLKSIZE on Upload; leave them empty and the mainframe decides. A member of a library only moves as
Text and takes none of those three. The window first checks that TSO is at `READY` and refuses
otherwise, so it never types into ISPF or another program. When the transfer ends it presses
Clear, so you get an empty screen back at `READY`, and shows the mainframe's answer (TRANS03 or
TRANS04 means it worked) at the bottom of the window. One transfer runs at a time; Cancel stops
waiting for it. View is also a command: `HOSTVIEW HERC01.DEMO.CNTL(HELLO)` gives back the data
set's text in a script or over MCP, with the same checks.

**Running a batch job from a PC file: SUBMIT.** Hercules can have a card reader that listens on a
network port (on TK5 it is port 3505, the `3505 ... sockdev` line in `conf\tk5.cnf`). Text sent
there is read as a deck of punched cards, one line per card, and MVS runs it as a job.
`SUBMIT "C:\path\hello.jcl"` sends a JCL file there. Set the port first, once per connection: in
**Manage Connections**, Protocol tab, **Card reader port for SUBMIT** (and **Card reader host** if
the reader is on another machine than the 3270 port). With no port set, SUBMIT refuses and says
so. A card has 80 columns, so SUBMIT refuses a file with a longer line and names the line, instead
of letting Hercules cut it off without a word; it also refuses letters outside plain ASCII (such as
ø). SUBMIT answers with how many cards it sent and that the reader closed the connection after the
last one (Hercules does that when MVS has read the whole deck). It does not see the job number:
JES2 writes that to the operator console. Ask TSO afterwards with `STATUS jobname`, which shows
`JOB jobname(JOB00702) ON OUTPUT QUEUE` once the job has run; put `MSGCLASS=X` on the JOB card to
keep the output, and read it with `OUTPUT jobname PRINT(*)`. Nothing adds your user id to a job
from the card reader; put `USER=` and `PASSWORD=` on the JOB card when the job touches protected
data sets (TK5 guide 04, sections 5 and 10).

## 10. A first login to TK5

TK5 is a ready-made MVS 3.8J system for the Hercules emulator. Its README lists the ready-made
users (HERC01 to HERC04) and their passwords.

1. Start TK5 and wait until its console says it is up.
2. In RetroTerm open **Manage Connections** and make a new connection:
   protocol **TN3270**, host `localhost`, port `3270`, terminal **IBM-3278**, size
   `80x24 (model 2)`. Save and connect.
3. You may first see a Hercules information screen. Wait: after a moment TK5 replaces it on its own
   with the logon screen, which has `Logon ===>` near the bottom. (Do not press Clear there; that
   makes the screen come a second time and throws away what you typed.)
4. Type your user id, for example `HERC01`, and press **Enter**. Line 25 shows `X SYSTEM` for a
   moment: the keyboard is locked while MVS works.
5. At `ENTER CURRENT PASSWORD` type the password and press **Enter**. Nothing shows while you type;
   that is a hidden field doing its job.
6. Messages scroll past. When the screen ends with `***`, press **Enter** to see more.
7. You are now in the TK5 menu (ISPF/REVIEW). **PF3** (F3) goes back one level; pressing it from the
   main menu gives you TSO's `READY` prompt, where you type commands such as `LISTCAT`.
8. Before typing a new command at `READY`, press **Clear** (Alt+C) for an empty screen.
9. To finish, type `LOGOFF` at `READY` and press Enter.

If the keyboard stops responding at any point, look at line 25 and press **Reset** (Alt+R).

## 11. Printing: the 3287 printer

A 3270 printer (the IBM 3287) is a second connection, next to the terminal. The mainframe writes
to it the same way it writes to a screen, and the printer prints what it was sent.

1. In **Manage Connections** make a new connection: protocol **TN3270**, host `localhost`, port
   `3270`, terminal **IBM-3287-1**. That name is the only printer name Hercules takes; it gives
   such a connection its printer device (on TK5 that is device `00C7`).
2. On the **Printer** tab pick the output: **Text file**, **PDF**, or **Printer**. Printer makes the
   PDF and hands it to the system's print command (the default printer on Windows, `lp` on Linux
   and macOS). With Printer you can tick **Delete the PDF after printing**; unticked, the PDF stays
   in the folder.
3. Pick the output folder. Empty means `Documents\RetroTerm\Printer`.
4. For PDF and Printer only (the text file is never changed by these):
   - **PDF lines per page.** Empty: a new sheet only where the host sent a Form Feed. A number N:
     also a new sheet after every N lines. A Form Feed starts the count again from 0, and a page
     that runs to exactly N lines and then gets a Form Feed is one sheet, not a full sheet and an
     empty one. **TK5 needs 56** (see below: JRP never sends a Form Feed).
   - **Draw the PDF as tractor feed paper.** Each sheet looks like old continuous form paper:
     bands of white and a pale colour (pick blue or green, blue unless you change it), three print
     lines to a band, and drawn sprocket holes down both sides. The sheet is 9 1/2 x 11 inches for
     lines up to 84 columns (every 80-column job) and 14 7/8 x 11 inches above that (every
     132-column job), with a 1/2 inch strip down each side for the holes. The holes are 5/32 inch,
     1/2 inch apart, 1/4 inch in from the edge; the bands are 1/2 inch (3 lines at 6 lines an inch).
     Where those numbers come from is written at the top of `src\RetroTerm.Desktop\Printing\TractorPaper.cs`.
5. Connect. The tab shows the printer's state instead of a screen: connected or not, whether a job
   is coming in, and every job printed with its file name.

**One file per print job.** A job ends when the host sends telnet Abort Output, when the connection
closes, or when no data has come for the number of seconds set on the Printer tab (5 unless you
change it; 0 turns this off). The quiet time is the same idea as x3270's `pr3287 -eojtimeout`.
The End of Message code (EM) is not a job end: it only ends one printout.

**Printing from TK5.** On TK5 the printer is driven by JRP, a program that copies JES2 output
class G to device `00C7` through its printer PRT4 (the TK4- manual, "Operating JRP", pages 16-17).
PRT4 starts drained (switched off). To switch it on:

1. Connect the printer connection first.
2. In a second, ordinary 3270 session, type `logon applid=cjrp` at the TK5 logon screen.
3. On the CONTROL TERMINAL FACILITY screen, type a user allowed to use JRP (HERC01 or HERC02; HERC03
   gets `JRP005T - NOT AUTHORIZED FOR JRP`), Tab, the password, Enter.
4. On the JRP console press PF1 (show messages as they happen) and PF8 (start PRT4). PF7 shows the
   printer's state: `DRAINED` is off, `INACTIVE` is on and waiting for work. The manual also says
   PF12 (a bigger screen); it is not needed, and a model 2 terminal has no bigger screen.
5. Submit a job with `SYSOUT=G` on the lines to print. PF9 switches PRT4 off again, PF3 logs the
   console off; PRT4 stays on after the logoff.

**What TK5 sends, measured 23 November 2026** (`Tk5PrinterTests`, every byte recorded on the way):

- The connection is plain TN3270: terminal type, binary and end of record, nothing else. No TN3270E.
- Each small job is ONE record: the command Erase/Write Alternate (`7E`), the control byte `C8`
  (start printing; no line length, so the lines are ended by New Line codes), the lines, and End of
  Message (`19`) at the end. It is the 3270 data stream, not SCS; JRP's own display says `SCS=N`.
- After each line comes one New Line (`15`), plus one more for every blank line the job asks for.
  A new page is NOT a Form Feed: JRP sends New Lines down to the end of its 56-line page
  (`LPP=056` in its display), and it fills the job's last page the same way. So a job of two lines
  is a 56-line file, and a two-page job is 112 lines with no page break character in it.
  So for the PDF set **PDF lines per page** to 56: then a two-page job is two sheets. Left empty,
  it is one tall sheet. The text file is the same either way.
- Nothing marks the end of a job. No telnet Abort Output, no Form Feed, nothing at all between two
  jobs. **On TK5 the quiet time is the only thing that ends a job**, so leave it on (5 seconds).
- RetroTerm's files matched: one text file and one PDF per job, every line as JES2 had it.

**Seen three times in 24 jobs: a job that never comes.** JRP said `BEGINNING ON PRT4` and no
byte reached the printer; the job then printed the next time PRT4 was started. Why is not known
yet; it is `docs\BUGS.md` B10.

**Line printers (1403, 3211) are a different thing.** They are not 3270 devices: the host sends
them plain text over a TCP port it listens on, and RetroTerm connects to that port. Hercules does
this with a printer defined as `sockdev`; RetroCore's System/370 does it with a port on the
printer's device line (Cards tab) and shows each port's state in View, Printer ports…. In RetroTerm,
View, Printers and Jobs shows every printer that connects out, its state, the traffic while Record
is on, and a log of the jobs. The whole story is `docs\spec\IBM3270\LINE-PRINTER.md`.

## 12. Where to read more

- The Hercules guides in the TK5 folder, numbered 01 to 14, go on from here: data sets, the editor,
  batch jobs, compiling programs. RetroTerm's own test suite runs guides 01 to 09 against TK5.
- `docs\spec\IBM3270\` in this repository: every rule RetroTerm follows, with the IBM manual pages.
- *IBM 3270 Information Display System: Introduction*, GA27-2739, and the *3278 Display Station
  Operator's Guide*, GA27-2890: IBM's own beginner manuals, on bitsavers.
