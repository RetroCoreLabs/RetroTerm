# Technovision CAD workstations (Norsk Data): Technostyle, Technostation and the others

Technovision was the CAD/CAM software family Norsk Data sold in the 1980s. It ran on an
ND-500 or ND-5000 computer and drew on a separate graphics workstation. This document collects
what is known about those workstations and asks one question: could RetroTerm act as one?

This document has three parts: history, technical, and the verdict for RetroTerm.

**How to read the labels.** Every fact below carries one of these:

- **ND** - read in a Norsk Data document kept in the NDInsight repository (file named in the
  sources list).
- **WEB** - from a named source on the internet, with its address.
- **DISK** - from searching the ND disk images we hold.
- **GUESS** - not checked. Do not build on it.

Nothing here was tested on hardware. No Technovision software and no workstation firmware has
been found.

Last updated 2026-12-05.

---

## Part 1 - History

### Where Technovision came from

| Year | What happened | Label |
|---|---|---|
| 1977 | Dietz Technovision GmbH founded by Dietz (Muelheim an der Ruhr, Germany) with the Swiss civil engineer Heinz Hossdorf. He left in 1979. | WEB (1) |
| about 1980 | The software ran on the Perkin-Elmer 3200 with Tektronix vector terminals. T2000 was the 2D product, T3000 the 2D and 3D one. | WEB (2) |
| May 1982 | T2000 offered as a CAD add-on for DEC VAX-11, Perkin-Elmer 3200 and Prime 750. The workstation then had a vector refresh screen, a menu tablet and a text terminal. | WEB (3) |
| July 1983 | Norsk Data bought 80 % of Dietz, reportedly for 5 million DM, with an option on the rest. | WEB (4), (5) |
| after 1983 | Technovision was moved onto ND-500 machines. | ND (h), WEB (1) |
| 1986 | Norsk Data owned all of it. The company became Norsk Data GmbH, Bad Homburg. | WEB (1) |
| March 1986 | Entry package at CeBIT: an ND-530, two workstations and the base software for just under 300,000 DM. Up to 16 workstations on an ND-570. | WEB (6) |
| September 1986 | Release G: new modules for free-form surfaces and sheet metal. | WEB (7) |
| June 1988 | Technostation announced: four models, 30,000 to 80,000 pounds. | WEB (8) |
| January 1990 | Basic Technovision software for Technostation, revision B01. | ND (e) |
| 1992 | Intergraph Deutschland GmbH bought the Technovision division (letter of intent March 1992). About 120 staff moved. About 300 customers at that time. | WEB (9) |
| 1992 | Norsk Data blamed much of its 1991 loss on the cost of moving Technovision to Unix. | WEB (10) |

Not found: what Intergraph did with it after 1992, whether a Unix version shipped, and the
names of customers.

### The software family

All of it is for the ND-500 series only (ND a).

| Module | ND product number | What it does |
|---|---|---|
| TECH2D | ND 210702 | 2D drawing. The base that every other module needs. |
| TECHNORM | ND 210703 | Standard parts |
| TECHFTN | ND 210704 | FORTRAN interface for own programs |
| TECHLIST | ND 210705 | Parts lists |
| TECHARC | ND 210706 | Drawing archive (needs the SIBAS database) |
| TECH3D | ND 210840 | 3D |
| TECHVAR | ND 210852 | Variants (drawings driven by parameters) |
| TECHNOTIS | ND 210917 | Link to the NOTIS office programs |
| TECHPPG | 211469A | Not described |
| Basic software for Technostation | 211471B | Bundle: TECH2D, TECHFIN, TECHLIST, TECHARC, TECHAPT (NC), TECHIGES (IGES exchange), TECHVAR, TECHSURF (surfaces), TECHMILL (milling), TECHSOLID, TECHSHEET (sheet metal) |

- The installation uses the SINTRAN user name `T2000-CAD` and ends with the message
  "TECHNOVISION IS READY FOR USE!" (ND e).
- Technovision writes CGM picture files, as NOTIS-DRAW and NOTIS-BG do (ND f).
- Deckel AG co-developed an NC milling module (WEB, search summary only; the article itself is
  gone).
- A German user group, "Norsk-Data-Nutzer Interessengemeinschaft e.V." in Bielefeld, had 36
  member firms in 1992 (WEB 9).

### What survives

