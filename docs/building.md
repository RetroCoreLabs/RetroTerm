# Building RetroTerm

From the source code to a running program, and how the code is laid out. [Back to the front page](https://github.com/RetroCoreLabs/RetroTerm#readme)

## Prerequisites

| # | Requirement | Needed for | How to check |
|---|---|---|---|
| P1 | The .NET SDK. The projects target .NET 10; the build here runs on SDK 10.0.401 | Everything | `dotnet --info` |
| P2 | A Windows desktop session for the tests | The UI tests target `net10.0-windows`; the application itself also publishes for Linux and macOS, see Current limitations | Not usable over a plain SSH session |
| P3 | Something to connect to | Anything useful | `src/tests/RetroTerm.TestServer` is included for exactly this |

## Quick start

```powershell
# from the repository root
dotnet build src\RetroTerm.slnx -nodeReuse:false
dotnet run --project src\RetroTerm.Desktop\RetroTerm.Desktop.csproj
```

Then Connection → Manage Connections, pick a terminal type, and connect. If you have no host
to hand, start the included test server first and connect to it:

```powershell
dotnet run --project src\tests\RetroTerm.TestServer\RetroTerm.TestServer.csproj
```

Once `src\tools\build-release.bat` has produced `src\publish\`,
`src\tools\start-retroterm-with-testserver.bat` starts both published executables in one step -
the test server on port 8080, then the client. What ships with the exe, and how to point an MCP
client at it, is in [`docs/DISTRIBUTION-README.md`](DISTRIBUTION-README.md).

## Building from source

```powershell
# build, then run every test
dotnet build src\RetroTerm.slnx -nodeReuse:false
dotnet test  src\RetroTerm.slnx -nodeReuse:false

# one test category
dotnet test --filter "FullyQualifiedName~TDV2200"

# a self-contained Windows x64 build of the client and the test server, into src\publish\
src\tools\build-release.bat
```

> [!IMPORTANT]
> Pass `-nodeReuse:false` on every `dotnet build` and `dotnet test`. Node reuse is on by
> default and leaves MSBuild worker processes behind that hold a lock on the output DLL; the
> next build then quietly keeps the old binary, and **the tests report green against stale
> code**.

## Architecture

```
+-------------------------------------------+
|  Desktop UI (Avalonia)                    |  src\RetroTerm.Desktop (net10.0)
+-------------------------------------------+
|  Protocol Layer (Telnet, SSH, serial,     |  src\RetroTerm.Core.Protocols.* (netstandard2.1 / net10.0)
|  Kermit, WebSocket, telnet server)        |
+-------------------------------------------+
|  Core Emulation Layer                     |  src\RetroTerm.Core (netstandard2.1)
|  (Buffer, Parser, Emulators)              |
+-------------------------------------------+
```

1. **Zero-allocation parsing**: `ReadOnlySpan<byte>` for escape sequences, no LINQ, no `foreach`.
2. **Layered**: Core → Protocols → UI, strict dependency direction.
3. **Two font renderers**: `BitmapFontRenderer` draws the TDV2200's ROM font, `SystemFontRenderer` the rest.
4. **Built from parts**: the TDV emulators are put together from component classes - `ProtectedAreas`, `WorkAreas`, `MessageLEDs` and so on.

The list of terminal types in the Manage Connections window is read from `EmulatorFactory.AvailableEmulators`, never typed in.
`TerminalTypeIsSelectableTests` fails if the dialog and the factory ever disagree.

## Which system runs which tests

The workflow builds a self-contained binary for Linux x64 and for
macOS on Intel and on Apple silicon on each platform's own runner, and runs the one test suite
with no Windows dependency there, the Kermit suite. The headless UI suite targets
`net10.0-windows`. The whole solution builds with no warnings. The routine test run leaves out the slow fuzz test, the live TK5 tests and the 654 TDV 2200 firmware cases,
which compare RetroTerm with the real TDV 2200/9 S. 577 of them pass and 77 still differ, and each one fails under its own name.
Run them with `-- xUnit.Explicit=on`.

## The documentation site

The [documentation site](https://retrocorelabs.github.io/RetroTerm/) holds the API reference of every project, generated
from the XML comments, beside the guides, the terminal references and the transcribed manuals. It is built from this repository by `.github/workflows/docs.yml`.
