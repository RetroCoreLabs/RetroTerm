# web3270 file transfer options, and what RetroTerm has

**What this is:** the file transfer dialog on moshix's web3270 site has nine options. For each one,
this says what it means in IND$FILE terms, whether RetroTerm has it, and what looks wrong in
RetroTerm. Research done 30 November 2026; section 4 holds Ronny's decisions on it, and the line numbers above are from before they were built.

**Sources, in order of weight:**

- **[IND]** IBM SS-HCS12-1372-00 "IND$FILE Datastream Description", `docs/spec/IBM3270/IBM-manuals/SS-HCS12-1372-00.pdf`. Page numbers as printed.
- **[DS]** IBM GA23-0059-4 "3270 Data Stream Programmer's Reference", same folder.
- **[FTTERM]** IBM "PC/HOST File Transfer and Terminal Emulator Program User's Guide", Sep 1986, same folder. Page numbers are read from the page footers in a text extraction (`pdftotext`); a footer sits at the bottom of its page, so a quote is on the page whose footer comes after it.
- **[SPEC]** this repository's `docs/spec/IBM3270/IND-FILE-TRANSFER.md`.
- **[x3270]** secondary, NOT IBM: the x3270 wiki pages "File transfers" and "Transfer() action" (fetched 30 November 2026), and x3270 source lines quoted in [SPEC]. x3270 agreeing with IBM is not proof; it is one other emulator.
- **web3270 itself was not opened.** The option list is as given in the request. How web3270 builds its command from the options is NOT VERIFIED.

---

## 1. Each option

### 1.1 Direction: Receive (download) / Send (upload)

- **IND$FILE:** `IND$FILE GET` = host to PC, `IND$FILE PUT` = PC to host [IND p.13 Figures 5-6, p.24-25 Figures 27-28]. FTTERM calls them RECEIVE and SEND.
- **x3270:** `Direction` = `send` (default) or `receive`.
- **RetroTerm: Has.** HOSTSEND / HOSTRECEIVE (script) and `terminal_hostsend` / `terminal_hostreceive` (MCP), `src/RetroTerm.Core/Commands/Builtin/HostFileTransferCommands.cs` lines 1010-1140; Upload and Download buttons in the IBM Host Files window, `src/RetroTerm.Desktop/Views/HostFilesWindow.cs` lines 103-105; the older dialog `src/RetroTerm.Desktop/Views/HostFileTransferDialog.cs` line 49. Command built at `HostFileTransferCommands.cs` line 60.

### 1.2 Host File (MY.DATASET or MYFILE TXT A)

- **IND$FILE:** on TSO a data set name, no quotes means the user's prefix goes in front [SPEC 2.1, measured on TK5]. On VM/CMS three words `fn ft fm` [IND p.13 "IND$FILE PUT (PTP) fn ft fm"; SPEC 2.2]. On CICS a name [SPEC 2.3].
- **RetroTerm: Different.** TSO names only. `CheckDataSetName` refuses any name with a blank in it (`HostFileTransferCommands.cs` lines 495-505), so a CMS file id `MYFILE TXT A` is refused in the Host Files window. HOSTSEND and HOSTRECEIVE do **not** call `CheckDataSetName` (lines 1036-1070), so a CMS id passes through there, but the command is then built TSO style without the `(` (see 1.5), which is wrong for CMS.

### 1.3 Save As (blank = derived from the host name), with Browse

- **IND$FILE:** nothing. The local name never reaches the host; it is the PC side's business.
- **x3270:** `LocalFile` is required; for receive it may name a folder (the file name then comes from the host name, as far as the wiki says; the derivation rule was not read: NOT VERIFIED).
- **RetroTerm: Different.** `path` is required on HOSTSEND/HOSTRECEIVE (line 1021). The Host Files window asks with a file picker each time (Download... / Upload... buttons). No "blank means derive from host name" rule exists anywhere that was found.

### 1.4 Host Type: TSO / VM/CMS / CICS

How the command changes [SPEC 2.1-2.3, from FTTERM chapter 4 and x3270 `Common/ft.c` lines 685-697]:

