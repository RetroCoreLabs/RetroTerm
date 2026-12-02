//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using RetroTerm.Core.Commands.Builtin;

using Xunit;

namespace RetroTerm.Tests.Hercules
{
    /// <summary>
    /// Measures IND$FILE's own fixed ASCII table on TK5: the table the host uses for an ASCII
    /// transfer, which no IBM document held here gives (docs\spec\IBM3270\IND-FILE-TRANSFER.md
    /// section 6.1.1 and Open question 8). It is what a Remap option would need.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two passes over all 256 byte values, each in one fixed 256-byte record
    /// (RECFM(F) LRECL(256) BLKSIZE(256)), no CRLF, so a CR or LF byte is data like any other:
    /// </para>
    /// <para>
    /// 1. EBCDIC to "ASCII": PUT the bytes 0 to 255 in binary (they land in the data set as those
    /// EBCDIC bytes), then GET with ASCII. Byte n of the result is what IND$FILE sends for EBCDIC n.
    /// </para>
    /// <para>
    /// 2. "ASCII" to EBCDIC: PUT the bytes 0 to 255 with ASCII, then GET in binary. Byte n of the
    /// result is the EBCDIC IND$FILE stores for "ASCII" n.
    /// </para>
    /// <para>
    /// Both tables are written to the test output and to two files in %TEMP%
    /// (ind-file-ebcdic-to-ascii.txt and ind-file-ascii-to-ebcdic.txt), 16 hex bytes a line. The
    /// test asserts only what it can know beforehand: each transfer completes with 256 bytes. The
    /// tables themselves are the measurement, to be read and written into the spec.
    /// </para>
    /// <para>
    /// Run it against the TK5 TEST CONTAINER the tests start themselves (Tk5TestContainer, 127.0.0.1:23270),
    /// never against Ronny's own TK5 on port 3270 (docs\PLAN.md). Category Hercules: it does not
    /// run in the normal suite, and it FAILS when the host does not answer. The data set is
    /// user.RTTAT.DATA, deleted first in case an earlier run stopped half-way, and again at the end.
    /// </para>
    /// <para>
    /// Written 30 November 2026 and not yet run: whether TK5's IND$FILE takes a 256-byte record
    /// with these options, and whether it pads or trims an ASCII record, is part of what a run
    /// will show.
    /// </para>
    /// </remarks>
    [Trait("Category", "Hercules")]
    [Collection("Hercules")]
    public class IndFileAsciiTableTk5Tests
    {
        private const string DataSet = "RTTAT.DATA";
        private const string Record = " RECFM(F) LRECL(256) BLKSIZE(256)";

        private readonly ITestOutputHelper _output;

        public IndFileAsciiTableTk5Tests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static byte[] AllBytes()
        {
            byte[] bytes = new byte[256];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)i;
            }

            return bytes;
        }

        private static string HexTable(byte[] table)
        {
            var text = new StringBuilder();
            for (int i = 0; i < table.Length; i++)
            {
                text.Append(table[i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                text.Append((i % 16) == 15 ? "\n" : " ");
            }

            return text.ToString();
        }

        [Fact(Timeout = Tk5Scenario.LongTestTimeoutMs)]
        public async Task MeasureIndFilesAsciiTableBothWays()
        {
            Tk5Settings settings = Tk5Settings.Load();
            var tables = new List<byte[]>();

            // One transfer through the same code the Host Files window and HOSTSEND run, with the
            // command typed as given; the bytes go up from, or come down into, memory.
            async Task<byte[]> Transfer(RetroTermTk5Terminal terminal, bool upload, string command, byte[]? up)
            {
                var stream = upload ? new MemoryStream(up!, writable: false) : new MemoryStream();
                var outcome = await HostFileTransfer.RunAsync(terminal.Session, upload, stream, command, 60000, TestContext.Current.CancellationToken);
                _output.WriteLine(command + ": " + outcome.Success + " " + outcome.Message);
                Assert.True(outcome.Success, outcome.Message + "\nRecords, oldest first:\n" + terminal.WireText());

                // The transfer ends on the host's TRANS message, which comes inside the transfer;
                // TSO writes READY after it. A command typed before that READY is thrown away:
                // measured 1 December 2026 on the TK5 test container, the GET typed straight after
                // the PUT's TRANS03 got only a fresh READY back and no transfer, and the test gave
                // up after 60 s. The Host Files window waits for READY the same way
                // (HostFileTransfer.AtReadyAsync).
                await terminal.WaitUntilAsync(s => s.Contains("READY"), "READY after the transfer", Tk5Scenario.HostTimeoutMs);
                return upload ? Array.Empty<byte>() : stream.ToArray();
            }

            var steps = new List<Tk5Step>();
            Tk5CommonSteps.AddLogon(steps, settings);
            steps.Add(new Tk5Step("PF3 to READY", t => t.PressAsync("PF3"), s => s.Contains("READY"), "READY", false));
            steps.Add(Tk5CommonSteps.Tso("clean up", "DELETE " + DataSet, "", false));

            steps.Add(new Tk5Step("EBCDIC to ASCII", async t =>
            {
                var terminal = (RetroTermTk5Terminal)t;
                await Transfer(terminal, true, "IND$FILE PUT " + DataSet + Record, AllBytes());
                tables.Add(await Transfer(terminal, false, "IND$FILE GET " + DataSet + " ASCII", null));
            }, s => s.Contains("READY"), "READY", false));

            steps.Add(Tk5CommonSteps.Tso("delete between the passes", "DELETE " + DataSet, "READY", false));

            steps.Add(new Tk5Step("ASCII to EBCDIC", async t =>
            {
                var terminal = (RetroTermTk5Terminal)t;
                await Transfer(terminal, true, "IND$FILE PUT " + DataSet + " ASCII" + Record, AllBytes());
                tables.Add(await Transfer(terminal, false, "IND$FILE GET " + DataSet, null));
            }, s => s.Contains("READY"), "READY", false));

            steps.Add(Tk5CommonSteps.Tso("delete the data set", "DELETE " + DataSet, "READY", false));
            steps.Add(Tk5CommonSteps.Logoff());

            await using RetroTermTk5Terminal retroTerm = await RetroTermTk5Terminal.OpenAsync(settings);
            await Tk5Scenario.RunAsync(retroTerm, steps, _output);

            Assert.Equal(2, tables.Count);
            string[] names = { "ind-file-ebcdic-to-ascii.txt", "ind-file-ascii-to-ebcdic.txt" };
            for (int i = 0; i < tables.Count; i++)
            {
                string hex = HexTable(tables[i]);
                _output.WriteLine(names[i] + " (" + tables[i].Length + " bytes):\n" + hex);
                File.WriteAllText(Path.Combine(Path.GetTempPath(), names[i]), hex);
            }

            // Both tables are written before either length is checked, so one surprise does not
            // hide the other measurement. The lengths are what TK5's IND$FILE gave on the test
            // container, 1 December 2026 (docs\spec\IBM3270\IND-FILE-TRANSFER.md section 6.1.1):
            // - EBCDIC to ASCII: the 256 bytes, then X'0A' (the ASCII GET ends each record with
            //   a line feed even without CRLF): 257.
            // - ASCII to EBCDIC: the ASCII PUT ends a record at X'0A' and at X'85' (both taken
            //   as new line, neither stored), so the 256 bytes become three records of the fixed
            //   length 256, padded with blanks (X'40'): 768.
            Assert.Equal(257, tables[0].Length);
            Assert.Equal(0x0A, tables[0][256]);
            Assert.Equal(768, tables[1].Length);
        }
    }
}