| What | Where | Label |
|---|---|---|
| A complete Technostation 51 from 1988-89, with photos. Price new 600,000 NOK. | Norsk Teknisk Museum, object NTM 20320: <https://digitaltmuseum.no/021028793979/dataanlegg> | WEB |
| The software floppies, the colour monitor and the drawing table of that system, each with a photo | <https://digitaltmuseum.no/011024228535/programvare>, <https://digitaltmuseum.no/011024228539/monitor>, <https://digitaltmuseum.no/011024228542/tegnemaskin> | WEB |
| A Sigmex 6100 graphics terminal | University of Amsterdam computer museum, inventory entry 07.15, no photo | WEB |
| Video "Norsk Data: Technovision" | <https://www.youtube.com/watch?v=KyBzQI7x5Ck> (not viewed) | WEB |
| ND News April 1986 (Technovision article) and November 1984 (engineering workstations, pages 17-19) | norsk-data.com library; scans without text, not read | WEB |
| Technovision software on our disk images | **None.** 367 readable ND disk images searched by file, user and disk name. | DISK |

---

## Part 2 - Technical

### What a workstation is made of

From the ND service handbook (ND s):

- a **graphic monitor** that shows the drawing;
- a **graphic tablet** used to give commands;
- a **graphic controller** that drives the monitor, reads the tablet and talks to the host;
- an ordinary **text terminal** to start the software, show messages and take typed commands.

The text terminal and the graphic controller each have their own line to the host. So one
workstation takes **two ports** on the host (ND b).

### The workstation models

| Model | Monitor | Tablet | Graphic controller | Text terminal | Label |
|---|---|---|---|---|---|
| ND 9791 (colour) | Conrac 7351 | Summagraphics MM 1201 | **Sigmex 6145** | Tandberg TDV 2200/9 | ND (s) |
| ND 9752 "Technostyle" | Sony GDM 1950 | Aristo TAB 303 | **Sigmex 6145** | Flat Sharp screen with Tandberg keyboard | ND (s) |
| ND 9792 | Conrac 7351 | Summagraphics MM 1201 | **Ramtek 4225** | Tandberg TDV 2200/9 | ND (s) |
| ND 9780 (one colour) | part of the Pericom | Summagraphics MM 1201 | **Pericom MG 600** | Tandberg TDV 2200/9 | ND (s) |
| TWS 12 | Conrac 7311 | Summagraphics MM 1201 | A PC: ND's OWS 12 with upgrade kit ND 110276 | the same PC | ND (s), (c) |
| Technostation ND 9740-9744 | Sony GDM 1952 | Aristo TAB 303 | **"LEONARDO"**, built into the cabinet | Two flat screens with Tandberg keyboard | ND (s) |

ND 9753 is a kit that turns an ND 9791 into an ND 9752 (ND b). ND 9781 is a 20-inch
one-colour workstation, ND 9762 an older colour one (ND a, b).

The Technostation is different from the rest: it is a complete small ND-5000 computer with the
graphics built in, one or two working places per cabinet.

| Technostation | Model name | CPU | Working places |
|---|---|---|---|
| ND 9741 | 21 | ND 5200 | 1 |
| ND 9742 | 51 | ND 5500 | 1 |
| ND 9740 | 71 | ND 5700 | 1 |
| ND 9743 | 52 | ND 5500 | 2 |
| ND 9744 | 72 | ND 5700 | 2 |

### The Sigmex 6145 controller (ND 9791 and ND 9752)

| Fact | Label |
|---|---|
| ND part number 110035: "Sigmex 6145-04, 1 Mbyte Memory". Firmware kits ND 701050 and ND 701051, "FW C11/B-B20 SIGMEX 6145"; the two differ in which hard copy printer they drive. | ND (s) |
| Sigmex was a British company in Horsham. Its German branch was Sigmex GmbH, Munich. Apricot bought Sigmex International in May 1988. | WEB (11), (13) |
| Motorola 68000. 1 MB memory for the drawing list, up to 4 MB. 128 KB EPROM "GKS firmware". | ND (b) |
| Its own vector drawing hardware, 250 ns per dot. | ND (b) |
| 4 picture planes of 1448 x 1024 (16 colours); 8 planes and 256 colours with kit ND 110281. | ND (b) |
| A 1985 German trade paper gives the Sigmex 6164 the same figures: 1448 x 1024, four planes, 16 colours out of 16.7 million. | WEB (12) |
| Coordinates: a 65535 x 65535 virtual space. | ND (b) |
| The service handbook gives the Sony monitor as 1280 x 1024. The product sheet says 1448 x 1024. The two disagree. | ND (b), (s) |
| The tablet plugs into the controller, not into the host. Hard copy is a Centronics port on the controller. | ND (b) |
| The exact number "6145" was not found on the web. The family is the Sigmex 6100 series; the web names a 6144 control unit. | WEB |

