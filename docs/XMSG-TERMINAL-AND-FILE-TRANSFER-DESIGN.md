# ND machine over XMSG - terminal session and file transfer (design, not built)

Written 1 December 2026. Ronny's decision the same day: plan RetroTerm's own terminal session to an
ND machine over XMSG ("job 2" in `docs/ETHERNET-AND-XMSG-GATEWAY-ANALYSIS.md`), research first, and
plan file transfer with it. **Nothing here is built. Nothing was run.** Every claim gives a file and
line; repositories other than this one are named in front of the path (`RetroIO:`, `RetroXmsg:`,
`RetroServer:`, `libxmsg:`). Skill notes are cited as "skill `name`, SKILL.md lines a-b". Claims that
were not checked in code are marked **NOT VERIFIED**.

Words used:

- **XMSG** - Norsk Data's message system between SINTRAN machines; **COSMOS** is the network product
  on top of it.
- **Node / system number** - every XMSG machine has a number (D100 = 100). RetroTerm needs one too.
- **TAD** - the XMSG terminal protocol. SINTRAN's `CONNECT-TO D102` opens a TAD session: the far
  machine sends screen text, the near one sends keystrokes.
- **Asker** - the side that starts the TAD session (the terminal). The other side is the host.
- **FA server** - `*FA-SERVER`, SINTRAN's COSMOS file-access server: list, read, write, delete files.
- **Hub** - RetroServer's COSMOS Ethernet hub on TCP 5010: a program that repeats Ethernet frames
  between the machines that dial in (RETH format, see the analysis document, section b6).
- **HDLC line over TCP** - an emulated ND machine's serial network line offered as a TCP byte stream.

---

## 1. The short answer

Almost all of the protocol work already exists in **RetroIO**, as a client, and has run against real
SINTRAN machines:

- a TAD asker (terminal side) that does the whole connect-to ladder: `TadAskerSession`;
- one "COSMOS link" object that opens any of the transports (hub, HDLC over TCP, serial, multicast,
  network card) and keeps the XMSG node running: `CosmosLink`;
- a COSMOS file client that lists, reads, writes and deletes files on SINTRAN machines, already
  shaped as a file source with folders per machine: `CosmosFileSource`.

What does NOT exist: a public way to run a TAD session over a `CosmosLink` (the link only exposes
the name list and file jobs), and anything in RetroTerm. So the design is: one small addition in
RetroIO, then a new RetroTerm project that wraps it as a connection type and a file window.

---

## 2. What a terminal session over XMSG needs

### 2.1 The layers, bottom up

| Layer | What it is | Source |
|---|---|---|
| Transport | Ethernet frames through the hub (2-byte length + 802.3 frame + ND link header `a8 a8 03 0b`), or HDLC `7E ... 7E` on a TCP stream | skill `xmsg-decode`, SKILL.md lines 41-74 |
| Link | ND's LAPB dialect on HDLC (address byte carries odd length and the receive window); on Ethernet the ND link layer, which also has a window | skill `xmsg-decode`, lines 76-99, 908-943 |
| SINTRAN header | 14 bytes: markers, subtype, destination node, source node, Flags1 (sequence), Flags2 (body length), and a ones-complement checksum in word 6 | skill `xmsg-decode`, lines 100-124, 163-215 |
| XMSG sub-header | destination system/port, source system/port, body length | skill `xmsg-decode`, lines 125-162 |
| XROUT letter | the "connect" letter to port 0, naming the server and the DESTINATION system | skill `xmsg-decode`, lines 376-411, 526-560 |
| TAD chain | `[opcode][count][data]` messages: BDAT text, RFI input credit, ECKM echo, BMMX break setting, SYCN login state, ... | skill `xmsg-decode`, lines 756-770 |

### 2.2 The connect-to ladder, as RetroIO drives it

`RetroIO: src/RetroIO.Protocols.Xmsg.Node/src/Tad/TadAskerSession.cs` (summary at the top of the
class, before line 28): sends the connect letter, acks every host data frame, and drives
session-setup -> terminal-setup -> RECO -> banner -> login. Public surface, VERIFIED by reading:

