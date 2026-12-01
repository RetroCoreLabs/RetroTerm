# Ethernet and XMSG through the gateway - what really happens on the wire

Written 1 December 2026, to answer one question from Ronny: *what does each "Network for the
emulated machines" choice on the Preferences > Emulators tab actually do, and is it what ND-100 /
XMSG / COSMOS networking needs?*

Everything below was read from the code in four repositories (this one, RetroCore, RetroIO with
RetroServer, and nd100x) and from the XMSG notes kept with the user's Claude skills. Nothing was
run. Each claim carries a file and line. Where a claim was NOT checked in code, it says so.

Words used here:

- **Frame** - one Ethernet packet: destination address, source address, type/length, data.
- **Segment** - a piece of Ethernet cable. Every machine on it hears every frame.
- **Hub** - a box that repeats every frame from one port to all the other ports. In software:
  a program that listens on a TCP port, and repeats every frame it gets from one connected
  program to all the others.
- **RETH** - the small TCP format all our programs use to carry Ethernet frames: first five
  bytes `R E T H <version>` from each side, then each frame as a 2-byte length and the frame.
- **pcap** - a driver (Npcap on Windows) that lets a program send and receive raw frames on a
  real network card.
- **XMSG** - Norsk Data's message system between SINTRAN machines. **COSMOS** is the network
  product built on it. XMSG travels over an HDLC line or over Ethernet.
- **HDLC** - a point-to-point serial line protocol. One cable, exactly two ends.

---

## Three different jobs - keep them apart

| Role | What it is | Exists in RetroTerm today? |
|---|---|---|
| **1. The emulator's network** | The emulated machine's Ethernet card must reach some network: a real or loopback adapter (pcap), a hub, multicast. That is the emulator's own job. | **Yes, as a stand-in.** The Emulators-tab Ethernet choices ARE role 1: RetroTerm acts as the network cable for a machine that is attached over the WebSocket gateway (frames 0x30/0x31 in, `GatewayEthernetBridge` out to one backend). Nothing else in RetroTerm uses them. |
| **2. RetroTerm as a terminal to an ND machine over XMSG** | RetroTerm itself speaking XMSG (TAD, "connect-to" a terminal) to an ND machine, either in raw Ethernet frames or through an XMSG hub (COSMOS hub TCP 5010) or an HDLC-over-TCP line. | **No.** A search of `src/` for `xmsg`, `TAD` and `connect-to` finds nothing outside tests. RetroTerm reaches ND machines only by telnet/SSH/serial and through the WebSocket gateway's terminals. |
| **3. The WebSocket gateway (8765)** | The browser or nd100x emulator dials RetroTerm so RetroTerm can serve its terminals and disks. | **Yes.** `GatewayListener`, `docs/ND100-GATEWAY.md`. Totally separate from roles 1 and 2; role 1 only rides on it because the attached emulator has no network of its own. |

Role 1 and role 3 are tied together today only because a browser emulator cannot open a socket
or a network card itself, so it hands its frames to whatever it is attached to. A native
emulator (RetroCore `--net=`, nd100x `--eth0=`) does role 1 by itself and never needs RetroTerm
for it.

Role 2 is what Ronny describes as "a connection type of its own", and the code agrees: it is a
protocol RetroTerm would speak as a client, like telnet - not a property of the installation.
Pieces that exist elsewhere and could be used: RetroIO has TAD decoding
(`RetroIO: src/RetroIO.Protocols.Xmsg/src/SubProtocol/TadChain.cs:13-20`), an XMSG node and
the COSMOS hub. The XMSGGW board already offers this idea in hardware: telnet on port 23, then
`CONNECT` to a SINTRAN machine (skill `hdlcgw`, SKILL.md lines 21-24, 204). Whether RetroIO
has a ready "terminal over XMSG" client was NOT checked (no telnet front end was found in the
`RetroIO.Protocols.Xmsg*` projects by a name search, which proves little).

---

## (a) The plain answer

**Ronny's picture is right in its main point and wrong in one detail.**

Right: RetroTerm itself does not need any of this to reach a network. Telnet and SSH from
RetroTerm go through Windows like any program. The Emulators-tab network choice is only for the
*emulated machine's own network card* - the frames the guest SINTRAN puts on its Ethernet.

