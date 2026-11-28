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
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// Two TN3270 faults from the audit of 28 November 2026 (docs\PLAN.md): the incoming record
    /// buffer had no limit, and NVT text from a plain TN3270 host outside 3270 mode (RFC 1576
    /// section 4) was only reported, never shown.
    /// </summary>
    public class Tn3270ProtocolFaultTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        // TK5's side of the plain TN3270 handshake (TN3270-NEGOTIATION.md section 3): TERMINAL-TYPE,
        // BINARY and EOR both ways. After it the connection is in 3270 mode.
        private static readonly byte[] Handshake = Hex(
            "FF FD 18 FF FA 18 01 FF F0 FF FB 00 FF FD 00 FF FB 19 FF FD 19");

        private static byte[] Hex(string text)
        {
            return Convert.FromHexString(text.Replace(" ", string.Empty, StringComparison.Ordinal));
        }

        private static (Tn3270Protocol Protocol, List<byte> Wire, List<byte[]> Records, List<string> Errors, List<byte[]> Nvt) Create()
        {
            var wire = new List<byte>();
            var records = new List<byte[]>();
            var errors = new List<string>();
            var nvt = new List<byte[]>();
            var p = new Tn3270Protocol(bytes => wire.AddRange(bytes.ToArray()));
            p.RecordReceived += r => records.Add(r.ToArray());
            p.ProtocolError += errors.Add;
            p.HostMessageReceived += (kind, data) =>
            {
                if (kind == Tn3270EHostMessage.NvtData)
                {
                    nvt.Add(data.ToArray());
                }
            };
            return (p, wire, records, errors, nvt);
        }

        // ---- 6. The record buffer has a limit -------------------------------------------------

        [Fact]
        public void TheLimitIsTheLargestRealRecordWorkedOut()
        {
            // 23 bytes for each of 65 536 positions, one 32 767-byte IND$FILE buffer, a 5-byte
            // TN3270E header and 16 bytes of structured field headers (MaxRecordLength remarks).
            Assert.Equal(1_540_116, Tn3270Protocol.MaxRecordLength);
        }

        [Fact]
        public void ARecordOfTheLimitIsTakenAndOneByteMoreIsRefused()
        {
            var (p, _, records, errors, _) = Create();
            p.Feed(Handshake);
            Assert.True(p.In3270Mode);

            byte[] largest = new byte[Tn3270Protocol.MaxRecordLength];
            largest[0] = 0xF1;
            p.Feed(largest);
            p.Feed(Hex("FF EF"));
            Assert.Single(records);
            Assert.Equal(Tn3270Protocol.MaxRecordLength, records[0].Length);
            Assert.Null(p.Failure);

            // One byte more, fed in two pieces: refused when it crosses the limit, and nothing
            // after it is taken, not even its END-OF-RECORD.
            p.Feed(largest);
            p.Feed(new byte[] { 0x40 });
            p.Feed(Hex("F5 C3 FF EF"));
            Assert.Single(records);
            Assert.Equal("The host sent a 3270 record of more than 1540116 bytes, longer than any real 3270 record can be. The session was closed.", p.Failure);
            Assert.Contains(p.Failure, errors);
        }

        [Fact]
        public async Task ARecordTooLongClosesTheConnectionWithThePlainMessage()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            CancellationToken token = TestContext.Current.CancellationToken;
            var connection = new Tn3270Connection("127.0.0.1", port);
            var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errors = new List<string>();
            connection.ErrorOccurred += ex =>
            {
                lock (errors)
                {
                    errors.Add(ex.Message);
                }
            };
            connection.StatusChanged += s =>
            {
                if (s == ConnectionStatus.Disconnected)
                {
                    closed.TrySetResult(true);
                }
            };
            try
            {
                Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
                await connection.ConnectAsync(token);
                using Socket host = await accept.WaitAsync(Deadline, token);
                await host.SendAsync(Handshake, SocketFlags.None, token);

                // A record that never ends, longer than the limit.
                byte[] flood = new byte[Tn3270Protocol.MaxRecordLength + 1];
                flood[0] = 0xF5;
                await host.SendAsync(flood, SocketFlags.None, token);

                await closed.Task.WaitAsync(Deadline, token);
                Assert.Equal(ConnectionStatus.Disconnected, connection.Status);
                lock (errors)
                {
                    Assert.Contains("The host sent a 3270 record of more than 1540116 bytes, longer than any real 3270 record can be. The session was closed.", errors);
                }
            }
            finally
            {
                connection.Dispose();
            }
        }

        // ---- 7. NVT text outside 3270 mode is shown --------------------------------------------

        [Fact]
        public void TextBeforeThe3270HandshakeIsNvtData()
        {
            var (p, wire, records, errors, nvt) = Create();

            // RFC 1576 section 4: a server may hold an NVT dialogue before TN3270 is agreed.
            p.Feed(Hex("FF FD 18"));
            p.Feed(Encoding.ASCII.GetBytes("WELCOME TO THE HOST\r\n"));

            Assert.Single(nvt);
            Assert.Equal("WELCOME TO THE HOST\r\n", Encoding.ASCII.GetString(nvt[0]));
            Assert.Empty(records);
            Assert.Empty(errors);

            // The operator's line goes back as text, with no END-OF-RECORD, which is not agreed.
            wire.Clear();
            p.SendRecord(Encoding.ASCII.GetBytes("LOGON\r\n"));
            Assert.Equal(Encoding.ASCII.GetBytes("LOGON\r\n"), wire.ToArray());
        }

        [Fact]
        public void TextAfterTheHostTurnsBinaryOffIsNvtData()
        {
            var (p, _, records, _, nvt) = Create();
            p.Feed(Handshake);
            p.Feed(Hex("F5 42 FF EF"));
            Assert.Single(records);

            // The host leaves 3270 mode (WONT BINARY) and writes a plain line.
            p.Feed(Hex("FF FC 00"));
            Assert.False(p.In3270Mode);
            p.Feed(Encoding.ASCII.GetBytes("SESSION ENDED\r\n"));

            Assert.Single(records);
            Assert.Single(nvt);
            Assert.Equal("SESSION ENDED\r\n", Encoding.ASCII.GetString(nvt[0]));
        }

        [Fact]
        public async Task TheNvtTextIsOnTheScreen()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            CancellationToken token = TestContext.Current.CancellationToken;
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "NVT");
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            await session.ConnectAsync(new Tn3270Connection("127.0.0.1", port), token);
            using Socket host = await accept.WaitAsync(Deadline, token);

            await host.SendAsync(Hex("FF FD 18"), SocketFlags.None, token);
            await host.SendAsync(Encoding.ASCII.GetBytes("WELCOME TO THE HOST\r\n"), SocketFlags.None, token);

            var clock = System.Diagnostics.Stopwatch.StartNew();
            string text = string.Empty;
            while (!text.Contains("WELCOME TO THE HOST", StringComparison.Ordinal))
            {
                Assert.True(clock.Elapsed < Deadline, "the NVT text never reached the screen: " + text);
                await Task.Delay(20, token);
                text = (await session.ReadScreenAsync(stripTrailingBlanks: true)).Text;
            }

            await session.DisconnectAsync();
        }
    }
}