- `Start()` returns the first frames (`:206`); `OnReceive(frame)` returns the frames to send back
  (`:222`); `SendLine(text)` queues typed text (`:323`); `Hangup()` (`:363`).
- Screen text comes out through the `TerminalText` event (`:98`) as a `string`
  (`TadTerminalTextHandler.cs:20`).
- Typed bytes go out only after the host grants input (RFI), cut at the host's break setting; the
  remarks record a measurement on the RetroServer hub on 10 November 2026: a TDV key
  `ESC [ 4 8 _` in S3-CONFIG must go as five one-byte BDATs, and the whole key in one letter is
  refused with BEL (`:300-321`). Break strategies 2-6, 8 and a mixed 7 table are NOT implemented
  and are logged (same remarks).
- Keystrokes carry even parity in bit 7 by default, as the real asker sends them (`:344` and its
  remarks).

The frame builder underneath is `TadConnectClient` (`TadConnectClient.cs:33`). Two things to know:

- Its header comment still describes the old "seed" model (`:22-26`), but every frame is finished
  with the real checksum: `XmsgEnvelope.StampChecksum` at `:451-460`, whose comment says the seed
  model is superseded. VERIFIED by reading; the stale comment is a RetroIO tidy-up, not a defect.
- It announces terminal type 0 (`.Ttyp(0x0000)`, `:183-188`), "observed from a single capture".
  What SINTRAN does with a different terminal type (for example a TDV 2200 number) is NOT VERIFIED.
- It keeps its outgoing sequence (Flags1) per host in a store so a restart resumes in step
  (`:65-69`); SINTRAN silently drops a sender that restarts at 0. So RetroTerm must give it a
  folder to keep that file in (see `CosmosLink.OpenAsync(..., stateFolder, ...)`,
  `CosmosLink.cs:137`).

**Live evidence that the asker works:** a console asker exists in `RetroXmsg:
src/RetroXmsg.Runner/Program.cs` ("client" keyword, `:303-307`; transport -> LAPB -> codec ->
`TadAskerSession`, `:1281-1284`, `:1331-1332`), and the measured remarks above were taken on the
hub. That the full ladder through login works over the hub from that runner is stated in the
remarks; I did not run it.

### 2.3 What the ND machine must have before anyone can connect

From skill `xmsg-safe`, SKILL.md lines 74-116 and 172-183, and skill `xmsg-protocol`, lines 78-111:

1. XMSG started, TAD started, `SET-AVAIL`.
2. `DEF-REMOTE,,Dnnnn nnnn` for **RetroTerm's node number** on the target machine, then
   `DEF-NETWORK-CONN` to it on Ethernet (or a `START-LINK` for an HDLC line).
3. `DEFINE-FRIEND-SYSTEM nnnn` **after** `DEF-REMOTE` (DEF-REMOTE clears it). Without it the
   connect letter is thrown away **silently**: no error, `LIST-LINKS` says `Run`, and the only sign
   is `RXBad` climbing by one per letter. An XMSG restart clears friend entries again.
4. A machine reached through another one needs `ENABLE-ROUTE-THROUGH` on the middle one and a
   `DEFINE-SYSTEM-ROUTE` on the far one.

So RetroTerm's node number is not a free choice per tab: it is something every ND machine has to
know. The connection window must say so in plain words, and the "nothing happens" failure must be
explained on screen (see 6.4).

---

## 3. What exists, and where

### 3.1 RetroIO (repository `RetroIO`, all `net10.0`, all packable)

Target framework: `RetroIO: src/eng/build/Directory.Build.props:4`. Every `src` project is packable
(`src/eng/build/src.Directory.Build.props:3`) and the publish workflow runs `dotnet pack` over the
solution (`.github/workflows/publish.yml:26`). Whether the XMSG packages are actually on the GitHub
feed RetroTerm uses today is **NOT VERIFIED** (RetroTerm takes `RetroIO.Protocols.Tn3270
0.1.0-alpha.6` from it, `src/RetroTerm.Ibm3270/RetroTerm.Ibm3270.csproj:27`).

