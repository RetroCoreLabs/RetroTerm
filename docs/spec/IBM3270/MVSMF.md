# mvsMF - the z/OSMF-style REST API for MVS 3.8J, as measured

**What it is:** a CGI program inside Mike Rayborn's HTTPD on MVS 3.8J that answers a subset of
IBM's z/OSMF REST routes, so data sets and JES2 jobs can be reached without a terminal session.
Maintained at `github.com/mvslovers/mvsmf` (MIT). RetroTerm plans to use it as the second route for
files and jobs, after the terminal path (see `docs\PLAN.md`, "The mainframe workspace design").

**Everything below "Measured" was measured on 28 November 2026** against the container
`ghcr.io/mvslovers/tk5:latest`, digest
`sha256:2e4210c4c2d21c9dfd31199139d7142cc3d2c6bf593d5258dd612325c29c14c6` (built 18 October 2026).
Anything not measured is marked so.

## Versions and requirements

- The container runs TK5 Update 5 (minimal configuration), HTTPD 4.3.0, mvsMF 1.3.0 (build
  d454edf), UFSD 1.4.0, FTPD 1.2.0, Hercules 4.10.0.11783. Measured from the MVS console and from
  `GET /zosmf/test?fn=version`.
- mvsMF's README asks for HTTPD 4.2.0 or later, and 4.5.1 or later when RAKF is older than 2.0.0
  (older HTTPD then accepted any password). On this container a wrong password IS refused (below).
- A stock TK5 (as installed on the development PC) has HTTPD 3.3.0 and cannot run mvsMF.
- Hercules has no TN3270E; this is about files and jobs only.

## Container use

- Ports inside: 2121 FTP, 3270 terminals, 3505 card reader, 8080 HTTPD/mvsMF, 8888 Hercules web
  console. When the developer's own TK5 holds 3270, map the container elsewhere and bind to
  127.0.0.1 only, e.g. 13270, 18080, 12121, 18888.
- `/zosmf/info` answered 14.9 s after `docker run` (polled every half second); 11.8 s on a second
  start, 28 November 2026.
