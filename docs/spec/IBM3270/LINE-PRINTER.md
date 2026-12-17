# Hercules line printers (1403, 3211, 3203) in RetroTerm

RetroTerm can be the far end of a Hercules line printer: Hercules sends what the guest prints to
a TCP port, and the line printer of a RetroTerm 3270 connection receives it and writes one file per job
(text, PDF, or a PDF handed to the system printer), the same outputs as the 3287 printer.

Everything below about Hercules was read from its source, SDL Hyperion `printer.c`,
`sockdev.c` and `codepage.c`, commit `e4b3c8b8` of 14 November 2026 (the copy kept beside the TK5
install on this machine). Upstream: `https://github.com/SDL-Hercules-390/hyperion`. It was then
measured against a running Hercules, the TK5 test container (section 8).

## 1. What to change in the Hercules configuration

A line printer becomes a socket by giving it a port instead of a file name and the word `sockdev`:

```text
000E 1403 1403 sockdev
```

- `000E` is the device number, `1403` the device type (also `3211` or `3203`), and the third word,
  normally a file name, is the **socket**: a port number (`1403`), or `host:port` to listen on one
  address only (`127.0.0.1:1403`), or a path starting with `/` for a Unix socket
  (`printer_init_handler` and `bind_device_ex`, `inet_socket`). The port is your choice; 1403 is
  only the example RetroTerm fills in.
- **Remove `crlf`.** Hercules refuses it with sockdev: "option sockdev/crlf is incompatible"
  (`printer_init_handler`). TK5's printer lines end in `${TK5CRLF}`, which is how TK5 adds crlf on
  some systems, so that part must go.
- **Remove `append` / `noclear`** for the same reason ("sockdev/noclear is incompatible").
- `fcb=`, `cctape=`, `lpp=`, `lpi=` and `index=` still work with sockdev.

On TK5 the printers are in `conf/tk5.cnf`:

```text
0002 3211 prt/prt002.txt ${TK5CRLF}
000E 1403 prt/prt00e.txt ${TK5CRLF}
000F 1403 prt/prt00f.txt ${TK5CRLF}
030E 1403 log/hardcopy.log ${TK5CRLF}
```

Change the one whose output you want in RetroTerm, for example
`000E 1403 1403 sockdev`, and restart Hercules. Without a restart, the Hercules command
`devinit 000E 1403 sockdev` does the same until Hercules stops (measured on the container,
section 8: "HHC01042I 0:000E COMM: device bound to socket 1403"). On the TK5 container 00E is JES2
PRINTER1, class A (its log: "IEF237I 00E ALLOCATED TO PRINTER1", "PRINTER1 INACTIVE - CLASS=A");
that a full TK5 uses the same devices for the same classes is not measured.

RetroTerm never edits a Hercules configuration file: the person who owns the Hercules makes the
change.

## 2. The RetroTerm side

The line printer is a setting of a saved **TN3270 display connection** (since 14 December 2026), not
a connection of its own: Manage Connections, the 3270 connection, **Printer** tab. Tick "Connect this
host's IBM 1403 line printer" and give the port from the device statement; the host is the
connection's own unless another is given. The rest of that tab sets where the jobs go, the quiet time
that ends a job, and the PDF paper (lines per page, tractor paper). Quick Connect does not offer it.

While the tick is on, RetroTerm keeps the printer connected in a tab of its own from the moment it
starts, and connects it again when the host drops it. The tick is the same switch as the one in
View, Printers and Jobs, which also shows whether the printer is connected.

The same from a script or MCP: `CONNSAVE name=tk5 protocol=tn3270 host=localhost port=3270
line_printer_port=1403 line_printer=true printer_output=PDF` (`line_printer_host` for another host,
`line_printer_port=0` to take the printer away).