| Package | Classes that matter here | Client or server |
|---|---|---|
| `RetroIO.Protocols.Xmsg` | wire codec, header checksum (`Packet/XmsgEnvelope.cs`), TAD chain decode (`SubProtocol/TadChain.cs`), FA client pieces: `FaClientConversation` (`Fa/FaClientConversation.cs:41`), `FaClientReadSession` (`:64`), `FaClientWriteSession` (`:46`), `FaConnectLetter` (`:60`), `FaListFilesCodec` (`:98`), `FaDeleteFileCodec` (`:54`) | both; the `FaClient*` classes are client |
| `RetroIO.Protocols.Xmsg.Node` | `TadAskerSession`, `TadConnectClient` (client); `TadTerminalResponder`, `TadReplayServer` (server, test side); `XmsgNodeHost` | both |
| `RetroIO.Protocols.Xmsg.Servers` | `FaServer`, `TadServer` (`Tad/TadServer.cs`) - RetroIO acting as a SINTRAN-style server | server only |
| `RetroIO.Protocols.Xmsg.Hosting` | `CosmosLink` (`FileSources/CosmosLink.cs:63`), `CosmosLinkSettings` (`CosmosLinkSettings.cs:52`), `CosmosFileSource` (`CosmosFileSource.cs:52`), `CosmosFileSourceKind` (`CosmosFileSourceKind.cs:53`), `FaPushRun` (`FaPushRun.cs:38`), `FaPullRun` (`FaPullRun.cs:37`) | client |
| `RetroIO.Protocols.Xmsg.Ethernet` | `TcpEthernetBackend`, `UdpEthernetBackend`, `NdLinkLayer`, `LoopbackEthernetBackends` | transport |
| `RetroIO.Protocols.Xmsg.Live` | `TcpBridgeTransport`, `SerialBridgeTransport`, `HdlcEncoder`, `InMemoryDuplex` | transport |
| `RetroIO.Protocols.Xmsg.Hub` | `HubServer` (the 5010 hub) | server only |
| `RetroIO.Protocols.Xmsg.Plugins.Client` | `RemoteXmsgKernel`, `PluginConnection` - a program using a running node's XMSG over its program port | client of a node |

**`CosmosLink` is the piece to build on.** VERIFIED by reading:

- `OpenAsync(config, stateFolder, log, timeout, ct, serialOpener)` (`CosmosLink.cs:137`) opens one
  link to the nearest machine and keeps the node running.
- Its settings already describe every transport RetroTerm would offer, with ids and "shown when"
  rules so a settings window can be built from them (`CosmosLinkSettings.cs:11-50`, ids at
  `:57-167`, `Resolve` at `:290`): our system number; Ethernet over TCP dial-out
  (`tcp_connect`) or wait (`tcp_listen`), multicast (`udp`), network card (`adapter`, Npcap); HDLC
  over TCP dial-out (`tcp_client`) or wait (`tcp_server`), or a serial port; the nearest machine's
  number (`peer_system`, needed on Ethernet).
- Public: `ListNamesAsync` (`:196`), `RecentLog()` (`:209`), `PeerSystem` (`:102`).
- **Gap:** jobs run through `internal RunAsync(ICosmosJob, ...)` (`:175`) and the node is
  `internal Host` (`:260`). There is no public way to start a TAD asker on an open link. That is
  the one RetroIO change this design needs (Phase 0).

**`CosmosFileSource` is the file client, already finished as a "folder per machine" source**
(`CosmosFileSource.cs:24-50`): `/` lists the machines (from the name table), `/D100` lists the
logged-in user's files (one FA directory walk), read/write/delete are one FA conversation each.
Login has no message of its own: every conversation starts with a reserve request carrying user and
folded password; SINTRAN error 39 (no such user) and 48 (wrong password) become `LoginRefused`.
Writing a file that exists (error 62) is retried without quotes, which replaces it. File properties
are not sent. API: `SetLogin(machine, user, password)` (`:89`), `ListAsync` (`:182`),
`OpenReadAsync` (`:296`), `WriteAsync` (`:306`). Its constructor is `internal` (`:67`); it is made
through `CosmosFileSourceKind` ("COSMOS (SINTRAN machines over XMSG)", `CosmosFileSourceKind.cs:68-74`).