Right: an emulated ND machine running COSMOS/XMSG over Ethernet needs its frames to reach the
other ND machines' frames. That is a shared *segment*, and RetroTerm offers four ways to make one.

The detail: the "gateway" in "Ethernet either direct or via a gateway" is, in every one of our
programs, **a TCP hub speaking RETH**. It is not a TCP connection to a "server" that understands
XMSG. The hub only copies frames; it knows nothing about ND. There is no "UDP to a server" mode
anywhere - UDP is only used as a multicast group (no server at all).

What each choice does on the wire (verified from code, section (b) has the detail):

| Choice on screen | Saved as | On the wire | Who is server | Who is client |
|---|---|---|---|---|
| No network | `none` | nothing; frames are dropped | - | - |
| Your real network | `pcap:<adapter>` | raw frames on a real network card, no wrapper | - | - |
| Join a private network another emulator started | `tcp:<host>:<port>` | TCP, RETH format | the other program (a hub) | RetroTerm dials out |
| Start a private network other emulators can join | `listen:<port>` | TCP, RETH format | RetroTerm (a hub, any number of members) | the others dial in |
| Private network shared with emulators on this LAN | `udp:<group>:<port>` | one UDP multicast datagram per frame, no wrapper | none | none (everyone joins a group) |

**Which ones ND / XMSG / COSMOS traffic needs:**

- **To talk to RetroServer's COSMOS Ethernet hub (TCP 5010):** "Join a private network",
  target `127.0.0.1:5010`. That hub speaks RETH and accepts a member of version 1, which is
  what RetroTerm sends. (Read in code on both sides; **never run** between RetroTerm and that
  hub.)
- **To put two or more emulated ND machines on one segment with nothing else running:**
  "Start a private network" on one side, "Join" on the others - or multicast on one LAN.
- **To reach a real ND machine with a real Ethernet card, or a real PC on the LAN:** "Your real
  network" (pcap). Never run from RetroTerm.
- **XMSG over an HDLC line is NOT carried by RetroTerm at all.** The gateway frame types for
  HDLC (`0x10`, `0x11`, `0x12`) exist in nd100x's own gateway and in the browser emulator, and
  are not implemented in RetroTerm. A guest whose COSMOS link is an HDLC line gets nothing
  through RetroTerm today.

---

## (b) Every transport found

### b1. The gateway WebSocket itself (emulator <-> RetroTerm)

```
 emulated ND-100 (browser nd100x, or native)        RetroTerm
 ------------------------------------------  WS   -------------------------
   terminals 0x01/0x02, disks 0x20-0x23   ------>  GatewayListener :8765
   Ethernet  0x30 (to guest) 0x31 (from guest)      |
             0x32 (link up/down)                    +-> GatewayEthernetBridge -> one backend
   HDLC      0x10 / 0x11 / 0x12        (not handled in RetroTerm)
```

- The emulator is the WebSocket client; RetroTerm listens (`docs/ND100-GATEWAY.md` lines 1-19).
- Ethernet frame from the guest: `[0x31][segment][len hi][len lo][frame]`; RetroTerm reads it
  at `src/RetroTerm.Core.Protocols.WebSocket/Gateway/GatewayListener.cs:1336-1356` and passes
  it to the bridge (`Gateway/Ethernet/GatewayEthernetBridge.cs:113-137`).
- Frame to the guest: `[0x30][segment][len][frame]` (`GatewayEthernetBridge.cs:156-163`).
- Link state: `[0x32][segment][1 or 0]` (`GatewayEthernetBridge.cs:185-190`).
- Same three formats in nd100x's gateway: `tools/nd100-gateway/gateway.js:360-376` (0x31),
  `:609-632` (0x30, 0x32).
- HDLC formats, nd100x only: `[0x10][channel][len][data]` to the guest (`gateway.js:591-597`),
  `[0x11][channel][len][data]` from the guest (`gateway.js:377-386`), `[0x12][channel][present]`
  carrier (`gateway.js:665-670`). RetroTerm: "HDLC frame types (`0x10` to `0x12`) are not
  implemented" (`docs/ND100-GATEWAY.md:72`, `docs/PLAN.md:356`).