A script or MCP can still open the printer's socket by itself, for a test: `terminal_open
protocol=lineprinter host=localhost port=1403`. A connection saved with `protocol=lineprinter` still
works and can be edited in Manage Connections.

The tab shows the connection, whether a job is being printed, where the files go, and the jobs
printed.

## 2b. RetroCore System/370 as the host (17 December 2026)

RetroCore's System/370 can be the far end instead of Hercules: its 1403 and 3211 printers take an
optional TCP port and then behave as a Hercules `sockdev` printer (one client at a time, ready only
while a client is connected, paper sent as code page 437 text), so RetroTerm's line printer connects
to it unchanged. Read from RetroCore's `S370PrinterSocket.cs` and `S370UnitRecordDeviceTypes.cs`.

**Setup, on the RetroCore side.** Machine settings, Cards tab, the printer's device line:

| Printer | Device line |
|---|---|
| 1403 | `1403:ADDRESS:FILE:MODEL:PORT:LISTEN`, for example `1403:00E:*:N1:1403` |
| 3211 | `3211:ADDRESS:FILE:PORT:LISTEN`, for example `3211:002:*:3211:0.0.0.0` |

- PORT is `none` (the default: no port), a number from 1 to 65535, or 0 for any free port.
- LISTEN is `127.0.0.1` (the default: this computer only) or `0.0.0.0` (every address).
- The port opens the first time the machine runs. A port another program holds is reported as a
  machine problem, and the printer does not listen.

**Status, on the RetroCore side.** View, **Printer ports…** (shown for a System/370) lists every
printer with a port: an on/off switch, the port and listen address, and a status: off, listening,
client connected (with the client's address), or port in use (with the reason). The switch opens or
closes the port while the machine runs and is not saved; to keep a printer off, set its port to
`none`.

**On the RetroTerm side** nothing differs from Hercules: section 2, with the RetroCore machine's
address and the printer's port. Not yet tried against a running RetroCore System/370.

## 3. What Hercules sends, and how RetroTerm reads it

Hercules does the carriage control itself and sends plain text (`printer.c`):

| Guest does | Hercules sends | Source |
|---|---|---|
| Write a line | the line's characters, EBCDIC turned into the host code page, trailing blanks removed | `WriteLine` |
| Space 1, 2 or 3 lines | that many X'0A' | `SpaceLines` |
| Space 0 lines (write without spacing: the next line prints over this one) | one X'0D' | `SpaceLines` |
| Skip to a channel at or above the current line (a new sheet) | one X'0C', then X'0A' down to the channel's line | `SkipToChannel` |
| Skip to a channel further down the same sheet | X'0A' down to it | `SkipToChannel` |

Hercules reads and throws away anything the client sends (`spthread`: "Read and ignore any data
they send us"); RetroTerm sends nothing.

RetroTerm (`RetroTerm.Ibm3270\LinePrinterPaper.cs`):

- X'0A' ends a line; X'0C' starts a new sheet. An X'0C' before anything of the job is on the
  paper starts no empty page; two X'0C' in a row later on do make a blank sheet, as the paper
  would; an X'0C' at the very end only ejects the last sheet. (Measured, section 8: a JES2 job
  starts with no X'0C' at all and ends with one.)
- X'0D' puts the next characters over the same line. Paper shows both passes; a text line holds
  one character per column, so a later pass fills only the columns that were blank. Bold (the
  same text twice) stays the text; an underline pass under text is lost, under blanks it shows.
  The status screen counts the lines that really had characters printed over them; an X'0D'
  followed by a skip, as IEBGENER's last line has (section 8), is not one.
- Other bytes below X'20' print as a blank and are counted. Hercules sends them only when the
  guest put an EBCDIC control character inside a print line.

**Characters.** Hercules translates with its `CODEPAGE` setting. TK5 sets none, and with none
Hercules uses its "default" table (`codepage.c`, `set_codepage`: no `HERCULES_CP` symbol means
"default"), whose ASCII half is the IBM PC code page 437 (for example EBCDIC X'42',
a-circumflex, becomes X'83', the 437 a-circumflex). RetroTerm reads the bytes as code page 437. A
Hercules set to a `819/...` or `1252/...` code page differs above X'7F' only; there is no setting
for that in RetroTerm yet (see `docs\PLAN.md`).

## 4. What ends a job

Nothing in the stream marks the end of a job: a JES2 separator page is ordinary printed text. A
job ends:

- after the quiet time with no data (5 seconds unless the Printer tab says otherwise; 0 means
  never), and
- when the connection closes.

Two jobs printed within the quiet time of each other go into the same file.

## 5. While RetroTerm is not connected

Hercules has nowhere to send the line: the guest's print command ends with Intervention Required
(`open_printer` returns -1 for a socket with no client; the channel command then sets
`SENSE_IR`). On MVS the printer is then not ready and the output waits in the spool until a
client connects. Only one client at a time: a second is refused while one is connected
(`sockdev.c`, "connection ... rejected: client ... still connected").

## 6. Tests

- `src\tests\RetroTerm.Tests\Ibm3270\LinePrinterTests.cs` builds the bytes the way the table above
  says Hercules builds them and checks the pages, the job ends, a job that cannot be written, and a
  whole session against a fake Hercules on a loopback socket (including that the client sends
  nothing). It also reads the recorded TK5 job of section 8
  (`Ibm3270\Recordings\tk5-1403-jes2-job.bin`) and checks its seven sheets.
- `src\tests\RetroTerm.Tests\Avalonia\LinePrinterUiTests.cs` draws the tab and the Manage
  Connections panel, and makes a PDF from a line printer job.
- `src\tests\RetroTerm.Tests\Hercules\Tk5ContainerLinePrinterTests.cs` (Category Hercules, outside
  the routine gate; needs Docker and the `ghcr.io/mvslovers/tk5` image) starts its own TK5
  container with only 127.0.0.1:22121 (printer) and 127.0.0.1:28080 (card reader) published, runs
  `devinit 000E 1403 sockdev`, submits a job, receives it through RetroTerm's own connection and
  tab, checks it, and removes the container. About 11 seconds. It never touches a TK5 on port 3270.

## 7. Not tried yet

- Ronny's own TK5: it is not changed by RetroTerm or its tests.
- A Hercules with a `CODEPAGE` other than the default (characters above X'7F').
- Two jobs printed back to back within the quiet time (they go into one file; how far apart JES2
  prints two jobs on TK5 is not measured).

## 8. Measured on the TK5 test container, 29 November 2026

Container `ghcr.io/mvslovers/tk5:latest` (image `55f00cfc9278`), run under a name of its own with
only 127.0.0.1:22121 to the printer socket and 127.0.0.1:28080 to the card reader, removed
afterwards. `devinit 000E 1403 sockdev` was written to the container's Hercules command input.
Hercules answered `HHC01042I 0:000E COMM: device bound to socket 1403` and, when a plain socket
reader connected, `HHC01040I 0:000E COMM: client <unknown>, IP 172.17.0.1 connected to device
1403`. One job was submitted through the card reader:

```text
//LPRTEST  JOB (1),'LINE PRINTER',CLASS=A,MSGCLASS=A,MSGLEVEL=(1,1)
//PRINT    EXEC PGM=IEBGENER
//SYSPRINT DD SYSOUT=A
//SYSIN    DD DUMMY
//SYSUT2   DD SYSOUT=A
//SYSUT1   DD *
FIRST LINE OF THE TEST PRINTOUT
SECOND LINE, ABC 123
/*
//
```

JES2 said `$HASP150 LPRTEST ON PRINTER1 46 LINES`. The socket received 9950 bytes, all within
about a second; every byte was read in order (the recording is the test file named in section 6).
What is in it:

- Only three control bytes: X'0A' 132 times, X'0C' 7 times, X'0D' once. Everything else is
  printable ASCII; nothing above X'7F'.
- The first byte is a blank of the start separator page: **no X'0C' before the job**.
- Seven sheets, each ended by one X'0C': the start separator (big LPRTEST and JOB 43 letters, then
  four `****A  START  JOB   43 ...` lines), the JES2 job log with the job statistics, the JCL
  listing, the step messages with TK5's accounting box, IEBGENER's report, the two data lines,
  and the end separator (`****A   END   JOB   43 ...`). The last X'0C' is the stream's last byte.
- The one X'0D' follows IEBGENER's last line, `PROCESSING ENDED AT EOD`, immediately followed by
  an X'0C': a write without spacing and then a skip to channel 1. Nothing is printed over the line.
- `$HASP190 LPRTEST SETUP -- PRINTER1 -- F = 0001 -- C = 6 -- T = QN` appeared on the console
  and the job printed anyway, with no operator reply.