**What it understood**

| Fact | Label |
|---|---|
| "Zoom and pan are GKS functions held in the firmware." GKS is the ISO 7942 graphics standard. | WEB (11) |
| Users without GKS could run it in "Tektronix 4014 mode". | WEB (11) |
| Other software listed the "Sigmex 6100 series" as an "intelligent GKS workstation". | WEB (14) |
| Sigmex's own host library was called WKS. | WEB (13) |
| For Technovision the controller's set-up menu must say `Graphics Mode 6000`. | ND (s) |
| **The bytes on the line between host and controller are not documented anywhere we found.** No Sigmex manual, no ROM dump, no schematic, no emulator. | - |

**The line to the host** (ND s, set-up page for controllers 6141 and 6145)

| Setting | Value |
|---|---|
| Character format | 7 bits, even parity, 1 stop bit |
| Flow control | XON 11h, XOFF 13h |
| Duplex | Full |
| Output end character 2 | 0Dh (CR) |
| Output end character 1, prefix character, prompt character | FFh (none) |
| Autowrap | Off |
| Columns | 80 |

| Host interface card | Speed |
|---|---|
| 8-line terminal card (ND 272) | 9600 baud to the controller, 1200 back |
| 8-line terminal card with buffer (ND 274) | 19200 both ways |
| PIOC card (ND 867), RS422 | 51200 both ways, up to 1000 m |

The text terminal uses its own RS232 line at 9600 or 19200 baud (ND b).

### The other controllers

| Controller | What is known | Label |
|---|---|---|
| Ramtek 4225 (ND 9792) | Connected over a synchronous line through the PIOC card. Nothing else found. | ND (s) |
| Pericom MG 600 (ND 9780) | A one-colour graphics terminal; monitor and controller are one unit. | ND (s) |
| Pericom MG 600 | Speaks Tektronix 4014. | GUESS (from memory, not checked) |
| TWS 12 | Intel 80286 PC, MS-DOS with MS-Windows, 1024 x 768, 16 colours, one RS232 line at up to 19200 baud. Manual ND-30.084.1 (not held). | ND (c) |
| LEONARDO (Technostation) | 16.5 MHz Motorola 68020 with a 20 MHz vector processor chip, 2 MB memory, 100,000 vectors per second, planes of 2048 x 1024 with 1280 x 1024 shown, 16 colours (256 as an option). | ND (d) |
| LEONARDO | Who built it, and how the ND-5000 inside the cabinet talks to it: not found. The name does not appear on the web. | - |

### Test programs

ND shipped a test program for each controller (ND s). They draw test pictures and test the
line, so each one contains a small, complete example of the controller's command language.

| Program | For | Runs on |
|---|---|---|
| `TECH-SI-V-32-B01`, `-48-` | Sigmex over a terminal card | ND-100 |
| `TECH-SI-D-32-B01`, `-48-` | Sigmex over the PIOC card | ND-100 |
| `TECH-RA-V-...`, `TECH-RA-D-...` | Ramtek | ND-100 |
| `TECH-TW-V-...` | TWS 12 | ND-100 |
| `TECH-PE-V-...` | Pericom | ND-100 |
| `TECH-GSU-A00` | Technostation | ND-500 |

They come on the floppies "TECH-PERIPHERALS", ND 250249, and "TECH-GSU", ND 250386, and are
installed on the SINTRAN users `UTILITY` and `DOMINO-UTILITY`. None of these files is on any
disk image we hold (DISK).

### A second road: the GPGS graphics library

GPGS-F is the Norwegian FORTRAN graphics library that NOTIS-BG is built on. Its 1995 manual
lists a device driver for the "ND Technostation" (driver number 73) (WEB 15). A copy of GPGS
with that driver would show the Technostation's command language. No copy of GPGS has been
found; the user group NORSIGD owns it.

---

## Part 3 - Could RetroTerm be a Technovision workstation?

**Not today.** Three things are missing, and all three are needed:

1. **The command language.** For the Sigmex in "Graphics Mode 6000", for the Ramtek and for
   LEONARDO, no description of the bytes exists in anything we found.
2. **The software.** No Technovision program survives in our disk images, so there is nothing
   to run against an emulation and nothing to capture.
3. **The firmware.** No ROM dump of any of the controllers.

What could change that, most promising first:

