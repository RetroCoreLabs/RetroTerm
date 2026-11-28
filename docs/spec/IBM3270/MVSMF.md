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
- `/zosmf/info` answered 14.9 s after `docker run` (polled every half second).
- Users from the README: HERC01 and HERC02 (group ADMIN), HERC03 and HERC04 (group USER), IBMUSER.
  Passwords are TK5's published defaults; they are never written into this repository.
- The minimal configuration does not start TCAM, MF1, JRP or SNASOL; JRP is the TK5 program that
  drives the 3287 printer, so printer tests stay on the full TK5. The README says
  `-e REP101A=default` brings the full TK5 back (not measured).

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
  SYS1.PARMLIB. Token lifetime not measured.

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
- Not measured: writing (PUT, POST create, DELETE), the Unix-file routes.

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
- Cancel and purge (`PUT` / `DELETE` on `.../jobs/{name}/{id}`): routes exist in the source, not
  measured.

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
- Errors are JSON `{rc, category, reason, message}` with 400 or 404; a 401 body may be plain text.
