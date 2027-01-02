<!-- front -->
# RetroTerm

[![build](https://github.com/RetroCoreLabs/RetroTerm/actions/workflows/build.yml/badge.svg)](https://github.com/RetroCoreLabs/RetroTerm/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/RetroCoreLabs/RetroTerm)](https://github.com/RetroCoreLabs/RetroTerm/releases)
![platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-blue)
[![downloads](https://img.shields.io/github/downloads/RetroCoreLabs/RetroTerm/total)](https://github.com/RetroCoreLabs/RetroTerm/releases)
[![licence](https://img.shields.io/github/license/RetroCoreLabs/RetroTerm)](LICENSE)

**Log in to the computers of the 1970s and 80s from a modern PC, with the screen and keyboard they expect.**

<a href="https://github.com/RetroCoreLabs/RetroTerm/releases/latest"><img src="docs/images/readme/button-download.svg" alt="Download" height="42"></a> <a href="#get-started"><img src="docs/images/readme/button-get-started.svg" alt="Get started" height="42"></a> <a href="#guides"><img src="docs/images/readme/button-guides.svg" alt="Guides" height="42"></a>
<!-- /front -->

RetroTerm as three different terminals: on a Norsk Data machine, on an IBM mainframe and on Linux.

![RetroTerm at work: a NOTIS-BG chart, the PED editor and the LED editor on a TDV 2200, ISPF on an IBM 3279, then htop and Midnight Commander in an xterm.](docs/images/readme/demo.gif)

## Why

A Norsk Data ND-100 or ND-500 does not talk to a PC. It talks to a **Tandberg TDV terminal**. Its operating system, SINTRAN III, relies on that terminal's
function keys, protected fields and national letters. Point an ordinary terminal emulator at one and you get a screen that is almost right, with
the cursor in the wrong place and the keys that matter doing nothing.

RetroTerm is the TDV, done from the manuals. The DEC VT family, the Tektronix 4014 and the IBM 3270 stand beside it, built the same way.

## What you can do

### Work on a Norsk Data machine as its users did

Here a TDV 2200 logs in to SINTRAN III, opens the operating system's own terminal driver in the editor PED, adds a comment and reads the help pages.

![PED showing the terminal driver of SINTRAN III on a TDV 2200, the login, a list of source files, a comment typed in and PED's help pages.](docs/images/readme/sintran.gif)

### Press the keys the PC does not have

The 120-key Tandberg keyboard is on the screen in twelve national layouts, and you can put any of its keys on a PC key. An IBM session gets the IBM keyboard.

![The TDV 2200 virtual keyboard in Norwegian, Swedish, German and US ASCII layouts, then the IBM 3278 keyboard with its colour guide.](docs/images/readme/keyboard.gif)

### See the graphics of the time

Sixel pictures on a DEC VT340, then a space probe's antenna and a world map in the green lines of a Tektronix 4014. ReGIS and the TDV 2200's graphics board work too.

![A Sixel colour wheel and a wire-frame globe on a VT340, then an antenna turning and a world map on a Tektronix 4014.](docs/images/readme/graphics.gif)

### Log in to an IBM mainframe

Here an IBM 3279 on MVS 3.8J goes from the ISPF menu to a program in a library. [The 3270 introduction](docs/IBM3270-INTRODUCTION.md) explains it all to
somebody who has never used one.

![The ISPF menu on MVS 3.8J, a data set list, a member list and an ALGOL program.](docs/images/readme/mainframe.gif)

### Let a script or an AI assistant do the typing

A script sends a line, waits until the answer is on the screen, and decides what to do next. An AI assistant can do the same, because RetroTerm has an MCP server inside:
it opens tabs, types and reads the screen while you watch. Here an assistant has run a script on SINTRAN and opened the protocol monitor beside it.

![A SINTRAN tab after a script ran, with the Protocol Monitor and then the Script Editor beside it.](docs/images/tour/mcp-script-monitor.gif)

### And more

- **Move files** with [Kermit](docs/TOUR.md#kermit-file-transfer-to-sintran) to SINTRAN, or with [IND$FILE](docs/TOUR.md#ibm-host-file-transfer-indfile) to a mainframe.
- **Use it as an ordinary terminal:** [xterm over SSH](docs/TOUR.md#unix-over-ssh-as-an-xterm), or any of ten DEC and xterm types.
- **Look under the hood:** every byte on the line, and a [debugger for the ND-100's operator console](docs/OPCOM-COMMAND-REFERENCE.md).
- **Find, select and copy** in the scrollback, smooth scrolling as on the real screen, and [colour themes](docs/TOUR.md#look-and-feel) from green phosphor to high contrast.
- **See it all** in [the tour](docs/TOUR.md): fourteen short recordings.

## Get started

1. **Download RetroTerm** from the [Releases page](https://github.com/RetroCoreLabs/RetroTerm/releases/latest). There is nothing to install first.

   | Your computer | File | Then |
   |---|---|---|
   | Windows | `RetroTerm-win-x64.zip` | Unpack it and start the program in the folder |
   | Linux | `RetroTerm-linux-x64.tar.gz` | Unpack it and run `./install.sh`. RetroTerm is then in the menu |
   | Mac, Apple silicon | `RetroTerm-osx-arm64.zip` | Drag `RetroTerm.app` into Applications, then run the line below once |
   | Mac, Intel | `RetroTerm-osx-x64.zip` | The same |

   Apple has not checked the Mac program, so macOS must be told to open it: `xattr -dr com.apple.quarantine /Applications/RetroTerm.app`

2. **Connect:** choose Connection, Quick Connect. Type the host, pick the emulator (the kind of terminal the machine expects) and press Connect.

**No old machine at hand?** Start one on your own PC. Follow [the three steps of nd100x](https://github.com/RetroCoreLabs/nd100x#get-started), but start it with
`nd100x --boot=smd --telnet`. When SINTRAN III is running there, connect RetroTerm to `localhost`, port `9000`, as a `TDV2200`. Press Enter, then Esc,
type `SYSTEM` and press Enter twice. There is no password. The `@` is SINTRAN, waiting for you.

## How it works

![You, a script or an AI assistant type in RetroTerm. It draws the terminal and sends the keys over Telnet, SSH, TN3270 or a serial line to a Norsk Data machine, an IBM mainframe, Unix or anything else that expects a VT.](docs/images/readme/how-it-works.svg)

RetroTerm is written in C#. A core with no window in it reads what the machine sends and keeps the screen; the window only draws it. Each terminal claims
just the features it really has, so a machine that asks gets a true answer. [Building RetroTerm](docs/building.md#architecture) has the layers.

## Status

The newest download is version [1.10.26.11](https://github.com/RetroCoreLabs/RetroTerm/releases/tag/v1.10.26.11).

- **Fourteen terminal types, and the IBM 3270.** [The terminals](docs/terminals.md) says what each one does and what it does not.
- **Telnet, SSH, serial and TN3270 connections work.**
- **More than 11,000 automatic tests pass.** Another 654 compare RetroTerm with the firmware of a real TDV 2200/9 S; 77 of them still differ.
- **Newer than the download:** the IBM 1403 line printer and encrypted Telnet are in the source code, and not yet in a release.

### What does not work

- **The VT220 and VT320 do not claim a printer port or national replacement character sets**,
  because they are not built. The DA replies say so.
- **Tektronix 4014 character sizes and the alternate-column text wrap** are not implemented.
- **TDV2200 graphics**: six `ESC "` modes are implemented; the rest are counted, not guessed at.
- **IBM 3270**: built and tested against MVS 3.8J (TK5), and no other system.
- **Linux and macOS are less tried than Windows.** The automatic tests of the window run on Windows only. On Linux the download has been used to log in to SINTRAN III; on a Mac
  nobody has tried it yet.
- **Waiting for a real machine or a person to judge:** mouse reporting driven by a program that actually tracks the pointer, bracketed paste in a real shell, and the
  flagged assumptions in the ND graphics protocol.

Faults and requests are welcome as [GitHub issues](https://github.com/RetroCoreLabs/RetroTerm/issues).

## Guides

| You want to | Read |
|---|---|
| See it at work | [The tour](docs/TOUR.md) |
| Know what every part does | [User guide](docs/user-guide.md) |
| Choose a terminal type | [The terminals](docs/terminals.md) |
| Use an IBM mainframe for the first time | [The 3270 introduction](docs/IBM3270-INTRODUCTION.md) |
| Write scripts, or connect an AI assistant | [MCP and Scripting](docs/MCP-AND-SCRIPTING.md) |
| Know what is in the download and where settings are kept | [What ships with the program](docs/DISTRIBUTION-README.md) |
| Connect to an emulated ND-100's terminal ports | [ND-100 gateway](docs/ND100-GATEWAY.md) |
| Use the operator console of an ND-100 | [OPCOM command reference](docs/OPCOM-COMMAND-REFERENCE.md) |
| Look up a TDV code or key | [TDV modes and reports](docs/TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md), [TDV keyboard reference](docs/TDV-KEYBOARD-COMPLETE-REFERENCE.md) |
| Build it from the source code | [Building RetroTerm](docs/building.md) |
| Test it by hand | [Manual tests](docs/manual-tests/INDEX.md) |

The [documentation site](https://retrocorelabs.github.io/RetroTerm/) has all of this, the old terminal manuals as text you can search, and the description of the code.

## About the terminals

A **terminal** is a screen and a keyboard with no computer of its own: it sends each keystroke
down a line to a machine somewhere else, and draws whatever comes back. From the 1970s to the
early 1990s that was how almost everyone used a computer, and every manufacturer's terminal had
its own set of control codes.

**Tandberg Data**, in Norway, made the **TDV** series for **Norsk Data**, whose ND-100 and
ND-500 minicomputers ran universities, hospitals, banks and defence across Scandinavia. A real ND
machine still expects one on the other end of the line, which is why this project exists.
[The terminals](docs/terminals.md#about-the-tdv-and-vt-terminals) tells about the others too.

## Related projects

| Project | What it is |
|---|---|
| [nd100x](https://github.com/RetroCoreLabs/nd100x) | An ND-100 on your PC or in your browser, for RetroTerm to log in to |
| [RetroCore](https://github.com/RetroCoreLabs/RetroCore) | Emulators of many old machines, with a Norsk Data ND-100 and the TDV 2200 itself among them |
| [NDInsight](https://github.com/RetroCoreLabs/NDInsight) | The manuals and the knowledge about Norsk Data's machines |

## Contributing and licence

See [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how to get a build running, what the code is
expected to look like, and what will get a change sent back. A security problem goes through
[SECURITY.md](.github/SECURITY.md), never a public issue.

Thanks to **Tandberg Data and Norsk Data** for the TDV terminal documentation this is built from, **Digital Equipment Corporation** for the VT terminal
specifications, and **Thomas Dickey** for the xterm documentation and `vttest`.

Most of the code up to spring 2026 was written by hand. Since then AI tools have helped with code, tests and
documentation, and for the last two years with reading scanned manuals, ROMs and chips. [How it is made](https://retrocorelabs.github.io/about/#how-it-is-made).

MIT. See [LICENSE](LICENSE).

### Rights to the manuals

- **The MIT licence covers RetroTerm only.** The manuals in `docs/spec/`, from Norsk Data, Tandberg Data, DEC, IBM, Tektronix and others, are other people's work and are not
  relicensed by this repository.
- **Norsk Data no longer operates, and I do not know who holds the rights to its manuals today.** They are kept so that the terminals can be understood and used. If you hold
  rights to something here and want it removed, open an issue in this repository and it will be taken down.