| Find | What it would give |
|---|---|
| The floppy "TECH-PERIPHERALS" (ND 250249) | Small ND-100 test programs for Sigmex, Ramtek, Pericom and TWS 12. Reading one gives the real command bytes, and it can run on an emulated ND-100 against RetroTerm. |
| A Sigmex 6100 series programming manual | The command language directly. |
| The Technovision floppies at Norsk Teknisk Museum (NTM 20320.1), if they can be read | The software itself, for the Technostation. |
| The firmware ROMs from a Sigmex controller or a Technostation | The command language, by reading the code. |
| A copy of GPGS-F with driver 73 | The Technostation's command language as FORTRAN source or code. |

**The cheapest first step** is the ND 9780 workstation with the Pericom MG 600. If the guess
holds that the Pericom speaks Tektronix 4014, RetroTerm already has that language, and only
the tablet would be new. That needs the Pericom checked first, and it still needs the
Technovision software to prove anything.

The text side is already covered: the text terminal of every model is a Tandberg TDV 2200/9
or behaves like one, which RetroTerm emulates.

---

## Sources

**Norsk Data documents (in the NDInsight repository)**

- (a) `Installation/Product-Info/ND-210702-A1-EN.md` and the sheets ND-210703, -210704,
  -210705, -210706, -210840, -210852, -210917 - the software modules.
- (b) `Installation/Product-Info/ND-9752-A1-EN.md` - ND 9752 Technostyle and ND 9753.
- (c) `Installation/Product-Info/ND-110276-A1-EN.md` - TWS 12.
- (d) `Installation/Product-Info/ND-161-A1-EN.md` - Technostation family.
- (e) `Installation/Installation-Description/ND-895496-1-EN.md` - basic software for
  Technostation, 1990.
- (f) `Installation/Product-Info/ND-211080-A1-EN.md` - CGM output.
- (h) `History/sources/norsk-data-com-timeline.md`.
- (s) `Reference-Manuals/ServiceManuals/ND-NDSH02-03-EN.md`, chapters 13 to 15 (pages dated
  900116) - the service handbook: workstation make-up, Sigmex set-up, cabling, test programs.

**Web**

1. <https://de.wikipedia.org/wiki/Dietz-Computer-Systeme>
2. <https://en.wikipedia.org/wiki/Dietz_Computer_Systems>
3. Computerwoche, 7 May 1982: <https://www.computerwoche.de/article/2863479/cad-paket-als-zusatznutzen.html>
4. Computerwoche, 15 July 1983: <https://www.computerwoche.de/article/2852348/norsk-data-erwirbt-80-prozent-der-dietz-kg.html>
5. Computerwoche, 23 September 1983: <https://www.computerwoche.de/article/2855776/norsk-data-will-dietz-rest-kaufen.html>
6. Computerwoche, 28 March 1986: <https://www.computerwoche.de/article/2819254/cad-einstiegspaket-von-norsk-data.html>
7. Computerwoche, 19 September 1986: <https://www.computerwoche.de/article/2827612/3d-modelle-unterstuetzen-den-entwurf.html>
8. Tech Monitor, 22 June 1988: <https://www.techmonitor.ai/technology/norsk_data_adds_workstation_variants_of_new_nd5000_mini>
9. Computerwoche, 27 March 1992: <https://www.computerwoche.de/a/deutsche-intergraph-erwirbt-cad-division-von-norsk-data,1133392>
10. Computerwoche, 31 July 1992: <https://www.computerwoche.de/article/2820965/norsk-data-erik-engebretsen-verlaesst-ein-schlingerndes-schiff.html>
11. Computerwoche, 12 April 1985 (Sigmex 6153, 6154, 6164): <https://www.computerwoche.de/article/2839165/gruenes-vollbild.html>
12. Computerwoche, 22 November 1985 (Sigmex 6164): <https://www.computerwoche.de/a/lokale-intelligenz-im-netzwerbund,1171831>
13. Tech Monitor (Apricot buys Sigmex; the WKS library): <https://www.techmonitor.ai/?p=222354>
14. Laser-Scan LITES2 manual: <https://pghardy.net/lsl/manuals/lites2/sps/lites2_sps.html>
15. NORSIGD, *GPGS-F User's Guide*, 8th edition, 1995, appendix E: <http://www.norsigd.no/GPGS_manual/GPGS_manual.pdf>

The web sources were read by research helpers on 2026-12-05, not all by the author of this
page. The ndwiki Technovision page was read from a Wayback Machine copy of 2022-10-04.