- **Difference, VERIFIED:** RetroTerm has ONE Ethernet backend for all segments
  (`GatewayEthernetBridge.cs:33`, one `_segment` at `:34`); gateway.js keeps one member set per
  segment number (`gateway.js:139`).

### b2. RETH over TCP - joining a segment ("Join")

```
 RetroTerm (client)                          hub or peer (server)
   RethTcpBackend  --- TCP connect --->      nd100x gateway.js :3094
   writes "RETH" 01                          RetroServer XMSG hub :5010
   reads  "RETH" vv                          RetroCore / RetroIO hub:PORT or listen:PORT
   then [u16 len][frame] both ways           another RetroTerm "listen:"
```

- Spec `tcp:host:port` or `host:port` -> `RethTcpBackend` (`Gateway/Ethernet/EthernetBackendFactory.cs:86-100`).
- Default if no target: `tcp:127.0.0.1:3094` (`Gateway/EthernetMappingSpec.cs:43`).
- Handshake: both sides write 5 bytes then read 5 (`Gateway/Ethernet/RethProtocol.cs:19-23`,
  `RethTcpBackend.cs:166-178`). Any version byte is accepted (`RethProtocol.cs:59-80`).
- Frames: 2-byte big-endian length, then the frame without checksum; length must be 1..2048,
  otherwise the link is dropped and redialled (`RethProtocol.cs:20, 43-45`; `RethTcpBackend.cs:180-206`).
- Redials every 2 seconds after a drop (`RethTcpBackend.cs:27, 122-162`).
- Tested once against a live nd100x gateway.js: handshake accepted, a 60-byte frame arrived
  byte for byte at another member (`docs/PLAN.md` section "Gateway Ethernet", lines 345-347).
  That is the only run recorded.

### b3. RETH over TCP - hosting a segment ("Start a private network")

```
          other emulator A --\
          other emulator B ---+--> RetroTerm RethHubBackend :3094 (listens)
          relay / RetroCore --/            |
                                           +--> the guest behind the gateway WebSocket
   a frame from one member goes to every OTHER member and to the guest;
   a frame from the guest goes to every member
```

- Spec `listen:<port>` or `tcp-listen:<port>` -> `RethHubBackend` (`EthernetBackendFactory.cs:76-84`).
- Listens on all addresses (`RethHubBackend.cs:77`), any number of members (`:31-32, 171-204`),
  never sends a frame back to its sender (`:139-159, 237-244`).
- If the port is taken it reports itself inactive and the guest sees a dead link (`:81-88`).
- **Difference from the other programs, VERIFIED in code:** in RetroTerm `listen:` is a HUB
  (many members). In RetroIO, `listen:` is a point-to-point link that takes ONE peer at a time
  (`RetroIO: src/RetroIO.Network.Ethernet/src/Links/TcpLinkBackend.cs:9-28`,
  `src/RetroIO.Protocols.Xmsg.Ethernet/src/EthernetBackendFactory.cs:28`); a hub there is spelt
  `hub:<port>` (`TcpHubBackend.cs:9-28`). nd100x also reads `listen:` as a listening link
  (`nd100x: src/devices/ethernet/net/eth_net.c:214-234`); whether it takes one peer or many was
  NOT checked past that parser.
- **Gap, VERIFIED by reading the parser:** RetroTerm does not know `hub:`. Typed into the
  target, `hub:3094` falls through to the "host:port" branch and becomes a dial-out to a host
  called `hub` (`EthernetBackendFactory.cs:86-96`). The screen never writes `hub:` itself, so
  this only bites a hand-edited settings file or a spec copied from RetroCore.

### b4. UDP multicast ("Private network shared with emulators on this LAN")

```
  RetroTerm --\                        /-- another emulator
               >-- UDP 239.3.9.4:3094 <
  RetroCore --/   (one frame = one     \-- nd100x
                   datagram, TTL 1)
```

- Spec `udp`, `udp:<port>`, `udp:<group>:<port>` (`EthernetBackendFactory.cs:56-74`); default
  group `239.3.9.4`, port 3094 (`UdpEthernetBackend.cs:35`, `RethProtocol.cs:48`).