### 3.2 RetroServer (repository `RetroServer`)

`RetroServer: src/RetroServer.Service/Program.cs:368, 391-403` (its own help text):

- runs the hub (`--XmsgHub:Port`, default 5010);
- runs an XMSG node with its own system number that talks to **one** peer machine
  (`--XmsgNode:PeerSystemNumber`), joins `tcp:127.0.0.1:5010` by default;
- answers TAD connect-to (it has a login banner, `--XmsgNode:Motd`) and can serve files as
  `*FA-SERVER` - so it is a **server** to ND machines;
- offers a **program port** (default 5011, optional secret) where outside programs use that node's
  XMSG (`RetroIO.Protocols.Xmsg.Plugins.Client`).

So RetroServer is a second route for RetroTerm: be a "program" of RetroServer's node instead of
running a node of its own. Whether the program interface can open a TAD session to a third machine
is **NOT VERIFIED** (not read).

### 3.3 libxmsg and the XMSGGW board (repositories `libxmsg`, `HDLCGW`)

A C implementation that already turns telnet into TAD: `libxmsg: README.md:97` (a terminal server for
a SINTRAN machine), `:119` (the connect-to ladder), `:122` (`examples/host_tad_telnet`, one TAD
session per telnet client). The XMSGGW firmware does the same on the board: telnet port 23 ->
`CONNECT` to a SINTRAN machine, FTP port 21 -> files (skill `hdlcgw`, SKILL.md lines 12-29). With
either of these running, RetroTerm can reach an ND machine over XMSG **today**, with plain telnet and
no new code. That is the zero-cost option in decision D1.

### 3.4 RetroCore

Not needed for this. RetroCore is the emulator; it joins the hub as an ND machine (analysis document,
section b6). It matters only as a test machine (section 5).

### 3.5 RetroTerm today (this repository)

- No XMSG code: analysis document, section "Three different jobs".
- Protocol names: `src/RetroTerm.Core.Protocols/ConnectionFactory.cs:417, 432` (`telnet`, `ssh`,
  `tn3270`, `serial`, `gateway`, `opcomsimulator`, `lineprinter`).
- `RetroTerm.Core` and `RetroTerm.Core.Protocols` are `netstandard2.1`
  (`src/RetroTerm.Core/RetroTerm.Core.csproj:4`); RetroIO is `net10.0`. They cannot reference it.
  The TN3270 connection solves the same problem: it lives in `RetroTerm.Ibm3270` (`net10.0`) and
  `ConnectionFactory` creates it by type name (`ConnectionFactory.cs:1234-1241`). The XMSG
  connection follows that pattern.
- File transfer today is IND$FILE for 3270 only: `IHostFileTransfer`
  (`src/RetroTerm.Core/Transfer/IHostFileTransfer.cs:33`), commands `HOSTSEND` / `HOSTRECEIVE`
  (`src/RetroTerm.Core/Commands/Builtin/HostFileTransferCommands.cs:1944, 2035`), window
  `src/RetroTerm.Desktop/Views/HostFilesWindow.cs` (one data set by name; no list of host files).

---

## 4. File transfer over XMSG

### 4.1 How it works on the wire

Two different COSMOS file servers exist, with different conventions (skill `xmsg-decode`, SKILL.md
lines 675-700):

- **`*FA-SERVER`** (remote file access, the one to use): open a conversation, then request/reply
  steps. This is what `CosmosFileSource` speaks.
- **`*XFTRA`** (file transfer as a batch job): the whole job in one letter of tagged parameters;
  the SOURCE file is not even in the request. Not suited to an interactive window; leave it out.

Originating against `*FA-SERVER` (skill `xmsg-decode`, lines 526-586, MEASURED 9 August 2026):

1. Send the connect letter to the server's well-known port (`0x0257`): the XROUT header ONCE, the
   system name in the letter is the **destination**, and the length word is derived from the body.
