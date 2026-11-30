//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The 3287 printer session over plain TN3270 (what TK5 gives: Hercules has no TN3270E) against
    /// hosts in this process, on real loopback sockets (docs\PLAN.md, Phase 6): a printer whose host
    /// goes away and that is connected again, and two printer sessions printing at the same time.
    /// </summary>
    /// <remarks>
    /// The host is written from the TK5 handshake in docs\spec\IBM3270\TN3270-NEGOTIATION.md
    /// section 3 (DO TERMINAL-TYPE, SB TERMINAL-TYPE SEND, WILL and DO BINARY, WILL and DO EOR),
    /// then 3270 records ended by IAC EOR, and telnet Abort Output (IAC AO) as the end of a job
    /// (pr3287 telnet.c, see the Ibm3287PrinterEmulator remarks). No real host is involved.
    /// Every wait is on a signal with a deadline, never a sleep.
    /// </remarks>
    public class Ibm3287PrinterSessionHostTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        // DO TERMINAL-TYPE, SB TERMINAL-TYPE SEND, WILL BINARY, DO BINARY, WILL EOR, DO EOR.
        private static readonly byte[] Handshake = Tn3270EPrinterTests.Bytes("FF FD 18 FF FA 18 01 FF F0 FF FB 00 FF FD 00 FF FB 19 FF FD 19");

        // The printer's answer to SEND: SB TERMINAL-TYPE IS IBM-3287-1 (no LU asked for).
        private static readonly byte[] PrinterIs = Tn3270EPrinterTests.Bytes("FF FA 18 00", "'IBM-3287-1", "FF F0");

        private static readonly byte[] AbortOutput = { 0xFF, 0xF5 };

        // One printed line as one record on the wire: Erase/Write, WCC start print, the text, EM,
        // then IAC EOR. None of the bytes is 0xFF, so nothing needs doubling.
        private static byte[] Line(string text)
        {
            byte[] record = Printer3287Tests.Record(Command3270.EraseWrite, 0x08, text, (byte)0x19);
            byte[] wire = new byte[record.Length + 2];
            Array.Copy(record, wire, record.Length);
            wire[record.Length] = 0xFF;
            wire[record.Length + 1] = 0xEF;
            return wire;
        }

        [Fact]
        public async Task APrinterWhoseHostWentAwayPrintsAgainOnceReconnected()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var printer = new Ibm3287PrinterEmulator();
            var output = new CapturingOutput();
            printer.Configure(output, 0);
            var session = new TerminalSession(printer, "Test");

            // First connection: a job is half done when the host closes the socket. The closed
            // connection ends it (pr3287 flushes what it has when the host goes away).
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            await session.ConnectAsync(new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.PrinterDeviceType, null), token);
            using (Socket host = await accept.WaitAsync(Deadline, token))
            {
                var reader = new HostReader(host);
                await host.SendAsync(Handshake, token);
                await reader.WaitForAsync(PrinterIs, token);
                await host.SendAsync(Line("BEFORE"), token);
                await WaitUntilAsync(session, () => printer.Printer.HasOutput, token);
                host.Shutdown(SocketShutdown.Both);
            }

            await WaitUntilAsync(session, () => printer.Jobs.Count == 1, token);
            Assert.Equal("the connection closed, job incomplete", printer.Jobs[0].EndedBy);

            // Reconnect the way the Reconnect menu does: the same tab, so the same session and
            // printer, with a new connection to the same host and port.
            await session.DisconnectAsync();
            accept = listener.AcceptSocketAsync(token).AsTask();
            await session.ConnectAsync(new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.PrinterDeviceType, null), token);
            using (Socket host = await accept.WaitAsync(Deadline, token))
            {
                var reader = new HostReader(host);

                // The new conversation starts from the beginning: the printer answers SEND again.
                await host.SendAsync(Handshake, token);
                await reader.WaitForAsync(PrinterIs, token);
                await host.SendAsync(Line("AFTER"), token);
                await host.SendAsync(AbortOutput, token);
                await WaitUntilAsync(session, () => printer.Jobs.Count == 2, token);
            }

            Assert.Equal("the host (telnet Abort Output)", printer.Jobs[1].EndedBy);
            Assert.Equal(2, printer.Jobs[1].Number);
            Assert.False(printer.InTn3270E);
            Assert.Null(printer.LastProblem);

            // Each job holds its own line only: nothing of the first leaks into the second.
            List<PrintJob> written = output.Jobs();
            Assert.Equal(2, written.Count);
            // The first job was cut short by the host closing: marked, with the last line added.
            Assert.True(written[0].Incomplete);
            Assert.Equal("BEFORE" + "\n" + PrintJob.IncompleteLine + "\n", written[0].ToText("\n"));
            Assert.False(written[1].Incomplete);
            Assert.Equal("AFTER" + "\n", written[1].ToText("\n"));

            await session.DisconnectAsync();
        }

        [Fact]
        public async Task TwoPrinterSessionsAtOnceEachPrintOnlyTheirOwnJobs()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var printerA = new Ibm3287PrinterEmulator();
            var printerB = new Ibm3287PrinterEmulator();
            var outputA = new CapturingOutput();
            var outputB = new CapturingOutput();
            printerA.Configure(outputA, 0);
            printerB.Configure(outputB, 0);
            var sessionA = new TerminalSession(printerA, "A");
            var sessionB = new TerminalSession(printerB, "B");

            // Both on one host and port, as two printer devices of one Hercules would be. Each
            // connection is accepted before the next is made, so which socket is which is known.
            Task<Socket> acceptA = listener.AcceptSocketAsync(token).AsTask();
            await sessionA.ConnectAsync(new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.PrinterDeviceType, null), token);
            using Socket hostA = await acceptA.WaitAsync(Deadline, token);
            Task<Socket> acceptB = listener.AcceptSocketAsync(token).AsTask();
            await sessionB.ConnectAsync(new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.PrinterDeviceType, null), token);
            using Socket hostB = await acceptB.WaitAsync(Deadline, token);
            var readerA = new HostReader(hostA);
            var readerB = new HostReader(hostB);

            await hostA.SendAsync(Handshake, token);
            await hostB.SendAsync(Handshake, token);
            await readerA.WaitForAsync(PrinterIs, token);
            await readerB.WaitForAsync(PrinterIs, token);

            // The two jobs interleave: A, B, A, then B's end of job before A's.
            await hostA.SendAsync(Line("ALPHA ONE"), token);
            await hostB.SendAsync(Line("BRAVO ONE"), token);
            await hostA.SendAsync(Line("ALPHA TWO"), token);
            await hostB.SendAsync(AbortOutput, token);
            await WaitUntilAsync(sessionB, () => printerB.Jobs.Count == 1, token);
            await hostA.SendAsync(AbortOutput, token);
            await WaitUntilAsync(sessionA, () => printerA.Jobs.Count == 1, token);

            // Erase/Write starts each record on a new page image, so A's job is two printouts.
            List<PrintJob> jobsA = outputA.Jobs();
            List<PrintJob> jobsB = outputB.Jobs();
            Assert.Single(jobsA);
            Assert.Single(jobsB);
            Assert.Equal("ALPHA ONE" + "\n" + "ALPHA TWO" + "\n", jobsA[0].ToText("\n"));
            Assert.Equal("BRAVO ONE" + "\n", jobsB[0].ToText("\n"));
            Assert.Equal(1, printerA.Jobs[0].Number);
            Assert.Equal(1, printerB.Jobs[0].Number);

            // One host going away leaves the other printing.
            hostB.Shutdown(SocketShutdown.Both);
            await WaitUntilAsync(sessionB, () => !sessionB.IsConnected, token);
            await hostA.SendAsync(Line("ALPHA THREE"), token);
            await hostA.SendAsync(AbortOutput, token);
            await WaitUntilAsync(sessionA, () => printerA.Jobs.Count == 2, token);
            Assert.Equal("ALPHA THREE" + "\n", outputA.Jobs()[1].ToText("\n"));
            Assert.Single(outputB.Jobs());

            await sessionA.DisconnectAsync();
            await sessionB.DisconnectAsync();
        }

        // Asks on the session thread until the condition holds, with a deadline. Each look is a
        // flush of the pump, so it ends as soon as the record that makes it true has been applied.
        private static async Task WaitUntilAsync(TerminalSession session, Func<bool> condition, CancellationToken token)
        {
            DateTime end = DateTime.UtcNow + Deadline;
            while (true)
            {
                await session.FlushAsync();
                bool met = await session.RunOnSessionThreadAsync(condition);
                if (met)
                {
                    return;
                }

                if (DateTime.UtcNow > end)
                {
                    throw new TimeoutException("the condition did not hold within " + Deadline);
                }

                await Task.Yield();
                token.ThrowIfCancellationRequested();
            }
        }

        // Collects what the client sends and waits, with a deadline, until a byte sequence has
        // arrived. The same reader as Tn3270EPrinterFakeHostTests.
        private sealed class HostReader
        {
            private readonly Socket _socket;
            private readonly List<byte> _received = new List<byte>();
            private readonly byte[] _buffer = new byte[4096];

            public HostReader(Socket socket)
            {
                _socket = socket;
            }

            public async Task WaitForAsync(byte[] expected, CancellationToken token)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(Deadline);
                while (IndexOf(expected) < 0)
                {
                    int read = await _socket.ReceiveAsync(_buffer, SocketFlags.None, timeout.Token);
                    if (read == 0)
                    {
                        throw new InvalidOperationException("The client closed before sending " + Convert.ToHexString(expected));
                    }

                    for (int i = 0; i < read; i++)
                    {
                        _received.Add(_buffer[i]);
                    }
                }

                _received.RemoveRange(0, IndexOf(expected) + expected.Length);
            }

            private int IndexOf(byte[] expected)
            {
                for (int start = 0; start + expected.Length <= _received.Count; start++)
                {
                    int k = 0;
                    while (k < expected.Length && _received[start + k] == expected[k])
                    {
                        k++;
                    }

                    if (k == expected.Length)
                    {
                        return start;
                    }
                }

                return -1;
            }
        }

        // Keeps every job written, in order. Written on the session thread; read from the test
        // after a wait on that thread, under a lock all the same.
        private sealed class CapturingOutput : IPrintJobOutput
        {
            private readonly List<PrintJob> _jobs = new List<PrintJob>();

            public string Description => "a test";

            public List<PrintJob> Jobs()
            {
                lock (_jobs)
                {
                    return new List<PrintJob>(_jobs);
                }
            }

            public string Write(PrintJob job, int number, DateTime localTime)
            {
                lock (_jobs)
                {
                    _jobs.Add(job);
                }

                return "job " + number;
            }
        }
    }
}