- Joins the group, TTL 1 so it never leaves the local network, loopback on so two programs on
  one PC hear each other (`UdpEthernetBackend.cs:78-85`).
- Drops frames whose source address is the guest's own (`UdpEthernetBackend.cs:193, 202-219`).
- No server, no client: every member sends to the group. Same bytes as RetroIO
  (`RetroIO: src/RetroIO.Network.Ethernet/src/Links/EthernetLinkWire.cs:27-29`).
- **Never run** (`docs/PLAN.md:353-354`).

### b5. pcap - a real network card ("Your real network")

```
  guest frames  --> RetroTerm PcapEthernetBackend --> Npcap --> real network card --> LAN
```

- Spec `pcap:<index or part of the name>` (`EthernetBackendFactory.cs:50-54`); an empty name
  means no network (`EthernetMappingSpec.cs:42`).
- Opens the card in promiscuous mode and sends raw frames (`PcapEthernetBackend.cs:151, 201`).
- **Never run** - needs Npcap and admin rights (`docs/PLAN.md:350-352`).
- Two traps found on the RetroCore side with real traffic, which RetroTerm will meet too (NOT
  VERIFIED in RetroTerm, nothing has been run): Npcap does not hand injected frames to the PC's
  own TCP/IP stack, and checksum offload on the card makes the guest see bad checksums on frames
  from the PC (skill `nd-ethernet-ii`, SKILL.md section 8g2, lines 542-600).

### b6. RetroServer's COSMOS Ethernet hub (TCP 5010)

```
  ND machine A (RetroCore --net=tcp:127.0.0.1:5010) --\
  ND machine B (nd100x --eth0=tcp:...:5010)          ---+--> RetroServer XMSG hub :5010 --uplink--> another hub
  RetroServer's own XMSG node (tcp:127.0.0.1:5010)  --/     (RETH; version 1 = machine, 2 = hub)
```

- It is RetroIO's `HubServer`, run inside RetroServer (`RetroIO: src/RetroIO.Protocols.Xmsg.Hub/src/HubServer.cs:17-68`;
  `RetroServer: src/RetroServer.Service/Program.cs:364-370`).
- Same RETH bytes as everything above (`HubServer.cs:38-42, 73`); hello version 1 = a machine,
  2 = another hub whose frames carry loop-stopping markers (`HubServer.cs:44-58, 78, 83`).
- Off by default, port 5010, listens on 127.0.0.1 only until changed, optional uplink to
  another hub (`RetroIO: src/RetroIO.Server.Hosting/src/Configuration/XmsgHubServerConfiguration.cs:29-45`).
- RetroServer's own XMSG node joins it as `tcp:127.0.0.1:5010` by default
  (`XmsgNodeServerConfiguration.cs:54-56`).
- What travels inside each RETH frame, from captures: an 802.3 frame whose MAC carries the ND
  node number (`08:00:26:64:00:00` = node 100), then the ND link header `a8 a8 03 0b`, then the
  SINTRAN header `21 13 ...` and the XMSG message (skill `xmsg-decode`, SKILL.md lines 41-67).
- RetroCore's live test of joining it: `Emulated.Tests/ND100/Nd100EthernetIIHleHubJoinTests.cs:19-22, 101-113`.

**So the "COSMOS Ethernet hub" is not a different kind of thing.** It is a RETH hub like
RetroTerm's own "Start a private network", with a frame list, a capture file and hub-to-hub
uplinks added. RetroTerm's "Join" can reach it.

### b7. XMSG over HDLC carried over TCP

```
  nd100x native:   --hdlc=N:PORT      (nd100x listens)   <--TCP-->  peer dials in
                   --hdlc=N:HOST:PORT (nd100x dials out) <--TCP-->  peer listens
  bytes on TCP:    7E | stuffed( address control info FCS ) | 7E   - a raw HDLC line
  peers:           another nd100x, RetroCore, RetroServer's XMSG node (tcp_client / tcp_server),
                   the HDLCGW board / hdlc-gateway-tool (TcpClient role) for a REAL ND line
```

- nd100x options: `nd100x: src/frontend/nd100x/config.c:1450-1452`; default port 1362
  (`src/devices/hdlc/hdlc_constants.h:52`).
