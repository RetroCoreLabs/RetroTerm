# ND-100 Gateway WebSocket Protocol

RetroTerm can act as a direct terminal client for the ND-100 emulator via the Gateway WebSocket Protocol. Instead of connecting through an external Node.js gateway server, RetroTerm hosts its own WebSocket listener that the ND-100 emulator connects to.

## Architecture

```
ND-100 Emulator ──WebSocket──▸ GatewayListener (singleton, background)
                                    │
                    routes by identCode
                                    │
                  ┌─────────────────┼─────────────────┐
                  ▼                 ▼                  ▼
          GatewayConnection   GatewayConnection   GatewayConnection
          (identCode=43)      (identCode=44)      (identCode=45)
               │                   │                   │
          TerminalSession     TerminalSession     TerminalSession
               │                   │                   │
          TDV2200Emulator     TDV2200Emulator     TDV2200Emulator
```

### Key Classes

- **GatewayListener** (`src\RetroTerm.Core.Protocols.WebSocket\Gateway\GatewayListener.cs`)
  Singleton WebSocket server. Manages the single emulator WebSocket connection, holds the registered terminal list, and routes messages by identCode.

- **GatewayConnection** (`src\RetroTerm.Core.Protocols.WebSocket\Gateway\GatewayConnection.cs`)
  Per-terminal `IConnection` implementation. Each instance represents a connection to one terminal device (identCode), routed through the shared GatewayListener.

- **GatewaySettings** (`src\RetroTerm.Core.Protocols.WebSocket\Gateway\GatewaySettings.cs`)
  Configuration model (`Enabled`, `Port`). Persisted to `%AppData%\RetroTerm\gateway-settings.json`.

- **GatewayTerminalInfo** (`src\RetroTerm.Core.Protocols.WebSocket\Gateway\GatewayTerminalInfo.cs`)
  Data class for registered terminals (`IdentCode`, `Name`, `LogicalDevice`).

## Configuration

1. Open the **Emulators** tab of Preferences (it was called "Gateway" before 1 December 2026;
   `src\RetroTerm.Desktop\Views\PreferencesWindow.axaml`). The tab is only needed by people who
   run a RetroCore emulator, such as the ND-100 emulator nd100x; everyone else can ignore it.
2. Tick **Let emulators connect**. The port next to it is 8765 unless another program already
   uses that port.
3. The listener starts as soon as the box is ticked.

Settings are persisted to `%AppData%\RetroTerm\gateway-settings.json`.

### Ethernet

Besides terminals and disks, the gateway carries the emulated machine's Ethernet (frame types
`0x30`, `0x31` and `0x32`). Where the machine's network cable goes is set in Preferences >
Emulators > **Network for the emulated machines**. Each choice has a hover tip, and a small
picture under the choices shows where the cable ends:

| Choice on screen | What it is | Spec saved (same grammar as RetroCore) |
|---|---|---|
| No network (cable unplugged) | the machine has no network | `none` |
| Your real network - the machine appears on your LAN like another PC | a real network card through pcap; on Windows needs Npcap and admin rights | `pcap:<adapter>` |
| Join a private network another emulator started | join a TCP/RETH segment, `host:port`; the button **RetroServer's COSMOS hub on this PC** fills in `127.0.0.1:5010` | `tcp:<host:port>` |
| Start a private network other emulators can join | host a TCP/RETH segment on a port; takes any number of machines | `listen:<port>` |
| Private network shared with emulators on this LAN (no setup needed) | a UDP multicast group, `group:port` | `udp:<group:port>` |

The private networks exist because bridging to a real adapter on Windows (Npcap, admin rights,
local network setup) often does not work; a private network needs none of that.

**RetroServer's COSMOS hub.** RetroServer can run a COSMOS Ethernet hub (off by default) on
`127.0.0.1:5010`. It speaks the same RETH bytes, so "Join" reaches it; the button next to the
address box fills that address in, and its hover tip says what it is. The address is kept in one
constant, `EthernetBackendFactory.CosmosHubOnThisPc`, because port 5010 is also the default HDLC
line 0 of nd100x's gateway.js and may move.

**Spec words read from the settings file.** Besides the words above, `hub`, `hub:` and
`hub:<port>` are read as "start a private network" on that port (3094 when none is given), the way
RetroIO spells a hub (`TcpHubBackend.CreateFromSpec` in RetroIO). Before 1 December 2026 a
`hub:` spec was taken as a dial-out to a host called `hub`. **`listen:` differs between the
programs:** in RetroTerm it takes many machines; in RetroIO `listen:<port>` waits for ONE peer and
`hub:<port>` is the many-machine form. The "Start a private network" hover tip says so. One
difference from RetroIO remains: a bad port in `hub:` falls back to 3094 here (RetroTerm never
stops the gateway over a typo), where RetroIO refuses it; and `hub:0` is 3094 here, where RetroIO
lets the system pick a port.

The saved values did not change with the new words: `eth-enabled`, `eth-mapping` and
`eth-target` in `preferences.txt` are written as before, so an older settings file loads
unchanged. "No network" writes `eth-enabled=False` and keeps the last choice and its value.

The Wireshark recording (pcapng) of the machine's network traffic is under **Show advanced
(troubleshooting)**, closed by default.

HDLC frame types (`0x10` to `0x12`) are not implemented. What has and has not
been run against real hardware is listed in `docs\PLAN.md`, section "Gateway Ethernet".

## Connecting

1. Enable the gateway (see above)
2. Start the ND-100 emulator and point it at `ws://localhost:8765`
3. The status bar shows "GW: N terminals" when the emulator connects and registers
4. Open **Connection > Connect...** (or Ctrl+Shift+N)
5. Select **Gateway** protocol
6. Click Connect

