# A tour of RetroTerm

Short animated pictures of RetroTerm at work, one per area. Every picture is made from the real
program, headless, by the showcase tours in `src/tests/RetroTerm.Tests/Showcase/ShowcaseTours.cs`;
`src/tools/make-showcase-gifs.ps1` makes them all again from the current build.

## DEC and Tektronix graphics

A VT340 tab draws three Sixel pictures (a colour wheel, a Steiner surface, Bill the Cat) and a
ReGIS page of Hershey vector fonts, all from hackerb9's vt340test collection, which was checked
against a real VT340 (CC0). Then a Tektronix 4014 tab draws the Galileo space probe turning in
twelve pictures and a world map, made from NASA 3D models and Natural Earth coast lines.

![A VT340 tab draws a Sixel colour wheel, a Steiner surface and Bill the Cat, then a page of ReGIS Hershey fonts; a Tektronix 4014 tab then draws the Galileo probe turning and a world map in green vectors.](images/tour/dec-graphics.gif)

The ReGIS text is sideways because the file was made that way (`plotutils hersheydemo -T regis
--rotation 90`). The green background behind Bill the Cat is set by that file (its comment says
it sets the background colour); on a VT340 colour register 0 is the screen background.

## Look and feel

The welcome screen in each built-in theme (Dark, Light, Retro Green, Amber CRT, Nord, Synthwave '84,
Solarized Dark, High Contrast, Retro Dark), then the connection sidebar cut to a narrow strip,
hidden, and open again. Change the theme in Settings, Appearance; the sidebar with View, Sidebar
of connections, or Ctrl+B to go to the next of open, strip and hidden.

![The RetroTerm welcome screen shown in each of the nine built-in themes, then the connection sidebar made narrow, hidden and opened again.](images/tour/look-and-feel.gif)

## The virtual keyboard

Keyboard, Virtual Keyboard shows the keyboard of the terminal in front. For a TDV 2200 it is the
ND 246 keyboard, here in the Norwegian, Swedish, German and US ASCII layouts; for an IBM 3270
tab it is the IBM 3278 typewriter keyboard, its keys coloured by what they do.

![The TDV 2200 virtual keyboard in Norwegian, Swedish, German and US ASCII layouts, then the IBM 3278 keyboard with its colour guide.](images/tour/virtual-keyboard.gif)

## Printing from MVS

A real job from MVS 3.8J on TK5 (JES2 printer 00E, an IEBGENER copy, recorded on 29 November
2026) arrives on an IBM 1403 line printer tab. The print preview then shows its seven sheets on
green tractor-feed paper, the way the PDF gets them: the start separator, the JES2 job log, the
JCL, the step messages, IEBGENER's report, the printed data and the end separator. Set the paper
for a printer connection in Manage Connections; jobs are listed in View, Printers and Jobs.

![An IBM 1403 line printer tab receives a TK5 job, the print preview lists seven sheets of tractor paper, and each sheet is shown in turn on green-banded paper with sprocket holes.](images/tour/mvs-printing.gif)

## SINTRAN III and PED

A TDV 2200 tab on an emulated ND-100 running SINTRAN III version K. Log in, list the files of a
user holding the SINTRAN NPL source, open the terminal driver (3300 lines) in PED, the ND Program
Editor of 1983, move down and add a comment past column 80 (PED scrolls the window sideways), open
PED's help with the HJELP key and page through it, then leave with the SLUTT key; PED asks whether
to save the change. Recorded live through RetroTerm's MCP screenshot, terminal area only.