- Byte format on the line: skill `xmsg-decode`, SKILL.md lines 69-74.
- Point-to-point: exactly two ends.
- RetroServer's XMSG node can be either end: `RetroIO: src/RetroIO.Protocols.Xmsg.Hosting/src/FileSources/CosmosLinkSettings.cs:135-142`.
- The real hardware path: an ND-100 HDLC card -> the HDLCGW/XMSGGW board -> TCP -> an
  emulator's HDLC port (skill `hdlcgw`, SKILL.md lines 12-29, 179-192).

### b8. HDLC through the browser gateway (nd100x gateway.js)

```
  browser nd100x --WS 0x11--> gateway.js --TCP :5010 (HDLC-0)--> one HDLC peer
                 <--WS 0x10--            <--
                 <--WS 0x12 (carrier)--
```

- gateway.js listens one TCP port per HDLC channel, default channel 0 on **5010**
  (`nd100x: tools/nd100-gateway/gateway.conf.json`, "hdlc" entries; `gateway.js:845-894`).
- One client per channel; a second one replaces the first (`gateway.js:855-864`;
  `tools/nd100-gateway/README.md:120-121`).
- TCP data is handed to the guest as it arrives, one chunk per `0x10` message, no framing
  added (`gateway.js:869-871`). So the guest's HDLC code sees the raw `7E ... 7E` stream.
  (That the bytes are the 7E-stuffed stream is from the skill, NOT VERIFIED in the wasm code.)
- **PORT CLASH, VERIFIED in the two config files:** nd100x gateway.js puts HDLC channel 0 on
  TCP 5010, and RetroServer puts its Ethernet hub on TCP 5010. Same number, two unrelated
  protocols. Both cannot run on one PC with their defaults.

### b9. nd100x gateway.js Ethernet segment (TCP 3094)

- One RETH hub per configured segment, default segment 0 on port 3094 (`gateway.conf.json`,
  "ethernet"; `gateway.js:918-1000`).
- Can also put the PC's own network stack on that segment through a Linux TAP device, by
  running `tools/reth-tap` as one more member (`gateway.js:1020-1056`).

### b10. Other spec words RetroCore/RetroIO have and RetroTerm does not

