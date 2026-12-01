//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Protocols
{
    /// <summary>
    /// Telnet STARTTLS (telnet option 46, draft-altman-telnet-starttls-02; 1 December 2026): a
    /// plain telnet connection on the ordinary port that turns into TLS once both sides agree.
    /// The host in each test speaks plain telnet first and then runs the TLS handshake on the
    /// same socket, with the self-signed certificate made in memory by
    /// <see cref="TlsConnectionTests.TlsTestHost"/>.
    /// </summary>
    /// <remarks>
    /// The draft's exchange (section 3.1): the server's DO START_TLS and the client's WILL
    /// START_TLS, then the client's IAC SB START_TLS FOLLOWS IAC SE, the server's own FOLLOWS, and
    /// the TLS handshake. Every telnet option is negotiated again inside TLS (section 3.1 item 6).
    /// </remarks>
    public class StartTlsConnectionTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private static readonly byte[] WillStartTls = { 0xFF, 0xFB, 46 };
        private static readonly byte[] DoStartTls = { 0xFF, 0xFD, 46 };
        private static readonly byte[] DontStartTls = { 0xFF, 0xFE, 46 };
        private static readonly byte[] Follows = { 0xFF, 0xFA, 46, 0x01, 0xFF, 0xF0 };

        // DO TERMINAL-TYPE in plain, before STARTTLS, and the refusal RetroTerm must give it.
        private static readonly byte[] DoTerminalType = { 0xFF, 0xFD, 0x18 };
        private static readonly byte[] WontTerminalType = { 0xFF, 0xFC, 0x18 };

        // The TK5 handshake and one Erase/Write record with "He" in EBCDIC, as TlsConnectionTests
        // feeds it, sent inside TLS.
        private static readonly byte[] PlainHandshakeAndScreen =
        {
            0xFF, 0xFD, 0x18,
            0xFF, 0xFA, 0x18, 0x01, 0xFF, 0xF0,
            0xFF, 0xFB, 0x00,
            0xFF, 0xFD, 0x00,
            0xFF, 0xFB, 0x19, 0xFF, 0xFD, 0x19,
            0xF5, 0x42, 0x11, 0x40, 0x40, 0x1D, 0x60, 0xC8, 0x85,
            0xFF, 0xEF,
        };

        [Fact]
        public async Task Tn3270AgreesStartTlsBeforeTerminalTypeAndTheRecordReachesThe3270Screen()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsConnectionTests.TlsTestHost();
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "starttls");
            var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: true, keepaliveSeconds: 0, startTls: true);
            Task<Stream> accepted = host.AcceptPlainAsync(token);

            Task connect = session.ConnectAsync(connection, token);
            Stream plain = await accepted.WaitAsync(Deadline, token);

            // The client asks first: WILL START_TLS, and not a byte more until the host answers.
            Assert.Equal(WillStartTls, await ReadExactAsync(plain, WillStartTls.Length, token));

            // A host that also asks for TERMINAL-TYPE in plain gets WONT: the terminal type is
            // only sent inside TLS.
            await plain.WriteAsync(DoTerminalType, token);
            Assert.Equal(WontTerminalType, await ReadExactAsync(plain, WontTerminalType.Length, token));

            await plain.WriteAsync(DoStartTls, token);
            Assert.Equal(Follows, await ReadExactAsync(plain, Follows.Length, token));
            await plain.WriteAsync(Follows, token);
            SslStream server = (await host.SwitchToTlsAsync(plain, token).WaitAsync(Deadline, token))!;
            Assert.NotNull(server);
            await connect.WaitAsync(Deadline, token);

            var recordArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.DataReceived += _ => recordArrived.TrySetResult();
            await server.WriteAsync(PlainHandshakeAndScreen, token);

            // TERMINAL-TYPE is answered inside TLS, from a fresh telnet state.
            byte[] terminalType = System.Text.Encoding.ASCII.GetBytes(Tn3270Protocol.DefaultTerminalType);
            var expectedAnswer = new List<byte> { 0xFF, 0xFA, 0x18, 0x00 };
            expectedAnswer.AddRange(terminalType);
            expectedAnswer.Add(0xFF);
            expectedAnswer.Add(0xF0);
            await TlsConnectionTests.ReadUntilAsync(server, expectedAnswer.ToArray(), token);

            await recordArrived.Task.WaitAsync(Deadline, token);
            await session.FlushAsync();
            ScreenSnapshot screen = await session.ReadScreenAsync(true);
            Assert.StartsWith(" He", screen.Text, StringComparison.Ordinal);

            Assert.True(connection.StartTls);
            Assert.Equal("TLS (not trusted)", TlsTransport.StatusMark(connection));
            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);
            var status = await registry.ExecuteAsync("STATUS", session, new CommandArgs(), token);
            Assert.True(status.Success, status.Error);
            Assert.Contains("tls: TLS 1.", status.Output, StringComparison.Ordinal);
            Assert.Contains("(by STARTTLS)", status.Output, StringComparison.Ordinal);

            await session.DisconnectAsync();
        }

        [Fact]
        public async Task TheTelnetConnectionSwitchesTooAndItsDataArrivesThroughTls()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsConnectionTests.TlsTestHost();
            using var connection = new TelnetConnection("127.0.0.1", host.Port, useTls: true, acceptInvalidCertificate: true, keepaliveSeconds: 0, startTls: true);
            var received = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.DataReceived += d => received.TrySetResult(d.ToArray());
            Task<Stream> accepted = host.AcceptPlainAsync(token);

            Task connect = connection.ConnectAsync(token);
            Stream plain = await accepted.WaitAsync(Deadline, token);
            Assert.Equal(WillStartTls, await ReadExactAsync(plain, WillStartTls.Length, token));

            // A banner in plain text before the switch is dropped, never shown.
            await plain.WriteAsync(System.Text.Encoding.ASCII.GetBytes("plain banner\r\n"), token);
            await plain.WriteAsync(DoStartTls, token);
            Assert.Equal(Follows, await ReadExactAsync(plain, Follows.Length, token));
            await plain.WriteAsync(Follows, token);
            SslStream server = (await host.SwitchToTlsAsync(plain, token).WaitAsync(Deadline, token))!;
            Assert.NotNull(server);
            await connect.WaitAsync(Deadline, token);

            await server.WriteAsync(System.Text.Encoding.ASCII.GetBytes("secret"), token);
            byte[] data = await received.Task.WaitAsync(Deadline, token);
            Assert.Equal("secret", System.Text.Encoding.ASCII.GetString(data));
            Assert.True(connection.StartTls);
            Assert.NotNull(connection.Tls);

            await connection.DisconnectAsync();
        }

        [Fact]
        public async Task AHostThatRefusesStartTlsFailsTheConnectAndNothingGoesOnInPlain()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsConnectionTests.TlsTestHost();
            using var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: true, keepaliveSeconds: 0, startTls: true);
            Task<Stream> accepted = host.AcceptPlainAsync(token);

            Task connect = connection.ConnectAsync(token);
            Stream plain = await accepted.WaitAsync(Deadline, token);
            Assert.Equal(WillStartTls, await ReadExactAsync(plain, WillStartTls.Length, token));
            await plain.WriteAsync(DontStartTls, token);

            TlsConnectException refused = await Assert.ThrowsAsync<TlsConnectException>(() => connect.WaitAsync(Deadline, token));
            Assert.Equal(
                "The host at 127.0.0.1:" + host.Port + " refused STARTTLS (it answered DONT START_TLS); RetroTerm does not go on without TLS. "
                + "Set tls=off for a plain connection, or tls=on if the host has a separate TLS port",
                refused.Message);
            Assert.Equal(ConnectionStatus.Error, connection.Status);
            Assert.Null(connection.Tls);

            // The socket was closed with nothing more sent: no terminal type, no plain session.
            byte[] buffer = new byte[16];
            int n = await plain.ReadAsync(buffer, token).AsTask().WaitAsync(Deadline, token);
            Assert.Equal(0, n);
        }

        [Fact]
        public async Task AnUntrustedCertificateAfterStartTlsIsRefusedWithTheSameWordsAsImplicitTls()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsConnectionTests.TlsTestHost();
            using var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: false, keepaliveSeconds: 0, startTls: true);
            Task<Stream> accepted = host.AcceptPlainAsync(token);

            Task connect = connection.ConnectAsync(token);
            Stream plain = await accepted.WaitAsync(Deadline, token);
            Assert.Equal(WillStartTls, await ReadExactAsync(plain, WillStartTls.Length, token));
            await plain.WriteAsync(DoStartTls, token);
            Assert.Equal(Follows, await ReadExactAsync(plain, Follows.Length, token));
            await plain.WriteAsync(Follows, token);
            Task<SslStream?> serverSide = host.SwitchToTlsAsync(plain, token);

            TlsConnectException refused = await Assert.ThrowsAsync<TlsConnectException>(() => connect.WaitAsync(Deadline, token));
            Assert.Equal(
                "TLS to 127.0.0.1:" + host.Port + ": the host's certificate was refused because it is self-signed, or signed by an authority "
                + "this computer does not trust. SHA-256 fingerprint " + host.Fingerprint
                + ". If you know this is the right host, tick \"Accept an invalid certificate\" (tls_accept_invalid=true) to connect anyway",
                refused.Message);
            Assert.Equal(ConnectionStatus.Error, connection.Status);
            await serverSide.WaitAsync(Deadline, token);
        }

        [Fact]
        public async Task ConnSaveStoresStartTlsAndAnOldTlsTrueStaysTlsFromTheFirstByte()
        {
            string path = Path.Combine(Path.GetTempPath(), "RetroTermStartTls-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                CancellationToken token = TestContext.Current.CancellationToken;
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "23")
                    .Set(Ibm3270ConnectionSettings.TlsArgument, "starttls"), token);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration stored = ConnectionCommands.FindByName(reread, "secure")!;
                Assert.True(stored.UseTls);
                Assert.True(stored.TlsStartTls);
                using (IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters()))
                {
                    var tn3270 = Assert.IsType<Tn3270Connection>(built);
                    Assert.True(tn3270.UseTls);
                    Assert.True(tn3270.StartTls);
                }

                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "secure"), token);
                Assert.Contains("TLS: STARTTLS (plain telnet that switches to TLS when the host agrees, telnet option 46), the certificate is checked",
                    shown.Output, StringComparison.Ordinal);

                // The old word true: TLS from the first byte, as a connection saved before
                // 1 December 2026 means it.
                var old = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set(Ibm3270ConnectionSettings.TlsArgument, "true"), token);
                Assert.True(old.Success, old.Error);
                HostConfiguration implicitTls = ConnectionCommands.FindByName(manager, "secure")!;
                Assert.True(implicitTls.UseTls);
                Assert.Null(implicitTls.TlsStartTls);
                using (IConnection built = ConnectionFactory.CreateConnection(implicitTls.ToConnectionParameters()))
                {
                    Assert.False(Assert.IsType<Tn3270Connection>(built).StartTls);
                }

                shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "secure"), token);
                Assert.Contains("TLS: yes, the certificate is checked", shown.Output, StringComparison.Ordinal);

                // off: plain.
                var off = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set(Ibm3270ConnectionSettings.TlsArgument, "off"), token);
                Assert.True(off.Success, off.Error);
                Assert.Null(ConnectionCommands.FindByName(manager, "secure")!.UseTls);

                // A word outside the list is refused by name.
                var wrong = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set(Ibm3270ConnectionSettings.TlsArgument, "maybe"), token);
                Assert.False(wrong.Success);
                Assert.Contains("maybe", wrong.Error, StringComparison.Ordinal);
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void StartTlsIsRefusedOnAProtocolThatHasNoTelnetBelowIt()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.TlsArgument, "starttls");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.SSH, "VT100", out _);

            Assert.Equal("'tls' only applies with protocol=telnet or tn3270", problem);
        }

        [Fact]
        public void ATelnetConnectionTakesStartTlsFromTheParameters()
        {
            var parameters = new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.Telnet,
                Host = "localhost",
                Port = 23,
                EmulatorType = "VT100",
            };
            var args = new CommandArgs()
                .Set(Ibm3270ConnectionSettings.TlsArgument, "starttls")
                .Set(Ibm3270ConnectionSettings.TlsAcceptInvalidArgument, "true");
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices));
            choices.ApplyTo(parameters);

            using IConnection built = ConnectionFactory.CreateConnection(parameters);

            var telnet = Assert.IsType<TelnetConnection>(built);
            Assert.True(telnet.UseTls);
            Assert.True(telnet.StartTls);
            Assert.True(telnet.AcceptInvalidCertificate);
        }

        // Reads exactly count bytes from the plain side, failing on a close or after the deadline.
        private static async Task<byte[]> ReadExactAsync(Stream stream, int count, CancellationToken token)
        {
            byte[] result = new byte[count];
            int have = 0;
            while (have < count)
            {
                int n = await stream.ReadAsync(result.AsMemory(have, count - have), token).AsTask().WaitAsync(Deadline, token);
                Assert.True(n > 0, "the connection closed after " + have + " of " + count + " bytes");
                have += n;
            }

            return result;
        }
    }
}