- RetroIO's live tests (`RetroIO.Protocols.Zosmf`, category `MvsMf`) run the container as
  `retroio-mvsmf-test` with exactly three ports, all on 127.0.0.1: **28080** for 8080 (mvsMF),
  **22121** for 2121 (FTP) and **23270** for 3270 (terminals; never host 3270, which is the
  developer's own TK5). The tests check that all three are free before `docker run` and fail
  naming the port if one is taken.
- The container's 3270 port starts telnet negotiation with `FF FD 18` (IAC DO TERMINAL-TYPE),
  measured on 23270 without logging in.
- Users from the README: HERC01 and HERC02 (group ADMIN), HERC03 and HERC04 (group USER), IBMUSER.
  Passwords are TK5's published defaults; they are never written into this repository.
- The minimal configuration (start script SYS1.PARMLIB(STARTMIN)) does not start TCAM, MF1, JRP
  or SNASOL; JRP is the TK5 program that drives the 3287 printer. RetroTerm's test container
  starts JRP itself (Tk5TestContainer.StartJrp): `V NET,ACT,ID=AJRP` then `S JRP`, the two
  commands TK5's full script STARTSTD issues, typed into Hercules' stdin FIFO. Measured
  2 December 2026: `S JRP` alone ends `JRPE100 ACB NOT AVAILIBLE` and ABEND U0005. The image's
  /entrypoint.sh switches to STARTSTD with `-e TK5_START_SCRIPT=STARTSTD` or
  `-e REP101A=default` (measured with the first: it starts JRP and SNASOL). Printing on PRT4
  still sends nothing to device 00C7 on this image, with either script (BUGS.md B40).

## Measured: login

- `GET /zosmf/info` with no login: **401**, empty body, `WWW-Authenticate: Basic realm="TK5R"`.
  Real z/OSMF answers it without a login; this one does not. The realm is the system name.
- With Basic auth: 200 and
  `{"zosmf_hostname":"127.0.0.1","zosmf_port":"18080","zosmf_version":"1","zosmf_full_version":"1.3.0","plugins":[],"zosmf_saf_realm":"SAFRealm","api_version":"1","zos_version":"MVS 3.8j"}`.
- Every answer carries `Server: HTTPD Server` (no version) and `X-Powered-By: MVSLOVERS`; every
  logged-in answer sets `LtpaToken2` (`Path=/; HttpOnly; SameSite=Strict`), sometimes as two
  identical `Set-Cookie` headers in one answer.
- `POST /zosmf/services/authenticate`: 200, `{"returnCode":0,"reasonCode":0,"message":"Success."}`,
  a fresh token. `DELETE` on the same path: 204, and the token is refused (401) afterwards.
- Wrong password, unknown user, made-up cookie, logged-out cookie: all 401. A login failure body is
  either JSON (`returnCode`, `reasonCode`) or plain text "401 Unauthorized"; do not assume JSON.
- Worth knowing: a valid cookie together with a WRONG Basic password is accepted (the cookie wins);
  the password is not case-sensitive (RAKF); HERC03, an ordinary user, can list and read
  SYS1.PARMLIB.
- Token lifetime (measured 28 November 2026): a login token left idle for 25 minutes was still
  accepted; another left idle for 33 minutes was refused (401). That fits the 30-minute idle
  timeout of HTTPD (`SESSION_TIMEOUT`) that mvsMF's docs name; the exact edge was not measured.
  A client must expect a 401 on a token that sat idle, and log in again.

## Measured: data sets

- `GET /zosmf/restfiles/ds?dslevel=HERC01`: 200, chunked,
  `{"items":[...],"returnedRows":16,"JSONversion":1}`. Every field is a string: `dsname, blksz,
  cdate ("2023/07/16"), dev, dsntp, dsorg, edate ("***None***" when unset), extx, lrecl, recfm,
  sizex, spacu, used, vol, vols`. Patterns such as `SYS1.P*` work.
- Paging: `X-IBM-Max-Items: 2` returns 2 rows and `"moreRows":true`; there is no total count.
- `GET .../ds/SYS1.PARMLIB/member`: `{"items":[{"member":"COMMND00"},...],"returnedRows":63}`;
  names only, even with `X-IBM-Attributes: base`. Paging as above.
- `GET .../ds/SYS1.PARMLIB(STARTMIN)`: text/plain, chunked, ASCII lines ending in LF with trailing
  blanks removed (31 lines, 878 bytes from 80-byte records). With `X-IBM-Data-Type: binary`: raw
  EBCDIC, fixed records with no line ends (2480 bytes), `application/octet-stream`. No ETag header.
- Errors: missing data set 404 `{"rc":8,"category":6,"reason":4,"message":"Dataset not found"}`;
  missing member 404, reason 5, "PDS member not found".
- Paging: `start=NAME` (data sets and members) begins AT that name; the start name is the first
  row of the next page. A client paging by the last name must drop that row, and a page size of 1
  never moves on.
- Not measured: the Unix-file routes.

## Measured: writing (28 November 2026, mvsMF 1.3.0)

- Every answer to a request sent with Basic auth set the same `LtpaToken2`, different from the one
  `POST /zosmf/services/authenticate` handed out a moment before (mvsMF's docs: the Basic token is
  "the credential every Basic request resolves to", the login token is a session of its own).
- **Create** `POST /zosmf/restfiles/ds/{name}`, `Content-Type: application/json`,
  `{"dsorg":"PO","recfm":"FB","lrecl":80,"blksize":3120,"primary":5,"secondary":1,"dirblk":5,"alcunit":"TRK"}`:
  **201 Created**, empty chunked body, `Connection: close`. A PS with `lrecl` 20, `blksize` 200: 201.
  The same name again: **500** `{"rc":900,"category":8,"reason":7,"message":"Dynamic allocation Error"}`
  (not 409).
- **Write member** `PUT .../ds/{name}({member})`, `text/plain`: **204**, `Connection: close`; the
  member did not exist and was created. `LINE ONE\nLINE TWO   \n` read back as text
  `LINE ONE\nLINE TWO\n` and as binary 160 bytes (two 80-byte EBCDIC records, blank-filled).
- **Write sequential, text**: `ABC\r\nDEF` (no final line end) read back `ABC\nDEF\n`: CRLF and a
  missing last line end both work.
- **Write sequential, binary** (`X-IBM-Data-Type: binary`, `application/octet-stream`): 45 bytes to
  a data set of 20-byte records read back as **60 bytes, the last record filled with X'00'**, not
  blanks. Read as text the same data came back with one LF per record and trailing blanks removed.
- A sequential write to a PDS: **400**
  `{"rc":8,"category":6,"reason":1,"message":"Dataset is a partitioned dataset (PDS). Use /ds/{dataset-name}({member-name}) to access members"}`.
  A write to a data set that does not exist: 404 reason 4 "Dataset not found".
- **Delete member**: 204 (`Connection: keep-alive`); again: 404 reason 5 "PDS member not found".
  **Delete data set**: 204; again: 404 reason 4 "Dataset not found".

## Measured: cancel, purge and logout (28 November 2026, mvsMF 1.3.0)

- A job with `TYPRUN=HOLD` submitted: 200, `"status":"ACTIVE","retcode":null`, and it stays so.
- **Cancel does not exist on 1.3.0.** `PUT .../jobs/{name}/{id}` with `{"request":"cancel","version":"2.0"}`
  answers **404** `{"rc":4,"category":6,"reason":7,"message":"Not Found"}`, for a held job, for a job
  on OUTPUT and for `{"request":"CANCEL"}` alike. mvsMF's CHANGELOG says cancel arrived in 1.4.0
  (#417: "It answered 404 before, because the route did not exist").
- **Purge** `DELETE .../jobs/{name}/{id}` of the held job: **200**
  `{"jobid":"JOB00043","message":"Request was successful.","original-jobid":"JOB00043","jobname":"RIOHOLD","owner":"HERC01","status":0}`;
  afterwards status and a second purge are 404 reason 2. Purge is the only way to remove a held job
  over REST on this version.
- A job with `MSGCLASS=A` was gone from the spool as soon as it ended (404 on status): the minimal
  TK5 prints class A. `MSGCLASS=X` keeps the output; its files list gave JESJCLIN, JESMSGLG,
  JESJCL, JESYSMSG with `"byte-count":null`, a number `id` and `lrecl`, `"procstep":null`.
- **Logout** with a login token: 204 and
  `Set-Cookie: LtpaToken2=deleted; Path=/; HttpOnly; SameSite=Strict; expires=Thu, 01 Jan 1970 00:00:00 GMT`;
  the token is then 401. A logout with no valid token: 401 with `WWW-Authenticate: Basic`, empty body.
- Not every TK5 user has the same password: HERC03 and HERC04 have a different default from HERC01
  and HERC02 (TK5's README lists them).

## Measured: jobs

- `GET /zosmf/restjobs/jobs?owner=*`: 200, a **bare JSON array** (no `items`), fields `subsystem,
  jobname, jobid, owner, type, class, url, files-url, status, retcode`. `max-jobs=2` and
  `owner=HERC01&prefix=RT*` work.
- Submit: `PUT /zosmf/restjobs/jobs`, `Content-Type: text/plain`, the JCL as the body. Answer **200**
  (real z/OSMF: 201) with `Connection: close`, the body is the job object. The first answer can say
  `ACTIVE` while already carrying `"retcode":"CC 0000"`; a second later it was `OUTPUT`. A job
  running a missing program ended `"ABEND S806"`. Text with no job card: 400, "No valid JOB card
  found in submitted JCL".
- `retcode` is a string (`CC 0000`, `ABEND S806`) or null (running started tasks).
- `.../jobs/{name}/{id}/files`: an array of spool files; for a two-step IEFBR14 job JESJCLIN (F, 80),
  JESMSGLG (UM, 133), JESJCL (F, 90), JESYSMSG (VA, 133). `byte-count` is null, `record-count` is
  set. JESJCLIN is one real z/OSMF does not list.
- `.../files/{ddid}/records`: text/plain, chunked, the spool text.
- Missing job: 404 `{"rc":4,"category":6,"reason":2,...}`.
- Cancel and purge: measured, see "Measured: cancel, purge and logout" below.

## What RetroTerm's client must do

- Send Basic auth on the first request (even `/zosmf/info`), then use the `LtpaToken2` cookie; treat
  a doubled `Set-Cookie` as one; log out with `DELETE /zosmf/services/authenticate`.
- Discovery: `/zosmf/info` answering 401 with `WWW-Authenticate: Basic` already says "mvsMF is
  here"; do not require a 200 without a login.
- Page with `X-IBM-Max-Items` until `moreRows` is absent or false.
- Parse every data set field as a string; dates `yyyy/mm/dd` or `***None***`.
- Binary reads: split the records itself using `lrecl` (no line ends in the data).
- Accept chunked and Content-Length bodies; reopen the connection after `Connection: close`.
- Accept 200 or 201 for a submit; poll until `OUTPUT`; `retcode` may be null.
- Errors are JSON `{rc, category, reason, message}` with 400, 404 or 500; a 401 body may be plain text.
- When paging with `start`, drop the first row of each later page (it is the start name again).
- A token refused after an idle spell: log in again with Basic and carry on.
- Do not offer cancel on mvsMF 1.3.0 (404); purge works. Writes of binary data pad the last record
  with X'00'.
- The client for all of this is RetroIO's `RetroIO.Protocols.Zosmf` (`ZosmfClient`).