| Host | Command shape |
|---|---|
| TSO | `IND$FILE PUT name ASCII CRLF RECFM(F) LRECL(80) ...` - options straight after the name, no bracket, keyword(value) |
| VM/CMS | `IND$FILE PUT fn ft fm (ASCII CRLF RECFM F LRECL 80` - options after `(`, values separated by a blank, no closing bracket |
| CICS | `IND$FILE PUT name (ASCII CRLF` or `(BINARY NOCRLF` - text is the default, so x3270 always writes both words |

FTTERM p.4-51: "CICS and IWS users only: APPEND is not available as a SEND command option." FTTERM p.4-52: on CICS "ASCII is a default option", and "BINARY ... is valid for CICS and IWS only. Binary data is assumed by other hosts when you do not specify the ASCII option." So **on TSO and CMS the word BINARY is not written at all**; on CICS it is.

- **x3270:** `Host` = `tso` (default), `vm`, `cics`.
- **RetroTerm: Built 30 November 2026** (decision 4 below): a per-connection setting `transfer_host` (Protocol tab of Manage Connections, CONNECT, CONNSAVE, `terminal_open`), a `host=` argument on HOSTSEND and HOSTRECEIVE, and a choice in the IBM Host Files window and the Transfer dialog, all going through `HostFileTransfer` in `HostFileTransferCommands.cs`. CMS and CICS are tested on constructed screens only. Before that it was TSO only, wired to TSO in three places:
  - the command shape, `HostFileTransferCommands.cs` lines 58-72 (no `(`, no BINARY/NOCRLF);
  - the start check, which waits for the TSO `READY` screen before typing (`CheckReadyAsync`, line 307 onward; `HostScreenRecogniser`). A CMS `Ready;` or a CICS screen would be refused. Whether the recogniser would accept CMS's `Ready;` was not tested: NOT VERIFIED;
  - the end, which presses Clear after TSO shows READY again (lines 876-925).

### 1.5 Mode: ASCII (Text) / Binary

- **IND$FILE:** `ASCII` = "converted from ASCII to EBCDIC characters on a SEND command and from EBCDIC to ASCII characters on a RECEIVE command" [FTTERM p.4-52]. Without it the data is binary on TSO/CMS [FTTERM p.4-52, BINARY]. In DFT "the only translation that the transmitted data will go through is EBCDIC/ASCII translation if that option is specified on the HFTP invocation ... NOTE: The EBCDIC/ASCII translations are all done on the host." [IND p.23, Figure 26 and note].
- FTTERM p.4-49 Figure 4-9 shows ASCII and CRLF are **separate**: `ASCII` alone = translated but cut into fixed-length records; `CRLF` alone = not translated but one record per line.
- **x3270:** `Mode` = `ascii` (default) or `binary`.
- **RetroTerm: Has, but joined to CRLF.** `mode=ascii` always writes `ASCII CRLF`, `binary` writes nothing (`HostFileTransferCommands.cs` lines 61-64). Host Files window: Text / Binary combo box, `HostFilesWindow.cs` lines 80-85. This is right for TSO and CMS. For CICS it would be wrong (binary must be written as `BINARY`), but CICS is not offered anyway.

### 1.6 CR/LF conversion (tick)

Two different things share this name, and they must not be mixed up:

1. **The host keyword `CRLF`.** FTTERM p.4-53: "SEND command. CRLF causes carriage return/line feed characters to be regarded as the ends of logical records at the host. The carriage return/line feed characters are not written into the host file. RECEIVE command. CRLF causes carriage return/line feed characters to be inserted at the ends of logical records. Trailing blanks are removed from the records". On CICS the opposite word is `NOCRLF` [FTTERM p.4-56].
2. **What the PC does to its own line ends.** x3270's `Cr` = `add` (default), `remove`, `keep` [x3270 wiki]. By the x3270 source [SPEC 6.1]: on upload it puts a CR before every LF that has none, so the host sees CR LF; on download it drops every CR and every `0x1A`, giving a Unix-style file. Note that the host needs **CR LF**; a lone LF is not a record end by IBM's text.