2. The confirmation hands over the session: send every later request to the confirmation's
   **source port**, with the conversation number from its **body offset 4**. Getting either wrong
   gives `XEIMA` (-19); a sequence error is a different reject, `XENSE` (-34).
3. Each request gets a ShortAck first; the reply is the next exchange (lines 412-453).
4. A directory listing is one round trip per entry, and the server keeps the position (lines
   657-674).
5. Real machines RETRANSMIT everything: a repeat is not a new event (lines 312-335). Four defects
   came from treating repeats as new.

Prerequisites on the ND side: the friend entry for RetroTerm's node (section 2.3), and a SINTRAN
version where the COSMOS File User runs - skill `xmsg-decode`, lines 696-700, says remote file
access cannot run on the L or M images here and does run on SINTRAN K. Which SINTRAN the test
machines run today is **NOT VERIFIED**.

### 4.2 What RetroTerm needs

Nothing new on the wire: `CosmosFileSource` already lists, reads, writes and deletes. RetroTerm
needs:

- the same `CosmosLink` the terminal tab uses (one link per RetroTerm, see decision D2), so files
  and terminal go over one node;
- the SINTRAN user and password for files (FA logs in on every conversation; it is NOT the TAD
  login the user typed in the terminal);
- a window and commands (section 6.5).

### 4.3 Next to IND$FILE

The two transfers are different in kind: IND$FILE runs *through the terminal screen* and can only
fetch a data set the user names; COSMOS file access is a separate conversation and can **list** the
remote folder. So the XMSG window is a real two-pane file browser, not a copy of the Host Files form.
It must follow CLAUDE.md "EVERY WINDOW IS MODERN, USER FRIENDLY AND THEMED": DataGrid with
`StyleInclude`, sortable columns, alternating rows, theme brushes only, badges, a filter box,
empty-state text, render in two themes and look at the PNGs.

---

## 5. Transports, and how to test without a real ND

### 5.1 Which transport suits a terminal program

| Transport | Fits RetroTerm? | Why |
|---|---|---|
| Join the COSMOS hub at host:port (Ethernet over TCP, default 127.0.0.1:5010) | **Yes - the default** | Many machines on one segment; RetroTerm dials out; nothing else changes on the ND side except DEF-REMOTE/friend for our node. The asker was measured on this hub (2.2). |
| HDLC line over TCP, dial out | Yes, second choice | Point to point: exactly one machine (or one router machine). Needs that machine's line free - only one peer per line. |
| HDLC line over TCP, wait for the machine | Possible | Same, other direction. |
| Multicast / network card (Npcap) | Offer later | Already in `CosmosLinkSettings`; never run from RetroTerm; Npcap needs admin. |
| Serial port with HDLC | Leave to RetroIO | Already in `CosmosLinkSettings`; needs the HDLCGW/Pico hardware. |

Because the transport list is `CosmosLinkSettings.Options`, RetroTerm can build its fields from that
list and get every transport RetroIO supports without its own copy (the "one behaviour, one place"
rule in CLAUDE.md).

### 5.2 Test machines and data

- **Recorded captures:** 38 `.pcapng` files in `RetroIO: src/X25Emulator/pcap/`, with decoded `.md`
  beside them, including `2026-04-09-0025-tad-connect-to-d102-from-d100.pcapng` and a 31-minute
  TAD session. These are HDLC captures. Hub captures on 5010 are Ethernet and decode differently
  (skill `xmsg-decode`, lines 41-67, 816-853).
- **In-process, no machine:** RetroIO's own tests already pair the asker with a responder in memory
  (`RetroIO: src/RetroIO.Protocols.Xmsg.Node/tests/TwoNodeTerminalTests.cs`, 37 tests), with
  `InMemoryDuplex` and `LoopbackEthernetBackends`. `TadReplayServer` replays a recorded host answer
  only for the exact input it was seeded with and refuses anything else
  (`TadReplayServer.cs:13-17`). RetroTerm's tests can use the same pieces to drive a whole XMSG tab
  headlessly: connect, banner text arrives in the emulator buffer, typed keys leave as BDAT.