The terminal is NOT chosen in the dialog and a saved connection does not remember one. Until
8 October 2026 a gateway connection also stored an ident code and a terminal name that the connect
code never read, and the list printed it as "Gateway identCode 44"; both are gone, and the list now
says just "Gateway". Files saved with the old fields still load.

The choice is made in the terminal after connecting. RetroTerm prints the list the emulator
registered, one numbered line per terminal:

```
  Available terminals:

   1. TERMINAL 12   device 51 [in use]
   2. TERMINAL 13   device 52
   ...
  Select terminal (1-8, Enter=first free, 0=quit):
```

Type the number and Enter, Enter alone for the first free terminal, or 0 to leave. If the connection
has **Auto-connect to first free terminal** ticked (Manage Connections > Protocol), the list is
still printed and RetroTerm connects to the first free terminal itself. The list is exactly what the
emulator registered; RetroTerm adds and removes nothing.

The name is the emulator's own label. **device** is the SINTRAN logical device number, the one
`@WHO` prints, so TERMINAL 12 is device 51. The third number, the ident code, is what travels on the
wire (TERMINAL 12 is 43); `terminal_gateway` and the `GATEWAY` script command show all three.

Each terminal (identCode) supports only one connection at a time, like a physical serial port. A
terminal that is already connected in another tab is marked `[in use]` in the list.

## WebSocket Protocol

The protocol uses a mix of binary and JSON text WebSocket frames. High-frequency terminal I/O uses binary frames for minimal overhead. Infrequent control messages use JSON text frames.

### Binary Frames (high-frequency terminal I/O)

Format: `[type:1 byte][identCode:1 byte][data:N bytes]`

| Type | Direction | Description |
|------|-----------|-------------|
| `0x01` | RetroTerm → Emulator | **term-input** — keyboard data from terminal to host |
| `0x02` | Emulator → RetroTerm | **term-output** — display data from host to terminal |

Example: sending "ABC" (0x41, 0x42, 0x43) to identCode 43:
```
Binary frame: [0x01] [0x2B] [0x41] [0x42] [0x43]
               type   id=43   'A'    'B'    'C'
```

A 100-byte terminal output = 102 bytes on the wire (2-byte header + raw data). No JSON parsing required.

### JSON Text Frames (control messages)

#### Emulator → RetroTerm

**`register`** — Sent after the emulator connects. Lists all available terminal devices.
```json
{
  "type": "register",
  "terminals": [
    { "identCode": 43, "name": "TERMINAL 12", "logicalDevice": 51 },
    { "identCode": 44, "name": "TERMINAL 13", "logicalDevice": 52 }
  ]
}
```

#### RetroTerm → Emulator

**`client-connected`** — Sent when a RetroTerm tab connects to a terminal (establishes carrier).
```json
{
  "type": "client-connected",
  "identCode": 43
}
```

**`client-disconnected`** — Sent when a RetroTerm tab disconnects from a terminal (drops carrier).
```json
{
  "type": "client-disconnected",
  "identCode": 43
}
```

### Connection Rules

- Only **one emulator** can connect at a time. A second WebSocket connection is rejected with close code 4000.
- Each **identCode** supports exactly one active `GatewayConnection` (exclusive access).
- If the emulator disconnects, all active `GatewayConnection` instances are notified and transition to `Disconnected` state.

## Debugging

Open **Connection > Gateway Debug...** to see real-time WebSocket traffic:

- **TX** (teal) — messages sent to the emulator
- **RX** (yellow) — messages received from the emulator
- **EVT** (purple) — lifecycle events (connect, disconnect, registration)

The debug window shows timestamps, message types, identCodes, data sizes, and hex dumps for term-input/term-output data.

## Implementation Details

### No External Libraries
Uses .NET 10 built-in APIs:
- `TcpListener` for TCP accept
- Manual HTTP upgrade handshake (~20 lines)
- `WebSocket.CreateFromStream()` for WebSocket framing

### Thread Safety
- `ConcurrentDictionary<int, GatewayConnection>` for active connections
- `Channel<T>`-based send queue — single dedicated sender loop, multiple writers from any thread (WebSocket does not support concurrent `SendAsync`)
- `lock` around terminal list and emulator socket access
- All UI events dispatched to Avalonia's `Dispatcher.UIThread`

### Connection Factory Bypass
`GatewayConnection` needs a reference to the live `GatewayListener` singleton, so it cannot be created through the reflection-based `ConnectionFactory`. Instead, `MainWindow.ConnectGatewayAsync` creates the connection directly.

## Status Bar

The status bar shows gateway state in the rightmost column:
- **GW: :8765** — listening but no emulator connected
- **GW: 5 terminals** — emulator connected with 5 registered terminals

## Tests

40 unit tests in `src\tests\RetroTerm.Tests\Gateway\` (counted 29 September 2026), plus 4 in
`src\tests\RetroTerm.Tests\Commands\GatewayCommandTests.cs` for the GATEWAY script and MCP command:
- `GatewayListenerTests` — listener lifecycle, register parsing, message routing, exclusive emulator connection
- `GatewayConnectionTests` — IConnection lifecycle, client-connected/disconnected messages, exclusive access, send/receive, emulator disconnect handling
- `GatewayEthernetTests` — the RETH handshake and length prefix, the mapping spec and its backend factory, a hub and client carrying a frame between them
- `GatewaySettingsTests` — default values, data storage

Run with:
```powershell
dotnet test src\tests\RetroTerm.Tests\RetroTerm.Tests.csproj --filter "FullyQualifiedName~Gateway"
```