- **RetroTerm: Different.**
  - Keyword: written only together with ASCII, never alone and never as a separate tick (line 63). A user can still type it into `options`, but cannot remove it from a text transfer.
  - PC side: **none.** `SendFileAsync` sends the file bytes as they are (`HostFileTransferCommands.cs` lines 605-609), and the engine says so: "Bytes pass unchanged both ways ... any other line end handling is the caller's" (RetroIO `RetroIO.Protocols.Tn3270/src/IndFileTransfer.cs` lines 69-71). No caller does it. See bug B1.

### 1.7 Remap characters (tick)

- **IND$FILE:** has no such option. In ASCII mode the host translates with **its own fixed table**. Which table that is, is not in any IBM document read here [SPEC 6.1 and Open question 8: NOT VERIFIED].
- **x3270:** `Remap` = `yes` (default) or `no` [x3270 wiki]. By the x3270 source [SPEC 6.1, `Common/ft.c` lines 75-110, `Common/ft_dft.c` lines 288-370 and 471-562]: x3270 keeps a copy of IND$FILE's fixed table; with Remap on it turns the host's "IND$FILE ASCII" back into EBCDIC and then into the user's local code page (and the reverse on upload). With Remap off, the bytes are written as the host sent them. Only meaningful in ASCII mode.
- So "Remap" is a PC-side correction for characters outside plain ASCII (national letters, `¬`, `¢`, `|` and so on) when the host's table and the user's code page disagree.
- **RetroTerm: Missing.** Bytes are written as received. A user on a non-037 host code page (RetroTerm has a CODEPAGE command, `src/RetroTerm.Core/Commands/Builtin/CodePageCommand.cs`) gets the host's fixed table, not their code page. Building it needs IND$FILE's table, which has no IBM source here; copying x3270's table is not allowed (clean room), so it would have to be measured on TK5 (send every byte 0x00-0xFF binary, GET it ASCII, read the result).

### 1.8 Append to existing (tick)

- **IND$FILE:** `APPEND`. FTTERM p.4-51/4-52: "This option causes FTTERM to attach the file being transferred to the end of an existing destination file. If the destination file does not exist, it will be created. If you do not specify the APPEND option, the destination file will be replaced." "CICS and IWS users only: APPEND is not available as a SEND command option." TSO: valid for PUT and GET [FTTERM p.4-10 Figure 4-3, p.4-25 Figure 4-6, via SPEC 2.1]. Not valid with RECFM/LRECL etc. on the host (message TRANS30 "Invalid option XXXXXXXX with APPEND" [IND p.36]).
- Note the **destination** on a RECEIVE is the PC file. In DFT the PC writes the file, so on a GET it is the PC that has to append. Whether TK5's IND$FILE does anything with APPEND on a GET in DFT was not measured: NOT VERIFIED.
- **x3270:** `Exists` = `keep` (default: fail if the file is there), `replace`, `append` - a three-way choice, not a tick.
- **RetroTerm: Different.**
  - Upload: no tick in the Host Files window (comment at `HostFilesWindow.cs` line 269: "The window has no APPEND"). HOSTSEND takes it only as free text in `options`, and it does count: `WhatWouldBeReplaced` treats APPEND as "nothing replaced" (`HostFileTransferCommands.cs` lines 395-430).
  - Download: the PC file is written to `.part` and then **copied over** the target (`ReceiveFileAsync`, lines 641-690). There is no PC-side append. See bug B3.

### 1.9 DFT Buffer Size (4096)