- **Caution (global rule "agreeing with another emulator is not verification"):** RetroTerm's
  client against RetroIO's own server only catches regressions. Fidelity comes from the captures
  and from a real SINTRAN.
- **Live:** emulated SINTRAN machines on the hub. RetroServer runs the hub (Program.cs:368); the
  machines join it (analysis document, section b6). The bring-up ladder is skill `xmsg-safe`,
  lines 14-183 (and line 21: since 23 August 2026 the ladder is in the boot files - check before
  typing it). nd100x is in repository `nd100x`; its scripted runner is `tools/nd100x_expect.py`
  (skill `nd100x-scripting`). Which machine images boot with XMSG today and on which ports is
  **NOT VERIFIED** here; the retroterm MCP connection list holds D100/D102 consoles (global
  CLAUDE.md). A live test is `Category=Live`-style and needs Ronny's machines running, like the
  existing `Hercules` category.

---

## 6. Design

### 6.1 Where the code goes

- **RetroIO (Phase 0):** a public way to run a TAD asker on an open `CosmosLink` - for example
  `CosmosLink.OpenTerminalAsync(targetName, targetSystem)` returning an object with
  `TextReceived`, `Send(bytes)`, `Hangup()` and a `Closed` reason. It wraps `TadAskerSession` as an
  `ICosmosJob`. Plus: the asker takes raw bytes (today `SendLine(string)`), and the terminal type it
  announces becomes a parameter. Done and tested in RetroIO, published as a package.
- **RetroTerm, new project `RetroTerm.Xmsg` (net10.0)**, beside `RetroTerm.Ibm3270`:
  `XmsgConnection : IConnection` (bytes in from `TextReceived`, bytes out to `Send`), the shared
  link holder, and the file service. `ConnectionFactory` creates it by type name, as for TN3270.
- **No business logic in the UI** (CLAUDE.md): the window only collects fields and shows results.

### 6.2 The connection type in Manage Connections

Name on screen: **"ND machine over XMSG (COSMOS)"**, stored protocol `xmsg`.

| Field | Plain description | Default |
|---|---|---|
| How to reach the ND network | "Join a COSMOS hub" / "HDLC line - dial the machine" / "HDLC line - wait for the machine" (more from `CosmosLinkSettings` later) | Join a COSMOS hub |
| Hub address | host:port | 127.0.0.1:5010 |
| Nearest machine's number | the machine our frames go to first (needed on Ethernet) | 100 |
| Target machine | name as SINTRAN knows it, e.g. D102 (may be reached through the nearest one) | - |
| Terminal type shown to SINTRAN | which emulator the tab uses (TDV 2200 etc.) | TDV 2200 |
| SINTRAN user (files only) | user and password for the file window; the terminal logs in by typing | - |

**This terminal's node number** is shown read-only here and set once in Preferences (decision D2),
with the text: "Every ND machine you connect to must know this number: DEF-REMOTE and
DEFINE-FRIEND-SYSTEM on that machine." A button copies the two SINTRAN lines to the clipboard.

### 6.3 What the tab shows

The normal terminal (the chosen TDV emulator), fed with the TAD text. The status line shows the
ladder state in words: "linking to the hub", "link up", "asking D102", "D102 accepted", "logged
in", "D102 hung up". Hang-up from either side closes the session cleanly (`Hangup()`).

### 6.4 The silent failure

If no accept comes within a set time, the tab says: "D102 did not answer. The usual cause is that
D102 does not have this terminal (node nnnn) as a friend system. On D102: X-C, LIST-ROUTING-INFO
shows 'no access to system nnnn'; fix with DEF-REMOTE then DEFINE-FRIEND-SYSTEM." (skill
`xmsg-protocol`, lines 78-111). The link log (`CosmosLink.RecentLog()`) is one click away.

### 6.5 File window and commands

**Window "ND Files"** (opened from a tab of type `xmsg`, or from the menu with a link open):

- Left: the local folder. Right: the remote machine's files - a DataGrid with name, type, size,
  date, access; a badge per file type; filter box; empty state "No files for user X on D102".
