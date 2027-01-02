# User guide

Everything RetroTerm can do, in short, with links to the details. [Back to the front page](https://github.com/RetroCoreLabs/RetroTerm#readme)

![RetroTerm on Windows showing its welcome screen: the RETROTERM banner in green block letters, the list of emulated terminals, protocols, graphics and features, and the build stamp.](images/welcome-screen.png)

## Why it exists

A Norsk Data ND-100 or ND-500 does not talk to a PC. It talks to a **Tandberg TDV terminal** -
a TDV2200, a TDV2215, a TDV1200 - and SINTRAN III's screen handling, its function keys, its
protected fields and its national character sets all assume one is on the other end of the
line. Point an ordinary terminal emulator at one and you get a screen that is almost right, with
the cursor in the wrong place and the keys that matter doing nothing.

RetroTerm is the TDV, done from the manuals. The escape sequences, the 120-key keyboard with
its twelve national layouts, the smooth-scroll modes, the message LEDs. Beside it sit the DEC
VT family and the Tektronix 4014, built the same way - from the specification, with the test
that proves each claim, and without claiming the features a real one did not have.

It is also built to be **driven**. Every running RetroTerm hosts an MCP server, so an LLM can
open a session, type, and wait on the **rendered screen** instead of guessing at a byte stream;
and the same commands are a script language, a console, and a generated help page, because
each one is written once.

## What you can use it for

- **Log in to a real Norsk Data machine** over Telnet, SSH or a serial line, with the
  terminal SINTRAN expects - TDV2200, TDV2215 or TDV1200 - and a keyboard that sends what the
  TDV keys sent.
- **Use it as an ordinary VT** against anything else: VT52, VT100, VT102, VT220, VT240,
  VT320, VT340, VT420, xterm and xterm-256color, selectable per connection.
- **Draw**: Tektronix 4014 storage-tube graphics, ReGIS, Sixel, and the Norsk Data TDV2200
  graphics planes.
- **Automate a session**: `.rts` scripts with SEND, WAITFOR on the rendered screen, variables,
  branches and retries - run from the IDE-style editor, the console, or on connect.
- **Let an LLM run the terminal**: the MCP server on `http://127.0.0.1:5715/mcp` exposes
  every command as a tool, including Kermit transfers, the protocol trace, the OPCOM debugger
  and the ND-100 gateway.
- **Transfer files with Kermit**, trace the protocol with unique log ids, and debug an
  ND-100 through OPCOM - registers, memory, CPU control, boot.

![RetroTerm at work, recorded live: a NOTIS-BG chart on a TDV 2200, LED editing PLANC on the ND-500, Unix tools in an xterm, TSO and ISPF on an IBM 3279, and a Kermit transfer to SINTRAN III.](images/hero.gif)

More in [the tour](TOUR.md).

## Keyboard, connections, and the rest

- **Virtual keyboard**: 120+ key TDV keyboard with 12 national layouts (ND-246), and a key
  binding system that maps any PC key combination to any TDV key. Keyboard → Key Reference
  lists what every PC key sends, generated from the same table the keyboard uses.
- **Backspace**: a TDV sends DEL, which SINTRAN erases on, and the PC Left arrow sends BS (cursor
  left only) - the same shared PC key map as ndterm and the RetroCore TDV 2200. A VT sends BS.
  A TDV is 80 by 25 and a VT 80 by 24, wherever the type is picked.
- **Connections**: Telnet (RFC 854, with NAWS and TERMINAL-TYPE negotiation), SSH (password
  authentication, host key verification on first use), and a serial port.
- **Text**: selection by character, word, line or rectangle; scrollback search with regular
  expressions (F3 / Shift+F3); copy and paste with control characters stripped.
- **Smooth scrolling**: the TDV STEP and SMOOTH modes (NDSSM).

![The TDV 2200 virtual keyboard, Norwegian NOTIS layout: every key drawn as a button with the PC key it is bound to, the function key rows, the editing block, the numeric pad and the status lamps.](images/virtual-keyboard.png)

## Automation: MCP and scripting

- **MCP server**: every running RetroTerm hosts one on `http://127.0.0.1:5715/mcp`. An LLM
  such as Claude Code can open sessions as visible tabs, type commands, and wait for prompts on
  the **rendered screen** instead of guessing at the raw byte stream.
- **Script language** (`.rts`): SEND (verbatim; `\r \n \t \e \xHH \NNN` escapes), SENDRAW,
  SENDKEY, WAITFOR / WAITIDLE (rendered-screen matching, all times in **milliseconds**),
  variables with IF/ELSE, LABEL/GOTO/GOSUB, `ontimeout=` retry loops, `into=` capture - and a
  stop-on-failure runner that hands the live session back for interactive debugging.
- **One command, four places**: each command is a script verb **and** a console command **and** an MCP
  tool **and** its own generated help. Add a class once; it appears everywhere.
- **Beyond the terminal**, MCP and scripts also drive stored connections (CONNECT, CONNSAVE),
  Kermit transfers (SENDFILE, RECEIVEFILE), the protocol monitor with unique incremental log
  ids (TRACESTART, TRACEREAD `sinceid=`), the OPCOM debugger (registers, memory, CPU control,
  boot), TDV keyboard bindings (KEYBIND) and the ND-100 gateway (GATEWAY).
- **Tools**: View → Script Editor (syntax highlighting, live validation, generated help panel,
  per-tab run target), Script Console, MCP Log. Scripts can auto-run on connect and disconnect
  per stored connection.
- The setup, the full tool list and the language reference are in
  **[MCP and Scripting](MCP-AND-SCRIPTING.md)**.

## Using the MCP server

- **Transport**: streamable HTTP at `http://127.0.0.1:5715/mcp`, listening on 127.0.0.1 only.
  On by default; File → Preferences... → MCP tab turns it off or changes the port, from the
  next start. If two copies of RetroTerm run, only the first one gets the port.
- **Claude Code**: `claude mcp add --transport http retroterm http://127.0.0.1:5715/mcp`
  (add `--scope user` for every project), then `/mcp` to see it connected.
- **Claude Desktop, VS Code, Cursor and other clients**: the configuration for each is in
  [MCP and Scripting, section 1.1](MCP-AND-SCRIPTING.md#11-connecting-a-client). Claude
  Desktop needs a small bridge program, because it only starts stdio servers.
- **54 tools**: six hand-written ones (`terminal_open`, `terminal_close`, `terminal_list`,
  `terminal_build`, `terminal_run_script`, `terminal_scripts`) and one `terminal_<name>` tool for
  each of the 48 script commands. Every tool is listed with its arguments in
  [section 1.2](MCP-AND-SCRIPTING.md#12-the-tools).
- **The program**: the published exe is `RetroTerm.Desktop.exe`; `src\tools\build-release.bat` writes it
  to `src\publish\`.