- **What it controls:** the LIMIN and LIMOUT the terminal puts in its DDM Query Reply (`X'95'`): "largest inbound / outbound DDM transmission" [DS p.6-37]. `X'0000'` means "no limit" [DS p.6-37], so 0 must not be sent. The host fills each download WSF up to LIMOUT, and the PC must keep each upload message at or under LIMIN: "the sum of bytes contained in all the DDM structured fields ... must be equal to or less than the LIMIN value" [DS p.6-37].
- **Valid values:** [IND p.24]: "DFT attachment type supports buffer sizes ranging from 2K to 32K. What this buffer size refers to is the amount of data which will be sent in a single data structured field." Above 2048 the host uses the long Open with a record size field "(LIMIN - 17)" [IND p.26, p.28 Figures 32 and 34]. The field is two bytes, so 32767 is the largest that can be written as a signed value.
- **Measured on TK5** [SPEC section 4 and Open question 2, 24 November 2026]: 16384 works, 32639 works, **32767 loses an upload block with no error on either side**.
- **x3270:** wiki says `BufferSize` 256 to 32768; the x3270 source read for SPEC says default 16384, smallest 256, largest 32767 [SPEC section 4]. The two x3270 texts disagree on the top value; the source (32767) fits the two-byte field.
- **web3270's 4096** is inside IBM's range. Whether web3270 really puts it in its Query Reply was not checked: NOT VERIFIED.
- **RetroTerm: Missing as a setting.** Fixed at 16384: `src/RetroTerm.Ibm3270/Ibm3270Emulator.cs` line 99 (`private const int FileTransferBufferSize = 16384;`), set on the display at line 542. RetroIO accepts 1 to 32767 (`Display3270.FileTransferLimit`, `RetroIO.Protocols.Tn3270/src/Display3270.cs` lines 1524-1537), with no lower bound of 2048 and no warning at 32767.

---

## 2. Summary table

| Option | RetroTerm | Where |
|---|---|---|
| Direction | **Has** | `HostFileTransferCommands.cs` 60, 1010-1140; `HostFilesWindow.cs` 103-105 |
| Host File | **Different** - TSO names only; blanks refused in the window, not in HOSTSEND | `HostFileTransferCommands.cs` 495-505 |
| Save As | **Different** - always required, no derived name | `HostFileTransferCommands.cs` 1021; file picker in `HostFilesWindow.cs` |
| Host Type | **Built 30 November 2026** - TSO, VM/CMS, CICS (command, ready check, end of transfer); CMS and CICS not tried on a host | `HostFileTransferCommands.cs` 58-72, 307, 876-925 |
| Mode | **Has** (ASCII always joined to CRLF) | `HostFileTransferCommands.cs` 61-64; `HostFilesWindow.cs` 80-85 |
| CR/LF | **Different** - host keyword fixed to Mode; PC-side line ends not handled at all | `HostFileTransferCommands.cs` 63, 605-609; RetroIO `IndFileTransfer.cs` 69-71 |
| Remap | **Missing** | - |
| Append | **Different** - upload only as free text, not in the window; download always replaces | `HostFilesWindow.cs` 269; `HostFileTransferCommands.cs` 395-430, 641-690 |
| Buffer size | **Missing** as a setting - fixed 16384 | `Ibm3270Emulator.cs` 99, 542 |

---

## 3. Likely RetroTerm bugs

Read from the code only; none was run. Each needs a failing test first.