![A SINTRAN III login on a TDV 2200, LIST-FILES of 45 NPL source files, PED showing the NPL terminal driver, a comment typed in, PED's help menu and its page on navigation keys, then PED asking to save before exit and the logout.](images/tour/sintran-ped.gif)

## LED on the ND-500, editing PLANC

A TDV 2200 tab on an emulated ND-100 with an ND-5000 processor, SINTRAN III VSX/500 L. LED, the
ND-500 screen editor, opens the PLANC source of the CHAT program (7015 lines). The LANGUAGE command
asks its question and gets PLANC (the status line says Planc), MOVE-TO jumps to line 1019, the
PAGEDOWN key moves through the code, the HJELP key opens LED's own help, which pages the same way,
HJELP again goes back to the code, and the EXIT key leaves LED. Recorded live through RetroTerm's
MCP screenshot, terminal area only.

![LED on the ND-500 with the CHAT PLANC source: the language set to PLANC, a move to line 1019, a page down in the code, LED's help pages, back to the code, and the exit to the SINTRAN prompt.](images/tour/nd500-led-planc.gif)

## NOTIS-BG business graphics

A TDV 2200 tab on an emulated ND-100, SINTRAN III version K, user NOTIS. NOTIS-BG, Norsk Data's
business graphics program of the 1980s, fetches the chart description of its first example (a
column chart) and its data table (cars sold per month) from the archive, and the draw key
(Shift+PRINT) draws the chart with the TDV 2200's graphics board: titles, axes, hatched and filled
columns and a legend. Recorded live through RetroTerm's MCP screenshot, terminal area only.

![NOTIS-BG on a TDV 2200: the main menu, the archive fetch form, the chart description of a column chart, the data table of cars sold in January to March, the display form, and the finished chart "Car sales overview, first quarter 1986" with three columns per month.](images/tour/notis-bg-chart.gif)

## Unix over SSH as an xterm

An xterm tab over SSH to an Ubuntu machine: a coloured directory listing, fastfetch with its logo
and colour swatches, htop with its meters and coloured process list, and Midnight Commander's two
blue panels with the function key bar. Recorded live through RetroTerm's MCP screenshot, terminal
area only.

![An xterm session on Ubuntu: ls with colours, fastfetch, htop and Midnight Commander.](images/tour/unix-xterm.gif)

## TSO and ISPF on MVS 3.8j

An IBM 3279 tab over TN3270 to TK5, the MVS 3.8j turnkey system running on Hercules. Log on to
TSO, ISPF's primary option menu, the data set list for SYS2, the member list of SYS2.JCLLIB, and a
JCL member browsed and paged down with PF8. Recorded live through RetroTerm's MCP screenshot,
terminal area only.

![TK5's logon screen, the TSO welcome, the ISPF primary option menu, the SYS2 data set list, the SYS2.JCLLIB member list and an ALGOL sample job browsed in ISPF.](images/tour/tk5-tso-ispf.gif)

## Kermit file transfer to SINTRAN

A TDV 2200 tab on an emulated ND-100, SINTRAN III version K, running NTH Kermit for ND-10/100
3.1e (from a 1989 floppy). Kermit on the ND is told to RECEIVE and RetroTerm sends a text file from
the PC; LIST-FILES shows it arrived. Then Kermit on the ND SENDs it back and RetroTerm receives it
into a folder on the PC; the copy that came back is byte for byte the file that went out. Recorded
live through RetroTerm's MCP screenshot, terminal area only.

![SINTRAN III running NTH Kermit: RECEIVE, the file listed on the ND, then SEND HELLO:TXT back to the PC.](images/tour/kermit-sintran.gif)

## IBM host file transfer (IND$FILE)

An IBM 3279 tab on TK5 at the TSO READY prompt. RetroTerm sends a text file from the PC to the data
set HERC01.TOUR.HELLO.TEXT with IND$FILE PUT, TSO's LIST shows the records that arrived, and
IND$FILE GET fetches it back to the PC (in text mode each record comes back ending in CR LF). The
same transfers are in the Host Files window and in scripts as HOSTSEND and HOSTRECEIVE. Recorded
live through RetroTerm's MCP screenshot, terminal area only.

![TSO READY after the upload, then LIST of HERC01.TOUR.HELLO.TEXT showing the three lines sent from the PC.](images/tour/ibm-host-files.gif)

## The window: settings, themes and the side panel

The whole RetroTerm window with a SINTRAN tab open: the Settings tab on its Appearance page, then
the same session in the Amber CRT, Synthwave '84 and Light themes (the terminal and every control
follow the theme), and finally the side panel opened as a narrow strip of icons. Recorded live
through RetroTerm's MCP, which sets the theme and the side panel the same way the menus do.

![RetroTerm's window: Settings on the Appearance page, the Amber CRT, Synthwave and Light themes, and the narrow side panel.](images/tour/app-themes-settings.gif)

## Graphics printed to PDF

NOTIS-BG draws its car sales column chart on a TDV 2200's graphics board; View, Print Screen to PDF
(here PRINTSCREEN over MCP) then prints the screen, and the PDF page carries the board's picture dot
for dot, in black on white paper, with the tab's heading under it. Recorded live on a private copy
of the D102 pack.

![The NOTIS-BG car sales chart on the TDV 2200 screen, then the same chart on the printed PDF page.](images/tour/graphics-to-pdf.gif)

## An AI assistant at the keyboard: MCP, scripts and the protocol monitor

RetroTerm runs an MCP server inside the program, so an AI assistant can open sessions, type,
wait for the screen and read it back. Here an assistant ran a short script on the SINTRAN tab
(`SEND "WHO-IS-ON\r"`, `WAITIDLE 1500`, `SEND "TIME\r"`) and docked the Protocol Monitor beside the
terminal, which shows every byte sent and received, decoded and in hex. The second picture is the
Script Editor docked in the same place, with the command list and its help. Everything in this
GIF, including the docking, was done over MCP.

![The SINTRAN tab after a script ran, with the Protocol Monitor and then the Script Editor docked beside it.](images/tour/mcp-script-monitor.gif)