RetroCore's `--net=` list: `nat | pcap | pcap:<...> | select[:<prefix>] | tcp:<host>:<port> |
<host>:<port> | listen[:<port>] | hub[:<port>] | udp[:<group>][:<port>] | tap:<name>`
(`RetroCore: Emulated.HW/Common/Network/LanceHostLink.cs:81-84`). RetroCore now hands these to
RetroIO's backends (`LanceHostLink.cs:170-195`). RetroTerm has none of `nat`, `select`, `hub`,
`tap`, nor `pcap` with no adapter. `nat` (a built-in address translator so the guest reaches the
internet with no Npcap) was not read further.

---

## (c) What RetroTerm supports today and what is missing

| Thing | State | Evidence |
|---|---|---|
| Ethernet frames between guest and RetroTerm (0x30/0x31/0x32) | built | `GatewayListener.cs:1336-1356`, `GatewayEthernetBridge.cs` |
| Join a RETH hub (nd100x 3094, RetroServer 5010, RetroCore) | built; run once against nd100x only | `RethTcpBackend.cs`; `docs/PLAN.md:345-347` |
| Host a RETH hub | built; same handshake as the others | `RethHubBackend.cs` |
| Multicast | built, never run | `docs/PLAN.md:353-354` |
| Real card (pcap) | built, never run | `docs/PLAN.md:350-352` |
| More than one guest segment at once | missing; one backend for all | `GatewayEthernetBridge.cs:33-34` |
| `hub:` spelling | built 1 December 2026: `hub`, `hub:` and `hub:<port>` start a hub, as in RetroIO (bad port falls back to 3094 instead of being refused) | `EthernetBackendFactory.cs`, `GatewayEthernetTests.Factory_EachSpecWordGivesItsPortAndHost` |
| `nat`, `tap`, `select` | missing | `EthernetBackendFactory.cs` |
| `listen:` meaning the same as in RetroIO / RetroCore | differs: hub here, one peer there. Kept; the "Start a private network" tip now says it takes many machines and that RetroIO's `listen:` takes one (1 December 2026) | b3 above |
| One-click target for RetroServer's COSMOS hub | built 1 December 2026: a button beside the Join address fills in `127.0.0.1:5010`, from one constant `EthernetBackendFactory.CosmosHubOnThisPc`; never run against a live RetroServer hub | `PreferencesWindow.axaml`, `PreferencesEmulatorsTabTests.TheCosmosHubButtonFillsTheJoinAddress` |
| HDLC frame types 0x10/0x11/0x12 | missing | `docs/ND100-GATEWAY.md:72`, `docs/PLAN.md:356` |
| HDLC-over-TCP to a peer (listen or dial) | missing | nothing in `Gateway/` handles it |

---

## (d) Where each role should live, and options for Ronny

Proposed placement (all options below share it):

- **Role 3 (WebSocket gateway)**: stays in Preferences > Emulators, top block "Let emulators
  connect", port 8765.
- **Role 1 (the emulator's network)**: stays in Preferences > Emulators, but under a heading
  that says whose network it is, e.g. "Network cable for an emulator attached here (only for
  browser emulators; a native emulator sets its own)". HDLC lines for the attached emulator, if
  ever added, go in the same block.
- **Role 2 (terminal over XMSG)**: a NEW connection type in Manage Connections, beside Telnet
  and SSH: "ND machine over XMSG (COSMOS)". Its fields: how to reach the XMSG network (join a
  COSMOS hub at host:port, default 127.0.0.1:5010; or an HDLC line over TCP, dial or listen),
  this terminal's node number, and the target machine name/number. Not in Preferences.

Options for the Emulators tab (role 1) itself:

**Option 1 (Recommended): keep the five Ethernet choices, add a named COSMOS hub shortcut, fix
the two spelling gaps.** The "Join" choice gets a one-click target "RetroServer's COSMOS hub on
this PC (127.0.0.1:5010)". `hub:` is accepted, and `listen:` is documented as "many machines".
Cost: small. Downside: still no HDLC, so a guest whose XMSG link is an HDLC line cannot use
RetroTerm.

**Option 2: Option 1, plus HDLC lines.** A second block "Serial lines (HDLC) for the emulated
machines": per channel, "not connected", "wait for a machine to dial in on port N", or "dial
out to host:port". RetroTerm carries `0x10/0x11/0x12` exactly as gateway.js does. Then a browser
nd100x behind RetroTerm can reach RetroServer's XMSG node, another nd100x, or a real ND machine
through the HDLCGW board. Cost: a new protocol path and tests; must not default to port 5010
(clash with the COSMOS hub). Upside: RetroTerm becomes a full replacement for gateway.js.

**Option 3: rename only, no new function.** Replace the screen words with ones that say who
dials whom: "Dial out to a network hub (host:port)", "Be the network hub (others dial in on
port N)", "Real network card", "Local multicast group", "No network". Cost: words only.
Downside: the HDLC gap and the `hub:` / `listen:` differences stay.

**Option 4: remove "Start a private network" and point people at RetroServer's hub.** One hub
product instead of two. Downside: a user then needs RetroServer running to link two emulators,
and this removes a working feature - so per the house rule this is only for Ronny to choose.

Role 2 is a separate, larger decision: build the "ND machine over XMSG" connection type (using
RetroIO's XMSG pieces), or leave it to the XMSGGW board / RetroServer and keep RetroTerm on
telnet. Nothing of it exists today.

Not offered, because it does not exist anywhere in the code read: "UDP to a server". The only
UDP mode in every program is a multicast group.

---

## NOT VERIFIED (collected)

- Nothing above was run. RetroTerm's Join was proven once against nd100x gateway.js
  (`docs/PLAN.md:345-347`); against RetroServer's hub, pcap and multicast it never was.
- Whether nd100x's own `listen:` takes one peer or many: only its parser was read.
- That the bytes gateway.js passes in `0x10/0x11` are the 7E-stuffed HDLC stream: from the
  `xmsg-decode` skill, not from the wasm code.
- What `nat` and `select` do in RetroIO: not read.