- **B1. A text upload of a file with LF-only line ends sends no record ends.** IBM: with CRLF, "carriage return/line feed characters ... [are] the ends of logical records" [FTTERM p.4-53]. RetroTerm sends the file bytes as they are (`SendFileAsync`, `HostFileTransferCommands.cs` lines 605-609; RetroIO `IndFileTransfer.cs` lines 69-71 and the Get handler from line 395). A Windows file (CR LF) is right. A file saved with LF only (Linux, macOS, many editors, git with `core.autocrlf=false`) would reach the host with no CR LF at all. What TK5 then does - one long record cut at LRECL, or something else - was not measured: NOT VERIFIED. x3270 adds the CR by default for this reason [SPEC 6.1].
- **B2. A text download keeps CR LF and any `0x1A`.** RetroIO writes the bytes unchanged. On Windows that is a correct text file; on Linux/macOS the file has CRs. IBM does not mention `0x1A` for DFT; x3270 strips it [SPEC 6.1], which suggests a host may send it: NOT VERIFIED on TK5. Lower priority than B1.
- **B3. `HOSTRECEIVE ... options=APPEND` replaces the PC file.** APPEND goes into the host command, but RetroTerm then copies the `.part` file over the target (`ReceiveFileAsync`, lines 641-690). In DFT the PC writes the file, so the PC must do the appending. Also, the overwrite check for a download is made without the options (`DownloadAsync` passes `string.Empty`, line 769; HOSTRECEIVE was not read line by line for this). What the host does with APPEND on a GET in DFT: NOT VERIFIED.
- **B4. HOSTSEND/HOSTRECEIVE do not check the name.** The window refuses a name with blanks (`CheckDataSetName`); the script/MCP commands skip that check (lines 1036-1070), so `dataset="A B"` becomes `IND$FILE PUT A B ASCII CRLF`, where `B` is taken by TSO as an option. This breaks the repo's own "one behaviour, one place" rule (CLAUDE.md, two-surface trap).
- **B5. The host's record size in the long Open is read but not used.** The long Open carries "(LIMIN - 17)" at offset 30-31 [IND p.28]. RetroIO only looks at the Open's length and offset 14 (`IndFileTransfer.cs` lines 254-290) and fills each upload block from its own LIMIN (lines 400-417). Since the host derives the value from RetroTerm's own LIMIN, the two agree today. It would matter only if the user gave IND$FILE a smaller size option or a host lowered it. Low risk; listed because the request asked whether RetroTerm honours the host's size: **it does not read it.**
- **B6. Buffer size has no lower bound and allows 32767.** RetroIO takes 1 to 32767 (`Display3270.cs` 1528). IBM says 2K to 32K [IND p.24], and TK5 lost data at 32767 [SPEC Open question 2]. Today harmless because RetroTerm fixes 16384; it becomes a bug the day the size is user-settable.
- **Checked and NOT a bug:** "does RetroTerm send ASCII CRLF on a text transfer the way IBM says?" Yes: `IND$FILE PUT/GET name ASCII CRLF` on TSO (line 63) matches FTTERM p.4-48 ("ASCII and CRLF are usually used together") and Figure 4-9. And "does it decide the DFT buffer size it advertises?" Yes: 16384 in both LIMIN and LIMOUT, which TK5 accepted [SPEC Open question 2]; the upload keeps the whole message under LIMIN (`IndFileTransfer.cs` line 400), as DS p.6-37 asks.

---

## 4. Decisions (Ronny, 30 November 2026)

What was recommended here is replaced by what Ronny decided. Each item is built in its own commit;
where something could not be built or measured here, it is a `docs/PLAN.md` item.

1. **Fix the bugs.**
   - B1: a text upload turns LF-only and CR-only line ends into CR LF before sending
     [FTTERM p.4-53: CR LF is the record end at the host].
   - B2: a text download writes the platform's own line ends and drops a trailing `0x1A`
     end-of-file byte.
   - B3: APPEND on a download appends on the PC.
   - B4: HOSTSEND and HOSTRECEIVE use the same name check as the Host Files window.
2. **A download whose PC file exists: one choice, replace / append / refuse.** The Host Files
   window asks. HOSTRECEIVE (script and MCP) takes it as an argument, declared once on the
   command's metadata. A script that does not say which, while the file is there, is refused with
   a plain message.
3. **Transfer buffer size: a per-connection setting**, default 16384, refused outside 2048 to
   32639 (IBM's 2K to 32K [IND p.24], and TK5 lost data at 32767). It is in the connection setup
   and in the connection arguments of CONNECT, CONNSAVE and `terminal_open`. Honouring the host's
   record size from the long Open (B5) and RetroIO's own bounds (B6) are RetroIO's code, so they
   are a RetroIO item in PLAN.md with the exact change.
4. **Host type TSO / VM/CMS / CICS, built now from the manuals:** the command form, the "ready"
   screen check and the Clear afterwards for each, with IBM pages cited in the code. Where no held
   IBM manual gives a form, x3270's documentation and source are the reference, and the comments
   say so. CMS and CICS cannot be tested on a host here, so the built commands and the screen
   checks are tested on constructed screens, and a PLAN item says to test CMS on the VM/370 test
   host when it exists. A per-connection setting, and a choice in the Host Files window.
5. **Remap characters:** read x3270's source to learn exactly what its Remap option does and which
   table it uses, write that into `docs/spec/IBM3270/IND-FILE-TRANSFER.md` with file and function
   names, and build it only if that source defines the table fully. Ronny also wants it MEASURED
   on TK5 (all 256 byte values up, read back): written as a ready-to-run test in the Hercules
   category (not run in the normal suite), with a PLAN item to run it against the TK5 test
   container.

Not taken up: a separate CRLF tick, a Save As name made from the host name.