- Top: machine picker (from `/`, the name table), user and password (remembered per connection,
  password in the same store as SSH passwords - NOT VERIFIED where that is today).
- Buttons (enabled only when they apply): Get, Put, Delete, Refresh. Double-click a remote file
  = Get. Drag between panes.
- Progress through the existing `FileTransferProgressWindow`; errors in plain words from the
  SINTRAN error numbers (39 no such user, 48 wrong password, 46 no such file, 62 exists).

**Commands, one definition each, both surfaces** (script DSL and MCP read the same command metadata;
`src/tests/RetroTerm.Tests/Commands/CommandSurfaceEquivalenceTests.cs` checks the whole registry):

| Command | Does |
|---|---|
| `XMSGCONNECT target=D102 [link=...]` | opens an XMSG tab (or MCP `terminal_open` on a saved `xmsg` connection - no new command needed for that) |
| `NDFILES [machine=D102]` | lists remote files |
| `NDGET remote=... local=...` | fetches a file (`.part` then rename, as HOSTRECEIVE does) |
| `NDPUT local=... remote=...` | sends a file |
| `NDDELETE remote=...` | deletes a remote file |
| `NDMACHINES` | lists the machines the link can see (name table) |

---

## 7. Phases

| Phase | What | Rough size | Needs a machine? |
|---|---|---|---|
| 0 | RetroIO: public terminal session on `CosmosLink`; raw-byte input; terminal type as a parameter; tests there; publish packages | 1-2 days | No for the code; **yes** to confirm the TTYP change against SINTRAN |
| 1 | RetroTerm: `RetroTerm.Xmsg` project, `XmsgConnection`, Manage Connections fields, node number in Preferences, status line, silent-failure text; headless tests against RetroIO's responder and replayed captures | 3-4 days | No for tests; **yes** for the first real connect (hub + one SINTRAN machine with our node defined and friended) |
| 2 | ND Files window + `NDFILES/NDGET/NDPUT/NDDELETE/NDMACHINES` on both surfaces; tests against RetroIO's `FaServer` | 3-4 days | **Yes**: a SINTRAN version where the COSMOS File User runs (K, per the skill) |
| 3 | HDLC-line transports in the connection window; multicast and network card if wanted | 1 day | Yes (an emulator's HDLC port) |
| 4 | Live test category (like `Hercules`) that connects, logs in, lists, gets and puts against Ronny's machines | 1 day | Yes |

The sizes are my estimate, not measured.

---

## 8. Decisions for Ronny

- **D1 - how RetroTerm speaks XMSG.**
  (a, recommended) RetroTerm runs its own XMSG node in-process with RetroIO's packages (this
  design). Works with only the hub running; one more node number to define on each ND machine.
  (b) RetroTerm becomes a "program" of RetroServer's node over its program port: no node of its own,
  but RetroServer must run, and whether that interface can do TAD is not checked.
  (c) No new code: telnet to libxmsg's `host_tad_telnet` or the XMSGGW board. Terminal only, no file
  window, and needs that program or board running.
- **D2 - node number and link: one per RetroTerm, or one per tab?** Recommended: one node number
  per RetroTerm install (Preferences) and one shared link, so every ND machine needs only one
  DEF-REMOTE/friend entry and terminal and files share it. Per tab would let two tabs look like two
  machines but multiplies the SINTRAN setup.
- **D3 - file window: a new "ND Files" two-pane browser, or one shared "Host Files" window with a
  3270 mode and an ND mode?** Recommended: a new window, because IND$FILE cannot list files and the
  two forms would share almost nothing.

---

## NOT VERIFIED (collected)

- Whether the RetroIO XMSG packages are on the GitHub package feed RetroTerm uses.
- What SINTRAN does with a terminal type other than 0 in the TAD terminal-setup.
- Whether RetroServer's program port can carry a TAD session to a third machine.
- Which SINTRAN versions the test machines run (file access needs the File User; K works per the
  skill), and on which ports they boot with XMSG today.
- That the RetroXmsg runner's asker reached a full login over the hub: stated in RetroIO's code
  remarks, not run by me.
- Where RetroTerm keeps passwords for saved connections.
